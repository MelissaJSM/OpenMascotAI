using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>
    /// 로그창 '대화만 보기' 필터 — 서버가 배경 이벤트 턴에 붙이는 마커 판정.
    /// 마커 값은 서버와의 계약이므로(Core/server/handlers/{notification,observe}.py)
    /// 문자열 자체를 테스트로 못 박는다.
    /// </summary>
    public class ChatLogFilterTests
    {
        [Test]
        public void MarkerMatchesServerContract()
        {
            // 서버 record_log("System:BackgroundEvent", ...) 와 글자 단위로 같아야 한다.
            Assert.AreEqual("System:BackgroundEvent", ChatLogFilter.BackgroundEventUser);
        }

        [Test]
        public void BackgroundEventUserIsDetected()
        {
            Assert.IsTrue(ChatLogFilter.IsBackgroundEvent("System:BackgroundEvent"));
        }

        [Test]
        public void RealConversationIsNotBackgroundEvent()
        {
            Assert.IsFalse(ChatLogFilter.IsBackgroundEvent("안녕"));
            Assert.IsFalse(ChatLogFilter.IsBackgroundEvent(""));
            Assert.IsFalse(ChatLogFilter.IsBackgroundEvent(null));
        }

        [Test]
        public void UserTextMentioningTheMarkerIsStillConversation()
        {
            // 사용자가 그 문구를 대화에 인용해도 마커가 아니다 — 정확히 같을 때만 걸러진다.
            Assert.IsFalse(ChatLogFilter.IsBackgroundEvent("System:BackgroundEvent 가 뭐야?"));
            Assert.IsFalse(ChatLogFilter.IsBackgroundEvent("system:backgroundevent"));
        }

        [Test]
        public void ShowsEverythingWhenFilterIsOff()
        {
            Assert.IsTrue(ChatLogFilter.ShouldShow("System:BackgroundEvent", conversationOnly: false));
            Assert.IsTrue(ChatLogFilter.ShouldShow("안녕", conversationOnly: false));
        }

        [Test]
        public void HidesOnlyBackgroundEventsWhenFilterIsOn()
        {
            Assert.IsFalse(ChatLogFilter.ShouldShow("System:BackgroundEvent", conversationOnly: true));
            Assert.IsTrue(ChatLogFilter.ShouldShow("안녕", conversationOnly: true));
            Assert.IsTrue(ChatLogFilter.ShouldShow(null, conversationOnly: true));
        }

        // ── 표시 캡션(C12) — 먼저 말 건 턴은 사용자 말풍선에 마커 원문 대신 캡션을 보인다(마커 상수는 서버 계약이라 그대로).

        [Test]
        public void DisplayUserText_ReplacesOnlyTheMarker()
        {
            Assert.AreEqual(ChatLogFilter.BackgroundCaption, ChatLogFilter.DisplayUserText("System:BackgroundEvent"));
            Assert.AreEqual("안녕", ChatLogFilter.DisplayUserText("안녕"));
            Assert.AreEqual("System:BackgroundEvent 가 뭐야?", ChatLogFilter.DisplayUserText("System:BackgroundEvent 가 뭐야?"),
                "인용한 사람 말은 그대로");
            Assert.AreEqual("", ChatLogFilter.DisplayUserText(null));
        }

        [Test]
        public void BackgroundCaption_IsHumanText_NotTheMarker()
        {
            Assert.IsNotEmpty(ChatLogFilter.BackgroundCaption);
            StringAssert.DoesNotContain("System:", ChatLogFilter.BackgroundCaption);
        }
    }
}
