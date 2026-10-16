// ──────────────────────────────────────────────────────────────────────────────
// Intro/IntroFlowController.cs
// 인트로 씬의 오케스트레이터(MonoBehaviour) — Start에서 코루틴 Run 하나를 띄워 설정 로드 → 업데이트 확인 → 서버 /health
// → VAD 확보 → MainScene 순으로 진행한다. 화면은 IntroView, 판정·문구는 IntroFlowModel/UpdateFlowModel,
// 네트워크·파일은 UpdateChecker/FileDownloadService에 위임한다. 인트로 씬에 베이크된 유일한 로직 컴포넌트.
// 서버가 준비 중(503 warming_up)이면 2초 간격으로 최대 180초 기다리고(그 사이 일시 실패는 연속 2회까지 참는다 — 대기 화면의 [그래도 시작]으로
// 건너뛸 수 있다, K3 후속), 서버 실패 화면은 30초 뒤 자동으로 "그래도 시작"한다(D21). 질문 화면의 [변경 내용 보기]를 누르면 답할 때까지 창 최상위를 내린다(브라우저가 위에 보이게).
// 인트로 동안 버튼 밖은 클릭 투과다 — 포인터가 버튼 위일 때만 창이 클릭을 받는다(Update의 클릭 게이트).
// 설정을 읽자마자 그래픽 설정의 프레임 상한(수직 동기·목표 fps)을 적용한다 — 메인 씬 전에는 그래픽 탭 적용이 없다(K4 검토).
// EN: MonoBehaviour that drives the intro scene as one coroutine (settings → update check → server health → VAD → MainScene).
//     Rendering goes through IntroView; decisions live in IntroFlowModel/UpdateFlowModel; I/O in UpdateChecker/FileDownloadService.
//     Waits for a warming-up server, auto-continues the server failure screen, and keeps the window click-through outside the buttons;
//     drops HWND_TOPMOST while the release notes opened from a prompt are being read.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using OpenMascotAI.Windows;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Localization;
using OpenMascotAI.Server.Downloads;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.Intro
{
    /// <summary>인트로 오케스트레이터 — 체크 단계를 순서대로 실행하는 코루틴 1개를 소유한다.
    /// 흐름: 페이드인 → 설정 로드(앱 폴더 쓰기 가능 확인) → 업데이트 확인(새 버전이면 묻고, 동의 시 내려받아 적용 모드로 재기동)
    /// → 서버 /health(준비 중이면 기다림) → VAD 확보(없음/손상 시 자동 다운로드, 앱 폴더에 못 쓰면 사용자 폴더) → 페이드아웃 → MainScene.
    /// 실패 시 멈춰서 [재시도]/[그래도 시작]을 기다린다 — 서버 실패만 30초 뒤 자동으로 [그래도 시작](메인 씬이 어차피 다시 접속한다).
    /// 문구·전이는 IntroFlowModel, 다운로드는 FileDownloadService에 위임.</summary>
    public class IntroFlowController : MonoBehaviour
    {
        /// <summary>인트로 화면 표현 컴포넌트 — 문구·바·버튼은 전부 이것을 통해 그린다.</summary>
        [Header("Wiring (베이크가 결선)")]
        [SerializeField] private IntroView view;
        /// <summary>투명 창 관리자 — 첫 프레임 뒤 클릭 투과 게이트가 창 스타일을 바꾸는 데 쓴다.</summary>
        [SerializeField] private TransparentApp transparentApp;

        /// <summary>StreamingAssets/Vad/ 아래 VAD 모델 파일명.</summary>
        [Header("VAD")]
        [SerializeField] private string vadFileName = "silero_vad.onnx";

        /// <summary>/health 요청 타임아웃(초) — 선행 검사 대기 기한도 이 값+2초.</summary>
        private const int HealthTimeoutSec = 3;

        /// <summary>실패/질문 화면에서 사용자가 누른 버튼 — Retry는 왼쪽(재시도/지금 업데이트), Continue는 오른쪽(그래도 시작/나중에).</summary>
        private enum Decision { None, Retry, Continue }
        private Decision _decision;   // 버튼 리스너가 쓰고 Run 코루틴이 WaitUntil로 읽는다

        /// <summary>한 단계의 결과 — 실패면 실패 종류(문구·자동 진행 여부)와 다운로드·업데이트 실패 사유(A8 #17).</summary>
        private sealed class StepOutcome
        {
            /// <summary>단계 성공 여부.</summary>
            public bool Ok = true;
            /// <summary>실패 종류 — None이면 단계의 기본 실패(IntroFlowModel.FailureFor).</summary>
            public IntroFailure Failure;
            /// <summary>다운로드·업데이트 실패 사유(서버 실패는 None).</summary>
            public DownloadFailureKind Kind;
            /// <summary>성공 결과.</summary>
            public static StepOutcome Success() => new StepOutcome();
            /// <summary>실패 결과.</summary>
            public static StepOutcome Fail(IntroFailure failure, DownloadFailureKind kind = DownloadFailureKind.None)
                => new StepOutcome { Ok = false, Failure = failure, Kind = kind };
        }

        /// <summary>서버 헬스체크 선행 결과 — UpdateCheck 단계 시작 시 함께 띄우고 ServerHealth 단계가 소비한다(서로 독립).
        /// UpdateCheck를 재시도하면 Begin()으로 세대가 바뀌어 이전 검사의 늦은 결과는 버려진다(순차 실행과 같은 '업데이트 뒤의 최신 상태').</summary>
        private readonly PrefetchSlot<ServerHealthStatus> _healthPrefetch = new PrefetchSlot<ServerHealthStatus>();

        /// <summary>클릭 투과 게이트가 동작 중인가 — 페이드인 뒤부터(그 전에는 창 스타일을 건드리지 않는다).</summary>
        private bool _clickGateActive;

        /// <summary>창 최상위 판정 — [변경 내용 보기]를 누르면 내리고, 질문에 답하면 되돌린다(K3 검토).</summary>
        private readonly IntroTopmostRule _topmost = new IntroTopmostRule();

        /// <summary>두 버튼을 _decision 갱신에 결선하고, [변경 내용 보기] 직전 알림을 받는다.</summary>
        private void Awake()
        {
            // 버튼 배선은 코드에서 — 퍼시스턴트 리스너 베이크 금지 (5차 공사 원칙)
            view.RetryButton.onClick.AddListener(() => _decision = Decision.Retry);
            view.ContinueButton.onClick.AddListener(() => _decision = Decision.Continue);
            view.NotesOpening += OnNotesOpening;
        }

        /// <summary>[변경 내용 보기] 알림을 푼다(씬 전환으로 둘 다 사라지지만 짝을 맞춘다).</summary>
        private void OnDestroy()
        {
            if (view != null) view.NotesOpening -= OnNotesOpening;
        }

        /// <summary>[변경 내용 보기]로 브라우저를 열기 직전 — 최상위를 내려 브라우저가 인트로(최상위 전체 화면·어둠막) 위에 보이게 한다.</summary>
        private void OnNotesOpening()
        {
            if (_topmost.OnNotesOpened()) ApplyTopmost();
        }

        /// <summary>질문에 답한 뒤 — 내려 둔 최상위를 되돌린다(내린 적 없으면 아무것도 안 한다).</summary>
        private void RestoreTopmostAfterPrompt()
        {
            if (_topmost.OnPromptAnswered()) ApplyTopmost();
        }

        /// <summary>최상위 판정을 창에 적용한다 — Topmost를 바꾸고 SetWindows로 Z순서·투과 스타일을 다시 맞춘다.</summary>
        private void ApplyTopmost()
        {
            if (transparentApp == null) return;
            transparentApp.Topmost = _topmost.Topmost;
            transparentApp.SetWindows();
        }

        /// <summary>인트로 흐름 코루틴을 띄운다(한 번).</summary>
        private void Start()
        {
            StartCoroutine(Run());
        }

        /// <summary>
        /// 클릭 투과 게이트(D21) — 포인터가 버튼(실패·질문 화면의 버튼 행, [변경 내용 보기]) 위일 때만 창이 클릭을 받고, 그 밖은 바탕화면으로 지나간다.
        /// 전에는 인트로 동안 창이 그 모니터의 클릭을 전부 가로채, 서버를 기다리며 실패 화면에 멈추면 화면 전체가 막혔다. 바뀔 때만 창 스타일을 고친다.
        /// 커서 위치는 메인 씬의 클릭 투과와 같은 Legacy Input(투과 중에도 갱신된다).
        /// </summary>
        private void Update()
        {
            if (!_clickGateActive || transparentApp == null || view == null) return;
            bool interactive = view.IsPointerOverInteractive(Input.mousePosition);
            if (transparentApp.Toggle == interactive) return;
            transparentApp.Toggle = interactive;
            transparentApp.SetWindows();
        }

        /// <summary>
        /// 저장된 그래픽 설정의 프레임 상한(수직 동기·목표 fps)을 인트로에도 적용한다(K4 검토). 목표 fps를 정하는 곳은 GraphicsApplier뿐이고
        /// 그래픽 탭 전체 적용은 메인 씬 부트스트랩에서만 돌아, 인트로는 독립 실행형 기본 품질 레벨(Medium — 수직 동기 0)로 서버 준비 대기
        /// (최대 180초) 동안 제한 없이 그렸다. 품질 레벨·AA·카메라·후처리 레이어는 메인 씬 몫이라 건드리지 않는다.
        /// </summary>
        private static void ApplyFrameCap()
        {
            var gfx = S.Current != null ? S.Current.graphics : null;
            if (gfx == null) return;
            GraphicsApplier.ApplyFramePacing(GraphicsPresetLibrary.Resolve(GraphicsPresetLibrary.LoadDefault(), gfx), gfx.frameLimit);
        }

        /// <summary>기동 타임라인 표식 — PerfProbe.Startup(절대 ms = 프로세스 기동 기준). 측정 전용, 흐름에 영향 없음.</summary>
        private static void MarkStartup(string label) => PerfProbe.Startup.Mark(label, Time.realtimeSinceStartupAsDouble * 1000.0);
        /// <summary>단계 → 기동 타임라인 표식 이름(settings/update_check/health/vad). 실패면 호출부가 "_fail"을 붙인다.</summary>
        private static string StepLabel(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => "settings",
            IntroStep.UpdateCheck => "update_check",
            IntroStep.ServerHealth => "health",
            IntroStep.VadEnsure => "vad",
            _ => step.ToString().ToLowerInvariant(),
        };

        /// <summary>인트로 본 흐름 — 언어 적용·페이드인 뒤 IntroStep을 Done까지 돌린다. 단계가 실패하면 사유별 실패 화면을 띄우고
        /// [재시도](같은 단계 재실행) 또는 [그래도 시작](다음 단계로)을 기다린다(서버 실패는 30초 뒤 자동 [그래도 시작]). 끝나면 페이드아웃 후 MainScene을 비동기 로드.
        /// 업데이트를 적용하는 경우 RunUpdateCheck 안에서 프로세스가 종료되므로 여기로 돌아오지 않는다.</summary>
        private IEnumerator Run()
        {
            // 첫 로딩 문구부터 고른 언어로 — 언어를 맞추고 인트로 씬에 구운 텍스트를 번역한다(스펙 2026-09-15 ui-i18n §4-3·§4-5)
            SaveController.EnsureSettingsLoaded();
            ApplyFrameCap();
            OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(gameObject.scene);
            OpenMascotAI.GUI.Localize.LocDebugProbe.EnsureInstalled();
            yield return view.FadeIn();
            MarkStartup("fade_in");

            // 창 스타일: 프레임 ≥1 시점이라 TransparentApp.Start(_hWnd 초기화)가 끝났음이 보장된다.
            // 클릭 투과로 시작하고(D21) 포인터가 버튼 위에 오면 Update의 게이트가 클릭 가능으로 바꾼다 — 실패 화면 버튼은 그대로 누를 수 있다.
            transparentApp.Toggle = false;
            transparentApp.SetWindows();
            _clickGateActive = true;

            var step = IntroStep.LoadSettings;
            while (step != IntroStep.Done)
            {
                view.ShowLoading(IntroFlowModel.StatusText(step));

                StepOutcome outcome = StepOutcome.Success();
                switch (step)
                {
                    case IntroStep.LoadSettings:
                        SaveController.EnsureSettingsLoaded();
                        ProbeAppFolder();
                        break;
                    case IntroStep.UpdateCheck:
                        // 헬스체크는 업데이트 확인과 독립(설정만 필요) — 같은 프레임에 먼저 띄워 두고 ServerHealth 단계에서 결과만 받는다.
                        // 실패 판정·UI 순서는 단계 순서 그대로(업데이트 실패가 먼저, 서버 실패는 그 다음) — 표식 update_check는
                        // 병렬 구간 전체, health는 남은 대기(대개 0ms)를 뜻한다.
                        BeginHealthPrefetch();
                        yield return RunUpdateCheck(r => outcome = r);
                        break;
                    case IntroStep.ServerHealth:
                        yield return WaitForServer(r => outcome = r);
                        break;
                    case IntroStep.VadEnsure:
                        yield return EnsureVadModel(r => outcome = r);
                        break;
                }

                MarkStartup(outcome.Ok ? StepLabel(step) : StepLabel(step) + "_fail");
                if (!outcome.Ok)
                {
                    var failure = outcome.Failure != IntroFailure.None ? outcome.Failure : IntroFlowModel.FailureFor(step);
                    string continueLabel = IntroFlowModel.ContinueLabel(failure);
                    view.ShowFailure(IntroFlowModel.FailureText(failure, outcome.Kind), continueLabel);
                    _decision = Decision.None;
                    // 접속 토큰 거부도 같다 — 토큰은 메인 씬의 설정 창 서버 탭에서 고치므로 실패 화면에 멈춰 있을 이유가 없다(보안 S2 2단계).
                    if (failure == IntroFailure.Server || failure == IntroFailure.ServerNotReady || failure == IntroFailure.AccessDenied)
                        yield return CountdownToContinue(continueLabel);   // D21 — 자동 실행 때 실패 화면에 멈춰 있지 않게
                    else
                        yield return new WaitUntil(() => _decision != Decision.None);
                    if (_decision == Decision.Retry) continue; // 실패한 단계부터 재개
                    // Continue: 성능 저하 상태로 진입 — 플래그는 각 단계가 이미 false로 기록함
                }

                step = IntroFlowModel.Next(step);
            }

            view.ShowLoading(IntroFlowModel.StatusText(IntroStep.Done));
            yield return view.FadeOut();
            MarkStartup("fade_out");
            SceneManager.LoadSceneAsync("MainScene");
        }

        /// <summary>
        /// 서버 실패 화면의 자동 진행(D21) — 버튼을 누르지 않으면 AutoContinueSec 뒤 [그래도 시작]을 고른다. 남은 초를 [그래도 시작] 라벨에 붙여 보여 준다.
        /// 그 사이 버튼을 누르면 그 선택을 따른다. 메인 씬은 서버에 어차피 다시 접속하므로 기다려 봐야 얻는 것이 없다.
        /// </summary>
        private IEnumerator CountdownToContinue(string continueLabel)
        {
            float until = Time.realtimeSinceStartup + IntroFlowModel.AutoContinueSec;
            int shown = -1;
            while (_decision == Decision.None)
            {
                int remaining = Mathf.CeilToInt(until - Time.realtimeSinceStartup);
                if (remaining <= 0)
                {
                    DebugLog.Verbose("[Intro] 서버 실패 화면 — 자동으로 그래도 시작");
                    _decision = Decision.Continue;
                    break;
                }
                if (remaining != shown)
                {
                    shown = remaining;
                    view.SetContinueLabel(IntroFlowModel.CountdownLabel(continueLabel, remaining));
                }
                yield return null;
            }
            view.SetContinueLabel(continueLabel);
        }

        /// <summary>
        /// 앱 폴더(exe 옆)에 쓸 수 있는지 한 번 확인한다(A8 #17) — 못 쓰면(Program Files 등) 업데이트·VAD 저장이 막히므로 메인 씬이 기동 뒤 한 번 알린다
        /// (RuntimeState.AppDirReadOnly → UiRuntimeBootstrap의 안내 대기열). VAD는 이때 사용자 폴더로 받는다(EnsureVadModel).
        /// </summary>
        private static void ProbeAppFolder()
        {
            if (Application.isEditor) { RuntimeState.AppDirReadOnly = false; return; }   // 에디터의 '앱 폴더'는 프로젝트 루트 — 알릴 대상이 아니다
            bool writable = DirectoryProbe.CanWrite(UpdateChecker.AppDir, out var kind);
            RuntimeState.AppDirReadOnly = !writable;
            if (!writable) Debug.LogWarning($"[Intro] 앱 폴더에 쓸 수 없음({kind}): {UpdateChecker.AppDir} — 업데이트 불가, VAD는 사용자 폴더로");
        }

        /// <summary>업데이트 확인(스펙 §2). 확인 실패·오프라인·최신·건너뛴 버전 → 조용히 통과.
        /// 새 버전이면 [지금 업데이트]/[나중에]([변경 내용 보기]로 릴리스 페이지 링크, A8 #14) — 나중에는 그 태그를 기억해 다시 묻지 않는다.
        /// 지금 업데이트 뒤의 실패만 사유와 함께 실패 → 사유별 실패 화면([재시도]=이 단계 재실행, [그래도 시작]=업데이트 없이 부팅).
        /// 검증할 수단(sha256 사이드카·자산 digest·크기)이 하나도 없는 릴리스는 받기 전에 한 번 더 묻는다(D36).
        /// settings.json을 못 읽은 세션(폴백)은 건너뛴다 — 기본값이라 [나중에]로 건너뛴 버전도 다시 묻는다(K2 검토 후속).
        /// 성공하면 적용 모드 프로세스를 띄우고 현 프로세스를 종료한다(이 코루틴은 돌아오지 않는다).
        /// 설정창 [지금 업데이트] → pendingTag → 재시작 뒤 프롬프트 없이 진행(ShouldAutoProceed).</summary>
        private IEnumerator RunUpdateCheck(System.Action<StepOutcome> onDone)
        {
            string appDir = UpdateChecker.AppDir;
            UpdateChecker.CleanupLeftovers(appDir);   // 직전 업데이트의 _update/ 잔재 (apply.log → update-last.log)

            if (S.LoadedFromFallback)
            {
                DebugLog.Verbose("[Intro] settings.json을 못 읽은 세션 — 업데이트 확인 건너뜀(건너뛴 버전 기록을 모른다)");
                onDone(StepOutcome.Success()); yield break;
            }

            var u = S.Current.update;
            // [지금 업데이트](설정창)가 남긴 태그 — 소비 즉시 비운다(실패해도 다음 부팅에 자동 재시도하지 않음)
            string pending = u.pendingTag ?? "";
            if (pending.Length > 0)
            {
                u.pendingTag = "";
                // 표식 소비는 자동 기록(SaveAuto, D22) — 못 읽은 세션이면 건너뛴다(그 세션의 pendingTag는 기본값 ""라 여기 오지도 않는다).
                if (!S.SaveAuto()) DebugLog.Verbose("[Intro] pendingTag 소비 저장 실패 — 다음 부팅에 한 번 더 자동 진행될 수 있다");
            }

            if (!u.checkOnStartup && pending.Length == 0) { onDone(StepOutcome.Success()); yield break; }
            // 에디터: 프로젝트 루트가 '앱 폴더'가 되므로 override를 일부러 준 경우에만 흐름을 태운다(적용 단계는 아래서 차단).
            bool overrideActive = !string.IsNullOrWhiteSpace(u.feedUrlOverride);
            if (Application.isEditor && !overrideActive) { onDone(StepOutcome.Success()); yield break; }

            ReleaseInfo info = null; string err = null;
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), overrideActive, (i, e) => { info = i; err = e; });
            if (info == null)
            {
                DebugLog.Verbose("[Intro] 업데이트 확인 건너뜀: " + err);
                onDone(StepOutcome.Success()); yield break;
            }

            bool autoProceed = pending.Length > 0 && UpdateFlowModel.ShouldAutoProceed(pending, info.Tag, Application.version);
            string notesUrl = UpdateFlowModel.IsOpenableNotesUrl(info.HtmlUrl) ? info.HtmlUrl : null;
            if (!autoProceed)
            {
                // checkOnStartup이 꺼진 채 pendingTag만 있고 그 사이 더 새 버전이 나온 경우 → 스펙대로 '일반 흐름' = 조용히 통과
                if (!UpdateFlowModel.ShouldAsk(u.checkOnStartup, Application.version, info.Tag, u.skippedVersion)) { onDone(StepOutcome.Success()); yield break; }

                view.ShowPrompt(UpdateFlowModel.PromptText(Application.version, info.Tag),
                    UpdateFlowModel.UpdateNowLabel, UpdateFlowModel.LaterLabel, notesUrl);
                _decision = Decision.None;
                yield return new WaitUntil(() => _decision != Decision.None);
                RestoreTopmostAfterPrompt();   // [변경 내용 보기]로 내렸으면 되돌린다
                if (_decision == Decision.Continue)   // 나중에
                {
                    u.skippedVersion = info.Tag;
                    // [나중에]는 다시 묻지 않을 버전의 기록이라 자동 저장(SaveAuto, D22 재검토) — 못 읽은 세션은 기본값으로 떠서 전에 건너뛴 버전도
                    // 다시 묻는데, 여기서 Save로 쓰면 그 순간 실파일이 기본값으로 덮인다. 메모리에는 남겨 같은 세션의 소프트 재시작에서는 다시 묻지 않는다.
                    if (!S.SaveAuto()) DebugLog.Verbose("[Intro] skippedVersion 저장 안 됨(못 읽은 세션이면 이번 세션만 기억) — 다음 부팅에 다시 묻는다");
                    onDone(StepOutcome.Success()); yield break;
                }
            }
            else DebugLog.Verbose("[Intro] pendingTag " + pending + " — 묻지 않고 바로 업데이트");

            // 검증할 수단이 하나도 없다(사이드카·digest·크기 모두 없음) — 받기 전에 경고하고 묻는다(D36). [나중에]는 건너뛴 버전으로 기록하지 않는다.
            if (UpdateFlowModel.VerificationFor(info) == UpdateVerification.None)
            {
                view.ShowPrompt(UpdateFlowModel.UnverifiedPromptText, UpdateFlowModel.InstallAnywayLabel, UpdateFlowModel.LaterLabel, notesUrl);
                _decision = Decision.None;
                yield return new WaitUntil(() => _decision != Decision.None);
                RestoreTopmostAfterPrompt();
                if (_decision == Decision.Continue)
                {
                    DebugLog.Verbose("[Intro] 검증할 수 없는 업데이트 — 사용자가 설치하지 않음");
                    onDone(StepOutcome.Success()); yield break;
                }
                Debug.LogWarning("[Intro] 검증 수단 없는 업데이트를 사용자 동의로 설치: " + info.Tag);
            }

            // 지금 업데이트 (또는 pendingTag 자동 진행)
            view.ShowDownload(UpdateFlowModel.DownloadLabel, UpdateFlowModel.DownloadingStatus(info.Tag));
            bool staged = false; string stageErr = null; var stageKind = DownloadFailureKind.None;
            yield return UpdateChecker.DownloadAndStage(info, appDir, overrideActive,
                onProgress: (p, elapsed) => view.SetDownloadProgress(p,
                    DownloadMath.ProgressMeta(p, DownloadMath.EstimateRemainingSeconds(p, elapsed))),
                onStatus: view.SetStatus,
                done: (ok, e, kind) => { staged = ok; stageErr = e; stageKind = kind; });
            if (!staged)
            {
                Debug.LogWarning($"[Intro] 업데이트 실패({stageKind}): {stageErr}");
                onDone(StepOutcome.Fail(IntroFailure.Update, stageKind)); yield break;
            }
            if (Application.isEditor)
            {
                Debug.Log("[Intro] 에디터 — 적용 단계 생략(스테이징까지만): " + UpdatePlan.StageDir(appDir));
                onDone(StepOutcome.Success()); yield break;
            }
            if (!UpdateChecker.LaunchApplier(appDir, UpdateChecker.CurrentPid))
            {
                Debug.LogWarning("[Intro] 적용기 기동 실패");
                onDone(StepOutcome.Fail(IntroFailure.Update, DownloadFailureKind.Other)); yield break;
            }

            view.ShowLoading(UpdateFlowModel.RestartingStatus);
            Application.Quit();
            yield return new WaitForSecondsRealtime(10f);   // Quit은 프레임 끝에 처리 — 그동안 다음 단계로 넘어가지 않게 붙잡는다
            Debug.LogWarning("[Intro] Quit이 10초 안에 처리되지 않음 — 실패 화면으로");
            onDone(StepOutcome.Fail(IntroFailure.Update, DownloadFailureKind.Other));
        }

        /// <summary>헬스체크를 별도 코루틴으로 먼저 띄운다(UpdateCheck 단계와 병렬). 결과는 _healthPrefetch로.</summary>
        private void BeginHealthPrefetch()
        {
            int token = _healthPrefetch.Begin();
            StartCoroutine(CheckServerHealth(status => _healthPrefetch.Complete(token, status)));
        }

        /// <summary>
        /// ServerHealth 단계(D21) — 첫 결과(선행 검사 또는 직접 검사)가 준비 중(503 warming_up)이면 "서버가 준비 중입니다… N초"를 띄우고
        /// HealthRetryIntervalSec 간격으로 다시 확인한다. 판정은 ServerWarmupWait — 그 사이 200이면 바로 진행, 일시 실패(시간 초과 등)는
        /// 연속 TransientFailureMax회까지 참고 계속 기다리며(K3 검토), 그보다 길게 실패하면 Server 실패, HealthWarmupMaxSec을 넘기면 ServerNotReady 실패
        /// (둘 다 실패 화면의 30초 자동 진행으로 이어진다). 첫 결과가 연결 실패면 서버가 없는 것이라 바로 Server 실패.
        /// 서버는 모델을 올리는 동안 503을 준다(실측 2.9~19.5초). 상태 문구는 보이는 초가 바뀔 때만 다시 만든다.
        /// </summary>
        private IEnumerator WaitForServer(System.Action<StepOutcome> onDone)
        {
            var status = ServerHealthStatus.Failed;
            yield return TakeOrCheckServerHealth(s => status = s);
            if (status == ServerHealthStatus.Ready) { onDone(StepOutcome.Success()); yield break; }
            // 접속 토큰 거부(401·429) — 서버가 꺼진 것과 따로 알린다(보안 S2 2단계). 다시 물어도 실패만 쌓이니 기다리지 않는다.
            if (IntroFlowModel.IsAccessProblem(status)) { onDone(StepOutcome.Fail(IntroFailure.AccessDenied)); yield break; }
            if (status != ServerHealthStatus.WarmingUp) { onDone(StepOutcome.Fail(IntroFailure.Server)); yield break; }

            var wait = new ServerWarmupWait();
            float start = Time.realtimeSinceStartup;
            wait.TakeSecondChange(0f, out _);
            // 대기 화면에 [그래도 시작] — 서버가 모델을 다 올리기를 기다리지 않고 메인 씬으로 간다(K3 후속, 메인 씬이 어차피 다시 접속한다).
            view.ShowWaiting(IntroFlowModel.WarmingUpText(0), IntroFlowModel.WarmingUpSkipLabel);
            _decision = Decision.None;
            while (true)
            {
                float next = Time.realtimeSinceStartup + IntroFlowModel.HealthRetryIntervalSec;
                while (Time.realtimeSinceStartup < next)
                {
                    if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }
                    if (wait.TakeSecondChange(Time.realtimeSinceStartup - start, out int sec))
                        view.SetStatus(IntroFlowModel.WarmingUpText(sec));   // 멈춘 것이 아님을 초로 보인다
                    yield return null;
                }
                yield return CheckServerHealth(s => status = s);
                if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }   // 확인하는 사이(최대 3초) 누른 것
                if (IntroFlowModel.IsAccessProblem(status)) { onDone(StepOutcome.Fail(IntroFailure.AccessDenied)); yield break; }
                switch (wait.Observe(status, Time.realtimeSinceStartup - start))
                {
                    case WarmupVerdict.Ready:
                        onDone(StepOutcome.Success()); yield break;
                    case WarmupVerdict.KeepWaiting:
                        if (status == ServerHealthStatus.Failed) DebugLog.Verbose("[Intro] 서버 준비 대기 중 일시 실패 — 계속 기다림");
                        break;
                    case WarmupVerdict.NotReady:
                        Debug.LogWarning($"[Intro] 서버가 {IntroFlowModel.HealthWarmupMaxSec:0}초 동안 준비 중 — 실패 화면으로");
                        onDone(StepOutcome.Fail(IntroFailure.ServerNotReady)); yield break;
                    default:
                        Debug.LogWarning($"[Intro] 서버 준비 대기 중 {ServerWarmupWait.TransientFailureMax + 1}회 연속 실패 — 실패 화면으로");
                        onDone(StepOutcome.Fail(IntroFailure.Server)); yield break;
                }
            }
        }

        /// <summary>서버 준비 대기를 사용자가 건너뛰었다([그래도 시작]) — 다음 단계로 간다(실패 화면의 [그래도 시작]과 같은 결과).</summary>
        private static void SkipWarmup(System.Action<StepOutcome> onDone)
        {
            DebugLog.Verbose("[Intro] 서버 준비를 기다리지 않고 시작(사용자 선택)");
            onDone(StepOutcome.Success());
        }

        /// <summary>선행 결과가 있으면(또는 곧 오면) 그것을 쓰고, 없으면(이 단계 [재시도] 등) 직접 검사한다.
        /// 선행 코루틴이 어떤 이유로 죽어 영영 안 오면 요청 타임아웃+여유 뒤 직접 검사로 폴백 — 인트로가 멈추지 않게.</summary>
        private IEnumerator TakeOrCheckServerHealth(System.Action<ServerHealthStatus> onDone)
        {
            if (_healthPrefetch.IsPending)
            {
                float deadline = Time.realtimeSinceStartup + HealthTimeoutSec + 2f;
                while (_healthPrefetch.IsPending && Time.realtimeSinceStartup < deadline) yield return null;
                // 만료 — 선행 검사를 버린다(세대 무효화). 그래야 이 뒤에 늦게 도착한 결과가 슬롯에 남아 다음 [재시도]의 TryTake로 소비되지 않는다.
                if (_healthPrefetch.IsPending) _healthPrefetch.Discard();
            }
            if (_healthPrefetch.TryTake(out var prefetched)) { onDone(prefetched); yield break; }
            yield return CheckServerHealth(onDone);
        }

        /// <summary>서버 /health 1회 — 구 CheckServerHealth+IntroHealthCheck(같은 URL 중복 2회)를 통합. 결과는 준비됨/준비 중(503 warming_up)/실패로 나눈다(D21).</summary>
        private IEnumerator CheckServerHealth(System.Action<ServerHealthStatus> onDone)
        {
            string url = IntroFlowModel.HealthUrl(S.Current.server.ip, S.Current.server.port);
            UnityWebRequest req;
            try
            {
                req = UnityWebRequest.Get(url);
            }
            catch (System.Exception e)
            {
                // 잘못된 ip/port(예: 공백·금지 문자)로 URI 자체가 안 만들어지면 예외로 코루틴이 죽어
                // 실패 화면(재시도/그래도 시작)조차 뜨지 않았다 — 실패로 귀결시켜 UI에 맡긴다.
                Debug.LogWarning($"[Intro] 서버 헬스체크 URL 생성 실패 ({url}): {e.Message}");
                onDone(ServerHealthStatus.Failed);
                yield break;
            }
            using (req)
            {
                // 접속 토큰(보안 S2 2단계) — 다른 기기 서버가 토큰을 켰으면 HTTP는 Bearer 머리글만 받는다. 없으면 401로 "서버 없음"처럼 보였다.
                var bearer = OpenMascotAI.Server.Protocol.ServerUrls.BearerHeader(S.Current.server.accessToken);
                if (bearer != null) req.SetRequestHeader("Authorization", bearer);
                req.timeout = HealthTimeoutSec;
                yield return req.SendWebRequest();

                // HTTP 오류(ProtocolError: 503 등)는 응답이 온 것이다 — 연결 실패·시간 초과(ConnectionError)·처리 오류만 전송 오류로 본다.
                bool transportError = req.result == UnityWebRequest.Result.ConnectionError || req.result == UnityWebRequest.Result.DataProcessingError;
                string body = null;
                try { body = req.downloadHandler != null ? req.downloadHandler.text : null; } catch (System.Exception) { body = null; }
                var status = IntroFlowModel.ClassifyHealth(req.responseCode, transportError, body);
                DebugLog.Verbose($"[Intro] 서버 헬스체크: {status} ({req.responseCode}, {url})");
                onDone(status);
            }
        }

        /// <summary>
        /// VAD 확보 — 앱 폴더(StreamingAssets/Vad)와 사용자 폴더(persistentDataPath/Vad) 중 SHA1이 맞는 파일이 있으면 그것을 쓰고(RuntimeState.VadModelPath),
        /// 없으면 앱 폴더에 쓸 수 있으면 거기, 아니면 사용자 폴더에 자동 다운로드한다(손상 파일은 지운 뒤, D36). 실패하면 사유(A8 #17)와 함께 Download 실패.
        /// </summary>
        private IEnumerator EnsureVadModel(System.Action<StepOutcome> onDone)
        {
            var candidates = VadModelLocation.Candidates(Application.streamingAssetsPath, Application.persistentDataPath, vadFileName);
            foreach (var path in candidates)
            {
                if (!File.Exists(path)) continue;
                // SHA1(파일 크기 비례)은 워커에서 — 메인 스레드는 상태 문구를 그리며 완료만 기다린다.
                // ComputeSha1은 예외를 삼키고 null을 돌려주므로(불일치 → 재다운로드) 판정 규칙은 동기 시절과 같다.
                var sha1Task = Task.Run(() => FileDownloadService.ComputeSha1(path));
                while (!sha1Task.IsCompleted) yield return null;
                string actual = null;
                if (sha1Task.Status == TaskStatus.RanToCompletion) actual = sha1Task.Result;
                else
                {
                    // 실패(예외/취소)는 불일치(null)로 — 예외는 한 번 읽어 관측해 둔다(UnobservedTaskException 경고 방지). 판정 규칙은 그대로.
                    var ex = sha1Task.Exception;
                    if (ex != null) Debug.LogWarning("[Intro] VAD SHA1 워커 예외 — 불일치로 처리: " + ex.GetBaseException().Message);
                }
                if (DownloadMath.Sha1Matches(actual, DownloadSha1.VadExpectedSHA1))
                {
                    RuntimeState.VadModelPath = path;   // 검증한 경로 — 메인 씬의 MicrophoneRecord가 이 경로를 우선한다
                    RuntimeState.IsExistedVad = true;
                    onDone(StepOutcome.Success());
                    yield break;
                }
            }

            // 받을 위치 — 앱 폴더에 쓸 수 없으면(Program Files 등) 사용자 폴더(D36). 같은 자리의 손상 파일은 지운 뒤 다시 받는다.
            string target = VadModelLocation.WriteTarget(Application.streamingAssetsPath, Application.persistentDataPath, vadFileName,
                dir => DirectoryProbe.CanWrite(dir, out _));
            RuntimeState.VadModelPath = target; // 구 IsExistedVadFind가 하던 경로 기록을 보존
            FileDownloadService.SafeDeleteFile(target);
            view.ShowDownload(IntroFlowModel.VadDownloadLabel, IntroFlowModel.VadDownloadStatus);

            var handle = new FileDownloadService.Handle();
            yield return StartCoroutine(FileDownloadService.Download(
                DownloadUrl.VadUrl, target, DownloadSha1.VadExpectedSHA1,
                onPhase: null,
                onProgress: (progress, elapsed) => view.SetDownloadProgress(progress,
                    DownloadMath.ProgressMeta(progress, DownloadMath.EstimateRemainingSeconds(progress, elapsed))),
                handle));

            RuntimeState.IsExistedVad = handle.Success;
            onDone(handle.Success ? StepOutcome.Success()
                                  : StepOutcome.Fail(IntroFailure.Download, handle.Kind == DownloadFailureKind.None ? DownloadFailureKind.Network : handle.Kind));
        }
    }
}
