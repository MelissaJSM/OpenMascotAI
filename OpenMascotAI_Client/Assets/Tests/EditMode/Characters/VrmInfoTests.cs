using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using ProjectLucia.Characters.Vrm;

namespace ProjectLucia.Characters.Tests
{
    public static class RadDollPack
    {
        public static string Path => System.IO.Path.Combine(LuciaPack.PackRoot, "RadDoll", "RadDollV3_VRM.vrm");
        public static void RequireOrIgnore()
        {
            if (!File.Exists(Path)) Assert.Ignore("CharacterPacks/RadDoll/RadDollV3_VRM.vrm 없음(테스트 전용 자산) — 건너뜀");
        }
    }

    /// <summary>테스트용 최소 GLB — JSON 청크만 있는 컨테이너(바이너리 청크 없음).</summary>
    public static class GlbBuilder
    {
        public static byte[] FromJson(string json)
        {
            var body = Encoding.UTF8.GetBytes(json);
            int pad = (4 - body.Length % 4) % 4;
            var chunk = new byte[body.Length + pad];
            System.Array.Copy(body, chunk, body.Length);
            for (int i = body.Length; i < chunk.Length; i++) chunk[i] = 0x20;   // 스펙: JSON 청크 패딩은 공백
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write(0x46546C67u);              // "glTF"
            w.Write(2u);
            w.Write((uint)(12 + 8 + chunk.Length));
            w.Write((uint)chunk.Length);
            w.Write(0x4E4F534Au);              // "JSON"
            w.Write(chunk);
            w.Flush();
            return ms.ToArray();
        }
    }

    public class VrmInfoTests
    {
        [Test]
        public void Vrm0_ReadsPresetsNormalizedTo10Names_AndCustom()
        {
            var json = "{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"VRM\"],\"extensions\":{\"VRM\":{" +
                       "\"specVersion\":\"0.0\",\"meta\":{\"title\":\"Doll\",\"author\":\"A\",\"licenseName\":\"Redistribution_Prohibited\"}," +
                       "\"humanoid\":{\"humanBones\":[{\"bone\":\"hips\"},{\"bone\":\"head\"}]}," +
                       "\"blendShapeMaster\":{\"blendShapeGroups\":[{\"name\":\"Joy\",\"presetName\":\"joy\"},{\"name\":\"A\",\"presetName\":\"a\"}," +
                       "{\"name\":\"Blink_L\",\"presetName\":\"blink_l\"},{\"name\":\"Wink\",\"presetName\":\"unknown\"},{\"name\":\"Fun\",\"presetName\":\"unknown\"}]}," +
                       "\"secondaryAnimation\":{\"boneGroups\":[{},{}]}}}}";
            var info = VrmInfo.FromBytes(GlbBuilder.FromJson(json));
            Assert.IsNotNull(info);
            Assert.IsTrue(info.IsVrm0);
            Assert.AreEqual("Doll", info.Title);
            Assert.AreEqual("A", info.Author);
            Assert.AreEqual(2, info.HumanBoneCount);
            Assert.AreEqual(2, info.SpringBoneGroupCount);
            CollectionAssert.AreEquivalent(new[] { "happy", "aa", "blinkLeft", "Wink", "relaxed" }, info.ExpressionKeys);
            Assert.IsTrue(info.HasExpression("happy")); Assert.IsFalse(info.HasExpression("sad"));
        }

        [Test]
        public void Vrm1_ReadsPresetObjectKeys_AndCustomNames()
        {
            var json = "{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"VRMC_vrm\"],\"extensions\":{\"VRMC_vrm\":{" +
                       "\"specVersion\":\"1.0\",\"meta\":{\"name\":\"One\",\"authors\":[\"X\",\"Y\"]}," +
                       "\"humanoid\":{\"humanBones\":{\"hips\":{\"node\":1},\"spine\":{\"node\":2},\"head\":{\"node\":3}}}," +
                       "\"expressions\":{\"preset\":{\"happy\":{},\"blink\":{}},\"custom\":{\"Wink\":{}}}}," +
                       "\"VRMC_springBone\":{\"springs\":[{},{},{}]}}}";
            var info = VrmInfo.FromBytes(GlbBuilder.FromJson(json));
            Assert.IsFalse(info.IsVrm0);
            Assert.AreEqual("One", info.Title);
            Assert.AreEqual("X", info.Author);
            Assert.AreEqual(3, info.HumanBoneCount);
            Assert.AreEqual(3, info.SpringBoneGroupCount);
            CollectionAssert.AreEquivalent(new[] { "happy", "blink", "Wink" }, info.ExpressionKeys);
        }

        [Test]
        public void NotVrm_ReturnsNull()
        {
            Assert.IsNull(VrmInfo.FromBytes(GlbBuilder.FromJson("{\"asset\":{\"version\":\"2.0\"}}")));   // VRM 확장 없음
            Assert.IsNull(VrmInfo.FromBytes(new byte[] { 1, 2, 3 }));                                       // 헤더 아님
            Assert.IsNull(VrmInfo.FromBytes(null));
        }

        [Test]
        public void RadDoll_IfPresent_ReadsSeventeenKeys()
        {
            RadDollPack.RequireOrIgnore();
            var info = VrmInfo.FromFile(RadDollPack.Path);
            Assert.IsNotNull(info);
            Assert.IsTrue(info.IsVrm0);
            Assert.AreEqual("RadDollV3", info.Title);
            Assert.AreEqual(17, info.ExpressionKeys.Count);
            Assert.IsTrue(info.HasExpression("happy") && info.HasExpression("sad") && info.HasExpression("angry") && info.HasExpression("relaxed"));
            Assert.AreEqual(29, info.HumanBoneCount);
            Assert.AreEqual(5, info.SpringBoneGroupCount);
        }
    }
}
