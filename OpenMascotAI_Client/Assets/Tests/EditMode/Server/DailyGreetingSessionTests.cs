using System;
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>하루 첫 인사(보고서 F22) — 보낼지 판정(끔·오늘 이미·연결당 한 번)과 결과 기록 규칙(spoken·already_greeted만, S7 검토 (b)).</summary>
    public class DailyGreetingSessionTests
    {
        const string Today = "2026-10-01";
        const string Yesterday = "2026-09-30";

        [Test]
        public void DateOf_IsInvariantIsoDate()
            => Assert.That(DailyGreetingSession.DateOf(new DateTime(2026, 3, 7, 23, 59, 0)), Is.EqualTo("2026-03-07"));

        [Test]
        public void Disabled_NeverSends()
        {
            var s = new DailyGreetingSession();
            Assert.That(s.TryBegin(enabled: false, lastGreetingDate: Yesterday, today: Today), Is.False);
            Assert.That(s.Pending, Is.False);
        }

        [Test]
        public void AlreadyGreetedToday_DoesNotSend()
            => Assert.That(new DailyGreetingSession().TryBegin(true, Today, Today), Is.False);

        [Test]
        public void NewDayOrNeverGreeted_SendsOncePerConnection()
        {
            var s = new DailyGreetingSession();
            Assert.That(s.TryBegin(true, Yesterday, Today), Is.True);
            Assert.That(s.Pending, Is.True);
            Assert.That(s.TryBegin(true, Yesterday, Today), Is.False, "같은 연결에서 두 번 보내지 않는다");
            Assert.That(new DailyGreetingSession().TryBegin(true, "", Today), Is.True, "기록이 없으면(새 설치) 보낸다");
            Assert.That(new DailyGreetingSession().TryBegin(true, null, Today), Is.True);
        }

        [Test]
        public void SpokenOrAlreadyGreeted_RecordsTheSendDate()
        {
            var s = new DailyGreetingSession();
            s.TryBegin(true, Yesterday, Today);
            Assert.That(s.OnResult(spoken: true, reason: "spoken"), Is.EqualTo(Today));
            Assert.That(s.Pending, Is.False);

            var t = new DailyGreetingSession();
            t.TryBegin(true, Yesterday, Today);
            Assert.That(t.OnResult(spoken: false, reason: "already_greeted"), Is.EqualTo(Today),
                "다른 클라이언트·이전 실행이 이미 인사했다 — 그날은 끝");
        }

        [TestCase("superseded")]
        [TestCase("empty")]
        [TestCase("error")]
        [TestCase("")]
        [TestCase(null)]
        public void OtherResults_DoNotRecord_SoNextConnectionTriesAgain(string reason)
        {
            var s = new DailyGreetingSession();
            s.TryBegin(true, Yesterday, Today);
            Assert.That(s.OnResult(false, reason), Is.Null);
            Assert.That(s.Pending, Is.False);
            Assert.That(s.TryBegin(true, Yesterday, Today), Is.False, "같은 연결에서는 다시 보내지 않는다");
            s.OnDisconnected();
            Assert.That(s.TryBegin(true, Yesterday, Today), Is.True, "다음 연결에서 다시");
        }

        [Test]
        public void ResultWithoutRequest_IsIgnored()
            => Assert.That(new DailyGreetingSession().OnResult(true, "spoken"), Is.Null);

        [Test]
        public void DisconnectBeforeResult_OldServer_RetriesNextConnection()
        {
            // 구 서버는 greeting op를 몰라 결과가 오지 않는다 — 기록하지 않았으니 다음 접속 때 다시 보낸다.
            var s = new DailyGreetingSession();
            Assert.That(s.TryBegin(true, Yesterday, Today), Is.True);
            s.OnDisconnected();
            Assert.That(s.Pending, Is.False);
            Assert.That(s.OnResult(true, "spoken"), Is.Null, "끊긴 연결의 늦은 결과는 받지 않는다");
            Assert.That(s.TryBegin(true, Yesterday, Today), Is.True);
        }

        [Test]
        public void ResultAfterMidnight_RecordsTheDayItWasSentFor()
        {
            var s = new DailyGreetingSession();
            s.TryBegin(true, Yesterday, "2026-10-01");
            Assert.That(s.OnResult(true, "spoken"), Is.EqualTo("2026-10-01"));
            var next = new DailyGreetingSession();
            Assert.That(next.TryBegin(true, "2026-10-01", "2026-10-02"), Is.True, "날짜가 바뀐 뒤 첫 연결은 다시 인사");
        }

        [Test]
        public void DeferredGreeting_IsDropped_WhenTurnedOffWhileLocked()
        {
            // 잠금 때문에 미룬 인사 — 그사이 기타 탭 "하루 첫 인사"를 껐으면 보내지 않는다(K8 검토 5).
            var s = new DailyGreetingSession();
            Assert.That(s.TryBegin(true, Yesterday, Today), Is.True);
            Assert.That(s.ConfirmDeferred(enabled: false), Is.False);
            Assert.That(s.Pending, Is.False, "기다리던 인사를 거둔다");
            Assert.That(s.ConfirmDeferred(enabled: true), Is.False, "거둔 인사는 이번 연결에서 되살리지 않는다");
            Assert.That(s.TryBegin(true, Yesterday, Today), Is.False, "같은 연결에서는 다시 보내지 않는다");
            Assert.That(s.OnResult(true, "spoken"), Is.Null);
        }

        [Test]
        public void DeferredGreeting_IsSent_WhenStillOn()
        {
            var s = new DailyGreetingSession();
            Assert.That(s.TryBegin(true, Yesterday, Today), Is.True);
            Assert.That(s.ConfirmDeferred(enabled: true), Is.True);
            Assert.That(s.Pending, Is.True);
            Assert.That(s.OnResult(true, "spoken"), Is.EqualTo(Today));
        }

        [Test]
        public void CountsAsGreeted_Table()
        {
            Assert.That(DailyGreetingSession.CountsAsGreeted(true, "spoken"), Is.True);
            Assert.That(DailyGreetingSession.CountsAsGreeted(false, "spoken"), Is.True);
            Assert.That(DailyGreetingSession.CountsAsGreeted(false, "already_greeted"), Is.True);
            Assert.That(DailyGreetingSession.CountsAsGreeted(true, "weird"), Is.True, "spoken 플래그가 서면 말한 것");
            Assert.That(DailyGreetingSession.CountsAsGreeted(false, "superseded"), Is.False);
            Assert.That(DailyGreetingSession.CountsAsGreeted(false, null), Is.False);
        }
    }
}
