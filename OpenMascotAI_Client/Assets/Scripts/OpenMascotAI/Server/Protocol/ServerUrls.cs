// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/ServerUrls.cs
// 설정의 ip/port(+client_id)로 클라가 쓰는 엔드포인트 URL을 한 번에 조립하는 불변 값 객체 — ws://…/ws, /audio/(port+1),
// /restart, /health, /upload/image, /asr, /asr/status, /asr/speaker/{enroll,calibrate,(DELETE)}.
// ServerClient.BuildUrlsFromSettings가 Build를 부른다. 순수 C#(Server.Protocol asmdef) — EditMode 테스트 대상.
// EN: Immutable bundle of every client-side endpoint URL derived from the configured ip/port and client id;
//     built once by ServerClient.BuildUrlsFromSettings. Pure and unit-tested.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>ws://ip:port/ws?client_id=… — WebSocket 접속 주소.</summary>
        public string Ws { get; }
        /// <summary>http://ip:(port+1)/audio/ — TTS WAV 기본 URL. 포트가 숫자가 아니면 빈 문자열.</summary>
        public string AudioBase { get; }
        /// <summary>POST /restart.</summary>
        public string Restart { get; }
        /// <summary>GET /health.</summary>
        public string Health { get; }
        /// <summary>POST /upload/image.</summary>
        public string UploadImage { get; }
        /// <summary>POST /asr.</summary>
        public string Asr { get; }
        /// <summary>GET /asr/status.</summary>
        public string AsrStatus { get; }
        /// <summary>POST /asr/speaker/enroll.</summary>
        public string SpeakerEnroll { get; }
        /// <summary>POST /asr/speaker/calibrate.</summary>
        public string SpeakerCalibrate { get; }
        /// <summary>DELETE /asr/speaker.</summary>
        public string SpeakerDelete { get; }

        /// <summary>Build 전용 생성자 — 조립된 문자열을 그대로 보관한다.</summary>
        private ServerUrls(string ws, string audioBase, string restart, string health,
                           string uploadImage, string asr, string asrStatus,
                           string speakerEnroll, string speakerCalibrate, string speakerDelete)
        {
            Ws = ws; AudioBase = audioBase; Restart = restart; Health = health;
            UploadImage = uploadImage; Asr = asr; AsrStatus = asrStatus;
            SpeakerEnroll = speakerEnroll; SpeakerCalibrate = speakerCalibrate; SpeakerDelete = speakerDelete;
        }

        /// <summary>ip가 비었을 때의 폴백 — 같은 PC의 로컬 서버.</summary>
        public const string DefaultIp = "localhost";
        /// <summary>port가 비었을 때의 폴백 — 서버 기본 포트(인트로 HealthUrl과 동일 규칙).</summary>
        public const string DefaultPort = "3545";

        /// <summary>ip/port/clientId로 URL 묶음을 만든다. 빈 ip/port는 기본값으로, 앞뒤 공백은 잘라낸다. 예외를 던지지 않는다.</summary>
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
