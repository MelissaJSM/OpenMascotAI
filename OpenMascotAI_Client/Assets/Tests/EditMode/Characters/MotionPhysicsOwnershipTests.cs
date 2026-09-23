using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.Expression;
using Live2D.Cubism.Framework.Physics;
using NUnit.Framework;
using OpenMascotAI.Characters.Motion;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>
    /// 실제 Lucia 모델로 "원작자 모션이 키한 물리 출력 파라미터(팔·프릴·머리카락)가 런타임에서도 보이는가"를 검증한다(스펙 2026-09-24).
    /// 제보("모션이 덜 동작"): 원작 motion4~7은 오른팔/왼팔 물리 1~3(Param16/75/80·Param61/81/82)을 ±10으로 직접 키했지만,
    /// CubismPhysicsController(순서 800)가 매 프레임 물리 시뮬레이션 값으로 덮어써(수정 전 실측 Param16 −2.7..4.6, 프릴 −5.7..7.8)
    /// 팔 들기가 화면에 나오지 않았다. 수정 = 재생 중인 클립이 키한 출력의 물리 Weight를 소유 강도만큼 낮춘다.
    /// </summary>
    public class MotionPhysicsOwnershipTests
    {
        string _runtime; GameObject _parent; LoadedCharacter _c;
        MethodInfo _modelUpdate, _modelOnModelUpdate;
        List<ICubismUpdatable> _chain;

        [SetUp] public void SetUp()
        {
            LuciaPack.RequireOrIgnore();
            _runtime = Path.Combine(Path.GetTempPath(), "lucia-physown-" + System.Guid.NewGuid().ToString("N"));
            _parent = new GameObject("Live2D Character");
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            Assert.IsTrue(CharacterLoader.TryLoadSync(lib.Get(CharacterPaths.DefaultId), new LoaderContext { Parent = _parent.transform }, out _c, out err), err);

            const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;
            _modelUpdate = typeof(CubismModel).GetMethod("Update", F);
            _modelOnModelUpdate = typeof(CubismModel).GetMethod("OnModelUpdate", F);
            Assert.IsNotNull(_modelUpdate); Assert.IsNotNull(_modelOnModelUpdate);

            // EditMode의 UpdateController.Refresh는 NeedsUpdateOnEditing=false인 컴포넌트를 체인에서 뺀다 — 플레이 모드와 같은 체인을 직접 만든다.
            _chain = _c.Root.GetComponents<ICubismUpdatable>().ToList();
            CubismUpdateExecutionOrder.SortByExecutionOrder(_chain);
            var blink = _c.Root.GetComponent<CubismEyeBlinkController>();
            if (blink != null) blink.Refresh();
            typeof(CubismExpressionController).GetField("_model", F).SetValue(_c.Expression, _c.Model);
            var pose = _c.Root.GetComponent<Live2D.Cubism.Framework.Pose.CubismPoseController>();
            if (pose != null) pose.Refresh();
            foreach (var u in _c.Root.GetComponents<ICubismUpdatable>()) u.HasUpdateController = true;
            _c.Driver.HasUpdateController = true;

            Assert.IsNotNull(_c.Root.GetComponent<CubismPhysicsController>(), "루시아 model3에 physics3가 있으므로 물리 컨트롤러가 붙어야 한다");
            Assert.IsNotNull(_c.PhysicsRig, "로더가 물리 릭을 소유해야 한다(스펙 2026-09-24 §3-4)");
        }

        [TearDown] public void TearDown()
        {
            _c?.Dispose(); if (_parent != null) Object.DestroyImmediate(_parent);
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        /// <summary>플레이어 1프레임: Update(복원) → 체인(드라이버는 Tick(simNow), 물리는 dt로 직접 Evaluate — EditMode의 Time.deltaTime은 0) → 코어 쓰기.</summary>
        void FrameAt(float simNow, float dt)
        {
            _modelUpdate.Invoke(_c.Model, null);
            CubismEditModeFrame.RestoreLikePlayer(_c.Model);
            foreach (var u in _chain)
            {
                if (u is CubismMotionDriver drv) drv.Tick(simNow);
                else if (u is CubismPhysicsController) _c.PhysicsRig.Evaluate(dt);
                else u.OnLateUpdate();
            }
            _modelOnModelUpdate.Invoke(_c.Model, null);
        }

        CubismParameter P(string id) => _c.Model.Parameters.First(p => p.Id == id);

        static (float min, float max) KeyedRange(MotionClipData clip, string id)
        {
            int i = clip.IndexOfParameter(id);
            Assert.GreaterOrEqual(i, 0, id + " 커브 없음");
            float lo = float.MaxValue, hi = float.MinValue;
            for (float t = 0f; t <= clip.Length; t += 1f / 60f) { var v = clip.Curves[i].Evaluate(t); lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); }
            return (lo, hi);
        }

        /// <summary>물리 릭에서 파라미터 id를 대상으로 하는 (첫) 출력의 Weight — 드라이버 언바인드 뒤에도 읽으려고 릭을 직접 뒤진다.</summary>
        float RigWeight(string paramId)
        {
            foreach (var s in _c.PhysicsRig.SubRigs)
                for (int j = 0; j < s.Output.Length; j++)
                    if (s.Output[j].DestinationId == paramId) return s.Output[j].Weight;
            Assert.Fail(paramId + " 를 대상으로 하는 물리 출력 없음"); return -1f;
        }

        const float Dt = 1f / 60f;

        [Test]
        public void Motion6_AuthorKeyedArmFrillHair_ReachKeyedRange()
        {
            var clip = _c.Motions["motion6.motion3.json"];
            var ids = new[] { "Param16", "Param61", "Param13", "ParamHairBack6" };   // 오른팔 물리1·왼팔 물리1·프릴흔들림·머리카락 중앙 흔들림2
            var keyed = ids.ToDictionary(id => id, id => KeyedRange(clip, id));
            foreach (var id in ids) TestContext.WriteLine($"keyed {id}: [{keyed[id].min:F2} .. {keyed[id].max:F2}]");

            float now = 100f;
            _c.Driver.Player.Play(clip, MotionPriority.Force, false, 1f, now);
            var lo = ids.ToDictionary(id => id, _ => float.MaxValue);
            var hi = ids.ToDictionary(id => id, _ => float.MinValue);
            int frames = Mathf.CeilToInt(clip.Length / Dt);
            for (int f = 0; f < frames; f++)
            {
                now += Dt; FrameAt(now, Dt);
                foreach (var id in ids) { var v = P(id).Value; lo[id] = Mathf.Min(lo[id], v); hi[id] = Mathf.Max(hi[id], v); }
                if (f % 60 == 0) TestContext.WriteLine($"t={now - 100f:F2} " + string.Join(" ", ids.Select(id => $"{id}={P(id).Value:F2}")));
            }
            foreach (var id in ids) TestContext.WriteLine($"runtime {id}: [{lo[id]:F2} .. {hi[id]:F2}]");

            // 원작자가 키한 극값에 (키한 범위의 10% 이내로) 닿아야 한다 — 물리가 덮어쓰면 팔은 ±5 안팎, 머리카락은 ±0.1에 머문다. 부호와 무관한 판정.
            foreach (var id in ids)
            {
                float tol = (keyed[id].max - keyed[id].min) * 0.1f;
                Assert.GreaterOrEqual(hi[id], keyed[id].max - tol, id + " 키한 최대값에 못 미침 — 물리가 모션을 덮어씀");
                Assert.LessOrEqual(lo[id], keyed[id].min + tol, id + " 키한 최소값에 못 미침 — 물리가 모션을 덮어씀");
            }
        }

        // ── 전이 연속성(리뷰 2026-09-24 C-1·I-2): motion4는 프릴흔들림(Param13)이 −15로 끝난다(안식 자세 아님) ──

        /// <summary>프레임을 진행시키며 Param13의 프레임당 최대 변화량을 잰다.</summary>
        float MaxFrameDelta(ref float now, int frames, System.Action<int> at = null)
        {
            float prev = P("Param13").Value, worst = 0f;
            for (int f = 0; f < frames; f++)
            {
                at?.Invoke(f);
                now += Dt; FrameAt(now, Dt);
                float v = P("Param13").Value;
                worst = Mathf.Max(worst, Mathf.Abs(v - prev)); prev = v;
            }
            return worst;
        }

        [Test]
        public void Motion4_EndHold_ThenFadeOutAll_NoFrameJump()
        {
            var clip = _c.Motions["motion4.motion3.json"];
            var keyed = KeyedRange(clip, "Param13");
            float tol = (keyed.max - keyed.min) * 0.05f;   // 키한 범위의 5%/프레임
            float now = 100f;
            _c.Driver.Player.Play(clip, MotionPriority.Force, false, 1f, now);
            for (int f = 0; f < Mathf.CeilToInt(clip.Length / Dt); f++) { now += Dt; FrameAt(now, Dt); }
            TestContext.WriteLine($"clip end Param13={P("Param13").Value:F2} (keyed end {clip.Curves[clip.IndexOfParameter("Param13")].Evaluate(clip.Length):F2})");
            // 종료 뒤 감쇠(1s) + 유지(1s): 물리로 부드럽게 넘어가야 한다
            float d1 = MaxFrameDelta(ref now, 120);
            TestContext.WriteLine($"end→+2s max|Δ|={d1:F3} tol={tol:F2} Param13={P("Param13").Value:F2}");
            Assert.LessOrEqual(d1, tol, "종료 감쇠 중 튐");
            // 설정창 열기(FadeOutAll) + 복귀 2s: 소유가 되살아나 물리값→끝값으로 뛰면 안 된다
            _c.Driver.Player.FadeOutAll(now);
            float d2 = MaxFrameDelta(ref now, 120);
            TestContext.WriteLine($"FadeOutAll→+2s max|Δ|={d2:F3} Param13={P("Param13").Value:F2}");
            Assert.LessOrEqual(d2, tol, "정지 순간 튐(리뷰 C-1)");
            Assert.AreEqual(100f, RigWeight("Param13"), 1e-3f);
        }

        [Test]
        public void Motion4_EndHold_ThenPlayDuringDecay_NoFrameJump()
        {
            var clip = _c.Motions["motion4.motion3.json"];
            var keyed = KeyedRange(clip, "Param13");
            float tol = (keyed.max - keyed.min) * 0.05f;
            // 새 클립은 머리 각도만(프릴 물리 입력인 몸 각도는 건드리지 않는다) — Param13은 이전 항목의 감쇠만 겪어야 한다
            var head = new MotionClipData
            {
                Name = "head", Length = 3f, Loop = false, FadeInTime = 1f, FadeOutTime = 1f,
                Ids = new[] { "ParamAngleX" }, Kinds = new[] { MotionCurveKind.Parameter },
                Curves = new[] { AnimationCurve.EaseInOut(0f, 0f, 3f, 15f) }, FadeIns = new[] { -1f }, FadeOuts = new[] { -1f },
            };
            float now = 100f;
            _c.Driver.Player.Play(clip, MotionPriority.Force, false, 1f, now);
            for (int f = 0; f < Mathf.CeilToInt(clip.Length / Dt) + 24; f++) { now += Dt; FrameAt(now, Dt); }   // 종료 + 0.4s(감쇠 중)
            float w0 = RigWeight("Param13");
            Assert.Greater(w0, 5f); Assert.Less(w0, 95f);
            float d = MaxFrameDelta(ref now, 180, f => { if (f == 0) _c.Driver.Player.Play(head, MotionPriority.Force, false, 1f, now); });
            TestContext.WriteLine($"play-during-decay max|Δ|={d:F3} tol={tol:F2} Param13={P("Param13").Value:F2}");
            Assert.LessOrEqual(d, tol, "감쇠 중 새 재생에서 튐(리뷰 I-2)");
            Assert.AreEqual(100f, RigWeight("Param13"), 1e-3f, "감쇠가 끝나면 물리 복귀");
        }

        [Test]
        public void Motion4_EndHold_ThenPlayMotion6DuringDecay_NoFrameJump()
        {
            // Held 감쇠 × 새 클립 페이드인 여집합 곱이 동시에 걸리는 실제 경로: 프릴 −15(motion4 끝값) → motion6 커브로 블렌드(리뷰 2026-09-24 2차 I-3).
            var a = _c.Motions["motion4.motion3.json"]; var b = _c.Motions["motion6.motion3.json"];
            var keyed = KeyedRange(b, "Param13");
            float tol = (keyed.max - keyed.min) * 0.05f;
            float now = 100f;
            _c.Driver.Player.Play(a, MotionPriority.Force, false, 1f, now);
            for (int f = 0; f < Mathf.CeilToInt(a.Length / Dt) + 24; f++) { now += Dt; FrameAt(now, Dt); }
            // 전이 구간(페이드인 1s + 0.2s)만 잰다 — motion6 프릴 커브는 1.37→1.65s에 30→−24로 자체 기울기가 프레임당 4.7이라 그 뒤는 커브 속도지 전이 튐이 아니다.
            float d = MaxFrameDelta(ref now, 72, f => { if (f == 0) _c.Driver.Player.Play(b, MotionPriority.Force, false, 1f, now); });
            TestContext.WriteLine($"motion4→motion6 during decay max|Δ|={d:F3} tol={tol:F2}");
            Assert.LessOrEqual(d, tol);
        }

        [Test]
        public void Motion7_LoneStart_NoFrameJump()
        {
            // 빈 큐에서의 첫 재생: motion7 프릴흔들림 0프레임 = 23 — 물리(≈0)에서 한 프레임에 뛰지 않고 FadeInTime 동안 램프(리뷰 2026-09-24 2차 C-1).
            var clip = _c.Motions["motion7.motion3.json"];
            var keyed = KeyedRange(clip, "Param13");
            float tol = (keyed.max - keyed.min) * 0.05f;
            Assert.Greater(clip.Curves[clip.IndexOfParameter("Param13")].Evaluate(0f), 20f, "전제: 0프레임 값이 크다");
            float now = 100f;
            for (int f = 0; f < 30; f++) { now += Dt; FrameAt(now, Dt); }   // 빈 큐 — 물리가 화면값
            float d = MaxFrameDelta(ref now, 90, f => { if (f == 0) _c.Driver.Player.Play(clip, MotionPriority.Force, false, 1f, now); });
            TestContext.WriteLine($"lone start max|Δ|={d:F3} tol={tol:F2} Param13={P("Param13").Value:F2}");
            Assert.LessOrEqual(d, tol);
            Assert.AreEqual(0f, RigWeight("Param13"), 1e-3f, "램프가 끝나면 모션 소유");
        }

        [Test]
        public void Motion6_KeyedOutputsWeightZeroWhilePlaying_UnkeyedStay100_RestoredAfterEnd()
        {
            var clip = _c.Motions["motion6.motion3.json"];
            // 이 클립이 키하지 않은 물리 출력 하나를 고른다(상수·기본값) — 종전대로 물리가 움직여야 한다.
            string unkeyed = null;
            foreach (var s in _c.PhysicsRig.SubRigs)
                foreach (var o in s.Output)
                {
                    int ci = clip.IndexOfParameter(o.DestinationId);
                    if (ci >= 0 && !clip.IsKeyed(ci, P(o.DestinationId).DefaultValue)) { unkeyed = o.DestinationId; break; }
                }
            Assert.IsNotNull(unkeyed, "motion6이 키하지 않은 물리 출력이 하나는 있어야 한다");
            TestContext.WriteLine("unkeyed sample: " + unkeyed);

            Assert.AreEqual(100f, _c.Driver.PhysicsOutputWeight("Param16"), 1e-3f, "재생 전 원래 Weight");
            float now = 100f;
            _c.Driver.Player.Play(clip, MotionPriority.Force, false, 1f, now);
            for (int f = 0; f < 60; f++) { now += Dt; FrameAt(now, Dt); }
            Assert.AreEqual(0f, _c.Driver.PhysicsOutputWeight("Param16"), 1e-3f, "재생 중 키한 출력은 모션 소유(Weight 0)");
            Assert.AreEqual(0f, _c.Driver.PhysicsOutputWeight("Param13"), 1e-3f);
            Assert.AreEqual(100f, _c.Driver.PhysicsOutputWeight(unkeyed), 1e-3f, "키하지 않은 출력은 물리 그대로");

            // 클립 끝(8.5s) + 0.5s: 감쇠 중(0 < w < 100) — 그 뒤 1.2s: 원래 Weight 복귀
            int rest = Mathf.CeilToInt((clip.Length - 1f + 0.5f) / Dt);
            for (int f = 0; f < rest; f++) { now += Dt; FrameAt(now, Dt); }
            float mid = _c.Driver.PhysicsOutputWeight("Param16");
            TestContext.WriteLine($"end+0.5s weight={mid:F1}");
            Assert.Greater(mid, 5f); Assert.Less(mid, 95f);
            for (int f = 0; f < 60; f++) { now += Dt; FrameAt(now, Dt); }
            Assert.AreEqual(100f, _c.Driver.PhysicsOutputWeight("Param16"), 1e-3f, "끝값 유지 중 FadeOutTime이 지나면 물리 복귀");
            Assert.AreEqual(100f, _c.Driver.PhysicsOutputWeight("Param13"), 1e-3f);
        }

        [Test]
        public void ClipWithoutPhysicsOutputs_KeepsAllWeights()
        {
            // 생성 세트(oma_*)처럼 머리·몸 각도만 키한 클립 — 물리 출력 Weight는 내내 원래 값.
            var clip = new MotionClipData
            {
                Name = "gen", Length = 2f, Loop = true, FadeInTime = 1f, FadeOutTime = 1f,
                Ids = new[] { "ParamAngleX", "ParamBodyAngleZ" }, Kinds = new[] { MotionCurveKind.Parameter, MotionCurveKind.Parameter },
                Curves = new[] { AnimationCurve.Linear(0f, -20f, 2f, 20f), AnimationCurve.Linear(0f, -5f, 2f, 5f) },
                FadeIns = new[] { -1f, -1f }, FadeOuts = new[] { -1f, -1f },
            };
            float now = 100f;
            _c.Driver.Player.Play(clip, MotionPriority.Force, true, 1f, now);
            float hairMax = 0f;
            for (int f = 0; f < 180; f++)
            {
                now += Dt; FrameAt(now, Dt);
                hairMax = Mathf.Max(hairMax, Mathf.Abs(P("ParamHairBack6").Value));
                foreach (var s in _c.PhysicsRig.SubRigs)
                    for (int j = 0; j < s.Output.Length; j++)
                        Assert.AreEqual(s.OriginalOutput[j].Weight, s.Output[j].Weight, 1e-4f, $"{s.Output[j].DestinationId} Weight가 바뀌면 안 된다");
            }
            TestContext.WriteLine($"physics-driven hair |max|={hairMax:F3}");
            Assert.Greater(hairMax, 0.01f, "머리 회전에 머리카락 물리가 반응해야 한다(물리가 살아 있음)");
        }

        [Test]
        public void Unbind_RestoresPhysicsWeights()
        {
            var clip = _c.Motions["motion6.motion3.json"];
            float now = 100f;
            _c.Driver.Player.Play(clip, MotionPriority.Force, false, 1f, now);
            for (int f = 0; f < 90; f++) { now += Dt; FrameAt(now, Dt); }   // 첫 재생 램프(1s) 뒤
            Assert.AreEqual(0f, RigWeight("Param16"), 1e-3f);
            _c.Driver.Unbind();
            Assert.AreEqual(100f, RigWeight("Param16"), 1e-3f, "언바인드가 원래 Weight를 되돌려야 한다");
            Assert.AreEqual(-1f, _c.Driver.PhysicsOutputWeight("Param16"), "언바인드 뒤엔 미결선");
        }
    }
}
