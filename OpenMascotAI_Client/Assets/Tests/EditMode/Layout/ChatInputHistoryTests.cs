using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 입력창 ↑/↓로 직전에 보낸 글 불러오기(C13) — 최근 20개, 메모리만. 쓰던 글은 맨 아래(↓ 끝)에서 돌아온다.
    /// </summary>
    public class ChatInputHistoryTests
    {
        [Test]
        public void Older_WalksFromNewestToOldest_AndStopsAtOldest()
        {
            var h = new ChatInputHistory();
            h.Push("a"); h.Push("b"); h.Push("c");
            Assert.AreEqual("c", h.Older(""));
            Assert.AreEqual("b", h.Older("c"));
            Assert.AreEqual("a", h.Older("b"));
            Assert.AreEqual("a", h.Older("a"), "가장 오래된 글에서 더 올라가도 그대로");
        }

        [Test]
        public void Newer_WalksBack_AndRestoresTheDraftPastNewest()
        {
            var h = new ChatInputHistory();
            h.Push("a"); h.Push("b");
            Assert.AreEqual("b", h.Older("쓰던 글"));
            Assert.AreEqual("a", h.Older("b"));
            Assert.AreEqual("b", h.Newer());
            Assert.AreEqual("쓰던 글", h.Newer(), "맨 아래를 지나면 불러오기 전에 쓰던 글로 돌아온다");
            Assert.IsFalse(h.IsBrowsing);
            Assert.IsNull(h.Newer(), "탐색 중이 아니면 ↓는 아무것도 바꾸지 않는다");
        }

        [Test]
        public void EmptyHistory_ReturnsNull()
        {
            var h = new ChatInputHistory();
            Assert.IsNull(h.Older("x"));
            Assert.IsNull(h.Newer());
            Assert.IsFalse(h.IsBrowsing);
        }

        [Test]
        public void Push_SkipsBlank_AndConsecutiveDuplicates_AndEndsBrowsing()
        {
            var h = new ChatInputHistory();
            h.Push("  ");
            h.Push(null);
            h.Push("a");
            h.Push("a");
            Assert.AreEqual(1, h.Count, "빈 글·연달아 같은 글은 한 번만");
            h.Older("");
            Assert.IsTrue(h.IsBrowsing);
            h.Push("b");
            Assert.IsFalse(h.IsBrowsing, "보내면 탐색을 끝낸다");
            Assert.AreEqual("b", h.Older(""));
        }

        [Test]
        public void Capacity_KeepsOnlyTheNewest20()
        {
            var h = new ChatInputHistory();
            for (int i = 0; i < 25; i++) h.Push("m" + i);
            Assert.AreEqual(ChatInputHistory.Capacity, h.Count);
            string last = null;
            for (int i = 0; i < 30; i++) last = h.Older(last ?? "");
            Assert.AreEqual("m5", last, "가장 오래된 것은 m5 — m0~m4는 밀려났다");
        }

        [Test]
        public void ResetBrowse_StopsBrowsing_SoNextOlderStartsFromNewest()
        {
            var h = new ChatInputHistory();
            h.Push("a"); h.Push("b");
            h.Older("");
            h.Older("b");
            h.ResetBrowse();   // 불러온 글을 고치기 시작했다
            Assert.IsFalse(h.IsBrowsing);
            Assert.AreEqual("b", h.Older("a 고침"), "다시 ↑하면 최신부터");
            Assert.AreEqual("a", h.Older("b"));
            Assert.AreEqual("b", h.Newer());
            Assert.AreEqual("a 고침", h.Newer(), "고치던 글이 새 '쓰던 글'이다");
        }
    }
}
