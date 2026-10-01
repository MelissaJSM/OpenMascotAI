using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>바쁠 때 온 알림 모으기(보고서 F14) — 상한 10건(넘치면 오래된 것부터, 건수는 센다)·나이·"놓친 알림 n건" 요약 한 번·카톡 그림은 마지막 한 장.</summary>
    public class MissedNotificationQueueTests
    {
        static MissedNotificationSummary Take(MissedNotificationQueue q, float now, List<string> obsolete = null)
        {
            Assert.That(q.TryTakeSummary(now, out var s, obsolete ?? new List<string>()), Is.True);
            return s;
        }

        [Test]
        public void Summary_ListsEveryNotification_InOneText()
        {
            var q = new MissedNotificationQueue();
            q.Add("카카오톡", "이미지 알림", null, 0f, null);
            q.Add("Slack", "홍길동 - 회의 10분 전", null, 1f, null);
            q.Add("Outlook", "보고서 마감", null, 2f, null);
            Assert.That(q.Count, Is.EqualTo(3));
            var s = Take(q, 3f);
            Assert.That(s.Count, Is.EqualTo(3));
            Assert.That(s.Listed, Is.EqualTo(3));
            StringAssert.Contains("놓친 알림 3건", s.Content);
            StringAssert.Contains("[카카오톡] 이미지 알림", s.Content);
            StringAssert.Contains("[Slack] 홍길동 - 회의 10분 전", s.Content);
            StringAssert.Contains("[Outlook] 보고서 마감", s.Content);
            Assert.That(s.Content.IndexOf("카카오톡"), Is.LessThan(s.Content.IndexOf("Outlook")), "온 순서대로");
            Assert.That(s.AppName, Is.EqualTo("카카오톡, Slack, Outlook"));
            Assert.That(s.ImagePath, Is.Null);
            Assert.That(q.Count, Is.EqualTo(0), "한 번에 모두 꺼낸다");
            Assert.That(q.TryTakeSummary(4f, out _, new List<string>()), Is.False);
        }

        [Test]
        public void Overflow_KeepsMostRecentTen_ButCountsAll()
        {
            var q = new MissedNotificationQueue();
            Assert.That(MissedNotificationQueue.Capacity, Is.EqualTo(10));
            for (int i = 1; i <= 12; i++) q.Add("Slack", "메시지 " + i, null, i, null);
            Assert.That(q.Count, Is.EqualTo(10));
            Assert.That(q.Missed, Is.EqualTo(12));
            var s = Take(q, 20f);
            Assert.That(s.Count, Is.EqualTo(12));
            Assert.That(s.Listed, Is.EqualTo(10));
            StringAssert.Contains("놓친 알림 12건", s.Content);
            StringAssert.Contains("최근 10건", s.Content);
            StringAssert.DoesNotContain("메시지 2\n", s.Content + "\n", "가장 오래된 것부터 버린다");
            StringAssert.Contains("메시지 12", s.Content);
            Assert.That(s.AppName, Is.EqualTo("Slack"), "같은 앱은 한 번만");
            Assert.That(q.Missed, Is.EqualTo(0), "꺼내면 센 것도 비운다");
        }

        [Test]
        public void Images_OnlyTheLastOneIsKept()
        {
            var q = new MissedNotificationQueue();
            var obsolete = new List<string>();
            q.Add("카카오톡", "이미지 알림", "A.png", 0f, obsolete);
            q.Add("Slack", "x", null, 1f, obsolete);
            Assert.That(obsolete, Is.Empty);
            q.Add("카카오톡", "이미지 알림", "B.png", 2f, obsolete);
            CollectionAssert.AreEqual(new[] { "A.png" }, obsolete, "새 그림이 오면 앞 그림 파일은 더 쓰지 않는다");
            var s = Take(q, 3f, obsolete);
            Assert.That(s.ImagePath, Is.EqualTo("B.png"));
            Assert.That(s.Count, Is.EqualTo(3), "그림이 빠진 알림도 글로는 남는다");
            StringAssert.Contains("그림", s.Content);
        }

        [Test]
        public void OverflowDrop_ReleasesItsImage()
        {
            var q = new MissedNotificationQueue();
            var obsolete = new List<string>();
            q.Add("카카오톡", "이미지 알림", "A.png", 0f, obsolete);
            for (int i = 0; i < MissedNotificationQueue.Capacity; i++) q.Add("Slack", "m" + i, null, 1f + i, obsolete);
            CollectionAssert.AreEqual(new[] { "A.png" }, obsolete);
            Assert.That(Take(q, 30f).ImagePath, Is.Null);
        }

        [Test]
        public void StaleNotifications_AreDropped_WithTheirImages()
        {
            var q = new MissedNotificationQueue();
            q.Add("카카오톡", "이미지 알림", "old.png", 0f, null);
            var obsolete = new List<string>();
            Assert.That(q.TryTakeSummary(MissedNotificationQueue.MaxAgeSec + 1f, out _, obsolete), Is.False, "두 시간 넘은 알림은 뒤늦게 말하지 않는다");
            CollectionAssert.AreEqual(new[] { "old.png" }, obsolete);
            Assert.That(q.Missed, Is.EqualTo(0));
        }

        [Test]
        public void LongText_IsShortened()
        {
            var q = new MissedNotificationQueue();
            q.Add("Slack", new string('가', 500), null, 0f, null);
            var s = Take(q, 1f);
            Assert.That(s.Content.Length, Is.LessThan(MissedNotificationQueue.ItemMaxChars + 120));
            StringAssert.Contains("…", s.Content);
        }

        [Test]
        public void ManyApps_AppNameIsShortened()
        {
            var q = new MissedNotificationQueue();
            for (int i = 0; i < 10; i++) q.Add("아주 긴 앱 이름 " + i, "x", null, i, null);
            var s = Take(q, 20f);
            Assert.That(s.AppName.Length, Is.LessThanOrEqualTo(MissedNotificationQueue.AppNameMaxChars));
            StringAssert.EndsWith("…", s.AppName);
        }

        [Test]
        public void ShouldFlush_WaitsForIdleGrace()
        {
            var q = new MissedNotificationQueue();
            q.Add("Slack", "x", null, 0f, null);
            Assert.That(q.ShouldFlush(false, 0f), Is.False);
            Assert.That(q.ShouldFlush(true, 1f), Is.False);
            Assert.That(q.ShouldFlush(true, 1f + MissedNotificationQueue.IdleGraceSec), Is.True);
        }

        [Test]
        public void Clear_ReleasesImages()
        {
            var q = new MissedNotificationQueue();
            q.Add("카카오톡", "이미지 알림", "A.png", 0f, null);
            var obsolete = new List<string>();
            q.Clear(obsolete);
            CollectionAssert.AreEqual(new[] { "A.png" }, obsolete);
            Assert.That(q.Count, Is.EqualTo(0));
            Assert.That(q.Missed, Is.EqualTo(0));
        }

        [Test]
        public void EmptyFields_StillReadable()
        {
            var q = new MissedNotificationQueue();
            q.Add(null, null, null, 0f, null);
            var s = Take(q, 1f);
            Assert.That(s.Count, Is.EqualTo(1));
            Assert.That(string.IsNullOrEmpty(s.AppName), Is.False, "앱 이름을 모르면 대신하는 이름");
        }
    }
}
