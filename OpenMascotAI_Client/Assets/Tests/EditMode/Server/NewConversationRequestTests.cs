using System;
using System.Collections.Generic;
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
        public void NotConnectedNotice_SaysWhatToDo()
        {
            // 무슨 일 + 할 일(캐릭터 앱 C9 — C7·C8 검토 후속 M-12)
            Assert.That(NewConversationRequest.Notice(NewConversationOutcome.NotConnected),
                Is.EqualTo("서버에 연결되어 있지 않아 새 대화를 시작하지 못했어요. 서버에 연결된 뒤 다시 해 주세요."));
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
                NewConversationRequest.Notice(NewConversationOutcome.AlreadyNew),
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
        public void StartedNotice_SaysWhereTheEarlierConversationIs()
        {
            // 트레이 '새 대화 시작'은 확인 없이 바로 시작한다(스펙 2026-10-16 character-app-ui §9-4, 캐릭터 앱 C6) — 대신 안내가 이전 대화의 자리를 말한다.
            // 대화 기록 창 "+ 새 대화"도 같은 문장(스펙 §5-2)
            Assert.That(NewConversationRequest.Notice(NewConversationOutcome.Started),
                Is.EqualTo("새 대화를 시작했어요. 이전 대화는 대화 기록 창 왼쪽 목록에 있어요."));
        }

        [Test]
        public void ConfirmCopy_MatchesTheSpec()
        {
            // 쓰지 않는 옛 카드의 본문도 창 새 이름(캐릭터 앱 C7 — 옛 '로그 창')
            Assert.That(NewConversationRequest.ConfirmBody,
                Is.EqualTo("지금 대화는 목록에 남고 새 대화를 시작해요. 대화 기록 창에서 언제든 돌아올 수 있어요."));
            Assert.That(NewConversationRequest.ConfirmOk, Is.EqualTo("새 대화 시작"));
        }

        [Test]
        public void OutcomeFor_CreatedFalse_IsAlreadyNew()
        {
            // 빈 세션이면 서버가 새로 만들지 않는다(created=false) — "이미 새 대화예요"(스펙 §6-2).
            Assert.That(NewConversationRequest.OutcomeFor(true, created: false), Is.EqualTo(NewConversationOutcome.AlreadyNew));
            Assert.That(NewConversationRequest.OutcomeFor(true, created: true), Is.EqualTo(NewConversationOutcome.Started));
            Assert.That(NewConversationRequest.OutcomeFor(false, created: false), Is.EqualTo(NewConversationOutcome.Failed));
            StringAssert.Contains("이미", NewConversationRequest.Notice(NewConversationOutcome.AlreadyNew));
        }

        [Test]
        public void ParseCreated_KeyPresence_DrivesTheVerdict()
        {
            // JsonUtility는 없음과 false를 가르지 못한다 — 구 서버(키 없음)는 true로 본다(LogWindowMarker.ParseWindowStart와 같은 이유).
            Assert.IsTrue(NewConversationRequest.ParseCreated(null));
            Assert.IsTrue(NewConversationRequest.ParseCreated("{\"op\":\"new_conversation_result\",\"ok\":true}"));
            Assert.IsTrue(NewConversationRequest.ParseCreated("{\"ok\": true, \"created\": true, \"session_id\": 3}"));
            Assert.IsFalse(NewConversationRequest.ParseCreated("{\"ok\": true, \"created\": false, \"session_id\": 3}"));
            Assert.IsFalse(NewConversationRequest.ParseCreated("{\"ok\":true,\"created\":false}"));
            Assert.IsTrue(NewConversationRequest.ParseCreated("{\"ok\":true,\"created\":null}"), "값이 불리언이 아니면 기본(true)");
        }

        [Test]
        public void ParseCreated_TruncatedValue_IsTrue_WithoutThrowing()
        {
            // 값이 잘린 원문(끝에서 끊김·"fals")도 예외 없이 기본(true) — CompareOrdinal은 남은 글자까지만 비교한다.
            Assert.IsTrue(NewConversationRequest.ParseCreated("{\"created\":"));
            Assert.IsTrue(NewConversationRequest.ParseCreated("{\"created\":fals"));
        }

        [Test]
        public void Preflight_NotConnectedOrPending_SaysSoAndStops()
        {
            // 트레이·대화 기록 창 "+ 새 대화"가 같은 흐름 하나(C5·C6 검토 후속 M8) — 보내기 전에 막히는 두 경우와 그 안내
            var said = new List<string>();
            Assert.IsFalse(NewConversationRequest.Preflight(connected: false, pending: false, said.Add));
            Assert.IsFalse(NewConversationRequest.Preflight(connected: true, pending: true, said.Add));
            Assert.IsTrue(NewConversationRequest.Preflight(connected: true, pending: false, said.Add));
            Assert.That(said, Is.EqualTo(new[] { NewConversationRequest.Notice(NewConversationOutcome.NotConnected), NewConversationRequest.AlreadyPendingNotice }));
        }

        [Test]
        public void Send_SaysEveryOutcome_AndTheNotSentCase()
        {
            // 보냈으면 결과마다(늦음 안내 뒤 늦게 온 실제 결과도) 부르는 쪽 일 → 안내, 보내지 못했으면 부르는 쪽 정리 → 기다리는 중 안내
            var said = new List<string>();
            var seen = new List<NewConversationOutcome>();
            Action<NewConversationOutcome> reply = null;
            Assert.IsTrue(NewConversationRequest.Send(cb => { reply = cb; return true; }, said.Add, seen.Add));
            reply(NewConversationOutcome.Delayed);
            reply(NewConversationOutcome.Started);
            Assert.That(seen, Is.EqualTo(new[] { NewConversationOutcome.Delayed, NewConversationOutcome.Started }));
            Assert.That(said, Is.EqualTo(new[] { NewConversationRequest.Notice(NewConversationOutcome.Delayed), NewConversationRequest.Notice(NewConversationOutcome.Started) }));
            bool unlocked = false;
            said.Clear();
            Assert.IsFalse(NewConversationRequest.Send(cb => false, said.Add, seen.Add, () => unlocked = true));
            Assert.IsTrue(unlocked, "보내지 못하면 부르는 쪽 정리(대화 기록 창 잠금 풀기)");
            Assert.That(said, Is.EqualTo(new[] { NewConversationRequest.AlreadyPendingNotice }));
        }
    }
}
