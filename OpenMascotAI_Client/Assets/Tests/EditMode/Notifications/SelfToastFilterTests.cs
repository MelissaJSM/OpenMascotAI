using NUnit.Framework;
using OpenMascotAI.Notifications;

namespace OpenMascotAI.Notifications.Tests
{
    /// <summary>
    /// 자기 알림 되먹임 필터 — 우리가 띄운 트레이 풍선이 토스트로 되돌아오면 버리고,
    /// 남의 앱 알림은 그대로 통과시켜야 한다.
    /// </summary>
    public class SelfToastFilterTests
    {
        /// <summary>2026-08-26 Player.log 실측: 자비스 타이머 풍선이 이 문자열로 되돌아왔다.</summary>
        const string ObservedEcho = "Lucia - 멜리사님 10초 타이머 시간이에요";

        [Test]
        public void RememberedBalloon_ComesBackAsToast_IsSuppressed()
        {
            var f = new SelfToastFilter();
            f.Remember("Lucia", "멜리사님 10초 타이머 시간이에요", 0f);
            Assert.That(f.ShouldSuppress(ObservedEcho, 1.5f), Is.True);
        }

        [Test]
        public void ForeignNotification_PassesThrough()
        {
            var f = new SelfToastFilter();
            f.Remember("Lucia", "멜리사님 10초 타이머 시간이에요", 0f);
            Assert.That(f.ShouldSuppress("카카오톡 - 점심 뭐 먹지", 1f), Is.False);
        }

        [Test]
        public void NothingRemembered_PassesThrough()
        {
            var f = new SelfToastFilter();
            Assert.That(f.ShouldSuppress(ObservedEcho, 0f), Is.False);
        }

        [Test]
        public void AfterWindowExpires_PassesThrough()
        {
            var f = new SelfToastFilter(windowSeconds: 5f);
            f.Remember("Lucia", "멜리사님 10초 타이머 시간이에요", 0f);
            Assert.That(f.ShouldSuppress(ObservedEcho, 5.1f), Is.False);
            Assert.That(f.PendingCount, Is.Zero, "만료 기록은 정리되어야 한다");
        }

        [Test]
        public void SuppressedOnce_SecondIdenticalToastPassesThrough()
        {
            var f = new SelfToastFilter();
            f.Remember("Lucia", "멜리사님 10초 타이머 시간이에요", 0f);
            Assert.That(f.ShouldSuppress(ObservedEcho, 1f), Is.True);
            Assert.That(f.ShouldSuppress(ObservedEcho, 2f), Is.False, "기록은 한 번만 소비된다");
        }

        [Test]
        public void WhitespaceDifferences_StillMatch()
        {
            var f = new SelfToastFilter();
            f.Remember("Lucia", "타이머  시간이에요", 0f);
            Assert.That(f.ShouldSuppress("Lucia -\n타이머 시간이에요", 1f), Is.True);
        }

        [Test]
        public void ShortBody_FallsBackToTitlePlusBody()
        {
            var f = new SelfToastFilter();
            f.Remember("Lucia", "끝", 0f);
            Assert.That(f.ShouldSuppress("Lucia - 끝", 1f), Is.True);
            Assert.That(f.ShouldSuppress("디스코드 - 끝", 1f), Is.False, "본문만으로는 식별력이 없어 제목까지 봐야 한다");
        }

        [Test]
        public void EmptyContent_IsNeverSuppressed()
        {
            var f = new SelfToastFilter();
            f.Remember("Lucia", "멜리사님 10초 타이머 시간이에요", 0f);
            Assert.That(f.ShouldSuppress("", 1f), Is.False);
            Assert.That(f.ShouldSuppress(null, 1f), Is.False);
        }

        [Test]
        public void EmptyBalloon_IsNotRemembered()
        {
            var f = new SelfToastFilter();
            f.Remember(null, null, 0f);
            f.Remember("", "   ", 0f);
            Assert.That(f.PendingCount, Is.Zero);
        }

        [Test]
        public void LongBody_MatchesEvenIfWindowsTruncatesTail()
        {
            var f = new SelfToastFilter();
            string body = "회의 준비 자료 정리하고 메일 보내기 리마인더입니다 잊지 말고 꼭 확인해 주세요 정말로 부탁드려요";
            f.Remember("Lucia", body, 0f);
            Assert.That(f.ShouldSuppress("Lucia - " + body.Substring(0, 40) + "…", 1f), Is.True);
        }

        [Test]
        public void PendingCount_IsCappedAndDropsOldest()
        {
            var f = new SelfToastFilter();
            for (int i = 0; i < 40; i++) f.Remember("Lucia", "알림 번호 " + i, 0f);
            Assert.That(f.PendingCount, Is.EqualTo(16));
            Assert.That(f.ShouldSuppress("Lucia - 알림 번호 0", 1f), Is.False, "가장 오래된 기록부터 버려진다");
            Assert.That(f.ShouldSuppress("Lucia - 알림 번호 39", 1f), Is.True);
        }
    }
}
