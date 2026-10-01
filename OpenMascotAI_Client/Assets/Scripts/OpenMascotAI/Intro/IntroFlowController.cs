// ──────────────────────────────────────────────────────────────────────────────
// Intro/IntroFlowController.cs
// 인트로 씬의 오케스트레이터(MonoBehaviour) — Start에서 코루틴 Run 하나를 띄워 설정 로드 → 업데이트 확인 → 서버 /health
// → VAD 확보 → MainScene 순으로 진행한다. 화면은 IntroView, 판정·문구는 IntroFlowModel/UpdateFlowModel,
// 네트워크·파일은 UpdateChecker/FileDownloadService에 위임한다. 인트로 씬에 베이크된 유일한 로직 컴포넌트.
// EN: MonoBehaviour that drives the intro scene as one coroutine (settings → update check → server health → VAD → MainScene).
//     Rendering goes through IntroView; decisions live in IntroFlowModel/UpdateFlowModel; I/O in UpdateChecker/FileDownloadService.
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
    /// 흐름: 페이드인 → 설정 로드 → 업데이트 확인(새 버전이면 묻고, 동의 시 내려받아 적용 모드로 재기동)
    /// → 서버 /health 1회 → VAD 확보(없음/손상 시 자동 다운로드) → 페이드아웃 → MainScene.
    /// 실패 시 멈춰서 [재시도]/[그래도 시작]을 기다린다.
    /// 문구·전이는 IntroFlowModel, 다운로드는 FileDownloadService에 위임.</summary>
    public class IntroFlowController : MonoBehaviour
    {
        /// <summary>인트로 화면 표현 컴포넌트 — 문구·바·버튼은 전부 이것을 통해 그린다.</summary>
        [Header("Wiring (베이크가 결선)")]
        [SerializeField] private IntroView view;
        /// <summary>투명 창 관리자 — 첫 프레임 뒤 클릭 가능 창 스타일을 적용하는 데 쓴다.</summary>
        [SerializeField] private TransparentApp transparentApp;

        /// <summary>StreamingAssets/Vad/ 아래 VAD 모델 파일명.</summary>
        [Header("VAD")]
        [SerializeField] private string vadFileName = "silero_vad.onnx";

        /// <summary>/health 요청 타임아웃(초) — 선행 검사 대기 기한도 이 값+2초.</summary>
        private const int HealthTimeoutSec = 3;

        /// <summary>실패/질문 화면에서 사용자가 누른 버튼 — Retry는 왼쪽(재시도/지금 업데이트), Continue는 오른쪽(그래도 시작/나중에).</summary>
        private enum Decision { None, Retry, Continue }
        private Decision _decision;   // 버튼 리스너가 쓰고 Run 코루틴이 WaitUntil로 읽는다

        /// <summary>서버 헬스체크 선행 결과 — UpdateCheck 단계 시작 시 함께 띄우고 ServerHealth 단계가 소비한다(서로 독립).
        /// UpdateCheck를 재시도하면 Begin()으로 세대가 바뀌어 이전 검사의 늦은 결과는 버려진다(순차 실행과 같은 '업데이트 뒤의 최신 상태').</summary>
        private readonly PrefetchSlot<bool> _healthPrefetch = new PrefetchSlot<bool>();

        /// <summary>두 버튼을 _decision 갱신에 결선한다.</summary>
        private void Awake()
        {
            // 버튼 배선은 코드에서 — 퍼시스턴트 리스너 베이크 금지 (5차 공사 원칙)
            view.RetryButton.onClick.AddListener(() => _decision = Decision.Retry);
            view.ContinueButton.onClick.AddListener(() => _decision = Decision.Continue);
        }

        /// <summary>인트로 흐름 코루틴을 띄운다(한 번).</summary>
        private void Start()
        {
            StartCoroutine(Run());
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

        /// <summary>인트로 본 흐름 — 언어 적용·페이드인 뒤 IntroStep을 Done까지 돌린다. 단계가 실패하면 실패 화면을 띄우고
        /// [재시도](같은 단계 재실행) 또는 [그래도 시작](다음 단계로)을 기다린다. 끝나면 페이드아웃 후 MainScene을 비동기 로드.
        /// 업데이트를 적용하는 경우 RunUpdateCheck 안에서 프로세스가 종료되므로 여기로 돌아오지 않는다.</summary>
        private IEnumerator Run()
        {
            // 첫 로딩 문구부터 고른 언어로 — 언어를 맞추고 인트로 씬에 구운 텍스트를 번역한다(스펙 2026-09-15 ui-i18n §4-3·§4-5)
            SaveController.EnsureSettingsLoaded();
            OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(gameObject.scene);
            OpenMascotAI.GUI.Localize.LocDebugProbe.EnsureInstalled();
            yield return view.FadeIn();
            MarkStartup("fade_in");

            // 창 스타일: 프레임 ≥1 시점이라 TransparentApp.Start(_hWnd 초기화)가 끝났음이 보장된다.
            // Toggle=true(클릭 가능) — 인트로는 실패 화면 버튼을 클릭해야 한다 (구 인트로는 버튼이 없어 false였음).
            transparentApp.Toggle = true;
            transparentApp.SetWindows();

            var step = IntroStep.LoadSettings;
            while (step != IntroStep.Done)
            {
                view.ShowLoading(IntroFlowModel.StatusText(step));

                bool success = false;
                switch (step)
                {
                    case IntroStep.LoadSettings:
                        SaveController.EnsureSettingsLoaded();
                        success = true;
                        break;
                    case IntroStep.UpdateCheck:
                        // 헬스체크는 업데이트 확인과 독립(설정만 필요) — 같은 프레임에 먼저 띄워 두고 ServerHealth 단계에서 결과만 받는다.
                        // 실패 판정·UI 순서는 단계 순서 그대로(업데이트 실패가 먼저, 서버 실패는 그 다음) — 표식 update_check는
                        // 병렬 구간 전체, health는 남은 대기(대개 0ms)를 뜻한다.
                        BeginHealthPrefetch();
                        yield return RunUpdateCheck(ok => success = ok);
                        break;
                    case IntroStep.ServerHealth:
                        yield return TakeOrCheckServerHealth(ok => success = ok);
                        break;
                    case IntroStep.VadEnsure:
                        yield return EnsureVadModel(ok => success = ok);
                        break;
                }

                MarkStartup(success ? StepLabel(step) : StepLabel(step) + "_fail");
                if (!success)
                {
                    var failure = IntroFlowModel.FailureFor(step);
                    view.ShowFailure(IntroFlowModel.FailureText(failure), IntroFlowModel.ContinueLabel(failure));
                    _decision = Decision.None;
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

        /// <summary>업데이트 확인(스펙 §2). 확인 실패·오프라인·최신·건너뛴 버전 → 조용히 통과.
        /// 새 버전이면 [지금 업데이트]/[나중에] — 나중에는 그 태그를 기억해 다시 묻지 않는다.
        /// 지금 업데이트 뒤의 실패만 onDone(false) → 일반 실패 화면([재시도]=이 단계 재실행, [그래도 시작]=업데이트 없이 부팅).
        /// 성공하면 적용 모드 프로세스를 띄우고 현 프로세스를 종료한다(이 코루틴은 돌아오지 않는다).
        /// 설정창 [지금 업데이트] → pendingTag → 재시작 뒤 프롬프트 없이 진행(ShouldAutoProceed).</summary>
        private IEnumerator RunUpdateCheck(System.Action<bool> onDone)
        {
            string appDir = UpdateChecker.AppDir;
            UpdateChecker.CleanupLeftovers(appDir);   // 직전 업데이트의 _update/ 잔재 (apply.log → update-last.log)

            var u = S.Current.update;
            // [지금 업데이트](설정창)가 남긴 태그 — 소비 즉시 비운다(실패해도 다음 부팅에 자동 재시도하지 않음)
            string pending = u.pendingTag ?? "";
            if (pending.Length > 0)
            {
                u.pendingTag = "";
                // 표식 소비는 자동 기록(SaveAuto, D22) — 못 읽은 세션이면 건너뛴다(그 세션의 pendingTag는 기본값 ""라 여기 오지도 않는다).
                if (!S.SaveAuto()) DebugLog.Verbose("[Intro] pendingTag 소비 저장 실패 — 다음 부팅에 한 번 더 자동 진행될 수 있다");
            }

            if (!u.checkOnStartup && pending.Length == 0) { onDone(true); yield break; }
            // 에디터: 프로젝트 루트가 '앱 폴더'가 되므로 override를 일부러 준 경우에만 흐름을 태운다(적용 단계는 아래서 차단).
            bool overrideActive = !string.IsNullOrWhiteSpace(u.feedUrlOverride);
            if (Application.isEditor && !overrideActive) { onDone(true); yield break; }

            ReleaseInfo info = null; string err = null;
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), overrideActive, (i, e) => { info = i; err = e; });
            if (info == null)
            {
                DebugLog.Verbose("[Intro] 업데이트 확인 건너뜀: " + err);
                onDone(true); yield break;
            }

            bool autoProceed = pending.Length > 0 && UpdateFlowModel.ShouldAutoProceed(pending, info.Tag, Application.version);
            if (!autoProceed)
            {
                // checkOnStartup이 꺼진 채 pendingTag만 있고 그 사이 더 새 버전이 나온 경우 → 스펙대로 '일반 흐름' = 조용히 통과
                if (!UpdateFlowModel.ShouldAsk(u.checkOnStartup, Application.version, info.Tag, u.skippedVersion)) { onDone(true); yield break; }

                view.ShowPrompt(UpdateFlowModel.PromptText(Application.version, info.Tag),
                    UpdateFlowModel.UpdateNowLabel, UpdateFlowModel.LaterLabel);
                _decision = Decision.None;
                yield return new WaitUntil(() => _decision != Decision.None);
                if (_decision == Decision.Continue)   // 나중에
                {
                    u.skippedVersion = info.Tag;
                    // [나중에]는 다시 묻지 않을 버전의 기록이라 자동 저장(SaveAuto, D22 재검토) — 못 읽은 세션은 기본값으로 떠서 전에 건너뛴 버전도
                    // 다시 묻는데, 여기서 Save로 쓰면 그 순간 실파일이 기본값으로 덮인다. 메모리에는 남겨 같은 세션의 소프트 재시작에서는 다시 묻지 않는다.
                    if (!S.SaveAuto()) DebugLog.Verbose("[Intro] skippedVersion 저장 안 됨(못 읽은 세션이면 이번 세션만 기억) — 다음 부팅에 다시 묻는다");
                    onDone(true); yield break;
                }
            }
            else DebugLog.Verbose("[Intro] pendingTag " + pending + " — 묻지 않고 바로 업데이트");

            // 지금 업데이트 (또는 pendingTag 자동 진행)
            view.ShowDownload(UpdateFlowModel.DownloadLabel, UpdateFlowModel.DownloadingStatus(info.Tag));
            bool staged = false; string stageErr = null;
            yield return UpdateChecker.DownloadAndStage(info, appDir, overrideActive,
                onProgress: (p, elapsed) => view.SetDownloadProgress(p,
                    DownloadMath.ProgressMeta(p, DownloadMath.EstimateRemainingSeconds(p, elapsed))),
                onStatus: view.SetStatus,
                done: (ok, e) => { staged = ok; stageErr = e; });
            if (!staged)
            {
                Debug.LogWarning("[Intro] 업데이트 실패: " + stageErr);
                onDone(false); yield break;
            }
            if (Application.isEditor)
            {
                Debug.Log("[Intro] 에디터 — 적용 단계 생략(스테이징까지만): " + UpdatePlan.StageDir(appDir));
                onDone(true); yield break;
            }
            if (!UpdateChecker.LaunchApplier(appDir, UpdateChecker.CurrentPid))
            {
                Debug.LogWarning("[Intro] 적용기 기동 실패");
                onDone(false); yield break;
            }

            view.ShowLoading(UpdateFlowModel.RestartingStatus);
            Application.Quit();
            yield return new WaitForSecondsRealtime(10f);   // Quit은 프레임 끝에 처리 — 그동안 다음 단계로 넘어가지 않게 붙잡는다
            Debug.LogWarning("[Intro] Quit이 10초 안에 처리되지 않음 — 실패 화면으로");
            onDone(false);
        }

        /// <summary>헬스체크를 별도 코루틴으로 먼저 띄운다(UpdateCheck 단계와 병렬). 결과는 _healthPrefetch로.</summary>
        private void BeginHealthPrefetch()
        {
            int token = _healthPrefetch.Begin();
            StartCoroutine(CheckServerHealth(ok => _healthPrefetch.Complete(token, ok)));
        }

        /// <summary>ServerHealth 단계 — 선행 결과가 있으면(또는 곧 오면) 그것을 쓰고, 없으면(이 단계 [재시도] 등) 직접 검사한다.
        /// 선행 코루틴이 어떤 이유로 죽어 영영 안 오면 요청 타임아웃+여유 뒤 직접 검사로 폴백 — 인트로가 멈추지 않게.</summary>
        private IEnumerator TakeOrCheckServerHealth(System.Action<bool> onDone)
        {
            if (_healthPrefetch.IsPending)
            {
                float deadline = Time.realtimeSinceStartup + HealthTimeoutSec + 2f;
                while (_healthPrefetch.IsPending && Time.realtimeSinceStartup < deadline) yield return null;
                // 만료 — 선행 검사를 버린다(세대 무효화). 그래야 이 뒤에 늦게 도착한 결과가 슬롯에 남아 다음 [재시도]의 TryTake로 소비되지 않는다.
                if (_healthPrefetch.IsPending) _healthPrefetch.Discard();
            }
            if (_healthPrefetch.TryTake(out bool prefetched)) { onDone(prefetched); yield break; }
            yield return CheckServerHealth(onDone);
        }

        /// <summary>서버 /health 1회 — 구 CheckServerHealth+IntroHealthCheck(같은 URL 중복 2회)를 통합.</summary>
        private IEnumerator CheckServerHealth(System.Action<bool> onDone)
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
                onDone(false);
                yield break;
            }
            using (req)
            {
                req.timeout = HealthTimeoutSec;
                yield return req.SendWebRequest();

                bool ok = req.result == UnityWebRequest.Result.Success && req.responseCode == 200;
                DebugLog.Verbose($"[Intro] 서버 헬스체크: {ok} ({url})");
                onDone(ok);
            }
        }

        /// <summary>VAD 확보 — 존재+SHA1 일치면 통과, 아니면 자동 다운로드 (손상 파일은 삭제 후).</summary>
        private IEnumerator EnsureVadModel(System.Action<bool> onDone)
        {
            string fullPath = IntroFlowModel.VadModelPath(Application.streamingAssetsPath, vadFileName);
            RuntimeState.VadModelPath = fullPath; // 구 IsExistedVadFind가 하던 경로 기록을 보존

            if (File.Exists(fullPath))
            {
                // SHA1(파일 크기 비례)은 워커에서 — 메인 스레드는 상태 문구를 그리며 완료만 기다린다.
                // ComputeSha1은 예외를 삼키고 null을 돌려주므로(불일치 → 재다운로드) 판정 규칙은 동기 시절과 같다.
                var sha1Task = Task.Run(() => FileDownloadService.ComputeSha1(fullPath));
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
                    RuntimeState.IsExistedVad = true;
                    onDone(true);
                    yield break;
                }
            }

            FileDownloadService.SafeDeleteFile(fullPath); // 손상 파일 정리 후 재다운로드
            view.ShowDownload(Loc.T("VAD 모델 내려받는 중"), Loc.T("음성 인식에 필요한 파일을 준비하고 있습니다…"));

            var handle = new FileDownloadService.Handle();
            yield return StartCoroutine(FileDownloadService.Download(
                DownloadUrl.VadUrl, fullPath, DownloadSha1.VadExpectedSHA1,
                onPhase: null,
                onProgress: (progress, elapsed) => view.SetDownloadProgress(progress,
                    DownloadMath.ProgressMeta(progress, DownloadMath.EstimateRemainingSeconds(progress, elapsed))),
                handle));

            RuntimeState.IsExistedVad = handle.Success;
            onDone(handle.Success);
        }
    }
}
