using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    public class WsOpParserTests
    {
        [Test]
        public void QuickOp_ReadsOpField()
            => Assert.That(WsOpParser.QuickOp("{\"op\":\"chat_result\",\"x\":1}"), Is.EqualTo("chat_result"));

        [Test]
        public void QuickOp_ReturnsNullWhenMissing()
            => Assert.That(WsOpParser.QuickOp("{\"x\":1}"), Is.Null);

        [Test]
        public void QuickRequestId_ReadsTopLevelRequestId()
            => Assert.That(WsOpParser.QuickRequestId("{\"op\":\"log_query_result\",\"request_id\":\"r1\"}"), Is.EqualTo("r1"));

        [Test]
        public void QuickRequestId_NullWhenAbsent()
            => Assert.That(WsOpParser.QuickRequestId("{\"op\":\"pong\"}"), Is.Null);
    }
}
