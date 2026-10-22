// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingsViewFilter.cs
// 설정 창 기본·고급 보기 거르기(스펙 2026-10-16 character-app-ui §4-1·§4-3·§4-4) — 단계 표(Settings/SettingLevels)의 씬 대상을 ContentArea/<페이지>/
// Viewport/Content 아래에서 찾아 표지(SettingLevelTag)를 런타임에 달고(씬은 그대로), 코드로 만드는 줄은 만든 코드가 TagCodeRow로 Id를 넘긴다.
// 카드의 단계는 안의 줄들에서 저절로 나온다 — 카드 통째 줄("카드")이면 그 단계, 아니면 표에 적힌 행 단계 가운데 가장 잘 보이는 것(모두 고급이면
// 고급 카드). 카드와 단계가 같은 행에는 표지를 달지 않는다(그 행의 켜고 끄기는 원래 코드 몫 — 안티앨리어싱 모드별 세부·최대 프레임 줄).
// 보기는 저장값 settings.json misc.showAdvanced('고급 설정 보기' — 메뉴 맨 아래 스위치 AdvancedViewSwitch가 SetAdvanced로 바꾸고 바로 저장, 처음엔
// 꺼짐)를 따른다(C2부터). 검사·촬영용 명령행 -uiview simple|advanced가 있으면 그 실행에서만 그 보기를 쓰고 저장하지 않는다(스위치로 바꿔도 저장 안 함).
// 고급 전용 탭(개발자 도구 — SettingLevels 페이지 통째 단계)은 고급이 꺼져 있으면 탭 버튼과 그 앞 구분선을 숨기고, 그 탭을 보던 중에 끄면 캐릭터
// 탭으로 옮긴다(스펙 §2-2). 행 순서를 정한 기본 카드(SettingsLayoutSpec)의 맨 아래 고급 줄 앞에는 "고급" 소제목 줄(AdvancedHeaderName)을 끼우고, 뒤 고급 줄이
// 상황으로 모두 숨으면 소제목도 숨긴다(C2 검토 후속 M2 — 대기 모션을 끈 반응 카드). 판정(숨은 탭·메뉴 칸·옮겨 갈 탭·소제목)은 순수 Settings/SettingsViewRules.
// 코드로 만든 카드의 맨 아래 고급 줄 앞 소제목은 그 코드가 InsertCodeAdvancedHeader로 끼운다(소리·마이크 탭 마지막 판정 줄 — 캐릭터 앱 C4b).
// 정적 상태(루트·구독·소제목 목록)는 새 씬을 읽기 시작할 때 UiRuntimeBootstrap.Install 첫머리가 ResetForScene으로 비운다(C1 검토 후속 M4·C2 검토 후속 M5).
// 기동 자가 점검(SettingsLayoutCheck)이 MissingTargets를, 글 쏟기(-uitextdump, GUI/Localize/UiTextDump)가 UnclassifiedRows를 쓴다. 메인스레드 전용.
// EN: Settings view filter — tags scene targets from SettingLevels at runtime (scene untouched) and code rows via TagCodeRow; a card's
//     level comes from its rows. Follows the saved "Show advanced" value (or -uiview for one run), hides the advanced-only tab button
//     and inserts the "Advanced" sub-heading above the advanced tail of basic cards.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정 창 기본·고급 보기 — 표지 달기·적용·대조·'고급 설정 보기' 바꾸기(스펙 §4-1·§4-3·§4-4).</summary>
    public static class SettingsViewFilter
    {
        const string HeaderName = "CardHeader";
        /// <summary>메뉴 구분선 이름 앞붙이 — Editor/SettingTabOrderBaker가 굽는 이름과 같다.</summary>
        const string DividerPrefix = "Divider_";
        /// <summary>기본 카드의 맨 아래 고급 줄 앞에 끼우는 "고급" 소제목 줄 이름(런타임 예약 앞붙이 — 기동 자가 점검·표지 없는 줄 찾기가 건너뛴다).</summary>
        public const string AdvancedHeaderName = SettingLevels.RuntimeRowPrefix + "Advanced";
        /// <summary>그 소제목 줄 높이(px) — 자비스 탭 소구역 제목(SubHeader)과 같다.</summary>
        const float AdvancedHeaderHeight = 34f;
        /// <summary>소제목 글자 왼쪽 여백(px) — 카드 행 라벨과 줄을 맞춘다.</summary>
        const float AdvancedHeaderInset = 16f;

        /// <summary>이번 실행의 보기 지정(-uiview) — simple이면 false, advanced면 true, 없으면 null. 저장하지 않는다.</summary>
        public static readonly bool? ViewOverride = UiDebugArgs.View(Environment.GetCommandLineArgs());

        static bool? s_sessionView;  // -uiview 실행에서 스위치로 바꾼 보기(저장하지 않는다) — 없으면 null

        /// <summary>고급 항목을 보이는가 — -uiview 실행이면 그 지정(스위치로 바꾼 값), 아니면 저장값 misc.showAdvanced(처음엔 꺼짐).</summary>
        public static bool Advanced => s_sessionView ?? ViewOverride ?? (SettingsService.Current != null && SettingsService.Current.misc.showAdvanced);

        /// <summary>'고급 설정 보기'가 바뀐 뒤(SetAdvanced) 알린다 — 메뉴 아래 스위치·숨긴 값 알림이 받는다. 새 씬을 읽기 시작하면(ResetForScene) 비운다.</summary>
        public static event Action<bool> ViewChanged;

        static Transform s_root;     // 설정 창 루트(SettingPanel) — Install이 정한다
        static SettingController s_ctrl;   // 숨은 탭을 보던 중에 끄면 캐릭터 탭으로 옮길 때 쓴다
        static bool s_installed;     // 이 씬에서 Install을 마쳤는가 — 뒤에 만든 코드 줄은 바로 적용한다
        // "고급" 소제목 줄과 그 뒤 고급 줄들(형제 순서) — 뒤 줄이 상황으로 모두 숨으면 소제목도 숨긴다(C2 검토 후속 M2)
        static readonly List<KeyValuePair<GameObject, Transform[]>> s_headers = new List<KeyValuePair<GameObject, Transform[]>>();
        static bool s_refreshingHeaders;   // 소제목을 맞추는 중(그 SetContext가 다시 부르지 않게)

        /// <summary>
        /// 새 씬을 읽기 시작할 때 한 번(UiRuntimeBootstrap.Install 첫머리 — 재시작·설정 초기화로 씬을 다시 올렸을 때 포함) 옛 씬의 정적 상태를 비운다:
        /// 루트·컨트롤러·설치 표식·"고급" 소제목 목록·ViewChanged 구독(파괴된 옛 스위치·알림 줄). 그 뒤에 만드는 코드 줄·구독은 새 씬 것이다
        /// (C1 검토 후속 M4·C2 검토 후속 M5 — 전에는 Install 안에서 비워, 그보다 먼저 단 구독이 사라질 수 있었다). -uiview 실행에서 스위치로 바꾼 보기는 그대로 둔다.
        /// </summary>
        public static void ResetForScene()
        {
            s_root = null;
            s_ctrl = null;
            s_installed = false;
            s_headers.Clear();
            ViewChanged = null;
        }

        /// <summary>
        /// 기동 때 한 번(UiRuntimeBootstrap.Install 끝) — 씬 줄에 표지를 달고, "고급" 소제목을 끼우고, 저장값(또는 -uiview)으로 보기를 적용한다.
        /// 개발 빌드는 표지 없는 줄을 경고 한 줄로. 코드 줄은 이보다 먼저(탭 컨트롤러 Bind) TagCodeRow로 표지가 달려 있다.
        /// </summary>
        public static void Install(Transform settingRt, SettingController ctrl)
        {
            s_root = settingRt;
            s_ctrl = ctrl;
            s_installed = settingRt != null;
            if (settingRt == null) return;
            foreach (var page in SettingLevels.RowPages)
            {
                var content = ContentOf(settingRt, page);
                if (content != null) TagPage(page, content);
            }
            int headers = InsertAdvancedHeaders(settingRt);
            Apply();
            int tailHidden = RefreshAdvancedHeaders();
            if (Debug.isDebugBuild)
            {
                var loose = UnclassifiedRows(settingRt, null);
                if (loose.Count > 0)
                    Debug.LogWarning("[SettingsView] 단계 표지가 없는 설정 줄 " + loose.Count + "개 — Settings/SettingLevels에 더한다: " + string.Join(", ", loose));
            }
            Debug.Log("[SettingsView] 설치 — " + ViewSource() + " · \"고급\" 소제목 " + headers + "곳(뒤 줄이 모두 숨어 감춘 곳 " + tailHidden + ")");
        }

        /// <summary>보기의 출처(로그용) — -uiview 지정 또는 저장값.</summary>
        static string ViewSource()
            => ViewOverride.HasValue ? (ViewOverride.Value ? "-uiview advanced" : "-uiview simple")
                                     : (Advanced ? "고급 켜짐(저장값)" : "고급 꺼짐(저장값)");   // loc-ignore 로그 전용(설치 줄)

        /// <summary>
        /// '고급 설정 보기'를 켜거나 끈다(메뉴 맨 아래 스위치·숨긴 값 알림 [보기]) — 트레이 토글과 같은 길로 Current에 바로 쓰고 바로 저장한다
        /// ([확인]·[취소]는 SettingsService.CarryOverExternalFields가 이월해 덮어쓰지 않는다). -uiview 실행에서는 저장하지 않고 그 실행에서만 바꾼다.
        /// 보기를 다시 적용하고, 끄는데 지금 고급 전용 탭을 보고 있으면 캐릭터 탭으로 옮긴 뒤(스펙 §2-2) ViewChanged를 알린다. 같은 값이면 아무것도 안 한다.
        /// </summary>
        public static void SetAdvanced(bool on)
        {
            if (on == Advanced) return;
            if (ViewOverride.HasValue) s_sessionView = on;
            else
            {
                SettingsService.EnsureInitialized();
                SettingsService.Current.misc.showAdvanced = on;
                SettingsService.Save();
            }
            Debug.Log("[SettingsView] 고급 설정 보기 → " + (on ? "켬" : "끔") + (ViewOverride.HasValue ? " (-uiview 실행 — 저장 안 함)" : " (저장)"));
            Apply();
            var move = s_ctrl != null
                ? SettingsViewRules.TabAfterViewChange(on, s_ctrl.SettingsOpen, s_ctrl.CurrentTab, IsTabHidden, (int)UISettingEnums.TabsEnum.Live2D)
                : null;
            if (move.HasValue) s_ctrl.OpenTab(move.Value);
            ViewChanged?.Invoke(on);
        }

        /// <summary>
        /// 그 탭(TabsEnum 값)이 지금 보기에서 숨는가 — 페이지 통째 단계(개발자 도구 = 고급 전용)가 지금 보기에서 보이지 않으면 true(SettingsViewRules.IsPageHidden).
        /// 자비스 open_tab·-settingstab이 숨은 탭을 열지 않을 때 쓴다(스위치를 대신 켜지 않는다 — 스펙 §2-4).
        /// </summary>
        public static bool IsTabHidden(int tabIndex) => SettingsViewRules.IsPageHidden(PageOfTab(tabIndex), Advanced);

        /// <summary>
        /// 코드로 만든 줄에 표지를 단다(만든 코드가 SettingLevels.Ids의 Id로 부른다). 표에 없는 Id면 표지를 달지 않고 개발 빌드에서 경고한다 —
        /// 표지 없는 줄로 남아 글 쏟기에서 실패로 센다. Install 뒤에 만든 줄이면 바로 지금 보기를 적용한다.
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
            // 씬을 다시 읽으면(재시작·설정 초기화) 새 씬의 코드 줄이 Install보다 먼저 만들어진다 — 그때 정적 s_installed는 옛 씬의 값이고 s_root는 파괴됐다
            // (Unity null). 옛 씬 기준으로 적용하지 않고 새 씬의 Install에 맡긴다(C1 검토 후속 M4).
            if (s_installed && s_root != null) tag.ApplyView(SettingLevels.IsShown(entry.Level, Advanced));
        }

        /// <summary>
        /// 코드로 만든 카드의 맨 아래 고급 줄 앞에 "고급" 소제목 줄을 끼운다(스펙 §4-3 — 씬 카드의 소제목과 같은 이름·모양; 캐릭터 앱 C4b — 소리·마이크 탭
        /// '내 목소리만 듣기'의 마지막 판정 줄). 소제목에는 그 줄과 같은 코드 Id 표지를 달아 고급이 꺼지면 함께 숨는다. 이미 있으면 그 줄 바로 앞으로 옮기기만
        /// 한다(멱등). 줄이 그 카드의 직계 자식이 아니거나 글꼴을 빌릴 카드 머리가 없으면 null.
        /// 한계(C4b 검토 후속): 씬 카드의 소제목과 달리 소제목 목록(s_headers)에 들지 않고 아래 줄들을 따라가지 않는다 — 보기(기본·고급)로만 숨고, 그 아래 줄이
        /// 상황 때문에 모두 숨어도(SetActive) 소제목은 남는다. 그래서 늘 보이는 고급 줄 위에만 쓴다(지금은 마지막 판정 줄 하나). 상황에 따라 숨는 줄 위에 쓰려면
        /// 그 줄들을 따라가게 고치고 테스트를 더한다.
        /// </summary>
        public static GameObject InsertCodeAdvancedHeader(Transform card, GameObject firstAdvancedRow, string id)
        {
            if (card == null || firstAdvancedRow == null || firstAdvancedRow.transform.parent != card) return null;
            var header = card.Find(AdvancedHeaderName);
            if (header == null) header = CreateAdvancedHeader(card);
            if (header == null) return null;
            int at = firstAdvancedRow.transform.GetSiblingIndex();   // 그 줄 바로 앞 — 앞에서 빼면 그 줄 자리가 하나 당겨진다
            header.SetSiblingIndex(header.GetSiblingIndex() < at ? at - 1 : at);
            TagCodeRow(header.gameObject, id);
            return header.gameObject;
        }

        /// <summary>지금 보기를 모든 표지와 고급 전용 탭 버튼에 적용한다(Install 전이면 아무것도 하지 않는다).</summary>
        public static void Apply()
        {
            if (s_root == null) return;
            bool advanced = Advanced;
            foreach (var tag in s_root.GetComponentsInChildren<SettingLevelTag>(true))
                tag.ApplyView(SettingLevels.IsShown(tag.Level, advanced));
            ApplyTabButtons();
        }

        /// <summary>
        /// 고급 전용 탭(페이지 통째 단계가 지금 보기에서 숨는 탭 — 개발자 도구)의 메뉴 버튼과 그 바로 앞 구분선을 숨기거나 되살린다(SetActive만 —
        /// 투명 창 알파 0 프레임 금지). 메뉴는 세로 레이아웃이라 숨긴 자리는 저절로 당겨진다. 버튼 i ↔ 탭 i(SettingTabOrderBaker가 같은 순서로 굽는다).
        /// 칸마다 보일지는 순수 SettingsViewRules.NavChildVisibility(C1 검토 후속 I2) — 여기는 칸의 종류를 읽고 적용만 한다.
        /// </summary>
        static void ApplyTabButtons()
        {
            var navButtons = s_root != null ? s_root.Find("NavRail/NavButtons") : null;
            if (navButtons == null) return;
            var children = new List<Transform>();
            var kinds = new List<NavChildKind>();
            foreach (Transform child in navButtons)
            {
                children.Add(child);
                kinds.Add(child.GetComponent<Button>() != null ? NavChildKind.Button
                    : child.name.StartsWith(DividerPrefix, StringComparison.Ordinal) ? NavChildKind.Divider : NavChildKind.Other);
            }
            var show = SettingsViewRules.NavChildVisibility(kinds, IsTabHidden);
            for (int i = 0; i < children.Count; i++)
                if (show[i].HasValue && children[i].gameObject.activeSelf != show[i].Value) children[i].gameObject.SetActive(show[i].Value);
        }

        /// <summary>
        /// 줄의 상황이 바뀌었다(SettingLevelTag.SetContext) — "고급" 소제목을 뒤 줄에 맞춘다(C2 검토 후속 M2). Install 전이거나 소제목을 맞추는 중이면 아무것도 안 한다.
        /// </summary>
        internal static void OnRowContextChanged()
        {
            if (s_installed && s_root != null) RefreshAdvancedHeaders();
        }

        /// <summary>
        /// "고급" 소제목마다 뒤 고급 줄 가운데 하나라도 상황으로 보이면 보이고, 모두 숨으면 숨긴다(SettingsViewRules.HeaderVisible — 단계로 숨는 것은 소제목의 고급
        /// 표지가 맡는다, SetContext로 합친다). 뒤 줄이 모두 숨어 감춘 소제목 수를 돌려준다(설치 로그).
        /// </summary>
        static int RefreshAdvancedHeaders()
        {
            if (s_refreshingHeaders) return 0;
            s_refreshingHeaders = true;
            int hidden = 0;
            try
            {
                foreach (var pair in s_headers)
                {
                    if (pair.Key == null) continue;
                    var tail = pair.Value;
                    var visible = new bool[tail.Length];
                    for (int i = 0; i < tail.Length; i++) visible[i] = tail[i] != null && SettingLevelTag.IsContextVisible(tail[i].gameObject);
                    bool show = SettingsViewRules.HeaderVisible(visible);
                    if (!show) hidden++;
                    SettingLevelTag.SetContext(pair.Key, show);
                }
            }
            finally { s_refreshingHeaders = false; }
            return hidden;
        }

        /// <summary>탭 자리의 페이지 이름 — PanelManager.Tabs(SettingTabOrderBaker가 TabsEnum 순서로 굽는다). 없거나 범위 밖이면 null.</summary>
        static string PageOfTab(int tabIndex)
        {
            var tabs = GameManager.Instance != null && GameManager.Instance.PanelManager != null ? GameManager.Instance.PanelManager.Tabs : null;
            if (tabs == null || tabIndex < 0 || tabIndex >= tabs.Count || tabs[tabIndex] == null) return null;
            return tabs[tabIndex].name;
        }

        /// <summary>
        /// 행 순서를 정한 기본 카드(SettingsLayoutSpec.Rows)의 맨 아래 고급 줄 앞에 "고급" 소제목 줄을 끼운다(스펙 §4-3, 멱등 — 이미 있으면 그대로).
        /// 자리는 단계 표의 행 단계로 정한다(SettingLevels.AdvancedTailStart — 고급 줄이 맨 아래에 모여 있고 앞에 기본 줄이 있을 때만). 소제목 줄은 고급
        /// 표지를 달아 고급이 꺼지면 함께 숨는다. 뒤 고급 줄(스펙 행 순서의 start부터)을 함께 적어 두어 RefreshAdvancedHeaders가 상황을 맞춘다. 끼운 수를 돌려준다.
        /// </summary>
        static int InsertAdvancedHeaders(Transform settingRt)
        {
            int inserted = 0;
            foreach (var page in SettingsLayoutSpec.PageIds)
            {
                var content = ContentOf(settingRt, page);
                if (content == null) continue;
                foreach (var spec in SettingsLayoutSpec.CardsOf(page))
                {
                    int start = SettingLevels.AdvancedTailStart(SettingLevels.SpecRowLevels(page, spec));
                    if (start <= 0) continue;
                    var card = content.Find(spec.Id);
                    var firstAdvanced = card != null ? card.Find(spec.Rows[start]) : null;
                    if (firstAdvanced == null) continue;
                    var header = card.Find(AdvancedHeaderName) ?? CreateAdvancedHeader(card);
                    if (header == null) continue;
                    int at = firstAdvanced.GetSiblingIndex();   // 첫 고급 줄 바로 앞 — 앞에서 빼면 그 줄 자리가 하나 당겨진다
                    header.SetSiblingIndex(header.GetSiblingIndex() < at ? at - 1 : at);
                    SettingLevelTag.Attach(header.gameObject, page + "/" + spec.Id + "/" + AdvancedHeaderName, SettingLevel.Advanced);
                    var tail = new List<Transform>();
                    for (int i = start; i < spec.Rows.Length; i++)
                    {
                        var row = card.Find(spec.Rows[i]);
                        if (row != null) tail.Add(row);
                    }
                    s_headers.Add(new KeyValuePair<GameObject, Transform[]>(header.gameObject, tail.ToArray()));
                    inserted++;
                }
            }
            return inserted;
        }

        /// <summary>
        /// "고급" 소제목 줄 하나를 카드 끝에 만든다 — 자비스 탭 소구역 제목(SubHeader)과 같은 모양(34px, 회색 굵은 본문 크기). 글꼴은 카드 머리에서 빌린다
        /// (런타임 TMP 기본 글꼴에는 한글이 없다). 카드의 세로 레이아웃이 폭을 정하고 높이는 sizeDelta(카드 VLG childControlHeight=0)와 LayoutElement가 정한다.
        /// </summary>
        static Transform CreateAdvancedHeader(Transform card)
        {
            var source = card.Find(HeaderName) != null ? card.Find(HeaderName).GetComponent<TMP_Text>() : null;
            if (source == null || source.font == null) return null;
            var go = new GameObject(AdvancedHeaderName, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(card, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, AdvancedHeaderHeight);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = AdvancedHeaderHeight;
            le.preferredHeight = AdvancedHeaderHeight;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            var lrt = (RectTransform)labelGo.transform;
            lrt.SetParent(rt, false);
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(AdvancedHeaderInset, 0f);
            lrt.offsetMax = new Vector2(-AdvancedHeaderInset, 0f);
            var tmp = labelGo.AddComponent<TextMeshProUGUI>();
            tmp.font = source.font;
            tmp.fontSharedMaterial = source.fontSharedMaterial;
            tmp.text = Loc.T("고급");
            tmp.fontSize = OpenMascotAI.Layout.UiTheme.FontBody;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = OpenMascotAI.Layout.UiTheme.TextSecondary;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return rt;
        }

        /// <summary>
        /// 단계 표 줄의 화면 줄 — 씬 줄은 대상("카드/행"·"카드/행/자식"·카드 통째), 코드 줄은 그 Id의 표지가 달린 첫 줄. 숨긴 값 알림 [보기]가 첫 칸으로
        /// 스크롤할 때 쓴다(HiddenValuesNotice). 못 찾으면 null.
        /// </summary>
        public static RectTransform RowOf(SettingLevelEntry entry)
        {
            if (entry == null || s_root == null) return null;
            var content = ContentOf(s_root, entry.Page);
            if (content == null) return null;
            if (entry.IsScene) return Resolve(content, entry.TargetParts) as RectTransform;
            foreach (var tag in content.GetComponentsInChildren<SettingLevelTag>(true))
                if (tag.Id == entry.Id) return tag.transform as RectTransform;
            return null;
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
        /// <summary>
        /// 한 페이지의 카드마다 카드 단계를 정해 표지를 달고, 카드보다 덜 보이는 행·자식에 따로 단다. 판정(카드 단계·따로 달지)은 순수 SettingLevels.CardLevel·
        /// NeedsOwnTag(EditMode SettingLevelsTests — C1 검토 후속 I2), 여기는 씬에서 찾고 붙이기만 한다.
        /// </summary>
        static void TagPage(string page, Transform content)
        {
            foreach (Transform card in content)
            {
                if (!IsCard(card)) continue;
                // 표에 행이 하나도 없는 카드(코드 줄만 — 자비스)는 카드 표지가 없다
                if (!SettingLevels.CardLevel(page, card.name, row => card.Find(row) != null, out var cardLevel)) continue;
                if (cardLevel != SettingLevel.Basic) SettingLevelTag.Attach(card.gameObject, page + "/" + card.name, cardLevel);
                foreach (var e in SettingLevels.SceneEntries(page))
                {
                    var parts = e.TargetParts;
                    if (parts.Length < 2 || parts[0] != card.name || !SettingLevels.NeedsOwnTag(e, cardLevel)) continue;
                    var target = Resolve(card, parts, 1);
                    if (target != null) SettingLevelTag.Attach(target.gameObject, e.Id, e.Level);
                }
            }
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
