using System.Collections.Generic;

namespace OpenMascotAI.Characters
{
    /// <summary>모션 체크리스트(스펙 2026-09-09): 옛 모션 출처 정책을 체크 상태로 옮기는 로드 시 변환.</summary>
    public static partial class CharacterLoader
    {
        /// <summary>옛 모션 출처 정책을 체크 상태로 변환하고 저장(스펙 2026-09-09 모션 체크리스트 §3-2). 2D는 빈 키, 3D는 DefaultVrmaScan.ScanKeys.
        /// 저장 실패는 진단에만 — 다음 로드에 다시 변환(멱등). 변환이 없으면 아무 것도 하지 않는다.</summary>
        public static void MigrateMotionChecklist(CharacterManifest m, string characterDir, IReadOnlyCollection<string> builtinKeys, List<string> diag)
        {
            if (m == null || !m.NeedsChecklistMigration) return;
            var summary = MotionChecklistMigration.Apply(m, builtinKeys);
            if (string.IsNullOrEmpty(summary)) return;
            bool saved = m.Save(characterDir);
            diag?.Add(summary + (saved ? "" : " — ⚠ 매니페스트 저장 실패(다음 실행에 다시 변환)"));
        }
    }
}
