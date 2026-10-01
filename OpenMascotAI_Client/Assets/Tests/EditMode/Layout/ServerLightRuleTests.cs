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
