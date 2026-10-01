using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 입력창을 "조작 중"으로 볼지(C13) — 보낸 뒤에도 입력창에 포커스를 두면서, 비어 있고 마지막 입력 뒤 10초가 지난 포커스는
    /// 조작으로 보지 않는다(리얼톡 관찰이 쉬지 않게, 입력창 자동 숨김이 풀리지 않게).
    /// </summary>
    public class ChatInputActivityTests
    {
        [Test]
        public void TextInTheBox_IsAlwaysActive()
        {
            Assert.IsTrue(ChatInputActivity.IsActive(focused: false, hasText: true, secondsSinceLastEdit: 999f));
            Assert.IsTrue(ChatInputActivity.IsActive(focused: true, hasText: true, secondsSinceLastEdit: 999f));
        }

        [Test]
        public void FocusedEmptyBox_IsActiveOnlyUntilIdleSeconds()
        {
            Assert.IsTrue(ChatInputActivity.IsActive(true, false, 0f));
            Assert.IsTrue(ChatInputActivity.IsActive(true, false, ChatInputActivity.IdleSeconds - 0.01f));
            Assert.IsFalse(ChatInputActivity.IsActive(true, false, ChatInputActivity.IdleSeconds), "10초가 지나면 조작 중이 아니다");
            Assert.IsFalse(ChatInputActivity.IsActive(true, false, 60f));
        }

        [Test]
        public void UnfocusedEmptyBox_IsNeverActive()
        {
            Assert.IsFalse(ChatInputActivity.IsActive(false, false, 0f));
        }

        [Test]
        public void IdleSeconds_IsTen()
        {
            Assert.AreEqual(10f, ChatInputActivity.IdleSeconds);
        }
    }
}
