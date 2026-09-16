using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.GUI;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Server.Downloads
{
    /// <summary>
    /// VAD 모델 파일을 다운로드하고 관리하는 클래스입니다.
    /// 다운로드 진행 상황을 UI에 표시하고, 파일 무결성(SHA1)을 검증합니다.
    /// (구 클라 전사 모델 다운로드는 서버 ASR 전환으로 삭제됨)
    /// </summary>
    public class AudioModelDownloader : MonoBehaviour
    {
        #region Constants & Fields (상수 및 필드)

        private const string VadFolder = "Vad";

        [Header("UI References (UI 참조)")]
        [Tooltip("VAD 모델 다운로드 화면 패널")]
        [SerializeField] private GameObject vadDownloadScreen;
        public GameObject VadDownloadScreen => vadDownloadScreen;

        [Tooltip("VAD 다운로드 상태 표시 UI")]
        [SerializeField] private GameObject vadDownloadStatus;
        public GameObject VadDownloadStatus => vadDownloadStatus;

        [Tooltip("음성 모델 리스트 UI")]
        [SerializeField] private GameObject voiceList;
        public GameObject VoiceList => voiceList;

        [Header("File Names (파일명)")]
        [Tooltip("VAD 모델 파일명")]
        public string vadFileName = "silero_vad.onnx";

        // 코루틴 핸들
        private Coroutine _vadCoroutine;

        // 실행 중인 다운로드 서비스 핸들 (취소용 — Abort만, Dispose는 서비스 코루틴 소유)
        private FileDownloadService.Handle _handle;

        /// <summary>VAD 다운로드 진행 중 여부 — PanelManager의 UI 잠금 판정용.</summary>
        public bool IsDownloadBusy => _handle is { Done: false };

        /// <summary>IsDownloadBusy가 바뀔 때 발화(시작 true / 완료·실패·취소 false). 메인 스레드.
        /// SettingController가 구독해 DataDownLoadLock을 1회 호출한다(구 매 프레임 폴링 대체).</summary>
        public event System.Action<bool> DownloadBusyChanged;
        private bool _lastBusyNotified;

        /// <summary>_handle 대입 직후마다 호출 — busy 전이가 있을 때만 이벤트.</summary>
        private void NotifyBusy()
        {
            bool busy = IsDownloadBusy;
            if (busy == _lastBusyNotified) return;
            _lastBusyNotified = busy;
            DownloadBusyChanged?.Invoke(busy);
        }

        // 다운로드 중인 파일명
        private string _currentVadFileName;

        // UI 구조체
        private struct DownloadUI
        {
            public Slider ProgressBar;
            public TMP_Text PercentText;
            public TMP_Text TimeRemainingText;
            public TMP_Text ButtonText;
            public Transform StatusRoot;
        }

        private DownloadUI _vadUI;

        // 매니저 참조
        private MicrophoneRecord _microphoneRecord;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        private void Awake()
        {
            // 매니저 참조 가져오기
            _microphoneRecord = GameManager.Instance.MicrophoneRecord;

            // VAD UI 초기화
            var vs = vadDownloadScreen.transform;
            _vadUI.StatusRoot = vs.Find("DownLoadStatus");
            _vadUI.ProgressBar = vs.Find("DownLoadStatus/DownLoadSlider").GetComponent<Slider>();
            _vadUI.PercentText = vs.Find("DownLoadStatus/DownLoadTextPercent").GetComponent<TMP_Text>();
            _vadUI.TimeRemainingText = vs.Find("DownLoadStatus/DownLoadTime").GetComponent<TMP_Text>();
            _vadUI.ButtonText = vs.Find("DownLoadButton/DownLoadButtonText").GetComponent<TMP_Text>();
        }

        private void OnDisable()
        {
            CleanupAll();
        }

        private void OnDestroy()
        {
            CleanupAll();
            // 미사용 에셋 회수는 GameManager.OnDestroy 1회로 통합(Task 17-3)
        }

        #endregion

        #region Public Methods (공개 메서드)
        
        /// <summary>
        /// 다운로드 버튼 클릭 시 호출됩니다.
        /// </summary>
        /// <param name="isLegacyAsr">구 클라 전사 모델 버튼 잔재 — 씬의 VAD 다운로드 버튼이 bool 인자로 호출 —
        /// 구 전사 버튼(true 호출자)은 씬에서 제거됨, 시그니처는 결선 보존.
        /// true(구 전사 모델 다운로드)는 서버 ASR 전환으로 무시한다. false면 VAD 모델 다운로드.</param>
        public void OnDownloadButtonClicked(bool isLegacyAsr)
        {
            if (isLegacyAsr) return;

            if (_vadCoroutine == null)
            {
                // ASV 제거로 voxceleb.onnx 다운로드는 삭제 — silero VAD만 받는다
                var downloadList = new List<(string fileName, string url, string sha1)>();

                if (!string.IsNullOrEmpty(DownloadUrl.VadUrl) &&
                    !string.IsNullOrEmpty(DownloadSha1.VadExpectedSHA1))
                {
                    downloadList.Add((vadFileName, DownloadUrl.VadUrl, DownloadSha1.VadExpectedSHA1));
                }

                if (downloadList.Count == 0)
                {
                    DebugLog.Verbose("VAD URL/SHA1이 설정되지 않았습니다.");
                    SafeSetUIError(_vadUI, Loc.T("실패"), Loc.T("모델 정보 없음"));
                    return;
                }

                _vadCoroutine = StartCoroutine(DownloadVadSetRoutine(downloadList));
            }
            else
            {
                CancelVadDownload();
            }
        }

        #endregion

        #region Download Routines (다운로드 루틴)

        private IEnumerator DownloadVadSetRoutine(List<(string fileName, string url, string sha1)> files)
        {
            for (int i = 0; i < files.Count; i++)
            {
                var (fileName, url, sha1) = files[i];
                _currentVadFileName = fileName;
                string stepInfo = $"({i + 1}/{files.Count})";

                DebugLog.Verbose($"[DownloadSet] Starting {i + 1}/{files.Count}: {fileName}");

                SafeActivate(_vadUI.StatusRoot, true);
                SafeSetUIButton(_vadUI, Loc.T("중지"));
                SafeSetProgress(_vadUI, 0f, $"0.0% {stepInfo}", Loc.T("준비 중..."));

                string fullPath = Path.Combine(Application.streamingAssetsPath, VadFolder, fileName);
                _handle = new FileDownloadService.Handle();
                var handle = _handle;
                NotifyBusy();

                yield return StartCoroutine(FileDownloadService.Download(
                    url, fullPath, sha1,
                    onPhase: phase =>
                    {
                        if (phase == FileDownloadService.Phase.Verifying)
                            SafeSetTime(_vadUI, Loc.T("무결성 검사 중..."));
                    },
                    onProgress: (progress, elapsed) =>
                    {
                        float remaining = Intro.DownloadMath.EstimateRemainingSeconds(progress, elapsed);
                        SafeSetProgress(_vadUI, progress, $"{progress * 100f:F1}% {stepInfo}", Loc.F("{0:F1}초 남음", remaining));
                    },
                    handle));

                SafeSetUIButton(_vadUI, Loc.T("다운로드"));

                if (!handle.Success)
                {
                    DebugLog.Verbose($"[DownloadSet] Failed at {fileName}: {handle.Error}");
                    SafeSetUIError(_vadUI, Loc.T("실패"), handle.Error != null && handle.Error.Contains("SHA1") ? Loc.T("무결성 오류") : Loc.T("오류 발생"));
                    _vadCoroutine = null;
                    _handle = null;
                    NotifyBusy();
                    yield break;
                }

                SafeSetProgress(_vadUI, 1f, $"100% {stepInfo}", Loc.T("완료 (검증됨)"));
            }

            // All success
            _microphoneRecord?.CheckVadModel();
            if (vadDownloadScreen != null) vadDownloadScreen.SetActive(false);
            _vadCoroutine = null;
            _handle = null;
            NotifyBusy();
        }

        #endregion

        #region Helper Methods (보조 메서드)

        private void CancelVadDownload()
        {
            // Abort만 한다 — Dispose는 서비스 코루틴(FileDownloadService.Download) 소유.
            // 여기서 Dispose까지 하면 다음 프레임 서비스 코루틴이 폐기된 요청의
            // responseCode/result/error를 읽다가 예외로 죽어 Handle.Done이 영원히 false가 된다.
            _handle?.Cancel();
            _handle = null;
            NotifyBusy();

            if (_vadCoroutine != null)
            {
                StopCoroutine(_vadCoroutine);
                _vadCoroutine = null;
            }

            CancelAndReset(VadFolder, _currentVadFileName, _vadUI);
        }

        private void CancelAndReset(string folderName, string fileName, DownloadUI ui)
        {
            string folder = Path.Combine(Application.streamingAssetsPath, folderName);
            string fullPath = Path.Combine(folder, fileName);
            FileDownloadService.SafeDeleteFile(fullPath);

            SafeSetProgress(ui, 0f, Loc.T("취소됨"), Loc.T("중단됨"));
            SafeSetUIButton(ui, Loc.T("다운로드"));
        }

        private void CleanupAll()
        {
            // CancelVadDownload와 동일한 이유로 Abort만 — Dispose 금지 (소유권은 서비스 코루틴).
            _handle?.Cancel();
            _handle = null;
            NotifyBusy();

            if (_vadCoroutine != null)
            {
                StopCoroutine(_vadCoroutine);
                _vadCoroutine = null;
            }
        }

        #endregion

        #region UI Helper Methods (UI 보조 메서드)

        private static void SafeActivate(Transform t, bool active)
        {
            if (t == null) return;
            if (t.gameObject != null) t.gameObject.SetActive(active);
        }

        private static void SafeSetUIButton(DownloadUI ui, string text)
        {
            if (ui.ButtonText != null) ui.ButtonText.text = text;
        }

        private static void SafeSetProgress(DownloadUI ui, float progress, string percent, string timeText)
        {
            if (ui.ProgressBar != null) ui.ProgressBar.value = Mathf.Clamp01(progress);
            if (ui.PercentText != null) ui.PercentText.text = percent;
            if (ui.TimeRemainingText != null) ui.TimeRemainingText.text = timeText;
        }

        private static void SafeSetUIError(DownloadUI ui, string percentLabel, string timeLabel)
        {
            if (ui.PercentText != null) ui.PercentText.text = percentLabel;
            if (ui.TimeRemainingText != null) ui.TimeRemainingText.text = timeLabel;
        }

        private static void SafeSetTime(DownloadUI ui, string timeText)
        {
            if (ui.TimeRemainingText != null) ui.TimeRemainingText.text = timeText;
        }

        #endregion
    }
}
