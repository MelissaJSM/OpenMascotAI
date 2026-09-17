// ──────────────────────────────────────────────────────────────────────────────
// Characters/MotionChecklistMigration.cs
// schema < 3 매니페스트의 옛 모션 출처 정책(author/builtin/mixed)을 체크리스트 상태(목록 축소 + 3D 내장 끔 builtinDisabled)로 한 번 변환한다.
// 변환 전후 재생 집합이 같아야 한다는 것이 원칙. CharacterLoader.MigrateMotionChecklist(로드)와 CharacterUiModel(매핑 창)이 부른다. 순수 함수.
// EN: One-shot migration of pre-schema-3 manifests: turns the old motionSource policy into checklist state
//     (narrowed lists plus builtinDisabled for VRM) while preserving the set of clips that would play.
//     Called from CharacterLoader.MigrateMotionChecklist and the mapping-window model. Pure.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Vrm;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 옛 모션 출처 정책(author/builtin/mixed, 스펙 2026-08-28)을 체크 상태로 한 번 변환한다(스펙 2026-09-09 모션 체크리스트 §3-2).
    /// 원칙: 변환 전후 재생 집합이 같아야 한다. 제자리 변환·멱등(반환값은 진단 요약, schema 3이면 아무 것도 안 한다). 저장은 호출자(로더) 몫.
    /// </summary>
    public static class MotionChecklistMigration
    {
        /// <summary>builtinKeys = 3D 내장 세트 키 전체(DefaultVrmaScan.ScanKeys), 2D면 빈 목록. 반환 = 진단용 요약(변환 없으면 "").</summary>
        public static string Apply(CharacterManifest m, IReadOnlyCollection<string> builtinKeys)
        {
            if (m == null || !m.NeedsChecklistMigration) return "";
            var policy = m.MotionSource;
            int idle = 0, touch = 0, react = 0, groups = 0, disabled = 0;
            bool vrm = m.Kind == CharacterKind.Vrm;
            var groupsArr = m.partGroups ?? new PartGroup[0];
            Func<string, bool> isAuthor = f => vrm || !Live2DAutoSet.IsOwnFile(f);   // 3D 매니페스트 파일은 전부 원작자

            string[] Narrow(string[] list, ref int counter)
            {
                if (list == null || list.Length == 0) return list ?? new string[0];
                if (policy == MotionSourcePolicy.Mixed) return list;   // mixed는 손대지 않는다 — 빈 항목 정리조차 하지 않는다(그대로가 계약)
                // 빈 항목은 원작자도 프로그램도 아니다 — 근거로도 못 쓰고(HasAuthor) 결과에도 남기지 않는다.
                var real = list.Where(f => !string.IsNullOrEmpty(f)).ToArray();
                var kept = policy == MotionSourcePolicy.Author
                    ? (HasAuthor(real, isAuthor) ? real.Where(f => isAuthor(f)).ToArray() : real)
                    : real.Where(f => !isAuthor(f)).ToArray();
                counter += real.Length - kept.Length;   // 진단 수치는 정책이 뺀 것만 — 빈 항목 정리는 세지 않는다
                return kept;
            }

            m.idleMotions = Narrow(m.idleMotions, ref idle);
            m.touchMotions = Narrow(m.touchMotions, ref touch);
            if (!vrm) m.reactMotions = Narrow(m.reactMotions, ref react);   // 3D 반응 목록은 옛 정책이 안 쓰던 곳 — 건드리지 않는다
            foreach (var g in groupsArr) if (g != null) g.motions = Narrow(g.motions, ref groups);

            if (vrm && policy == MotionSourcePolicy.Author && builtinKeys != null)
            {
                // 3D author에선 위 Narrow가 목록을 바꾸지 않는다(전부 원작자). 옛 체인 "매니페스트 목록 → 버킷"을 내장 끄기로 보존한다.
                var off = new HashSet<string>(m.builtinDisabled ?? new string[0], StringComparer.Ordinal);
                int before = off.Count;
                bool idleAuthor = HasAuthor(m.idleMotions, isAuthor), touchAuthor = HasAuthor(m.touchMotions, isAuthor);
                bool GroupHas(string token) => groupsArr.Any(g => g != null && g.name == token && HasAuthor(g.motions, isAuthor));
                foreach (var key in builtinKeys)
                {
                    if (string.IsNullOrEmpty(key)) continue;   // 루트 밖 파일은 ScanKeys가 빈 키로 준다 — 끌 대상이 아니다
                    if (key.StartsWith("idle/", StringComparison.Ordinal)) { if (idleAuthor) off.Add(key); continue; }
                    if (!key.StartsWith("touch/", StringComparison.Ordinal)) continue;   // react/* 는 끄지 않는다
                    var part = TouchPartOfKey(key);
                    bool disable;
                    if (part == VrmBoneGroups.TouchChest) disable = GroupHas(VrmBoneGroups.Chest);
                    else if (part == VrmBoneGroups.TouchLower) disable = GroupHas(VrmBoneGroups.LowerBody);
                    else
                    {
                        // 옛 체인: 부위를 덮는 그룹이 있으면(비어 있어도) touchMotions는 쓰이지 않았다(FindPartGroup이 항상 그룹을 찾음).
                        // → 그룹에 모션이 있을 때만 그 부위 내장을 끈다. touchMotions는 그 부위를 덮는 그룹이 아예 없는(손으로 쓴) 매니페스트에서만 의미가 있다.
                        bool covered = groupsArr.Any(g => g != null && VrmBoneGroups.TouchFolderOf(g.name) == part);
                        bool groupHasAuthor = groupsArr.Any(g => g != null && VrmBoneGroups.TouchFolderOf(g.name) == part && HasAuthor(g.motions, isAuthor));
                        disable = groupHasAuthor || (touchAuthor && !covered && part != VrmBoneGroups.TouchGeneral);
                    }
                    if (disable) off.Add(key);
                }
                disabled = off.Count - before;
                m.builtinDisabled = off.OrderBy(k => k, StringComparer.Ordinal).ToArray();   // 정렬 = 매니페스트 diff 안정
            }

            m.schemaVersion = CharacterManifest.CurrentSchemaVersion;
            var policyName = policy.ToString().ToLowerInvariant();   // 원문(motionSource)이 아니라 해석된 정책을 남긴다
            return $"모션 출처({policyName}) → 체크리스트로 변환(대기 {idle}·터치 {touch}·반응 {react}·그룹 {groups}·내장 끔 {disabled})";   // loc-ignore
        }

        /// <summary>목록에 원작자 파일이 하나라도 있는가 — 빈 항목은 근거가 못 된다(3D는 isAuthor가 항상 참이라 "비지 않은 항목이 있는가").</summary>
        static bool HasAuthor(string[] list, Func<string, bool> isAuthor)
            => list != null && list.Any(f => !string.IsNullOrEmpty(f) && isAuthor(f));

        /// <summary>"touch/&lt;part&gt;/x.vrma" → part, 루트 직속 "touch/x.vrma"·빈 키 → general.</summary>
        public static string TouchPartOfKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return VrmBoneGroups.TouchGeneral;
            var parts = key.Split('/');
            return parts.Length >= 3 ? parts[1] : VrmBoneGroups.TouchGeneral;
        }
    }
}
