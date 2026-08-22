using System;
using System.Collections;
using OpenMascotAI.Jarvis;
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
        const string CloneName = "JarvisConfirm";
        const int MaxDetailChars = 1200;
        Transform _popup; TMP_Text _head, _main; Button _yes, _no, _close;
        Action<bool> _onAnswer; Coroutine _countdown; bool _open; ConfirmRequest _req;

        public bool IsOpen => _open;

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
            var okLabel = ok.GetComponentInChildren<TMP_Text>(true); if (okLabel != null) okLabel.text = "네";
            var noGo = Object.Instantiate(ok.gameObject, ok.parent); noGo.name = "no";
            _no = noGo.GetComponent<Button>();
            var noLabel = noGo.GetComponentInChildren<TMP_Text>(true); if (noLabel != null) noLabel.text = "아니오";
            var okRt = (RectTransform)ok; var noRt = (RectTransform)noGo.transform;
            float half = okRt.sizeDelta.x * 0.5f + 12f;
            okRt.anchoredPosition = new Vector2(okRt.anchoredPosition.x + half, okRt.anchoredPosition.y);
            noRt.anchoredPosition = new Vector2(noRt.anchoredPosition.x - half, noRt.anchoredPosition.y);
            _yes.onClick.RemoveAllListeners(); _no.onClick.RemoveAllListeners();
            _yes.onClick.AddListener(() => Answer(true));
            _no.onClick.AddListener(() => Answer(false));
            if (_close != null) { _close.onClick.RemoveAllListeners(); _close.onClick.AddListener(() => Answer(false)); }
            // 셸 스크립트 등 긴 Detail이 잘리지 않도록 줄바꿈 + Overflow(스크롤 박스는 후속 과제 — 지금은 넘치는 대로 그린다).
            _main.textWrappingMode = TextWrappingModes.Normal; _main.overflowMode = TextOverflowModes.Overflow;

            // 클릭스루 등록 — 이 복제본은 UiRuntimeBootstrap.WirePopupCloses가 Dimmers를 훑은 뒤에 생기므로
            // 등록해 주지 않으면 투명 창에서 패널 위 클릭이 바탕화면으로 빠져 네/아니오를 누를 수 없다.
            var gm = OpenMascotAI.GUI.GameManager.Instance;
            if (gm != null && gm.ClickThrough != null) gm.ClickThrough.Register(_popup as RectTransform);
            return true;
        }

        public void Show(ConfirmRequest req, Action<bool> onAnswer)
        {
            if (_popup == null) { onAnswer?.Invoke(false); return; }
            if (_open) Answer(false);   // 겹치면 이전 건은 거부
            _onAnswer = onAnswer; _open = true; _req = req;
            var detail = ClampDetail(req.Detail);
            _main.text = string.IsNullOrEmpty(detail) ? req.Message : req.Message + "\n\n" + detail;
            _popup.gameObject.SetActive(true);
            _popup.SetAsLastSibling();
            if (_countdown != null) StopCoroutine(_countdown);
            _countdown = StartCoroutine(Countdown(req.Title, Mathf.Max(1, req.WaitSec)));
        }

        /// <summary>외부(새 채팅 인터럽트·음성 '응/아니')에서 답/닫기.</summary>
        public void Answer(bool yes)
        {
            if (!_open) return;
            _open = false;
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

        /// <summary>긴 셸 스크립트 등 Detail을 팝업 안에 다 그리지 못하니 1200자로 자른다(전체 스크립트 스크롤 박스는 후속 과제).</summary>
        static string ClampDetail(string detail)
        {
            if (string.IsNullOrEmpty(detail) || detail.Length <= MaxDetailChars) return detail;
            return detail.Substring(0, MaxDetailChars) + "…(이하 생략)";
        }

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
