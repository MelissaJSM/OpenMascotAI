using System.Collections.Generic;
using UniVRM10;
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>Humanoid 본에 캡슐/구 콜라이더를 자동 생성(스펙 §4.5). 실제 본의 자식 GO라 포즈를 따라간다. 반지름은 키 1.6m 비율.</summary>
    public static class VrmHitColliders
    {
        public const float ReferenceHeight = 1.6f;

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

        static Transform Bone(Vrm10Instance vrm, HumanBodyBones b) => vrm.Humanoid != null ? vrm.Humanoid.GetBoneTransform(b) : null;
    }
}
