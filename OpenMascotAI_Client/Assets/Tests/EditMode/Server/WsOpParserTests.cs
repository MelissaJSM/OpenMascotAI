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
        [Test]
        public void QuickOp_IsFirstOccurrenceScan_NotStrictJson()
        {
            // 한계 고정: 엄밀한 파서가 아니라 키의 첫 출현을 잡는다 — 서버 프로토콜이 op를 최상위에 먼저 둔다는 전제.
            Assert.That(WsOpParser.QuickOp("{\"text\":\"x\",\"op\":\"chat_result\"}"), Is.EqualTo("chat_result"));
            Assert.That(WsOpParser.QuickOp("{\"op\":\"a\",\"nested\":{\"op\":\"b\"}}"), Is.EqualTo("a"));
        }

        [Test]
        public void QuickReqId_ReadsTopLevelReqId()
            => Assert.That(WsOpParser.QuickReqId("{\"op\":\"error\",\"code\":500,\"message\":\"x\",\"req_id\":\"r1\"}"), Is.EqualTo("r1"));

        [Test]
        public void QuickReqId_NullWhenAbsent()
            => Assert.That(WsOpParser.QuickReqId("{\"op\":\"error\",\"message\":\"x\"}"), Is.Null);
    }
}
