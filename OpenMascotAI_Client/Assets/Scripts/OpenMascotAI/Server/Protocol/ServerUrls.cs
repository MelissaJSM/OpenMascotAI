using System;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>
    /// 서버 ip/port(+client id)로부터 클라이언트가 쓰는 엔드포인트 URL 묶음을 조립합니다.
    /// (ServerClient.BuildUrlsFromSettings의 문자열 조립 — 오디오 포트는 port+1, 숫자가 아니면 빈 문자열)
    /// </summary>
    public sealed class ServerUrls
    {
        public string Ws;
        public string AudioBase;
        public string Restart;
        public string Health;
        public string UploadImage;
        public string Asr;
        public string AsrStatus;

        public static ServerUrls Build(string ip, string port, string clientId)
        {
            var u = new ServerUrls
            {
                Ws = $"ws://{ip}:{port}/ws?client_id={Uri.EscapeDataString(clientId)}",
                Restart = $"http://{ip}:{port}/restart",
                Health = $"http://{ip}:{port}/health",
                UploadImage = $"http://{ip}:{port}/upload/image",
                Asr = $"http://{ip}:{port}/asr",
                AsrStatus = $"http://{ip}:{port}/asr/status",
            };
            try
            {
                u.AudioBase = $"http://{ip}:{(int.Parse(port) + 1).ToString()}/audio/";
            }
            catch
            {
                u.AudioBase = "";
            }
            return u;
        }
    }
}
