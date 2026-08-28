namespace OpenMascotAI.Characters
{
    /// <summary>캐릭터별 모션 출처 정책(스펙 2026-08-28 모션 출처 §1). 매니페스트 motionSource로 직렬화.
    /// Author = 원작자 우선(현행: 원작자 목록 있으면 그것, 없으면 내장 폴백), Builtin = 내장만, Mixed = 합산.</summary>
    public enum MotionSourcePolicy { Author, Builtin, Mixed }
}
