using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Notifications;

namespace OpenMascotAI.Notifications.Tests
{
    public class PopupPresenceTrackerTests
    {
        private static readonly IntPtr A = new IntPtr(0x1001);
        private static readonly IntPtr B = new IntPtr(0x1002);

        [Test]
        public void FirstScan_IsBaseline_ReportsNothing()
        {
            var tracker = new PopupPresenceTracker();

            var appeared = tracker.Update(new List<IntPtr> { A });

            Assert.That(appeared, Is.Empty);
        }

        [Test]
        public void WindowAppearingAfterBaseline_IsReported()
        {
            var tracker = new PopupPresenceTracker();
            tracker.Update(new List<IntPtr>());

            var appeared = tracker.Update(new List<IntPtr> { A });

            Assert.That(appeared, Is.EquivalentTo(new[] { A }));
        }

        [Test]
        public void PersistentWindow_IsReportedOnlyOnce()
        {
            var tracker = new PopupPresenceTracker();
            tracker.Update(new List<IntPtr>());
            tracker.Update(new List<IntPtr> { A });

            var second = tracker.Update(new List<IntPtr> { A });
            var third = tracker.Update(new List<IntPtr> { A });

            Assert.That(second, Is.Empty);
            Assert.That(third, Is.Empty);
        }

        [Test]
        public void WindowPresentAtBaseline_IsNotReportedWhileItStays()
        {
            var tracker = new PopupPresenceTracker();
            tracker.Update(new List<IntPtr> { A });

            var appeared = tracker.Update(new List<IntPtr> { A });

            Assert.That(appeared, Is.Empty);
        }

        [Test]
        public void ReappearingWindow_IsReportedAgain()
        {
            var tracker = new PopupPresenceTracker();
            tracker.Update(new List<IntPtr>());
            tracker.Update(new List<IntPtr> { A });
            tracker.Update(new List<IntPtr>()); // 창이 사라짐 (숨김/닫힘)

            var appeared = tracker.Update(new List<IntPtr> { A });

            Assert.That(appeared, Is.EquivalentTo(new[] { A }));
        }

        [Test]
        public void MultipleNewWindows_AreAllReported()
        {
            var tracker = new PopupPresenceTracker();
            tracker.Update(new List<IntPtr>());

            var appeared = tracker.Update(new List<IntPtr> { A, B });

            Assert.That(appeared, Is.EquivalentTo(new[] { A, B }));
        }
    }
}
