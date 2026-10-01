// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/RemoteJarvisConsent.cs
// 다른 기기(비루프백) 서버에서 자비스 도구를 쓸 때의 세션 동의 판정 — 순수 로직(부록 S14 ④, 검토 1·3).
// 설정 자비스 탭(켤 때)과 JarvisHost(도구 실행 전)가 같은 규칙을 쓴다. 동의는 "이 세션에서 이 서버 주소"에만 유효하다.
// EN: Pure session-consent rules for running Jarvis tools when the server is on another device (non-loopback).
//     Shared by the settings Jarvis tab (on enable) and JarvisHost (before each tool run); fail-closed.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Server.Protocol
{
    /// <summary>원격 서버 동의 확인의 결과 — 켜거나 실행하는 길은 Granted뿐이다(fail-closed).</summary>
    public enum RemoteConsentOutcome
    {
        /// <summary>확인을 띄웠고 사용자가 승인했다.</summary>
        Granted,
        /// <summary>확인을 띄웠고 사용자가 거부했다(또는 시간 초과).</summary>
        Declined,
        /// <summary>확인 패널을 띄울 수 없었거나 답을 받지 못했다 — 켜지 않는다.</summary>
        CannotAsk,
    }

    /// <summary>
    /// 원격 서버 자비스 동의 판정. 서버 주소가 루프백이면 동의가 필요 없고, 원격이면 같은 주소에 대한 세션 동의가
    /// 있을 때만 필요 없다 — 켠 채로 서버 주소를 다른 원격으로 바꾸면 다시 묻는다. 동의 상태 자체는 저장하지 않는다(세션 전용).
    /// </summary>
    public static class RemoteJarvisConsent
    {
        /// <summary>비교용 주소 정규화 — 앞뒤 공백·대괄호([::1]) 제거, 소문자. null은 빈 문자열.</summary>
        public static string NormalizeHost(string ip)
        {
            var h = (ip ?? "").Trim();
            if (h.Length >= 2 && h[0] == '[' && h[h.Length - 1] == ']') h = h.Substring(1, h.Length - 2);
            return h.ToLowerInvariant();
        }

        /// <summary>이 서버 주소로 자비스 도구를 쓰기 전에 동의가 필요한가 — 원격이고, 이 세션에 같은 주소 동의가 없을 때.</summary>
        /// <param name="serverIp">지금 연결 대상 서버 주소(설정의 server.ip).</param>
        /// <param name="consentedHost">이 세션에서 동의받은 주소(없으면 null·빈 값).</param>
        public static bool NeedsConsent(string serverIp, string consentedHost)
        {
            if (ServerUrls.IsLoopbackHost(serverIp)) return false;
            var consented = NormalizeHost(consentedHost);
            return consented.Length == 0 || consented != NormalizeHost(serverIp);
        }

        /// <summary>
        /// 동의 확인 결과 판정(검토 1 — fail-closed). 확인을 띄울 수 있었고(canAsk) 승인(answer=true)일 때만 Granted.
        /// 패널을 못 띄웠거나 예외로 답이 없으면(answer=null) CannotAsk — 어느 경우에도 "켠다"로 기울지 않는다.
        /// </summary>
        public static RemoteConsentOutcome Decide(bool canAsk, bool? answer)
        {
            if (!canAsk || answer == null) return RemoteConsentOutcome.CannotAsk;
            return answer.Value ? RemoteConsentOutcome.Granted : RemoteConsentOutcome.Declined;
        }
    }
}
