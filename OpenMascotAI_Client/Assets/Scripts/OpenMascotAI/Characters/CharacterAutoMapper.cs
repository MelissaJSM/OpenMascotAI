// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterAutoMapper.cs
// model3/VRM 해석 결과 + 폴더 파일 목록에서 초기 매니페스트(표정 슬롯·대기/터치 모션·파츠 그룹)를 키워드 휴리스틱으로 만든다.
// CharacterLibrary(가져오기·매니페스트 손상 복구)와 매핑 창 "자동 매핑"(CharacterMappingController.AutoGenerate)이 부른다.
// 순수·결정적 함수라 EditMode 테스트 대상.
// EN: Builds the initial character manifest from a parsed model3/VRM plus a folder listing using
//     filename/group keyword heuristics. Called by CharacterLibrary (import, corrupt-manifest recovery)
//     and the mapping window's auto-map action. Pure and deterministic.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenMascotAI.Characters.Vrm;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 초기 매니페스트 자동 생성(스펙 §3.2). 순수·결정적: 같은 입력이면 같은 출력.
    /// 후보 = model3 항목 ∪ 폴더 스캔(*.exp3.json / *.motion3.json), 서수 정렬.
    /// </summary>
    public static class CharacterAutoMapper
    {
        /// <summary>표정 슬롯별 파일 줄기/표정 이름 키워드(소문자 부분 일치) — EmotionSlots.All 순서로 선점 매칭한다.</summary>
        static readonly Dictionary<string, string[]> SlotKeywords = new Dictionary<string, string[]>
        {
            { EmotionSlots.Happy,   new[] { "happy", "smile", "joy", "love", "heart", "기쁨", "웃음", "하트", "행복" } },
            { EmotionSlots.Sad,     new[] { "sad", "cry", "tear", "슬픔", "울", "경멸", "우울" } },
            { EmotionSlots.Angry,   new[] { "angry", "anger", "mad", "rage", "화", "분노", "빠직" } },
            { EmotionSlots.Loading, new[] { "loading", "think", "wait", "busy", "hack", "생각", "로딩", "해킹", "대기" } },
        };
        /// <summary>model3에 Idle 그룹이 없을 때 파일 줄기로 대기 모션을 고르는 키워드.</summary>
        static readonly string[] IdleFileKeywords = { "idle", "wait", "breath", "대기", "기본" };
        /// <summary>터치 그룹이 없을 때 파일 줄기로 터치 모션을 고르는 키워드.</summary>
        static readonly string[] TouchFileKeywords = { "tap", "touch", "click", "터치", "반응" };
        /// <summary>이 접두사로 시작하는 model3 모션 그룹은 터치 모션으로 본다(Tap@Head·TouchBody 등).</summary>
        static readonly string[] TouchGroupPrefixes = { "tap", "touch", "flick", "pinch" };

        /// <summary>
        /// Live2D 자동 매핑 — model3 해석 결과와 폴더 파일 목록으로 매니페스트를 만든다.
        /// 순서: 후보 수집(model3 기재 ∪ 폴더 스캔) → 표정 슬롯 키워드 선점 → 대기(Idle 그룹 > 키워드 > 전부) → 터치(그룹 접두사 > 키워드 > 대기와 동일)
        /// → HitArea별 파츠 그룹 → EnsureAutoGroups. 단계 토큰(_sN_) 클립은 전신 목록에서 뺀다.
        /// model3RelativePath는 캐릭터 폴더 기준, folderFilesRelative도 캐릭터 폴더 기준(CharacterLibrary.RelativeFiles).
        /// </summary>
        public static CharacterManifest Build(Model3Info info, string model3RelativePath, IEnumerable<string> folderFilesRelative, string displayName)
        {
            info = info ?? new Model3Info();
            var files = (folderFilesRelative ?? Array.Empty<string>()).Select(CharacterPaths.NormalizeRelative)
                .Where(f => !string.IsNullOrEmpty(f)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.Ordinal).ToList();

            var m = new CharacterManifest
            {
                displayName = displayName ?? "",
                model3 = CharacterPaths.NormalizeRelative(model3RelativePath),
            };

            // model3-declared paths are relative to the model3 file itself; folder-scan paths are relative to
            // the character root. Rebase model3-declared entries onto the model3's directory before comparing.
            var m3 = CharacterPaths.NormalizeRelative(model3RelativePath);
            var baseDir = m3.Contains("/") ? m3.Substring(0, m3.LastIndexOf('/') + 1) : "";
            // model3 기재 경로도 폴더 스캔 경로와 같은 표기로 맞춰야 비교가 성립한다(역슬래시·선행 ./ 정규화).
            string Rebase(string f) => baseDir + CharacterPaths.NormalizeRelative(f);

            // 1) 후보 수집
            var expCandidates = new List<(string name, string file)>();
            foreach (var e in info.Expressions) expCandidates.Add((e.Name, Rebase(e.File)));
            foreach (var f in files.Where(f => f.EndsWith(".exp3.json", StringComparison.OrdinalIgnoreCase)))
                if (!expCandidates.Any(c => string.Equals(c.file, f, StringComparison.OrdinalIgnoreCase))) expCandidates.Add(("", f));

            var motionCandidates = new List<string>();
            foreach (var g in info.MotionGroups) foreach (var f in g.Files) if (!motionCandidates.Any(x => string.Equals(x, Rebase(f), StringComparison.OrdinalIgnoreCase))) motionCandidates.Add(Rebase(f));
            foreach (var f in files.Where(f => f.EndsWith(".motion3.json", StringComparison.OrdinalIgnoreCase)))
                if (!motionCandidates.Any(x => string.Equals(x, f, StringComparison.OrdinalIgnoreCase))) motionCandidates.Add(f);

            // 2) 표정 슬롯 — 슬롯 순서대로, 파일은 한 슬롯에만(선점)
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var slot in EmotionSlots.All)
            {
                if (!SlotKeywords.TryGetValue(slot, out var kws)) continue;
                foreach (var c in expCandidates)
                {
                    if (used.Contains(c.file)) continue;
                    var key = (Stem(c.file) + " " + (c.name ?? "")).ToLowerInvariant();
                    if (kws.Any(k => key.Contains(k))) { m.SetExpression(slot, c.file); used.Add(c.file); break; }
                }
            }

            // 단계 토큰(_sN_) 파일은 민감 부위 파츠 그룹 전용(스펙 2026-09-09 §4-1) — 전신 대기/터치 풀에 넣지 않는다.
            // 자동 생성물(oma_touch_chest_s0_…)은 파일명에 "touch"가 들어가 키워드 폴백에 걸리지만, 배선은 Live2DAutoSet.Apply가
            // Chest/LowerBody 그룹에만 한다.
            var wholeBody = motionCandidates.Where(f => !IsStageScoped(f)).ToList();

            // 3) 대기 모션
            var idleGroup = info.MotionGroups.FirstOrDefault(g => string.Equals(g.Name, "Idle", StringComparison.OrdinalIgnoreCase));
            List<string> idle = null;
            if (idleGroup != null && idleGroup.Files.Count > 0) idle = idleGroup.Files.Select(f => Rebase(f)).Where(f => !IsStageScoped(f)).ToList();
            if (idle == null || idle.Count == 0)
            {
                idle = wholeBody.Where(f => HasKeyword(f, IdleFileKeywords)).ToList();
                if (idle.Count == 0) idle = new List<string>(wholeBody);
            }

            // 4) 터치 모션
            var touch = new List<string>();
            foreach (var g in info.MotionGroups)
                if (TouchGroupPrefixes.Any(p => g.Name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                    foreach (var f in g.Files)
                    {
                        var r = Rebase(f);
                        if (IsStageScoped(r)) continue;   // 그룹에 섞여 있어도 단계 클립은 파츠 그룹 몫
                        if (!touch.Any(x => string.Equals(x, r, StringComparison.OrdinalIgnoreCase))) touch.Add(r);
                    }
            if (touch.Count == 0)
            {
                touch = wholeBody.Where(f => HasKeyword(f, TouchFileKeywords)).ToList();
                if (touch.Count == 0) touch = new List<string>(idle);
            }
            m.idleMotions = idle.ToArray();
            m.touchMotions = touch.ToArray();

            // 5) 파츠 그룹 — HitAreas 기준, Tap@Name/TapName/TouchName 그룹 매칭
            var groups = new List<PartGroup>();
            foreach (var h in info.HitAreas)
            {
                var pg = new PartGroup { name = h.Name, drawableIdPrefixes = new[] { h.Id } };
                var motions = new List<string>();
                foreach (var g in info.MotionGroups)
                {
                    var n = g.Name;
                    if (n.Equals("Tap@" + h.Name, StringComparison.OrdinalIgnoreCase)
                        || n.Equals("Tap" + h.Name, StringComparison.OrdinalIgnoreCase)
                        || n.Equals("Touch" + h.Name, StringComparison.OrdinalIgnoreCase))
                        foreach (var f in g.Files) if (!motions.Any(x => string.Equals(x, Rebase(f), StringComparison.OrdinalIgnoreCase))) motions.Add(Rebase(f));
                }
                pg.motions = motions.ToArray();
                groups.Add(pg);
            }
            m.partGroups = groups.ToArray();
            // 가져오기·자동 매핑 결과는 Normalize를 거치지 않은 채 곧바로 "만들기"로 넘어간다 — Head/Body(자동 파츠 그룹 §4)와
            // Chest/LowerBody(민감 클립, 스펙 2026-09-09 §4-3) 그룹이 없으면 다음 기동 전까지 배선이 통째로 비어 있게 된다.
            m.EnsureAutoGroups();
            return m;
        }

        /// <summary>VRM 프리셋 슬롯 대응(스펙 2026-08-17 §3.2): Happy→happy, Sad→sad, Angry→angry, Loading→없음.</summary>
        static readonly Dictionary<string, string> VrmSlotPreset = new Dictionary<string, string>
        {
            { EmotionSlots.Happy, "happy" }, { EmotionSlots.Sad, "sad" }, { EmotionSlots.Angry, "angry" },
        };
        /// <summary>.vrma 파일명에 이 키워드가 있으면 터치 모션, 없으면 대기 모션으로 분류한다.</summary>
        static readonly string[] VrmaTouchKeywords = { "tap", "touch", "터치" };

        /// <summary>
        /// .vrm 자동 매핑 — 표정은 프리셋 키(있을 때만), 모션은 폴더의 .vrma 파일명 휴리스틱(touch 키워드 → touch, 그 외 idle),
        /// 파츠 그룹은 VrmBoneGroups 6개 고정(그룹 모션 비움 → 터치 전체 랜덤 폴백).
        /// </summary>
        public static CharacterManifest BuildVrm(VrmInfo info, string vrmRelativePath, IEnumerable<string> folderFilesRelative, string displayName)
        {
            info = info ?? new VrmInfo();
            var files = (folderFilesRelative ?? Array.Empty<string>()).Select(CharacterPaths.NormalizeRelative)
                .Where(f => !string.IsNullOrEmpty(f)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.Ordinal).ToList();

            var m = new CharacterManifest { displayName = displayName ?? "", vrm = CharacterPaths.NormalizeRelative(vrmRelativePath) };
            m.Kind = CharacterKind.Vrm;

            // 로딩은 모델 키가 아니라 합성 표정(VrmSyntheticExpressions.LoadingKey) — 프리셋 표정으로는 "생각 중"이 없고, 비워 두면 로딩 중 무표정이 된다(2026-08-22).
            foreach (var slot in EmotionSlots.All)
                m.SetExpression(slot, slot == EmotionSlots.Loading ? OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey
                    : VrmSlotPreset.TryGetValue(slot, out var preset) && info.HasExpression(preset) ? preset : "");

            var idle = new List<string>(); var touch = new List<string>();
            foreach (var f in files.Where(f => f.EndsWith(".vrma", StringComparison.OrdinalIgnoreCase)))
            {
                var name = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                if (VrmaTouchKeywords.Any(k => name.Contains(k))) touch.Add(f);
                else idle.Add(f);   // 터치가 아니면 전부 대기(스펙 §4.6)
            }
            m.idleMotions = idle.ToArray();
            m.touchMotions = touch.ToArray();

            m.partGroups = VrmBoneGroups.All.Select(g => new PartGroup { name = g, bones = new[] { g }, motions = new string[0], drawableIdPrefixes = new string[0] }).ToArray();
            m.EnsureAutoGroups();   // VrmBoneGroups.All에 이미 있지만 "자동 그룹 보장"의 단일 출처를 여기서도 통과시킨다(멱등)
            return m;
        }

        /// <summary>상대 경로에서 파일명만 떼고 .exp3.json/.motion3.json 접미사를 뗀 줄기 — 키워드 매칭 대상.</summary>
        static string Stem(string relPath)
        {
            var name = relPath;
            int slash = name.LastIndexOf('/');
            if (slash >= 0) name = name.Substring(slash + 1);
            foreach (var ext in new[] { ".exp3.json", ".motion3.json" })
                if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return name.Substring(0, name.Length - ext.Length);
            return name;
        }

        /// <summary>단계 토큰(sN_ 접두사 또는 _sN_ 토큰)이 있는 클립인가 — 민감 부위 단계 전용(스펙 2026-09-09 §4-1).</summary>
        static bool IsStageScoped(string relPath) => Vrm.Motion.DefaultVrmaScan.StageOfName(relPath) >= 0;

        /// <summary>파일 줄기(소문자)에 키워드 중 하나라도 부분 일치하는가.</summary>
        static bool HasKeyword(string relPath, string[] keywords)
        {
            var key = Stem(relPath).ToLowerInvariant();
            return keywords.Any(k => key.Contains(k));
        }
    }
}
