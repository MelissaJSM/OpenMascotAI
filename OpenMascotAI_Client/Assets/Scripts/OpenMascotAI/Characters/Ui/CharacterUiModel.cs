using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OpenMascotAI.Characters.Ui
{
    /// <summary>설정창 캐릭터 블록·매핑 창의 순수 로직(스펙 §6.2). Unity 위젯과 무관 — EditMode 테스트 대상.</summary>
    public static class CharacterUiModel
    {
        public const string NoCharacterLabel = "(캐릭터 없음)";
        public const string NoneLabel = "없음";
        public const string LoadingLabel = "불러오는 중…";
        public const string NoDiagnosticsLabel = "(진단 없음)";
        /// <summary>최근 재빌드 진단 구획 머리말 — 로드 진단과 섞이지 않게 구분한다.</summary>
        public const string RebuildHeader = "— 최근 재빌드 —";
        /// <summary>재빌드는 텍스처·파라미터 배선을 다시 조사하지 않는다는 안내(진단 맨 끝).</summary>
        public const string DiagnosticsFooter = "(텍스처·파라미터 배선 정보는 캐릭터 재로드 후 갱신됩니다)";
        public static readonly string[] TextureQualityLabels = { "원본", "압축(BC3)", "축소 4096", "축소 2048" };

        // ── 3D 뷰 슬라이더(0..1) ↔ 실제 범위 — 스펙 §4.7: 조명 0.2~2.0, 상하 ±15°, 좌우 ±45° ──
        public const float LightMin = 0.2f, LightMax = 2f;
        // 회전 한계는 CharacterState가 단일 출처다(설정 로드 정화·드라이버 클램프와 같은 값).
        public const float PitchRange = Settings.CharacterState.CameraPitchLimit;
        public const float YawRange = Settings.CharacterState.CameraYawLimit;
        public static float Slider01ToRange(float t, float min, float max) => min + Mathf.Clamp01(t) * (max - min);
        public static float RangeToSlider01(float v, float min, float max) => max > min ? Mathf.Clamp01((v - min) / (max - min)) : 0f;
        public static float LightFromSlider(float t) => Slider01ToRange(t, LightMin, LightMax);
        public static float LightToSlider(float v) => RangeToSlider01(v, LightMin, LightMax);
        public static float PitchFromSlider(float t) => Slider01ToRange(t, -PitchRange, PitchRange);
        public static float PitchToSlider(float v) => RangeToSlider01(v, -PitchRange, PitchRange);
        public static float YawFromSlider(float t) => Slider01ToRange(t, -YawRange, YawRange);
        public static float YawToSlider(float v) => RangeToSlider01(v, -YawRange, YawRange);
        static readonly TextureQuality[] TextureQualityOrder = { TextureQuality.Original, TextureQuality.CompressedBC3, TextureQuality.Down4096, TextureQuality.Down2048 };

        public sealed class Options
        {
            public readonly List<string> Labels = new List<string>();
            public readonly List<string> Ids = new List<string>();   // 항목별 식별자(캐릭터 id / 파일 상대경로, "없음"은 "")
            public int SelectedIndex;
        }

        public static Options BuildCharacterOptions(IReadOnlyList<CharacterEntry> entries, string currentId)
        {
            var o = new Options();
            if (entries == null || entries.Count == 0) { o.Labels.Add(NoCharacterLabel); return o; }
            var nameCount = entries.GroupBy(e => e.DisplayName, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var badge = e.Manifest != null && e.Manifest.Kind == CharacterKind.Vrm ? "[3D] " : "[2D] ";
                o.Labels.Add(badge + (nameCount[e.DisplayName] > 1 ? $"{e.DisplayName} ({e.Id})" : e.DisplayName));
                o.Ids.Add(e.Id);
                if (string.Equals(e.Id, currentId, StringComparison.OrdinalIgnoreCase)) o.SelectedIndex = i;
            }
            return o;
        }

        // ── VRM 표정 키 옵션(3D 매핑 창): 프리셋(감정 6개, 표시 순서 고정·한글 힌트) → 커스텀(이름 순). blink/aa 등 절차 키는 제외.
        static readonly (string key, string label)[] VrmPresetOrder =
        {
            ("happy", "happy (기쁨)"), ("angry", "angry (화남)"), ("sad", "sad (슬픔)"), ("relaxed", "relaxed (편안)"), ("surprised", "surprised (놀람)"), ("neutral", "neutral (무표정)"),
        };
        static readonly HashSet<string> VrmProceduralKeys = new HashSet<string>(StringComparer.Ordinal) { "aa", "ih", "ou", "ee", "oh", "blink", "blinkLeft", "blinkRight", "lookUp", "lookDown", "lookLeft", "lookRight" };

        /// <summary>VRM 표정 드롭다운: 없음 → (로딩 슬롯·슬롯 미지정·현재 값이 합성 키이면) 합성 로딩 → 프리셋(한글 힌트) → 커스텀(절차 키 제외).</summary>
        public static Options BuildVrmExpressionOptions(IEnumerable<string> expressionKeys, string currentKey, string slot = null)
        {
            var o = new Options();
            o.Labels.Add(NoneLabel); o.Ids.Add("");
            var keys = new HashSet<string>(expressionKeys ?? Array.Empty<string>(), StringComparer.Ordinal);
            void Add(string key, string label) { if (string.Equals(key, currentKey, StringComparison.Ordinal)) o.SelectedIndex = o.Ids.Count; o.Labels.Add(label); o.Ids.Add(key); }
            if (slot == null || slot == EmotionSlots.Loading || string.Equals(currentKey, OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey, StringComparison.Ordinal))
                Add(OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey, OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingLabel);
            foreach (var (key, label) in VrmPresetOrder) if (keys.Contains(key)) Add(key, label);
            var presetSet = new HashSet<string>(VrmPresetOrder.Select(p => p.key), StringComparer.Ordinal);
            foreach (var k in keys.Where(k => !presetSet.Contains(k) && !VrmProceduralKeys.Contains(k)).OrderBy(k => k, StringComparer.Ordinal)) Add(k, k);
            return o;
        }

        /// <summary>본 그룹 토큰 입력(쉼표 구분) → VrmBoneGroups.All 기준 정규화(대소문자 무시)·중복 제거·미지 토큰 제외.</summary>
        public static string[] ParseBoneTokens(string text)
        {
            var result = new List<string>();
            foreach (var raw in ParsePrefixes(text))
            {
                var hit = OpenMascotAI.Characters.Vrm.VrmBoneGroups.All.FirstOrDefault(g => string.Equals(g, raw, StringComparison.OrdinalIgnoreCase));
                if (hit != null && !result.Contains(hit)) result.Add(hit);
            }
            return result.ToArray();
        }

        public static int TextureQualityToIndex(TextureQuality q) { int i = Array.IndexOf(TextureQualityOrder, q); return i < 0 ? 0 : i; }
        public static TextureQuality TextureQualityFromIndex(int i) => i >= 0 && i < TextureQualityOrder.Length ? TextureQualityOrder[i] : TextureQuality.Original;

        public static List<string> ExpressionFiles(IEnumerable<string> folderFiles) => Filter(folderFiles, ".exp3.json");
        public static List<string> MotionFiles(IEnumerable<string> folderFiles) => Filter(folderFiles, ".motion3.json");
        public static List<string> VrmaFiles(IEnumerable<string> folderFiles) => Filter(folderFiles, ".vrma");
        static List<string> Filter(IEnumerable<string> files, string ext)
            => (files ?? Array.Empty<string>()).Select(CharacterPaths.NormalizeRelative)
                .Where(f => f.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.Ordinal).ToList();

        public static Options BuildExpressionOptions(IEnumerable<string> folderFiles, string currentFile)
        {
            var o = new Options();
            o.Labels.Add(NoneLabel); o.Ids.Add("");
            foreach (var f in ExpressionFiles(folderFiles))
            {
                if (string.Equals(f, currentFile, StringComparison.OrdinalIgnoreCase)) o.SelectedIndex = o.Ids.Count;
                o.Labels.Add(f); o.Ids.Add(f);
            }
            return o;
        }

        public static string ExpressionFileFromIndex(Options o, int index) => o != null && index >= 0 && index < o.Ids.Count ? o.Ids[index] : "";

        /// <summary>체크리스트 토글 → 배열 갱신(순서 보존, 중복 없음).</summary>
        public static string[] ToggleInList(string[] list, string file, bool on)
        {
            var l = new List<string>(list ?? Array.Empty<string>());
            int idx = l.FindIndex(x => string.Equals(x, file, StringComparison.OrdinalIgnoreCase));
            if (on && idx < 0) l.Add(file);
            else if (!on && idx >= 0) l.RemoveAt(idx);
            return l.ToArray();
        }

        public static bool Contains(string[] list, string file)
            => list != null && list.Any(x => string.Equals(x, file, StringComparison.OrdinalIgnoreCase));

        public static string[] ParsePrefixes(string text)
            => string.IsNullOrWhiteSpace(text) ? Array.Empty<string>()
               : text.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        public static string JoinPrefixes(string[] prefixes) => prefixes == null ? "" : string.Join(", ", prefixes);

        public static string StatusText(bool loading, string error) => loading ? LoadingLabel : (error ?? "");

        public static string BuildDiagnosticsText(CharacterEntry entry, IEnumerable<string> diagnostics)
        {
            var sb = new StringBuilder();
            AppendWarningsAndLoad(sb, entry, diagnostics);
            var s = sb.ToString().TrimEnd('\n');
            return s.Length == 0 ? NoDiagnosticsLabel : s;
        }

        /// <summary>
        /// 경고 → 로드 진단 → (있으면) 재빌드 구획 → 안내 푸터. 재빌드 진단이 비면 머리말도 나오지 않는다.
        /// 로드 진단은 재빌드로 바뀌지 않으므로(모델 재로드에서만 갱신) 푸터로 그 사실을 알린다.
        /// </summary>
        public static string BuildDiagnosticsText(CharacterEntry entry, IEnumerable<string> loadDiags, IEnumerable<string> rebuildDiags)
        {
            var sb = new StringBuilder();
            AppendWarningsAndLoad(sb, entry, loadDiags);
            bool header = false;
            if (rebuildDiags != null)
                foreach (var d in rebuildDiags)
                {
                    if (!header) { sb.Append(RebuildHeader).Append('\n'); header = true; }
                    sb.Append(d).Append('\n');
                }
            var body = sb.ToString().TrimEnd('\n');
            if (body.Length == 0) body = NoDiagnosticsLabel;
            return body + "\n" + DiagnosticsFooter;
        }

        static void AppendWarningsAndLoad(StringBuilder sb, CharacterEntry entry, IEnumerable<string> diagnostics)
        {
            if (entry != null) foreach (var w in entry.Warnings) sb.Append("⚠ ").Append(w).Append('\n');
            if (diagnostics != null) foreach (var d in diagnostics) sb.Append(d).Append('\n');
        }

        /// <summary>매니페스트 저장 실패 알림 본문. 파일명이 전 캐릭터 공통(lucia.character.json — 레거시 명명)이라
        /// 파일명만 보여주면 "루시아 에러"로 오인한다(2026-08-29 제보) — 캐릭터 표시명과 잠금 힌트를 함께 담는다.</summary>
        public static string ManifestSaveFailedMessage(string displayName)
        {
            var who = string.IsNullOrEmpty(displayName) ? "캐릭터 설정" : "'" + displayName + "'의 캐릭터 설정";
            return who + "(" + CharacterManifest.FileName + ")을 저장하지 못했습니다.\n"
                 + "다른 프로그램(백신·압축 프로그램 등)이 파일을 잠갔을 수 있습니다 — 잠시 후 다시 시도하세요.";
        }

        // ── 모션 체크리스트(스펙 2026-09-09) ──
        public enum MotionListKind { Idle, Touch, React, Group }
        public enum MotionSource { Author, Program, Builtin }
        public enum Preset { AuthorFirst, Program, All }

        public static MotionSource SourceOf(string file, bool isBuiltin)
            => isBuiltin ? MotionSource.Builtin : AutoGen.Live2DAutoSet.IsOwnFile(file) ? MotionSource.Program : MotionSource.Author;

        public static string SourceBadge(MotionSource s)
            => s == MotionSource.Builtin ? "[내장]" : s == MotionSource.Program ? "[자동 생성]" : "[캐릭터]";   // 사용자 어휘(2026-09-09): 캐릭터 폴더 / 만들기 / 앱 내장

        /// <summary>목록 종류가 받는 2D 자동 생성물 갈래(스펙 §5-2·§5-3) — 후보 목록과 일괄 선택이 같은 사다리를 쓴다.
        /// 민감하지 않은 그룹은 None(생성물 몫이 없다).</summary>
        public static AutoGen.Live2DAutoSet.OwnList OwnListFor(MotionListKind kind, string groupName)
            => kind == MotionListKind.Idle ? AutoGen.Live2DAutoSet.OwnList.Idle
             : kind == MotionListKind.Touch ? AutoGen.Live2DAutoSet.OwnList.Touch
             : kind == MotionListKind.React ? AutoGen.Live2DAutoSet.OwnList.React
             : groupName == Vrm.VrmBoneGroups.Chest ? AutoGen.Live2DAutoSet.OwnList.Chest
             : groupName == Vrm.VrmBoneGroups.LowerBody ? AutoGen.Live2DAutoSet.OwnList.Lower : AutoGen.Live2DAutoSet.OwnList.None;

        /// <summary>목록 종류별 폴더 후보(스펙 §5-2): 2D는 .motion3.json 중 단계 토큰 파일을 대기/터치/반응에서 빼고(민감 그룹 행에만),
        /// 반응은 이름에 "react"가 든 파일만. 3D는 .vrma 전부(반응도 전부 — 원작자가 고른다). 정렬은 Filter()의 Ordinal.</summary>
        public static List<string> ListCandidates(MotionListKind kind, IEnumerable<string> folderFiles, bool isVrm, string groupName)
        {
            var all = isVrm ? VrmaFiles(folderFiles) : MotionFiles(folderFiles);
            if (isVrm) return all;
            bool Staged(string f) => Vrm.Motion.DefaultVrmaScan.StageOfName(f) >= 0;
            switch (kind)
            {
                case MotionListKind.React: return all.Where(f => !Staged(f) && f.IndexOf("react", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                case MotionListKind.Group:
                    // 단계 토큰 파일은 민감 그룹(Chest/LowerBody) 행에만 — 그것도 그 그룹 몫(oma_..._chest_/_lower_)만.
                    // 비민감 그룹은 OwnList.None이라 == 비교로 두면 oma_가 아닌 원작자 단계 파일까지 들어온다(OwnFileList도 None).
                    var own = OwnListFor(kind, groupName);
                    return own == AutoGen.Live2DAutoSet.OwnList.None
                        ? all.Where(f => !Staged(f)).ToList()
                        : all.Where(f => !Staged(f) || AutoGen.Live2DAutoSet.OwnFileList(f) == own).ToList();
                default: return all.Where(f => !Staged(f)).ToList();
            }
        }

        /// <summary>목록 종류별 3D 내장 키(스펙 §5-2): 대기 idle/*, 터치 touch/* 중 chest·lower 제외, 반응 react/*, 민감 그룹은 자기 부위만.</summary>
        public static List<string> BuiltinKeysFor(MotionListKind kind, IEnumerable<string> builtinKeys, string groupName)
        {
            var keys = (builtinKeys ?? Array.Empty<string>()).Where(k => !string.IsNullOrEmpty(k)).OrderBy(k => k, StringComparer.Ordinal);
            switch (kind)
            {
                case MotionListKind.Idle: return keys.Where(k => k.StartsWith("idle/", StringComparison.Ordinal)).ToList();
                case MotionListKind.React: return keys.Where(k => k.StartsWith("react/", StringComparison.Ordinal)).ToList();
                case MotionListKind.Touch:
                    return keys.Where(k => k.StartsWith("touch/", StringComparison.Ordinal) && !Vrm.VrmBoneGroups.IsSensitiveFolder(MotionChecklistMigration.TouchPartOfKey(k))).ToList();
                default:
                    var folder = Vrm.VrmBoneGroups.TouchFolderOf(groupName);
                    if (!Vrm.VrmBoneGroups.IsSensitiveFolder(folder)) return new List<string>();
                    return keys.Where(k => k.StartsWith("touch/" + folder + "/", StringComparison.Ordinal)).ToList();
            }
        }

        /// <summary>일괄 선택(스펙 §5-3). 원작자 파일 연결은 AuthorFirst/All에서 건드리지 않는다(자동 배정이 정한 것). Program은 원작자를 뺀다.
        /// 2D 프로그램 후보는 목록 종류별 파일명 규약(OwnFileList)으로 고른다 — Apply(만들기)와 같은 배정.</summary>
        public static void ApplyPreset(CharacterManifest m, IEnumerable<string> folderFiles, IReadOnlyCollection<string> builtinKeys, Preset preset)
        {
            if (m == null) return;
            bool vrm = m.Kind == CharacterKind.Vrm;
            var files = folderFiles?.ToList() ?? new List<string>();
            var ownFiles = vrm ? new List<string>() : MotionFiles(files).Where(AutoGen.Live2DAutoSet.IsOwnFile).ToList();
            string[] Own(MotionListKind kind, string groupName)
            {
                if (vrm) return Array.Empty<string>();
                var want = OwnListFor(kind, groupName);
                return want == AutoGen.Live2DAutoSet.OwnList.None ? Array.Empty<string>() : ownFiles.Where(f => AutoGen.Live2DAutoSet.OwnFileList(f) == want).ToArray();
            }
            string[] Merge(string[] list, MotionListKind kind, string groupName)
            {
                // 비민감 파츠 그룹은 프리셋이 건드리지 않는다(스펙 §5-3) — 프로그램 대안(oma_ 몫)이 없어서
                // [기본 모션만]이 그대로 목록을 비워 버린다. 원작자 클립이 그 그룹의 존재 이유다.
                if (kind == MotionListKind.Group && OwnListFor(kind, groupName) == AutoGen.Live2DAutoSet.OwnList.None) return list;
                // 3D 매니페스트 파일은 전부 원작자다(oma_ 이름을 써도 생성기가 만든 게 아니다) — 이름으로 빼면 3D All/AuthorFirst가 목록을 지운다.
                var author = (list ?? Array.Empty<string>()).Where(f => !string.IsNullOrEmpty(f) && (vrm || !AutoGen.Live2DAutoSet.IsOwnFile(f))).ToArray();
                var own = Own(kind, groupName);
                switch (preset)
                {
                    case Preset.AuthorFirst: return author.Length > 0 ? author : (list ?? Array.Empty<string>());
                    case Preset.Program: return own;
                    default: return author.Concat(own.Where(o => !Contains(author, o))).ToArray();
                }
            }
            m.idleMotions = Merge(m.idleMotions, MotionListKind.Idle, null);
            m.touchMotions = Merge(m.touchMotions, MotionListKind.Touch, null);
            m.reactMotions = Merge(m.reactMotions, MotionListKind.React, null);
            foreach (var g in m.partGroups ?? Array.Empty<PartGroup>()) if (g != null) g.motions = Merge(g.motions, MotionListKind.Group, g.name);
            if (!vrm) { m.builtinDisabled = Array.Empty<string>(); return; }
            if (preset == Preset.AuthorFirst)
            {
                // §3-2의 3D author 규칙을 처음부터 다시 계산 — 변환기와 같은 코드를 쓴다
                // 프로브는 읽기 전용 입력이어야 한다 — Apply는 목록과 g.motions를 그 자리에서 갈아 끼우므로 그룹까지 깊은 복사한다
                // (얕게 넘기면 프리셋이 실 매니페스트의 목록을 조용히 바꾼다 = §5-3 "3D는 목록 그대로" 위반).
                var probe = new CharacterManifest
                {
                    type = "Vrm", motionSource = "author", schemaVersion = 2,
                    idleMotions = m.idleMotions?.ToArray(), touchMotions = m.touchMotions?.ToArray(), reactMotions = m.reactMotions?.ToArray(),
                    partGroups = m.partGroups?.Select(g => g == null ? null : new PartGroup
                    {
                        name = g.name, bones = g.bones, drawableIdPrefixes = g.drawableIdPrefixes, motions = (string[])g.motions?.Clone(),
                    }).ToArray(),
                };
                MotionChecklistMigration.Apply(probe, builtinKeys);
                m.builtinDisabled = probe.builtinDisabled;
            }
            else m.builtinDisabled = Array.Empty<string>();
        }
    }
}
