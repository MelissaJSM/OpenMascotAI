using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>채팅 턴 말풍선 문구(C1) — 전송 직후 "생각 중…"과 서버 error op의 사람 말 안내.</summary>
    public class ChatTurnNoticesTests
    {
        [Test]
        public void Thinking_IsShortStatus()
        {
            Assert.AreEqual("생각 중…", ChatTurnNotices.Thinking);
        }

        [Test]
        public void ServerError_WithMessage_ShowsReasonAndWhereToLook()
        {
            var text = ChatTurnNotices.ServerError("LLM 서버가 아직 준비되지 않았습니다");
            StringAssert.StartsWith("답을 만들지 못했어요: LLM 서버가 아직 준비되지 않았습니다", text);
            StringAssert.Contains("모니터링 탭의 LLM 로그", text);
        }

        [Test]
        public void ServerError_EmptyMessage_StillPointsToLog()
        {
            foreach (var m in new[] { null, "", "   \n " })
            {
                var text = ChatTurnNotices.ServerError(m);
                StringAssert.StartsWith("답을 만들지 못했어요.", text);
                StringAssert.Contains("모니터링 탭의 LLM 로그", text);
                StringAssert.DoesNotContain(":", text.Split('\n')[0], "사유가 없으면 콜론을 붙이지 않는다");
            }
        }

        [Test]
        public void Reason_CollapsesLineBreaksAndSpaces()
        {
            Assert.AreEqual("HTTP 401 — invalid api key", ChatTurnNotices.Reason("  HTTP 401 —\r\n  invalid   api key \n"));
        }

        [Test]
        public void Reason_LongMessage_IsCutWithEllipsis()
        {
            var longMsg = new string('가', ChatTurnNotices.MaxReasonChars + 50);
            var reason = ChatTurnNotices.Reason(longMsg);
            Assert.AreEqual(ChatTurnNotices.MaxReasonChars + 1, reason.Length, "자른 길이 + 말줄임표 1자");
            StringAssert.EndsWith("…", reason);
        }

        [Test]
        public void ErrorSeconds_StaysBetweenFiveAndEight()
        {
            Assert.AreEqual(ChatTurnNotices.MinErrorSeconds, ChatTurnNotices.ErrorSeconds(""), 1e-4);
            Assert.AreEqual(ChatTurnNotices.MinErrorSeconds, ChatTurnNotices.ErrorSeconds(null), 1e-4);
            Assert.AreEqual(ChatTurnNotices.MaxErrorSeconds, ChatTurnNotices.ErrorSeconds(new string('a', 500)), 1e-4);
            float mid = ChatTurnNotices.ErrorSeconds(new string('a', 60));
            Assert.Greater(mid, ChatTurnNotices.MinErrorSeconds);
            Assert.Less(mid, ChatTurnNotices.MaxErrorSeconds);
            Assert.AreEqual(5f, ChatTurnNotices.MinErrorSeconds, 1e-4);
            Assert.AreEqual(8f, ChatTurnNotices.MaxErrorSeconds, 1e-4);
        }
    }
}
