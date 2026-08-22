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

        private ServerUrls(string ws, string audioBase, string restart, string health,
                           string uploadImage, string asr, string asrStatus)
        {
            Ws = ws; AudioBase = audioBase; Restart = restart; Health = health;
            UploadImage = uploadImage; Asr = asr; AsrStatus = asrStatus;
        }

        public static ServerUrls Build(string ip, string port, string clientId)
        {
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
                asrStatus: $"http://{ip}:{port}/asr/status");
        }
    }
}
