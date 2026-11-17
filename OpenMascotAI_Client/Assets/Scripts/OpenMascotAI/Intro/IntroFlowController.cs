// ──────────────────────────────────────────────────────────────────────────────
// Intro/IntroFlowController.cs
// 인트로 씬의 오케스트레이터(MonoBehaviour) — Start에서 코루틴 Run 하나를 띄워 설정 로드 → 업데이트 확인 → 서버 /health
// → VAD 확보 → MainScene 순으로 진행한다. 화면은 IntroView, 판정·문구는 IntroFlowModel/UpdateFlowModel/ServerCauseModel,
// 네트워크·파일은 UpdateChecker/FileDownloadService, 관리 패널 찾기·열기는 Server/ControlPanelFinder에 위임한다. 인트로 씬에 베이크된 유일한 로직 컴포넌트.
// 서버에 붙지 못하면 원인을 가려(스펙 2026-10-16 character-app-ui §8 — 서버 주소가 이 컴퓨터인가 × /health 결과 × 이 컴퓨터면 관리 패널 상태, 캐릭터 앱 C3)
// 원인 화면을 띄운다: 제목·할 일, [다시 시도] [서버 없이 시작 (30초)], 원인별 버튼 하나, 설명서 링크, '▸ 자세히', 맨 아래 안내. 원인별 버튼·링크·'▸ 자세히'를
// 누르면 30초 자동 진행을 멈춘다(D21의 자동 진행은 유지). [서버 주소 바꾸기]·[접속 코드 넣기]는 서버 없이 시작하고 메인 화면이 설정 창 '서버 연결' 탭의 그 칸을
// 연다(RuntimeState.PendingSettingsHandoff), [관리 패널 열기]는 창 제목 → 포트 → 브라우저로 켜진 관리 패널을 앞으로 가져온다(아무것도 실행하지 않는다).
// 서버를 켜는 중(503 준비 중, 또는 관리 패널이 '켜는 중')이면 2초 간격으로 /health, 이 컴퓨터면 5초 간격으로 관리 패널 상태를 다시 보며 최대 180초 기다린다
// (그 사이 일시 실패는 연속 2회까지 참고, 패널이 '켜는 중'이면 연결 실패를 세지 않는다 — 넘기면 원인 화면 L5 가).
// 질문 화면의 [변경 내용 보기]·원인 화면의 링크·[관리 패널 열기]는 다른 창을 띄우기 전에 창 최상위를 내린다(답하거나 화면을 떠나면 되돌린다).
// 인트로 동안 버튼 밖은 클릭 투과다 — 포인터가 버튼 위일 때만 창이 클릭을 받는다(Update의 클릭 게이트).
// 설정을 읽자마자 그래픽 설정의 프레임 상한(수직 동기·목표 fps)을 적용한다 — 메인 씬 전에는 그래픽 탭 적용이 없다(K4 검토).
// 검사 인자(그 실행에서만): -uitextdump(원인 화면마다 "intro/<원인>"으로 보이는 글을 모은다), -introaction address|code|details(첫 원인 화면에서 대신 누른다),
// -panelports(관리 패널을 찾을 포트 — ControlPanelFinder). 그때 "[IntroDump] intro/<원인> shown rect=x0,y0,x1,y1" 로그를 남긴다(무인 캡처).
// C3 검토 후속(캐릭터 앱 C4a Task 0): 먼저 받은 /health 결과는 3초 안의 것만 쓰고 관리 패널이 '준비됨'인데 닿지 못하면 한 번 더 본다(M1), 켜는 중 화면의
// 확인·찾기는 자식 코루틴이라 [서버 없이 시작]이 바로 먹는다(M3), [관리 패널 열기]는 배경 찾기 중에도 받고 늦은 결과는 누른 화면에만(I1·M4).
// EN: MonoBehaviour that drives the intro scene as one coroutine (settings → update check → server health → VAD → MainScene).
//     Rendering goes through IntroView; decisions live in IntroFlowModel/UpdateFlowModel/ServerCauseModel; I/O in UpdateChecker/
//     FileDownloadService/ControlPanelFinder. A failed server check shows a cause screen (cause button, manual link, Details), the
//     30 s auto-continue pauses while the user reads, and "change address"/"enter access code" hand off to the main scene's settings.
// ──────────────────────────────────────────────────────────────────────────────
using System;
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
using OpenMascotAI.GUI.Localize;
using OpenMascotAI.Layout;
using OpenMascotAI.Server.Protocol;

using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.Intro
{
    /// <summary>인트로 오케스트레이터 — 체크 단계를 순서대로 실행하는 코루틴 1개를 소유한다.
    /// 흐름: 페이드인 → 설정 로드(앱 폴더 쓰기 가능 확인) → 업데이트 확인(새 버전이면 묻고, 동의 시 내려받아 적용 모드로 재기동)
    /// → 서버 /health(켜는 중이면 기다림, 붙지 못하면 원인 화면) → VAD 확보(없음/손상 시 자동 다운로드, 앱 폴더에 못 쓰면 사용자 폴더) → 페이드아웃 → MainScene.
    /// 실패 시 멈춰서 [다시 시도]/[… 없이 시작]을 기다린다 — 서버 실패만 30초 뒤 자동으로 [서버 없이 시작](메인 씬이 어차피 다시 접속한다, 읽는 중이면 멈춘다).
    /// 문구·전이는 IntroFlowModel·ServerCauseModel, 다운로드는 FileDownloadService에 위임.</summary>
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

        /// <summary>실패/질문 화면에서 사용자가 누른 버튼 — Retry는 왼쪽(다시 시도/지금 업데이트), Continue는 오른쪽(… 없이 시작/나중에).
        /// 원인 화면의 [서버 주소 바꾸기]·[접속 코드 넣기]도 Continue다(넘겨줄 칸을 RuntimeState에 남긴 뒤).</summary>
        private enum Decision { None, Retry, Continue }
        private Decision _decision;   // 버튼 리스너가 쓰고 Run 코루틴이 WaitUntil로 읽는다

        /// <summary>한 단계의 결과 — 실패면 실패 종류(문구·자동 진행 여부)와 다운로드·업데이트 실패 사유(A8 #17), 서버 실패면 원인과 그 근거(스펙 §8).</summary>
        private sealed class StepOutcome
        {
            /// <summary>단계 성공 여부.</summary>
            public bool Ok = true;
            /// <summary>실패 종류 — None이면 단계의 기본 실패(IntroFlowModel.FailureFor).</summary>
            public IntroFailure Failure;
            /// <summary>다운로드·업데이트 실패 사유(서버 실패는 None).</summary>
            public DownloadFailureKind Kind;
            /// <summary>서버 실패의 원인(원인 화면 — 서버를 켜는 중 화면이면 Starting).</summary>
            public ServerCause Cause;
            /// <summary>서버 주소가 이 컴퓨터인가.</summary>
            public bool IsLocal;
            /// <summary>마지막 /health 결과(원문은 '▸ 자세히').</summary>
            public HealthProbe Probe;
            /// <summary>관리 패널을 찾은 결과(찾지 않았으면 NotSearched)와 그 주소.</summary>
            public PanelFinding Panel = PanelFinding.NotSearched;
            /// <summary>찾은 관리 패널 주소(못 찾았으면 null).</summary>
            public string PanelUrl;
            /// <summary>성공 결과.</summary>
            public static StepOutcome Success() => new StepOutcome();
            /// <summary>실패 결과.</summary>
            public static StepOutcome Fail(IntroFailure failure, DownloadFailureKind kind = DownloadFailureKind.None)
                => new StepOutcome { Ok = false, Failure = failure, Kind = kind };
            /// <summary>서버 실패 결과 — 원인과 근거.</summary>
            public static StepOutcome ServerFail(ServerCause cause, bool isLocal, HealthProbe probe, PanelLocateResult panel)
                => new StepOutcome
                {
                    Ok = false, Failure = IntroFailure.Server, Cause = cause, IsLocal = isLocal, Probe = probe,
                    Panel = panel != null ? panel.Finding : PanelFinding.NotSearched, PanelUrl = panel?.Url,
                };
        }

        /// <summary>서버 헬스체크 선행 결과 — UpdateCheck 단계 시작 시 함께 띄우고 ServerHealth 단계가 소비한다(서로 독립).
        /// UpdateCheck를 재시도하면 Begin()으로 세대가 바뀌어 이전 검사의 늦은 결과는 버려진다(순차 실행과 같은 '업데이트 뒤의 최신 상태').</summary>
        private readonly PrefetchSlot<HealthProbe> _healthPrefetch = new PrefetchSlot<HealthProbe>();
        /// <summary>선행 검사 결과가 들어온 시각(realtimeSinceStartup) — 그보다 HealthProbeFreshSec 넘게 지났으면 다시 묻는다(IntroFlowModel.IsProbeFresh, C3 검토 후속 M1).</summary>
        private float _healthPrefetchAt;

        /// <summary>클릭 투과 게이트가 동작 중인가 — 페이드인 뒤부터(그 전에는 창 스타일을 건드리지 않는다).</summary>
        private bool _clickGateActive;

        /// <summary>창 최상위 판정 — [변경 내용 보기]·원인 화면의 링크·[관리 패널 열기]를 누르면 내리고, 답하거나 화면을 떠나면 되돌린다(K3 검토).</summary>
        private readonly IntroTopmostRule _topmost = new IntroTopmostRule();

        /// <summary>지금 보이는 원인 화면(없으면 null) — 원인별 버튼이 무엇을 할지 정한다.</summary>
        private StepOutcome _screen;
        /// <summary>원인 화면의 30초 자동 진행을 멈췄는가(원인별 버튼·링크·'▸ 자세히' — 스펙 §8-3). 화면마다 처음엔 false.</summary>
        private bool _autoContinuePaused;
        /// <summary>
        /// 원인 화면 일련번호 — 원인 화면을 보일 때(ShowCauseScreen)와 떠날 때(LeaveCauseScreen) 늘린다. 늦게 깬 검사용 코루틴·[관리 패널 열기]의 늦은 결과(최상위
        /// 내리기·꺼져 있음 줄)가 바뀐 화면이나 떠난 화면을 건드리지 않게(C4a 검토 후속 — 전에는 떠날 때 늘리지 않아 다음 단계 화면에서 최상위를 내릴 수 있었다).
        /// </summary>
        private int _screenSerial;
        /// <summary>검사 인자 -introaction — 그 실행의 첫 원인 화면에서 한 번 대신 누른다.</summary>
        private static readonly IntroDebugAction DebugAction = UiDebugArgs.IntroAction(Environment.GetCommandLineArgs());
        private bool _introActionDone;

        /// <summary>두 버튼을 _decision 갱신에 결선하고, 다른 창을 띄우기 직전 알림·원인 화면 알림을 받는다.</summary>
        private void Awake()
        {
            // 버튼 배선은 코드에서 — 퍼시스턴트 리스너 베이크 금지 (5차 공사 원칙)
            view.RetryButton.onClick.AddListener(() => _decision = Decision.Retry);
            view.ContinueButton.onClick.AddListener(() => _decision = Decision.Continue);
            view.ExternalOpening += OnExternalOpening;
            view.CauseActionPressed += OnCauseAction;
            view.UserReading += PauseAutoContinue;
        }

        /// <summary>화면 알림을 푼다(씬 전환으로 둘 다 사라지지만 짝을 맞춘다).</summary>
        private void OnDestroy()
        {
            if (view == null) return;
            view.ExternalOpening -= OnExternalOpening;
            view.CauseActionPressed -= OnCauseAction;
            view.UserReading -= PauseAutoContinue;
        }

        /// <summary>[변경 내용 보기]·설명서 링크로 브라우저를 열기 직전 — 최상위를 내려 브라우저가 인트로(최상위 전체 화면·어둠막) 위에 보이게 한다.</summary>
        private void OnExternalOpening() => LowerTopmost();

        /// <summary>다른 창(브라우저·관리 패널 창)을 띄우기 직전에 최상위를 내린다(이미 내렸으면 아무것도 안 한다).</summary>
        private void LowerTopmost()
        {
            if (_topmost.OnNotesOpened()) ApplyTopmost();
        }

        /// <summary>질문에 답했거나 원인 화면을 떠난 뒤 — 내려 둔 최상위를 되돌린다(내린 적 없으면 아무것도 안 한다).</summary>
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
        /// 클릭 투과 게이트(D21) — 포인터가 버튼(실패·질문 화면의 버튼 행, [변경 내용 보기], 원인 화면의 버튼과 '▸ 자세히') 위일 때만 창이 클릭을 받고, 그 밖은
        /// 바탕화면으로 지나간다. 전에는 인트로 동안 창이 그 모니터의 클릭을 전부 가로채, 서버를 기다리며 실패 화면에 멈추면 화면 전체가 막혔다. 바뀔 때만 창 스타일을 고친다.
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

        /// <summary>인트로 본 흐름 — 언어 적용·페이드인 뒤 IntroStep을 Done까지 돌린다. 단계가 실패하면 실패 화면(서버는 원인 화면)을 띄우고
        /// [다시 시도](같은 단계 재실행) 또는 [… 없이 시작](다음 단계로)을 기다린다(서버 실패는 30초 뒤 자동 [서버 없이 시작] — 읽는 중이면 멈춘다).
        /// 끝나면 페이드아웃 후 MainScene을 비동기 로드. 업데이트를 적용하는 경우 RunUpdateCheck 안에서 프로세스가 종료되므로 여기로 돌아오지 않는다.</summary>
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
                    _decision = Decision.None;
                    if (failure == IntroFailure.Server)
                    {
                        ShowCauseScreen(outcome, continueLabel, waiting: false);
                        yield return CountdownToContinue(continueLabel);   // D21 — 자동 실행 때 실패 화면에 멈춰 있지 않게(읽는 중이면 멈춘다)
                        LeaveCauseScreen();
                        RestoreTopmostAfterPrompt();   // 링크·[관리 패널 열기]로 내렸으면 되돌린다
                    }
                    else
                    {
                        view.ShowFailure(IntroFlowModel.FailureText(failure, outcome.Kind), continueLabel);
                        yield return new WaitUntil(() => _decision != Decision.None);
                    }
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
        /// 서버 실패 화면의 자동 진행(D21) — 버튼을 누르지 않으면 AutoContinueSec 뒤 [서버 없이 시작]을 고른다. 남은 초를 그 버튼 라벨에 붙여 보여 준다.
        /// 그 사이 버튼을 누르면 그 선택을 따른다. 원인별 버튼·링크·'▸ 자세히'를 누르면 멈추고(스펙 §8-3 — 읽는 중에 넘어가지 않게) 남은 초를 지운다 —
        /// 그 뒤에는 [다시 시도]·[서버 없이 시작]으로 고른다. 메인 씬은 서버에 어차피 다시 접속하므로 기다려 봐야 얻는 것이 없다.
        /// </summary>
        private IEnumerator CountdownToContinue(string continueLabel)
        {
            float until = Time.realtimeSinceStartup + IntroFlowModel.AutoContinueSec;
            int shown = -1;
            while (_decision == Decision.None)
            {
                if (_autoContinuePaused)
                {
                    if (shown != 0) { shown = 0; view.SetContinueLabel(continueLabel); }   // 멈췄다 — 남은 초를 지운다(0 = 멈춘 라벨을 보였다)
                    yield return null;
                    continue;
                }
                int remaining = Mathf.CeilToInt(until - Time.realtimeSinceStartup);
                if (remaining <= 0)
                {
                    DebugLog.Verbose("[Intro] 서버 실패 화면 — 자동으로 서버 없이 시작");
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
        /// 원인 화면(서버 실패·켜는 중)을 떠난다 — 원인을 비우고 일련번호를 늘려, 그 화면에 걸린 늦은 결과(검사용 코루틴·[관리 패널 열기]의 최상위 내리기와 꺼져 있음 줄)가
        /// 다음 화면에 앉지 않게 한다(C4a 검토 후속).
        /// </summary>
        private void LeaveCauseScreen()
        {
            _screen = null;
            _screenSerial++;
        }

        /// <summary>원인 화면을 읽기 시작했다(원인별 버튼·링크·'▸ 자세히') — 30초 자동 진행을 멈춘다(처음 한 번만 로그).</summary>
        private void PauseAutoContinue()
        {
            if (_screen == null || _autoContinuePaused) return;
            _autoContinuePaused = true;
            DebugLog.Verbose("[Intro] 원인 화면을 읽는 중 — 자동 진행 멈춤");
        }

        /// <summary>
        /// 원인 화면(서버 실패·서버를 켜는 중)을 그린다 — 제목·본문·원인별 버튼·설명서 링크·'▸ 자세히'·맨 아래 안내(ServerCauseModel). 켜는 중이면 [다시 시도] 없이
        /// [서버 없이 시작]만. 검사 인자(-uitextdump·-introaction)가 있으면 잠시 뒤 글을 모으고 대신 누른다(AfterCauseShown).
        /// </summary>
        private void ShowCauseScreen(StepOutcome o, string continueLabel, bool waiting)
        {
            _screen = o;
            _autoContinuePaused = false;
            int serial = ++_screenSerial;
            var action = ServerCauseModel.ActionOf(o.Cause, o.IsLocal);
            var link = ServerCauseModel.LinkOf(o.Cause);
            view.ShowCause(new IntroCauseScreen
            {
                Title = waiting ? IntroFlowModel.WarmingUpText(0) : ServerCauseModel.Title(o.Cause, ServerAddress()),
                Body = ServerCauseModel.Body(o.Cause, o.IsLocal, ServerAddress()),   // 다른 PC의 준비 대기 넘김은 그 PC를 말한다(C3 검토 후속 M8)
                Waiting = waiting,
                RetryLabel = IntroFlowModel.RetryLabel,
                ContinueLabel = continueLabel,
                ActionLabel = ServerCauseModel.ActionLabel(action),
                LinkLabel = ServerCauseModel.LinkLabel(link),
                LinkUrl = DocUrl(link),
                Detail = ServerCauseModel.Detail(o.Probe, o.Panel, o.PanelUrl),
                Footnote = ServerCauseModel.Footnote,
            });
            Debug.Log("[Intro] 원인 화면 — " + o.Cause + " (" + o.Probe.Status + (o.IsLocal ? ", 이 컴퓨터, 관리 패널 " + o.Panel : ", 다른 PC") + ")");
            if (UiTextDump.Enabled || DebugAction != IntroDebugAction.None) StartCoroutine(AfterCauseShown(serial, o.Cause.ToString(), action));
        }

        /// <summary>
        /// 검사 인자 — 원인 화면이 자리를 잡은 뒤(1초) "[IntroDump] intro/<원인> shown rect=…"를 남기고 -uitextdump면 보이는 글을 모은다. -introaction이 있으면 그 실행의
        /// 첫 원인 화면에서 한 번(그 줄을 남기고 1초 뒤 — 무인 캡처가 먼저 찍게): details는 '▸ 자세히'를 펼쳐(자동 진행이 멈춘다) 다시 남기고, address·code는 그 원인의
        /// 버튼이 같을 때만 대신 누른다(관리 패널 열기는 누르지 않는다).
        /// </summary>
        private IEnumerator AfterCauseShown(int serial, string where, CauseAction action)
        {
            yield return new WaitForSecondsRealtime(1f);
            if (serial != _screenSerial || _screen == null) yield break;
            Debug.Log("[IntroDump] intro/" + where + " shown rect=" + view.ContentScreenRect());
            if (UiTextDump.Enabled) UiTextDump.Collect("intro/" + where, view.Root);
            if (_introActionDone || DebugAction == IntroDebugAction.None) yield break;
            _introActionDone = true;
            yield return new WaitForSecondsRealtime(1f);   // 첫 그림(무인 캡처)이 찍힌 뒤에 누른다 — 바로 누르면 캡처에 다음 화면이 찍힌다
            if (serial != _screenSerial || _screen == null) yield break;
            if (DebugAction == IntroDebugAction.ExpandDetails)
            {
                view.ExpandDetails();
                yield return new WaitForSecondsRealtime(0.5f);
                if (serial != _screenSerial) yield break;
                Debug.Log("[IntroDump] intro/" + where + "+details shown rect=" + view.ContentScreenRect());
                if (UiTextDump.Enabled) UiTextDump.Collect("intro/" + where + "+details", view.Root);
            }
            else if ((DebugAction == IntroDebugAction.ChangeAddress && action == CauseAction.ChangeAddress)
                     || (DebugAction == IntroDebugAction.EnterAccessCode && action == CauseAction.EnterAccessCode))
            {
                Debug.Log("[Intro] -introaction " + DebugAction + " — 원인별 버튼을 대신 누른다");
                OnCauseAction();
            }
            else Debug.Log("[Intro] -introaction " + DebugAction + " — 이 원인 화면에는 그 버튼이 없다(" + where + ")");
        }

        /// <summary>
        /// 원인별 버튼(스펙 §8-2 맨 오른쪽 칸) — [관리 패널 열기]는 켜진 관리 패널을 찾아 앞으로(아무것도 실행하지 않는다, 못 찾으면 안내 줄), [서버 주소 바꾸기]·
        /// [접속 코드 넣기]는 서버 없이 시작하고 메인 화면에 그 칸을 넘긴다(§8-5).
        /// </summary>
        private void OnCauseAction()
        {
            if (_screen == null) return;
            switch (ServerCauseModel.ActionOf(_screen.Cause, _screen.IsLocal))
            {
                case CauseAction.OpenPanel:
                    // 배경 찾기(켜는 중 화면의 5초 간격) 중에 눌러도 받는다 — 열기가 그 찾기를 기다린다(C3 검토 후속 I1). 막는 것은 열기 중일 때뿐
                    if (!ControlPanelFinder.Opening) StartCoroutine(OpenPanelFromIntro());
                    break;
                case CauseAction.ChangeAddress:
                    Handoff(SettingsHandoff.ServerAddress);
                    break;
                case CauseAction.EnterAccessCode:
                    Handoff(SettingsHandoff.AccessCode);
                    break;
            }
        }

        /// <summary>
        /// [관리 패널 열기] — 다른 창을 띄우기 직전 최상위를 내리고(IntroTopmostRule) 창 제목 → 포트 → 브라우저로 연다. 창도 포트도 없으면 버튼 아래 안내 줄 + 켜는 방법 링크.
        /// 누른 화면의 일련번호를 잡아 두고, 찾는 사이 화면이 바뀌거나 떠났으면(다시 시도·자동 진행·켜는 중 끝 — 떠날 때도 번호가 늘어난다, LeaveCauseScreen) 최상위
        /// 내리기와 안내 줄을 건너뛴다(C3 검토 후속 M4 — 늦은 결과가 다음 화면에 앉았다, C4a 검토 후속 — 떠난 화면도). 창·브라우저는 그대로 연다(누른 일이다).
        /// </summary>
        private IEnumerator OpenPanelFromIntro()
        {
            PauseAutoContinue();
            int serial = _screenSerial;
            yield return ControlPanelFinder.Open(() => { if (serial == _screenSerial) LowerTopmost(); }, outcome =>
            {
                if (outcome == PanelOpenOutcome.NotRunning && serial == _screenSerial && _screen != null)
                    view.ShowPanelNote(ServerCauseModel.PanelNotRunning, ServerCauseModel.LinkLabel(CauseLink.InstallServer), DocUrl(CauseLink.InstallServer));
            });
        }

        /// <summary>[서버 주소 바꾸기]·[접속 코드 넣기] — 넘겨줄 칸을 남기고 서버 없이 시작한다(메인 화면 설치가 끝나면 설정 창 '서버 연결' 탭의 그 칸을 연다).</summary>
        private void Handoff(SettingsHandoff target)
        {
            RuntimeState.PendingSettingsHandoff = target;
            Debug.Log("[Intro] 서버 없이 시작 — 메인 화면에서 설정 창 '서버 연결' 탭의 칸을 연다: " + target);
            _decision = Decision.Continue;
        }

        /// <summary>화면에 보일 서버 주소(설정 server.ip, 앞뒤 공백 없이 — 비었으면 "").</summary>
        private static string ServerAddress() => (S.Current.server.ip ?? "").Trim();

        /// <summary>서버 주소가 이 컴퓨터인가(빈 값·localhost·127.x·::1·0.0.0.0 — 스펙 §8-1).</summary>
        private static bool IsLocalServer() => ServerUrls.IsLoopbackHost(S.Current.server.ip);

        /// <summary>설명서 링크 주소(Layout/GuideSource.DocPageUrl — 지금 화면 언어). 링크가 없으면 "".</summary>
        private static string DocUrl(CauseLink link)
            => link == CauseLink.None ? "" : GuideSource.DocPageUrl(ServerCauseModel.LinkPage(link), Loc.Language);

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
        /// 지금 업데이트 뒤의 실패만 사유와 함께 실패 → 사유별 실패 화면([다시 시도]=이 단계 재실행, [업데이트 없이 시작]=업데이트 없이 부팅).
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
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), overrideActive, (i, e, _) => { info = i; err = e; });   // 셋째(아직 없음)는 업데이트 탭만 쓴다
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

            // 지금 업데이트 (또는 pendingTag 자동 진행) — 받는 동안 오른쪽 버튼 [업데이트 없이 시작]으로 그만둘 수 있다(점검 2026-11-17 K-17:
            // 전에는 버튼이 없어 느린 회선이면 다 받을 때까지(또는 60초 멈춤 판정까지) 앱을 쓸 수 없었다). 씬의 기존 버튼 행을 쓴다.
            view.ShowDownload(UpdateFlowModel.DownloadLabel, UpdateFlowModel.DownloadingStatus(info.Tag),
                IntroFlowModel.ContinueLabel(IntroFailure.Update));
            _decision = Decision.None;
            var download = new FileDownloadService.Handle();
            UnityEngine.Events.UnityAction cancelDownload = download.Cancel;   // 버튼의 기본 리스너(Awake)가 _decision도 Continue로 바꾼다
            view.ContinueButton.onClick.AddListener(cancelDownload);
            bool staged = false; string stageErr = null; var stageKind = DownloadFailureKind.None;
            yield return UpdateChecker.DownloadAndStage(info, appDir, overrideActive,
                onProgress: (p, elapsed) => view.SetDownloadProgress(p,
                    DownloadMath.ProgressMeta(p, DownloadMath.EstimateRemainingSeconds(p, elapsed))),
                onStatus: view.SetStatus,
                done: (ok, e, kind) => { staged = ok; stageErr = e; stageKind = kind; },
                handle: download);
            view.ContinueButton.onClick.RemoveListener(cancelDownload);
            if (_decision == Decision.Continue)
            {
                // 사용자가 그만뒀다(받는 중이면 위 Cancel이 요청을 끊었고, 검증·압축 해제 중에 눌렀으면 끝난 뒤 여기서 버린다) — 업데이트 없이 시작한다.
                // 건너뛴 버전으로 기록하지 않는다([나중에]와 달리 다음 시작 때 다시 묻는다). 받다 만 것은 치운다(남으면 다음 부팅이 치운다).
                Debug.Log("[Intro] 업데이트 받기를 사용자가 그만둠 — 업데이트 없이 시작");
                UpdateChecker.CleanupLeftovers(appDir);
                onDone(StepOutcome.Success()); yield break;
            }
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
            StartCoroutine(CheckServerHealth(probe =>
            {
                if (_healthPrefetch.Complete(token, probe)) _healthPrefetchAt = Time.realtimeSinceStartup;   // 이번 세대의 결과만 시각을 남긴다
            }));
        }

        /// <summary>
        /// ServerHealth 단계(D21, 스펙 §8) — 첫 결과(선행 검사 또는 직접 검사)가 200이면 진행. 아니면 이 컴퓨터이고 응답이 없을 때만 관리 패널을 찾아(ControlPanelFinder,
        /// 읽기만) 원인을 가른다(ServerCauseModel.Decide). 원인이 '서버를 켜는 중'(503 준비 중, 또는 관리 패널이 '켜는 중')이면 기다리고(WaitWhileStarting),
        /// 그 밖이면 그 원인의 원인 화면으로(실패 화면의 30초 자동 진행으로 이어진다).
        /// </summary>
        private IEnumerator WaitForServer(System.Action<StepOutcome> onDone)
        {
            var probe = default(HealthProbe);
            yield return TakeOrCheckServerHealth(p => probe = p);
            if (probe.Status == ServerHealthStatus.Ready) { onDone(StepOutcome.Success()); yield break; }
            bool local = IsLocalServer();
            PanelLocateResult panel = null;
            if (local && IntroFlowModel.IsTransportFailure(probe.Status)) yield return ControlPanelFinder.Locate(r => panel = r);
            var cause = ServerCauseModel.Decide(local, probe.Status, panel != null ? panel.Finding : PanelFinding.NotSearched);
            if (ServerCauseModel.ShouldRecheckHealth(cause))
            {
                // 관리 패널은 '준비됨'인데 닿지 못함(L5 나) — 찾는 사이 서버가 막 준비됐을 수 있다: /health를 한 번 더 보고 다시 가른다(C3 검토 후속 M1)
                Debug.Log("[Intro] 관리 패널은 준비됨인데 닿지 못함 — /health를 한 번 더 본다");
                yield return CheckServerHealth(p => probe = p);
                if (probe.Status == ServerHealthStatus.Ready) { onDone(StepOutcome.Success()); yield break; }
                cause = ServerCauseModel.Decide(local, probe.Status, panel != null ? panel.Finding : PanelFinding.NotSearched);
            }
            if (!ServerCauseModel.IsWaiting(cause)) { onDone(StepOutcome.ServerFail(cause, local, probe, panel)); yield break; }
            yield return WaitWhileStarting(local, probe, panel, onDone);
        }

        /// <summary>
        /// 서버를 켜는 중(원인 화면 L3) — "서버를 켜는 중이에요… N초" + [서버 없이 시작](+ 이 컴퓨터면 [관리 패널 열기])을 띄우고 HealthRetryIntervalSec 간격으로 /health를,
        /// 이 컴퓨터면 PanelRecheckSec 간격으로 관리 패널 상태를 다시 본다. 판정은 ServerWarmupWait — 200이면 바로 진행, 일시 실패는 연속 TransientFailureMax회까지 참고
        /// (패널이 '켜는 중'이면 연결 실패를 세지 않는다 — 서버가 포트를 열기 전), 그보다 길게 실패하면 그때의 원인 화면, HealthWarmupMaxSec을 넘기면 L5 가.
        /// 서버는 모델을 올리는 동안 503을 준다(실측 2.9~19.5초). 제목은 보이는 초가 바뀔 때만 다시 쓴다.
        /// </summary>
        private IEnumerator WaitWhileStarting(bool local, HealthProbe probe, PanelLocateResult panel, System.Action<StepOutcome> onDone)
        {
            var wait = new ServerWarmupWait();
            float start = Time.realtimeSinceStartup;
            float nextPanel = start + IntroFlowModel.PanelRecheckSec;
            wait.TakeSecondChange(0f, out _);
            var screen = StepOutcome.ServerFail(ServerCause.Starting, local, probe, panel);
            _decision = Decision.None;
            ShowCauseScreen(screen, IntroFlowModel.WarmingUpSkipLabel, waiting: true);
            try
            {
                while (true)
                {
                    float next = Time.realtimeSinceStartup + IntroFlowModel.HealthRetryIntervalSec;
                    while (Time.realtimeSinceStartup < next)
                    {
                        if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }
                        TickWarmupTitle(wait, start);   // 멈춘 것이 아님을 초로 보인다
                        yield return null;
                    }
                    // /health 확인과 관리 패널 찾기는 자식 코루틴으로 돌리고 기다리는 동안에도 매 프레임 [서버 없이 시작]을 본다(C3 검토 후속 M3 — 전에는 확인(최대 3초)·
                    // 찾기(포트마다 몇 초)가 끝나야 누른 것이 먹었다). 건너뛰면 자식은 끝까지 돌고 그 결과는 버린다(요청을 중간에 끊으면 정리가 돌지 않는다).
                    bool healthDone = false;
                    var nextProbe = probe;
                    StartCoroutine(CheckServerHealth(p => { nextProbe = p; healthDone = true; }));
                    while (!healthDone)
                    {
                        if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }
                        TickWarmupTitle(wait, start);
                        yield return null;
                    }
                    probe = nextProbe;
                    if (local && Time.realtimeSinceStartup >= nextPanel)
                    {
                        nextPanel = Time.realtimeSinceStartup + IntroFlowModel.PanelRecheckSec;
                        bool panelDone = false;
                        var nextPanelResult = panel;
                        StartCoroutine(ControlPanelFinder.Locate(r => { nextPanelResult = r; panelDone = true; }));
                        while (!panelDone)
                        {
                            if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }
                            TickWarmupTitle(wait, start);
                            yield return null;
                        }
                        panel = nextPanelResult;
                    }
                    screen.Probe = probe;
                    screen.Panel = panel != null ? panel.Finding : PanelFinding.NotSearched;
                    screen.PanelUrl = panel?.Url;
                    view.SetDetail(ServerCauseModel.Detail(probe, screen.Panel, screen.PanelUrl));
                    // 접속 코드 거부(401·429) — 기다려도 실패만 쌓인다(보안 S2 2단계)
                    if (IntroFlowModel.IsAccessProblem(probe.Status))
                    {
                        onDone(StepOutcome.ServerFail(ServerCauseModel.Decide(local, probe.Status, screen.Panel), local, probe, panel)); yield break;
                    }
                    bool panelStarting = local && screen.Panel == PanelFinding.Starting;
                    switch (wait.Observe(probe.Status, Time.realtimeSinceStartup - start, panelStarting))
                    {
                        case WarmupVerdict.Ready:
                            onDone(StepOutcome.Success()); yield break;
                        case WarmupVerdict.KeepWaiting:
                            if (IntroFlowModel.IsTransportFailure(probe.Status)) DebugLog.Verbose("[Intro] 서버를 켜는 중 — 연결 실패(" + probe.Status + "), 계속 기다림");
                            break;
                        case WarmupVerdict.NotReady:
                            Debug.LogWarning($"[Intro] 서버를 {IntroFlowModel.HealthWarmupMaxSec:0}초 동안 켜는 중 — 원인 화면으로");
                            onDone(StepOutcome.ServerFail(ServerCause.NotReadyTooLong, local, probe, panel)); yield break;
                        default:
                            Debug.LogWarning($"[Intro] 서버를 켜는 중 {ServerWarmupWait.TransientFailureMax + 1}회 연속 실패 — 원인 화면으로");
                            onDone(StepOutcome.ServerFail(ServerCauseModel.Decide(local, probe.Status, screen.Panel), local, probe, panel)); yield break;
                    }
                }
            }
            finally
            {
                LeaveCauseScreen();   // 켜는 중 화면을 떠났다 — 원인별 버튼은 다음 원인 화면이 다시 정한다
                RestoreTopmostAfterPrompt();
            }
        }

        /// <summary>서버를 켜는 중 기다리기를 사용자가 건너뛰었다([서버 없이 시작]) — 다음 단계로 간다(실패 화면의 [서버 없이 시작]과 같은 결과).</summary>
        private static void SkipWarmup(System.Action<StepOutcome> onDone)
        {
            DebugLog.Verbose("[Intro] 서버를 기다리지 않고 시작(사용자 선택)");
            onDone(StepOutcome.Success());
        }

        /// <summary>켜는 중 화면 제목의 초를 지금 시간으로 — 보이는 초가 바뀔 때만 다시 쓴다(ServerWarmupWait.TakeSecondChange).</summary>
        private void TickWarmupTitle(ServerWarmupWait wait, float start)
        {
            if (wait.TakeSecondChange(Time.realtimeSinceStartup - start, out int sec))
                view.SetCauseTitle(IntroFlowModel.WarmingUpText(sec));
        }

        /// <summary>선행 결과가 있으면(또는 곧 오면) 그것을 쓰고, 없으면(이 단계 [다시 시도] 등) 직접 검사한다.
        /// 선행 코루틴이 어떤 이유로 죽어 영영 안 오면 요청 타임아웃+여유 뒤 직접 검사로 폴백 — 인트로가 멈추지 않게.</summary>
        private IEnumerator TakeOrCheckServerHealth(System.Action<HealthProbe> onDone)
        {
            if (_healthPrefetch.IsPending)
            {
                float deadline = Time.realtimeSinceStartup + HealthTimeoutSec + 2f;
                while (_healthPrefetch.IsPending && Time.realtimeSinceStartup < deadline) yield return null;
                // 만료 — 선행 검사를 버린다(세대 무효화). 그래야 이 뒤에 늦게 도착한 결과가 슬롯에 남아 다음 [다시 시도]의 TryTake로 소비되지 않는다.
                if (_healthPrefetch.IsPending) _healthPrefetch.Discard();
            }
            // 먼저 받은 결과는 HealthProbeFreshSec 안일 때만 쓴다 — 업데이트 질문 화면에서 기다린 사이 서버가 켜졌을 수 있다(C3 검토 후속 M1)
            if (_healthPrefetch.TryTake(out var prefetched) && IntroFlowModel.IsProbeFresh(_healthPrefetchAt, Time.realtimeSinceStartup))
            { onDone(prefetched); yield break; }
            yield return CheckServerHealth(onDone);
        }

        /// <summary>서버 /health 1회 — 구 CheckServerHealth+IntroHealthCheck(같은 URL 중복 2회)를 통합. 결과는 갈래(IntroFlowModel.ClassifyHealth — 준비됨·준비 중·
        /// 접속 코드·다른 응답·연결 거절·시간 초과·주소 못 찾음·주소 형식)와 '▸ 자세히'에 보일 원문(시도한 주소·응답 코드·오류 글, D21·스펙 §8-1).</summary>
        private IEnumerator CheckServerHealth(System.Action<HealthProbe> onDone)
        {
            string url = IntroFlowModel.HealthUrl(S.Current.server.ip, S.Current.server.port);
            if (!IntroFlowModel.IsWellFormedHealthUrl(url))
            {
                // 공백·금지 문자가 든 주소 — 요청을 만들지 않고 '주소 형식' 원인으로(UnityWebRequest의 예외·오류 글에 기대지 않는다)
                Debug.LogWarning($"[Intro] 서버 주소 형식이 맞지 않음 — 요청하지 않는다 ({url})");
                onDone(new HealthProbe(ServerHealthStatus.BadAddress, url, 0, ""));
                yield break;
            }
            UnityWebRequest req;
            try
            {
                req = UnityWebRequest.Get(url);
            }
            catch (System.Exception e)
            {
                // 잘못된 ip/port(예: 공백·금지 문자)로 URI 자체가 안 만들어지면 예외로 코루틴이 죽어
                // 실패 화면조차 뜨지 않았다 — '주소 형식' 원인으로 귀결시켜 UI에 맡긴다.
                Debug.LogWarning($"[Intro] 서버 헬스체크 URL 생성 실패 ({url}): {e.Message}");
                onDone(new HealthProbe(ServerHealthStatus.BadAddress, url, 0, e.Message));
                yield break;
            }
            using (req)
            {
                // 접속 토큰(보안 S2 2단계) — 다른 기기 서버가 토큰을 켰으면 HTTP는 Bearer 머리글만 받는다. 없으면 401로 "서버 없음"처럼 보였다.
                var bearer = ServerUrls.BearerHeader(S.Current.server.accessToken);
                if (bearer != null) req.SetRequestHeader("Authorization", bearer);
                req.timeout = HealthTimeoutSec;
                yield return req.SendWebRequest();

                // HTTP 오류(ProtocolError: 503 등)는 응답이 온 것이다 — 연결 실패·시간 초과(ConnectionError)·처리 오류만 전송 오류로 본다.
                bool transportError = req.result == UnityWebRequest.Result.ConnectionError || req.result == UnityWebRequest.Result.DataProcessingError;
                string body = null;
                try { body = req.downloadHandler != null ? req.downloadHandler.text : null; } catch (System.Exception) { body = null; }
                var status = IntroFlowModel.ClassifyHealth(req.responseCode, transportError, body, req.error);
                DebugLog.Verbose($"[Intro] 서버 헬스체크: {status} ({req.responseCode}, {req.error}, {url})");
                onDone(new HealthProbe(status, url, transportError ? 0 : req.responseCode, req.error));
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
