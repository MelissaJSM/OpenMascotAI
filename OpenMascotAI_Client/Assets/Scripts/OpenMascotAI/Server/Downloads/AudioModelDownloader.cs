// ──────────────────────────────────────────────────────────────────────────────
// Server/Downloads/AudioModelDownloader.cs
// 메인 씬의 VAD 모델(silero_vad.onnx) 수동 다운로드 MonoBehaviour — 씬 버튼이 OnDownloadButtonClicked로 시작/중지하고,
// FileDownloadService.Download(HTTP GET + SHA1 검증)를 돌리며 진행 UI(슬라이더·퍼센트·남은 시간)를 갱신한다.
// 완료하면 MicrophoneRecord.CheckVadModel로 마이크 쪽에 알리고, DownloadBusyChanged로 SettingController가 UI를 잠근다.
// 저장 위치는 앱 폴더(StreamingAssets/Vad), 거기에 쓸 수 없으면 사용자 폴더(persistentDataPath/Vad) — VadModelLocation(D36).
// GameManager가 참조를 들고 있다. 서버와는 무관한 외부(Hugging Face) 다운로드. 메인 스레드 코루틴.
// 화면 글(소리·마이크 탭 '말 시작·끝 감지 파일' 카드, 캐릭터 앱 C4b — 스펙 2026-10-16 character-app-ui §3-4·§5): 버튼 [받기]·[받기 취소]·[다시 받기](관리 패널
// 다운로드 탭과 같은 말), 진행·실패 글은 해요체로 할 일까지. 카드의 보임(파일이 있으면 기본 보기에서 숨김)은 GUI/SettingsUi/VadCardView.
// EN: Manual VAD-model downloader for the main scene: scene button starts/cancels, runs FileDownloadService with
//     SHA1 verification, paints progress UI, then notifies MicrophoneRecord and raises DownloadBusyChanged so the
//     settings UI can lock. Downloads from Hugging Face, not from the app server. Main-thread coroutines.
// ──────────────────────────────────────────────────────────────────────────────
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

        // 저장 폴더 이름("Vad")·앱 폴더/사용자 폴더 선택은 Intro.VadModelLocation 한 곳에서 정한다 — MicrophoneRecord가 같은 규칙으로 읽는다(D36).

        /// <summary>다운로드 화면 패널(버튼·진행 UI의 루트). 완료 시 비활성화.</summary>
        [Header("UI References (UI 참조)")]
        [Tooltip("VAD 모델 다운로드 화면 패널")]
        [SerializeField] private GameObject vadDownloadScreen;
        /// <summary>다운로드 화면 패널 — PanelManager가 표시 여부를 판단할 때 읽는다.</summary>
        public GameObject VadDownloadScreen => vadDownloadScreen;

        /// <summary>진행 표시 UI 루트(씬 배선 보존 — 실제 조작은 _vadUI.StatusRoot로 한다).</summary>
        [Tooltip("VAD 다운로드 상태 표시 UI")]
        [SerializeField] private GameObject vadDownloadStatus;
        /// <summary>진행 표시 UI 루트.</summary>
        public GameObject VadDownloadStatus => vadDownloadStatus;

        /// <summary>음성 모델 목록 UI(씬 배선 보존).</summary>
        [Tooltip("음성 모델 리스트 UI")]
        [SerializeField] private GameObject voiceList;
        /// <summary>음성 모델 목록 UI.</summary>
        public GameObject VoiceList => voiceList;

        /// <summary>저장 파일명 — StreamingAssets/Vad/ 아래. MicrophoneRecord의 기대 파일명과 같아야 한다.</summary>
        [Header("File Names (파일명)")]
        [Tooltip("VAD 모델 파일명")]
        public string vadFileName = "silero_vad.onnx";

        // 코루틴 핸들
        private Coroutine _vadCoroutine;   // DownloadVadSetRoutine — null이면 다운로드 중 아님(버튼이 시작/중지 토글 판정에 쓴다)

        // 실행 중인 다운로드 서비스 핸들 (취소용 — Abort만, Dispose는 서비스 코루틴 소유)
        private FileDownloadService.Handle _handle;

        /// <summary>VAD 다운로드 진행 중 여부 — PanelManager의 UI 잠금 판정용.</summary>
        public bool IsDownloadBusy => _handle is { Done: false };

        /// <summary>
        /// 지난 받기가 진행 칸에 실패·취소 글을 남겼는가 — 받기를 시작하거나 다 받으면 지운다. 소리·마이크 탭을 다시 열 때 그 글을 숨기지 않게 카드(GUI/SettingsUi/VadCardView)가
        /// 본다(캐릭터 앱 C9 — C4b 검토 후속 M1: 전에는 탭을 다시 열면 받기 실패 이유가 사라졌다).
        /// </summary>
        public bool HasResultLine { get; private set; }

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

        // 다운로드 중인 파일
        private string _currentVadPath;   // 취소 시 지울 부분 파일의 전체 경로(앱 폴더 또는 사용자 폴더)

        // UI 구조체
        /// <summary>진행 UI 컴포넌트 묶음 — Awake가 vadDownloadScreen 아래 경로로 찾아 채운다. 각 항목은 null일 수 있어 Safe* 헬퍼로만 만진다.</summary>
        private struct DownloadUI
        {
            /// <summary>0~1 진행 슬라이더.</summary>
            public Slider ProgressBar;
            /// <summary>"12.3% (1/1)" 퍼센트·단계 텍스트.</summary>
            public TMP_Text PercentText;
            /// <summary>남은 시간·상태 문구("준비 중…", "무결성 검사 중…").</summary>
            public TMP_Text TimeRemainingText;
            /// <summary>시작/중지 버튼 라벨.</summary>
            public TMP_Text ButtonText;
            /// <summary>진행 UI 루트(다운로드 시작 시 활성화).</summary>
            public Transform StatusRoot;
        }

        private DownloadUI _vadUI;

        // 매니저 참조
        private MicrophoneRecord _microphoneRecord;   // 완료 후 CheckVadModel로 모델 재탐색을 시킨다

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>MicrophoneRecord 참조를 얻고 진행 UI 컴포넌트를 씬 경로(DownLoadStatus/…)로 찾아 둔다.</summary>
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

        /// <summary>비활성화 시 진행 중 다운로드를 중단한다(요청 Abort + 코루틴 정지).</summary>
        private void OnDisable()
        {
            CleanupAll();
        }

        /// <summary>파괴 시 진행 중 다운로드를 중단한다.</summary>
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
                    SafeSetUIError(_vadUI, Loc.T("실패"), Loc.T("받을 파일 정보가 없어요"));
                    HasResultLine = true;
                    return;
                }

                HasResultLine = false;   // 새 받기 — 지난 실패·취소 글은 진행 글이 덮는다
                _vadCoroutine = StartCoroutine(DownloadVadSetRoutine(downloadList));
            }
            else
            {
                CancelVadDownload();
            }
        }

        #endregion

        #region Download Routines (다운로드 루틴)

        /// <summary>파일 목록을 차례로 FileDownloadService.Download로 받으며 진행 UI를 갱신한다. 하나라도 실패하면 오류를 표시하고 멈춘다;
        /// 전부 성공하면 MicrophoneRecord에 알리고 다운로드 화면을 닫는다. 어느 경로든 끝에서 _handle을 비우고 NotifyBusy.</summary>
        private IEnumerator DownloadVadSetRoutine(List<(string fileName, string url, string sha1)> files)
        {
            for (int i = 0; i < files.Count; i++)
            {
                var (fileName, url, sha1) = files[i];
                string stepInfo = $"({i + 1}/{files.Count})";

                DebugLog.Verbose($"[DownloadSet] Starting {i + 1}/{files.Count}: {fileName}");

                SafeActivate(_vadUI.StatusRoot, true);
                SafeSetUIButton(_vadUI, Loc.T("받기 취소"));
                SafeSetProgress(_vadUI, 0f, $"0.0% {stepInfo}", Loc.T("준비하는 중…"));

                // 앱 폴더에 쓸 수 없으면(Program Files 등) 사용자 폴더에 받는다 — 읽는 쪽(MicrophoneRecord)도 두 곳을 본다(D36).
                string fullPath = Intro.VadModelLocation.WriteTarget(Application.streamingAssetsPath, Application.persistentDataPath, fileName,
                    dir => Intro.DirectoryProbe.CanWrite(dir, out _));
                _currentVadPath = fullPath;
                _handle = new FileDownloadService.Handle();
                var handle = _handle;
                NotifyBusy();

                yield return StartCoroutine(FileDownloadService.Download(
                    url, fullPath, sha1,
                    onPhase: phase =>
                    {
                        if (phase == FileDownloadService.Phase.Verifying)
                            SafeSetTime(_vadUI, Loc.T("받은 파일을 확인하는 중…"));
                    },
                    onProgress: (progress, elapsed) =>
                    {
                        float remaining = Intro.DownloadMath.EstimateRemainingSeconds(progress, elapsed);
                        SafeSetProgress(_vadUI, progress, $"{progress * 100f:F1}% {stepInfo}", Loc.F("{0:F1}초 남음", remaining));
                    },
                    handle));

                // 실패면 [다시 받기], 성공이면 [받기](곧 카드가 숨는다) — 관리 패널 다운로드 탭과 같은 말
                SafeSetUIButton(_vadUI, handle.Success ? Loc.T(OpenMascotAI.Settings.SettingsLayoutSpec.VadDownloadButton) : Loc.T("다시 받기"));

                if (!handle.Success)
                {
                    DebugLog.Verbose($"[DownloadSet] Failed at {fileName}: {handle.Error} ({handle.Kind})");
                    SafeSetUIError(_vadUI, Loc.T("실패"), FailureLabel(handle));
                    HasResultLine = true;   // 탭을 다시 열어도 이 글이 남는다(VadCardView — C4b 검토 후속 M1)
                    _vadCoroutine = null;
                    _handle = null;
                    NotifyBusy();
                    yield break;
                }

                SafeSetProgress(_vadUI, 1f, $"100% {stepInfo}", Loc.T("다 받았어요"));
            }

            // All success — 방금 받은 경로를 먼저 기록해 둔다(사용자 폴더에 받았으면 그쪽을 쓰게, VadModelLocation.Resolve가 우선한다)
            if (!string.IsNullOrEmpty(_currentVadPath)) OpenMascotAI.Settings.RuntimeState.VadModelPath = _currentVadPath;
            _microphoneRecord?.CheckVadModel();
            if (vadDownloadScreen != null) vadDownloadScreen.SetActive(false);
            _vadCoroutine = null;
            _handle = null;
            NotifyBusy();
        }

        #endregion

        #region Helper Methods (보조 메서드)

        /// <summary>
        /// 실패 표시 문구 — 사유별(A8 #17) 해요체 한 줄, 무슨 일인지 + 할 일(캐릭터 앱 C4b — 진행 칸 한 줄 폭 안). 전에는 그 밖의 실패가 "오류 발생"뿐이었다(C3이 넘긴 것) —
        /// 원문(handle.Error)은 DebugLog에 남는다. 쓰기 권한·디스크 공간 두 줄에도 할 일을 붙였다(C4b 검토 후속 M8, 캐릭터 앱 C9 — 앱 폴더·사용자 폴더 둘 다
        /// 쓸 수 없을 때만 쓰기 권한 실패가 난다, Intro/VadModelLocation).
        /// </summary>
        private static string FailureLabel(FileDownloadService.Handle handle)
        {
            switch (handle.Kind)
            {
                case Intro.DownloadFailureKind.Integrity: return Loc.T("받은 파일이 손상됐어요 — 다시 받아 주세요");
                case Intro.DownloadFailureKind.WriteDenied: return Loc.T("저장할 권한이 없어요 — 폴더 권한을 확인해 주세요");
                case Intro.DownloadFailureKind.DiskFull: return Loc.T("디스크 공간이 모자라요 — 비운 뒤 다시 받아 주세요");
                case Intro.DownloadFailureKind.Stalled: return Loc.T("받기가 멈췄어요 — 인터넷 연결을 확인해 주세요");
                case Intro.DownloadFailureKind.Network: return Loc.T("인터넷 연결을 확인해 주세요");
                default:
                    return handle.Error != null && handle.Error.Contains("SHA1") ? Loc.T("받은 파일이 손상됐어요 — 다시 받아 주세요")
                        : Loc.T("받지 못했어요 — 다시 받아 주세요");
            }
        }

        /// <summary>사용자 중지 — 요청 Abort·코루틴 정지 뒤 부분 파일을 지우고 UI를 "받기를 취소했어요"로 되돌린다.</summary>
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

            CancelAndReset(_currentVadPath, _vadUI);
        }

        /// <summary>취소 후 정리 — 받던 위치(앱 폴더 또는 사용자 폴더)의 부분 파일 삭제 + 진행 UI를 초기 상태로. 진행 칸 글은 낱말 둘("취소됨"·"중단됨") 대신
        /// 문장 하나(캐릭터 앱 C9 — 내 목소리 카드의 "취소됨"과 같은 손질).</summary>
        private void CancelAndReset(string fullPath, DownloadUI ui)
        {
            if (!string.IsNullOrEmpty(fullPath)) FileDownloadService.SafeDeleteFile(fullPath);

            SafeSetProgress(ui, 0f, "", Loc.T("받기를 취소했어요 — [받기]로 다시 받을 수 있어요"));
            HasResultLine = true;
            SafeSetUIButton(ui, Loc.T(OpenMascotAI.Settings.SettingsLayoutSpec.VadDownloadButton));
        }

        /// <summary>OnDisable/OnDestroy 공용 정리 — 요청 Abort·코루틴 정지만 하고 파일·UI는 건드리지 않는다.</summary>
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

        // 아래 Safe* 헬퍼는 씬에서 해당 UI가 빠져 있어도(참조 null) 다운로드 로직이 죽지 않게 하는 null 방어 래퍼다.

        /// <summary>대상이 있으면 활성/비활성.</summary>
        private static void SafeActivate(Transform t, bool active)
        {
            if (t == null) return;
            if (t.gameObject != null) t.gameObject.SetActive(active);
        }

        /// <summary>버튼 라벨("받기"/"받기 취소"/"다시 받기") 갱신.</summary>
        private static void SafeSetUIButton(DownloadUI ui, string text)
        {
            if (ui.ButtonText != null) ui.ButtonText.text = text;
        }

        /// <summary>슬라이더·퍼센트·시간 문구를 한 번에 갱신(progress는 0~1로 클램프).</summary>
        private static void SafeSetProgress(DownloadUI ui, float progress, string percent, string timeText)
        {
            if (ui.ProgressBar != null) ui.ProgressBar.value = Mathf.Clamp01(progress);
            if (ui.PercentText != null) ui.PercentText.text = percent;
            if (ui.TimeRemainingText != null) ui.TimeRemainingText.text = timeText;
        }

        /// <summary>실패 표시 — 퍼센트 자리에 "실패", 시간 자리에 사유.</summary>
        private static void SafeSetUIError(DownloadUI ui, string percentLabel, string timeLabel)
        {
            if (ui.PercentText != null) ui.PercentText.text = percentLabel;
            if (ui.TimeRemainingText != null) ui.TimeRemainingText.text = timeLabel;
        }

        /// <summary>시간/상태 문구만 갱신(무결성 검사 중 등).</summary>
        private static void SafeSetTime(DownloadUI ui, string timeText)
        {
            if (ui.TimeRemainingText != null) ui.TimeRemainingText.text = timeText;
        }

        #endregion
    }
}
