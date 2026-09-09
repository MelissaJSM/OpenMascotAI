using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Vrm;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 옛 모션 출처 정책(author/builtin/mixed, 스펙 2026-08-28)을 체크 상태로 한 번 변환한다(스펙 2026-09-09 모션 체크리스트 §3-2).
    /// 원칙: 변환 전후 재생 집합이 같아야 한다. 순수·멱등(schema 3이면 아무 것도 안 한다). 저장은 호출자(로더) 몫.
    /// </summary>
    public static class MotionChecklistMigration
    {
        /// <summary>builtinKeys = 3D 내장 세트 키 전체(DefaultVrmaScan.ScanKeys), 2D면 빈 목록. 반환 = 진단용 요약(변환 없으면 "").</summary>
        public static string Apply(CharacterManifest m, IReadOnlyCollection<string> builtinKeys)
        {
            if (m == null || !m.NeedsChecklistMigration) return "";
            var policy = m.MotionSource;
            var policyName = string.IsNullOrEmpty(m.motionSource) ? "author" : m.motionSource;
            int idle = 0, touch = 0, react = 0, groups = 0, disabled = 0;
            bool vrm = m.Kind == CharacterKind.Vrm;
            Func<string, bool> isAuthor = f => vrm || !Live2DAutoSet.IsOwnFile(f);   // 3D 매니페스트 파일은 전부 원작자

            string[] Narrow(string[] list, ref int counter)
            {
                if (list == null || list.Length == 0) return list ?? new string[0];
                bool hasAuthor = list.Any(f => isAuthor(f));
                string[] kept;
                if (policy == MotionSourcePolicy.Author) kept = hasAuthor ? list.Where(f => isAuthor(f)).ToArray() : list;
                else if (policy == MotionSourcePolicy.Builtin) kept = list.Where(f => !isAuthor(f)).ToArray();
                else kept = list;
                counter += list.Length - kept.Length;
                return kept;
            }

            m.idleMotions = Narrow(m.idleMotions, ref idle);
            m.touchMotions = Narrow(m.touchMotions, ref touch);
            if (!vrm) m.reactMotions = Narrow(m.reactMotions, ref react);   // 3D 반응 목록은 옛 정책이 안 쓰던 곳 — 건드리지 않는다
            foreach (var g in m.partGroups ?? new PartGroup[0]) if (g != null) g.motions = Narrow(g.motions, ref groups);

            if (vrm && policy == MotionSourcePolicy.Author && builtinKeys != null)
            {
                // 3D author에선 위 Narrow가 목록을 바꾸지 않는다(전부 원작자). 옛 체인 "매니페스트 목록 → 버킷"을 내장 끄기로 보존한다.
                var off = new HashSet<string>(m.builtinDisabled ?? new string[0], StringComparer.Ordinal);
                int before = off.Count;
                bool idleAuthor = m.idleMotions.Length > 0, touchAuthor = m.touchMotions.Length > 0;
                Func<string, bool> groupHas = token => (m.partGroups ?? new PartGroup[0]).Any(g => g != null && g.name == token && g.motions != null && g.motions.Length > 0);
                foreach (var key in builtinKeys)
                {
                    if (key.StartsWith("idle/", StringComparison.Ordinal)) { if (idleAuthor) off.Add(key); continue; }
                    if (!key.StartsWith("touch/", StringComparison.Ordinal)) continue;   // react/* 는 끄지 않는다
                    var part = TouchPartOfKey(key);
                    bool disable;
                    if (part == VrmBoneGroups.TouchChest) disable = groupHas(VrmBoneGroups.Chest);
                    else if (part == VrmBoneGroups.TouchLower) disable = groupHas(VrmBoneGroups.LowerBody);
                    // 주의: TouchFolderOf는 모르는 이름을 general로 접으므로, 사용자가 만든 그룹("Tail" 등)에 모션이 있으면
                    // touch/general/*가 꺼진다 — 옛 체인도 그 그룹에 맞으면 그 모션을 먼저 썼으니 재생 집합은 보존된다.
                    else disable = touchAuthor || (m.partGroups ?? new PartGroup[0]).Any(g => g != null && VrmBoneGroups.TouchFolderOf(g.name) == part && g.motions != null && g.motions.Length > 0);
                    if (disable) off.Add(key);
                }
                disabled = off.Count - before;
                m.builtinDisabled = off.ToArray();
            }

            m.schemaVersion = CharacterManifest.CurrentSchemaVersion;
            return $"모션 출처({policyName}) → 체크리스트로 변환(대기 {idle}·터치 {touch}·반응 {react}·그룹 {groups}·내장 끔 {disabled})";
        }

        /// <summary>"touch/&lt;part&gt;/x.vrma" → part, 루트 직속 "touch/x.vrma" → general.</summary>
        public static string TouchPartOfKey(string key)
        {
            var parts = key.Split('/');
            return parts.Length >= 3 ? parts[1] : VrmBoneGroups.TouchGeneral;
        }
    }
}
