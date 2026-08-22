using System.Linq;
using NUnit.Framework;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>Live2DOwnedParameters의 집합 불변식 + CharacterLoader 위임(기존 공개 이름) 확인.</summary>
    public class Live2DOwnedParametersTests
    {
        [Test]
        public void RuntimeOwned_IsUnionOfBlinkAndHarmonic_ExcludesLookAndMouth()
        {
            // RuntimeOwned는 "런타임이 덮어쓰거나 곱하는" 것만 — 깜빡임(Multiply)·하모닉(Override).
            // 립싱크는 Additive, 시선은 표정에서만 금지라 여기 없다(CharacterLoader.RuntimeOwnedParameterIds 주석).
            var m = new CharacterManifest();
            var info = new Model3Info { EyeBlinkIds = new[] { "Blink1" }, LipSyncIds = new[] { "Mouth1" } };
            var runtime = Live2DOwnedParameters.RuntimeOwnedParameterIds(m, info).ToList();

            foreach (var id in Live2DOwnedParameters.BlinkOwnedParameterIds(info)) Assert.That(runtime, Does.Contain(id));
            foreach (var id in Live2DOwnedParameters.HarmonicOwnedParameterIds(m)) Assert.That(runtime, Does.Contain(id));
            CollectionAssert.AreEquivalent(
                Live2DOwnedParameters.BlinkOwnedParameterIds(info).Concat(Live2DOwnedParameters.HarmonicOwnedParameterIds(m)).ToList(),
                runtime, "RuntimeOwned = Blink ∪ Harmonic (그 이상도 이하도 아니다)");
            foreach (var id in Live2DOwnedParameters.MouthOwnedParameterIds(m, info)) Assert.That(runtime, Does.Not.Contain(id));
            foreach (var id in Live2DOwnedParameters.LookOwnedParameterIds(m)) Assert.That(runtime, Does.Not.Contain(id));
        }

        [Test]
        public void DefaultGroups_AreDisjoint()
        {
            // 매니페스트·model3 지정이 없을 때의 기본 집합끼리는 서로소여야 한다 — 겹치면 한 파라미터를
            // 두 런타임 시스템이 매 프레임 다투게 된다(예: 깜빡임 Multiply × 호흡 Override).
            var m = new CharacterManifest();
            var info = new Model3Info();
            var look = Live2DOwnedParameters.LookOwnedParameterIds(m).ToList();
            var mouth = Live2DOwnedParameters.MouthOwnedParameterIds(m, info).ToList();
            var blink = Live2DOwnedParameters.BlinkOwnedParameterIds(info).ToList();
            var harmonic = Live2DOwnedParameters.HarmonicOwnedParameterIds(m).ToList();
            foreach (var set in new[] { look, mouth, blink, harmonic })
            {
                CollectionAssert.IsNotEmpty(set);
                CollectionAssert.AllItemsAreUnique(set);
            }
            foreach (var id in mouth) Assert.That(blink, Does.Not.Contain(id));
            foreach (var id in look) Assert.That(mouth, Does.Not.Contain(id));
            foreach (var id in look) Assert.That(blink, Does.Not.Contain(id));
            foreach (var id in look) Assert.That(harmonic, Does.Not.Contain(id));
            foreach (var id in mouth) Assert.That(harmonic, Does.Not.Contain(id));
            foreach (var id in blink) Assert.That(harmonic, Does.Not.Contain(id));
        }

        [Test]
        public void CharacterLoader_Aliases_DelegateToLive2DOwnedParameters()
        {
            // 기존 공개 이름(CharacterLoader.*)은 그대로 두고 새 클래스로 위임만 한다 — 소비자 호환.
            var m = new CharacterManifest { hasHarmonicParameters = true, harmonicParameters = new[] { "MyBreath" } };
            var info = new Model3Info { EyeBlinkIds = new[] { "B1", "B2" }, LipSyncIds = new[] { "M1" } };
            CollectionAssert.AreEqual(Live2DOwnedParameters.LookOwnedParameterIds(m).ToList(), CharacterLoader.LookOwnedParameterIds(m).ToList());
            CollectionAssert.AreEqual(Live2DOwnedParameters.MouthOwnedParameterIds(m, info).ToList(), CharacterLoader.MouthOwnedParameterIds(m, info).ToList());
            CollectionAssert.AreEqual(Live2DOwnedParameters.BlinkOwnedParameterIds(info).ToList(), CharacterLoader.BlinkOwnedParameterIds(info).ToList());
            CollectionAssert.AreEqual(Live2DOwnedParameters.HarmonicOwnedParameterIds(m).ToList(), CharacterLoader.HarmonicOwnedParameterIds(m).ToList());
            CollectionAssert.AreEqual(Live2DOwnedParameters.RuntimeOwnedParameterIds(m, info).ToList(), CharacterLoader.RuntimeOwnedParameterIds(m, info).ToList());
        }
    }
}
