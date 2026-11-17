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
        public void Expire_OnEmptyLedger_IsNoOp()
        {
            // A1 — 빈 목록 조기 반환. Register(내부 Expire 호출)로 잠깐 채웠다 비운 뒤 재확인.
            var l = NewLedger();
            Assert.DoesNotThrow(() => l.Expire(0f));
            Assert.That(l.PendingCount, Is.EqualTo(0));
            Assert.That(l.CurrentTurnId, Is.Null);
            Assert.DoesNotThrow(() => l.Expire(ChatTurnLedger.PendingTtlSec * 10f));
            Assert.That(l.PendingCount, Is.EqualTo(0));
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
        public void Expire_DropsOnlyPastTtl_SurvivorsKeepOrder_ThenResolveEmptyConsumesOldestSurvivor()
        {
            // 나이가 섞인 pending 3건 — TTL을 넘긴 것만 제거되고 나머지는 등록 순서를 그대로 유지한다(리뷰 M3).
            var l = NewLedger("a", "b", "c");
            l.Register(0f);     // a: 350 - 0   = 350 > TTL(300) → 만료 대상
            l.Register(100f);   // b: 350 - 100 = 250 → 생존
            l.Register(250f);   // c: 350 - 250 = 100 → 생존
            Assert.That(l.PendingCount, Is.EqualTo(3));

            l.Expire(350f);
            Assert.That(l.PendingCount, Is.EqualTo(2));
            Assert.That(l.Resolve("a"), Is.False);   // 만료된 a는 더 이상 없다

            // Resolve("")는 가장 오래된 생존자부터 소모한다 — 순서가 등록 순(b, c)대로 유지됐는지 확인.
            Assert.That(l.Resolve(""), Is.True);
            Assert.That(l.Resolve("b"), Is.False);   // 방금 Resolve("")가 소모한 게 b였다
            Assert.That(l.PendingCount, Is.EqualTo(1));
            Assert.That(l.Resolve("c"), Is.True);    // 마지막 생존자 c는 그대로 남아 있었다
            Assert.That(l.PendingCount, Is.EqualTo(0));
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

        // ── D26: 끊긴 턴 정리 — TTL 만료를 호출부에 알린다 ─────────────────────────

        [Test]
        public void Expire_ReturnsHowManyExpired()
        {
            var l = NewLedger("a", "b");
            l.Register(0f);
            l.Register(200f);
            Assert.That(l.Expire(ChatTurnLedger.PendingTtlSec + 1f), Is.EqualTo(1));   // a만 만료
            Assert.That(l.Expire(ChatTurnLedger.PendingTtlSec + 1f), Is.EqualTo(0));
        }

        [Test]
        public void TakeExpired_ReportsTtlExpiryOnce()
        {
            // TTL 만료는 전에는 조용히 지웠다 — 호출부가 마이크 억제·로딩 표정을 풀 수 있게 한 번 알린다.
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.TakeExpired(), Is.False, "아직 만료 전");
            l.Expire(ChatTurnLedger.PendingTtlSec + 1f);
            Assert.That(l.TakeExpired(), Is.True);
            Assert.That(l.TakeExpired(), Is.False, "한 번 가져가면 끝");
        }

        [Test]
        public void TakeExpired_AlsoReportsExpiryDoneInsideJudgeOrRegister()
        {
            // Register·Judge도 안에서 Expire를 부른다 — 거기서 지워진 것도 놓치면 안 된다.
            var l = NewLedger("a", "b");
            l.Register(0f);
            Assert.That(l.Judge("T9", 3, "x", ChatTurnLedger.PendingTtlSec + 5f), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.TakeExpired(), Is.True);
            l.Register(0f);
            l.Register(ChatTurnLedger.PendingTtlSec + 10f);   // 앞 건은 여기서 만료
            Assert.That(l.TakeExpired(), Is.True);
        }

        [Test]
        public void TakeExpired_FalseForResolveHardResetAndTouchedPending()
        {
            var l = NewLedger("a", "b", "c");
            l.Register(0f);
            l.Resolve("a");
            l.Register(0f);
            l.HardReset();   // 끊김 정리는 호출부가 따로 한다 — 만료로 세지 않는다
            l.Register(0f);
            l.Touch(ChatTurnLedger.PendingTtlSec);
            l.Expire(ChatTurnLedger.PendingTtlSec + 1f);   // Touch로 미뤄졌다
            Assert.That(l.TakeExpired(), Is.False);
        }

        [Test]
        public void ShouldReleaseMic_OnlyWhenSuppressionIsActuallyOn()
        {
            // 억제가 안 걸려 있는데 재개를 부르면 VoicePipeline.Resume의 쿨다운(0.4초)이 괜히 돌아 말 첫머리를 버린다(검토 사소 4).
            var l = NewLedger();
            Assert.That(l.ShouldReleaseMic(suppressed: true, playing: false, uploading: false), Is.True);
            Assert.That(l.ShouldReleaseMic(suppressed: false, playing: false, uploading: false), Is.False);
            Assert.That(l.ShouldReleaseMic(suppressed: true, playing: true, uploading: false), Is.False, "재생 중이면 재생 끝이 푼다");
            Assert.That(l.ShouldReleaseMic(suppressed: true, playing: false, uploading: true), Is.False);
        }

        [Test]
        public void IdleForMic_OnlyWhenNothingPendingPlayingOrUploading()
        {
            var l = NewLedger("a");
            Assert.That(l.IdleForMic(playing: false, uploading: false), Is.True);
            Assert.That(l.IdleForMic(playing: true, uploading: false), Is.False, "재생 중에는 풀지 않는다(재생 끝이 푼다)");
            Assert.That(l.IdleForMic(playing: false, uploading: true), Is.False, "첨부 업로드 중 = 곧 chat이 나간다");
            l.Register(0f);
            Assert.That(l.IdleForMic(false, false), Is.False, "대기 중인 턴이 있다");
            l.Judge("T1", 0, "a", 1f);
            Assert.That(l.IdleForMic(false, false), Is.False, "재생 턴이 있다");
            l.EndTurn("T1");
            Assert.That(l.IdleForMic(false, false), Is.True);
        }

        // ── 선톡(관찰·알림) 배경 턴 승격 (스펙 2026-09-10 §4-2) ──────────────────

        [Test]
        public void Judge_BackgroundSeg0_NoPendingNotBusy_Promotes()
        {
            var l = NewLedger();
            Assert.That(l.Judge("B1", 0, "", 1f, "observe", false), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.CurrentTurnId, Is.EqualTo("B1"));
            Assert.That(l.Judge("B1", 1, "", 2f, "observe", true), Is.EqualTo(SegmentVerdict.Accept));
        }

        [Test]
        public void Judge_BackgroundSeg0_WithPending_IsStaleAndKeepsPending()
        {
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.Judge("B1", 0, "", 1f, "notification", false), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.CurrentTurnId, Is.Null);
            Assert.That(l.PendingCount, Is.EqualTo(1));      // 배경 턴은 내 chat 자격을 소모하지 않는다
        }

        [Test]
        public void Judge_BackgroundSeg0_WhenBusy_IsStale()
        {
            var l = NewLedger();
            Assert.That(l.Judge("B1", 0, "", 1f, "observe", true), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.CurrentTurnId, Is.Null);
        }

        [Test]
        public void Judge_EmptyOrChatSource_UsesChatRule()
        {
            var l = NewLedger("a");
            l.Register(0f);
            // 빈 source(구 서버)·"chat"은 기존 규칙: req_id가 pending에 있어야 승격, 자격 소모
            Assert.That(l.Judge("T1", 0, "a", 1f, "", false), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.PendingCount, Is.EqualTo(0));
            var m = NewLedger("b");
            m.Register(0f);
            Assert.That(m.Judge("T2", 0, "ghost", 1f, "chat", false), Is.EqualTo(SegmentVerdict.Stale));
        }

        [Test]
        public void Judge_BackgroundFollowupOfOtherTurn_IsStale()
        {
            var l = NewLedger();
            Assert.That(l.Judge("B1", 0, "", 1f, "observe", false), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.Judge("B2", 1, "", 2f, "observe", true), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.CurrentTurnId, Is.EqualTo("B1"));
        }

        // ── 리얼톡 OFF 뒤 늦게 도착한 관찰 발화 (2026-09-13 버그: 끄기 직전 올라간 틱이 끈 뒤에 말함) ──

        [Test]
        public void DropObserveSpeech_OnlyObserveSourceWhileRealTalkOff()
        {
            Assert.That(ChatTurnLedger.DropObserveSpeech("observe", realTalkOn: false), Is.True);
            Assert.That(ChatTurnLedger.DropObserveSpeech("observe", realTalkOn: true), Is.False);
            // 알림 선톡은 리얼톡과 무관한 기능이다 — 끄지 않는다
            Assert.That(ChatTurnLedger.DropObserveSpeech("notification", realTalkOn: false), Is.False);
            Assert.That(ChatTurnLedger.DropObserveSpeech("chat", realTalkOn: false), Is.False);
            Assert.That(ChatTurnLedger.DropObserveSpeech("", realTalkOn: false), Is.False);
            Assert.That(ChatTurnLedger.DropObserveSpeech(null, realTalkOn: false), Is.False);
        }

        [Test]
        public void Judge_ObserveSeg0AfterRealTalkOff_IsStale_ButPlayingTurnContinues()
        {
            // 클라 배선: busy 인자에 DropObserveSpeech를 합친다 — 새 관찰 턴 승격만 막고
            var l = NewLedger();
            bool off = ChatTurnLedger.DropObserveSpeech("observe", realTalkOn: false);
            Assert.That(l.Judge("B1", 0, "", 1f, "observe", busy: off), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.CurrentTurnId, Is.Null);

            // 켜진 상태에서 이미 재생을 시작한 턴은 도중에 꺼도 끝까지 받는다(말하다 뚝 끊기지 않게)
            var m = NewLedger();
            Assert.That(m.Judge("B2", 0, "", 1f, "observe", busy: false), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(m.Judge("B2", 1, "", 2f, "observe", busy: off), Is.EqualTo(SegmentVerdict.Accept));
        }

        [Test]
        public void DropObserveSpeech_AlsoWhileDoNotDisturb()
        {
            // 점검 2026-11-17 K-18 — '먼저 말 걸기 쉬기'를 켠 직후 도착한 관찰 발화(켜기 직전 올라간 틱)도 버린다
            Assert.That(ChatTurnLedger.DropObserveSpeech("observe", realTalkOn: true, doNotDisturb: true), Is.True);
            Assert.That(ChatTurnLedger.DropObserveSpeech("observe", realTalkOn: true, doNotDisturb: false), Is.False);
            Assert.That(ChatTurnLedger.DropObserveSpeech("observe", realTalkOn: false, doNotDisturb: false), Is.True, "리얼톡 끄기 규칙은 그대로");
            // 알림 발화·채팅·외부 트리거·하루 첫 인사는 대상이 아니다(자비스 타이머 통보는 방해 금지와 무관)
            foreach (var source in new[] { "notification", "notify", "greeting", "chat", "", null })
                Assert.That(ChatTurnLedger.DropObserveSpeech(source, realTalkOn: true, doNotDisturb: true), Is.False, source ?? "null");
        }

        // ── 부록 S14: 도구 신호를 턴에 묶기 ──────────────────────────────────

        [Test]
        public void AcceptsToolSignal_OnlyWithPendingOrCurrentTurn()
        {
            // 클라가 발급한 요청 ID("req-1")와 서버가 붙이는 턴 ID("turn-A")는 다른 종류다 — 도구 신호는 요청 ID로 대조한다.
            var l = NewLedger("req-1");
            Assert.That(l.AcceptsToolSignal(""), Is.False, "대기·재생 중 턴이 없으면 거부");
            Assert.That(l.AcceptsToolSignal("req-1"), Is.False);
            l.Register(0f);
            Assert.That(l.AcceptsToolSignal(""), Is.True, "구 서버: 대기 중인 chat이 있으면 받는다");
            Assert.That(l.AcceptsToolSignal("req-1"), Is.True, "새 서버: req_id가 대기 중이면 받는다");
            Assert.That(l.AcceptsToolSignal("ghost"), Is.False, "대기에 없는 req_id는 거부");
        }

        [Test]
        public void AcceptsToolSignal_MidTurnAfterFirstSegment_MatchesRequestIdNotTurnId()
        {
            // 서버는 문장(세그먼트)을 먼저 내고 그 뒤에 도구를 부를 수 있다 — 첫 세그먼트로 승격된 뒤에도 같은 요청의 도구는 받는다.
            var l = NewLedger("req-1");
            l.Register(0f);
            Assert.That(l.Judge("turn-A", 0, "req-1", 1f), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.CurrentReqId, Is.EqualTo("req-1"));
            Assert.That(l.AcceptsToolSignal("req-1"), Is.True, "재생 중인 chat 턴을 연 요청 ID");
            Assert.That(l.AcceptsToolSignal("turn-A"), Is.False, "서버 턴 ID는 요청 ID가 아니다");
            Assert.That(l.AcceptsToolSignal(""), Is.True, "구 서버: 재생 중인 chat 턴이 있으면 받는다");
            l.EndTurn("turn-A");
            Assert.That(l.AcceptsToolSignal("req-1"), Is.False, "턴이 끝나면 거부");
            Assert.That(l.AcceptsToolSignal(""), Is.False);
        }

        [Test]
        public void AcceptsToolSignal_OldServerPromote_RemembersConsumedRequest()
        {
            // 구 서버는 세그먼트에 req_id를 싣지 않는다 — 승격 때 소모한 대기 요청이 현재 턴의 요청이다.
            var l = NewLedger("req-1");
            l.Register(0f);
            Assert.That(l.Judge("turn-A", 0, "", 1f), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.CurrentReqId, Is.EqualTo("req-1"));
            Assert.That(l.AcceptsToolSignal("req-1"), Is.True);
        }

        [Test]
        public void AcceptsToolSignal_BackgroundTurn_IsNotAToolTurn()
        {
            // 서버가 시작한 선톡(관찰·알림) 턴은 사용자가 말한 턴이 아니다 — 도구 신호를 받지 않는다.
            var m = NewLedger();
            Assert.That(m.Judge("bg-1", 0, "", 1f, "observe", false), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(m.CurrentReqId, Is.Null);
            Assert.That(m.AcceptsToolSignal(""), Is.False, "선톡 턴 재생 중이어도 대기 chat이 없으면 거부");
            Assert.That(m.AcceptsToolSignal("bg-1"), Is.False, "선톡 턴 ID로도 받지 않는다");
        }

        [Test]
        public void CountToolCall_PersistsAcrossFirstSegment_ClearedAtTurnEnd()
        {
            var l = NewLedger("req-1");
            l.Register(0f);
            Assert.That(l.CountToolCall("req-1"), Is.EqualTo(1));
            l.Judge("turn-A", 0, "req-1", 1f);   // 첫 세그먼트 — 턴 중간
            Assert.That(l.CountToolCall("req-1"), Is.EqualTo(2), "첫 세그먼트가 와도 같은 턴의 호출 수를 이어 센다");
            l.EndTurn("turn-A");
            Assert.That(l.CountToolCall("req-1"), Is.EqualTo(1), "턴이 끝나면 회계를 지운다");
        }

        [Test]
        public void CountToolCall_ClearedOnCancelAndHardReset()
        {
            var l = NewLedger("req-1", "req-2");
            l.Register(0f);
            l.CountToolCall("req-1");
            l.Judge("turn-A", 0, "req-1", 1f);
            l.CountToolCall("req-1");
            l.CancelCurrentTurn();
            Assert.That(l.CurrentReqId, Is.Null);
            Assert.That(l.CountToolCall("req-1"), Is.EqualTo(1), "사용자 중단으로 턴이 끝나면 회계를 지운다");
            l.Register(0f);
            l.CountToolCall("req-2");
            l.HardReset();
            Assert.That(l.CountToolCall("req-2"), Is.EqualTo(1));
        }

        [Test]
        public void CountToolCall_PerTurnAndLegacyKey()
        {
            var l = NewLedger();
            Assert.That(l.CountToolCall("a"), Is.EqualTo(1));
            Assert.That(l.CountToolCall("a"), Is.EqualTo(2));
            Assert.That(l.CountToolCall("b"), Is.EqualTo(1), "다른 턴은 따로 센다");
            Assert.That(l.CountToolCall(""), Is.EqualTo(1), "구 서버 공용 카운터");
            Assert.That(l.CountToolCall(null), Is.EqualTo(2), "null은 빈 키와 같다");
        }

        [Test]
        public void CountToolCall_ResetsWhenTurnRegisteredOrResolved()
        {
            var l = NewLedger("a", "a");
            l.Register(0f);
            Assert.That(l.CountToolCall("a"), Is.EqualTo(1));
            Assert.That(l.CountToolCall("a"), Is.EqualTo(2));
            l.Resolve("a");
            l.Register(0f);   // 같은 id 재사용 — 호출 수는 새로 센다
            Assert.That(l.CountToolCall("a"), Is.EqualTo(1));
        }

        [Test]
        public void Touch_Targeted_ExtendsOnlyThatTurn()
        {
            var l = NewLedger("a", "b");
            l.Register(0f);     // a
            l.Register(0f);     // b
            Assert.That(l.Touch("a", 200f), Is.True);
            // b는 연장되지 않았으므로 TTL을 넘기면 b만 만료된다.
            Assert.That(l.Expire(ChatTurnLedger.PendingTtlSec + 1f), Is.EqualTo(1));
            Assert.That(l.AcceptsToolSignal("a"), Is.True, "연장된 a는 남아 있다");
            Assert.That(l.AcceptsToolSignal("b"), Is.False, "연장 안 된 b는 만료");
        }

        [Test]
        public void Touch_UnknownReqId_DoesNotExtend()
        {
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.Touch("ghost", 200f), Is.False);
        }

        [Test]
        public void Touch_StopsExtending_PastTotalWindow()
        {
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.Touch("a", ChatTurnLedger.MaxExtendWindowSec - 10f), Is.True, "창 안이면 연장");
            Assert.That(l.Touch("a", ChatTurnLedger.MaxExtendWindowSec + 10f), Is.False, "최초 등록 뒤 총 창을 넘으면 연장하지 않는다");
        }

        [Test]
        public void Touch_StopsExtending_PastCountCap()
        {
            var l = NewLedger("a");
            l.Register(0f);
            for (int i = 0; i < ChatTurnLedger.MaxTouchExtensions; i++)
                Assert.That(l.Touch("a", 1f), Is.True, $"연장 {i}");
            Assert.That(l.Touch("a", 1f), Is.False, "연장 횟수 상한을 넘으면 더는 미루지 않는다");
        }

        [Test]
        public void IsBackground_ClassifiesSource()
        {
            Assert.That(ChatTurnLedger.IsBackground(null), Is.False);
            Assert.That(ChatTurnLedger.IsBackground(""), Is.False);
            Assert.That(ChatTurnLedger.IsBackground("chat"), Is.False);
            Assert.That(ChatTurnLedger.IsBackground("observe"), Is.True);
            Assert.That(ChatTurnLedger.IsBackground("notification"), Is.True);
            Assert.That(ChatTurnLedger.IsBackground("notify"), Is.True, "외부 트리거도 선톡 턴(대기 자격을 소모하지 않는다)");
            Assert.That(ChatTurnLedger.IsBackground("greeting"), Is.True);
        }

        // ── S7 검토 (c) — 관찰 잠금은 클라가 잠그고 보낸 요청(관찰·알림)의 종결만 푼다 ──

        [Test]
        public void HoldsObserveLock_OnlyClientLockedSources()
        {
            Assert.That(ChatTurnLedger.HoldsObserveLock("observe"), Is.True);
            Assert.That(ChatTurnLedger.HoldsObserveLock("notification"), Is.True);
            Assert.That(ChatTurnLedger.HoldsObserveLock("notify"), Is.False, "서버가 시작한 외부 트리거 — 클라가 잠그지 않았다");
            Assert.That(ChatTurnLedger.HoldsObserveLock("greeting"), Is.False, "하루 첫 인사도 잠금을 걸지 않고 보낸다");
            Assert.That(ChatTurnLedger.HoldsObserveLock("chat"), Is.False);
            Assert.That(ChatTurnLedger.HoldsObserveLock(""), Is.False);
            Assert.That(ChatTurnLedger.HoldsObserveLock(null), Is.False);
        }

        [Test]
        public void DropsDeferredTurn_OnlyUserCancelledOrEmpty()
        {
            // 미뤄 둔 외부 트리거·하루 첫 인사가 사용자 말에 끊겼으면(cancelled) 뒤늦게 말하지 않는다. 시간 초과·오류로 도중에 끝난 턴은
            // 평소 재생처럼 받은 문장까지 말한다.
            Assert.That(ChatTurnLedger.DropsDeferredTurn("cancelled", 2), Is.True);
            Assert.That(ChatTurnLedger.DropsDeferredTurn("", 0), Is.True, "문장 0건");
            Assert.That(ChatTurnLedger.DropsDeferredTurn("", 3), Is.False);
            Assert.That(ChatTurnLedger.DropsDeferredTurn(null, 1), Is.False);
            Assert.That(ChatTurnLedger.DropsDeferredTurn("timeout", 2), Is.False);
            Assert.That(ChatTurnLedger.DropsDeferredTurn("RuntimeError: x", 1), Is.False);
        }

        [Test]
        public void NotifyAndGreetingTurns_DoNotConsumeChatPending()
        {
            // 서버가 시작한 선톡의 첫 프레임은 내 chat 대기 자격을 소모하지 않는다 — 대기 중이면 승격 자체를 하지 않는다(미루기는 호출자 몫).
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.Judge("N1", 0, "", 1f, "notify"), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.PendingCount, Is.EqualTo(1));
            Assert.That(l.Judge("G1", 0, "", 1f, "greeting", busy: true), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.Resolve("a"), Is.True);
            Assert.That(l.Judge("G1", 0, "", 2f, "greeting"), Is.EqualTo(SegmentVerdict.Promote), "한가하면 바로 말한다");
            Assert.That(l.AcceptsToolSignal(""), Is.False, "선톡 턴은 도구 신호를 받지 않는다");
        }
    }
}
