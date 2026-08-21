using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Motion;
using Live2D.Cubism.Framework.Json;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DCurveWriterTests
    {
        static readonly Live2DParamDescriptor Angle = new Live2DParamDescriptor { Id = "ParamAngleZ", Min = -30f, Max = 30f, Default = 0f };
        static readonly Live2DParamDescriptor Breath = new Live2DParamDescriptor { Id = "ParamBreath", Min = 0f, Max = 1f, Default = 0f };
        static readonly Live2DParamDescriptor Skew = new Live2DParamDescriptor { Id = "P", Min = -1f, Max = 3f, Default = 1f };

        [Test]
        public void Level_MapsFractionToRange()
        {
            Assert.AreEqual(30f, Live2DCurveWriter.Level(Angle, 1f), 1e-4f);
            Assert.AreEqual(-30f, Live2DCurveWriter.Level(Angle, -1f), 1e-4f);
            Assert.AreEqual(0f, Live2DCurveWriter.Level(Angle, 0f), 1e-4f);
            Assert.AreEqual(15f, Live2DCurveWriter.Level(Angle, 0.5f), 1e-4f);
            // 비대칭 범위: Default 중심으로 위/아래가 따로 스케일된다
            Assert.AreEqual(3f, Live2DCurveWriter.Level(Skew, 1f), 1e-4f);
            Assert.AreEqual(-1f, Live2DCurveWriter.Level(Skew, -1f), 1e-4f);
            Assert.AreEqual(2f, Live2DCurveWriter.Level(Skew, 0.5f), 1e-4f);
            // 0..1 파라미터에서 음수 f는 Default(0) 아래로 못 내려간다(클램프)
            Assert.AreEqual(0f, Live2DCurveWriter.Level(Breath, -0.5f), 1e-4f);
            // Default가 Max에 붙은 퇴화 범위: 양수 f는 움직일 여지가 없어 Default에 머문다
            var pinned = new Live2DParamDescriptor { Id = "Q", Min = 0f, Max = 1f, Default = 1f };
            Assert.AreEqual(1f, Live2DCurveWriter.Level(pinned, 0.7f), 1e-4f);
            Assert.AreEqual(0.3f, Live2DCurveWriter.Level(pinned, -0.7f), 1e-4f);
        }

        [Test]
        public void MotionJson_RoundtripsThroughMotionClipData()
        {
            var keys = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 10f), new Vector2(2f, 0f) };
            var seg = Live2DCurveWriter.ToSegments(keys, -30f, 30f);
            var json = Live2DCurveWriter.MotionJson(2f, true, 0.7f, new List<(string, float[])> { ("ParamAngleZ", seg) });
            var clip = MotionClipData.FromMotion3Json(json, "t");
            Assert.NotNull(clip, "소비자 파서가 못 읽는다");
            Assert.AreEqual(2f, clip.Length, 1e-3f);
            Assert.IsTrue(clip.Loop);
            Assert.AreEqual(0.7f, clip.FadeInTime, 1e-4f);
            Assert.AreEqual(0.7f, clip.FadeOutTime, 1e-4f);
            Assert.AreEqual(-1f, clip.FadeIns[0], 1e-4f);   // 커브별 페이드는 미지정으로 남는다
            Assert.AreEqual(1, clip.CurveCount);
            Assert.AreEqual(MotionCurveKind.Parameter, clip.Kinds[0]);
            Assert.AreEqual(10f, clip.Curves[0].Evaluate(1f), 0.2f);
            Assert.AreEqual(0f, clip.Curves[0].Evaluate(0f), 1e-3f);
            Assert.AreEqual(0f, clip.Curves[0].Evaluate(2f), 1e-3f);
        }

        [Test]
        public void ToSegments_ControlPointsStayInRange()
        {
            // 급한 꺾임에서 Catmull-Rom 제어점이 범위를 넘을 수 있다 — 클램프로 커브 전체가 범위 안이어야 한다.
            var keys = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.2f, 30f), new Vector2(0.4f, -30f), new Vector2(1f, 0f) };
            var seg = Live2DCurveWriter.ToSegments(keys, -30f, 30f);
            var json = Live2DCurveWriter.MotionJson(1f, false, 0.3f, new List<(string, float[])> { ("ParamAngleZ", seg) });
            var clip = MotionClipData.FromMotion3Json(json, "t");
            for (int i = 0; i <= 60; i++)
            {
                float v = clip.Curves[0].Evaluate(i / 60f);
                Assert.That(v, Is.InRange(-30.001f, 30.001f), $"t={i / 60f:0.00}에서 범위 이탈: {v}");
            }
        }

        static AnimationCurve CurveOf(List<Vector2> keys, float min, float max)
        {
            var seg = Live2DCurveWriter.ToSegments(keys, min, max);
            var json = Live2DCurveWriter.MotionJson(keys[keys.Count - 1].x, false, 0.3f, new List<(string, float[])> { ("P", seg) });
            return MotionClipData.FromMotion3Json(json, "t").Curves[0];
        }

        [Test]
        public void ToSegments_NeverOvershootsBetweenKeys()
        {
            // 움찔 레시피 모양: 비대칭 이웃 키. Catmull-Rom은 −15 키를 지나 더 깊게 파인다 — 단조 보간은
            // 키 사이 값이 항상 두 키 값 사이에 머물러야 한다(키가 곧 극값 → 진폭이 저작한 그대로 나온다).
            var keys = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.28f, -15f), new Vector2(0.7f, -10.5f), new Vector2(1.1f, 2.4f), new Vector2(1.6f, 0f) };
            var curve = CurveOf(keys, -30f, 30f);
            for (int k = 0; k < keys.Count - 1; k++)
            {
                float lo = Mathf.Min(keys[k].y, keys[k + 1].y) - 1e-3f, hi = Mathf.Max(keys[k].y, keys[k + 1].y) + 1e-3f;
                for (int i = 1; i < 20; i++)
                {
                    float t = Mathf.Lerp(keys[k].x, keys[k + 1].x, i / 20f);
                    Assert.That(curve.Evaluate(t), Is.InRange(lo, hi), $"t={t:0.000} 구간 {k} 오버슈트");
                }
            }
        }

        [Test]
        public void ToSegments_KeysAreHitExactly()
        {
            var keys = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1.3f, 3.5f), new Vector2(3f, 0f), new Vector2(4.4f, -3.2f), new Vector2(6f, 0f) };
            var curve = CurveOf(keys, -10f, 10f);
            foreach (var k in keys) Assert.AreEqual(k.y, curve.Evaluate(k.x), 1e-3f, "t=" + k.x);
        }

        [Test]
        public void ToSegments_StartsAndEndsAtRest()
        {
            // 클립은 정지 상태에서 출발해 정지로 돌아온다(EmotialController는 loop:false로 재생) — 양끝 기울기 0.
            // 한쪽 기울기(Catmull-Rom)면 t=0.01에서 이미 0.1만큼 움직여 "툭" 튀어나간다.
            var keys = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 10f), new Vector2(2f, 0f) };
            var curve = CurveOf(keys, -30f, 30f);
            Assert.Less(Mathf.Abs(curve.Evaluate(0.01f) - curve.Evaluate(0f)), 0.01f, "시작이 정지가 아니다");
            Assert.Less(Mathf.Abs(curve.Evaluate(1.99f) - curve.Evaluate(2f)), 0.01f, "끝이 정지가 아니다");
        }

        [Test]
        public void ExpressionJson_RoundtripsThroughSdkParser()
        {
            var json = Live2DCurveWriter.ExpressionJson(new List<(string, float)> { ("ParamMouthForm", 1f), ("ParamCheek", 0.8f) });
            var e = CubismExp3Json.LoadFrom(json);
            Assert.NotNull(e);
            Assert.AreEqual("Live2D Expression", e.Type);
            Assert.AreEqual(2, e.Parameters.Length);
            Assert.IsTrue(e.Parameters.All(p => p.Blend == "Add"));
            Assert.AreEqual("ParamMouthForm", e.Parameters[0].Id);
            Assert.AreEqual(1f, e.Parameters[0].Value, 1e-4f);
        }

        [Test]
        public void MotionJson_MetaCountsMatchCurves()
        {
            var keys = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 5f), new Vector2(2f, 0f) };
            var seg = Live2DCurveWriter.ToSegments(keys, -30f, 30f);
            var json = Live2DCurveWriter.MotionJson(2f, false, 0.3f, new List<(string, float[])> { ("A", seg), ("B", seg) });
            var m = CubismMotion3Json.LoadFrom(json);
            Assert.AreEqual(2, m.Meta.CurveCount);
            Assert.AreEqual(4, m.Meta.TotalSegmentCount);      // 커브당 (키 3 − 1) = 2
            Assert.AreEqual(14, m.Meta.TotalPointCount);       // 커브당 1 + 2×3 = 7
            Assert.IsTrue(m.Meta.AreBeziersRestricted);
        }

        [Test]
        public void ToSegments_And_MotionJson_RejectInvalidInputs()
        {
            Assert.Throws<System.ArgumentException>(() => Live2DCurveWriter.ToSegments(null, -1f, 1f));
            Assert.Throws<System.ArgumentException>(() => Live2DCurveWriter.ToSegments(new List<Vector2> { Vector2.zero }, -1f, 1f));
            Assert.Throws<System.ArgumentException>(() => Live2DCurveWriter.ToSegments(new List<Vector2> { new Vector2(1f, 0f), new Vector2(1f, 1f) }, -1f, 1f));
            Assert.Throws<System.ArgumentException>(() => Live2DCurveWriter.MotionJson(0f, false, 0.3f, new List<(string, float[])>()));
            Assert.Throws<System.ArgumentException>(() => Live2DCurveWriter.MotionJson(1f, false, 0.3f, new List<(string, float[])> { ("X", new float[] { 0f, 0f, 0f }) }));
        }
    }
}
