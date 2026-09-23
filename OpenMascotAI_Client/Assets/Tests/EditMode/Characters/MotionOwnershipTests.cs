using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Characters.Motion;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>
    /// 모션이 키한 물리 출력 소유권(스펙 2026-09-24)의 순수 부분 — MotionClipData.IsKeyed 판정과 MotionPlayer의 소유 강도 신호(CollectOwners).
    /// 실제 모델·물리와 붙인 검증은 MotionPhysicsOwnershipTests.
    /// </summary>
    public class MotionOwnershipTests
    {
        sealed class FakeTarget : IMotionTarget
        {
            public readonly Dictionary<string, float> Params = new Dictionary<string, float> { { "P", 0f } };
            public float ModelOpacity { get; set; } = 1f;
            public bool TryGetParameter(string id, out float v) => Params.TryGetValue(id, out v);
            public void SetParameter(string id, float v) => Params[id] = v;
            public bool TryGetPartOpacity(string id, out float v) { v = 0f; return false; }
            public void SetPartOpacity(string id, float v) { }
        }

        static MotionClipData Clip(string name, float length, bool loop = false, float fadeIn = 1f, float fadeOut = 1f)
            => new MotionClipData
            {
                Name = name, Length = length, Loop = loop, FadeInTime = fadeIn, FadeOutTime = fadeOut,
                Ids = new[] { "P" }, Kinds = new[] { MotionCurveKind.Parameter },
                Curves = new[] { AnimationCurve.Linear(0f, 0f, length, 1f) }, FadeIns = new[] { -1f }, FadeOuts = new[] { -1f },
            };

        static List<MotionOwner> Owners(MotionPlayer p) { var l = new List<MotionOwner>(); p.CollectOwners(l); return l; }
        static float OwnerWeight(MotionPlayer p, string clipName)
        {
            foreach (var o in Owners(p)) if (o.Clip.Name == clipName) return o.Weight;
            return 0f;
        }

        // ── IsKeyed ──────────────────────────────────────────────────────

        static MotionClipData Single(AnimationCurve curve, MotionCurveKind kind = MotionCurveKind.Parameter)
            => new MotionClipData { Ids = new[] { "X" }, Kinds = new[] { kind }, Curves = new[] { curve }, FadeIns = new[] { -1f }, FadeOuts = new[] { -1f }, Length = 2f };

        [Test]
        public void IsKeyed_ConstantAtDefault_IsFalse()
        {
            // Animator 내보내기는 모든 파라미터에 상수 커브를 넣는다 — 기본값 그대로면 "키한 것"이 아니다.
            var c = Single(AnimationCurve.Constant(0f, 2f, 0f));
            Assert.IsFalse(c.IsKeyed(0, 0f));
        }

        [Test]
        public void IsKeyed_ConstantOffDefault_IsTrue()
        {
            // 팔을 든 채 유지하는 클립: 상수 10, 기본값 0 → 키한 것.
            var c = Single(AnimationCurve.Constant(0f, 2f, 10f));
            Assert.IsTrue(c.IsKeyed(0, 0f));
            Assert.IsFalse(c.IsKeyed(0, 10f), "기본값이 10인 파라미터에 상수 10은 키한 것이 아니다");
        }

        [Test]
        public void IsKeyed_VaryingCurve_IsTrue()
        {
            Assert.IsTrue(Single(AnimationCurve.Linear(0f, 0f, 2f, 1f)).IsKeyed(0, 0f));
        }

        [Test]
        public void IsKeyed_FlatKeysWithTangents_IsTrue()
        {
            // 같은 끝값 사이가 베지어로 불룩한 세그먼트 — 키 값은 같아도 접선이 있다.
            var curve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 3f), new Keyframe(2f, 0f, -3f, 0f));
            Assert.IsTrue(Single(curve).IsKeyed(0, 0f));
        }

        [Test]
        public void IsKeyed_SteppedConstant_IsFalse()
        {
            // SDK의 스텝 세그먼트 변환은 접선을 +∞로 둔다 — 값이 전부 같으면 움직이는 게 아니다(리뷰 2026-09-24 M-5).
            var curve = new AnimationCurve(new Keyframe(0f, 0f, float.PositiveInfinity, float.PositiveInfinity), new Keyframe(2f, 0f, float.PositiveInfinity, 0f));
            Assert.IsFalse(Single(curve).IsKeyed(0, 0f));
            var stepped = new AnimationCurve(new Keyframe(0f, 0f, float.PositiveInfinity, float.PositiveInfinity), new Keyframe(2f, 1f, float.PositiveInfinity, 0f));
            Assert.IsTrue(Single(stepped).IsKeyed(0, 0f), "값이 다르면 스텝이라도 키한 것");
        }

        [Test]
        public void IsKeyed_IgnoredOrOutOfRange_IsFalse()
        {
            var c = Single(AnimationCurve.Linear(0f, 0f, 2f, 1f), MotionCurveKind.Ignored);
            Assert.IsFalse(c.IsKeyed(0, 0f));
            Assert.IsFalse(c.IsKeyed(-1, 0f));
            Assert.IsFalse(c.IsKeyed(5, 0f));
        }

        [Test]
        public void IndexOfParameter_FindsParameterCurvesOnly()
        {
            var c = new MotionClipData
            {
                Ids = new[] { "PartA", "ParamAngleX", "Opacity", "ParamAngleX" },
                Kinds = new[] { MotionCurveKind.PartOpacity, MotionCurveKind.Parameter, MotionCurveKind.ModelOpacity, MotionCurveKind.Parameter },
                Curves = new[] { AnimationCurve.Constant(0f, 1f, 1f), AnimationCurve.Constant(0f, 1f, 1f), AnimationCurve.Constant(0f, 1f, 1f), AnimationCurve.Constant(0f, 1f, 1f) },
                FadeIns = new[] { -1f, -1f, -1f, -1f }, FadeOuts = new[] { -1f, -1f, -1f, -1f }, Length = 1f,
            };
            Assert.AreEqual(1, c.IndexOfParameter("ParamAngleX"), "중복 id는 첫 것");
            Assert.AreEqual(-1, c.IndexOfParameter("PartA"), "파츠 커브는 대상이 아니다");
            Assert.AreEqual(-1, c.IndexOfParameter("Opacity"));
            Assert.AreEqual(-1, c.IndexOfParameter("nope"));
            Assert.AreEqual(-1, c.IndexOfParameter(null));
        }

        [Test]
        public void FromMotion3Json_ConstantCurveNotKeyed_VaryingCurveKeyed()
        {
            const string json = @"{
  ""Version"": 3,
  ""Meta"": { ""Duration"": 2.0, ""Fps"": 30.0, ""Loop"": true, ""AreBeziersRestricted"": true, ""CurveCount"": 2, ""TotalSegmentCount"": 2, ""TotalPointCount"": 4, ""UserDataCount"": 0, ""TotalUserDataSize"": 0 },
  ""Curves"": [
    { ""Target"": ""Parameter"", ""Id"": ""ParamHairBack"", ""Segments"": [0, 0, 0, 2, 0] },
    { ""Target"": ""Parameter"", ""Id"": ""Param16"",       ""Segments"": [0, 0, 0, 2, 10] }
  ]
}";
            var c = MotionClipData.FromMotion3Json(json, "k");
            Assert.IsNotNull(c);
            int hair = c.IndexOfParameter("ParamHairBack"), arm = c.IndexOfParameter("Param16");
            Assert.IsFalse(c.IsKeyed(hair, 0f), "상수 0 = 기본값 → 물리가 움직인다");
            Assert.IsTrue(c.IsKeyed(hair, 0.5f), "기본값이 0.5면 상수 0은 키한 것");
            Assert.IsTrue(c.IsKeyed(arm, 0f));
        }

        // ── 소유 강도(CollectOwners) ─────────────────────────────────────

        [Test]
        public void Ownership_BeforeFirstUpdate_IsEmpty_ThenOne_WhilePlaying()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 4f), MotionPriority.Force, false, 1f, 0f);
            Assert.AreEqual(0, Owners(p).Count, "Update 전엔 아직 아무것도 쓰지 않았다");
            p.Update(1.5f, t);
            Assert.AreEqual(1, Owners(p).Count);
            Assert.AreEqual(1f, OwnerWeight(p, "a"), 1e-5f);
        }

        [Test]
        public void Ownership_LoneStart_RampsOverFadeIn_ValueStillRaw()
        {
            // 빈 큐에서의 첫 재생(설정창 닫은 뒤 첫 대기·앱 기동 첫 모션): 값은 SDK대로 원값, 소유는 FadeInTime 동안 램프(리뷰 2026-09-24 2차 C-1).
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 4f), MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);
            Assert.AreEqual(0.5f, OwnerWeight(p, "a"), 1e-4f, "EasingSine(0.5)");
            Assert.AreEqual(0.125f, t.Params["P"], 1e-4f, "값 기록은 원값(선형 0.5/4)");
            p.Update(1.5f, t);
            Assert.AreEqual(1f, OwnerWeight(p, "a"), 1e-5f);
            // FadeInTime 0이면 즉시 1
            var q = new MotionPlayer();
            q.Play(Clip("z", 4f, fadeIn: 0f), MotionPriority.Force, false, 1f, 0f);
            q.Update(0.01f, t);
            Assert.AreEqual(1f, OwnerWeight(q, "z"), 1e-5f);
        }

        [Test]
        public void Ownership_FadeOutAll_LatestZeroFadeOut_HeldStillDecaysOverItsOwnFadeOut()
        {
            // 값 복귀는 최신 클립 FadeOutTime(0)으로 즉시 끝나지만, 소유 감쇠는 큐 클립들의 FadeOutTime 최대값(1s)으로 이어진다(리뷰 2026-09-24 2차 I-2).
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 2f, fadeOut: 1f), MotionPriority.Force, false, 1f, 0f);
            p.Update(2.4f, t);
            p.Play(Clip("b", 4f, fadeOut: 0f), MotionPriority.Force, false, 1f, 2.4f);
            p.Update(2.5f, t);
            Assert.AreEqual(0.5f, OwnerWeight(p, "a"), 1e-4f, "전제: a 감쇠 0.5");
            p.FadeOutAll(2.5f);
            p.Update(2.6f, t);   // 값 복귀 즉시 완료
            Assert.AreEqual(0, p.Queue.Count);
            Assert.AreEqual(0.5f * (1f - 0.0245f), OwnerWeight(p, "a"), 1e-3f, "0.5 × (1 − EasingSine(0.1))");
            p.Update(3.6f, t);
            Assert.AreEqual(0, Owners(p).Count);
        }

        [Test]
        public void Ownership_LoopClip_StaysOne()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 2f, loop: true), MotionPriority.Force, true, 1f, 0f);
            p.Update(100f, t);
            Assert.AreEqual(1f, OwnerWeight(p, "a"), 1e-5f);
        }

        [Test]
        public void Ownership_NonLoopEnd_DecaysOverFadeOut_ThenNone()
        {
            // 끝값을 유지하는 동안 FadeOutTime(1s)에 걸쳐 1→0 — 물리가 서서히 돌아온다.
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 2f, fadeOut: 1f), MotionPriority.Force, false, 1f, 0f);
            p.Update(1.9f, t);
            Assert.AreEqual(1f, OwnerWeight(p, "a"), 1e-5f);
            p.Update(2.5f, t);
            Assert.AreEqual(0.5f, OwnerWeight(p, "a"), 1e-4f, "종료 0.5s 뒤 = 1 − EasingSine(0.5)");
            Assert.AreEqual(1f, t.Params["P"], 1e-5f, "값 기록은 그대로 끝값 유지");
            p.Update(3.5f, t);
            Assert.AreEqual(0, Owners(p).Count, "FadeOutTime이 지나면 소유 없음(항목은 큐에 남는다)");
            Assert.AreEqual(1, p.Queue.Count);
        }

        [Test]
        public void Ownership_NonLoopEnd_ZeroFadeOut_IsImmediatelyNone()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 2f, fadeOut: 0f), MotionPriority.Force, false, 1f, 0f);
            p.Update(2.01f, t);
            Assert.AreEqual(0, Owners(p).Count);
        }

        [Test]
        public void Ownership_Crossfade_PreviousFadesOut_NewFadesIn()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 4f), MotionPriority.Force, false, 1f, 0f);
            p.Update(2f, t);
            p.Play(Clip("b", 4f), MotionPriority.Force, false, 1f, 2f);   // a.EndTime = 3
            p.Update(2.5f, t);
            var owners = Owners(p);
            Assert.AreEqual(2, owners.Count);
            Assert.AreEqual(0.5f, OwnerWeight(p, "a"), 1e-4f, "a: fadeOut EasingSine(0.5)");
            Assert.AreEqual(0.5f, OwnerWeight(p, "b"), 1e-4f, "b: fadeIn EasingSine(0.5)");
            p.Update(3.5f, t);   // b 페이드인 끝 → a 제거, b 원값
            Assert.AreEqual(1, Owners(p).Count);
            Assert.AreEqual(1f, OwnerWeight(p, "b"), 1e-5f);
        }

        [Test]
        public void Ownership_FadeOutAll_DecaysWithReturn_ThenNone()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 4f, fadeOut: 1f), MotionPriority.Force, false, 1f, 0f);
            p.Update(1f, t);
            p.FadeOutAll(1f);
            Assert.AreEqual(0, p.Queue.Count);
            p.Update(1.5f, t);
            Assert.AreEqual(0.5f, OwnerWeight(p, "a"), 1e-4f, "복귀 절반 = 1 − EasingSine(0.5)");
            p.Update(2.1f, t);
            Assert.AreEqual(0, Owners(p).Count, "복귀가 끝나면 소유 없음");
        }

        [Test]
        public void Ownership_FadeOutAll_ThenPlay_CancelsReturnOwners()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 4f), MotionPriority.Force, false, 1f, 0f);
            p.Update(1f, t);
            p.FadeOutAll(1f);
            p.Update(1.2f, t);
            p.Play(Clip("b", 4f), MotionPriority.Force, false, 1f, 1.2f);
            p.Update(1.3f, t);
            var owners = Owners(p);
            Assert.AreEqual(1, owners.Count);
            Assert.AreEqual("b", owners[0].Clip.Name);
        }

        [Test]
        public void Ownership_StopAll_ClearsOwners()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 4f), MotionPriority.Force, false, 1f, 0f);
            p.Update(1f, t);
            p.StopAll();
            Assert.AreEqual(0, Owners(p).Count);
            p.Update(2f, t);
            Assert.AreEqual(0, Owners(p).Count);
        }

        // ── 전이 연속성(리뷰 2026-09-24 C-1·I-2): 소유 강도가 한 프레임에 뛰면 물리 블렌드가 튄다 ──

        [Test]
        public void Ownership_FadeOutAll_AfterHoldDecayed_HasNoOwners()
        {
            // 앱의 평상시: 비루프 대기 모션이 끝나 끝값 유지 + 감쇠 완료(물리가 화면값). 여기서 설정창 열기(FadeOutAll)가 와도 소유가 되살아나면 안 된다.
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 2f), MotionPriority.Force, false, 1f, 0f);
            p.Update(4f, t);
            Assert.AreEqual(0, Owners(p).Count, "전제: 감쇠 완료");
            p.FadeOutAll(4f);
            p.Update(4.2f, t);
            Assert.AreEqual(0, Owners(p).Count, "정지 순간 소유 0이었으면 복귀 중에도 0");
            p.Update(5.5f, t);
            Assert.AreEqual(0, Owners(p).Count);
        }

        [Test]
        public void Ownership_FadeOutAll_DuringHoldDecay_StartsFromCurrent()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 2f), MotionPriority.Force, false, 1f, 0f);
            p.Update(2.5f, t);
            Assert.AreEqual(0.5f, OwnerWeight(p, "a"), 1e-4f, "전제: 감쇠 중 0.5");
            p.FadeOutAll(2.5f);
            p.Update(3f, t);
            Assert.AreEqual(0.25f, OwnerWeight(p, "a"), 1e-4f, "정지 순간 0.5 × (1 − EasingSine(0.5))");
            p.Update(3.6f, t);
            Assert.AreEqual(0, Owners(p).Count);
        }

        [Test]
        public void Ownership_FadeOutAll_WhileCrossfading_SnapshotsEachClip()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 4f), MotionPriority.Force, false, 1f, 0f);
            p.Update(2f, t);
            p.Play(Clip("b", 4f), MotionPriority.Force, false, 1f, 2f);
            p.Update(2.5f, t);   // a 0.5 · b 0.5
            p.FadeOutAll(2.5f);
            p.Update(3f, t);
            Assert.AreEqual(0.25f, OwnerWeight(p, "a"), 1e-4f);
            Assert.AreEqual(0.25f, OwnerWeight(p, "b"), 1e-4f);
        }

        [Test]
        public void Ownership_PlayDuringHoldDecay_PreviousKeepsDecaying()
        {
            // 모션 종료 0.4s 뒤 터치: 이전 항목의 소유가 0.65 → 0으로 뛰지 않고 감쇠 곡선을 그대로 이어 간다.
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 2f), MotionPriority.Force, false, 1f, 0f);
            p.Update(2.4f, t);
            float before = OwnerWeight(p, "a");
            Assert.Greater(before, 0.6f, "전제: 감쇠 중");
            p.Play(Clip("b", 4f), MotionPriority.Force, false, 1f, 2.4f);
            p.Update(2.5f, t);
            Assert.AreEqual(0.5f, OwnerWeight(p, "a"), 1e-4f, "종료 0.5s 뒤 = 1 − EasingSine(0.5), 새 재생과 무관");
            Assert.Greater(OwnerWeight(p, "b"), 0f);
            Assert.Less(OwnerWeight(p, "b"), 0.1f, "b는 페이드인 시작");
            p.Update(3.6f, t);   // b 페이드인 끝 → 비페이드. a는 감쇠 완료라 제거
            Assert.AreEqual(1, p.Queue.Count);
            Assert.AreEqual(1f, OwnerWeight(p, "b"), 1e-5f);
        }

        [Test]
        public void Ownership_PlayDuringHoldDecay_ShortFadeIn_PreviousStaysUntilDecayEnds()
        {
            // 새 클립의 페이드인이 이전 항목의 감쇠보다 짧아도, 이전 항목은 감쇠가 끝날 때까지 큐에 남아 소유를 이어 간다.
            var p = new MotionPlayer(); var t = new FakeTarget();
            p.Play(Clip("a", 2f), MotionPriority.Force, false, 1f, 0f);
            p.Update(2.4f, t);
            p.Play(Clip("b", 4f, fadeIn: 0.2f), MotionPriority.Force, false, 1f, 2.4f);
            p.Update(2.7f, t);   // b 비페이드(0.3 > 0.2) — a는 감쇠 0.7s 지점
            Assert.AreEqual(2, p.Queue.Count, "감쇠 중인 Held 항목은 남는다");
            Assert.AreEqual(0.2061f, OwnerWeight(p, "a"), 1e-3f, "1 − EasingSine(0.7)");
            Assert.AreEqual(0.075f, t.Params["P"], 1e-4f, "값 기록은 최신(b)의 원값(선형 0.3/4) — Held 항목은 값을 쓰지 않는다");
            p.Update(3.1f, t);   // 감쇠 완료 → 제거
            Assert.AreEqual(1, p.Queue.Count);
            Assert.AreEqual(1, Owners(p).Count);
            Assert.AreEqual(1f, OwnerWeight(p, "b"), 1e-5f);
        }
    }
}
