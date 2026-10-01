using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    public class ServerUrlsTests
    {
        [Test]
        public void Build_FromIpPort_ProducesAllEndpoints()
        {
            var u = ServerUrls.Build("127.0.0.1", "3545", "cid");
            Assert.That(u.Ws, Is.EqualTo("ws://127.0.0.1:3545/ws?client_id=cid"));
            Assert.That(u.AudioBase, Is.EqualTo("http://127.0.0.1:3546/audio/"));
            Assert.That(u.Restart, Is.EqualTo("http://127.0.0.1:3545/restart"));
            Assert.That(u.Health, Is.EqualTo("http://127.0.0.1:3545/health"));
            Assert.That(u.UploadImage, Is.EqualTo("http://127.0.0.1:3545/upload/image"));
            Assert.That(u.Asr, Is.EqualTo("http://127.0.0.1:3545/asr"));
            Assert.That(u.AsrStatus, Is.EqualTo("http://127.0.0.1:3545/asr/status"));
            Assert.That(u.SpeakerEnroll, Is.EqualTo("http://127.0.0.1:3545/asr/speaker/enroll"));
            Assert.That(u.SpeakerCalibrate, Is.EqualTo("http://127.0.0.1:3545/asr/speaker/calibrate"));
            Assert.That(u.SpeakerDelete, Is.EqualTo("http://127.0.0.1:3545/asr/speaker"));
        }

        [Test]
        public void Build_NonNumericPort_AudioBaseIsEmpty_OthersIntact()
        {
            // 원본 동작: 오디오 포트(port+1) 계산만 try/catch — 실패해도 나머지 URL은 그대로 조립된다.
            var u = ServerUrls.Build("h", "abc", "cid");
            Assert.That(u.AudioBase, Is.EqualTo(""));
            Assert.That(u.Health, Is.EqualTo("http://h:abc/health"));
            Assert.That(u.Ws, Is.EqualTo("ws://h:abc/ws?client_id=cid"));
        }

        [Test]
        public void Build_EmptyIpPort_FallsBackToLocalServer()
        {
            // 인트로 IntroFlowModel.HealthUrl과 같은 기본값 — 두 경로의 판정이 어긋나면 "인트로 OK → 메인 미연결"이 된다.
            var u = ServerUrls.Build("", "", "cid");
            Assert.That(u.Ws, Is.EqualTo("ws://localhost:3545/ws?client_id=cid"));
            Assert.That(u.AudioBase, Is.EqualTo("http://localhost:3546/audio/"));
            Assert.That(ServerUrls.Build(null, "  ", "cid").Health, Is.EqualTo("http://localhost:3545/health"));
            Assert.That(ServerUrls.Build(" 10.0.0.2 ", " 9000 ", "cid").Health, Is.EqualTo("http://10.0.0.2:9000/health"));
        }

        [Test]
        public void Build_EscapesClientId_AndTreatsNullAsEmpty()
        {
            Assert.That(ServerUrls.Build("h", "1", "a b&c").Ws, Is.EqualTo("ws://h:1/ws?client_id=a%20b%26c"));
            Assert.That(ServerUrls.Build("h", "1", null).Ws, Is.EqualTo("ws://h:1/ws?client_id="));
        }

        // 부록 S14 ④ — 서버 주소가 이 PC(루프백)인지 판정(다른 기기면 자비스 켤 때 동의)
        [TestCase("", true)]
        [TestCase(null, true)]
        [TestCase("localhost", true)]
        [TestCase("127.0.0.1", true)]
        [TestCase("127.5.5.5", true)]
        [TestCase(" 127.0.0.1 ", true)]
        [TestCase("::1", true)]
        [TestCase("[::1]", true)]
        [TestCase("LocalHost", true)]
        // 검토 5 — IPv4-mapped IPv6 루프백·이 PC를 뜻하는 미지정 주소
        [TestCase("::ffff:127.0.0.1", true)]
        [TestCase("[::ffff:127.0.0.1]", true)]
        [TestCase("::ffff:7f00:1", true)]
        [TestCase("0.0.0.0", true)]
        [TestCase("::", true)]
        [TestCase("::ffff:192.168.0.5", false)]
        [TestCase("192.168.0.5", false)]
        [TestCase("10.0.0.2", false)]
        [TestCase("example.com", false)]
        [TestCase("128.0.0.1", false)]
        [TestCase("127.example", false)]        // 검토(최종) 6 — "127."로 시작해도 호스트 이름이면 다른 기기
        [TestCase("127.0.0.1.example.test", false)]
        public void IsLoopbackHost_Table(string ip, bool expected)
            => Assert.That(ServerUrls.IsLoopbackHost(ip), Is.EqualTo(expected));
    }
}
