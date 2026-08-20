using System.IO;

namespace ProjectLucia.Intro
{
    /// <summary>인트로 체크 단계. 순서: LoadSettings → ServerHealth → VadEnsure → Done.</summary>
    public enum IntroStep { LoadSettings, ServerHealth, VadEnsure, Done }

    /// <summary>멈춤을 유발하는 실패 종류. LoadSettings는 실패 경로가 없다(settings.json 동기 로드 — 손상·읽기 실패도 기본값으로 기동).</summary>
    public enum IntroFailure { None, Server, Download }

    /// <summary>인트로 흐름의 순수 로직 — 전이·문구·버튼 구성·경로/URL 조립.
    /// 문구는 승인된 목업이 단일 출처다(임의 수정 금지).</summary>
    public static class IntroFlowModel
    {
        public static IntroStep Next(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => IntroStep.ServerHealth,
            IntroStep.ServerHealth => IntroStep.VadEnsure,
            _                      => IntroStep.Done,
        };

        public static string StatusText(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => "사용자 설정을 불러오고 있습니다…",
            IntroStep.ServerHealth => "서버 상태를 확인하고 있습니다…",
            IntroStep.VadEnsure    => "음성 인식에 필요한 파일을 확인하고 있습니다…",
            _                      => "시작합니다…",
        };

        public static IntroFailure FailureFor(IntroStep step) => step switch
        {
            IntroStep.ServerHealth => IntroFailure.Server,
            IntroStep.VadEnsure    => IntroFailure.Download,
            _                      => IntroFailure.None,
        };

        public static string FailureText(IntroFailure failure) => failure switch
        {
            IntroFailure.Server   => "서버에 연결할 수 없습니다. 서버가 켜져 있는지 확인해 주세요.",
            IntroFailure.Download => "VAD 모델을 내려받지 못했습니다. 네트워크 연결을 확인해 주세요.",
            _                     => "",
        };

        public static string ContinueLabel(IntroFailure failure) =>
            failure == IntroFailure.Download ? "그래도 시작 (음성 인식 꺼짐)" : "그래도 시작";

        /// <summary>구 IntroHealthCheck/MySQLManager.CheckServerHealth와 동일 규칙의 /health URL.</summary>
        public static string HealthUrl(string ip, string port) => $"http://{ip}:{port}/health";

        /// <summary>구 MicrophoneRecord.IsExistedVadFind와 동일 규칙의 VAD 모델 전체 경로.</summary>
        public static string VadModelPath(string streamingAssetsPath, string fileName) =>
            Path.Combine(streamingAssetsPath, "Vad", fileName);
    }
}
