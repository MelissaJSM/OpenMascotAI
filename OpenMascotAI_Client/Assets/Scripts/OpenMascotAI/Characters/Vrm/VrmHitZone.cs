// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/VrmHitZone.cs
// VrmHitColliders.Build가 본 콜라이더 GO마다 붙이는 태그 컴포넌트. CharacterHitService.TryHitVrm이 Physics.Raycast 결과에서 이걸 찾아
// Group 토큰을 파츠 ID로 돌려준다.
// EN: Tag component on each VRM bone collider (added by VrmHitColliders.Build); CharacterHitService reads Group as the part id.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>본 콜라이더에 붙는 태그 — 히트 판정이 그룹 토큰(VrmBoneGroups)을 읽는다. Group = VrmBoneGroups 토큰 문자열.</summary>
    public sealed class VrmHitZone : MonoBehaviour { public string Group = ""; }
}
