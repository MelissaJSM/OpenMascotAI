using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class VrmManifestTests
    {
        [Test]
        public void Defaults_SchemaV2_TypeEmptyMeansLive2D()
        {
            var m = new CharacterManifest();
            Assert.AreEqual(2, CharacterManifest.CurrentSchemaVersion);
            Assert.AreEqual(2, m.schemaVersion);
            Assert.AreEqual("", m.type);
            Assert.AreEqual(CharacterKind.Live2D, m.Kind);
        }

        [Test]
        public void V1Json_WithoutType_IsLive2D_AndRoundTripsVrmFields()
        {
            var v1 = CharacterManifest.FromJson("{\"schemaVersion\":1,\"displayName\":\"L\",\"model3\":\"a.model3.json\"}");
            Assert.AreEqual(CharacterKind.Live2D, v1.Kind);
            Assert.AreEqual("", v1.vrm);

            var m = new CharacterManifest { displayName = "D", vrm = "doll.vrm" };
            m.Kind = CharacterKind.Vrm;
            m.SetExpression(EmotionSlots.Happy, "happy");
            m.partGroups = new[] { new PartGroup { name = "Head", bones = new[] { "Head" } } };
            var back = CharacterManifest.FromJson(m.ToJson());
            Assert.AreEqual(CharacterKind.Vrm, back.Kind);
            Assert.AreEqual("Vrm", back.type);
            Assert.AreEqual("doll.vrm", back.vrm);
            Assert.AreEqual("happy", back.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("Head", back.partGroups[0].bones[0]);
            Assert.AreEqual(0, back.partGroups[0].drawableIdPrefixes.Length);   // null 배열 정규화
        }

        [Test]
        public void Kind_ParsesCaseInsensitive_UnknownFallsBackToLive2D()
        {
            Assert.AreEqual(CharacterKind.Vrm, CharacterManifest.FromJson("{\"type\":\"vrm\"}").Kind);
            Assert.AreEqual(CharacterKind.Live2D, CharacterManifest.FromJson("{\"type\":\"live2d\"}").Kind);
            Assert.AreEqual(CharacterKind.Live2D, CharacterManifest.FromJson("{\"type\":\"gltf\"}").Kind);
        }

        [Test]
        public void Validate_Vrm_RequiresVrmFile_DoesNotFileCheckExpressionKeys_FiltersVrma()
        {
            var m = new CharacterManifest { vrm = "doll.vrm", idleMotions = new[] { "idle.vrma", "missing.vrma" } };
            m.Kind = CharacterKind.Vrm;
            m.SetExpression(EmotionSlots.Happy, "happy");   // 파일이 아니라 키 — 존재 검사 대상 아님
            var r = m.Validate(f => f == "doll.vrm" || f == "idle.vrma");
            Assert.IsFalse(r.Fatal);
            Assert.AreEqual("happy", m.ExpressionFor(EmotionSlots.Happy));
            CollectionAssert.AreEqual(new[] { "idle.vrma" }, m.idleMotions);
            Assert.AreEqual(1, r.Warnings.Count);

            var missing = new CharacterManifest { vrm = "gone.vrm" };
            missing.Kind = CharacterKind.Vrm;
            Assert.IsTrue(missing.Validate(f => false).Fatal);
        }

        [Test]
        public void Validate_Live2D_UnchangedBehaviour()
        {
            var m = new CharacterManifest { model3 = "a.model3.json" };
            m.SetExpression(EmotionSlots.Happy, "h.exp3.json");
            var r = m.Validate(f => f == "a.model3.json");
            Assert.IsFalse(r.Fatal);
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Happy));   // 파일 없음 → 비움(기존 규칙)
        }
    }
}
