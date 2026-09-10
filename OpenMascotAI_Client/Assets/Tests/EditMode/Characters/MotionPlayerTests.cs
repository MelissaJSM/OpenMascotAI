using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Characters.Motion;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class MotionPlayerTests
    {
        sealed class FakeTarget : IMotionTarget
        {
            public readonly Dictionary<string, float> Params = new Dictionary<string, float>();
            public readonly Dictionary<string, float> Parts = new Dictionary<string, float>();
            public float ModelOpacity { get; set; } = 1f;
            public bool TryGetParameter(string id, out float v) => Params.TryGetValue(id, out v);
            public void SetParameter(string id, float v) => Params[id] = v;
            public bool TryGetPartOpacity(string id, out float v) => Parts.TryGetValue(id, out v);
            public void SetPartOpacity(string id, float v) => Parts[id] = v;
        }

        /// <summary>파라미터 1개(선형 0→1, 길이 2s)·파츠 1개(상수 c)·모델 불투명도(상수 c) 클립.</summary>
        static MotionClipData Clip(string name, float length, float constant, bool loop = false, float fadeIn = 1f, float fadeOut = 1f, float paramFadeIn = -1f, float paramFadeOut = -1f, float partFadeOut = -1f)
        {
            return new MotionClipData
            {
                Name = name, Length = length, Loop = loop, FadeInTime = fadeIn, FadeOutTime = fadeOut,
                Ids = new[] { "P", "PartA", "Opacity" },
                Kinds = new[] { MotionCurveKind.Parameter, MotionCurveKind.PartOpacity, MotionCurveKind.ModelOpacity },
                Curves = new[] { AnimationCurve.Linear(0f, 0f, length, 1f), AnimationCurve.Constant(0f, length, constant), AnimationCurve.Constant(0f, length, constant) },
                FadeIns = new[] { paramFadeIn, -1f, -1f },
                FadeOuts = new[] { paramFadeOut, partFadeOut, -1f },
            };
        }

        static FakeTarget Target() { var t = new FakeTarget(); t.Params["P"] = 0f; t.Parts["PartA"] = 0f; return t; }

        [Test]
        public void Play_RefusesLowerOrEqualPriority_ForceAlwaysWins()
        {
            var p = new MotionPlayer();
            Assert.IsTrue(p.Play(Clip("a", 2f, 0f), MotionPriority.Normal, false, 1f, 0f));
            Assert.IsFalse(p.Play(Clip("b", 2f, 0f), MotionPriority.Idle, false, 1f, 0.1f));
            Assert.IsFalse(p.Play(Clip("c", 2f, 0f), MotionPriority.Normal, false, 1f, 0.1f));
            Assert.IsTrue(p.Play(Clip("d", 2f, 0f), MotionPriority.Force, false, 1f, 0.1f));
            Assert.AreEqual((int)MotionPriority.Force, p.CurrentPriority);
            Assert.IsFalse(p.Play(null, MotionPriority.Force, false, 1f, 0.2f));
        }

        [Test]
        public void SingleMotion_WritesRawCurveValue_NoFadeIn()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0.7f), MotionPriority.Force, false, 1f, 10f);
            p.Update(10.5f, t);
            Assert.AreEqual(0.25f, t.Params["P"], 1e-4f);        // 선형 0→1 @0.5/2 — 페이드인 없이 원값
            Assert.AreEqual(0.7f, t.Parts["PartA"], 1e-4f);
            Assert.AreEqual(0.7f, t.ModelOpacity, 1e-4f);
        }

        [Test]
        public void NonLoop_HoldsLastFrame_FiresEndedOnce_ResetsPriority()
        {
            var p = new MotionPlayer(); var t = Target(); int ended = 0; p.MotionEnded += _ => ended++;
            p.Play(Clip("a", 2f, 0f), MotionPriority.Force, false, 1f, 0f);
            p.Update(3f, t); p.Update(4f, t);
            Assert.AreEqual(1f, t.Params["P"], 1e-4f);            // 마지막 프레임 유지
            Assert.AreEqual(1, ended);
            Assert.AreEqual(0, p.CurrentPriority);
            Assert.IsTrue(p.Play(Clip("b", 2f, 0f), MotionPriority.Idle, false, 1f, 4f));   // 종료 후엔 Idle도 수락
        }

        [Test]
        public void Loop_WrapsCurveTime()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0f, loop: true), MotionPriority.Force, true, 1f, 0f);
            p.Update(2.5f, t);
            Assert.AreEqual(0.25f, t.Params["P"], 1e-4f);
            p.Update(100f, t);
            Assert.AreEqual((int)MotionPriority.Force, p.CurrentPriority);   // 루프는 끝나지 않는다 → priority 유지
        }

        [Test]
        public void Speed_ScalesCurveTime_AndEndTime()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0f), MotionPriority.Force, false, 2f, 0f);
            p.Update(0.5f, t);
            Assert.AreEqual(0.5f, t.Params["P"], 1e-4f);          // t = 0.5×2 = 1.0 → 0.5
            Assert.AreEqual(1f, p.Queue[0].EndTime, 1e-4f);      // 2/2
        }

        [Test]
        public void Interrupt_BlendsPreviousOutAndNewIn_WithEasingSine()
        {
            var p = new MotionPlayer(); var t = Target();
            var a = Clip("a", 2f, 0f); var b = Clip("b", 2f, 1f);
            // A: 파츠 상수 0, B: 파츠 상수 1. t=0 A 시작, t=1 B 시작 → A.EndTime = min(2, 1+1) = 2
            p.Play(a, MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);
            p.Play(b, MotionPriority.Force, false, 1f, 1f);
            Assert.AreEqual(2f, p.Queue[0].EndTime, 1e-4f);
            p.Update(1.5f, t);
            // A: fadeIn=sine(1.5/1→clamp1)=1, fadeOut=sine((2-1.5)/1)=0.5 → wA=0.5 → part = 0 + (0-0)*0.5 = 0
            // B: fadeIn=sine(0.5)=0.5, fadeOut=sine((3-1.5)/1→1)=1 → wB=0.5 → part = 0 + (1-0)*0.5 = 0.5
            Assert.AreEqual(0.5f, t.Parts["PartA"], 1e-4f);
            Assert.AreEqual(2, p.Queue.Count);
        }

        [Test]
        public void AfterFadeIn_PreviousRemoved_AndRawWritesResume()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0f), MotionPriority.Force, false, 1f, 0f);
            p.Play(Clip("b", 2f, 1f), MotionPriority.Force, false, 1f, 1f);
            p.Update(2.5f, t);   // B elapsed 1.5 > FadeIn 1 → 비페이드; A.EndTime 2 < 2.5 → 제거
            Assert.AreEqual(1, p.Queue.Count);
            Assert.AreEqual("b", p.Queue[0].Clip.Name);
            Assert.AreEqual(1f, t.Parts["PartA"], 1e-4f);
        }

        [Test]
        public void PerCurveFadeIn_KeepsFadingLonger_AndUsesOwnWeight()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0f), MotionPriority.Force, false, 1f, 0f);
            p.Play(Clip("b", 4f, 1f, fadeIn: 0.5f, paramFadeIn: 2f), MotionPriority.Force, false, 1f, 1f);
            // t=2.0: B elapsed 1.0 > FadeIn 0.5 이지만 파라미터 P의 fadeIn 2s 조건(elapsed<=2)으로 여전히 페이드 상태
            p.Update(2f, t);
            Assert.AreEqual(2, p.Queue.Count);
            // P(선형): A(끝값 1, elapsed 2 → curve 1, wA: fadeIn 1 × fadeOut sine((2-2)/1)=0 → 0) → P stays 0
            //          B: 커브별 fadeIn: sine(1.0/2)=0.5, fadeOut 없음(-1→모션 fadeOut 가중치=sine((5-2)/1→1)=1) → 0 + (0.25-0)*0.5 = 0.125
            Assert.AreEqual(0.125f, t.Params["P"], 1e-4f);
        }

        [Test]
        public void StopAll_ClearsQueue_AndPriority()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0.3f), MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);
            p.StopAll();
            Assert.AreEqual(0, p.Queue.Count);
            Assert.AreEqual(0, p.CurrentPriority);
            p.Update(1f, t);
            Assert.AreEqual(0.3f, t.Parts["PartA"], 1e-4f);      // 아무도 쓰지 않음 → 값 유지
        }

        // ── FadeOutAll: 정지 시 클립 끝값으로 페이드 복귀(2026-09-10 "설정창 열면 표정이 굳음" 결함) ──

        [Test]
        public void FadeOutAll_BlendsCurrentValues_ToClipEndValues_OverFadeOutTime()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0.3f), MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);
            Assert.AreEqual(0.25f, t.Params["P"], 1e-4f);
            p.FadeOutAll(0.5f);
            Assert.AreEqual(0, p.Queue.Count);
            Assert.AreEqual(0, p.CurrentPriority);
            // 첫 Update에서 현재값(0.25)을 시작값으로 잡고 끝값(1)까지 FadeOut 1s 동안 EasingSine으로 간다
            p.Update(1.0f, t);
            Assert.AreEqual(0.25f + (1f - 0.25f) * 0.5f, t.Params["P"], 1e-4f);   // sine(0.5) = 0.5
            Assert.AreEqual(0.3f, t.Parts["PartA"], 1e-4f);                        // 상수 커브 → 끝값 = 현재값
            p.Update(1.5f, t);
            Assert.AreEqual(1f, t.Params["P"], 1e-4f);
            // 복귀가 끝나면 더는 쓰지 않는다 — 외부에서 바꾼 값이 유지된다
            t.Params["P"] = 0.42f;
            p.Update(2f, t);
            Assert.AreEqual(0.42f, t.Params["P"], 1e-4f);
        }

        [Test]
        public void FadeOutAll_ZeroFadeOut_WritesEndValuesOnNextUpdate()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0.3f, fadeOut: 0f), MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);
            p.FadeOutAll(0.5f);
            p.Update(0.51f, t);
            Assert.AreEqual(1f, t.Params["P"], 1e-4f);
        }

        [Test]
        public void FadeOutAll_ThenPlay_CancelsReturn_NewClipWritesRaw()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0.3f), MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);
            p.FadeOutAll(0.5f);
            p.Update(0.75f, t);                                   // 복귀 도중
            Assert.IsTrue(p.Play(Clip("b", 2f, 0.9f), MotionPriority.Idle, false, 1f, 0.75f));   // 정지 뒤엔 Idle도 수락
            p.Update(1.25f, t);
            Assert.AreEqual(0.25f, t.Params["P"], 1e-4f);         // b 단독 → 원값(0.5/2)
            Assert.AreEqual(0.9f, t.Parts["PartA"], 1e-4f);
        }

        [Test]
        public void FadeOutAll_DuringInterruptBlend_LatestClipEndWinsForSharedIds()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0f), MotionPriority.Force, false, 1f, 0f);
            p.Play(Clip("b", 2f, 1f), MotionPriority.Force, false, 1f, 1f);
            p.Update(1.5f, t);                                    // 블렌딩 중(PartA 0.5)
            p.FadeOutAll(1.5f);
            p.Update(3f, t);                                      // FadeOut 1s 경과 → 끝값
            Assert.AreEqual(1f, t.Parts["PartA"], 1e-4f);         // b(최신)의 끝값 1
            Assert.AreEqual(1f, t.ModelOpacity, 1e-4f);
        }

        [Test]
        public void FadeOutAll_WhenNothingPlaying_IsNoOp()
        {
            var p = new MotionPlayer(); var t = Target();
            t.Params["P"] = 0.7f;
            p.FadeOutAll(0f);
            p.Update(1f, t);
            Assert.AreEqual(0.7f, t.Params["P"], 1e-4f);
        }

        [Test]
        public void FadeOutAll_UnknownIds_AreSkipped()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();   // "P"/"PartA" 없음
            p.Play(Clip("a", 2f, 0.3f), MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);
            p.FadeOutAll(0.5f);
            p.Update(2f, t);
            Assert.IsFalse(t.Params.ContainsKey("P"));
            Assert.AreEqual(0.3f, t.ModelOpacity, 1e-4f);
        }

        [Test]
        public void UnknownIds_AreSkipped()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();  // "P"/"PartA" 없음
            p.Play(Clip("a", 2f, 0.3f), MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);
            Assert.IsFalse(t.Params.ContainsKey("P"));
            Assert.AreEqual(0.3f, t.ModelOpacity, 1e-4f);
        }

        [Test]
        public void Interrupt_LoopingPrevious_ShortensEndTime_AndWrapsStart()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0f, loop: true), MotionPriority.Force, true, 1f, 0f);
            p.Play(Clip("b", 2f, 1f), MotionPriority.Force, false, 1f, 5f);
            Assert.AreEqual(6f, p.Queue[0].EndTime, 1e-4f);     // 무한(-1) → now + FadeOut 1
            Assert.AreEqual(4f, p.Queue[0].StartTime, 1e-4f);   // 주기 2s 보폭으로 현재 주기(4~6)까지 당김
        }

        [Test]
        public void LoopEntry_WithPerCurveFadeOut_ContributesDuringBlend()
        {
            // 루프 항목은 EndTime<0이라 커브별 페이드아웃에 넘길 endTime이 음수가 된다(EasingSine → 0).
            // SDK는 매 프레임 EndTime을 다시 찍어 사실상 가중치 1을 주므로 여기서도 float.MaxValue를 넘긴다.
            // 선점당한 루프 항목은 EndTime이 유한해지므로, 이 결함이 드러나는 건 "새로 시작한 루프 모션"이다.
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0f), MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);                                   // PartA = 0(A의 상수)
            p.Play(Clip("b", 2f, 1f, loop: true, partFadeOut: 1f), MotionPriority.Force, true, 1f, 1f);
            p.Update(1.5f, t);
            // A: fadeIn 1 × fadeOut sine(0.5)=0.5 → 0 + (0-0)*0.5 = 0
            // B(루프): fin = 모션 fadeIn sine(0.5)=0.5, fout = sine(MaxValue)→1 → 0 + (1-0)*0.5 = 0.5
            //          수리 전에는 fout = sine(-1.5)=0 → 0이 되어 새 루프 모션이 전혀 보이지 않았다.
            Assert.AreEqual(0.5f, t.Parts["PartA"], 1e-4f);
        }

        [Test]
        public void UnknownIds_AreSkipped_InBlendedPath()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();   // "P"/"PartA" 없음
            p.Play(Clip("a", 2f, 0f), MotionPriority.Force, false, 1f, 0f);
            p.Play(Clip("b", 2f, 1f), MotionPriority.Force, false, 1f, 1f);
            p.Update(1.5f, t);                                      // 블렌딩 경로
            Assert.IsFalse(t.Params.ContainsKey("P"));
            Assert.IsFalse(t.Parts.ContainsKey("PartA"));
            // 모델 불투명도는 항상 읽힌다: 1 + (0-1)*0.5 = 0.5 → 0.5 + (1-0.5)*0.5 = 0.75
            Assert.AreEqual(0.75f, t.ModelOpacity, 1e-4f);
        }

        [Test]
        public void Evaluate_PerCurveFadeOutBranch()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 4f, 1f, partFadeOut: 2f), MotionPriority.Force, false, 1f, 0f);
            p.Play(Clip("b", 2f, 0f), MotionPriority.Force, false, 1f, 1f);
            Assert.AreEqual(2f, p.Queue[0].EndTime, 1e-4f);   // min(4, 1 + FadeOut 1)
            p.Update(1.5f, t);
            // A: endTime = 2 - 1.5 = 0.5 → fout = sine(0.5/2) = sine(0.25) = 0.146447, fin = 모션 fadeIn sine(1.5)→1
            //    → PartA = 0 + (1-0)*0.146447 = 0.146447
            // B: 커브별 페이드 없음 → w = sine(0.5)×sine((3-1.5)/1→1) = 0.5
            //    → 0.146447 + (0 - 0.146447)*0.5 = 0.073223
            Assert.AreEqual(0.073223f, t.Parts["PartA"], 1e-3f);
        }
    }
}
