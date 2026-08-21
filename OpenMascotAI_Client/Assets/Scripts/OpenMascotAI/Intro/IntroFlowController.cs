using System.Collections;
using System.IO;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using OpenMascotAI.Status;
using OpenMascotAI.Windows;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.Intro
{
    /// <summary>인트로 오케스트레이터 — 체크 단계를 순서대로 실행하는 코루틴 1개를 소유한다.
    /// 흐름: 페이드인 → 설정 로드 → 서버 /health 1회 → VAD 확보(없음/손상 시 자동 다운로드)
    /// → 페이드아웃 → MainScene. 실패 시 멈춰서 [재시도]/[그래도 시작]을 기다린다.
    /// 문구·전이는 IntroFlowModel, 다운로드는 FileDownloadService에 위임.</summary>
    public class IntroFlowController : MonoBehaviour
    {
        [Header("Wiring (베이크가 결선)")]
        [SerializeField] private IntroView view;
        [SerializeField] private TransparentApp transparentApp;

        [Header("VAD")]
        [SerializeField] private string vadFileName = "silero_vad.onnx";

        private const int HealthTimeoutSec = 3;

        private enum Decision { None, Retry, Continue }
        private Decision _decision;

        private void Awake()
        {
            // 버튼 배선은 코드에서 — 퍼시스턴트 리스너 베이크 금지 (5차 공사 원칙)
            view.RetryButton.onClick.AddListener(() => _decision = Decision.Retry);
            view.ContinueButton.onClick.AddListener(() => _decision = Decision.Continue);
        }

        private void Start()
        {
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return view.FadeIn();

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
                        success = true;   // 임시 — Task 10(RunUpdateCheck)이 채운다. 빈 case로 두면 매 부팅 실패 화면이 뜬다.
                        break;
                    case IntroStep.ServerHealth:
                        yield return CheckServerHealth(ok => success = ok);
                        break;
                    case IntroStep.VadEnsure:
                        yield return EnsureVadModel(ok => success = ok);
                        break;
                }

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
            SceneManager.LoadSceneAsync("MainScene");
        }

        /// <summary>서버 /health 1회 — 구 CheckServerHealth+IntroHealthCheck(같은 URL 중복 2회)를 통합.</summary>
        private IEnumerator CheckServerHealth(System.Action<bool> onDone)
        {
            string url = IntroFlowModel.HealthUrl(S.Current.server.ip, S.Current.server.port);
            using var req = UnityWebRequest.Get(url);
            req.timeout = HealthTimeoutSec;
            yield return req.SendWebRequest();

            bool ok = req.result == UnityWebRequest.Result.Success && req.responseCode == 200;
            if (S.Current.misc.debug) Debug.Log($"[Intro] 서버 헬스체크: {ok} ({url})");
            onDone(ok);
        }

        /// <summary>VAD 확보 — 존재+SHA1 일치면 통과, 아니면 자동 다운로드 (손상 파일은 삭제 후).</summary>
        private IEnumerator EnsureVadModel(System.Action<bool> onDone)
        {
            yield return null; // 상태 문구가 그려진 뒤 SHA1 동기 검사 (FileDownloadService 검증 패턴과 동일)

            string fullPath = IntroFlowModel.VadModelPath(Application.streamingAssetsPath, vadFileName);
            RuntimeState.VadModelPath = fullPath; // 구 IsExistedVadFind가 하던 경로 기록을 보존

            if (File.Exists(fullPath) &&
                DownloadMath.Sha1Matches(FileDownloadService.ComputeSha1(fullPath), DownloadSha1.VadExpectedSHA1))
            {
                RuntimeState.IsExistedVad = true;
                onDone(true);
                yield break;
            }

            FileDownloadService.SafeDeleteFile(fullPath); // 손상 파일 정리 후 재다운로드
            view.ShowDownload("VAD 모델 내려받는 중", "음성 인식에 필요한 파일을 준비하고 있습니다…");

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
