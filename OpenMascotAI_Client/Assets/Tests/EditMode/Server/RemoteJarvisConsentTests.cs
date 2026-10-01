using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>
    /// 다른 기기 서버에서 자비스 도구를 쓸 때의 세션 동의 판정(부록 S14 ④·검토 1·3).
    /// 동의는 "이 세션에서 이 서버 주소"에만 유효하고, 확인을 띄울 수 없으면 켜지 않는다(fail-closed).
    /// </summary>
    public class RemoteJarvisConsentTests
    {
        // ── 동의가 필요한가: 루프백이면 불필요, 원격이면 같은 주소에 대한 세션 동의가 있을 때만 불필요 ──
        [TestCase("127.0.0.1", null, false)]
        [TestCase("localhost", null, false)]
        [TestCase("", null, false)]
        [TestCase("::ffff:127.0.0.1", null, false)]
        [TestCase("192.168.0.5", null, true)]
        [TestCase("192.168.0.5", "", true)]
        [TestCase("192.168.0.5", "192.168.0.5", false)]
        [TestCase(" 192.168.0.5 ", "192.168.0.5", false)]
        [TestCase("Server.Example.COM", "server.example.com", false)]
        [TestCase("192.168.0.5", "192.168.0.6", true)]     // 켠 채 다른 원격 주소로 바꾸면 다시 묻는다
        [TestCase("[fe80::1]", "fe80::1", false)]
        public void NeedsConsent_Table(string serverIp, string consentedHost, bool expected)
            => Assert.That(RemoteJarvisConsent.NeedsConsent(serverIp, consentedHost), Is.EqualTo(expected));

        [TestCase(" Host.Lan ", "host.lan")]
        [TestCase("[::1]", "::1")]
        [TestCase(null, "")]
        [TestCase("", "")]
        public void NormalizeHost_Table(string ip, string expected)
            => Assert.That(RemoteJarvisConsent.NormalizeHost(ip), Is.EqualTo(expected));

        /// <summary>
        /// 검토 1 — fail-closed: 확인 패널을 띄울 수 없거나(호스트 없음·예외) 답을 못 받으면 켜지 않는다.
        /// 켜는 길은 "물어볼 수 있었고 승인"뿐이다.
        /// </summary>
        [Test]
        public void Decide_OnlyGrantsWhenAskedAndApproved()
        {
            Assert.That(RemoteJarvisConsent.Decide(canAsk: true, answer: true), Is.EqualTo(RemoteConsentOutcome.Granted));
            Assert.That(RemoteJarvisConsent.Decide(canAsk: true, answer: false), Is.EqualTo(RemoteConsentOutcome.Declined));
            Assert.That(RemoteJarvisConsent.Decide(canAsk: false, answer: null), Is.EqualTo(RemoteConsentOutcome.CannotAsk));
            Assert.That(RemoteJarvisConsent.Decide(canAsk: true, answer: null), Is.EqualTo(RemoteConsentOutcome.CannotAsk), "예외로 답이 없으면 켜지 않는다");
            Assert.That(RemoteJarvisConsent.Decide(canAsk: false, answer: true), Is.EqualTo(RemoteConsentOutcome.CannotAsk), "물어볼 수 없었으면 답이 있어도 무효");
        }
    }
}
