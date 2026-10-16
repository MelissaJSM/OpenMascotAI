// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingsViewFilter.cs
// 설정 창 기본·고급 보기 거르기(스펙 2026-10-16 character-app-ui §4-3·§4-4) — 단계 표(Settings/SettingLevels)의 씬 대상을 ContentArea/<페이지>/
// Viewport/Content 아래에서 찾아 표지(SettingLevelTag)를 런타임에 달고(씬은 그대로), 코드로 만드는 줄은 만든 코드가 TagCodeRow로 Id를 넘긴다.
// 카드의 단계는 안의 줄들에서 저절로 나온다 — 카드 통째 줄("카드")이면 그 단계, 아니면 표에 적힌 행 단계 가운데 가장 잘 보이는 것(모두 고급이면
// 고급 카드). 카드와 단계가 같은 행에는 표지를 달지 않는다(그 행의 켜고 끄기는 원래 코드 몫 — 안티앨리어싱 모드별 세부·최대 프레임 줄).
// 이 단계(C1)는 명령행 -uiview simple|advanced가 있을 때만 거른다(그 실행에서만, 저장 안 함) — 없으면 표지만 달고 화면은 지금 그대로다.
// '고급 설정 보기' 스위치와 저장값(misc.showAdvanced)으로 거르는 것은 다음 단계(C2). 기동 자가 점검(SettingsLayoutCheck)이 MissingTargets를,
// 글 쏟기(-uitextdump, GUI/Localize/UiTextDump)가 UnclassifiedRows를 쓴다. 메인스레드 전용.
// EN: Settings view filter — tags scene targets from SettingLevels at runtime (scene untouched) and code rows via TagCodeRow; a
//     card's level comes from its rows. In this phase it only filters when -uiview is given; the switch arrives in the next phase.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정 창 기본·고급 보기 — 표지 달기·적용·대조(스펙 §4-3·§4-4).</summary>
    public static class SettingsViewFilter
    {
        const string HeaderName = "CardHeader";

        /// <summary>이번 실행의 보기 지정(-uiview) — simple이면 false, advanced면 true, 없으면 null. 저장하지 않는다.</summary>
        public static readonly bool? ViewOverride = UiDebugArgs.View(Environment.GetCommandLineArgs());

        /// <summary>거르는 중인가 — 이 단계는 -uiview가 있을 때만(없으면 지금 화면 그대로).</summary>
        public static bool Active => ViewOverride.HasValue;

        /// <summary>고급 항목을 보이는가(거르지 않을 때는 의미 없음).</summary>
        public static bool Advanced => ViewOverride ?? false;

        static Transform s_root;     // 설정 창 루트(SettingPanel) — Install이 정한다
        static bool s_installed;     // 이 씬에서 Install을 마쳤는가 — 뒤에 만든 코드 줄은 바로 적용한다

        /// <summary>
        /// 기동 때 한 번(UiRuntimeBootstrap.Install 끝) — 씬 줄에 표지를 달고, 거르는 중이면 보기를 적용한다. 개발 빌드는 표지 없는 줄을 경고 한 줄로.
        /// 코드 줄은 이보다 먼저(탭 컨트롤러 Bind) TagCodeRow로 표지가 달려 있다.
        /// </summary>
        public static void Install(Transform settingRt)
        {
            s_root = settingRt;
            s_installed = settingRt != null;
            if (settingRt == null) return;
            foreach (var page in SettingLevels.RowPages)
            {
                var content = ContentOf(settingRt, page);
                if (content != null) TagPage(page, content);
            }
            if (Active) Apply();
            if (Debug.isDebugBuild)
            {
                var loose = UnclassifiedRows(settingRt, null);
                if (loose.Count > 0)
                    Debug.LogWarning("[SettingsView] 단계 표지가 없는 설정 줄 " + loose.Count + "개 — Settings/SettingLevels에 더한다: " + string.Join(", ", loose));
            }
            Debug.Log("[SettingsView] 설치 — " + (Active ? (Advanced ? "-uiview advanced" : "-uiview simple") : "거르지 않음(-uiview 없음)"));
        }

        /// <summary>
        /// 코드로 만든 줄에 표지를 단다(만든 코드가 SettingLevels.Ids의 Id로 부른다). 표에 없는 Id면 표지를 달지 않고 개발 빌드에서 경고한다 —
        /// 표지 없는 줄로 남아 글 쏟기에서 실패로 센다. Install 뒤에 만든 줄이면 거르는 중일 때 바로 적용한다.
        /// </summary>
        public static void TagCodeRow(GameObject row, string id)
        {
            if (row == null) return;
            var entry = SettingLevels.Find(id);
            if (entry == null || !entry.IsCode)
            {
                if (Debug.isDebugBuild) Debug.LogWarning("[SettingsView] 단계 표에 없는 코드 줄 Id — " + id + " (" + row.name + ")");
                return;
            }
            var tag = SettingLevelTag.Attach(row, entry.Id, entry.Level);
            if (s_installed && Active) tag.ApplyView(SettingLevels.IsShown(entry.Level, Advanced));
        }

        /// <summary>지금 보기를 모든 표지에 적용한다(거르는 중일 때만 — 아니면 아무것도 하지 않는다).</summary>
        public static void Apply()
        {
            if (!Active || s_root == null) return;
            foreach (var tag in s_root.GetComponentsInChildren<SettingLevelTag>(true))
                tag.ApplyView(SettingLevels.IsShown(tag.Level, Advanced));
        }

        /// <summary>표에 있는데 씬에서 찾지 못한 씬 대상("페이지/대상") — 기동 자가 점검이 경고 한 줄로 남긴다(씬 드리프트).</summary>
        public static List<string> MissingTargets(Transform settingRt)
        {
            var missing = new List<string>();
            if (settingRt == null) { missing.Add("(설정 창 루트 없음)"); return missing; }   // loc-ignore — 로그용
            foreach (var page in SettingLevels.RowPages)
            {
                var content = ContentOf(settingRt, page);
                foreach (var e in SettingLevels.SceneEntries(page))
                    if (content == null || Resolve(content, e.TargetParts) == null) missing.Add(e.Id);
            }
            return missing;
        }

        /// <summary>
        /// 표지도 표의 행 줄도 없는 설정 줄("페이지/카드/행") — 카드 통째 줄이 없는 카드의 직계 자식 가운데 CardHeader·템플릿(*Template)·
        /// 런타임 예약 줄(SettingLevels.RuntimeRowPrefix)을 뺀 것. onlyPage가 있으면 그 페이지만. 페이지 통째 단계(개발자 도구·도움말·정보)는 보지 않는다.
        /// </summary>
        public static List<string> UnclassifiedRows(Transform settingRt, string onlyPage)
        {
            var loose = new List<string>();
            var area = settingRt != null ? settingRt.Find("ContentArea") : null;
            if (area == null) return loose;
            foreach (Transform pageTr in area)
            {
                var page = pageTr.name;
                if (onlyPage != null && page != onlyPage) continue;
                if (SettingLevels.TryGetPageLevel(page, out _)) continue;
                var content = pageTr.Find("Viewport/Content");
                if (content == null) continue;
                foreach (Transform card in content)
                {
                    if (!IsCard(card) || WholeCard(page, card.name) != null) continue;
                    foreach (Transform row in card)
                    {
                        if (!IsRow(row)) continue;
                        if (row.GetComponent<SettingLevelTag>() != null) continue;
                        if (SettingLevels.Find(page + "/" + card.name + "/" + row.name) != null) continue;
                        loose.Add(page + "/" + card.name + "/" + row.name);
                    }
                }
            }
            return loose;
        }

        // ── 표지 달기 ──
        /// <summary>한 페이지의 카드마다 카드 단계를 정해 표지를 달고, 카드보다 덜 보이는 행·자식에 따로 단다.</summary>
        static void TagPage(string page, Transform content)
        {
            foreach (Transform card in content)
            {
                if (!IsCard(card)) continue;
                var whole = WholeCard(page, card.name);
                SettingLevel cardLevel;
                if (whole != null) cardLevel = whole.Level;
                else if (!RowLevel(page, card, out cardLevel)) continue;   // 표에 행이 하나도 없는 카드(코드 줄만 — 자비스) — 카드 표지 없음
                if (cardLevel != SettingLevel.Basic) SettingLevelTag.Attach(card.gameObject, page + "/" + card.name, cardLevel);
                foreach (var e in SettingLevels.SceneEntries(page))
                {
                    var parts = e.TargetParts;
                    if (parts.Length < 2 || parts[0] != card.name) continue;
                    var target = Resolve(card, parts, 1);
                    if (target == null) continue;
                    // 행은 카드보다 덜 보일 때만(카드와 같으면 원래 코드의 켜고 끄기에 맡긴다), 자식은 단계가 Basic이 아닐 때만
                    bool own = parts.Length == 2 ? e.Level > cardLevel : e.Level != SettingLevel.Basic;
                    if (own) SettingLevelTag.Attach(target.gameObject, e.Id, e.Level);
                }
            }
        }

        /// <summary>카드 안에 실제로 있는 표의 행 줄 가운데 가장 잘 보이는 단계(Basic &lt; Advanced &lt; Hidden). 하나도 없으면 false.</summary>
        static bool RowLevel(string page, Transform card, out SettingLevel level)
        {
            level = SettingLevel.Hidden;
            bool any = false;
            foreach (var e in SettingLevels.SceneEntries(page))
            {
                var parts = e.TargetParts;
                if (parts.Length != 2 || parts[0] != card.name || card.Find(parts[1]) == null) continue;
                if (!any || e.Level < level) level = e.Level;
                any = true;
            }
            return any;
        }

        /// <summary>카드 통째 줄(대상 "카드")이 있으면 그 줄. 없으면 null.</summary>
        static SettingLevelEntry WholeCard(string page, string card)
        {
            var e = SettingLevels.Find(page + "/" + card);
            return e != null && e.IsScene && e.TargetParts.Length == 1 ? e : null;
        }

        // ── 찾기 ──
        static Transform ContentOf(Transform settingRt, string page) => settingRt.Find("ContentArea/" + page + "/Viewport/Content");

        /// <summary>대상 조각을 Content 아래에서 찾는다 — 같은 이름의 카드가 여럿이면(음성 탭 "Card") 나머지 조각이 있는 카드를 고른다.</summary>
        static Transform Resolve(Transform content, string[] parts)
        {
            if (parts.Length == 0) return null;
            foreach (Transform card in content)
            {
                if (card.name != parts[0] || !IsCard(card)) continue;
                var found = Resolve(card, parts, 1);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>from 아래로 parts[start..]를 차례로 찾는다(조각이 더 없으면 from).</summary>
        static Transform Resolve(Transform from, string[] parts, int start)
        {
            var cur = from;
            for (int i = start; i < parts.Length && cur != null; i++) cur = cur.Find(parts[i]);
            return cur;
        }

        /// <summary>카드 = CardHeader를 자식으로 가진 Content 직계 자식(옛 제목 오브젝트·빈 자리는 카드가 아니다).</summary>
        static bool IsCard(Transform t) => t.Find(HeaderName) != null;

        /// <summary>설정 줄 = 카드 직계 자식 가운데 머리·템플릿·런타임 예약 줄이 아닌 것.</summary>
        static bool IsRow(Transform t)
            => t.name != HeaderName
               && !t.name.EndsWith("Template", StringComparison.Ordinal)
               && !t.name.StartsWith(SettingLevels.RuntimeRowPrefix, StringComparison.Ordinal);
    }
}
