// ──────────────────────────────────────────────────────────────────────────────
// Intro/IntroView.cs
// 인트로 씬의 화면 조각(MonoBehaviour) — 상태 문구·진행 바(불확정 슬라이드/확정 채움)·다운로드 메타·버튼 행·페이드.
// 업데이트 질문 화면의 [변경 내용 보기]는 [그래도 시작] 버튼을 런타임에 복제해 버튼 행 아래에 둔다(A8 #14 — 씬은 그대로).
// 서버 실패 화면(원인 화면 — 스펙 2026-10-16 character-app-ui §8-2·§8-3, 캐릭터 앱 C3)은 같은 상태 글 칸에 제목(굵게)과 본문을 두 줄로 쓰고(TMP 리치 텍스트) 버튼 행을
// 그 아래로 내린 뒤, 런타임에 만든 묶음(CauseStack — 원인별 버튼·설명서 링크·관리 패널이 꺼져 있다는 줄·'▸ 자세히'·맨 아래 안내)을 버튼 행 아래에 둔다(씬은 그대로).
// 서버를 켜는 중(L3)도 같은 원인 화면이고 [다시 시도]만 숨긴다. 다른 화면으로 가면 상태 글·버튼 행 자리를 씬 값으로 되돌리고 묶음을 숨긴다.
// 묶음 안의 버튼·'▸ 자세히'도 누를 수 있는 곳(클릭 투과 판정)에 넣는다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// IntroFlowController만 부른다. 참조는 IntroSceneBaker가 결선한다.
// EN: Presentation-only MonoBehaviour for the intro scene (status text, indeterminate/determinate progress bar, buttons,
//     fade, a runtime-cloned "view release notes" link and the runtime cause-screen stack — cause button, manual link, panel note,
//     Details fold and footnote). Driven solely by IntroFlowController; references are wired by IntroSceneBaker.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Collections.Generic;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.Intro
{
    /// <summary>원인 화면 한 장(스펙 §8-2 — 제목/본문/버튼 줄/원인별 버튼 하나/'▸ 자세히'/맨 아래 안내). IntroFlowController가 ServerCauseModel로 채운다.</summary>
    public sealed class IntroCauseScreen
    {
        /// <summary>제목(첫 줄 — 굵게, 실패면 위험색·켜는 중이면 본문색).</summary>
        public string Title = "";
        /// <summary>본문(할 일 한두 문장).</summary>
        public string Body = "";
        /// <summary>켜는 중(L3) — [다시 시도]를 숨기고 바는 불확정(실패가 아니다).</summary>
        public bool Waiting;
        /// <summary>[다시 시도] 글.</summary>
        public string RetryLabel = "";
        /// <summary>[서버 없이 시작] 글.</summary>
        public string ContinueLabel = "";
        /// <summary>원인별 버튼 글(빈 글 = 버튼 없음).</summary>
        public string ActionLabel = "";
        /// <summary>설명서 링크 글(빈 글 = 링크 없음).</summary>
        public string LinkLabel = "";
        /// <summary>그 링크 주소.</summary>
        public string LinkUrl = "";
        /// <summary>'▸ 자세히'에 펼칠 원문(빈 글 = 줄째 숨김).</summary>
        public string Detail = "";
        /// <summary>맨 아래 안내.</summary>
        public string Footnote = "";
    }

    /// <summary>인트로 UI 표현 전담 — 로직 없음. 상태 텍스트·프로그레스 바(불확정↔확정)·
    /// 버튼 표시·페이드만 담당한다. 무엇을 언제 보여줄지는 IntroFlowController가 결정.</summary>
    public class IntroView : MonoBehaviour
    {
        /// <summary>인트로 전체의 CanvasGroup — 페이드는 이 알파로.</summary>
        [Header("Wiring (베이크가 결선)")]
        [SerializeField] private CanvasGroup rootGroup;
        /// <summary>가운데 상태 문구(로딩/실패/질문 공용).</summary>
        [SerializeField] private TMP_Text statusText;
        /// <summary>진행 바 트랙 — 폭 계산 기준.</summary>
        [SerializeField] private RectTransform barTrack;
        /// <summary>진행 바 채움 조각 — 확정 모드는 폭, 불확정 모드는 x 위치를 움직인다.</summary>
        [SerializeField] private RectTransform barFill;
        /// <summary>채움 조각의 이미지 — 상태에 따라 Accent/Danger 색.</summary>
        [SerializeField] private Image barFillImage;
        /// <summary>다운로드 중 왼쪽 라벨.</summary>
        [SerializeField] private TMP_Text downloadLabel;   // 좌: "말 감지 파일 받는 중"
        /// <summary>다운로드 중 오른쪽 진행 메타.</summary>
        [SerializeField] private TMP_Text downloadMeta;    // 우: "47% · 8초 남음"
        /// <summary>버튼 두 개를 담는 행 — 실패/질문 화면에서만 활성.</summary>
        [SerializeField] private GameObject buttonRow;
        /// <summary>왼쪽 버튼(다시 시도 / 지금 업데이트).</summary>
        [SerializeField] private Button retryButton;
        /// <summary>오른쪽 버튼(서버 없이 시작 / 나중에).</summary>
        [SerializeField] private Button continueButton;
        /// <summary>오른쪽 버튼의 라벨 TMP(베이커가 직접 결선).</summary>
        [SerializeField] private TMP_Text continueButtonLabel;

        /// <summary>왼쪽 버튼 — 컨트롤러가 onClick을 결선한다.</summary>
        public Button RetryButton => retryButton;
        /// <summary>오른쪽 버튼 — 컨트롤러가 onClick을 결선한다.</summary>
        public Button ContinueButton => continueButton;
        /// <summary>인트로 화면의 뿌리(글 쏟기 -uitextdump가 그 아래 보이는 글을 모은다).</summary>
        public Transform Root => rootGroup != null ? rootGroup.transform : transform;

        private const float FadeDuration = 0.3f;              // 페이드 인/아웃 길이(초)
        private const float IndeterminateFillRatio = 0.4f;    // 불확정 모드 조각 폭 = 트랙의 40%
        private const float IndeterminateCycleSec = 1.4f;     // 불확정 조각이 좌→우로 한 번 지나가는 시간(초)

        private Coroutine _indeterminate;   // 불확정 루프 코루틴 — null이면 정지 상태
        private Button _notesButton;        // [변경 내용 보기] — 질문 화면에서 처음 쓸 때 [그래도 시작]을 복제해 만든다(A8 #14)
        private string _notesUrl;           // [변경 내용 보기]가 열 릴리스 페이지 주소(질문 화면마다 다시 정한다)

        /// <summary>[변경 내용 보기]·설명서 링크로 브라우저를 열기 직전 — IntroFlowController가 창의 최상위를 먼저 내려, 뜬 브라우저가 인트로 위에 보이게 한다(K3 검토).</summary>
        public event System.Action ExternalOpening;
        /// <summary>원인 화면의 원인별 버튼을 눌렀다(무슨 버튼인지는 컨트롤러가 안다).</summary>
        public event System.Action CauseActionPressed;
        /// <summary>사용자가 원인 화면을 읽기 시작했다(원인별 버튼·링크·'▸ 자세히') — 컨트롤러가 30초 자동 진행을 멈춘다(스펙 §8-3).</summary>
        public event System.Action UserReading;

        private const string NotesButtonName = "ReleaseNotesButton";   // 런타임 복제 오브젝트 이름
        private const float NotesButtonWidth = 300f, NotesButtonHeight = 48f, NotesButtonGap = 14f;   // 버튼 행 아래 자리

        // ── 원인 화면(캐릭터 앱 C3) — 1920×1080 기준 캔버스의 px ──
        private const string CauseStackName = "CauseStack";   // 런타임 묶음 오브젝트 이름
        private const float CauseStackWidth = 900f;           // 묶음 폭 — 안의 글은 이 폭에서 줄을 바꾼다
        private const float CauseGap = 26f;                   // 상태 글 아래 ↔ 버튼 행 위
        private const float StackGap = 18f;                   // 버튼 행 아래 ↔ 묶음 위
        private const float StackSpacing = 14f;               // 묶음 안 줄 사이
        private const float CauseSmallFont = 22f;             // 묶음 안 글(안내·'▸ 자세히') 크기
        private const float CauseButtonHeight = 56f;          // 원인별 버튼 높이(씬 버튼과 같다)
        private const float CauseButtonPad = 64f;             // 버튼 글 좌우 여백 합
        private const float CauseButtonMinWidth = 300f;       // 원인별 버튼 최소 폭(링크는 최소 폭 없음)
        private const float LinkPad = 24f;                    // 링크 글 좌우 여백 합
        private const float ContentPad = 24f;                 // 캡처 사각형 여백

        private bool _baseSaved;                              // 씬 자리(상태 글·버튼 행)를 기억했는가
        private Vector2 _statusBasePos, _statusBaseSize, _rowBasePos;
        private RectTransform _stack, _actionRow;             // 원인 화면 묶음과 그 첫 줄(처음 쓸 때 만든다)
        private Button _causeButton, _linkButton, _noteLinkButton;
        private TMP_Text _causeLabel, _linkLabel, _noteText, _noteLinkLabel, _footnote;
        private DetailToggle _detail;
        private readonly List<Button> _stackButtons = new List<Button>();   // 묶음 안 누를 수 있는 곳(클릭 투과 판정)
        private string _linkUrl, _noteLinkUrl;
        private string _causeTitle = "", _causeBody = "";
        private bool _causeWaiting;

        /// <summary>불확정 바 + 상태 문구. 버튼·다운로드 메타는 숨긴다.</summary>
        public void ShowLoading(string status)
        {
            RestoreBaseLayout();
            statusText.text = status;
            statusText.color = UiTheme.TextSecondary;
            barFillImage.color = UiTheme.Accent;
            SetDownloadMetaVisible(false);
            buttonRow.SetActive(false);
            SetNotesVisible(false);
            StartIndeterminate();
        }

        /// <summary>확정 바로 전환하고 다운로드 라벨 표시. skipLabel이 있으면 버튼 행에 오른쪽 버튼 하나만 그 글로 보인다 — 받는 동안 그만두고
        /// 넘어갈 길(시작 화면의 업데이트 받기, 점검 2026-11-17 K-17 — 씬의 기존 버튼을 쓴다). 없으면 전처럼 버튼 행을 숨긴다(말 감지 파일 받기).</summary>
        public void ShowDownload(string label, string status, string skipLabel = null)
        {
            RestoreBaseLayout();
            StopIndeterminate();
            statusText.text = status;
            statusText.color = UiTheme.TextSecondary;
            barFillImage.color = UiTheme.Accent;
            downloadLabel.text = label;
            downloadMeta.text = "";
            SetDownloadMetaVisible(true);
            bool skippable = !string.IsNullOrEmpty(skipLabel);
            if (skippable)
            {
                SetRetryVisible(false);   // 다른 화면(실패·질문·원인)이 다시 보인다
                continueButtonLabel.text = skipLabel;
            }
            buttonRow.SetActive(skippable);
            SetNotesVisible(false);
            SetFill(0f);
        }

        /// <summary>확정 바 진행률·메타 갱신 (0~1).</summary>
        public void SetDownloadProgress(float progress01, string meta)
        {
            SetFill(progress01);
            downloadMeta.text = meta;
        }

        /// <summary>실패 상태(받기·업데이트 실패) — danger 바 + 에러 문구 + 버튼 행 표시. 서버 실패는 ShowCause.</summary>
        public void ShowFailure(string message, string continueLabel)
        {
            RestoreBaseLayout();
            StopIndeterminate();
            SetFill(1f);
            barFillImage.color = DimDanger();
            statusText.text = message;
            statusText.color = UiTheme.Danger;
            SetDownloadMetaVisible(false);
            SetRetryVisible(true);   // 서버를 켜는 중 화면이 숨겼을 수 있다
            SetRetryLabel(IntroFlowModel.RetryLabel);
            continueButtonLabel.text = continueLabel;
            buttonRow.SetActive(true);
            SetNotesVisible(false);
        }

        /// <summary>
        /// 원인 화면(서버 실패·서버를 켜는 중, 스펙 §8-2·§8-3) — 상태 글 칸에 제목(굵게)과 본문, 그 아래 버튼 행([다시 시도] [서버 없이 시작] — 켜는 중이면 [다시 시도]를 숨긴다),
        /// 그 아래 묶음(원인별 버튼·설명서 링크·'▸ 자세히'·맨 아래 안내). 실패면 바를 위험색으로 채우고, 켜는 중이면 불확정 바. 관리 패널이 꺼져 있다는 줄은 지운다.
        /// </summary>
        public void ShowCause(IntroCauseScreen s)
        {
            if (s == null) return;
            SaveBaseLayout();
            _causeWaiting = s.Waiting;
            _causeTitle = s.Title ?? "";
            _causeBody = s.Body ?? "";
            if (s.Waiting) { barFillImage.color = UiTheme.Accent; StartIndeterminate(); }
            else { StopIndeterminate(); SetFill(1f); barFillImage.color = DimDanger(); }
            statusText.color = UiTheme.TextSecondary;
            statusText.richText = true;
            statusText.textWrappingMode = TextWrappingModes.Normal;
            RenderCauseText();
            SetDownloadMetaVisible(false);
            SetNotesVisible(false);
            SetRetryVisible(!s.Waiting);
            SetRetryLabel(s.RetryLabel);
            continueButtonLabel.text = s.ContinueLabel;
            buttonRow.SetActive(true);
            if (EnsureCauseStack())
            {
                SetButton(_causeButton, _causeLabel, s.ActionLabel, CauseButtonMinWidth, CauseButtonPad);
                _linkUrl = s.LinkUrl;
                SetButton(_linkButton, _linkLabel, string.IsNullOrEmpty(s.LinkUrl) ? "" : s.LinkLabel, 0f, LinkPad);
                SyncActionRow();
                HidePanelNote();
                if (_detail != null) { _detail.SetExpanded(false); _detail.SetDetail(s.Detail); }
                SetText(_footnote, s.Footnote);
                if (!_stack.gameObject.activeSelf) _stack.gameObject.SetActive(true);
            }
            LayoutCause();
        }

        /// <summary>원인 화면의 제목만 바꾼다 — 켜는 중 화면의 지난 초("서버를 켜는 중이에요… 12초").</summary>
        public void SetCauseTitle(string title)
        {
            _causeTitle = title ?? "";
            RenderCauseText();
            LayoutCause();
        }

        /// <summary>원인 화면의 '▸ 자세히' 원문만 바꾼다(다시 확인할 때마다 — 펼침은 그대로).</summary>
        public void SetDetail(string detail)
        {
            if (_detail != null) _detail.SetDetail(detail);
        }

        /// <summary>'▸ 자세히'를 펼친다(검사 인자 -introaction details — 사용자가 누른 것과 같이 자동 진행을 멈춘다). 글이 없으면 아무것도 안 한다.</summary>
        public void ExpandDetails()
        {
            if (_detail != null && _detail.gameObject.activeSelf) _detail.SetExpanded(true);
        }

        /// <summary>[관리 패널 열기]가 창도 포트도 찾지 못했다(스펙 §8-4 4) — 원인별 버튼 아래에 안내 한 줄과 설명서 링크를 보인다(아무것도 실행하지 않는다).</summary>
        public void ShowPanelNote(string note, string linkLabel, string linkUrl)
        {
            if (!EnsureCauseStack()) return;
            SetText(_noteText, note);
            _noteLinkUrl = linkUrl;
            SetButton(_noteLinkButton, _noteLinkLabel, string.IsNullOrEmpty(linkUrl) ? "" : linkLabel, 0f, LinkPad);
        }

        /// <summary>
        /// 두 버튼 질문 — primary(재시도 버튼 자리)·secondary(계속 버튼 자리). 바는 중립(비어 있음).
        /// notesUrl이 있으면 버튼 행 아래에 [변경 내용 보기]를 띄워 기본 브라우저로 연다(A8 #14 — 무엇이 바뀌는지 보고 업데이트를 고른다).
        /// </summary>
        public void ShowPrompt(string message, string primaryLabel, string secondaryLabel, string notesUrl = null)
        {
            RestoreBaseLayout();
            StopIndeterminate();
            SetFill(0f);
            barFillImage.color = UiTheme.Accent;
            statusText.text = message;
            statusText.color = UiTheme.TextPrimary;
            SetDownloadMetaVisible(false);
            SetRetryVisible(true);
            SetRetryLabel(primaryLabel);
            continueButtonLabel.text = secondaryLabel;
            buttonRow.SetActive(true);
            _notesUrl = notesUrl;
            SetNotesVisible(!string.IsNullOrEmpty(notesUrl));
        }

        /// <summary>오른쪽 버튼 라벨만 바꾼다 — 실패 화면의 자동 진행 카운트다운("서버 없이 시작 (27초)", D21).</summary>
        public void SetContinueLabel(string label)
        {
            if (continueButtonLabel != null) continueButtonLabel.text = label;
        }

        /// <summary>
        /// 화면 좌표가 지금 누를 수 있는 곳(버튼 행·[변경 내용 보기]·원인 화면 묶음의 버튼과 '▸ 자세히') 위인가 — 인트로의 클릭 투과 판정(D21). 그 밖은 바탕화면으로
        /// 클릭이 지나간다. 인트로 캔버스는 Screen Space Overlay라 카메라는 null.
        /// </summary>
        public bool IsPointerOverInteractive(Vector2 screenPos)
        {
            if (buttonRow != null && buttonRow.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)buttonRow.transform, screenPos, null)) return true;
            if (_notesButton != null && _notesButton.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_notesButton.transform, screenPos, null)) return true;
            for (int i = 0; i < _stackButtons.Count; i++)
            {
                var b = _stackButtons[i];
                if (b != null && b.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform, screenPos, null)) return true;
            }
            return false;
        }

        /// <summary>
        /// 지금 보이는 내용(진행 바·상태 글·버튼 행·원인 화면 묶음)의 화면 픽셀 사각형 "x0,y0,x1,y1"(왼쪽 위 원점, 여백 ContentPad) — 글 쏟기·무인 캡처 로그용.
        /// 오버레이 캔버스라 월드 좌표가 곧 화면 좌표(왼쪽 아래 원점)다.
        /// </summary>
        public string ContentScreenRect()
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            var corners = new Vector3[4];
            foreach (var rt in new[] { barTrack, statusText.rectTransform, (RectTransform)buttonRow.transform, _stack })
            {
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                rt.GetWorldCorners(corners);
                foreach (var c in corners)
                {
                    x0 = Mathf.Min(x0, c.x); x1 = Mathf.Max(x1, c.x);
                    y0 = Mathf.Min(y0, Screen.height - c.y); y1 = Mathf.Max(y1, Screen.height - c.y);
                }
            }
            if (x0 > x1) return "0,0,0,0";
            return Mathf.RoundToInt(x0 - ContentPad) + "," + Mathf.RoundToInt(y0 - ContentPad) + ","
                 + Mathf.RoundToInt(x1 + ContentPad) + "," + Mathf.RoundToInt(y1 + ContentPad);
        }

        /// <summary>[변경 내용 보기]를 켜고 끈다(처음 켤 때 만든다). 만들 수 없으면(원본 버튼 결손) 조용히 생략 — 질문 자체는 그대로 된다.</summary>
        private void SetNotesVisible(bool visible)
        {
            if (visible) EnsureNotesButton();
            if (_notesButton != null) _notesButton.gameObject.SetActive(visible);
        }

        /// <summary>
        /// [그래도 시작](고스트 버튼)을 복제해 버튼 행 바로 아래에 [변경 내용 보기]를 만든다 — 같은 외관·폰트를 쓰고, 복제로 딸려 온 onClick은 버린다.
        /// 표시는 SetActive만 쓴다(투명 창 알파 0 프레임 금지 규칙).
        /// </summary>
        private void EnsureNotesButton()
        {
            if (_notesButton != null || continueButton == null || buttonRow == null) return;
            var go = Instantiate(continueButton.gameObject, buttonRow.transform.parent, false);
            go.name = NotesButtonName;
            var rt = (RectTransform)go.transform;
            var rowRt = (RectTransform)buttonRow.transform;
            rt.anchorMin = rt.anchorMax = rowRt.anchorMin;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(NotesButtonWidth, NotesButtonHeight);
            rt.anchoredPosition = new Vector2(rowRt.anchoredPosition.x,
                rowRt.anchoredPosition.y - rowRt.sizeDelta.y * 0.5f - NotesButtonGap - NotesButtonHeight * 0.5f);
            _notesButton = go.GetComponent<Button>();
            _notesButton.onClick = new Button.ButtonClickedEvent();
            _notesButton.onClick.AddListener(OpenNotes);
            var label = go.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = UpdateFlowModel.NotesLabel;
            go.SetActive(false);
        }

        /// <summary>[변경 내용 보기] — 릴리스 페이지를 기본 브라우저로 연다(https만, 기존 URL 열기 경로 Application.OpenURL).
        /// 열기 전에 ExternalOpening을 알린다 — 브라우저가 뜬 뒤에 최상위를 내리면 HWND_NOTOPMOST가 우리 창을 그 위에 둔다.</summary>
        private void OpenNotes()
        {
            if (!UpdateFlowModel.IsOpenableNotesUrl(_notesUrl)) return;
            ExternalOpening?.Invoke();
            Application.OpenURL(_notesUrl.Trim());
        }

        /// <summary>원인 화면의 설명서 링크 — 읽기 시작을 알리고(자동 진행 멈춤), 최상위를 내린 뒤 기본 브라우저로 연다(IL2CPP — Application.OpenURL).</summary>
        private void OpenLink(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            UserReading?.Invoke();
            ExternalOpening?.Invoke();
            Application.OpenURL(url.Trim());
        }

        /// <summary>상태 문구만 갱신(바·버튼 유지) — 다운로드 뒤 검증·압축 해제 단계용.</summary>
        public void SetStatus(string status)
        {
            statusText.text = status;
        }

        /// <summary>왼쪽 버튼(재시도/지금 업데이트)을 켜고 끈다 — 버튼 행은 가운데 정렬 가로 배치라 숨기면 남은 버튼이 가운데로 온다.</summary>
        private void SetRetryVisible(bool visible)
        {
            if (retryButton != null && retryButton.gameObject.activeSelf != visible) retryButton.gameObject.SetActive(visible);
        }

        /// <summary>재시도 버튼 라벨 — 베이크가 라벨 참조를 따로 결선하지 않아(IntroSceneBaker: continueButtonLabel만) 자식 TMP를 찾는다.</summary>
        private void SetRetryLabel(string label)
        {
            var t = retryButton != null ? retryButton.GetComponentInChildren<TMP_Text>(true) : null;
            if (t != null) t.text = label;
        }

        /// <summary>실패 화면 바 색 — 위험색을 반쯤.</summary>
        private static Color DimDanger()
        {
            var dim = UiTheme.Danger;
            dim.a = 0.55f;
            return dim;
        }

        // ── 원인 화면 묶음 ──
        /// <summary>제목(굵게 — 실패면 위험색, 켜는 중이면 본문색)과 본문(82% 크기)을 상태 글 칸에 쓴다. 주소 같은 글은 리치 텍스트로 읽히지 않게 감싼다.</summary>
        private void RenderCauseText()
        {
            string color = ColorUtility.ToHtmlStringRGB(_causeWaiting ? UiTheme.TextPrimary : UiTheme.Danger);
            statusText.text = "<b><color=#" + color + ">" + Plain(_causeTitle) + "</color></b>"
                + (_causeBody.Length > 0 ? "\n<size=82%>" + Plain(_causeBody) + "</size>" : "");
        }

        /// <summary>리치 텍스트로 읽히지 않는 글 — 사용자가 넣은 주소에 꺾쇠가 있어도 그대로 보인다.</summary>
        private static string Plain(string s) => "<noparse>" + (s ?? "").Replace("</noparse>", "</ noparse>") + "</noparse>";

        /// <summary>상태 글을 글 높이만큼 늘리고(위 끝은 씬 자리) 버튼 행과 묶음을 그 아래로 내린다.</summary>
        private void LayoutCause()
        {
            var srt = statusText.rectTransform;
            float width = _statusBaseSize.x;
            float top = _statusBasePos.y + _statusBaseSize.y * 0.5f;
            float h = Mathf.Max(_statusBaseSize.y, Mathf.Ceil(statusText.GetPreferredValues(statusText.text, width, 0f).y) + 4f);
            srt.sizeDelta = new Vector2(width, h);
            srt.anchoredPosition = new Vector2(_statusBasePos.x, top - h * 0.5f);
            var rowRt = (RectTransform)buttonRow.transform;
            float rowTop = top - h - CauseGap;
            rowRt.anchoredPosition = new Vector2(_rowBasePos.x, rowTop - rowRt.sizeDelta.y * 0.5f);
            if (_stack != null) _stack.anchoredPosition = new Vector2(_rowBasePos.x, rowTop - rowRt.sizeDelta.y - StackGap);
        }

        /// <summary>씬 자리(상태 글·버튼 행)를 처음 한 번 기억한다.</summary>
        private void SaveBaseLayout()
        {
            if (_baseSaved) return;
            _baseSaved = true;
            _statusBasePos = statusText.rectTransform.anchoredPosition;
            _statusBaseSize = statusText.rectTransform.sizeDelta;
            _rowBasePos = ((RectTransform)buttonRow.transform).anchoredPosition;
        }

        /// <summary>원인 화면이 바꾼 자리를 씬 값으로 되돌리고 묶음을 숨긴다 — 다른 화면 공통 첫머리.</summary>
        private void RestoreBaseLayout()
        {
            if (_stack != null && _stack.gameObject.activeSelf) _stack.gameObject.SetActive(false);
            if (!_baseSaved) return;
            statusText.rectTransform.anchoredPosition = _statusBasePos;
            statusText.rectTransform.sizeDelta = _statusBaseSize;
            ((RectTransform)buttonRow.transform).anchoredPosition = _rowBasePos;
        }

        /// <summary>
        /// 원인 화면 묶음을 처음 쓸 때 만든다 — 상태 글의 부모(IntroRoot) 아래 위 끝 기준 세로 묶음: [원인별 버튼 · 설명서 링크] 한 줄, 관리 패널이 꺼져 있다는 줄과
        /// 그 링크, '▸ 자세히'(DetailToggle — 진행 바와 같은 폭), 맨 아래 안내. 버튼은 [서버 없이 시작](고스트)을 복제한다(링크는 판을 투명하게, 글을 강조색으로).
        /// 원본 버튼이 없으면 false(원인 화면은 글과 버튼 행만으로도 된다).
        /// </summary>
        private bool EnsureCauseStack()
        {
            if (_stack != null) return true;
            if (continueButton == null || statusText == null) return false;
            var go = new GameObject(CauseStackName, typeof(RectTransform));
            _stack = (RectTransform)go.transform;
            _stack.SetParent(statusText.rectTransform.parent, false);
            _stack.anchorMin = _stack.anchorMax = new Vector2(0.5f, 0.5f);
            _stack.pivot = new Vector2(0.5f, 1f);
            _stack.sizeDelta = new Vector2(CauseStackWidth, 0f);
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.spacing = StackSpacing;
            layout.childControlWidth = true;    // 폭 = 줄의 원하는 폭(묶음 폭까지) — 글은 그 폭에서 줄을 바꾼다
            layout.childControlHeight = true;   // 높이 = 줄의 원하는 높이(버튼 56 — LayoutElement, 글·'▸ 자세히'는 글 높이) — 펼친 자세히가 아래 안내를 밀어낸다
                                                // (줄마다 ContentSizeFitter로 두면 묶음이 옛 높이로 자리를 정해 펼친 글이 안내 줄과 겹쳤다 — C3 실빌드)
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _actionRow = NewRow("ActionRow", _stack, CauseButtonHeight);
            _causeButton = CloneButton("CauseActionButton", _actionRow, false, out _causeLabel);
            _causeButton.onClick.AddListener(() => { UserReading?.Invoke(); CauseActionPressed?.Invoke(); });
            _linkButton = CloneButton("CauseLinkButton", _actionRow, true, out _linkLabel);
            _linkButton.onClick.AddListener(() => OpenLink(_linkUrl));

            _noteText = NewText("PanelNote", _stack, CauseSmallFont, UiTheme.TextSecondary);
            _noteLinkButton = CloneButton("PanelNoteLink", _stack, true, out _noteLinkLabel);
            _noteLinkButton.onClick.AddListener(() => OpenLink(_noteLinkUrl));

            _detail = DetailToggle.Create(_stack, statusText, "CauseDetail", CauseSmallFont);
            if (_detail != null)
            {
                var le = _detail.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = barTrack != null ? barTrack.sizeDelta.x : 640f;   // 진행 바와 같은 폭 — 머리 줄이 바의 왼쪽 끝에 맞는다
                le.flexibleWidth = 0f;   // DetailToggle 안쪽 세로 묶음의 늘이기(1)가 새어 묶음 폭(900)으로 늘지 않게
                _detail.ExpandedChanged += on => { if (on) UserReading?.Invoke(); };
                _stackButtons.AddRange(_detail.GetComponentsInChildren<Button>(true));
            }

            _footnote = NewText("Footnote", _stack, CauseSmallFont, UiTheme.TextSecondary);
            _stackButtons.Add(_causeButton);
            _stackButtons.Add(_linkButton);
            _stackButtons.Add(_noteLinkButton);
            go.SetActive(false);
            return true;
        }

        /// <summary>가운데 정렬 가로 줄(높이 height) — 원인별 버튼과 링크를 나란히.</summary>
        private static RectTransform NewRow(string name, Transform parent, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(0f, height);
            var row = go.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = 24f;
            row.childControlWidth = false;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            return rt;
        }

        /// <summary>[서버 없이 시작]을 복제한 버튼(복제로 딸려 온 onClick은 버린다). link면 판을 투명하게(누르는 자리만)·글을 강조색으로. 처음엔 숨김.</summary>
        private Button CloneButton(string name, Transform parent, bool link, out TMP_Text label)
        {
            var go = Instantiate(continueButton.gameObject, parent, false);
            go.name = name;
            var button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            label = go.GetComponentInChildren<TMP_Text>(true);
            var size = go.AddComponent<LayoutElement>();   // 묶음에 바로 놓인 버튼(관리 패널 꺼짐 줄의 링크)의 크기 — 폭은 SetButton이 글에 맞춘다
            size.preferredHeight = CauseButtonHeight;
            size.flexibleWidth = 0f;
            size.flexibleHeight = 0f;
            if (link)
            {
                var plate = go.GetComponent<Image>();
                if (plate != null) plate.color = Color.clear;
                if (label != null) label.color = UiTheme.Accent;
            }
            go.SetActive(false);
            return button;
        }

        /// <summary>묶음 안 글 한 줄(가운데 정렬, 묶음 폭에서 줄 바꿈, 높이는 묶음이 글 높이로 정한다). 처음엔 숨김.</summary>
        private TMP_Text NewText(string name, Transform parent, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = statusText.font;
            t.fontSharedMaterial = statusText.fontSharedMaterial;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.richText = false;
            t.raycastTarget = false;
            go.SetActive(false);
            return t;
        }

        /// <summary>버튼 글을 쓰고 폭을 글에 맞춘다(최소 minWidth) — 글이 비면 숨긴다.</summary>
        private static void SetButton(Button button, TMP_Text label, string text, float minWidth, float pad)
        {
            if (button == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show && label != null)
            {
                label.text = text;
                float w = Mathf.Max(minWidth, Mathf.Ceil(label.GetPreferredValues(text).x) + pad);
                ((RectTransform)button.transform).sizeDelta = new Vector2(w, CauseButtonHeight);
                var size = button.GetComponent<LayoutElement>();
                if (size != null) size.preferredWidth = w;   // 묶음(세로)이 폭을 정할 때도 같은 폭
            }
            if (button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
        }

        /// <summary>글을 쓰고 보인다 — 비면 숨긴다.</summary>
        private static void SetText(TMP_Text t, string text)
        {
            if (t == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show) t.text = text;
            if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
        }

        /// <summary>원인별 버튼·링크가 둘 다 없으면 그 줄째 숨긴다(빈 줄이 자리를 차지하지 않게).</summary>
        private void SyncActionRow()
        {
            bool any = (_causeButton != null && _causeButton.gameObject.activeSelf) || (_linkButton != null && _linkButton.gameObject.activeSelf);
            if (_actionRow != null && _actionRow.gameObject.activeSelf != any) _actionRow.gameObject.SetActive(any);
        }

        /// <summary>관리 패널이 꺼져 있다는 줄과 그 링크를 숨긴다.</summary>
        private void HidePanelNote()
        {
            SetText(_noteText, "");
            SetButton(_noteLinkButton, _noteLinkLabel, "", 0f, LinkPad);
        }

        /// <summary>알파 0→1 페이드(FadeDuration). 코루틴으로 yield해서 끝을 기다린다.</summary>
        public IEnumerator FadeIn()
        {
            yield return Fade(0f, 1f);
        }

        /// <summary>불확정 루프를 멈추고 알파 1→0 페이드(끝값은 MinRenderedAlpha).</summary>
        public IEnumerator FadeOut()
        {
            StopIndeterminate();
            yield return Fade(1f, 0f);
        }

        /// <summary>렌더되는 프레임의 알파 하한 — 투명 창에서 CanvasGroup 알파가 정확히 0인 프레임은 화면 전체가 흰색으로
        /// 번쩍인다(2026-08-22 빌드 실측, WindowAnimator.MinRenderedAlpha와 같은 원인). 페이드아웃 끝도 0이 아니라 이 값에 둔다 —
        /// 바로 메인 씬으로 넘어가므로 눈에 띄지 않는다.</summary>
        private const float MinRenderedAlpha = 0.02f;

        /// <summary>rootGroup 알파를 from→to로 선형 보간한다 — 매 프레임 값은 MinRenderedAlpha 아래로 내려가지 않는다.</summary>
        private IEnumerator Fade(float from, float to)
        {
            float t = 0f;
            rootGroup.alpha = Mathf.Max(from, MinRenderedAlpha);
            while (t < FadeDuration)
            {
                t += Time.deltaTime;
                rootGroup.alpha = Mathf.Max(Mathf.Lerp(from, to, t / FadeDuration), MinRenderedAlpha);
                yield return null;
            }
            rootGroup.alpha = Mathf.Max(to, MinRenderedAlpha);
        }

        /// <summary>다운로드 라벨·메타 두 텍스트를 함께 켜고 끈다.</summary>
        private void SetDownloadMetaVisible(bool visible)
        {
            downloadLabel.gameObject.SetActive(visible);
            downloadMeta.gameObject.SetActive(visible);
        }

        /// <summary>확정 모드: fill을 좌측 고정, 폭 = trackWidth × progress.</summary>
        private void SetFill(float progress01)
        {
            float w = barTrack.rect.width;
            barFill.anchoredPosition = new Vector2(0f, 0f);
            barFill.sizeDelta = new Vector2(w * Mathf.Clamp01(progress01), barFill.sizeDelta.y);
        }

        /// <summary>불확정 루프 시작 — 이미 돌고 있으면 그대로(ShowLoading 반복 호출에 안전).</summary>
        private void StartIndeterminate()
        {
            if (_indeterminate != null) return;
            _indeterminate = StartCoroutine(IndeterminateLoop());
        }

        /// <summary>불확정 루프 정지 — 확정 바·실패·질문·페이드아웃 전에 부른다.</summary>
        private void StopIndeterminate()
        {
            if (_indeterminate == null) return;
            StopCoroutine(_indeterminate);
            _indeterminate = null;
        }

        /// <summary>불확정 모드: 40% 폭 조각이 좌→우로 흐르는 루프 (승인 목업의 slide 애니).</summary>
        private IEnumerator IndeterminateLoop()
        {
            float trackW = barTrack.rect.width;
            float fillW = trackW * IndeterminateFillRatio;
            barFill.sizeDelta = new Vector2(fillW, barFill.sizeDelta.y);
            float t = 0f;
            while (true)
            {
                t += Time.deltaTime / IndeterminateCycleSec;
                float x = Mathf.Lerp(-fillW, trackW, t % 1f);
                barFill.anchoredPosition = new Vector2(x, 0f);
                yield return null;
            }
        }
    }
}
