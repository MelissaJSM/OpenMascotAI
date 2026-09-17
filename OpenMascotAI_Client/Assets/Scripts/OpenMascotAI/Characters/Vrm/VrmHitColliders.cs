// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/VrmHitColliders.cs
// VRM 로드 시 Humanoid 본 밑에 터치 판정용 캡슐/구 콜라이더(+VrmHitZone 태그)를 만든다. VrmCharacterLoader.Assemble이 1회 부르고,
// CharacterHitService.TryHitVrm이 Physics.Raycast로 맞힌다. 스펙은 VrmBoneGroups.Colliders.
// EN: Builds capsule/sphere hit colliders under the humanoid bones once at load (VrmCharacterLoader.Assemble),
//     following VrmBoneGroups.Colliders; CharacterHitService raycasts them for 3D touch.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using UniVRM10;
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>Humanoid 본에 캡슐/구 콜라이더를 자동 생성(스펙 §4.5). 실제 본의 자식 GO라 포즈를 따라간다. 반지름은 키 1.6m 비율.</summary>
    public static class VrmHitColliders
    {
        /// <summary>콜라이더 스펙의 반지름이 전제하는 모델 키(m).</summary>
        public const float ReferenceHeight = 1.6f;

        /// <summary>스펙(VrmBoneGroups.Colliders)대로 콜라이더 GO를 만들어 본 밑에 붙인다. 시작 본이 없는 항목은 건너뛴다.
        /// modelHeight(m)로 반지름·오프셋을 비례 조정(0.3~3배 클램프). 반환 = 만든 GO 목록. 메인 스레드 전용.</summary>
        public static List<GameObject> Build(Vrm10Instance vrm, float modelHeight)
        {
            var made = new List<GameObject>();
            float hs = Mathf.Clamp(modelHeight / ReferenceHeight, 0.3f, 3f);
            foreach (var spec in VrmBoneGroups.Colliders)
            {
                var from = Bone(vrm, spec.From);
                if (from == null && spec.From == HumanBodyBones.UpperChest) from = Bone(vrm, HumanBodyBones.Chest);   // UpperChest 없는 모델
                if (from == null) continue;
                var to = spec.To == HumanBodyBones.LastBone ? null : Bone(vrm, spec.To);
                if (spec.To == HumanBodyBones.Neck && to == null) to = Bone(vrm, HumanBodyBones.Head);   // 목 없는 모델
                var go = new GameObject("Hit_" + spec.Group);
                go.transform.SetParent(from, false);
                go.AddComponent<VrmHitZone>().Group = spec.Group;
                float r = spec.Radius * hs;
                if (to == null)
                {
                    go.transform.rotation = Quaternion.identity;
                    var s = go.AddComponent<SphereCollider>();
                    s.radius = r; s.center = spec.SphereOffset * hs;   // 월드 축 기준 오프셋(바인드 시점)
                }
                else
                {
                    // 캡슐: 시작 본 위치에 두고 Z축(direction=2)을 끝 본 방향으로 돌린 뒤, 중심을 반쯤 옮겨 두 본 사이를 덮는다.
                    // 높이에 2r을 더해 양 끝이 반구로 본 위치를 감싸게 한다. 바인드 시점 길이라 포즈로 본 사이가 늘어나도 갱신되지 않는다.
                    var d = to.position - from.position;
                    float len = d.magnitude;
                    go.transform.position = from.position;
                    go.transform.rotation = len > 1e-4f ? Quaternion.LookRotation(d) : Quaternion.identity;
                    var c = go.AddComponent<CapsuleCollider>();
                    c.direction = 2; c.radius = r; c.height = len + 2f * r; c.center = new Vector3(0f, 0f, len * 0.5f);
                }
                made.Add(go);
            }
            return made;
        }

        /// <summary>Humanoid 본 Transform. Humanoid가 없거나 본이 없으면 null.</summary>
        static Transform Bone(Vrm10Instance vrm, HumanBodyBones b) => vrm.Humanoid != null ? vrm.Humanoid.GetBoneTransform(b) : null;
    }
}
