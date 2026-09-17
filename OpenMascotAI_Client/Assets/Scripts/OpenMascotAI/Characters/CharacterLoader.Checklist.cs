// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterLoader.Checklist.cs — CharacterLoader의 모션 체크리스트 변환 조각(partial).
// schema < 3 매니페스트의 옛 모션 출처 정책을 MotionChecklistMigration으로 체크 상태에 옮기고 저장한다.
// 2D는 CharacterLoader.LoadSteps, 3D는 VrmCharacterLoader가 로드 초입에 부른다.
// EN: CharacterLoader partial that runs the one-time motion-checklist migration (old motionSource policy →
//     checked lists) via MotionChecklistMigration and saves the manifest. Called early in both the Live2D
//     and VRM load paths.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Characters
{
    /// <summary>모션 체크리스트(스펙 2026-09-09): 옛 모션 출처 정책을 체크 상태로 옮기는 로드 시 변환.</summary>
    public static partial class CharacterLoader
    {
        /// <summary>2D 변환에 넘기는 내장 키 목록 — 2D는 내장 세트가 없다(할당 없이 재사용).</summary>
        static readonly string[] NoBuiltinKeys = new string[0];

        /// <summary>옛 모션 출처 정책을 체크 상태로 변환하고 저장(스펙 2026-09-09 모션 체크리스트 §3-2). 2D는 빈 키, 3D는 DefaultVrmaScan.ScanKeys.
        /// 저장 실패는 진단에만 — 다음 로드에 다시 변환(멱등). 변환이 없으면 아무 것도 하지 않는다.</summary>
        public static void MigrateMotionChecklist(CharacterManifest m, string characterDir, IReadOnlyCollection<string> builtinKeys, List<string> diag)
        {
            if (m == null || !m.NeedsChecklistMigration) return;
            var summary = MotionChecklistMigration.Apply(m, builtinKeys);
            if (string.IsNullOrEmpty(summary)) return;   // 방어 — 위 가드와 중복이지만, 변환이 없었으면 저장·진단도 없다
            bool saved = m.Save(characterDir);
            diag?.Add(summary + (saved ? "" : " — ⚠ 매니페스트 저장 실패(다음 실행에 다시 변환)"));
        }
    }
}
