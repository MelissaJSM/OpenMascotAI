using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class VrmAutoMapperTests
    {
        static VrmInfo Info(params string[] keys)
        {
            var i = new VrmInfo { Title = "T" };
            i.ExpressionKeys.AddRange(keys);
            return i;
        }

        [Test]
        public void BoneGroups_Tokens_CoverExpectedBones()
        {
            // 민감 그룹 추가(2026-08-28)로 8개
            CollectionAssert.AreEqual(new[] { "Head", "Body", "LeftArm", "RightArm", "LeftLeg", "RightLeg", "Chest", "LowerBody" }, VrmBoneGroups.All);
            Assert.AreEqual("Head", VrmBoneGroups.GroupOf(HumanBodyBones.Head));
            Assert.AreEqual("Head", VrmBoneGroups.GroupOf(HumanBodyBones.Neck));
            Assert.AreEqual("Body", VrmBoneGroups.GroupOf(HumanBodyBones.Chest));
            Assert.AreEqual("LeftArm", VrmBoneGroups.GroupOf(HumanBodyBones.LeftHand));
            Assert.AreEqual("RightLeg", VrmBoneGroups.GroupOf(HumanBodyBones.RightFoot));
            Assert.IsNull(VrmBoneGroups.GroupOf(HumanBodyBones.LeftEye));
        }

        [Test]
        public void BuildVrm_MapsPresetSlots_LoadingEmpty_EightGroups()
        {
            var m = CharacterAutoMapper.BuildVrm(Info("happy", "angry", "sad", "relaxed", "aa", "blink"), "doll.vrm", new[] { "doll.vrm" }, "Doll");
            Assert.AreEqual(CharacterKind.Vrm, m.Kind);
            Assert.AreEqual("doll.vrm", m.vrm);
            Assert.AreEqual("", m.model3);
            Assert.AreEqual("Doll", m.displayName);
            Assert.AreEqual("happy", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("sad", m.ExpressionFor(EmotionSlots.Sad));
            Assert.AreEqual("angry", m.ExpressionFor(EmotionSlots.Angry));
            Assert.AreEqual(VrmSyntheticExpressions.LoadingKey, m.ExpressionFor(EmotionSlots.Loading));   // 로딩은 합성 표정(2026-08-22)
            Assert.AreEqual(8, m.partGroups.Length);   // 민감 그룹 추가(2026-08-28)로 8개
            Assert.AreEqual("Head", m.partGroups[0].name);
            CollectionAssert.AreEqual(new[] { "Head" }, m.partGroups[0].bones);
            Assert.IsTrue(m.partGroups.All(g => g.motions.Length == 0 && g.drawableIdPrefixes.Length == 0));
            Assert.AreEqual(0, m.idleMotions.Length); Assert.AreEqual(0, m.touchMotions.Length);
        }

        [Test]
        public void BuildVrm_MissingPreset_LeavesSlotEmpty()
        {
            var m = CharacterAutoMapper.BuildVrm(Info("happy"), "d.vrm", new[] { "d.vrm" }, "D");
            Assert.AreEqual("happy", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Sad));
        }

        [Test]
        public void BuildVrm_ClassifiesVrmaByFileName()
        {
            var files = new[] { "d.vrm", "idle_01.vrma", "Wait2.vrma", "tap_head.vrma", "터치.vrma", "dance.vrma", "readme.txt" };
            var m = CharacterAutoMapper.BuildVrm(Info(), "d.vrm", files, "D");
            CollectionAssert.AreEquivalent(new[] { "idle_01.vrma", "Wait2.vrma", "dance.vrma" }, m.idleMotions);   // 그 외 → idle
            CollectionAssert.AreEquivalent(new[] { "tap_head.vrma", "터치.vrma" }, m.touchMotions);
        }

        [Test]
        public void BuildVrm_NullInfo_StillProducesValidManifest()
        {
            var m = CharacterAutoMapper.BuildVrm(null, "d.vrm", null, "");
            Assert.AreEqual(CharacterKind.Vrm, m.Kind);
            Assert.AreEqual(8, m.partGroups.Length);   // 민감 그룹 추가(2026-08-28)로 8개
        }
    }
}
