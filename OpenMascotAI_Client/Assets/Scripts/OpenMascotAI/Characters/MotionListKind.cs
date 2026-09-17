// ──────────────────────────────────────────────────────────────────────────────
// Characters/MotionListKind.cs
// 매니페스트의 네 모션 목록(대기·터치·반응·파츠 그룹)을 가리키는 열거형. Live2DAutoSet(자동 세트 배선)·CharacterUiModel·
// 매핑 창(CharacterMappingController.Motions)이 "어느 목록을 다루는가"를 주고받을 때 쓴다.
// EN: Enum naming the four motion lists of a manifest (idle, touch, react, part group); shared vocabulary between
//     the auto-set wiring, the mapping-window model and the mapping window itself.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Characters
{
    /// <summary>모션 목록 종류(스펙 2026-09-09 모션 체크리스트·자동 파츠 그룹 공용 어휘)</summary>
    public enum MotionListKind { Idle, Touch, React, Group }
}
