using NUnit.Framework;
using ProjectLucia.Characters.Vrm.Motion;
using ProjectLucia.Vrma;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    /// <summary>
    /// 좌우 대칭 반사(터치 클립은 전부 "왼쪽을 만졌다" 기준으로 저작되고, 오른쪽 접촉 시 런타임이 뒤집는다).
    /// 리그 축 규약: 정면 +Z, 왼쪽 −X(VrmaExporter.Skeleton) → 거울면은 YZ 평면 → 회전은 (x, −y, −z, w).
    /// </summary>
    public class VrmBoneMirrorTests
    {
        static void AssertSameRotation(Quaternion expected, Quaternion actual, string msg)
            => Assert.Less(Quaternion.Angle(expected, actual), 0.01f, msg + " (기대 " + expected.eulerAngles + " / 실제 " + actual.eulerAngles + ")");

        [Test]
        public void MirrorBone_SwapsArmsLegsAndFingers()
        {
            Assert.AreEqual(HumanBodyBones.RightUpperArm, VrmBoneMirror.MirrorBone(HumanBodyBones.LeftUpperArm));
            Assert.AreEqual(HumanBodyBones.LeftLowerArm, VrmBoneMirror.MirrorBone(HumanBodyBones.RightLowerArm));
            Assert.AreEqual(HumanBodyBones.RightShoulder, VrmBoneMirror.MirrorBone(HumanBodyBones.LeftShoulder));
            Assert.AreEqual(HumanBodyBones.RightHand, VrmBoneMirror.MirrorBone(HumanBodyBones.LeftHand));
            Assert.AreEqual(HumanBodyBones.RightUpperLeg, VrmBoneMirror.MirrorBone(HumanBodyBones.LeftUpperLeg));
            Assert.AreEqual(HumanBodyBones.LeftLowerLeg, VrmBoneMirror.MirrorBone(HumanBodyBones.RightLowerLeg));
            Assert.AreEqual(HumanBodyBones.RightFoot, VrmBoneMirror.MirrorBone(HumanBodyBones.LeftFoot));
            Assert.AreEqual(HumanBodyBones.RightToes, VrmBoneMirror.MirrorBone(HumanBodyBones.LeftToes));
            Assert.AreEqual(HumanBodyBones.RightIndexProximal, VrmBoneMirror.MirrorBone(HumanBodyBones.LeftIndexProximal));
            Assert.AreEqual(HumanBodyBones.LeftThumbDistal, VrmBoneMirror.MirrorBone(HumanBodyBones.RightThumbDistal));
            Assert.AreEqual(HumanBodyBones.RightEye, VrmBoneMirror.MirrorBone(HumanBodyBones.LeftEye));
        }

        [Test]
        public void MirrorBone_LeavesCentreBonesAlone()
        {
            foreach (var b in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest,
                                      HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head, HumanBodyBones.Jaw })
                Assert.AreEqual(b, VrmBoneMirror.MirrorBone(b), b.ToString());
        }

        [Test]
        public void MirrorBone_IsItsOwnInverse_ForEveryBone()
        {
            for (int i = 0; i <= (int)HumanBodyBones.LastBone; i++)
            {
                var b = (HumanBodyBones)i;
                Assert.AreEqual(b, VrmBoneMirror.MirrorBone(VrmBoneMirror.MirrorBone(b)), b.ToString());
            }
        }

        [Test]
        public void MirrorRotation_KeepsPitch_FlipsYawAndRoll()
        {
            AssertSameRotation(Quaternion.Euler(25f, 0f, 0f), VrmBoneMirror.MirrorRotation(Quaternion.Euler(25f, 0f, 0f)), "순수 피치는 그대로");
            AssertSameRotation(Quaternion.Euler(0f, -30f, 0f), VrmBoneMirror.MirrorRotation(Quaternion.Euler(0f, 30f, 0f)), "요 반전");
            AssertSameRotation(Quaternion.Euler(0f, 0f, -62f), VrmBoneMirror.MirrorRotation(Quaternion.Euler(0f, 0f, 62f)), "롤 반전");
            AssertSameRotation(Quaternion.Euler(10f, -20f, -30f), VrmBoneMirror.MirrorRotation(Quaternion.Euler(10f, 20f, 30f)), "복합 회전");
        }

        [Test]
        public void MirrorRotation_IsItsOwnInverse()
        {
            var q = Quaternion.Euler(13f, -47f, 71f);
            AssertSameRotation(q, VrmBoneMirror.MirrorRotation(VrmBoneMirror.MirrorRotation(q)), "두 번 뒤집으면 원래대로");
        }

        /// <summary>
        /// 부호 규약의 실물 검증: 안식 자세(왼팔 roll +62·오른팔 −62)를 통째로 미러링하면 다시 같은 안식 자세가 나와야 한다.
        /// 나오지 않으면 (x, −y, −z, w)가 이 리그의 거울면과 맞지 않는다는 뜻이다.
        /// </summary>
        [Test]
        public void MirroringTheRestPose_ReproducesTheRestPose()
        {
            var rest = VrmaPose.Rest();
            int checkedBones = 0;
            foreach (var kv in rest.Rotations)
            {
                var target = VrmBoneMirror.MirrorBone(kv.Key);
                var expected = Quaternion.Euler(rest.Get(target));
                var mirrored = VrmBoneMirror.MirrorRotation(Quaternion.Euler(kv.Value));
                AssertSameRotation(expected, mirrored, kv.Key + " → " + target);
                checkedBones++;
            }
            Assert.AreEqual(4, checkedBones, "안식 자세는 팔 4본");
        }
    }
}
