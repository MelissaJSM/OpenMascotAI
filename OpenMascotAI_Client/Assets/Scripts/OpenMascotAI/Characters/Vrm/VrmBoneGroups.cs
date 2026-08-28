using System.Collections.Generic;
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>
    /// 3D 터치 파츠 그룹 8개(기본 6개: 스펙 2026-08-17 §3.2 + 민감 2개: 스펙 2026-08-28). 토큰은 매니페스트 partGroups[].bones와 히트 판정(VrmHitZone.Group)이 공유한다.
    /// 캡슐/구 콜라이더 스펙(반지름은 키 1.6m 기준 — 로더가 모델 키 비율로 곱한다).
    /// </summary>
    public static class VrmBoneGroups
    {
        public const string Head = "Head", Body = "Body", LeftArm = "LeftArm", RightArm = "RightArm", LeftLeg = "LeftLeg", RightLeg = "RightLeg";
        /// <summary>민감 부위 그룹(스펙 2026-08-28). 몸통 캡슐과 겹치므로 히트 우선순위(HitBeats)가 세부를 우선한다.</summary>
        public const string Chest = "Chest", LowerBody = "LowerBody";
        public static readonly string[] All = { Head, Body, LeftArm, RightArm, LeftLeg, RightLeg, Chest, LowerBody };

        static readonly Dictionary<HumanBodyBones, string> BoneToGroup = new Dictionary<HumanBodyBones, string>
        {
            { HumanBodyBones.Head, Head }, { HumanBodyBones.Neck, Head },
            { HumanBodyBones.Hips, Body }, { HumanBodyBones.Spine, Body }, { HumanBodyBones.Chest, Body }, { HumanBodyBones.UpperChest, Body },
            { HumanBodyBones.LeftShoulder, LeftArm }, { HumanBodyBones.LeftUpperArm, LeftArm }, { HumanBodyBones.LeftLowerArm, LeftArm }, { HumanBodyBones.LeftHand, LeftArm },
            { HumanBodyBones.RightShoulder, RightArm }, { HumanBodyBones.RightUpperArm, RightArm }, { HumanBodyBones.RightLowerArm, RightArm }, { HumanBodyBones.RightHand, RightArm },
            { HumanBodyBones.LeftUpperLeg, LeftLeg }, { HumanBodyBones.LeftLowerLeg, LeftLeg }, { HumanBodyBones.LeftFoot, LeftLeg },
            { HumanBodyBones.RightUpperLeg, RightLeg }, { HumanBodyBones.RightLowerLeg, RightLeg }, { HumanBodyBones.RightFoot, RightLeg },
        };

        public static string GroupOf(HumanBodyBones bone) => BoneToGroup.TryGetValue(bone, out var g) ? g : null;

        /// <summary>기본 세트 터치 폴더명(DefaultVrmaScan.Parts와 같은 어휘 — 한쪽만 고쳐 어긋나지 않게 상수로 둔다).</summary>
        public const string TouchHead = "head", TouchBody = "body", TouchArm = "arm", TouchLeg = "leg", TouchGeneral = "general";
        public const string TouchChest = "chest", TouchLower = "lower";

        /// <summary>
        /// 터치 그룹 → 기본 세트 폴더명(스펙 §3). 좌우를 하나로 접는다 — 만진 쪽 정보는 미러링이 처리하므로
        /// 클립을 좌우로 두 벌 만들 필요가 없다. 알 수 없는 그룹·null은 general.
        /// </summary>
        public static string TouchFolderOf(string group)
        {
            if (group == Head) return TouchHead;
            if (group == Body) return TouchBody;
            if (group == Chest) return TouchChest;
            if (group == LowerBody) return TouchLower;
            if (group == LeftArm || group == RightArm) return TouchArm;
            if (group == LeftLeg || group == RightLeg) return TouchLeg;
            return TouchGeneral;
        }

        /// <summary>민감 폴더인가 — 에스컬레이션·표정 오버라이드 적용 대상(스펙 2026-08-28 §3).</summary>
        public static bool IsSensitiveFolder(string folder) => folder == TouchChest || folder == TouchLower;

        /// <summary>파츠 ID(그룹 토큰 또는 본 이름)가 오른쪽인가 — "Right" 접두사.</summary>
        public static bool IsRightSide(string partId)
            => !string.IsNullOrEmpty(partId) && partId.StartsWith("Right", System.StringComparison.Ordinal);

        /// <summary>
        /// 이 클립을 좌우 반전해 재생해야 하는가(스펙 §6).
        ///
        /// 반전의 전제는 "클립이 <b>왼쪽</b> 팔·다리 기준으로 저작돼 있다"인데, 그 규약을 지키는 건
        /// touch/arm·touch/leg 두 폴더뿐이다. 나머지(head·body·general·평탄 폴백·캐릭터 자신의
        /// 매니페스트 목록)는 그 약속을 하지 않았고, 실제로 touch/general/wave는 <b>오른팔</b> 기준으로
        /// 저작돼 있다 — 뒤집어 재생하면 만진 오른팔은 가만있고 왼팔이 흔들린다.
        ///
        /// 그래서 판단 근거는 "무엇을 만졌나(요청 버킷)"가 아니라 "클립을 실제로 어디서 골랐나"다
        /// (VrmMotionSet.PickBucket의 out source). arm 폴더가 비어 general로 흘러가도 이 함수는
        /// 반전하지 않으므로, 폴더가 비는 순간 반대쪽 팔이 움직이는 잠복 결함이 성립하지 않는다.
        ///
        /// EmotialController(Assembly-CSharp)는 테스트 어셈블리에서 참조할 수 없으므로,
        /// TouchFolderOf·DefaultVrmaScan.MoodBucketOf와 같은 선례로 판단 자체를 여기에 둔다.
        /// </summary>
        /// <param name="sourceBucket">PickBucket이 돌려준 출처(버킷 이름 또는 VrmMotionSet.Source*).</param>
        /// <param name="partId">만진 파츠 ID.</param>
        public static bool ShouldMirrorTouch(string sourceBucket, string partId)
            => IsRightSide(partId)
               && (sourceBucket == TouchArm || sourceBucket == TouchLeg);

        /// <summary>히트 후보 비교: 민감 그룹(우선순위 1)이 일반(0)을 이긴다. 같은 우선순위면 가까운 쪽.
        /// 민감 구는 몸통 캡슐 '안'에 있어 표면 거리로는 캡슐이 항상 먼저 맞기 때문에 거리만으로는 세부를 못 고른다.</summary>
        public static bool HitBeats(string group, float distance, string bestGroup, float bestDistance)
        {
            int p = IsSensitiveFolder(TouchFolderOf(group)) ? 1 : 0;
            int bp = bestGroup != null && IsSensitiveFolder(TouchFolderOf(bestGroup)) ? 1 : 0;
            if (p != bp) return p > bp;
            return distance < bestDistance;
        }

        /// <summary>콜라이더 정의: From→To 본 사이 캡슐(To가 LastBone이면 From 위치의 구). Radius는 키 1.6m 기준.</summary>
        public readonly struct ColliderSpec
        {
            public readonly string Group; public readonly HumanBodyBones From; public readonly HumanBodyBones To; public readonly float Radius; public readonly Vector3 SphereOffset;
            public ColliderSpec(string group, HumanBodyBones from, HumanBodyBones to, float radius, Vector3 sphereOffset = default)
            { Group = group; From = from; To = to; Radius = radius; SphereOffset = sphereOffset; }
        }

        public static readonly ColliderSpec[] Colliders =
        {
            new ColliderSpec(Head, HumanBodyBones.Head, HumanBodyBones.LastBone, 0.11f, new Vector3(0f, 0.08f, 0f)),   // 머리: 구
            new ColliderSpec(Body, HumanBodyBones.Hips, HumanBodyBones.Neck, 0.13f),                                     // 몸통: 힙→목(목 없으면 머리)
            new ColliderSpec(LeftArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand, 0.05f),
            new ColliderSpec(RightArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, 0.05f),
            new ColliderSpec(LeftLeg, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftFoot, 0.08f),
            new ColliderSpec(RightLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightFoot, 0.08f),
            new ColliderSpec(Chest, HumanBodyBones.UpperChest, HumanBodyBones.LastBone, 0.09f, new Vector3(0f, 0.03f, 0.07f)),   // 가슴: UpperChest(없으면 Build가 Chest로 폴백) 앞쪽 구
            new ColliderSpec(LowerBody, HumanBodyBones.Hips, HumanBodyBones.LastBone, 0.07f, new Vector3(0f, -0.06f, 0.05f)),    // 아래: 힙 앞·아래 구
        };
    }
}
