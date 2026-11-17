// ──────────────────────────────────────────────────────────────────────────────
// JarvisHost/JarvisConfirmPanel.cs
// 자비스 "정말 할까요?" 확인 패널(MonoBehaviour) — 씬의 CharacterAlert 팝업을 런타임 복제해 네/아니오/다시 묻지 않기 + 카운트다운으로 쓴다.
// JarvisHost.Bind가 AddComponent·Build하고, JarvisHost.ConfirmAsync가 Show, 인터럽트·음성 답이 Answer를 부른다.
// EN: Runtime-built confirm dialog for risky Jarvis tools (cloned from the baked CharacterAlert popup, enlarged,
//     scrollable detail, countdown). Owned by JarvisHost; Show/Answer/AnswerTimeout are main-thread only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.JarvisHost
{
    /// <summary>
    /// 자비스 확인 패널 — Dimmers/CharacterAlert(베이크 팝업: Alert/Head/Text (TMP) · Alert/Main/Text (TMP) · Alert/Bottom/ok · Alert/DialogClose)를
    /// 런타임에 복제해 "네/아니오" 두 버튼 + 카운트다운으로 쓴다. 씬을 새로 굽지 않는다(다른 팝업과 같은 크롬).
    /// 표시/숨김은 SetActive만 쓴다(투명 창에서 CanvasGroup 알파 0 프레임 렌더 금지 규칙).
    /// </summary>
    public sealed class JarvisConfirmPanel : MonoBehaviour
    {
        /// <summary>복제본 GameObject 이름(씬 원본 CharacterAlert와 구분).</summary>
        const string CloneName = "JarvisConfirm";
        // 원본(캐릭터 알림)은 300×200 소형 카드 + 고정 크기 디머다. 도구 확인은 인자·스크립트
        // 전문이 실려 그 크기로는 잘리고, 바탕화면 위에 반투명 상자가 어중간하게 떠 구버전
        // 팝업처럼 보인다(2026-08-28 스크린샷 제보). 복제본만 키운다 — 씬 원본·다른 팝업은 소형 유지.
        const float CardWidth = 560f, CardHeight = 380f, HeadHeight = 40f, BottomHeight = 50f;
        /// <summary>복제본 루트와 그 안의 제목·본문 텍스트, 네/아니오/✕ 버튼(Build에서 찾는다).</summary>
        Transform _popup; TMP_Text _head, _main; Button _yes, _no, _close;
        /// <summary>"네, 다시 묻지 않기" — ConfirmRequest.CanRemember일 때만 보인다(3차 스펙 §2.2).</summary>
        Button _remember;
        /// <summary>"다시 묻지 않기" 버튼 아래 범위 안내("이 동작만 기억해요" — 캐릭터 앱 해요체, C6) — 기억 버튼이 보일 때만 켠다(C8).</summary>
        TMP_Text _rememberNote;
        /// <summary>기억 버튼을 보일 때 버튼줄을 이만큼 올려 아래에 안내 한 줄이 들어갈 자리를 만든다.</summary>
        const float RememberLift = 16f;
        /// <summary>확인이 떠 있는 동안 입력창(TextInput)을 딤 위로 올려 둔 원래 형제 순서 — 닫을 때 되돌린다(C8: 패널 중에도 입력창 클릭 가능).</summary>
        RectTransform _raisedInput; int _raisedInputIndex = -1;
        /// <summary>원본 ok 버튼의 x·y·폭 — LayoutButtons가 이를 중심으로 2/3버튼을 가운데 정렬한다(기억 버튼일 때 y는 RememberLift만큼 올린다).</summary>
        float _okBaseX, _okBaseY, _okWidth;
        /// <summary>본문 스크롤 박스(BuildScroll 실패 시 null).</summary>
        ScrollRect _scroll;
        /// <summary>현재 확인의 콜백·카운트다운 코루틴·열림 상태·요청(Answer가 전부 비운다).</summary>
        Action<bool> _onAnswer; Coroutine _countdown; bool _open; ConfirmRequest _req;

        /// <summary>확인 패널이 떠 있는가(JarvisHost.HasPendingConfirm·알림/종료 펌프가 본다).</summary>
        public bool IsOpen => _open;

        /// <summary>지금 떠 있는 확인의 위험 그룹(없으면 null) — 고위험 그룹의 음성 답 제한(부록 S6)을 JarvisHost가 판정하는 데 쓴다.</summary>
        public string PendingGroup => _req?.Group;

        /// <summary>확인 카드(복제본의 Alert — 디머를 뺀 카드) — 미리보기가 그 사각형을 로그로 남긴다(-jarvisconfirmpreview, 캐릭터 앱 C10). 패널이 없으면 null.</summary>
        public RectTransform Card => _popup != null ? _popup.Find("Alert") as RectTransform : null;

        /// <summary>지금 떠 있는 확인이 req인가 — 미리보기를 닫을 때 그사이 들어온 다른 확인을 닫지 않게 본다.</summary>
        public bool IsShowing(ConfirmRequest req) => _open && req != null && ReferenceEquals(_req, req);

        /// <summary>Dimmers 아래 CharacterAlert를 복제해 준비한다. 실패(원본 없음)하면 false — 호출자는 확인을 '거부'로 처리.</summary>
        public bool Build(Transform dimmers)
        {
            if (_popup != null) return true;
            var src = dimmers != null ? dimmers.Find("CharacterAlert") : null;
            if (src == null) { Debug.LogWarning("[JarvisConfirm] Dimmers/CharacterAlert 미발견 — 확인 패널 없음(위험 작업은 전부 거부된다)"); return false; }
            // 씬 인스턴스를 복제한다(프리팹 원본이 아니라) — 프리팹은 ControlSkinBaker 베이크를 받지 않아
            // 복제하면 구 스킨이 되살아난다(ControlSkinBaker.NormalizeTree 주석, 2026-08-19 실측).
            var go = Object.Instantiate(src.gameObject, dimmers);
            go.name = CloneName; go.SetActive(false);
            _popup = go.transform;
            _head = _popup.Find("Alert/Head/Text (TMP)")?.GetComponent<TMP_Text>();
            _main = _popup.Find("Alert/Main/Text (TMP)")?.GetComponent<TMP_Text>();
            var ok = _popup.Find("Alert/Bottom/ok");
            _close = _popup.Find("Alert/DialogClose")?.GetComponent<Button>();
            if (_head == null || _main == null || ok == null) { Debug.LogWarning("[JarvisConfirm] 팝업 구조가 예상과 다름 — 확인 패널 없음"); Object.Destroy(go); _popup = null; return false; }

            // 프리팹의 cancel은 ProgramShutdown.QuitGame 영속 콜을 달고 있다(CharacterUiBaker가 지우고 숨겨 둠).
            // 런타임에는 영속 콜을 지울 수 없으므로, 되살아나지 않도록 확실히 비활성으로 못 박는다.
            var strayCancel = _popup.Find("Alert/Bottom/cancel");
            if (strayCancel != null) strayCancel.gameObject.SetActive(false);

            _yes = ok.GetComponent<Button>();
            var okLabel = ok.GetComponentInChildren<TMP_Text>(true); if (okLabel != null) okLabel.text = Loc.T("네");
            var noGo = Object.Instantiate(ok.gameObject, ok.parent); noGo.name = "no";
            _no = noGo.GetComponent<Button>();
            var noLabel = noGo.GetComponentInChildren<TMP_Text>(true); if (noLabel != null) noLabel.text = Loc.T("아니오");
            var okRt = (RectTransform)ok;
            _okBaseX = okRt.anchoredPosition.x; _okBaseY = okRt.anchoredPosition.y; _okWidth = okRt.sizeDelta.x;
            var remGo = Object.Instantiate(ok.gameObject, ok.parent); remGo.name = "remember";
            _remember = remGo.GetComponent<Button>();
            var remLabel = remGo.GetComponentInChildren<TMP_Text>(true); if (remLabel != null) remLabel.text = Loc.T("네, 다시 묻지 않기");
            ((RectTransform)remGo.transform).sizeDelta = new Vector2(_okWidth * 1.4f, okRt.sizeDelta.y);

            // "이 동작만 기억해요" — 기억 버튼 아래 작은 안내(C8, 해요체 — 캐릭터 앱 C6). 버튼 라벨을 복제해 폰트를 그대로 쓰고 버튼성은 떼어 낸다.
            if (noLabel != null)
            {
                var noteGo = Object.Instantiate(noLabel.gameObject, ok.parent);
                noteGo.name = "rememberNote";
                _rememberNote = noteGo.GetComponent<TMP_Text>();
            }
            if (_rememberNote != null)
            {
                _rememberNote.text = Loc.T("이 동작만 기억해요");
                _rememberNote.fontSize = Mathf.Max(10f, _rememberNote.fontSize * 0.72f);
                _rememberNote.alignment = TextAlignmentOptions.Center;
                _rememberNote.raycastTarget = false;
                _rememberNote.color = new Color(_rememberNote.color.r, _rememberNote.color.g, _rememberNote.color.b, 0.75f);
                var nrt = _rememberNote.rectTransform;
                nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0f);
                nrt.pivot = new Vector2(0.5f, 0f);
                nrt.sizeDelta = new Vector2(CardWidth - 40f, 18f);
                nrt.anchoredPosition = new Vector2(0f, 4f);
            }

            LayoutButtons(false);
            _yes.onClick.RemoveAllListeners(); _no.onClick.RemoveAllListeners(); _remember.onClick.RemoveAllListeners();
            _yes.onClick.AddListener(() => Answer(true));
            _no.onClick.AddListener(() => Answer(false));
            _remember.onClick.AddListener(() => { if (_req != null) _req.Remember = true; Answer(true); });
            if (_close != null) { _close.onClick.RemoveAllListeners(); _close.onClick.AddListener(() => Answer(false)); }

            Enlarge();

            // 셸 스크립트 전문을 보여줘야 하므로 자르지 않는다 — 본문 영역을 스크롤 박스로 바꿔 넘치는 만큼 굴린다.
            _main.textWrappingMode = TextWrappingModes.Normal; _main.overflowMode = TextOverflowModes.Overflow;
            _scroll = BuildScroll(_main);

            // 클릭스루 등록 — 이 복제본은 UiRuntimeBootstrap.WirePopupCloses가 Dimmers를 훑은 뒤에 생기므로
            // 등록해 주지 않으면 투명 창에서 패널 위 클릭이 바탕화면으로 빠져 네/아니오를 누를 수 없다.
            var gm = OpenMascotAI.GUI.GameManager.Instance;
            if (gm != null && gm.ClickThrough != null) gm.ClickThrough.Register(_popup as RectTransform);
            return true;
        }

        /// <summary>
        /// 확인을 띄운다(메인스레드). 패널이 없으면 즉시 false 콜백. 이미 열려 있으면 이전 건을 '아니오'로 닫고 새 건을 보인다.
        /// onAnswer는 정확히 한 번, Answer/AnswerTimeout 때 불린다.
        /// </summary>
        public void Show(ConfirmRequest req, Action<bool> onAnswer)
        {
            if (_popup == null) { onAnswer?.Invoke(false); return; }
            if (_open) Answer(false);   // 겹치면 이전 건은 거부
            _onAnswer = onAnswer; _open = true; _req = req;
            var detail = JarvisConfirmText.ClampDetail(req.Detail);
            // 제목의 "(29)"가 0이 되면 어떻게 되는지 본문에 적는다(점검 2026-11-17 CU-13) — 시간이 다 되면 '아니오'로 닫히고 실행하지 않는다(AnswerTimeout).
            int waitSec = Mathf.Max(1, req.WaitSec);
            string question = req.Message + "\n" + Loc.F("{0}초 안에 고르지 않으면 하지 않아요.", waitSec);
            _main.text = string.IsNullOrEmpty(detail) ? question : question + "\n\n" + detail;
            LayoutButtons(req.CanRemember);
            // 새 확인은 항상 맨 위(첫 줄 = 질문)부터 보여준다 — 이전 스크립트의 스크롤 위치가 남으면 안 된다.
            if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
            _popup.gameObject.SetActive(true);
            _popup.SetAsLastSibling();
            RaiseInputField();   // 패널 딤이 떠 있어도 입력창을 누를 수 있게 딤 위로 올린다(C8)
            if (_countdown != null) StopCoroutine(_countdown);
            _countdown = StartCoroutine(Countdown(req.Title, Mathf.Max(1, req.WaitSec)));
        }

        /// <summary>
        /// 입력창(TextInput)을 딤보다 위 형제로 올린다 — 둘 다 TotalCanvas의 직계 자식이라 형제 순서가 곧 그리기·레이캐스트 순서다.
        /// 입력창이 딤 아래 있으면 패널이 떠 있는 동안 입력창 자리의 클릭이 딤에 먹혀 확인 중에 메시지를 칠 수 없다. 닫을 때 원래 순서로 되돌린다.
        /// </summary>
        void RaiseInputField()
        {
            if (_raisedInput != null) return;
            var canvas = OpenMascotAI.GUI.GameManager.Instance != null && OpenMascotAI.GUI.GameManager.Instance.PanelManager != null
                ? OpenMascotAI.GUI.GameManager.Instance.PanelManager.CanvasRect : null;
            var input = canvas != null ? canvas.Find("TextInput") as RectTransform : null;
            if (input == null) return;
            _raisedInput = input;
            _raisedInputIndex = input.GetSiblingIndex();
            input.SetAsLastSibling();
        }

        /// <summary>입력창을 원래 형제 순서로 되돌린다(패널을 닫을 때). 그 사이 자식 수가 바뀌었으면 끝으로 둔다(안전).</summary>
        void RestoreInputField()
        {
            if (_raisedInput == null) return;
            if (_raisedInput.parent != null && _raisedInputIndex >= 0 && _raisedInputIndex < _raisedInput.parent.childCount)
                _raisedInput.SetSiblingIndex(_raisedInputIndex);
            _raisedInput = null; _raisedInputIndex = -1;
        }

        /// <summary>Esc = 아니오(C8) — 패널이 떠 있을 때만. 투명 창 호환을 위해 레거시 Input을 쓴다(CharacterDragController와 같은 선례).</summary>
        void Update()
        {
            if (_open && Input.GetKeyDown(KeyCode.Escape)) Answer(false);
        }

        /// <summary>
        /// 버튼줄 배치 — 2버튼 [아니오][네] 또는 3버튼 [아니오][네][네, 다시 묻지 않기]. 원본 ok 위치를 중심으로
        /// 전체 폭을 가운데 정렬한다(카드 560px, 버튼 폭 w·1.4w·간격 24 기준으로 들어간다).
        /// </summary>
        void LayoutButtons(bool withRemember)
        {
            if (_yes == null || _no == null) return;
            var yesRt = (RectTransform)_yes.transform; var noRt = (RectTransform)_no.transform;
            // 기억 버튼을 보일 때만 버튼줄을 살짝 올려(RememberLift) 아래에 안내 한 줄이 들어갈 자리를 둔다.
            float gap = 24f, w = _okWidth, y = _okBaseY + (withRemember ? RememberLift : 0f);
            if (_remember != null) _remember.gameObject.SetActive(withRemember);
            if (_rememberNote != null) _rememberNote.gameObject.SetActive(withRemember);
            if (!withRemember || _remember == null)
            {
                float half = w * 0.5f + gap * 0.5f;
                yesRt.anchoredPosition = new Vector2(_okBaseX + half, y);
                noRt.anchoredPosition = new Vector2(_okBaseX - half, y);
                return;
            }
            var remRt = (RectTransform)_remember.transform;
            float rw = remRt.sizeDelta.x;
            float total = w + gap + w + gap + rw;
            float left = _okBaseX - total * 0.5f;
            noRt.anchoredPosition = new Vector2(left + w * 0.5f, y);
            yesRt.anchoredPosition = new Vector2(left + w + gap + w * 0.5f, y);
            remRt.anchoredPosition = new Vector2(left + w + gap + w + gap + rw * 0.5f, y);
        }

        /// <summary>외부(새 채팅 인터럽트·음성 '응/아니')에서 답/닫기.</summary>
        public void Answer(bool yes)
        {
            if (!_open) return;
            _open = false;
            RestoreInputField();   // 올려 둔 입력창을 원래 순서로 되돌린다
            if (_countdown != null) { StopCoroutine(_countdown); _countdown = null; }
            if (_popup != null) _popup.gameObject.SetActive(false);
            _req = null;
            var cb = _onAnswer; _onAnswer = null;
            cb?.Invoke(yes);
        }

        /// <summary>대기 시간 초과로 저절로 닫힘 — 답은 '아니오'지만 ConfirmRequest.TimedOut을 세워
        /// 디스패처가 denied_by_user 대신 confirm_timeout으로 보고하게 한다.</summary>
        public void AnswerTimeout()
        {
            if (!_open) return;
            if (_req != null) _req.TimedOut = true;
            Answer(false);
        }

        /// <summary>
        /// 복제본 확장 — ① 디머(반투명 배경)를 화면 전체로: 확인이 떠 있는 동안은 모달이므로
        /// 바탕 전체가 살짝 어두워지는 것이 맞고, 클릭스루 등록 사각형도 전체가 되어 팝업 밖
        /// 오클릭이 바탕화면으로 새지 않는다. ② 카드를 도구 확인 크기(560×380)로: 헤더 40 ·
        /// 본문(나머지) · 버튼줄 50 구성은 원본 세로 레이아웃 그대로, 본문 높이만 늘린다.
        /// 본문 텍스트는 컨테이너에 여백 스트레치로 다시 붙이고(원본은 소형 카드 기준 rect),
        /// ✕도 카드 우상단에 다시 고정한다. BuildScroll보다 먼저 불러야 뷰포트가 커진 rect를 물려받는다.
        /// </summary>
        void Enlarge()
        {
            var root = (RectTransform)_popup;
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.offsetMin = Vector2.zero; root.offsetMax = Vector2.zero;

            var card = _popup.Find("Alert") as RectTransform;
            if (card == null) return;
            card.sizeDelta = new Vector2(CardWidth, CardHeight);

            var main = _main.rectTransform.parent as RectTransform;   // Alert/Main
            if (main != null && main != card)
                main.sizeDelta = new Vector2(main.sizeDelta.x, CardHeight - HeadHeight - BottomHeight);

            var text = _main.rectTransform;
            text.anchorMin = Vector2.zero; text.anchorMax = Vector2.one;
            text.pivot = new Vector2(0.5f, 1f);
            text.offsetMin = new Vector2(20f, 10f); text.offsetMax = new Vector2(-20f, -10f);
            _main.alignment = TextAlignmentOptions.TopLeft;   // 인자·스크립트가 실리는 본문 — 가운데 정렬은 읽기 어렵다

            if (_close != null)
            {
                var close = (RectTransform)_close.transform;
                close.anchorMin = close.anchorMax = new Vector2(1f, 1f);
                close.pivot = new Vector2(0.5f, 0.5f);
                close.anchoredPosition = new Vector2(-HeadHeight * 0.5f, -HeadHeight * 0.5f);
            }
        }

        /// <summary>
        /// 본문 텍스트를 스크롤 박스 안으로 옮긴다 — 원래 텍스트가 차지하던 사각형이 뷰포트(잘리는 창)가 되고,
        /// 텍스트 자체는 내용 높이만큼 늘어나는 콘텐츠가 된다. 스크롤바는 달지 않는다(휠·드래그로만 — 팝업 크롬 유지).
        /// 구조를 못 만들면 null이고, 그때는 예전처럼 넘치는 대로 그린다(확인 자체는 계속 동작해야 한다).
        /// </summary>
        static ScrollRect BuildScroll(TMP_Text text)
        {
            try
            {
                var content = text.rectTransform;
                var parent = content.parent as RectTransform;
                if (parent == null) return null;

                var viewGo = new GameObject("JarvisDetailScroll", typeof(RectTransform));
                var view = (RectTransform)viewGo.transform;
                view.SetParent(parent, false);
                view.SetSiblingIndex(content.GetSiblingIndex());
                // 원래 텍스트가 있던 자리를 그대로 물려받는다(베이크된 팝업 여백을 건드리지 않는다).
                view.anchorMin = content.anchorMin; view.anchorMax = content.anchorMax;
                view.pivot = content.pivot; view.anchoredPosition = content.anchoredPosition;
                view.sizeDelta = content.sizeDelta; view.offsetMin = content.offsetMin; view.offsetMax = content.offsetMax;

                // 드래그를 받으려면 그래픽이 하나 필요하다 — 알파 0이라 아무것도 그리지 않는다(흰 상자 방지).
                var pad = viewGo.AddComponent<Image>();
                pad.color = new Color(0f, 0f, 0f, 0f);
                pad.raycastTarget = true;
                viewGo.AddComponent<RectMask2D>();

                content.SetParent(view, false);
                content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f);
                content.pivot = new Vector2(0.5f, 1f);
                content.offsetMin = new Vector2(0f, content.offsetMin.y);
                content.offsetMax = Vector2.zero;
                content.anchoredPosition = Vector2.zero;

                var fitter = content.GetComponent<ContentSizeFitter>();
                if (fitter == null) fitter = content.gameObject.AddComponent<ContentSizeFitter>();
                fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                var sr = viewGo.AddComponent<ScrollRect>();
                sr.content = content; sr.viewport = view;
                sr.horizontal = false; sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped;
                sr.scrollSensitivity = 24f;
                sr.verticalNormalizedPosition = 1f;
                return sr;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[JarvisConfirm] 스크롤 박스 구성 실패 — 전문이 넘칠 수 있어요: " + e.Message);
                return null;
            }
        }

        /// <summary>제목에 남은 초를 "(n)"으로 갱신하다가 0이 되면 AnswerTimeout. 실시간 기준(일시정지·배속 무관).</summary>
        IEnumerator Countdown(string title, int sec)
        {
            float end = Time.unscaledTime + sec;
            while (_open)
            {
                int left = Mathf.CeilToInt(end - Time.unscaledTime);
                if (left <= 0) { AnswerTimeout(); yield break; }
                _head.text = $"{title} ({left})";
                yield return new WaitForSecondsRealtime(0.25f);
            }
        }
    }
}
