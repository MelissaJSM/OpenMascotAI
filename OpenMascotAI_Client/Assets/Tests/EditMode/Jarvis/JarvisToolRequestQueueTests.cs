using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// tool_request 대기열(JarvisHost.Pump가 쓴다, K10 검토 1) — 앞의 일(예약 루틴·긴 도구)이 길어지는 동안 쌓인 요청을 서버가 이미 기다리기를 그만뒀다면
    /// 실행하지 않고 timeout으로 닫는다. 서버는 그 시간이 지나면 "실패"로 보고 턴을 이어 가므로, 뒤늦게 실행하면 모델이 실패라고 말한 동작이 턴 뒤에
    /// 실제로 일어난다(부록 S14 ①). 서버 대기 시간은 turn.py _client_tool_wait와 같은 식(도구 타임아웃 + 확인 등급이면 확인 대기 + 왕복 여유 3초,
    /// 루틴 실행은 도구 타임아웃 × 10 + 확인 대기 + 3초).
    /// </summary>
    public class JarvisToolRequestQueueTests
    {
        static ToolRequestMsg Req(string id, string name = "open_app", string risk = "safe", string args = "{}")
            => new ToolRequestMsg { op = "tool_request", call_id = id, name = name, risk = risk, args_json = args };

        static JarvisSettings S(int tool = 30, int confirm = 30) => new JarvisSettings { enabled = true, toolTimeoutSec = tool, confirmWaitSec = confirm };

        [Test]
        public void ServerWait_MatchesTheServerFormula()
        {
            Assert.AreEqual(33f, JarvisToolWait.ServerWaitSec(Req("a"), S()), 1e-4f, "safe: 도구 타임아웃 + 왕복 여유 3");
            Assert.AreEqual(63f, JarvisToolWait.ServerWaitSec(Req("b", risk: "confirm"), S()), 1e-4f, "confirm: 확인 대기까지");
            Assert.AreEqual(30f * 10f + 30f + 3f, JarvisToolWait.ServerWaitSec(Req("c", "routine", "safe", "{\"action\":\"run\",\"name\":\"x\"}"), S()), 1e-4f,
                            "루틴 실행: 도구 타임아웃 × 서버 ROUTINE_MAX_STEPS(10) + 확인 대기 + 3");
            Assert.AreEqual(63f, JarvisToolWait.ServerWaitSec(Req("d", "routine", "confirm", "{\"action\":\"save\"}"), S()), 1e-4f, "루틴 저장은 일반 식");
            Assert.AreEqual(8f, JarvisToolWait.ServerWaitSec(Req("e"), S(5, 5)), 1e-4f);
            Assert.AreEqual(33f, JarvisToolWait.ServerWaitSec(Req("f"), null), 1e-4f, "설정이 없으면 서버 기본값(30초)");
        }

        /// <summary>왕복 여유(3초)까지 대기열에서 써 버린 요청은 지금 시작해도 결과가 서버 대기 안에 닿지 않는다 — safe 요청이면 도구 타임아웃만큼 기다린 때부터.</summary>
        [Test]
        public void Stale_Boundary_LeavesTheRoundtripSlack()
        {
            Assert.IsFalse(JarvisToolWait.IsStale(Req("a"), S(), 29.9f));
            Assert.IsTrue(JarvisToolWait.IsStale(Req("a"), S(), 30f));
            Assert.IsFalse(JarvisToolWait.IsStale(Req("b", risk: "confirm"), S(), 59.9f), "확인 등급은 확인 대기만큼 더 기다린다");
            Assert.IsTrue(JarvisToolWait.IsStale(Req("b", risk: "confirm"), S(), 60f));
        }

        [Test]
        public void FreshRequests_AreHandedOutInOrder_WithoutClosingThem()
        {
            var q = new JarvisToolRequestQueue();
            var closed = new List<ToolResultPayload>();
            q.Add(Req("1"), r => closed.Add(r), 0f);
            q.Add(Req("2"), r => closed.Add(r), 1f);
            Assert.AreEqual(2, q.Count);
            Assert.IsTrue(q.TryTake(5f, S(), out var a, out var doneA));
            Assert.AreEqual("1", a.call_id);
            Assert.IsNotNull(doneA);
            Assert.IsTrue(q.TryTake(6f, S(), out var b, out _));
            Assert.AreEqual("2", b.call_id);
            Assert.IsFalse(q.TryTake(7f, S(), out _, out _));
            Assert.AreEqual(0, closed.Count, "실행할 요청은 대기열이 닫지 않는다(실행 뒤 호스트가 done을 부른다)");
        }

        /// <summary>예약 루틴이 40초 도는 동안 쌓인 요청 — 서버는 33초에 timeout으로 넘어갔다. 실행하지 않고 timeout으로 닫고 다음 요청으로 간다.</summary>
        [Test]
        public void StaleRequests_AreClosedWithTimeout_AndNeverHandedOut()
        {
            var q = new JarvisToolRequestQueue();
            var closed = new List<ToolResultPayload>();
            var stale = new List<string>();
            q.Add(Req("old"), r => closed.Add(r), 0f);
            q.Add(Req("new"), r => closed.Add(r), 38f);
            Assert.IsTrue(q.TryTake(40f, S(), out var req, out _, (r, waited) => stale.Add(r.call_id + "@" + waited.ToString("0"))));
            Assert.AreEqual("new", req.call_id, "만료된 요청은 건너뛰고 다음 요청");
            Assert.AreEqual(1, closed.Count);
            Assert.AreEqual("old", closed[0].call_id);
            Assert.IsFalse(closed[0].ok);
            Assert.AreEqual("timeout", closed[0].error);
            CollectionAssert.AreEqual(new[] { "old@40" }, stale);
            Assert.AreEqual(0, q.Count);
        }

        [Test]
        public void OnlyStaleRequests_ReturnsFalse_AfterClosingThemAll()
        {
            var q = new JarvisToolRequestQueue();
            var closed = new List<ToolResultPayload>();
            q.Add(Req("1"), r => closed.Add(r), 0f);
            q.Add(Req("2", risk: "confirm"), r => closed.Add(r), 0f);
            Assert.IsFalse(q.TryTake(100f, S(), out var req, out var done));
            Assert.IsNull(req); Assert.IsNull(done);
            CollectionAssert.AreEqual(new[] { "1", "2" }, closed.Select(r => r.call_id).ToArray());
        }

        [Test]
        public void FailAll_ClosesEverythingWithTheReason_EvenIfACallbackThrows()
        {
            var q = new JarvisToolRequestQueue();
            var closed = new List<ToolResultPayload>();
            q.Add(Req("1"), r => closed.Add(r), 0f);
            q.Add(Req("2"), r => { closed.Add(r); throw new InvalidOperationException("콜백 오류"); }, 0f);
            q.Add(Req("3"), r => closed.Add(r), 0f);
            q.FailAll("superseded");
            Assert.AreEqual(0, q.Count);
            CollectionAssert.AreEqual(new[] { "1", "2", "3" }, closed.Select(r => r.call_id).ToArray());
            Assert.IsTrue(closed.All(r => !r.ok && r.error == "superseded"));
        }
    }
}
