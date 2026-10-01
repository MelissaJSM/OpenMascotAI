using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>재접속·시작 복원(D27/F6) — 끊기 직전 켜져 있던 기능을 기억했다가 헬스 OK 뒤 무엇을 다시 켤지 정한다.</summary>
    public class FeatureRestoreTrackerTests
    {
        /// <summary>복원을 막는 조건이 하나도 없는 헬스 OK 순간(큰 모델·잠금 없음·전부 꺼져 있음).</summary>
        static FeatureRestoreContext Clean() => new FeatureRestoreContext { ImagesSupported = true, ThinkSupported = true };

        [Test]
        public void NothingRemembered_PlansNothing()
        {
            var t = new FeatureRestoreTracker();
            Assert.IsFalse(t.HasPending);
            Assert.IsFalse(t.Consume(Clean()).Any);
        }

        [Test]
        public void RememberedFeatures_AreRestoredAfterHealthOk()
        {
            var t = new FeatureRestoreTracker();
            t.RememberBeforeOff(micOn: true, realTalkOn: true, thinkOn: true);
            var p = t.Consume(Clean());
            Assert.IsTrue(p.Mic); Assert.IsTrue(p.RealTalk); Assert.IsTrue(p.Think);
        }

        [Test]
        public void RepeatedFailures_DoNotForget()
        {
            // 재접속이 여러 번 실패하면 두 번째부터는 이미 꺼진 상태를 보고 온다 — 앞서 기억한 것을 지우면 안 된다.
            var t = new FeatureRestoreTracker();
            t.RememberBeforeOff(true, false, true);
            t.RememberBeforeOff(false, false, false);
            var p = t.Consume(Clean());
            Assert.IsTrue(p.Mic); Assert.IsFalse(p.RealTalk); Assert.IsTrue(p.Think);
        }

        [Test]
        public void OnlyWhatWasOn_IsRestored()
        {
            var t = new FeatureRestoreTracker();
            t.RememberBeforeOff(micOn: false, realTalkOn: true, thinkOn: false);
            var p = t.Consume(Clean());
            Assert.IsFalse(p.Mic); Assert.IsTrue(p.RealTalk); Assert.IsFalse(p.Think);
        }

        [Test]
        public void MicHeldForWindow_CountsAsOn()
        {
            // 설정·로그·잠금 창 때문에 멈춰 둔 마이크는 사용자가 켜 둔 상태다 — 끊긴 동안 창을 닫으면 게이트의 재개가
            // 서버 없이 실패해 기억이 지워지므로, 끄기 직전 기억에 넣어야 재접속 뒤 되살아난다(검토 사소 2).
            Assert.IsTrue(new FeatureState { MicHeldForWindow = true }.MicOn);
            Assert.IsTrue(new FeatureState { MicRunning = true }.MicOn);
            Assert.IsFalse(new FeatureState().MicOn);
        }

        [Test]
        public void RememberBeforeOff_FromState_IncludesMicHeldForWindow()
        {
            var t = new FeatureRestoreTracker();
            t.RememberBeforeOff(new FeatureState { MicHeldForWindow = true, RealTalkOn = true });
            Assert.IsTrue(t.PendingMic);
            Assert.IsTrue(t.PendingRealTalk);
            Assert.IsFalse(t.PendingThink);
        }

        [Test]
        public void UserToggleWhileDisconnected_CancelsThatFeatureOnly()
        {
            var t = new FeatureRestoreTracker();
            t.RememberBeforeOff(true, true, true);
            t.UserToggled(RestorableFeature.Mic);
            var p = t.Consume(Clean());
            Assert.IsFalse(p.Mic, "끊긴 동안 사용자가 직접 만진 것은 복원하지 않는다");
            Assert.IsTrue(p.RealTalk); Assert.IsTrue(p.Think);
        }

        [Test]
        public void SmallModel_SkipsRealTalk()
        {
            var t = new FeatureRestoreTracker();
            t.RememberBeforeOff(true, true, false);
            var ctx = Clean(); ctx.ImagesSupported = false;
            var p = t.Consume(ctx);
            Assert.IsTrue(p.Mic);
            Assert.IsFalse(p.RealTalk, "소형 모델은 리얼톡을 못 한다");
        }

        [Test]
        public void Locked_SkipsRealTalk_ButMicStillPlanned()
        {
            var t = new FeatureRestoreTracker();
            t.RememberBeforeOff(true, true, false);
            var ctx = Clean(); ctx.Locked = true;
            var p = t.Consume(ctx);
            Assert.IsFalse(p.RealTalk, "잠금 중에는 리얼톡을 켜지 않는다");
            Assert.IsTrue(p.Mic, "마이크는 창 게이트가 잠금 해제 때 켠다 — 계획에는 남긴다");
        }

        [Test]
        public void ThinkUnsupportedModel_SkipsThink()
        {
            var t = new FeatureRestoreTracker();
            t.RememberBeforeOff(false, false, true);
            var ctx = Clean(); ctx.ThinkSupported = false;
            Assert.IsFalse(t.Consume(ctx).Think);
        }

        [Test]
        public void AlreadyOn_IsNotToggledAgain()
        {
            // 토글 API라 이미 켜진 것을 "켜면" 꺼진다.
            var t = new FeatureRestoreTracker();
            t.RememberBeforeOff(true, true, true);
            var ctx = Clean(); ctx.MicOn = true; ctx.RealTalkOn = true; ctx.ThinkOn = true;
            Assert.IsFalse(t.Consume(ctx).Any);
        }

        [Test]
        public void Consume_IsOneShot()
        {
            var t = new FeatureRestoreTracker();
            t.RememberBeforeOff(true, true, true);
            var ctx = Clean(); ctx.Locked = true;
            t.Consume(ctx);
            Assert.IsFalse(t.HasPending, "막혀서 못 켠 것도 버린다 — 다음 헬스 OK에서 뜻밖에 켜지지 않게");
            Assert.IsFalse(t.Consume(Clean()).Any);
        }

        [Test]
        public void Seed_IsBootRestore_MicAndRealTalkOnly()
        {
            // "시작할 때 마지막 상태로 켜기" — 저장된 마지막 상태로 채운다. 생각 모드는 대상이 아니다.
            var t = new FeatureRestoreTracker();
            t.Seed(micOn: true, realTalkOn: true);
            var p = t.Consume(Clean());
            Assert.IsTrue(p.Mic); Assert.IsTrue(p.RealTalk); Assert.IsFalse(p.Think);
        }

        // ── 마이크 복원 재시도(서버 ASR 준비 전이면 몇 초 간격으로) ──────────────────

        [Test]
        public void NextMicStep_ReadyStartsNow()
            => Assert.AreEqual(MicRestoreStep.StartNow, FeatureRestoreTracker.NextMicStep(0, asrReady: true, stillWanted: true));

        [Test]
        public void NextMicStep_NotReady_RetriesUntilLimit_ThenGivesUpWithNotice()
        {
            for (int done = 0; done < FeatureRestoreTracker.MicRetryAttempts; done++)
                Assert.AreEqual(MicRestoreStep.RetryLater, FeatureRestoreTracker.NextMicStep(done, false, true), "시도 " + done);
            Assert.AreEqual(MicRestoreStep.GiveUpWithNotice,
                FeatureRestoreTracker.NextMicStep(FeatureRestoreTracker.MicRetryAttempts, false, true));
        }

        [Test]
        public void NextMicStep_NoLongerWanted_Abandons()
        {
            // 사용자가 그 사이 마이크를 만졌거나 이미 켜졌거나 다시 끊겼다 — 조용히 그만둔다.
            Assert.AreEqual(MicRestoreStep.Abandon, FeatureRestoreTracker.NextMicStep(0, true, stillWanted: false));
            Assert.AreEqual(MicRestoreStep.Abandon, FeatureRestoreTracker.NextMicStep(99, false, stillWanted: false));
        }

        [Test]
        public void MicRetry_SpansAboutAMinute()
        {
            float total = FeatureRestoreTracker.MicRetryAttempts * FeatureRestoreTracker.MicRetryIntervalSec;
            Assert.That(total, Is.InRange(30f, 120f), "서버 ASR 워밍업을 기다리되 끝없이 기다리지 않는다");
        }
    }
}
