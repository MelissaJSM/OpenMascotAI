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
    }

    /// <summary>서버 상태등 판정 규칙.</summary>
    public static class ServerLightRule
    {
        /// <summary>socketOpen = 웹소켓이 열려 있다, healthOk = 이번 연결의 /health 확인이 끝났다,
        /// attemptFinished = 지금 접속 대상에 대한 접속 시도가 한 번이라도 끝났다(성공·실패 무관).</summary>
        public static ServerLink Decide(bool socketOpen, bool healthOk, bool attemptFinished)
        {
            if (socketOpen) return healthOk ? ServerLink.Connected : ServerLink.Preparing;
            return attemptFinished ? ServerLink.Disconnected : ServerLink.Connecting;
        }

        /// <summary>연결 상태 → 상태등 색 상태. 연결됨 = 켜짐, 연결 중·준비 중 = 연결 중(주황), 끊김 = 오류(빨강).</summary>
        public static StatusLightState Light(ServerLink link) => link switch
        {
            ServerLink.Connected => StatusLightState.On,
            ServerLink.Disconnected => StatusLightState.Error,
            _ => StatusLightState.Connecting,
        };
    }
}
