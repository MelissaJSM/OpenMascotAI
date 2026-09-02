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
    }
}
