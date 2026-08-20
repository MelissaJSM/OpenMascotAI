using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Motion;
using Live2D.Cubism.Framework.Json;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DMotionCatalogTests
    {
        static Live2DRoleMap FullMap()
            => Live2DParamResolver.Resolve(Live2DParamResolverTests.StandardSet(), new string[0], Live2DParamResolverTests.LookOwned);

        static Live2DAutoSetResult BuildAll()
            => Live2DMotionCatalog.Build(FullMap(), EmotionSlots.All, needIdle: true, needTouch: true);

        [Test]
        public void Build_FullModel_GeneratesWholeBasicSet()
        {
            var r = BuildAll();
            Assert.AreEqual(4, r.Expressions.Count);
            Assert.AreEqual(3, r.Idle.Count);
            Assert.AreEqual(2, r.Touch.Count);
            Assert.IsTrue(r.Expressions.All(x => x.fileName.StartsWith("oma_") && x.fileName.EndsWith(".exp3.json")));
            Assert.IsTrue(r.Idle.Concat(r.Touch).All(x => x.fileName.StartsWith("oma_") && x.fileName.EndsWith(".motion3.json")));
        }

        [Test]
        public void Expressions_RoundtripAndUseOnlyAllowedParams()
        {
            var map = FullMap();
            foreach (var (slot, fileName, json) in BuildAll().Expressions)
            {
                var e = CubismExp3Json.LoadFrom(json);
                Assert.NotNull(e, fileName);
                Assert.Greater(e.Parameters.Length, 0, fileName);
                foreach (var p in e.Parameters)
                {
                    Assert.AreEqual("Add", p.Blend, fileName);
                    // 시선 소유·깜빡임·립싱크 파라미터는 표정에 못 들어온다(스펙 §4)
                    Assert.IsFalse(Live2DParamResolverTests.LookOwned.Contains(p.Id), $"{fileName}: 시선 소유 {p.Id}");
                    Assert.AreNotEqual("ParamEyeLOpen", p.Id, fileName);
                    Assert.AreNotEqual("ParamMouthOpenY", p.Id, fileName);
                }
            }
        }

        [Test]
        public void Motions_RoundtripThroughMotionClipData()
        {
            foreach (var (fileName, json) in BuildAll().Idle.Concat(BuildAll().Touch))
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.NotNull(clip, fileName);
                Assert.Greater(clip.Length, 0f, fileName);
                Assert.Greater(clip.CurveCount, 0, fileName);
                Assert.IsTrue(clip.Kinds.All(k => k == MotionCurveKind.Parameter), fileName);
            }
        }

        [Test]
        public void IdleClips_LoopWithSeamlessEnds()
        {
            foreach (var (fileName, json) in BuildAll().Idle)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.IsTrue(clip.Loop, fileName);
                for (int c = 0; c < clip.CurveCount; c++)
                    Assert.AreEqual(clip.Curves[c].Evaluate(0f), clip.Curves[c].Evaluate(clip.Length), 1e-3f,
                        $"{fileName} {clip.Ids[c]}: 루프 이음매가 어긋난다");
            }
        }

        [Test]
        public void TouchClips_DoNotLoop_AndReturnToStart()
        {
            foreach (var (fileName, json) in BuildAll().Touch)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.IsFalse(clip.Loop, fileName);
                for (int c = 0; c < clip.CurveCount; c++)
                    Assert.AreEqual(clip.Curves[c].Evaluate(0f), clip.Curves[c].Evaluate(clip.Length), 1e-3f,
                        $"{fileName} {clip.Ids[c]}: 시작·끝이 다르면 재생 후 자세가 튄다");
            }
        }

        [Test]
        public void Motions_AllCurveValuesStayInParameterRange()
        {
            var map = FullMap();
            var byId = map.Roles.Values.ToDictionary(p => p.Id, p => p);
            foreach (var (fileName, json) in BuildAll().Idle.Concat(BuildAll().Touch))
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                for (int c = 0; c < clip.CurveCount; c++)
                {
                    var p = byId[clip.Ids[c]];   // 커브 ID는 반드시 해석된 파라미터 중 하나(아니면 여기서 KeyNotFound로 실패)
                    for (int i = 0; i <= 60; i++)
                    {
                        float v = clip.Curves[c].Evaluate(clip.Length * i / 60f);
                        Assert.That(v, Is.InRange(p.Min - 1e-3f, p.Max + 1e-3f), $"{fileName} {p.Id} t={clip.Length * i / 60f:0.00}: {v}");
                    }
                }
            }
        }

        [Test]
        public void IdleClips_KeepASurvivalChannel()
        {
            // 시선이 켜져 있어도 살아 보여야 한다 — 대기 클립마다 시선 비소유 커브가 1개 이상(스펙 §4).
            foreach (var (fileName, json) in BuildAll().Idle)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.IsTrue(clip.Ids.Any(id => !Live2DParamResolverTests.LookOwned.Contains(id)),
                    fileName + ": 모든 커브가 시선 소유 — 시선이 켜지면 죽은 클립이 된다");
            }
        }

        [Test]
        public void Build_OnlyRequestedSlots()
        {
            var r = Live2DMotionCatalog.Build(FullMap(), new[] { EmotionSlots.Sad }, needIdle: false, needTouch: true);
            Assert.AreEqual(1, r.Expressions.Count);
            Assert.AreEqual(EmotionSlots.Sad, r.Expressions[0].slot);
            Assert.AreEqual(0, r.Idle.Count);
            Assert.AreEqual(2, r.Touch.Count);
        }

        [Test]
        public void Build_PoorModel_SkipsEmptyClipsWithNotes()
        {
            // 머리 기울임(HeadZ)만 있는 모델: 표정은 전부 건너뛰고, 모션은 HeadZ 커브가 있는 것만 생성된다.
            var ps = new List<Live2DParamDescriptor> { Live2DParamResolverTests.P("ParamAngleZ") };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: true);
            Assert.AreEqual(0, r.Expressions.Count);
            Assert.Greater(r.Notes.Count, 0);
            foreach (var (fileName, json) in r.Idle.Concat(r.Touch))
                Assert.Greater(MotionClipData.FromMotion3Json(json, fileName).CurveCount, 0, fileName);
        }

        [Test]
        public void Build_NothingResolved_EmptyResult()
        {
            var map = Live2DParamResolver.Resolve(new List<Live2DParamDescriptor>(), new string[0], new string[0]);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: true);
            Assert.IsTrue(r.IsEmpty);
            Assert.Greater(r.Notes.Count, 0);
        }

        [Test]
        public void Build_Deterministic()
        {
            var a = BuildAll(); var b = BuildAll();
            CollectionAssert.AreEqual(a.Expressions.Select(x => x.json).ToList(), b.Expressions.Select(x => x.json).ToList());
            CollectionAssert.AreEqual(a.Idle.Select(x => x.json).ToList(), b.Idle.Select(x => x.json).ToList());
            CollectionAssert.AreEqual(a.Touch.Select(x => x.json).ToList(), b.Touch.Select(x => x.json).ToList());
        }
    }
}
