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
        }
    }
}
