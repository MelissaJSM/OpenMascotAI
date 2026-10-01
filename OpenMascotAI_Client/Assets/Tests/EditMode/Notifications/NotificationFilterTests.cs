using NUnit.Framework;
using OpenMascotAI.Notifications;

namespace OpenMascotAI.Notifications.Tests
{
    /// <summary>알림 필터(보고서 F14) — 허용·차단 목록(차단 우선, exe·앱 이름·제목 낱말), 앱별 최소 간격, 바쁠 때 모으기 경로 판정.</summary>
    public class NotificationFilterTests
    {
        static NotificationFilterVerdict Check(NotificationFilter f, string app, string content, string allow = "", string block = "",
                                               double interval = 0, double now = 0, string exe = null)
            => f.Check(app, exe, content, allow, block, interval, now);

        // ── 허용·차단 ─────────────────────────────────────────────────────────

        [Test]
        public void EmptyLists_PassEverything()
            => Assert.AreEqual(NotificationFilterVerdict.Pass, Check(new NotificationFilter(), "Slack", "홍길동 - 안녕"));

        [Test]
        public void Block_ByAppNameKeyword_CaseInsensitive()
            => Assert.AreEqual(NotificationFilterVerdict.Blocked, Check(new NotificationFilter(), "Microsoft Teams", "회의", block: "teams"));

        [Test]
        public void Block_ByExeName_WithOrWithoutExtension()
        {
            var f = new NotificationFilter();
            Assert.AreEqual(NotificationFilterVerdict.Blocked, Check(f, "카카오톡", "이미지 알림", block: "KakaoTalk.exe", exe: "KakaoTalk"));
            Assert.AreEqual(NotificationFilterVerdict.Blocked, Check(f, "카카오톡", "이미지 알림", block: "kakaotalk", exe: "KakaoTalk.exe"));
        }

        [Test]
        public void Block_ByTitleKeyword_NotByBody()
        {
            var f = new NotificationFilter();
            Assert.AreEqual(NotificationFilterVerdict.Blocked, Check(f, "Slack", "광고 채널 - 새 소식", block: "광고"), "제목(첫 ' - ' 앞)의 낱말");
            Assert.AreEqual(NotificationFilterVerdict.Pass, Check(f, "Slack", "홍길동 - 광고 문의드려요", block: "광고"), "본문 낱말로는 막지 않는다");
        }

        [Test]
        public void Allow_OnlyListedAppsPass()
        {
            var f = new NotificationFilter();
            Assert.AreEqual(NotificationFilterVerdict.Pass, Check(f, "카카오톡", "이미지 알림", allow: "카카오톡, Outlook"));
            Assert.AreEqual(NotificationFilterVerdict.NotAllowed, Check(f, "Slack", "x", allow: "카카오톡, Outlook"));
        }

        [Test]
        public void Block_WinsOverAllow()
            => Assert.AreEqual(NotificationFilterVerdict.Blocked,
                Check(new NotificationFilter(), "Microsoft Outlook", "광고 메일 - 할인", allow: "outlook", block: "광고"));

        [Test]
        public void BlankEntries_AreIgnored()
            => Assert.AreEqual(NotificationFilterVerdict.Pass, Check(new NotificationFilter(), "Slack", "x", allow: " , ,", block: ",,"));

        // ── 앱별 최소 간격 ──────────────────────────────────────────────────────

        [Test]
        public void MinInterval_PerApp()
        {
            var f = new NotificationFilter();
            Assert.AreEqual(NotificationFilterVerdict.Pass, Check(f, "Slack", "a", interval: 30, now: 0));
            Assert.AreEqual(NotificationFilterVerdict.TooSoon, Check(f, "Slack", "b", interval: 30, now: 10), "같은 앱은 30초 안에 다시 말하지 않는다");
            Assert.AreEqual(NotificationFilterVerdict.Pass, Check(f, "Outlook", "c", interval: 30, now: 10), "다른 앱은 따로 센다");
            Assert.AreEqual(NotificationFilterVerdict.TooSoon, Check(f, "SLACK", "d", interval: 30, now: 29.9), "앱 이름 대소문자는 같은 앱");
            Assert.AreEqual(NotificationFilterVerdict.Pass, Check(f, "Slack", "e", interval: 30, now: 30), "간격이 지나면 다시");
        }

        [Test]
        public void MinInterval_TooSoonDoesNotRestartTheClock()
        {
            var f = new NotificationFilter();
            Check(f, "Slack", "a", interval: 30, now: 0);
            Check(f, "Slack", "b", interval: 30, now: 20);   // 버려진 알림은 시계를 다시 맞추지 않는다
            Assert.AreEqual(NotificationFilterVerdict.Pass, Check(f, "Slack", "c", interval: 30, now: 31));
        }

        [Test]
        public void MinInterval_Zero_IsUnlimited_AndBlockedDoesNotCount()
        {
            var f = new NotificationFilter();
            Assert.AreEqual(NotificationFilterVerdict.Pass, Check(f, "Slack", "a", now: 0));
            Assert.AreEqual(NotificationFilterVerdict.Pass, Check(f, "Slack", "b", now: 0.1));
            var g = new NotificationFilter();
            Assert.AreEqual(NotificationFilterVerdict.Blocked, Check(g, "Slack", "광고 - x", block: "광고", interval: 30, now: 0));
            Assert.AreEqual(NotificationFilterVerdict.Pass, Check(g, "Slack", "회의 - y", block: "광고", interval: 30, now: 1), "막힌 알림은 간격을 차지하지 않는다");
        }

        [Test]
        public void TitlelessAlert_KakaoPopup_IsNotBlockedByTitleWords()
        {
            // 카톡 팝업은 글이 없다(서버에 보내는 "이미지 알림"은 지어낸 글) — NotificationManager는 제목 없이(null) 거른다.
            // 그래서 차단어 '알림'·'이미지'가 카톡 전부를 막지 않고, 앱 이름·exe 낱말은 그대로 걸린다.
            var f = new NotificationFilter();
            Assert.AreEqual(NotificationFilterVerdict.Pass, Check(f, "카카오톡", null, block: "알림, 이미지", exe: "KakaoTalk", now: 0));
            Assert.AreEqual(NotificationFilterVerdict.Blocked, Check(f, "카카오톡", null, block: "카카오", exe: "KakaoTalk", now: 1), "앱 이름 낱말");
            Assert.AreEqual(NotificationFilterVerdict.Blocked, Check(f, "카카오톡", null, block: "kakaotalk.exe", exe: "KakaoTalk", now: 2), "exe 이름");
            Assert.AreEqual(NotificationFilterVerdict.Pass, Check(f, "카카오톡", null, allow: "KakaoTalk", exe: "KakaoTalk", now: 3), "허용 목록에도 exe 이름으로");
        }

        [Test]
        public void TitleOf_SplitsAtFirstDash()
        {
            Assert.AreEqual("홍길동", NotificationFilter.TitleOf("홍길동 - 안녕 - 잘 지내?"));
            Assert.AreEqual("제목만", NotificationFilter.TitleOf("제목만"));
            Assert.AreEqual("", NotificationFilter.TitleOf(null));
        }

        // ── 경로 판정 ──────────────────────────────────────────────────────────

        [Test]
        public void Route_OfflineDrops_EvenWhenCollecting()
            => Assert.AreEqual(NotificationRoute.Drop, NotificationRouting.Decide(connected: false, locked: false, dnd: false, busy: false, collect: true));

        [Test]
        public void Route_IdleSendsNow()
            => Assert.AreEqual(NotificationRoute.SendNow, NotificationRouting.Decide(true, false, false, false, true));

        [Test]
        public void Route_BusyLockedOrDnd_CollectsWhenEnabled_ElseDrops()
        {
            Assert.AreEqual(NotificationRoute.Collect, NotificationRouting.Decide(true, false, false, busy: true, collect: true), "답변 재생 중");
            Assert.AreEqual(NotificationRoute.Collect, NotificationRouting.Decide(true, locked: true, dnd: false, busy: false, collect: true), "잠금");
            Assert.AreEqual(NotificationRoute.Collect, NotificationRouting.Decide(true, false, dnd: true, busy: false, collect: true), "방해 금지");
            Assert.AreEqual(NotificationRoute.Drop, NotificationRouting.Decide(true, false, false, busy: true, collect: false), "모으기를 끄면 예전처럼 버린다");
            Assert.AreEqual(NotificationRoute.Drop, NotificationRouting.Decide(true, true, false, false, collect: false));
        }
    }
}
