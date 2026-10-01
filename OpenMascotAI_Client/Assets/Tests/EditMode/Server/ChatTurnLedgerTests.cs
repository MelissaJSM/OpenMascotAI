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
        public void IsBackground_ClassifiesSource()
        {
            Assert.That(ChatTurnLedger.IsBackground(null), Is.False);
            Assert.That(ChatTurnLedger.IsBackground(""), Is.False);
            Assert.That(ChatTurnLedger.IsBackground("chat"), Is.False);
            Assert.That(ChatTurnLedger.IsBackground("observe"), Is.True);
            Assert.That(ChatTurnLedger.IsBackground("notification"), Is.True);
        }
    }
}
