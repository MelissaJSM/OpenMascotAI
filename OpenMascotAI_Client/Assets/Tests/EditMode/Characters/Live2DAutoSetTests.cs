using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DAutoSetTests
    {
        [Test]
        public void DisplayNamesFromJson_ParsesCdi3()
        {
            const string cdi3 = @"{""Version"":3,""Parameters"":[
                {""Id"":""Param1"",""GroupId"":"""",""Name"":""머리 좌우""},
                {""Id"":""Param2"",""GroupId"":"""",""Name"":""呼吸""}]}";
            var d = Live2DAutoSet.DisplayNamesFromJson(cdi3);
            Assert.AreEqual("머리 좌우", d["Param1"]);
            Assert.AreEqual("呼吸", d["Param2"]);
        }

        [Test]
        public void DisplayNamesFromJson_GarbageOrEmpty_ReturnsEmpty()
        {
            Assert.AreEqual(0, Live2DAutoSet.DisplayNamesFromJson(null).Count);
            Assert.AreEqual(0, Live2DAutoSet.DisplayNamesFromJson("").Count);
            Assert.AreEqual(0, Live2DAutoSet.DisplayNamesFromJson("not json at all").Count);
        }

        static Live2DAutoSetResult SampleResult()
        {
            var r = new Live2DAutoSetResult();
            r.Expressions.Add((EmotionSlots.Happy, "oma_happy.exp3.json", "{}"));
            r.Expressions.Add((EmotionSlots.Sad, "oma_sad.exp3.json", "{}"));
            r.Idle.Add(("oma_idle_breath.motion3.json", "{}"));
            r.Touch.Add(("oma_touch_startle.motion3.json", "{}"));
            return r;
        }

        [Test]
        public void Apply_FillsOnlyEmptySlots()
        {
            var m = new CharacterManifest();
            m.SetExpression(EmotionSlots.Happy, "artist/original.exp3.json");   // 원작자 자산 — 건드리면 안 된다
            m.idleMotions = new[] { "artist/idle.motion3.json" };
            var summary = Live2DAutoSet.Apply(m, SampleResult(), "");
            Assert.AreEqual("artist/original.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("oma_sad.exp3.json", m.ExpressionFor(EmotionSlots.Sad));
            CollectionAssert.AreEqual(new[] { "artist/idle.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_startle.motion3.json" }, m.touchMotions);
            Assert.Greater(summary.Count, 0);
        }

        [Test]
        public void Apply_PrefixesModel3BaseDir()
        {
            var m = new CharacterManifest();
            Live2DAutoSet.Apply(m, SampleResult(), "live2d/");
            Assert.AreEqual("live2d/oma_happy.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("live2d/oma_idle_breath.motion3.json", m.idleMotions[0]);
        }

        [Test]
        public void WriteAll_WritesValidFiles_PrunesInvalid()
        {
            var dir = Path.Combine(Path.GetTempPath(), "oma_autoset_test_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                // 유효한 표정 1 + 무효(빈 JSON) 표정 1 + 유효 모션 1 + 무효 모션 1
                var valid = Live2DCurveWriter.ExpressionJson(new List<(string, float)> { ("ParamMouthForm", 1f) });
                var seg = Live2DCurveWriter.ToSegments(new List<UnityEngine.Vector2>
                    { new UnityEngine.Vector2(0f, 0f), new UnityEngine.Vector2(1f, 5f), new UnityEngine.Vector2(2f, 0f) }, -30f, 30f);
                var validMotion = Live2DCurveWriter.MotionJson(2f, true, 1f, new List<(string, float[])> { ("ParamAngleZ", seg) });

                var r = new Live2DAutoSetResult();
                r.Expressions.Add((EmotionSlots.Happy, "oma_happy.exp3.json", valid));
                r.Expressions.Add((EmotionSlots.Sad, "oma_sad.exp3.json", "{}"));
                r.Idle.Add(("oma_idle_breath.motion3.json", validMotion));
                r.Idle.Add(("oma_idle_sway.motion3.json", "broken"));

                Live2DAutoSet.WriteAll(dir, r);

                Assert.IsTrue(File.Exists(Path.Combine(dir, "oma_happy.exp3.json")));
                Assert.IsTrue(File.Exists(Path.Combine(dir, "oma_idle_breath.motion3.json")));
                Assert.IsFalse(File.Exists(Path.Combine(dir, "oma_sad.exp3.json")), "무효 표정이 기록됐다");
                Assert.IsFalse(File.Exists(Path.Combine(dir, "oma_idle_sway.motion3.json")), "무효 모션이 기록됐다");
                // 무효 항목은 결과에서도 빠져 매핑에 연결되지 않는다
                Assert.AreEqual(1, r.Expressions.Count);
                Assert.AreEqual(1, r.Idle.Count);
                Assert.AreEqual(2, r.Notes.Count);
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
