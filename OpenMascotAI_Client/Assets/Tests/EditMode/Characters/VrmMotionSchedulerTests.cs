using NUnit.Framework;
using OpenMascotAI.Characters.Vrm.Motion;

namespace OpenMascotAI.Characters.Tests
{
    sealed class FakeClip : IVrmMotionClip
    {
        public string Name { get; set; } = "c";
        public float Length { get; set; } = 2f;
        public float FadeInTime { get; set; } = 0.5f;
        public float FadeOutTime { get; set; } = 0.5f;
    }

    public class VrmMotionSchedulerTests
    {
        static readonly float Eps = 1e-4f;

        [Test]
        public void Play_RefusesLowerOrEqualPriority_ForceAlwaysWins()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Name = "a" }; var b = new FakeClip { Name = "b" };
            Assert.IsTrue(s.Play(a, VrmMotionPriority.Idle, false, 1f, 0f));
            Assert.IsFalse(s.Play(b, VrmMotionPriority.Idle, false, 1f, 0.1f));    // 같은 우선순위 거부
            Assert.IsTrue(s.Play(b, VrmMotionPriority.Normal, false, 1f, 0.1f));
            Assert.IsFalse(s.Play(a, VrmMotionPriority.Idle, false, 1f, 0.2f));
            Assert.IsTrue(s.Play(a, VrmMotionPriority.Force, false, 1f, 0.2f));    // Force는 항상
            Assert.AreEqual(3, s.Queue.Count);
        }

        [Test]
        public void IsQueued_TrueWhilePlayingOrFadingOut_FalseAfterStop()
        {
            // P30: 증분 재빌드로 폴더 클립을 뺄 때, 그 클립이 큐에 있으면(재생·크로스페이드 중) 정지해야 한다.
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Name = "a" }; var b = new FakeClip { Name = "b" };
            Assert.IsFalse(s.IsQueued(a));
            s.Play(a, VrmMotionPriority.Idle, false, 1f, 0f);
            Assert.IsTrue(s.IsQueued(a));
            s.Play(b, VrmMotionPriority.Force, false, 1f, 0.1f);
            Assert.IsTrue(s.IsQueued(a), "밀려나 페이드아웃 중인 클립도 큐에 남아 있다");
            Assert.IsTrue(s.IsQueued(b));
            Assert.IsFalse(s.IsQueued(null));
            s.StopAll();
            Assert.IsFalse(s.IsQueued(a));
            Assert.IsFalse(s.IsQueued(b));
        }

        [Test]
        public void SingleMotion_LayerWeightOne_TimeAdvances_NoFadeInBlend()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Length = 2f };
            s.Play(a, VrmMotionPriority.Idle, false, 1f, 10f);
            var layers = s.Update(10.25f);                 // 페이드인 구간이어도 단일 모션은 가중치 1(원값) — Live2D MotionPlayer 규약
            Assert.AreEqual(1, layers.Count);
            Assert.AreSame(a, layers[0].Clip); Assert.AreEqual(0.25f, layers[0].Time, Eps); Assert.AreEqual(1f, layers[0].Weight, Eps);
        }

        [Test]
        public void NonLoop_FadesToRestThenRemoved_FiresEndedOnce_ResetsPriority()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Length = 1f, FadeOutTime = 0.5f };
            int ended = 0; s.MotionEnded += _ => ended++;
            s.Play(a, VrmMotionPriority.Normal, false, 1f, 0f);
            var mid = s.Update(0.75f);                     // 마지막 FadeOut 구간: 단일 모션도 안식 자세로 페이드아웃
            Assert.AreEqual(1, mid.Count);
            Assert.AreEqual(0.75f, mid[0].Time, Eps); Assert.AreEqual(0.5f, mid[0].Weight, 1e-3f);   // sine((1-0.75)/0.5)=0.5
            Assert.AreEqual(0, ended); Assert.IsTrue(s.IsPlaying);
            var l = s.Update(1.5f);                        // EndTime 통과 → 큐에서 제거(레이어 0개 = 안식 자세), 이벤트 1회, 우선순위 리셋
            Assert.AreEqual(0, l.Count);
            Assert.AreEqual(1, ended); Assert.AreEqual(0, s.CurrentPriority);
            Assert.IsFalse(s.IsPlaying);
            s.Update(2f); Assert.AreEqual(1, ended);       // 1회만
        }

        [Test]
        public void Loop_WrapsTime_AndSpeedScales()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Length = 2f };
            s.Play(a, VrmMotionPriority.Idle, true, 2f, 0f);
            Assert.AreEqual(1f, s.Update(2.5f)[0].Time, Eps);   // 2.5s × 2 = 5 → mod 2 = 1
            Assert.IsTrue(s.IsPlaying);
        }

        [Test]
        public void Interrupt_BlendsPreviousOutAndNewIn_WithEasingSine_ThenPreviousRemoved()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Name = "a", Length = 5f, FadeOutTime = 1f };
            var b = new FakeClip { Name = "b", Length = 5f, FadeInTime = 1f };
            s.Play(a, VrmMotionPriority.Idle, false, 1f, 0f);
            s.Play(b, VrmMotionPriority.Normal, false, 1f, 2f);      // a는 2+1=3s에 끝나도록 당겨짐
            var l = s.Update(2.5f);                                   // b 페이드인 절반
            Assert.AreEqual(2, l.Count);
            Assert.AreSame(a, l[0].Clip); Assert.AreEqual(0.5f, l[0].Weight, 1e-3f);   // a: fadeIn 1(오래됨) × fadeOut sine((3-2.5)/1)=0.5
            Assert.AreSame(b, l[1].Clip); Assert.AreEqual(0.5f, l[1].Weight, 1e-3f);   // b: sine(0.5/1)=0.5
            Assert.AreEqual(2.5f, l[0].Time, Eps); Assert.AreEqual(0.5f, l[1].Time, Eps);
            var after = s.Update(3.5f);                               // 페이드인 끝 → 이전 제거, b만 가중치 1
            Assert.AreEqual(1, after.Count); Assert.AreSame(b, after[0].Clip); Assert.AreEqual(1f, after[0].Weight, Eps);
        }

        [Test]
        public void Interrupt_LoopingPrevious_ShortensEndTime_AndWrapsStart()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Length = 1f, FadeOutTime = 0.5f };
            var b = new FakeClip { FadeInTime = 0.5f };
            s.Play(a, VrmMotionPriority.Idle, true, 1f, 0f);
            s.Play(b, VrmMotionPriority.Normal, false, 1f, 3.3f);
            var q = s.Queue;
            Assert.AreEqual(3.8f, q[0].EndTime, Eps);
            Assert.AreEqual(3f, q[0].StartTime, Eps);      // 현재 주기까지 당김
        }

        [Test]
        public void PlayDuringFadeOut_KeepsPreviousTail_NoPop()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Name = "a", Length = 1f, FadeOutTime = 0.5f };
            var b = new FakeClip { Name = "b", Length = 2f, FadeInTime = 0.5f };
            s.Play(a, VrmMotionPriority.Normal, false, 1f, 0f);
            var single = s.Update(0.75f);                             // a 페이드아웃 중(가중치 0.5)
            Assert.AreEqual(1, single.Count); Assert.AreEqual(0.5f, single[0].Weight, 1e-3f);
            Assert.IsFalse(s.Play(b, VrmMotionPriority.Idle, false, 1f, 0.75f));   // a가 아직 큐에 있어 Normal 우선순위 유지 → Idle 거부
            Assert.IsTrue(s.Play(b, VrmMotionPriority.Force, false, 1f, 0.75f));   // Force로 시작; a.EndTime은 0.75+0.5=1.25 > 1.0이라 안 당겨짐(1.0 유지)
            var l = s.Update(0.9f);                                   // b 페이드인 중 → 2 레이어, a 꼬리는 그대로 이어져 팝 없음
            Assert.AreEqual(2, l.Count);
            Assert.AreSame(a, l[0].Clip); Assert.AreEqual(0.9f, l[0].Time, Eps);
            Assert.AreEqual(VrmMotionScheduler.EasingSine((1f - 0.9f) / 0.5f), l[0].Weight, 1e-3f);    // ≈0.0955
            Assert.AreSame(b, l[1].Clip); Assert.AreEqual(0.15f, l[1].Time, Eps);
            Assert.AreEqual(VrmMotionScheduler.EasingSine((0.9f - 0.75f) / 0.5f), l[1].Weight, 1e-3f); // ≈0.206
        }

        [Test]
        public void StopAll_ClearsQueue_AndPriority()
        {
            var s = new VrmMotionScheduler();
            s.Play(new FakeClip(), VrmMotionPriority.Force, true, 1f, 0f);
            s.StopAll();
            Assert.AreEqual(0, s.Queue.Count); Assert.AreEqual(0, s.CurrentPriority); Assert.IsFalse(s.IsPlaying);
            Assert.AreEqual(0, s.Update(1f).Count);
        }

        [Test]
        public void EasingSine_MatchesCubism()
        {
            Assert.AreEqual(0f, VrmMotionScheduler.EasingSine(-1f), Eps);
            Assert.AreEqual(0.5f, VrmMotionScheduler.EasingSine(0.5f), Eps);
            Assert.AreEqual(1f, VrmMotionScheduler.EasingSine(2f), Eps);
        }

        // ── 반복감 완화: 진폭 변주(Task 12) ─────────────────────────────
        // 레이어 가중치를 낮추면 VrmDriver가 안식 자세 쪽으로 slerp 해 모션이 "작게" 재생된다.

        [Test]
        public void Amplitude_ScalesLayerWeight_OnLoopingClip()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Length = 2f };
            s.Play(a, VrmMotionPriority.Idle, true, 1f, 0f, 0.5f);
            Assert.AreEqual(0.5f, s.Update(0.25f)[0].Weight, Eps);
        }

        [Test]
        public void Amplitude_DefaultsToFullWeight()
        {
            var s = new VrmMotionScheduler();
            s.Play(new FakeClip { Length = 2f }, VrmMotionPriority.Idle, true, 1f, 0f);
            Assert.AreEqual(1f, s.Update(0.25f)[0].Weight, Eps);
            Assert.AreEqual(1f, s.Queue[0].Amplitude, Eps);
        }

        [Test]
        public void Amplitude_ClampsToZeroOne()
        {
            var s = new VrmMotionScheduler();
            s.Play(new FakeClip { Length = 2f }, VrmMotionPriority.Idle, true, 1f, 0f, 2.5f);
            Assert.AreEqual(1f, s.Queue[0].Amplitude, Eps);
            Assert.AreEqual(1f, s.Update(0.25f)[0].Weight, Eps);
            s.StopAll();
            s.Play(new FakeClip { Length = 2f }, VrmMotionPriority.Idle, true, 1f, 0f, -3f);
            Assert.AreEqual(0f, s.Queue[0].Amplitude, Eps);
        }

        [Test]
        public void Amplitude_AppliesOnTheBlendingPathToo()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Name = "a", Length = 5f, FadeOutTime = 1f };
            var b = new FakeClip { Name = "b", Length = 5f, FadeInTime = 1f };
            s.Play(a, VrmMotionPriority.Idle, false, 1f, 0f, 0.5f);
            s.Play(b, VrmMotionPriority.Normal, false, 1f, 2f, 0.5f);   // a는 3s에 끝나도록 당겨짐
            var l = s.Update(2.5f);                                     // 두 레이어 모두 페이드 0.5 × 진폭 0.5
            Assert.AreEqual(2, l.Count);
            Assert.AreEqual(0.25f, l[0].Weight, 1e-3f);
            Assert.AreEqual(0.25f, l[1].Weight, 1e-3f);
        }

        // ── 좌우 반전(Task 13) ─────────────────────────────────────────

        [Test]
        public void Mirror_DefaultsFalse_AndFlowsThroughBothLayerPaths()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Name = "a", Length = 5f, FadeOutTime = 1f };
            var b = new FakeClip { Name = "b", Length = 5f, FadeInTime = 1f };
            s.Play(a, VrmMotionPriority.Idle, false, 1f, 0f);
            Assert.IsFalse(s.Queue[0].Mirror);
            Assert.IsFalse(s.Update(0.5f)[0].Mirror, "단일 레이어 경로");
            s.Play(b, VrmMotionPriority.Force, false, 1f, 2f, 1f, true);
            Assert.IsTrue(s.Queue[1].Mirror);
            var l = s.Update(2.5f);                                     // 블렌딩 경로
            Assert.AreEqual(2, l.Count);
            Assert.IsFalse(l[0].Mirror);
            Assert.IsTrue(l[1].Mirror);
            var after = s.Update(3.5f);                                 // 단일 레이어 경로
            Assert.AreEqual(1, after.Count);
            Assert.IsTrue(after[0].Mirror);
        }
    }
}
