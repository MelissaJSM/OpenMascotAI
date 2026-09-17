// ──────────────────────────────────────────────────────────────────────────────
// Editor/Vrma/VrmaPose.cs
// VRMA 저작용 한 시점의 포즈 — 본별 로컬 오일러 회전(도)과 힙 수평 오프셋(m). VrmaBuilder.Key의 편집 대상이자
// SampleAt의 반환값이며, VrmaExporter.ApplyPose가 골격 Transform에 적용한다. 안식 자세(Rest)는 VrmDriver 상수를 따른다.
// EN: One pose for VRMA authoring — per-bone local Euler rotations (deg) plus a horizontal hips offset (m).
//     Edited in VrmaBuilder.Key, returned by SampleAt, applied to the rig by VrmaExporter.ApplyPose;
//     Rest() mirrors the runtime VrmDriver rest constants.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;

namespace OpenMascotAI.Vrma
{
    /// <summary>
    /// 한 시점의 포즈 — 본별 로컬 오일러 회전(도, x=pitch·y=yaw·z=roll)과 힙 수평 오프셋(미터).
    /// 안식 자세는 런타임 VrmDriver의 상수를 그대로 쓴다(어긋나면 클립 끝에서 자세가 튄다 — 스펙 §4.3).
    /// </summary>
    public sealed class VrmaPose
    {
        readonly Dictionary<HumanBodyBones, Vector3> _rot = new Dictionary<HumanBodyBones, Vector3>();   // 본 → (pitch, yaw, roll) 도

        /// <summary>
        /// 힙 수평 오프셋(미터). 체중 이동용 — y(상하)는 쓰지 않는다(런타임 BreathingLayer도 2026-08-22부터 힙을 옮기지 않음 — 발 고정).
        /// 힙 "회전"은 <see cref="Set"/>(HumanBodyBones.Hips, ...)로 별도 설정한다 — 둘은 다른 개념이니 혼동 주의.
        /// </summary>
        public Vector3 HipsOffset;

        /// <summary>본의 오일러 회전(도). 설정한 적 없는 본은 identity(0,0,0).</summary>
        public Vector3 Get(HumanBodyBones bone) => _rot.TryGetValue(bone, out var v) ? v : Vector3.zero;

        /// <summary>설정된 본 전부(본 → 오일러 도). VrmaBuilder.EnsureCache가 채널 목록을 만들 때 훑는다.</summary>
        public IEnumerable<KeyValuePair<HumanBodyBones, Vector3>> Rotations => _rot;

        /// <summary>
        /// 본 회전을 축 단위로 병합 설정한다. 지정하지 않은 축(null)은 기존 저장값을 그대로 유지하고,
        /// 지정한 축만 덮어쓴다(명시적으로 0f를 넘기면 그 축은 0으로 덮어써진다).
        /// 예: Rest()가 roll=62°를 채운 팔에 .Set(bone, pitch: 8f)를 호출해도 roll은 그대로 62°를 유지한다.
        /// 세 축을 모두 위치 인자로 넘기면(예: Set(bone, v.x, v.y, v.z)) 완전 교체와 동일하게 동작한다.
        /// </summary>
        public VrmaPose Set(HumanBodyBones bone, float? pitch = null, float? yaw = null, float? roll = null)
        {
            var cur = Get(bone);
            _rot[bone] = new Vector3(
                pitch ?? cur.x,
                yaw ?? cur.y,
                roll ?? cur.z);
            return this;
        }

        /// <summary>힙 수평 오프셋(m)을 설정한다. x = 좌우(왼쪽 −), z = 앞뒤(앞 +); y는 항상 0(발 고정).</summary>
        public VrmaPose Hips(float x, float z)
        {
            HipsOffset = new Vector3(x, 0f, z);
            return this;
        }

        /// <summary>
        /// 한 손 손가락 15본을 같은 각도로 굽힌다(주먹·가벼운 쥠 표현).
        /// 주의: 현재는 무동작이나 다름없다 — Task 4 익스포터의 스켈레톤이 19본만 포함하고 손가락 본이 없어,
        /// 이 회전들은 손가락 본이 익스포트 스켈레톤에 추가되기 전까지 조용히 버려진다.
        /// </summary>
        public VrmaPose Fingers(bool right, float curlDeg)
        {
            // HumanBodyBones는 한 손의 손가락 15본(엄지→새끼, 각 3마디)이 ThumbProximal부터 연속 배치돼 있다.
            int first = (int)(right ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal);
            for (int i = 0; i < 15; i++) Set((HumanBodyBones)(first + i), roll: curlDeg);
            return this;
        }

        /// <summary>깊은 복사. VrmaBuilder.Key가 편집 뒤 저장할 때 써서 밖에서 든 참조가 캐시를 오염시키지 않게 한다.</summary>
        public VrmaPose Clone()
        {
            var c = new VrmaPose { HipsOffset = HipsOffset };
            foreach (var kv in _rot) c._rot[kv.Key] = kv.Value;
            return c;
        }

        /// <summary>안식 자세: 팔 4본만 내리고 나머지는 identity.</summary>
        public static VrmaPose Rest()
            => new VrmaPose()
                .Set(HumanBodyBones.LeftUpperArm, roll: VrmDriver.RestUpperArmDeg)
                .Set(HumanBodyBones.LeftLowerArm, roll: VrmDriver.RestLowerArmDeg)
                .Set(HumanBodyBones.RightUpperArm, roll: -VrmDriver.RestUpperArmDeg)
                .Set(HumanBodyBones.RightLowerArm, roll: -VrmDriver.RestLowerArmDeg);
    }
}
