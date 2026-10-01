// ──────────────────────────────────────────────────────────────────────────────
// Intro/IntroView.cs
// 인트로 씬의 화면 조각(MonoBehaviour) — 상태 문구·진행 바(불확정 슬라이드/확정 채움)·다운로드 메타·버튼 행·페이드.
// 업데이트 질문 화면의 [변경 내용 보기]는 [그래도 시작] 버튼을 런타임에 복제해 버튼 행 아래에 둔다(A8 #14 — 씬은 그대로).
// 서버 준비 대기 화면은 같은 버튼 행에서 [재시도]만 숨기고 [그래도 시작]을 보인다(ShowWaiting, K3 후속).
// IntroFlowController만 부른다. 참조는 IntroSceneBaker가 결선한다.
// EN: Presentation-only MonoBehaviour for the intro scene (status text, indeterminate/determinate progress bar, buttons,
//     fade, a runtime-cloned "view release notes" link). Driven solely by IntroFlowController; references are wired by IntroSceneBaker.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.Intro
{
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
        [SerializeField] private TMP_Text downloadLabel;   // 좌: "VAD 모델 내려받는 중"
        /// <summary>다운로드 중 오른쪽 진행 메타.</summary>
        [SerializeField] private TMP_Text downloadMeta;    // 우: "47% · 8초 남음"
        /// <summary>버튼 두 개를 담는 행 — 실패/질문 화면에서만 활성.</summary>
        [SerializeField] private GameObject buttonRow;
        /// <summary>왼쪽 버튼(재시도 / 지금 업데이트).</summary>
        [SerializeField] private Button retryButton;
        /// <summary>오른쪽 버튼(그래도 시작 / 나중에).</summary>
        [SerializeField] private Button continueButton;
        /// <summary>오른쪽 버튼의 라벨 TMP(베이커가 직접 결선).</summary>
        [SerializeField] private TMP_Text continueButtonLabel;

        /// <summary>왼쪽 버튼 — 컨트롤러가 onClick을 결선한다.</summary>
        public Button RetryButton => retryButton;
        /// <summary>오른쪽 버튼 — 컨트롤러가 onClick을 결선한다.</summary>
        public Button ContinueButton => continueButton;

        private const float FadeDuration = 0.3f;              // 페이드 인/아웃 길이(초)
        private const float IndeterminateFillRatio = 0.4f;    // 불확정 모드 조각 폭 = 트랙의 40%
        private const float IndeterminateCycleSec = 1.4f;     // 불확정 조각이 좌→우로 한 번 지나가는 시간(초)

        private Coroutine _indeterminate;   // 불확정 루프 코루틴 — null이면 정지 상태
        private Button _notesButton;        // [변경 내용 보기] — 질문 화면에서 처음 쓸 때 [그래도 시작]을 복제해 만든다(A8 #14)
        private string _notesUrl;           // [변경 내용 보기]가 열 릴리스 페이지 주소(질문 화면마다 다시 정한다)

        /// <summary>[변경 내용 보기]로 브라우저를 열기 직전 — IntroFlowController가 창의 최상위를 먼저 내려, 뜬 브라우저가 인트로 위에 보이게 한다(K3 검토).</summary>
        public event System.Action NotesOpening;

        private const string NotesButtonName = "ReleaseNotesButton";   // 런타임 복제 오브젝트 이름
        private const float NotesButtonWidth = 300f, NotesButtonHeight = 48f, NotesButtonGap = 14f;   // 버튼 행 아래 자리

        /// <summary>불확정 바 + 상태 문구. 버튼·다운로드 메타는 숨긴다.</summary>
        public void ShowLoading(string status)
        {
            statusText.text = status;
            statusText.color = UiTheme.TextSecondary;
            barFillImage.color = UiTheme.Accent;
            SetDownloadMetaVisible(false);
            buttonRow.SetActive(false);
            SetNotesVisible(false);
            StartIndeterminate();
        }

        /// <summary>확정 바로 전환하고 다운로드 라벨 표시.</summary>
        public void ShowDownload(string label, string status)
        {
            StopIndeterminate();
            statusText.text = status;
            statusText.color = UiTheme.TextSecondary;
            barFillImage.color = UiTheme.Accent;
            downloadLabel.text = label;
            downloadMeta.text = "";
            SetDownloadMetaVisible(true);
            buttonRow.SetActive(false);
            SetNotesVisible(false);
            SetFill(0f);
        }

        /// <summary>확정 바 진행률·메타 갱신 (0~1).</summary>
        public void SetDownloadProgress(float progress01, string meta)
        {
            SetFill(progress01);
            downloadMeta.text = meta;
        }

        /// <summary>
        /// 서버 준비 대기(K3 후속) — 불확정 바 + 상태 문구에 [그래도 시작] 하나를 더한다. 최대 180초(+실패 화면 30초)를 기다리지 않고 건너뛸 수 있게.
        /// 실패 화면의 버튼 행을 그대로 쓰고 [재시도]만 숨긴다(기다리는 중이라 다시 시도할 것이 없다). 라벨은 승인 문구(새 문장 없음, G14).
        /// </summary>
        public void ShowWaiting(string status, string skipLabel)
        {
            ShowLoading(status);
            SetRetryVisible(false);
            continueButtonLabel.text = skipLabel;
            buttonRow.SetActive(true);
        }

        /// <summary>실패 상태 — danger 바 + 에러 문구 + 버튼 행 표시.</summary>
        public void ShowFailure(string message, string continueLabel)
        {
            StopIndeterminate();
            SetFill(1f);
            var dim = UiTheme.Danger; dim.a = 0.55f;
            barFillImage.color = dim;
            statusText.text = message;
            statusText.color = UiTheme.Danger;
            SetDownloadMetaVisible(false);
            SetRetryVisible(true);   // 서버 준비 대기 화면이 숨겼을 수 있다
            SetRetryLabel(Loc.T(DefaultRetryLabel));
            continueButtonLabel.text = continueLabel;
            buttonRow.SetActive(true);
            SetNotesVisible(false);
        }

        /// <summary>
        /// 두 버튼 질문 — primary(재시도 버튼 자리)·secondary(계속 버튼 자리). 바는 중립(비어 있음).
        /// notesUrl이 있으면 버튼 행 아래에 [변경 내용 보기]를 띄워 기본 브라우저로 연다(A8 #14 — 무엇이 바뀌는지 보고 업데이트를 고른다).
        /// </summary>
        public void ShowPrompt(string message, string primaryLabel, string secondaryLabel, string notesUrl = null)
        {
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

        /// <summary>오른쪽 버튼 라벨만 바꾼다 — 실패 화면의 자동 진행 카운트다운("그래도 시작 (27초)", D21).</summary>
        public void SetContinueLabel(string label)
        {
            if (continueButtonLabel != null) continueButtonLabel.text = label;
        }

        /// <summary>
        /// 화면 좌표가 지금 누를 수 있는 곳(버튼 행·[변경 내용 보기]) 위인가 — 인트로의 클릭 투과 판정(D21). 그 밖은 바탕화면으로 클릭이 지나간다.
        /// 인트로 캔버스는 Screen Space Overlay라 카메라는 null.
        /// </summary>
        public bool IsPointerOverInteractive(Vector2 screenPos)
        {
            if (buttonRow != null && buttonRow.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)buttonRow.transform, screenPos, null)) return true;
            return _notesButton != null && _notesButton.gameObject.activeInHierarchy &&
                   RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_notesButton.transform, screenPos, null);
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
        /// 열기 전에 NotesOpening을 알린다 — 브라우저가 뜬 뒤에 최상위를 내리면 HWND_NOTOPMOST가 우리 창을 그 위에 둔다.</summary>
        private void OpenNotes()
        {
            if (!UpdateFlowModel.IsOpenableNotesUrl(_notesUrl)) return;
            NotesOpening?.Invoke();
            Application.OpenURL(_notesUrl.Trim());
        }

        /// <summary>상태 문구만 갱신(바·버튼 유지) — 다운로드 뒤 검증·압축 해제 단계용.</summary>
        public void SetStatus(string status)
        {
            statusText.text = status;
        }

        private const string DefaultRetryLabel = "재시도";   // loc-key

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
