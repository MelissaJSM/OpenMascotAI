using System;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>
    /// 서버 ip/port(+client id)로부터 클라이언트가 쓰는 엔드포인트 URL 묶음을 조립합니다(불변).
    /// (ServerClient.BuildUrlsFromSettings의 문자열 조립 — 오디오 포트는 port+1, 숫자가 아니면 빈 문자열.
    ///  clientId가 null이면 빈 문자열로 취급한다.)
    /// </summary>
    public sealed class ServerUrls
    {
        public string Ws { get; }
        public string AudioBase { get; }
        public string Restart { get; }
        public string Health { get; }
        public string UploadImage { get; }
        public string Asr { get; }
        public string AsrStatus { get; }
        public string SpeakerEnroll { get; }
        public string SpeakerCalibrate { get; }
        public string SpeakerDelete { get; }

        private ServerUrls(string ws, string audioBase, string restart, string health,
                           string uploadImage, string asr, string asrStatus,
                           string speakerEnroll, string speakerCalibrate, string speakerDelete)
        {
            Ws = ws; AudioBase = audioBase; Restart = restart; Health = health;
            UploadImage = uploadImage; Asr = asr; AsrStatus = asrStatus;
            SpeakerEnroll = speakerEnroll; SpeakerCalibrate = speakerCalibrate; SpeakerDelete = speakerDelete;
        }

        public const string DefaultIp = "localhost";
        public const string DefaultPort = "3545";

        public static ServerUrls Build(string ip, string port, string clientId)
        {
            // 신규 설치(빈 settings)에서 인트로 HealthUrl과 같은 규칙으로 로컬 서버에 폴백 — 빈 값이면 "ws://:/ws"가 되어
            // Uri 예외 → ConnectLoop가 조용히 재시도만 반복(메인 씬 영구 미연결)하던 불일치 방지.
            if (string.IsNullOrWhiteSpace(ip)) ip = DefaultIp; else ip = ip.Trim();
            if (string.IsNullOrWhiteSpace(port)) port = DefaultPort; else port = port.Trim();
            string audioBase;
            try
            {
                audioBase = $"http://{ip}:{(int.Parse(port) + 1).ToString()}/audio/";
            }
            catch
            {
                audioBase = "";
            }
            return new ServerUrls(
                ws: $"ws://{ip}:{port}/ws?client_id={Uri.EscapeDataString(clientId ?? "")}",
                audioBase: audioBase,
                restart: $"http://{ip}:{port}/restart",
                health: $"http://{ip}:{port}/health",
                uploadImage: $"http://{ip}:{port}/upload/image",
                asr: $"http://{ip}:{port}/asr",
                asrStatus: $"http://{ip}:{port}/asr/status",
                speakerEnroll: $"http://{ip}:{port}/asr/speaker/enroll",
                speakerCalibrate: $"http://{ip}:{port}/asr/speaker/calibrate",
                speakerDelete: $"http://{ip}:{port}/asr/speaker");
        }
    }
}
