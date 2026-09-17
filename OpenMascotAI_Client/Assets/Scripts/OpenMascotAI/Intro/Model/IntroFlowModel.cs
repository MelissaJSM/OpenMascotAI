// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/IntroFlowModel.cs
// 인트로 흐름의 순수 로직 — 단계 열거(IntroStep)·실패 종류(IntroFailure)·전이·상태/실패 문구·버튼 라벨·/health URL·VAD 경로.
// IntroFlowController가 매 단계 부른다. 엔진 비의존 어셈블리라 EditMode 테스트가 문구·전이를 검사한다.
// EN: Pure intro-flow rules: step/failure enums, transitions, status and failure copy, button labels, health URL and
//     VAD path. Consumed by IntroFlowController; engine-free so EditMode tests cover it.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Intro
{
    /// <summary>인트로 체크 단계. 순서: LoadSettings → UpdateCheck → ServerHealth → VadEnsure → Done.
    /// UpdateCheck는 설정 뒤(토글·건너뛴 버전), 서버 앞(서버가 꺼져 있어도 업데이트는 돼야 한다).</summary>
    public enum IntroStep { LoadSettings, UpdateCheck, ServerHealth, VadEnsure, Done }

    /// <summary>멈춤을 유발하는 실패 종류. LoadSettings는 실패 경로가 없다(settings.json 동기 로드 — 손상·읽기 실패도 기본값으로 기동).
    /// Update는 '확인' 실패가 아니라 사용자가 [지금 업데이트]를 누른 뒤의 실패만이다(확인 실패는 조용히 통과).</summary>
    public enum IntroFailure { None, Server, Download, Update }

    /// <summary>인트로 흐름의 순수 로직 — 전이·문구·버튼 구성·경로/URL 조립.
    /// 문구는 승인된 목업이 단일 출처다(임의 수정 금지).</summary>
    public static class IntroFlowModel
    {
        /// <summary>다음 단계 — 선형 순서. Done 이후는 Done.</summary>
        public static IntroStep Next(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => IntroStep.UpdateCheck,
            IntroStep.UpdateCheck  => IntroStep.ServerHealth,
            IntroStep.ServerHealth => IntroStep.VadEnsure,
            _                      => IntroStep.Done,
        };

        /// <summary>단계 진행 중 로딩 문구. Done은 "시작합니다…".</summary>
        public static string StatusText(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => Loc.T("사용자 설정을 불러오고 있습니다…"),
            IntroStep.UpdateCheck  => Loc.T("업데이트를 확인하고 있습니다…"),
            IntroStep.ServerHealth => Loc.T("서버 상태를 확인하고 있습니다…"),
            IntroStep.VadEnsure    => Loc.T("음성 인식에 필요한 파일을 확인하고 있습니다…"),
            _                      => Loc.T("시작합니다…"),
        };

        /// <summary>단계가 실패했을 때의 실패 종류. LoadSettings·Done은 None.</summary>
        public static IntroFailure FailureFor(IntroStep step) => step switch
        {
            IntroStep.UpdateCheck  => IntroFailure.Update,
            IntroStep.ServerHealth => IntroFailure.Server,
            IntroStep.VadEnsure    => IntroFailure.Download,
            _                      => IntroFailure.None,
        };

        /// <summary>실패 화면의 안내 문구. None은 빈 문자열.</summary>
        public static string FailureText(IntroFailure failure) => failure switch
        {
            IntroFailure.Server   => Loc.T("서버에 연결할 수 없습니다. 서버가 켜져 있는지 확인해 주세요."),
            IntroFailure.Download => Loc.T("VAD 모델을 내려받지 못했습니다. 네트워크 연결을 확인해 주세요."),
            IntroFailure.Update   => Loc.T("업데이트에 실패했습니다. 네트워크 연결을 확인해 주세요."),
            _                     => "",
        };

        /// <summary>실패 화면 [그래도 시작] 버튼 라벨 — 무엇을 포기하고 시작하는지 괄호로 덧붙인다.</summary>
        public static string ContinueLabel(IntroFailure failure) => failure switch
        {
            IntroFailure.Download => Loc.T("그래도 시작 (음성 인식 꺼짐)"),
            IntroFailure.Update   => Loc.T("그래도 시작 (업데이트 없이)"),
            _                     => Loc.T("그래도 시작"),
        };

        /// <summary>설정에 ip가 비어 있을 때의 /health 대상 호스트.</summary>
        public const string DefaultServerIp = "localhost";
        /// <summary>설정에 port가 비어 있을 때의 /health 대상 포트(서버 기본 3545).</summary>
        public const string DefaultServerPort = "3545";

        /// <summary>구 IntroHealthCheck/MySQLManager.CheckServerHealth와 동일 규칙의 /health URL.
        /// ip/port가 비어 있으면(신규 설치·손상 설정) 기본 로컬 서버로 폴백해 유효한 URI를 보장한다.</summary>
        public static string HealthUrl(string ip, string port)
        {
            if (string.IsNullOrWhiteSpace(ip)) ip = DefaultServerIp;
            if (string.IsNullOrWhiteSpace(port)) port = DefaultServerPort;
            return $"http://{ip.Trim()}:{port.Trim()}/health";
        }

        /// <summary>구 MicrophoneRecord.IsExistedVadFind와 동일 규칙의 VAD 모델 전체 경로.</summary>
        public static string VadModelPath(string streamingAssetsPath, string fileName) =>
            Path.Combine(streamingAssetsPath, "Vad", fileName);
    }
}
