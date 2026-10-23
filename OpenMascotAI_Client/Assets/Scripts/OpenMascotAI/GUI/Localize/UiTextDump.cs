// ──────────────────────────────────────────────────────────────────────────────
// GUI/Localize/UiTextDump.cs
// 실빌드 글 쏟기(스펙 2026-10-16 character-app-ui §10-1 나, 명령행 -uitextdump <파일> 전용) — 무인 촬영 인자(-settingstab·-logwindow·-mappingwindow)가 항목을
// 보여 줄 때마다 그 창 아래 지금 켜진 글(TMP — 서식 태그를 걷은 원문 통째, 말줄임으로 잘린 글도 끝까지)·드롭다운의 모든 선택지·입력칸 빈칸 안내 글을 모아
// 금지어 검사기 입력([{"lang","where","text"}], Layout/UiTextDumpModel)으로 파일에 다시 쓴다. 입력칸에 든 글(사용자 입력)과 표지(UiTextRole — 사용자 데이터·
// '▸ 자세히'·풍선 도움말) 아래 글은 모으지 않는다. 설정 페이지는 단계 표지가 없는 줄도 함께 적는다(SettingsViewFilter.UnclassifiedRows). 칸을 넘친 글(TMP 넘침·
// 말줄임, 줄바꿈 없는 글의 가로 넘침 — Layout/UiTextDumpModel.IsOverflowing, 캐릭터 앱 C9: TMP는 가로 넘침에 표시를 세우지 않는다)은 "overflow"로 함께 적는다
// (캐릭터 앱 C7·C8 — 한글 줄바꿈 규칙 전후·문구 전후 쏟기를 견주어 새로 잘리거나 넘친 글을 찾는다).
// 인자가 없으면 아무것도 하지 않는다 — 평소 비용 0. 쏟은 파일은 스크래치에만 둔다(커밋하지 않는다). 메인스레드 전용.
// EN: -uitextdump runtime dump of visible text (rich-text stripped), dropdown options and placeholders under a shown window, in the
//     simple-view checker format; skips typed input and UiTextRole-marked subtrees; settings pages also record unclassified rows.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.Localize
{
    /// <summary>-uitextdump 글 쏟기 — 보이는 글을 모아 검사기 입력 파일로 쓴다(인자가 없으면 무동작).</summary>
    public static class UiTextDump
    {
        /// <summary>쓸 파일(-uitextdump 값). 인자가 없으면 null.</summary>
        public static readonly string FilePath = UiDebugArgs.TextDumpPath(Environment.GetCommandLineArgs());

        /// <summary>글 쏟기를 하는가.</summary>
        public static bool Enabled => FilePath != null;

        static readonly UiTextDumpModel s_model = new UiTextDumpModel();

        /// <summary>root 아래 지금 켜진 글·드롭다운 선택지·빈칸 안내 글을 where로 모으고 파일을 다시 쓴다. 무동작이면(인자 없음·root 없음) 그냥 돌아간다.</summary>
        public static void Collect(string where, Transform root)
        {
            if (!Enabled || root == null) return;
            string lang = Loc.Language;
            var typed = new HashSet<TMP_Text>();   // 입력칸에 든 글 — 사용자 입력이라 모으지 않는다
            foreach (var input in root.GetComponentsInChildren<TMP_InputField>(true))
            {
                if (input.textComponent != null) typed.Add(input.textComponent);
                if (!input.gameObject.activeInHierarchy || UiTextRole.IsMarked(input.transform, root)) continue;
                if (input.placeholder is TMP_Text placeholder) s_model.Add(lang, where, placeholder.text);   // 칸이 차 있어도 빈칸 안내 글은 센다
            }
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(false))
            {
                if (!t.enabled || typed.Contains(t) || UiTextRole.IsMarked(t.transform, root)) continue;
                s_model.Add(lang, where, t.text);
                // TMP 표시(넘침·말줄임) + 줄바꿈 없는 글의 가로 넘침(TMP가 표시하지 않는다 — C7·C8 검토 후속 M-2)
                bool wraps = t.textWrappingMode == TextWrappingModes.Normal || t.textWrappingMode == TextWrappingModes.PreserveWhitespace;
                if (UiTextDumpModel.IsOverflowing(t.isTextOverflowing, t.isTextTruncated, wraps, t.enableAutoSizing, t.preferredWidth, t.rectTransform.rect.width))
                    s_model.AddOverflow(lang, where, PathOf(t.transform, root), t.text);
            }
            foreach (var dd in root.GetComponentsInChildren<TMP_Dropdown>(false))
            {
                if (UiTextRole.IsMarked(dd.transform, root)) continue;
                foreach (var option in dd.options) s_model.Add(lang, where, option.text);
            }
            Write();
        }

        /// <summary>root 아래 경로("카드/행/글") — 넘친 글의 자리 표시.</summary>
        static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (var cur = t; cur != null && cur != root; cur = cur.parent) parts.Add(cur.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>단계 표지가 없는 설정 줄("페이지/카드/행")을 where에 적고 파일을 다시 쓴다 — 수집 실행이 분류 누락으로 센다.</summary>
        public static void AddUnclassified(string where, IEnumerable<string> rows)
        {
            if (!Enabled || rows == null) return;
            foreach (var row in rows) s_model.AddUnclassified(Loc.Language, where, row);
            Write();
        }

        /// <summary>모은 것 전부를 파일에 다시 쓴다(UTF-8, BOM 없음) — 중간에 앱이 죽어도 그때까지 모은 것이 남는다.</summary>
        static void Write()
        {
            try
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(FilePath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(FilePath, s_model.ToJson(), new UTF8Encoding(false));
                Debug.Log("[UiTextDump] " + s_model.Count + "개 → " + FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UiTextDump] 쓰기 실패: " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}
