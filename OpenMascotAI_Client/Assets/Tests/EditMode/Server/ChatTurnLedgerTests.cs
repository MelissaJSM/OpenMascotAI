using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>클라 채팅 대기 회계(스펙 2026-09-02 §5-1) — req_id 등록/해소, seg0 승격·stale 판정, TTL, 레거시 폴백.</summary>
    public class ChatTurnLedgerTests
    {
        static ChatTurnLedger NewLedger(params string[] ids)
        {
            var q = new Queue<string>(ids);
            return new ChatTurnLedger(() => q.Count > 0 ? q.Dequeue() : System.Guid.NewGuid().ToString("N"));
        }

        [Test]
        public void Register_ReturnsIdAndCountsPending()
        {
            var l = NewLedger("a");
            Assert.That(l.Register(0f), Is.EqualTo("a"));
            Assert.That(l.PendingCount, Is.EqualTo(1));
            Assert.That(l.IsWaiting, Is.True);
        }

        [Test]
        public void Judge_Seg0WithPendingReqId_PromotesAndConsumes()
        {
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.Judge("T1", 0, "a", 1f), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.CurrentTurnId, Is.EqualTo("T1"));
            Assert.That(l.PendingCount, Is.EqualTo(0));
            Assert.That(l.Judge("T1", 1, "a", 2f), Is.EqualTo(SegmentVerdict.Accept));
        }

        [Test]
        public void Judge_Seg0OfUnknownReqId_IsStale()
        {
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.Judge("T9", 0, "ghost", 1f), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.CurrentTurnId, Is.Null);
            Assert.That(l.PendingCount, Is.EqualTo(1));      // 진짜 요청의 자격은 남아 있다
        }

        [Test]
        public void Judge_NonZeroSeqOfOtherTurn_IsStale()
        {
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.Judge("T1", 3, "a", 1f), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.PendingCount, Is.EqualTo(1));      // 엉뚱한 seq 프레임이 자격을 소모하지 않는다
        }

        [Test]
        public void ErrorOnFirstRequest_DoesNotStealSecondRequestsSeat()
        {
            // C6 회귀 — 연타 A·B, A가 무방출 오류로 죽어도 B의 seg0는 승격된다
            var l = NewLedger("a", "b");
            l.Register(0f); l.Register(0f);
            Assert.That(l.Resolve("a"), Is.True);                 // error{req_id:a}
            Assert.That(l.Judge("TB", 0, "b", 1f), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.PendingCount, Is.EqualTo(0));
        }

        [Test]
        public void CancelCurrentTurn_KeepsPendingUntilServerTerminates()
        {
            // C4 — 생성 중 중단: 서버가 보낼 종결 프레임(superseded)이 자격을 지운다
            var l = NewLedger("a");
            l.Register(0f);
            l.CancelCurrentTurn();
            Assert.That(l.IsWaiting, Is.True);
            Assert.That(l.Resolve("a"), Is.True);                 // chat_end{segments:0, req_id:a}
            Assert.That(l.IsWaiting, Is.False);
        }

        [Test]
        public void StragglerSeg0OfCancelledTurn_ThenNewTurn_BothResolveInOrder()
        {
            // 취소 직전에 이미 송신된 A의 seg0가 도착 → 승격(한 문장) → A chat_end → B seg0 승격
            var l = NewLedger("a", "b");
            l.Register(0f); l.Register(0f);
            Assert.That(l.Judge("TA", 0, "a", 1f), Is.EqualTo(SegmentVerdict.Promote));
            l.EndTurn("TA");
            Assert.That(l.CurrentTurnId, Is.Null);
            Assert.That(l.Judge("TB", 0, "b", 2f), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.CurrentTurnId, Is.EqualTo("TB"));
        }

        [Test]
        public void EndTurn_OnlyClearsOwnTurn()
        {
            var l = NewLedger("a", "b");
            l.Register(0f); l.Register(0f);
            l.Judge("TA", 0, "a", 1f);
            l.Judge("TB", 0, "b", 2f);                            // 새 턴이 이전 턴을 인수
            l.EndTurn("TA");                                      // 낡은 종료 — 무시
            Assert.That(l.CurrentTurnId, Is.EqualTo("TB"));
        }

        [Test]
        public void LegacyEmptyReqId_FallsBackToCounterRules()
        {
            var l = NewLedger("a", "b");
            l.Register(0f); l.Register(0f);
            Assert.That(l.Judge("T1", 0, "", 1f), Is.EqualTo(SegmentVerdict.Promote));   // 가장 오래된 1건 소모
            Assert.That(l.PendingCount, Is.EqualTo(1));
            Assert.That(l.Resolve(""), Is.True);                                          // 종결 프레임(구 서버) — 1건 소모
            Assert.That(l.Resolve(""), Is.False);
            Assert.That(l.Judge("T2", 0, "", 2f), Is.EqualTo(SegmentVerdict.Stale));     // 자격 0이면 stale
        }

        [Test]
        public void Expire_DropsPendingPastTtl()
        {
            var l = NewLedger("a");
            l.Register(0f);
            l.Expire(ChatTurnLedger.PendingTtlSec + 1f);
            Assert.That(l.IsWaiting, Is.False);
            Assert.That(l.Judge("T1", 0, "a", ChatTurnLedger.PendingTtlSec + 2f), Is.EqualTo(SegmentVerdict.Stale));
        }

        [Test]
        public void Touch_DefersExpiryWhileToolsRun()
        {
            // 자비스 도구 턴 — tool_running 하트비트가 TTL을 계속 미뤄 첫 세그먼트가 늦어도 답변을 버리지 않는다
            var l = NewLedger("a");
            l.Register(0f);
            l.Touch(ChatTurnLedger.PendingTtlSec - 1f);
            Assert.That(l.Judge("T1", 0, "a", ChatTurnLedger.PendingTtlSec * 2f - 2f), Is.EqualTo(SegmentVerdict.Promote));
        }

        [Test]
        public void HardReset_ClearsEverything()
        {
            var l = NewLedger("a");
            l.Register(0f);
            l.Judge("T1", 0, "a", 1f);
            l.Register(1f);
            l.HardReset();
            Assert.That(l.CurrentTurnId, Is.Null);
            Assert.That(l.PendingCount, Is.EqualTo(0));
        }
    }
}
