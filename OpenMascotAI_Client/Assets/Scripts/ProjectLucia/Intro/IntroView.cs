using System.Collections;
using ProjectLucia.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.Intro
{
    /// <summary>인트로 UI 표현 전담 — 로직 없음. 상태 텍스트·프로그레스 바(불확정↔확정)·
    /// 버튼 표시·페이드만 담당한다. 무엇을 언제 보여줄지는 IntroFlowController가 결정.</summary>
    public class IntroView : MonoBehaviour
    {
        [Header("Wiring (베이크가 결선)")]
        [SerializeField] private CanvasGroup rootGroup;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private RectTransform barTrack;
        [SerializeField] private RectTransform barFill;
        [SerializeField] private Image barFillImage;
        [SerializeField] private TMP_Text downloadLabel;   // 좌: "VAD 모델 내려받는 중"
        [SerializeField] private TMP_Text downloadMeta;    // 우: "47% · 8초 남음"
        [SerializeField] private GameObject buttonRow;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button continueButton;
        [SerializeField] private TMP_Text continueButtonLabel;

        public Button RetryButton => retryButton;
        public Button ContinueButton => continueButton;

        private const float FadeDuration = 0.3f;
        private const float IndeterminateFillRatio = 0.4f;
        private const float IndeterminateCycleSec = 1.4f;

        private Coroutine _indeterminate;

        /// <summary>불확정 바 + 상태 문구. 버튼·다운로드 메타는 숨긴다.</summary>
        public void ShowLoading(string status)
        {
            statusText.text = status;
            statusText.color = UiTheme.TextSecondary;
            barFillImage.color = UiTheme.Accent;
            SetDownloadMetaVisible(false);
            buttonRow.SetActive(false);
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
            SetFill(0f);
        }

        /// <summary>확정 바 진행률·메타 갱신 (0~1).</summary>
        public void SetDownloadProgress(float progress01, string meta)
        {
            SetFill(progress01);
            downloadMeta.text = meta;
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
            continueButtonLabel.text = continueLabel;
            buttonRow.SetActive(true);
        }

        public IEnumerator FadeIn()
        {
            yield return Fade(0f, 1f);
        }

        public IEnumerator FadeOut()
        {
            StopIndeterminate();
            yield return Fade(1f, 0f);
        }

        private IEnumerator Fade(float from, float to)
        {
            float t = 0f;
            rootGroup.alpha = from;
            while (t < FadeDuration)
            {
                t += Time.deltaTime;
                rootGroup.alpha = Mathf.Lerp(from, to, t / FadeDuration);
                yield return null;
            }
            rootGroup.alpha = to;
        }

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

        private void StartIndeterminate()
        {
            if (_indeterminate != null) return;
            _indeterminate = StartCoroutine(IndeterminateLoop());
        }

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
