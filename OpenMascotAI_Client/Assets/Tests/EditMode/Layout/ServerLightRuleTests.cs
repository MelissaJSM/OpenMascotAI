using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>서버 상태등(C6) — 끊김은 빨강(Error), 첫 연결 전·준비 중은 주황(Connecting, 깜빡이지 않음), 연결은 켜짐.</summary>
    public class ServerLightRuleTests
    {
        // 인자 순서: socketOpen, healthOk, attemptFinished
        [Test]
        public void BeforeFirstAttemptResult_IsConnecting()
            => Assert.AreEqual(ServerLink.Connecting, ServerLightRule.Decide(false, false, false));

        [Test]
        public void SocketOpen_HealthPending_IsPreparing()
            => Assert.AreEqual(ServerLink.Preparing, ServerLightRule.Decide(true, false, true));

        [Test]
        public void SocketOpen_HealthOk_IsConnected()
            => Assert.AreEqual(ServerLink.Connected, ServerLightRule.Decide(true, true, true));

        [Test]
        public void ClosedAfterAnAttempt_IsDisconnected()
        {
            // 첫 시도가 실패했거나, 붙어 있다가 끊겼다 — 회색(꺼짐)이 아니라 빨강으로 보여야 "꺼 둔 것"과 구분된다.
            Assert.AreEqual(ServerLink.Disconnected, ServerLightRule.Decide(false, false, true));
            Assert.AreEqual(ServerLink.Disconnected, ServerLightRule.Decide(false, true, true), "헬스 표식이 남아 있어도 소켓이 닫혔으면 끊김");
        }

        [Test]
        public void Light_MapsLinkToState()
        {
            Assert.AreEqual(StatusLightState.On, ServerLightRule.Light(ServerLink.Connected));
            Assert.AreEqual(StatusLightState.Connecting, ServerLightRule.Light(ServerLink.Connecting));
            Assert.AreEqual(StatusLightState.Connecting, ServerLightRule.Light(ServerLink.Preparing));
            Assert.AreEqual(StatusLightState.Error, ServerLightRule.Light(ServerLink.Disconnected));
        }

        // 접속 토큰 거부(보안 S2 2단계, S7 검토 (d)) — 끊김과 따로 보여 "서버가 꺼졌다"로 오인하지 않게
        [Test]
        public void AccessDenied_WhenClosedAndServerRejectedTheToken()
        {
            Assert.AreEqual(ServerLink.AccessDenied, ServerLightRule.Decide(false, false, true, accessDenied: true));
            Assert.AreEqual(ServerLink.AccessDenied, ServerLightRule.Decide(false, false, false, accessDenied: true), "첫 시도부터 거부");
            Assert.AreEqual(ServerLink.Connected, ServerLightRule.Decide(true, true, true, accessDenied: true), "붙었으면 거부 표식은 낡은 것");
            Assert.AreEqual(ServerLink.Disconnected, ServerLightRule.Decide(false, false, true, accessDenied: false));
        }

        [Test]
        public void AccessDenied_IsRed()
            => Assert.AreEqual(StatusLightState.Error, ServerLightRule.Light(ServerLink.AccessDenied));

        // 실패가 많아 잠시 막힘(429) — 토큰을 이제 맞게 고쳤어도 서버의 실패 창이 지날 때까지 막힌다. "토큰이 맞지 않아요"와 따로 보인다(K8 검토 4).
        [Test]
        public void AccessThrottled_WhenServerSaysTooManyAttempts()
        {
            Assert.AreEqual(ServerLink.AccessThrottled, ServerLightRule.Decide(false, false, true, accessDenied: true, throttled: true));
            Assert.AreEqual(ServerLink.AccessDenied, ServerLightRule.Decide(false, false, true, accessDenied: true, throttled: false));
            Assert.AreEqual(ServerLink.Disconnected, ServerLightRule.Decide(false, false, true, accessDenied: false, throttled: true), "거부 표식이 없으면 무시");
            Assert.AreEqual(ServerLink.Connected, ServerLightRule.Decide(true, true, true, accessDenied: true, throttled: true), "붙었으면 낡은 표식");
            Assert.AreEqual(StatusLightState.Error, ServerLightRule.Light(ServerLink.AccessThrottled));
        }

        [Test]
        public void Connecting_IsOrangeAndDistinctFromOffAndError()
        {
            var c = StatusLightPalette.For(StatusLightState.Connecting);
            Assert.AreEqual(UiTheme.Warning, c, "연결 중 = 주황(Warning)");
            Assert.AreNotEqual(StatusLightPalette.For(StatusLightState.Off), c);
            Assert.AreNotEqual(StatusLightPalette.For(StatusLightState.Error), c);
            Assert.AreNotEqual(StatusLightPalette.For(StatusLightState.On), c);
        }
    }
}
