// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Server/LogSampleRulesTests.cs
// 예시 대화 파일(-logsample — 설명서 그림 log.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획)의 앞뒤 맞추기와 지금 대화의 행 차례.
// EN: Checks and row order for the -logsample example-conversation file.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using NUnit.Framework;

namespace OpenMascotAI.Server.Protocol.Tests
{
    public class LogSampleRulesTests
    {
        static List<SessionEntry> Sessions(params int[] ids)
        {
            var list = new List<SessionEntry>();
            foreach (var id in ids) list.Add(new SessionEntry { Id = id, Title = "t" + id, UpdatedAt = "2026-10-24 21:00:00" });
            return list;
        }

        static List<LogSampleRow> Rows(params (int id, int session)[] rows)
        {
            var list = new List<LogSampleRow>();
            foreach (var r in rows) list.Add(new LogSampleRow(r.id, r.session));
            return list;
        }

        [Test]
        public void Problem_IsNullForAConsistentSample()
        {
            Assert.That(LogSampleRules.Problem(Sessions(3, 2, 1), 3, Rows((31, 3), (32, 3), (21, 2))), Is.Null);
        }

        [Test]
        public void Problem_NamesWhatIsWrong()
        {
            Assert.That(LogSampleRules.Problem(Sessions(), 1, Rows((1, 1))), Is.Not.Null, "대화 목록이 비었다");
            Assert.That(LogSampleRules.Problem(Sessions(1, 1), 1, Rows((1, 1))), Is.Not.Null, "대화 id가 겹친다");
            Assert.That(LogSampleRules.Problem(Sessions(0), 0, Rows((1, 0))), Is.Not.Null, "대화 id가 양수가 아니다");
            Assert.That(LogSampleRules.Problem(Sessions(1, 2), 5, Rows((1, 1))), Is.Not.Null, "지금 대화가 목록에 없다");
            Assert.That(LogSampleRules.Problem(Sessions(1), 1, Rows()), Is.Not.Null, "행이 없다");
            Assert.That(LogSampleRules.Problem(Sessions(1), 1, Rows((7, 1), (7, 1))), Is.Not.Null, "행 id가 겹친다");
            Assert.That(LogSampleRules.Problem(Sessions(1), 1, Rows((7, 1), (8, 9))), Is.Not.Null, "목록에 없는 대화의 행");
            Assert.That(LogSampleRules.Problem(Sessions(1, 2), 1, Rows((7, 2))), Is.Not.Null, "지금 대화의 행이 없다");
            Assert.That(LogSampleRules.Problem(null, 1, null), Is.Not.Null);
        }

        [Test]
        public void Problem_CapsTheSampleSize()
        {
            var many = new List<LogSampleRow>();
            for (int i = 1; i <= LogSampleRules.MaxRows + 1; i++) many.Add(new LogSampleRow(i, 1));
            Assert.That(LogSampleRules.Problem(Sessions(1), 1, many), Is.Not.Null, "행이 상한을 넘는다");
            var ids = new int[LogSampleRules.MaxSessions + 1];
            for (int i = 0; i < ids.Length; i++) ids[i] = i + 1;
            Assert.That(LogSampleRules.Problem(Sessions(ids), 1, Rows((1, 1))), Is.Not.Null, "대화가 상한을 넘는다");
        }

        [Test]
        public void CurrentRowIds_KeepsTheCurrentSessionOldestFirst()
        {
            Assert.That(LogSampleRules.CurrentRowIds(Rows((33, 3), (21, 2), (31, 3), (32, 3)), 3), Is.EqualTo(new[] { 31, 32, 33 }));
            Assert.That(LogSampleRules.CurrentRowIds(Rows((21, 2)), 3), Is.Empty);
            Assert.That(LogSampleRules.CurrentRowIds(null, 3), Is.Empty);
        }
    }
}
