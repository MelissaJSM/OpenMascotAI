// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/Motion/VrmBoneMirror.cs
// VRMA 클립 좌우 반전용 순수 헬퍼 — 본 이름 Left↔Right 교환과 YZ 평면 회전 반사. VrmDriver.ApplyMotions가 layer.Mirror일 때 쓴다.
// 반전 여부 판단은 여기 없고 VrmBoneGroups.ShouldMirrorTouch에 있다.
// EN: Pure helpers for mirrored VRMA playback — swap Left/Right humanoid bones and reflect rotations across the YZ plane.
//     Used by VrmDriver.ApplyMotions when a layer is flagged Mirror; the decision lives in VrmBoneGroups.ShouldMirrorTouch.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm.Motion
{
    /// <summary>
    /// 좌우 반전(스펙 §6). 기본 세트의 touch/arm·touch/leg 클립은 전부 "<b>왼쪽</b> 팔·다리를 만졌다"를 기준으로
    /// 저작돼 있고, 오른쪽을 만졌을 때는 런타임이 이 반사를 걸어 같은 클립을 뒤집어 재생한다.
    ///
    /// 리그 축 규약(VrmaExporter.Skeleton / VrmDriver): 모델 정면 +Z, 왼쪽 −X, 위 +Y.
    /// 좌우 거울면은 YZ 평면(x → −x)이고, 그 반사로 옮긴 회전은 축 (ax, ay, az) → (ax, −ay, −az)·같은 각 —
    /// 쿼터니언으로는 (x, −y, −z, w)다. 즉 피치(X축 회전)는 그대로, 요·롤은 부호가 뒤집힌다.
    /// 안식 자세(왼팔 roll +62 / 오른팔 −62)를 통째로 미러링하면 다시 안식 자세가 나오는 것으로 검증한다.
    /// </summary>
    public static class VrmBoneMirror
    {
        // (int)bone → 반대쪽 본. 이름 파싱은 1회만 하고 이후엔 배열 조회.
        static readonly HumanBodyBones[] Swapped = BuildMap();

        /// <summary>HumanBodyBones 전체를 돌며 이름 접두사 Left/Right를 바꿔 반대쪽 본을 찾는다. 짝이 없으면 자기 자신.</summary>
        static HumanBodyBones[] BuildMap()
        {
            int n = (int)HumanBodyBones.LastBone;
            var map = new HumanBodyBones[n];
            for (int i = 0; i < n; i++)
            {
                var bone = (HumanBodyBones)i;
                var name = bone.ToString();
                string other =
                    name.StartsWith("Left", StringComparison.Ordinal) ? "Right" + name.Substring(4) :
                    name.StartsWith("Right", StringComparison.Ordinal) ? "Left" + name.Substring(5) : null;
                map[i] = other != null && Enum.TryParse(other, out HumanBodyBones m) ? m : bone;
            }
            return map;
        }

        /// <summary>Left*↔Right* 교환. 중앙 본(Hips·Spine·Chest·Neck·Head·Jaw…)은 그대로. 자기 자신이 역함수다.</summary>
        public static HumanBodyBones MirrorBone(HumanBodyBones bone)
        {
            int i = (int)bone;
            return i >= 0 && i < Swapped.Length ? Swapped[i] : bone;   // LastBone 등 범위 밖은 그대로
        }

        /// <summary>YZ 평면 반사: 피치 유지, 요·롤 반전. 자기 자신이 역함수다.</summary>
        public static Quaternion MirrorRotation(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);
    }
}
