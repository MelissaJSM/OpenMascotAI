using System.IO;
using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class Model3ReaderTests
    {
        public const string StandardJson = @"{
  ""Version"": 3,
  ""FileReferences"": {
    ""Moc"": ""Hiyori.moc3"",
    ""Textures"": [""Hiyori.2048/texture_00.png"", ""Hiyori.2048/texture_01.png""],
    ""Physics"": ""Hiyori.physics3.json"",
    ""DisplayInfo"": ""Hiyori.cdi3.json"",
    ""Expressions"": [ { ""Name"": ""smile"", ""File"": ""expressions/smile.exp3.json"" }, { ""Name"": ""angry"", ""File"": ""expressions/angry.exp3.json"" } ],
    ""Motions"": {
      ""Idle"": [ { ""File"": ""motions/idle_01.motion3.json"" }, { ""File"": ""motions/idle_02.motion3.json"" } ],
      ""TapBody"": [ { ""File"": ""motions/tap_01.motion3.json"" } ],
      ""Tap@Head"": [ { ""File"": ""motions/head_01.motion3.json"" } ]
    }
  },
  ""Groups"": [
    { ""Target"": ""Parameter"", ""Name"": ""LipSync"", ""Ids"": [""ParamMouthOpenY""] },
    { ""Target"": ""Parameter"", ""Name"": ""EyeBlink"", ""Ids"": [""ParamEyeLOpen"", ""ParamEyeROpen""] }
  ],
  ""HitAreas"": [ { ""Name"": ""Head"", ""Id"": ""HitAreaHead"" }, { ""Name"": ""Body"", ""Id"": ""HitAreaBody"" } ]
}";

        [Test]
        public void FromJson_ReadsStandardModel3()
        {
            var info = Model3Reader.FromJson(StandardJson);
            Assert.AreEqual("Hiyori.moc3", info.Moc);
            Assert.AreEqual(2, info.Textures.Length);
            Assert.AreEqual(2, info.Expressions.Count);
            Assert.AreEqual("smile", info.Expressions[0].Name);
            Assert.AreEqual("expressions/smile.exp3.json", info.Expressions[0].File);
            Assert.AreEqual(3, info.MotionGroups.Count);
            Assert.AreEqual("Idle", info.MotionGroups[0].Name);
            CollectionAssert.AreEqual(new[] { "motions/idle_01.motion3.json", "motions/idle_02.motion3.json" }, info.MotionGroups[0].Files);
            Assert.AreEqual("Tap@Head", info.MotionGroups[2].Name);
            Assert.AreEqual(2, info.HitAreas.Count);
            Assert.AreEqual("HitAreaHead", info.HitAreas[0].Id);
            CollectionAssert.AreEqual(new[] { "ParamMouthOpenY" }, info.LipSyncIds);
            CollectionAssert.AreEqual(new[] { "ParamEyeLOpen", "ParamEyeROpen" }, info.EyeBlinkIds);
        }

        [Test]
        public void FromJson_LuciaStyle_NoMotionsNoExpressions_GivesEmptyLists()
        {
            LuciaPack.RequireOrIgnore();
            var info = Model3Reader.FromFile(Path.Combine(LuciaPack.Dir, "멜리사3.model3.json"));
            Assert.AreEqual("멜리사3.moc3", info.Moc);
            Assert.AreEqual(0, info.Expressions.Count);
            Assert.AreEqual(0, info.MotionGroups.Count);
            Assert.AreEqual(0, info.HitAreas.Count);
            Assert.AreEqual(0, info.LipSyncIds.Length);
            CollectionAssert.AreEqual(new[] { "ParamEyeLOpen", "ParamEyeROpen" }, info.EyeBlinkIds);
        }

        [Test]
        public void FromJson_Garbage_ReturnsNull()
        {
            Assert.IsNull(Model3Reader.FromJson("{ nope"));
            Assert.IsNull(Model3Reader.FromJson(""));
            Assert.IsNull(Model3Reader.FromJson("{}"));
            Assert.IsNull(Model3Reader.FromJson("[1,2,3]"));
        }

        [Test]
        public void FromJson_HitArea_NoName_FallsBackToId()
        {
            const string json = @"{
  ""Version"": 3,
  ""FileReferences"": { ""Moc"": ""m.moc3"" },
  ""HitAreas"": [ { ""Id"": ""HitAreaHead"" } ]
}";
            var info = Model3Reader.FromJson(json);
            Assert.AreEqual(1, info.HitAreas.Count);
            Assert.AreEqual("HitAreaHead", info.HitAreas[0].Name);
        }
    }
}
