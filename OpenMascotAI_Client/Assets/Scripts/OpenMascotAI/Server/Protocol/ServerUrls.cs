// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/ServerUrls.cs
// 설정의 ip/port(+client_id·kind·name)로 클라가 쓰는 엔드포인트 URL을 한 번에 조립하는 불변 값 객체 — ws://…/ws, /audio/(port+1),
// /restart, /health, /upload/image, /asr, /asr/status, /asr/speaker/{enroll,calibrate,(DELETE)}.
// ServerClient.BuildUrlsFromSettings가 Build를 부른다. 순수 C#(Server.Protocol asmdef) — EditMode 테스트 대상.
// EN: Immutable bundle of every client-side endpoint URL derived from the configured ip/port and client id (plus the
//     optional device kind/name query); built once by ServerClient.BuildUrlsFromSettings. Pure and unit-tested.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>
    /// 서버 ip/port(+client id·기기 종류·이름)로부터 클라이언트가 쓰는 엔드포인트 URL 묶음을 조립합니다(불변).
    /// (ServerClient.BuildUrlsFromSettings의 문자열 조립 — 오디오 포트는 port+1, 숫자가 아니면 빈 문자열.
    ///  clientId가 null이면 빈 문자열로 취급한다.)
    /// </summary>
    public sealed class ServerUrls
    {
        /// <summary>ws://ip:port/ws?client_id=…(&amp;kind=…&amp;name=…) — WebSocket 접속 주소.</summary>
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

        /// <summary>
        /// 서버 주소(ip/host)가 이 PC인가 — localhost·127.0.0.0/8·::1·IPv4-mapped 루프백(::ffff:127.0.0.1)·이 PC를 뜻하는
        /// 미지정 주소(0.0.0.0·::)·빈 값(기본 localhost 폴백). 그 밖(다른 IP·호스트 이름)은 다른 기기로 본다(부록 S14 ④, 검토 5).
        /// 자비스는 다른 기기 서버가 이 PC의 앱·파일·전원을 조종할 수 있어 비루프백이면 경고·동의를 받는다.
        /// </summary>
        public static bool IsLoopbackHost(string ip)
        {
            var h = (ip ?? "").Trim();
            if (h.Length == 0) return true;                 // 빈 값 = 기본 localhost 폴백(Build와 같은 규칙)
            // [::1]·대괄호 IPv6 표기 정리
            if (h.Length >= 2 && h[0] == '[' && h[h.Length - 1] == ']') h = h.Substring(1, h.Length - 2);
            if (string.Equals(h, "localhost", StringComparison.OrdinalIgnoreCase)) return true;
            if (!System.Net.IPAddress.TryParse(h, out var addr)) return false;   // 그 밖의 호스트 이름은 다른 기기
            if (addr.IsIPv4MappedToIPv6) addr = addr.MapToIPv4();               // ::ffff:127.0.0.1 → 127.0.0.1
            if (System.Net.IPAddress.IsLoopback(addr)) return true;             // 127.0.0.0/8, ::1
            // 0.0.0.0·:: — 연결 대상으로 쓰이면 이 PC를 가리킨다(서버 기본 바인드 값을 그대로 적은 경우).
            return addr.Equals(System.Net.IPAddress.Any) || addr.Equals(System.Net.IPAddress.IPv6Any);
        }

        /// <summary>WebSocket·음성 파일 URL에 붙이는 접속 토큰 쿼리 이름(서버 access_guard.TOKEN_QUERY_KEY와 같다).</summary>
        public const string TokenQueryKey = "token";

        /// <summary>
        /// url 뒤에 token=… 쿼리를 붙인다(보안 S2 2단계 — WebSocket 접속 주소·음성 파일 주소). 토큰이 비면(공백뿐 포함) url 그대로.
        /// 이미 쿼리가 있으면 &amp;로 잇고, 값은 앞뒤 공백을 지운 뒤 Uri.EscapeDataString으로 인코딩한다. url이 null이면 빈 문자열로 본다.
        /// 결과 문자열에는 토큰이 들어 있으니 로그에 남기지 않는다(접속하는 순간에만 만든다).
        /// </summary>
        public static string WithToken(string url, string token)
        {
            url ??= "";
            var t = (token ?? "").Trim();
            if (t.Length == 0) return url;
            return url + (url.IndexOf('?') >= 0 ? "&" : "?") + TokenQueryKey + "=" + Uri.EscapeDataString(t);
        }

        /// <summary>HTTP Authorization 머리글 값 "Bearer &lt;토큰&gt;"(앞뒤 공백 제거) — 토큰이 비면 null(머리글을 붙이지 않는다).
        /// 머리글에 실을 수 없는 글자(한글 등 ASCII 밖·제어 문자)가 든 토큰도 null — 그대로 넘기면 UnityWebRequest가 요청을 만들다 실패한다
        /// (AccessTokenRules.IsHeaderSafe, 점검 2026-11-17 K-7). 그때는 머리글 없이 보내 서버가 거절하고(401) 화면이 접속 코드를 확인하라고 안내한다.</summary>
        public static string BearerHeader(string token)
        {
            var t = (token ?? "").Trim();
            return t.Length == 0 || !AccessTokenRules.IsHeaderSafe(t) ? null : "Bearer " + t;
        }

        /// <summary>ip/port/clientId(+기기 종류·이름)로 URL 묶음을 만든다. 빈 ip/port는 기본값으로, 앞뒤 공백은 잘라낸다. 예외를 던지지 않는다.
        /// kind·name이 공백이 아니면 ws 쿼리에 &amp;kind=·&amp;name=으로 덧붙인다 — 관리 패널 모니터링 탭 "접속:" 줄(스펙 2026-10-13 §4-1).</summary>
        public static ServerUrls Build(string ip, string port, string clientId, string kind = null, string name = null)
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
            var ws = $"ws://{ip}:{port}/ws?client_id={Uri.EscapeDataString(clientId ?? "")}";
            if (!string.IsNullOrWhiteSpace(kind)) ws += "&kind=" + Uri.EscapeDataString(kind.Trim());
            if (!string.IsNullOrWhiteSpace(name)) ws += "&name=" + Uri.EscapeDataString(name.Trim());
            return new ServerUrls(
                ws: ws,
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
