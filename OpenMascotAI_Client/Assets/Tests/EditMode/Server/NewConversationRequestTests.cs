using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>새 대화 시작(보고서 F3) — 응답 대조(늦은 응답 포함), 서버가 앞선 턴을 끝낸 뒤에야 재는 시간 초과, 결과 안내 문구.</summary>
    public class NewConversationRequestTests
    {
        [Test]
        public void Matches_OnlyItsRequestId()
        {
            var r = new NewConversationRequest("rid-1", 0f);
            Assert.That(r.RequestId, Is.EqualTo("rid-1"));
            Assert.That(r.Matches("rid-1"), Is.True);
            Assert.That(r.Matches("rid-2"), Is.False);
            Assert.That(r.Matches(""), Is.False);
            Assert.That(r.Matches(null), Is.False);
        }

        [Test]
        public void TimedOut_AfterQuietWindow_WhenServerIdle()
        {
            var r = new NewConversationRequest("r", 10f);
            Assert.That(r.TimedOut(10f + NewConversationRequest.QuietTimeoutSec - 0.1f, serverBusy: false), Is.False);
            Assert.That(r.TimedOut(10f + NewConversationRequest.QuietTimeoutSec, serverBusy: false), Is.True, "구 서버는 op를 몰라 답이 없다");
        }

        [Test]
        public void TimedOut_WaitsWhileServerIsBusy_ThenCountsFromQuiet()
        {
            // 서버는 new_conversation을 진행 중인 턴 뒤에 처리한다 — 긴 답변 중에 눌러도 시간 초과로 오인하지 않는다.
            var r = new NewConversationRequest("r", 0f);
            for (int i = 0; i <= 20; i++) Assert.That(r.TimedOut(i * 5f, serverBusy: true), Is.False, "busy " + i);
            Assert.That(r.TimedOut(110f, serverBusy: false), Is.False, "한가해진 뒤 10초");
            Assert.That(r.TimedOut(100f + NewConversationRequest.QuietTimeoutSec, serverBusy: false), Is.True);
        }

        [Test]
        public void TimedOut_LongBusyTurn_KeepsWaiting_ThenQuietRule()
        {
            // 자비스 도구 턴은 도구 신호가 오는 한 30분까지 정상이다(대기 회계 MaxExtendWindowSec) — 바쁜 동안은 시간 초과로 끊지 않고,
            // 한가해진 뒤 QuietTimeoutSec 규칙만 쓴다(K8 검토 2a).
            var r = new NewConversationRequest("r", 0f);
            for (float t = 0f; t <= ChatTurnLedger.MaxExtendWindowSec; t += 30f)
                Assert.That(r.TimedOut(t, serverBusy: true), Is.False, "busy t=" + t);
            float idle = ChatTurnLedger.MaxExtendWindowSec;
            Assert.That(r.TimedOut(idle + NewConversationRequest.QuietTimeoutSec - 0.1f, serverBusy: false), Is.False);
            Assert.That(r.TimedOut(idle + NewConversationRequest.QuietTimeoutSec, serverBusy: false), Is.True);
        }

        [Test]
        public void TimedOut_AbsoluteCap_IsBeyondTheLongestBusyTurn()
        {
            // 바쁨 표식이 끝내 풀리지 않아도 언젠가는 알린다 — 다만 대기 회계가 바쁨을 유지할 수 있는 최장(연장 창 + 침묵 TTL)보다 짧으면 안 된다.
            Assert.That(NewConversationRequest.AbsoluteTimeoutSec,
                Is.GreaterThanOrEqualTo(ChatTurnLedger.MaxExtendWindowSec + ChatTurnLedger.PendingTtlSec));
            var r = new NewConversationRequest("r", 0f);
            Assert.That(r.TimedOut(NewConversationRequest.AbsoluteTimeoutSec - 1f, serverBusy: true), Is.False);
            Assert.That(r.TimedOut(NewConversationRequest.AbsoluteTimeoutSec, serverBusy: true), Is.True);
        }

        [Test]
        public void TimeoutOutcome_CurrentServer_SaysSlow_NotOldServer()
        {
            // /health에 llm_mode(S7)가 있는 서버는 new_conversation을 안다 — 늦을 뿐이니 "최신 버전인지 확인" 문구를 쓰지 않는다(K8 검토 2b).
            Assert.That(NewConversationRequest.TimeoutOutcome(serverKnowsOp: true), Is.EqualTo(NewConversationOutcome.Delayed));
            Assert.That(NewConversationRequest.TimeoutOutcome(serverKnowsOp: false), Is.EqualTo(NewConversationOutcome.TimedOut));
            var slow = NewConversationRequest.Notice(NewConversationOutcome.Delayed);
            StringAssert.DoesNotContain("최신 버전", slow);
            StringAssert.Contains("늦", slow);
            StringAssert.Contains("최신 버전", NewConversationRequest.Notice(NewConversationOutcome.TimedOut));
        }

        [Test]
        public void LateResult_AfterTimeoutNotice_IsAcceptedOnce_AsLate()
        {
            // 시간 초과를 알린 뒤 온 결과도 실제 결과로 알리고 로그창을 갱신한다 — 서버는 이미 경계를 옮겼을 수 있다(K8 검토 2c).
            var r = new NewConversationRequest("rid", 0f);
            Assert.That(r.TimeoutNotified, Is.False);
            Assert.That(r.TimedOut(NewConversationRequest.QuietTimeoutSec, serverBusy: false), Is.True);
            r.MarkTimeoutNotified();
            Assert.That(r.TimeoutNotified, Is.True);
            Assert.That(r.TryAccept("other", out _), Is.False, "다른 요청의 응답");
            Assert.That(r.TryAccept("rid", out bool late), Is.True);
            Assert.That(late, Is.True);
            Assert.That(r.TryAccept("rid", out _), Is.False, "같은 응답은 한 번만");
        }

        [Test]
        public void OnTimeResult_IsAcceptedOnce_NotLate()
        {
            var r = new NewConversationRequest("rid", 0f);
            Assert.That(r.TryAccept("rid", out bool late), Is.True);
            Assert.That(late, Is.False);
            Assert.That(r.TryAccept("rid", out _), Is.False);
        }

        [Test]
        public void OutcomeFor_MapsOk()
        {
            Assert.That(NewConversationRequest.OutcomeFor(true), Is.EqualTo(NewConversationOutcome.Started));
            Assert.That(NewConversationRequest.OutcomeFor(false), Is.EqualTo(NewConversationOutcome.Failed));
        }

        [Test]
        public void Notices_AreDistinct_AndHaveNoPersonName()
        {
            var all = new[]
            {
                NewConversationRequest.Notice(NewConversationOutcome.Started),
                NewConversationRequest.Notice(NewConversationOutcome.Failed),
                NewConversationRequest.Notice(NewConversationOutcome.TimedOut),
                NewConversationRequest.Notice(NewConversationOutcome.NotConnected),
                NewConversationRequest.Notice(NewConversationOutcome.Delayed),
                NewConversationRequest.AlreadyPendingNotice,
            };
            CollectionAssert.AllItemsAreNotNull(all);
            CollectionAssert.AllItemsAreUnique(all);
            foreach (var s in all)
            {
                Assert.That(s, Is.Not.Empty);
                StringAssert.DoesNotContain("루시아", s);
                StringAssert.DoesNotContain("멜리사", s);
            }
            StringAssert.Contains("새 대화", NewConversationRequest.Notice(NewConversationOutcome.Started));
        }

        [Test]
        public void ConfirmCopy_MatchesTheSpec()
        {
            Assert.That(NewConversationRequest.ConfirmBody,
                Is.EqualTo("지금까지의 대화는 기록에 남지만, 캐릭터는 이 시점부터의 대화만 이어서 기억해요."));
            Assert.That(NewConversationRequest.ConfirmOk, Is.EqualTo("새 대화 시작"));
        }
    }
}
