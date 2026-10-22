// ──────────────────────────────────────────────────────────────────────────────
// Characters/Ui/MappingNames.cs
// 표정·모션 설정 창의 표시 이름(순수 — 캐릭터 앱 C8, 스펙 2026-10-16 character-app-ui §7): 자동 생성 파일(oma_…)은 이름표(AutoGenNames — Live2DMotionCatalog가
// 만드는 33개, 이름은 실측 때 동작을 보고 맞춘다 — 스펙 §15), 캐릭터 파일은 폴더·확장자를 뺀 이름(사용자 데이터 — 같은 목록에서 겹치면 폴더를 괄호로),
// 3D 표준 표정 키는 한국어 이름(VrmPresetNames). 줄 끝의 출처 표시('캐릭터'·'자동 생성'·'기본 제공'·'목록 밖')는 같은 라벨 안의 흐린 색 글자(RowLabel —
// 줄 프리팹은 그대로)이고, 원래 경로·키는 풍선 도움말(부르는 쪽 — GUI/CharacterUi/CharacterMappingController)에 둔다.
// 부르는 곳: CharacterUiModel(표정 고르기 목록)·Vrm/VrmSyntheticExpressions(합성 표정 이름)·CharacterMappingController(.Motions — 모션 줄). EditMode MappingNamesTests.
// EN: Display names for the expressions & motions window — a name table for the auto-generated oma_* files, folder/extension-free names for
//     the character's own files (user data; colliding names get the folder in parentheses), Korean names for the VRM preset keys, and the
//     dimmed source word that ends each motion row. The original path/key goes into a hover hint (caller).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using UnityEngine;

namespace OpenMascotAI.Characters.Ui
{
    /// <summary>표정·모션 설정 창의 표시 이름 — 이름표·폴더 빼기·겹침 괄호·출처 표시.</summary>
    public static class MappingNames
    {
        /// <summary>
        /// 자동 생성 파일 이름(폴더·확장자 없이, 소문자) → 한국어 이름(번역 키). Characters/AutoGen/Live2DMotionCatalog가 만드는 33개 — 표정 4·대기 11·터치 6·반응 4·
        /// 민감 부위 6·머리 2. 모션 이름은 대기·터치·반응·머리를 통틀어 겹치지 않는다(부위 목록은 단계 없는 모션을 모두 보인다 — 대기 '갸웃'과 터치 '갸우뚱').
        /// 표에 없는 oma_ 파일은 폴더·확장자를 뺀 이름 그대로(스펙 §7).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> AutoGenNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["oma_happy"] = "기쁨", ["oma_sad"] = "슬픔", ["oma_angry"] = "화남", ["oma_loading"] = "생각 중",   // loc-key — 표정(감정 칸과 같은 이름)
            ["oma_idle_breath"] = "숨쉬기", ["oma_idle_sway"] = "살랑살랑", ["oma_idle_look"] = "두리번", ["oma_idle_nod"] = "끄덕끄덕",   // loc-key — 대기
            ["oma_idle_tilt"] = "갸웃", ["oma_idle_happy_sway"] = "신나서 살랑", ["oma_idle_happy_hum"] = "콧노래", ["oma_idle_sad_droop"] = "축 처짐",   // loc-key
            ["oma_idle_sad_sigh"] = "한숨", ["oma_idle_angry_glance"] = "흘겨보기", ["oma_idle_angry_tap"] = "발 구르기",   // loc-key
            ["oma_touch_startle"] = "깜짝", ["oma_touch_happy"] = "기쁨", ["oma_touch_shy"] = "부끄러움",   // loc-key — 터치
            ["oma_touch_dislike"] = "싫음", ["oma_touch_tickle"] = "간지럼", ["oma_touch_tilt"] = "갸우뚱",   // loc-key
            ["oma_react_happy"] = "기쁨 반응", ["oma_react_sad"] = "슬픔 반응", ["oma_react_angry"] = "화남 반응", ["oma_react_loading"] = "생각 중 반응",   // loc-key — 반응
            ["oma_touch_chest_s0_flinch"] = "움찔 (가슴 1단계)", ["oma_touch_chest_s1_shrink_shake"] = "움츠리기 (가슴 2단계)",   // loc-key — 민감 부위
            ["oma_touch_chest_s2_swat_angry"] = "쳐 내기 (가슴 3단계)", ["oma_touch_lower_s0_guard"] = "가리기 (아래 1단계)",   // loc-key
            ["oma_touch_lower_s1_crouch_shy"] = "웅크리기 (아래 2단계)", ["oma_touch_lower_s2_stomp_angry"] = "발 구르며 화내기 (아래 3단계)",   // loc-key
            ["oma_touch_head_pat"] = "쓰다듬기", ["oma_touch_head_shake"] = "도리도리",   // loc-key — 머리
        };

        /// <summary>3D(VRM) 표준 표정 키 → 한국어 이름(번역 키) — 고르기 목록이 키("happy") 대신 보인다. 키는 풍선 도움말.</summary>
        public static readonly IReadOnlyDictionary<string, string> VrmPresetNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["happy"] = "기쁨", ["angry"] = "화남", ["sad"] = "슬픔", ["relaxed"] = "편안", ["surprised"] = "놀람", ["neutral"] = "무표정",   // loc-key
        };

        /// <summary>출처 표시 — 캐릭터 폴더에 있던 파일.</summary>
        public static string AuthorWord => Loc.T("캐릭터");
        /// <summary>출처 표시 — [표정·모션 만들기]로 만든 파일(oma_).</summary>
        public static string ProgramWord => Loc.T("자동 생성");
        /// <summary>출처 표시 — 앱에 들어 있는 3D 기본 세트.</summary>
        public static string BuiltinWord => Loc.T("기본 제공");
        /// <summary>출처 표시 — 폴더에서 찾지 못했지만 연결돼 있는 파일(옛 '연결됨' 배지).</summary>
        public static string OrphanWord => Loc.T("목록 밖");
        /// <summary>'목록 밖' 줄의 풍선 도움말 첫 줄(스펙 §7) — 다음 줄에 원래 경로.</summary>
        public static string OrphanTip => Loc.T("폴더에서 찾지 못했지만 연결돼 있는 파일이에요");

        /// <summary>모션 줄의 출처 표시(SourceOf의 셋 — '목록 밖'은 OrphanWord).</summary>
        public static string SourceWord(CharacterUiModel.MotionSource source)
            => source == CharacterUiModel.MotionSource.Builtin ? BuiltinWord : source == CharacterUiModel.MotionSource.Program ? ProgramWord : AuthorWord;

        /// <summary>자동 생성 이름 꼴 — "기쁨 (자동 생성)"(표정 고르기 목록·3D 합성 표정).</summary>
        public static string AutoGenLabel(string name) => Loc.F("{0} (자동 생성)", name ?? "");

        /// <summary>폴더와 확장자(첫 '.' 뒤 전부 — .exp3.json·.motion3.json·.vrma)를 뗀 이름, 대소문자 그대로. 빈 값은 "".</summary>
        public static string Stem(string relPath)
        {
            var n = CharacterPaths.NormalizeRelative(relPath);
            var name = n.Substring(n.LastIndexOf('/') + 1);
            int dot = name.IndexOf('.');
            return dot > 0 ? name.Substring(0, dot) : name;
        }

        /// <summary>폴더 부분("motion/sub") — 폴더 없이 놓인 파일은 "".</summary>
        public static string Folder(string relPath)
        {
            var n = CharacterPaths.NormalizeRelative(relPath);
            int slash = n.LastIndexOf('/');
            return slash > 0 ? n.Substring(0, slash) : "";
        }

        /// <summary>자동 생성 파일(oma_)이 이름표에 있으면 번역된 이름과 true.</summary>
        public static bool TryAutoGenName(string relPath, out string name)
        {
            name = null;
            if (!AutoGen.Live2DAutoSet.IsOwnFile(relPath)) return false;
            if (!AutoGenNames.TryGetValue(Stem(relPath).ToLowerInvariant(), out var ko)) return false;
            name = Loc.T(ko);
            return true;
        }

        /// <summary>
        /// 줄 이름 목록(relPaths와 같은 차례) — 이름표에 있는 자동 생성 파일은 그 이름, 나머지는 폴더·확장자를 뺀 이름. 표에 없는 이름이 같은 목록에서 겹치면
        /// (대소문자 무시) 폴더를 괄호로 붙인다("hiyori_m01 (motion)") — 폴더 없이 놓인 파일은 이름 그대로. 표 이름은 겹쳐도 그대로(출처 표시가 가른다).
        /// </summary>
        public static List<string> DisplayNames(IReadOnlyList<string> relPaths)
        {
            var list = relPaths ?? Array.Empty<string>();
            var names = new List<string>(list.Count);
            var fromTable = new List<bool>(list.Count);
            foreach (var p in list)
            {
                bool table = TryAutoGenName(p, out var auto);
                names.Add(table ? auto : Stem(p));
                fromTable.Add(table);
            }
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < names.Count; i++)
                if (!fromTable[i]) counts[names[i]] = counts.TryGetValue(names[i], out var c) ? c + 1 : 1;
            for (int i = 0; i < names.Count; i++)
            {
                if (fromTable[i] || counts[names[i]] < 2) continue;
                var folder = Folder(list[i]);
                if (folder.Length > 0) names[i] = names[i] + " (" + folder + ")";
            }
            return names;
        }

        /// <summary>
        /// 2D 표정 고르기 목록의 이름(relPaths와 같은 차례) — 자동 생성은 "기쁨 (자동 생성)", 캐릭터 파일은 DisplayNames(폴더·확장자 빼기·겹침 괄호).
        /// </summary>
        public static List<string> ExpressionLabels(IReadOnlyList<string> relPaths)
        {
            var list = relPaths ?? Array.Empty<string>();
            var names = DisplayNames(list);
            for (int i = 0; i < names.Count; i++)
                if (TryAutoGenName(list[i], out var auto)) names[i] = AutoGenLabel(auto);
            return names;
        }

        /// <summary>3D 표준 표정 키의 이름 — 표에 있으면 번역된 한국어 이름, 없으면(사용자 정의 키) 키 그대로.</summary>
        public static string VrmKeyLabel(string key)
            => key != null && VrmPresetNames.TryGetValue(key, out var ko) ? Loc.T(ko) : key ?? "";

        /// <summary>
        /// 모션 줄 라벨 — 이름(파일에서 온 글이라 TMP 태그로 읽지 않는다 — noparse) + 두 칸 + 출처 표시(흐린 색 — UiTheme.TextSecondary). 줄 프리팹(MotionRow)은 그대로 둔다.
        /// </summary>
        public static string RowLabel(string name, string sourceWord)
            => "<noparse>" + (name ?? "") + "</noparse>  <color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.TextSecondary) + ">" + (sourceWord ?? "") + "</color>";
    }
}
