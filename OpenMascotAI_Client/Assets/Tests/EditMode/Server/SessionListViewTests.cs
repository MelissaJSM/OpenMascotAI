using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>로그 창 대화 목록(스펙 2026-10-08 §6-3)의 순수 규칙 — 정렬·제목·시각·캡션·푸시 반영·구버전 판정.</summary>
    public class SessionListViewTests
    {
        static readonly DateTime Now = new DateTime(2026, 10, 8, 14, 30, 0);

        static SessionEntry S(int id, string updated, string title = "", int count = 0)
            => new SessionEntry { Id = id, Title = title, CreatedAt = updated, UpdatedAt = updated, Count = count };

        static List<int> Ids(List<SessionEntry> list) => list.ConvertAll(s => s.Id);

        [Test]
        public void Sort_NewestFirst_ThenHigherId()
        {
            var sorted = SessionListView.Sort(new[] { S(1, "2026-10-08 10:00:00"), S(3, "2026-10-08 12:00:00"), S(2, "2026-10-08 12:00:00") });
            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, Ids(sorted));
        }

        [Test]
        public void Sort_DropsNullEntries_AndAcceptsNullInput()
        {
            var sorted = SessionListView.Sort(new SessionEntry[] { null, S(5, null), S(6, "2026-01-01 00:00:00") });
            CollectionAssert.AreEqual(new[] { 6, 5 }, Ids(sorted));   // updated_at 없음("")은 맨 뒤
            Assert.That(SessionListView.Sort(null), Is.Empty);
        }

        [Test]
        public void DisplayTitle_FallsBackToNewChat_AndTrims()
        {
            Assert.AreEqual(SessionListView.EmptyTitle, SessionListView.DisplayTitle(""));
            Assert.AreEqual(SessionListView.EmptyTitle, SessionListView.DisplayTitle("   "));
            Assert.AreEqual(SessionListView.EmptyTitle, SessionListView.DisplayTitle(null));
            Assert.AreEqual("게임 추천", SessionListView.DisplayTitle(" 게임 추천 "));
        }

        [Test]
        public void TimeLabel_Today_ThisYear_Older_Invalid()
        {
            Assert.AreEqual("14:02", SessionListView.TimeLabel("2026-10-08 14:02:11", Now));
            Assert.AreEqual("10/7", SessionListView.TimeLabel("2026-10-07 23:59:59", Now));
            Assert.AreEqual("2025-12-31", SessionListView.TimeLabel("2025-12-31 09:00:00", Now));
            Assert.AreEqual("", SessionListView.TimeLabel("not a time", Now));
            Assert.AreEqual("", SessionListView.TimeLabel(null, Now));
        }

        [Test]
        public void TimeLabel_AcceptsOnlyTheServerFormat()
        {
            // 서버가 내는 "yyyy-MM-dd HH:mm:ss" 하나만 받는다 — ISO 'T' 꼴은 Sort의 서수 비교와도 어긋난다.
            Assert.AreEqual("", SessionListView.TimeLabel("2026-10-08T14:02:11", Now));
        }

        [Test]
        public void Caption_JoinsTimeAndCount_CountNeverNegative()
        {
            Assert.AreEqual("14:02 · 12", SessionListView.Caption("2026-10-08 14:02:00", 12, Now));
            Assert.AreEqual("0", SessionListView.Caption("bad", -3, Now));
        }

        [Test]
        public void Touch_MovesToTop_BumpsCount_UpdatesTime()
        {
            var list = SessionListView.Sort(new[] { S(1, "2026-10-08 10:00:00", count: 4), S(2, "2026-10-08 12:00:00", count: 1) });
            Assert.IsTrue(SessionListView.Touch(list, 1, "2026-10-08 13:00:00"));
            CollectionAssert.AreEqual(new[] { 1, 2 }, Ids(list));
            Assert.AreEqual(5, list[0].Count);
            Assert.AreEqual("2026-10-08 13:00:00", list[0].UpdatedAt);
            Assert.IsTrue(SessionListView.Touch(list, 1, null), "시각이 없으면 건수만 는다");
            Assert.AreEqual(6, list[0].Count);
            Assert.AreEqual("2026-10-08 13:00:00", list[0].UpdatedAt);
        }

        [Test]
        public void Touch_UnknownId_IsFalse_AndListUntouched()
        {
            var list = SessionListView.Sort(new[] { S(1, "2026-10-08 10:00:00", count: 4) });
            Assert.IsFalse(SessionListView.Touch(list, 9, "2026-10-08 13:00:00"));
            Assert.AreEqual(4, list[0].Count);
            Assert.AreEqual(-1, SessionListView.IndexOf(list, 9));
            Assert.AreEqual(0, SessionListView.IndexOf(list, 1));
        }

        [Test]
        public void Touch_NullList_IsFalse()
        {
            // 목록을 아직 못 받았을 때(null) 온 푸시 — 예외 없이 false.
            Assert.IsFalse(SessionListView.Touch(null, 1, "2026-10-08 13:00:00"));
        }

        [Test]
        public void Probe_OldServer_WhenNoListAnswerWithinGrace()
        {
            // 로그 창을 열 때 log_query와 session_list를 같이 보낸다 — 로그 응답 뒤 2초 안에 목록 응답이 없으면 구버전 서버(§6-5).
            var p = new SessionSupportProbe();
            p.Sent();
            Assert.IsTrue(p.Waiting);
            p.LogQueryArrived(10f);
            Assert.IsFalse(p.IsUnsupported(10f + SessionListView.OldServerGraceSec - 0.5f));
            Assert.IsTrue(p.IsUnsupported(10f + SessionListView.OldServerGraceSec));
        }

        [Test]
        public void Probe_NewServer_AnswersBeforeGrace()
        {
            var p = new SessionSupportProbe();
            p.Sent();
            p.LogQueryArrived(10f);
            p.Answered();
            Assert.IsFalse(p.Waiting);
            Assert.IsFalse(p.IsUnsupported(100f));
        }

        [Test]
        public void Probe_LateAnswer_ClearsTheVerdict()
        {
            // 판정 뒤에라도 목록 응답이 오면(DB가 느렸던 새 서버) 되돌린다.
            var p = new SessionSupportProbe();
            p.Sent();
            p.LogQueryArrived(0f);
            Assert.IsTrue(p.IsUnsupported(5f));
            p.Answered();
            Assert.IsFalse(p.IsUnsupported(5f));
        }

        [Test]
        public void Probe_IgnoresLogQuery_WhenNothingWasSent_OrAfterReset()
        {
            var p = new SessionSupportProbe();
            p.LogQueryArrived(10f);                      // 미연결 때의 합성 응답 — session_list를 보낸 적이 없다
            Assert.IsFalse(p.IsUnsupported(999f));
            p.Sent();
            p.LogQueryArrived(10f);
            p.Reset();                                   // 창을 닫았다
            Assert.IsFalse(p.Waiting);
            Assert.IsFalse(p.IsUnsupported(999f));
        }

        [Test]
        public void Probe_OnlyFirstLogQuerySetsTheDeadline()
        {
            // 검색으로 log_query를 또 보내도 처음 받은 로그 응답 기준 2초다.
            var p = new SessionSupportProbe();
            p.Sent();
            p.LogQueryArrived(10f);
            p.LogQueryArrived(11.5f);
            Assert.IsTrue(p.IsUnsupported(12f));
        }

        [Test]
        public void Probe_EpsilonAbsorbsFloatError_AtTheDeadline()
        {
            // 유예만큼 기다린 직후의 now는 기한보다 아주 조금 작을 수 있다 — 0.01초 안쪽이면 지난 것으로 본다(그보다 이르면 아니다).
            var p = new SessionSupportProbe();
            p.Sent();
            p.LogQueryArrived(10f);
            float deadline = 10f + SessionListView.OldServerGraceSec;
            Assert.IsTrue(p.IsUnsupported(deadline - 0.005f));
            Assert.IsFalse(p.IsUnsupported(deadline - 0.02f));
        }

        [Test]
        public void Texts_AreDistinct_AndTitleLimitMatchesServer()
        {
            Assert.AreEqual(40, SessionListView.TitleMaxChars);   // 서버 session_service.TITLE_MAX_CHARS
            CollectionAssert.AllItemsAreUnique(new[] { SessionListView.EmptyTitle, SessionListView.HintUnsupported, SessionListView.HintLoadFailed });
        }
    }
}
