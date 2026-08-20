using System.IO;
using NUnit.Framework;
using OpenMascotAI.Characters.Motion;

namespace OpenMascotAI.Characters.Tests
{
    public class MotionClipDataTests
    {
        public const string TinyMotion = @"{
  ""Version"": 3,
  ""Meta"": { ""Duration"": 2.0, ""Fps"": 30.0, ""Loop"": true, ""AreBeziersRestricted"": true, ""CurveCount"": 4, ""TotalSegmentCount"": 4, ""TotalPointCount"": 8, ""UserDataCount"": 0, ""TotalUserDataSize"": 0 },
  ""Curves"": [
    { ""Target"": ""Parameter"",   ""Id"": ""ParamAngleX"", ""Segments"": [0, 0, 0, 2, 1] },
    { ""Target"": ""PartOpacity"", ""Id"": ""PartArm"",     ""Segments"": [0, 1, 0, 2, 0], ""FadeInTime"": 0.5 },
    { ""Target"": ""Model"",       ""Id"": ""Opacity"",     ""Segments"": [0, 1, 0, 2, 1] },
    { ""Target"": ""Model"",       ""Id"": ""EyeBlink"",    ""Segments"": [0, 1, 0, 2, 1] }
  ]
}";

        [Test]
        public void FromMotion3Json_ParsesMetaCurvesAndKinds()
        {
            var clip = MotionClipData.FromMotion3Json(TinyMotion, "tiny");
            Assert.AreEqual("tiny", clip.Name);
            Assert.AreEqual(2f, clip.Length, 1e-5f);
            Assert.IsTrue(clip.Loop);
            Assert.AreEqual(1f, clip.FadeInTime, 1e-5f);    // Meta 미지정 → SDK 기본 1.0
            Assert.AreEqual(1f, clip.FadeOutTime, 1e-5f);
            Assert.AreEqual(4, clip.CurveCount);
            Assert.AreEqual(MotionCurveKind.Parameter, clip.Kinds[0]);
            Assert.AreEqual(MotionCurveKind.PartOpacity, clip.Kinds[1]);
            Assert.AreEqual(MotionCurveKind.ModelOpacity, clip.Kinds[2]);
            Assert.AreEqual(MotionCurveKind.Ignored, clip.Kinds[3]);   // EyeBlink는 무시(스펙 §5.1)
            Assert.AreEqual(0.5f, clip.Curves[0].Evaluate(1f), 1e-4f);  // 선형 0→1
            Assert.AreEqual(-1f, clip.FadeIns[0]);
            Assert.AreEqual(0.5f, clip.FadeIns[1], 1e-5f);
            Assert.AreEqual(-1f, clip.FadeOuts[1]);
        }

        [Test]
        public void FromMotion3Json_Garbage_ReturnsNull()
        {
            Assert.IsNull(MotionClipData.FromMotion3Json("", "x"));
        }

        [Test]
        public void FromMotion3Json_ZeroDuration_ReturnsNull()
        {
            // 길이 0이면 루프 재생 시 elapsed % Length 가 NaN → 애초에 거부한다.
            var json = TinyMotion.Replace(@"""Duration"": 2.0", @"""Duration"": 0");
            Assert.IsNull(MotionClipData.FromMotion3Json(json, "zero"));
        }

        [Test]
        public void FromMotion3Json_MalformedSegments_ReturnsNull()
        {
            // 세그먼트 변환은 잘린 배열/미지 세그먼트 타입에서 예외를 던진다 → 클립 전체를 버린다.
            var json = TinyMotion.Replace(@"""Segments"": [0, 0, 0, 2, 1]", @"""Segments"": [0]");
            Assert.IsNull(MotionClipData.FromMotion3Json(json, "broken"));
        }

        [Test]
        public void Lucia_Motion1_MatchesMotion3Meta()
        {
            LuciaPack.RequireOrIgnore();
            var clip = MotionClipData.FromMotion3Json(File.ReadAllText(Path.Combine(LuciaPack.Dir, "motion1.motion3.json")), "motion1");
            // .fade.asset의 6.07은 animationClip.length(최종 키 6.07); 재생 길이는 Animator stopTime과 같은 Meta.Duration 6.067
            Assert.AreEqual(6.067f, clip.Length, 1e-3f);
            Assert.AreEqual(1f, clip.FadeInTime, 1e-5f);         // FadeInTime: 1
            Assert.AreEqual(1f, clip.FadeOutTime, 1e-5f);        // FadeOutTime: 1
            Assert.IsTrue(clip.Loop);
            Assert.Greater(clip.CurveCount, 100);
        }
    }
}
