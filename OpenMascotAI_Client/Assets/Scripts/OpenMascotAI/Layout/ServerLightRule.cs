// ──────────────────────────────────────────────────────────────────────────────
// Layout/ServerLightRule.cs
// 서버 상태등 판정(C6) — 소켓 열림·헬스 확인·접속 시도 결과를 연결 상태(ServerLink) 하나로 접고, 상태등 색 상태로 바꾼다. 순수.
// 서버 끊김은 Error(빨강)로 — 예전에는 On/Off 두 상태뿐이라 끊김이 "꺼 둔 것"과 같은 회색이었다.
// 첫 시도 결과가 나오기 전·붙은 뒤 헬스 확인 전은 "연결 중"(깜빡이지 않는 주황)이다. GUI/Widgets/StatusLights와 트레이 툴팁이 묻는다.
// EN: Pure server status-light rule (C6): socket open + health OK + attempt finished → ServerLink, then → light state.
//     Disconnected is red (it used to share Off's grey); before the first attempt resolves / before health OK it is a steady orange.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>서버 연결 상태(상태등·툴팁·트레이 툴팁 공용).</summary>
    public enum ServerLink
    {
        /// <summary>첫 접속 시도의 결과를 아직 모른다(기동 직후·서버 주소를 바꾼 직후).</summary>
        Connecting,
        /// <summary>소켓은 붙었고 서버 준비(헬스 확인)를 기다린다 — 모델을 올리는 중이면 길어진다.</summary>
        Preparing,
        /// <summary>연결됨(헬스 확인까지 끝).</summary>
        Connected,
        /// <summary>끊김 — 시도가 실패했거나 붙어 있다가 끊겼다(재접속 시도 중 포함).</summary>
        Disconnected,
        /// <summary>서버가 접속 토큰을 받아 주지 않았다(401, 보안 S2 2단계) — 토큰을 고치기 전에는 붙지 않는다.</summary>
        AccessDenied,
        /// <summary>틀린 시도가 많아 서버가 잠시 막았다(429) — 토큰을 이제 맞게 고쳤어도 서버의 실패 창(Retry-After)이 지날 때까지 막힌다(K8 검토 4).</summary>
        AccessThrottled,
    }

    /// <summary>서버 상태등 판정 규칙.</summary>
    public static class ServerLightRule
    {
        /// <summary>socketOpen = 웹소켓이 열려 있다, healthOk = 이번 연결의 /health 확인이 끝났다,
        /// attemptFinished = 지금 접속 대상에 대한 접속 시도가 한 번이라도 끝났다(성공·실패 무관).</summary>
        public static ServerLink Decide(bool socketOpen, bool healthOk, bool attemptFinished)
            => Decide(socketOpen, healthOk, attemptFinished, accessDenied: false);

        /// <summary>accessDenied = 마지막 접속 시도를 서버가 접속 토큰 문제로 거부했다(보안 S2 2단계) — 소켓이 닫혀 있으면 끊김 대신 AccessDenied.
        /// 소켓이 열려 있으면(그 뒤 붙었다) 무시한다.</summary>
        public static ServerLink Decide(bool socketOpen, bool healthOk, bool attemptFinished, bool accessDenied)
            => Decide(socketOpen, healthOk, attemptFinished, accessDenied, throttled: false);

        /// <summary>throttled = 그 거부가 실패가 많아 잠시 막힌 것(429)이다 — AccessDenied 대신 AccessThrottled(K8 검토 4). 거부 표식이 없으면 무시한다.</summary>
        public static ServerLink Decide(bool socketOpen, bool healthOk, bool attemptFinished, bool accessDenied, bool throttled)
        {
            if (socketOpen) return healthOk ? ServerLink.Connected : ServerLink.Preparing;
            if (accessDenied) return throttled ? ServerLink.AccessThrottled : ServerLink.AccessDenied;
            return attemptFinished ? ServerLink.Disconnected : ServerLink.Connecting;
        }

        /// <summary>연결 상태 → 상태등 색 상태. 연결됨 = 켜짐, 연결 중·준비 중 = 연결 중(주황), 끊김 = 오류(빨강).</summary>
        public static StatusLightState Light(ServerLink link) => link switch
        {
            ServerLink.Connected => StatusLightState.On,
            ServerLink.Disconnected => StatusLightState.Error,
            ServerLink.AccessDenied => StatusLightState.Error,
            ServerLink.AccessThrottled => StatusLightState.Error,
            _ => StatusLightState.Connecting,
        };
    }
}
