using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>채팅 입력 전송 판정(C2·C4) — 보내지 못하는 사유와 그때의 안내, 입력창 글을 남길지.</summary>
    public class ChatSendRulesTests
    {
        static ChatSendVerdict Typed(string text, bool keyboard = true, bool locked = false, bool settingsOpen = false, bool connected = true)
            => ChatSendRules.Decide(text, fromVoice: false, keyboardEnabled: keyboard, locked: locked, settingsOpen: settingsOpen, connected: connected);

        [Test]
        public void Normal_Sends()
            => Assert.AreEqual(ChatSendVerdict.Send, Typed("안녕"));

        [Test]
        public void EmptyOrWhitespace_IsEmpty_EvenWhenBlocked()
        {
            // 빈 Enter에는 아무 안내도 하지 않는다 — 설정창이 열려 있어도 "닫은 뒤에 보내 주세요"가 뜨면 소음이다.
            Assert.AreEqual(ChatSendVerdict.Empty, Typed(""));
            Assert.AreEqual(ChatSendVerdict.Empty, Typed(null));
            Assert.AreEqual(ChatSendVerdict.Empty, Typed("   "));
            Assert.AreEqual(ChatSendVerdict.Empty, Typed("", settingsOpen: true, connected: false));
        }

        [Test]
        public void Offline_IsOffline()
            => Assert.AreEqual(ChatSendVerdict.Offline, Typed("안녕", connected: false));

        [Test]
        public void SettingsOpen_BeatsOffline()
            => Assert.AreEqual(ChatSendVerdict.SettingsOpen, Typed("안녕", settingsOpen: true, connected: false));

        [Test]
        public void Locked_BeatsSettingsOpen()
            => Assert.AreEqual(ChatSendVerdict.Locked, Typed("안녕", locked: true, settingsOpen: true, connected: false));

        [Test]
        public void KeyboardOff_BlocksTypedText_ButNotVoice()
        {
            Assert.AreEqual(ChatSendVerdict.KeyboardOff, Typed("안녕", keyboard: false));
            Assert.AreEqual(ChatSendVerdict.Send,
                ChatSendRules.Decide("안녕", fromVoice: true, keyboardEnabled: false, locked: false, settingsOpen: false, connected: true),
                "키보드 입력을 꺼도 목소리로는 말할 수 있다(설명서: 목소리로만 대화할 때)");
        }

        [Test]
        public void Notice_ExplainsEachBlockedReason()
        {
            Assert.AreEqual("서버에 연결된 뒤에 보낼 수 있어요", ChatSendRules.Notice(ChatSendVerdict.Offline));
            Assert.AreEqual("설정창을 닫은 뒤에 보내 주세요", ChatSendRules.Notice(ChatSendVerdict.SettingsOpen));
            Assert.AreEqual("잠금을 푼 뒤에 보내 주세요", ChatSendRules.Notice(ChatSendVerdict.Locked));
            Assert.IsNull(ChatSendRules.Notice(ChatSendVerdict.Send));
            Assert.IsNull(ChatSendRules.Notice(ChatSendVerdict.Empty));
            Assert.IsNull(ChatSendRules.Notice(ChatSendVerdict.KeyboardOff), "입력창이 숨어 있으니 안내할 대상이 없다");
        }

        [Test]
        public void OnlySend_ClearsTheInputField()
        {
            // 보내지 못한 글은 입력창에 남긴다(C2) — 사라지면 다시 써야 한다.
            foreach (ChatSendVerdict v in System.Enum.GetValues(typeof(ChatSendVerdict)))
                Assert.AreEqual(v == ChatSendVerdict.Send, ChatSendRules.ClearsInput(v), v.ToString());
        }
    }
}
