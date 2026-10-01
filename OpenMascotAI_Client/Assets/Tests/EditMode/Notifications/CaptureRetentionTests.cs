using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Notifications;

namespace OpenMascotAI.Notifications.Tests
{
    /// <summary>카톡 캡처 잔류(D24/F1) — 보낼 수 없으면 찍기 전에 버리고, 기동 때 1시간 넘은 캡처 파일을 치운다.</summary>
    public class CaptureRetentionTests
    {
        [Test]
        public void ShouldEncode_OnlyWhenServerReadyAndNotLocked()
        {
            Assert.IsTrue(CaptureRetention.ShouldEncode(hasServer: true, locked: false, busyOrOffline: false));
            Assert.IsFalse(CaptureRetention.ShouldEncode(false, false, false), "서버 클라이언트 없음");
            Assert.IsFalse(CaptureRetention.ShouldEncode(true, true, false), "잠금 중");
            Assert.IsFalse(CaptureRetention.ShouldEncode(true, false, true), "바쁨·미연결 — 저장해도 전송이 버려져 파일만 남는다");
        }

        [Test]
        public void FileNameFor_UsesMillisecondStamp_AndIsRecognized()
        {
            var name = CaptureRetention.FileNameFor(new DateTime(2026, 10, 1, 9, 5, 7, 42));
            Assert.AreEqual("Kakao_20261001_090507_042.png", name);
            Assert.IsTrue(CaptureRetention.IsCaptureFile(name));
        }

        [TestCase("Kakao_20261001_090507_042.png", true)]
        [TestCase("kakao_x.PNG", true)]
        [TestCase("Kakao_note.txt", false)]
        [TestCase("screen.png", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsCaptureFile_OnlyOurCaptures(string name, bool expected)
            => Assert.AreEqual(expected, CaptureRetention.IsCaptureFile(name));

        [Test]
        public void IsStale_AfterOneHour()
        {
            var now = new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
            Assert.IsFalse(CaptureRetention.IsStale(now.AddMinutes(-59), now));
            Assert.IsFalse(CaptureRetention.IsStale(now.AddHours(-1), now), "경계(정확히 1시간)는 아직 남긴다");
            Assert.IsTrue(CaptureRetention.IsStale(now.AddHours(-1).AddSeconds(-1), now));
            Assert.IsFalse(CaptureRetention.IsStale(now.AddMinutes(5), now), "시계가 뒤로 간 파일은 오래된 것으로 치지 않는다");
        }

        [Test]
        public void SelectStale_PicksOnlyOldCaptureFiles()
        {
            var now = new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
            var files = new List<(string, DateTime)>
            {
                (@"C:\c\Kakao_old.png", now.AddHours(-3)),
                (@"C:\c\Kakao_new.png", now.AddMinutes(-10)),
                (@"C:\c\readme.txt", now.AddDays(-9)),   // 우리 캡처가 아니면 건드리지 않는다
            };
            CollectionAssert.AreEqual(new[] { @"C:\c\Kakao_old.png" }, CaptureRetention.SelectStale(files, now));
        }
    }
}
