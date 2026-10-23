using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>
    /// 채팅 턴 말풍선 문구(C1) — 전송 직후 "생각 중…"과 서버 error op의 사람 말 안내. 어디를 보면 되는지는 관리 패널 홈의 서버 상태(스펙 2026-10-16
    /// character-app-ui §5-2 — 캐릭터 앱 C9, 옛 '모니터링 탭의 LLM 로그'는 이제 없는 이름).
    /// </summary>
    public class ChatTurnNoticesTests
    {
        /// <summary>관리 패널 홈 탭 이름(부르는 쪽이 Intro/Model/PanelScreens.Home으로 넘긴다 — 이 테스트 어셈블리는 Intro를 모른다).</summary>
        const string Home = "홈";

        [Test]
        public void Thinking_IsShortStatus()
        {
            Assert.AreEqual("생각 중…", ChatTurnNotices.Thinking);
        }

        [Test]
        public void ServerError_WithMessage_ShowsReasonAndWhereToLook()
        {
            var text = ChatTurnNotices.ServerError("LLM 서버가 아직 준비되지 않았습니다", Home);
            Assert.AreEqual("답을 만들지 못했어요: LLM 서버가 아직 준비되지 않았습니다\n관리 패널 홈에서 서버 상태를 확인해 주세요.", text);
        }

        [Test]
        public void ServerError_EmptyMessage_StillPointsToTheHomeTab()
        {
            foreach (var m in new[] { null, "", "   \n " })
            {
                var text = ChatTurnNotices.ServerError(m, Home);
                Assert.AreEqual("답을 만들지 못했어요. 관리 패널 홈에서 서버 상태를 확인해 주세요.", text);
                StringAssert.DoesNotContain(":", text.Split('\n')[0], "사유가 없으면 콜론을 붙이지 않는다");
            }
        }

        [Test]
        public void ServerError_NamesTheScreenItIsGiven_AndNoOldNames()
        {
            // 화면 이름은 부르는 쪽이 준 이름 그대로(관리 패널이 이름을 바꾸면 PanelScreens 한 곳만) — 옛 이름(모니터링 탭·LLM 로그)은 남지 않는다
            foreach (var m in new[] { "", "timeout" })
            {
                var text = ChatTurnNotices.ServerError(m, "Home");
                StringAssert.Contains("관리 패널 Home에서", text);
                foreach (var old in new[] { "모니터링", "LLM", "로그" })
                    StringAssert.DoesNotContain(old, text, "옛 이름: " + old);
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
