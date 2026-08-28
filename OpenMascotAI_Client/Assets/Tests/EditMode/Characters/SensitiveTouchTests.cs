using NUnit.Framework;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>민감 부위 터치(스펙 2026-08-28) — 그룹 어휘·우선순위·에스컬레이션·단계 픽 계약.</summary>
    public class SensitiveTouchTests
    {
        [Test]
        public void BoneGroups_HaveSensitiveTokensAndFolders()
        {
            Assert.Contains(VrmBoneGroups.Chest, VrmBoneGroups.All);
            Assert.Contains(VrmBoneGroups.LowerBody, VrmBoneGroups.All);
            Assert.AreEqual("chest", VrmBoneGroups.TouchFolderOf(VrmBoneGroups.Chest));
            Assert.AreEqual("lower", VrmBoneGroups.TouchFolderOf(VrmBoneGroups.LowerBody));
            Assert.IsTrue(VrmBoneGroups.IsSensitiveFolder("chest"));
            Assert.IsTrue(VrmBoneGroups.IsSensitiveFolder("lower"));
            Assert.IsFalse(VrmBoneGroups.IsSensitiveFolder("body"));
            // 민감 클립은 중앙 저작 — 미러링 대상이 아니다
            Assert.IsFalse(VrmBoneGroups.ShouldMirrorTouch("chest", "RightArm"));
            Assert.IsFalse(VrmBoneGroups.ShouldMirrorTouch("lower", "RightLeg"));
        }

        [Test]
        public void HitPriority_SensitiveBeatsBodyEvenWhenFarther()
        {
            // 세부(민감) 콜라이더는 몸통 캡슐 안에 겹쳐 있다 — 거리가 조금 멀어도 세부가 이겨야 한다
            Assert.IsTrue(VrmBoneGroups.HitBeats(VrmBoneGroups.Chest, 1.02f, VrmBoneGroups.Body, 1.00f));
            Assert.IsFalse(VrmBoneGroups.HitBeats(VrmBoneGroups.Body, 1.00f, VrmBoneGroups.Chest, 1.02f));
            // 같은 우선순위끼리는 가까운 쪽
            Assert.IsTrue(VrmBoneGroups.HitBeats(VrmBoneGroups.Head, 0.9f, VrmBoneGroups.Body, 1.0f));
            Assert.IsFalse(VrmBoneGroups.HitBeats(VrmBoneGroups.Body, 1.1f, VrmBoneGroups.Head, 0.9f));
            // 첫 히트(비교 대상 없음)
            Assert.IsTrue(VrmBoneGroups.HitBeats(VrmBoneGroups.Body, 1.0f, null, float.MaxValue));
        }

        [Test]
        public void ColliderSpecs_ContainChestAndLowerBodySpheres()
        {
            bool chest = false, lower = false;
            foreach (var s in VrmBoneGroups.Colliders)
            {
                if (s.Group == VrmBoneGroups.Chest && s.To == HumanBodyBones.LastBone) chest = true;
                if (s.Group == VrmBoneGroups.LowerBody && s.From == HumanBodyBones.Hips && s.To == HumanBodyBones.LastBone) lower = true;
            }
            Assert.IsTrue(chest, "Chest 구 콜라이더 스펙 없음");
            Assert.IsTrue(lower, "LowerBody 구 콜라이더 스펙 없음");
        }

        [Test]
        public void Escalation_StagesRiseAndClampAndReset()
        {
            var e = new TouchEscalation();
            Assert.AreEqual(0, e.OnTouch("chest", 100f));   // 첫 터치
            Assert.AreEqual(1, e.OnTouch("chest", 103f));   // 10초 내 반복
            Assert.AreEqual(2, e.OnTouch("chest", 106f));
            Assert.AreEqual(2, e.OnTouch("chest", 109f));   // 상한 유지
            Assert.AreEqual(0, e.OnTouch("chest", 120f));   // 마지막(109) + 10초 초과 → 리셋
        }

        [Test]
        public void Escalation_GroupsAreIndependentAndClearable()
        {
            var e = new TouchEscalation();
            e.OnTouch("chest", 100f);
            Assert.AreEqual(0, e.OnTouch("lower", 101f), "그룹별 독립 카운트");
            Assert.AreEqual(1, e.OnTouch("chest", 102f));
            e.Clear();
            Assert.AreEqual(0, e.OnTouch("chest", 103f), "Clear 후 처음부터");
        }
    }
}
