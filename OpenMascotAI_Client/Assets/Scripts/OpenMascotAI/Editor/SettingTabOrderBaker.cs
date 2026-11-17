// ──────────────────────────────────────────────────────────────────────────────
// Editor/SettingTabOrderBaker.cs
// MainScene 설정창 탭 순서의 정본(Order 표). NavButtons·ContentArea 페이지를 그 순서로 정렬하고 그룹 경계 구분선·버튼 높이·나브 라벨(탭 이름)을
// 맞춘 뒤 PanelManager.tabs / NavRailSelection.Markers / SettingController.tabButtons 를 같은 순서로 다시 쓴다.
// 메뉴 Tools/OpenMascotAI/Bake Setting Tab Order 또는 -executeMethod ...SettingTabOrderBaker.Bake. 멱등(구분선은 재사용).
// 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-5): 14탭 → 11탭 — 없앤 탭의 나브 버튼(RetiredNavs)을 지우고, 세로 예산에 메뉴 맨 아래
// '고급 설정 보기' 스위치 줄(Layout/NavRailMetrics — 런타임 AdvancedViewSwitch와 같은 상수)을 더한다. 실행 순서: SettingsLayoutBaker.Bake(카드 옮기기·
// 빈 페이지 지우기) → 이 베이커. 옛 개별 탭 베이커(SoundTabBaker·UpdateTabBaker·DebugTabBaker·JarvisTabBaker 등)는 옛 탭 번호를 상수로 들고 있어
// 재실행 금지(그 머리 주석).
// EN: Single source of truth for the settings-window tab order. Sorts nav buttons and content pages, inserts group dividers,
//     normalizes button height, bakes the nav labels and rewrites the three index-bound serialized arrays; removes the nav
//     buttons of the tabs merged in the 2026-10 restructure and budgets the "Show advanced" switch row. Idempotent.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Settings;
using TMPro;

using OpenMascotAI.GUI.Window;
using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 탭 **순서의 정본**(멱등 베이크).
    ///
    /// 이 파일이 생기기 전에는 순서의 주인이 없었다 — 탭을 새로 만들 때마다 각 베이커가
    /// "맨 뒤에 붙이고 내가 마지막인지 확인"했고, 그 결과 화면 순서가 개발 순서 그대로
    /// 굳었다(자비스가 13번째, 초기화가 가이드·About 사이). 게다가 13개 × 40px + 간격은
    /// 레일 높이를 넘겨 마지막 버튼이 잘려 보이지 않았다(2026-08-26 제보).
    ///
    /// 이제 순서·구분선·치수·탭 이름은 <see cref="Order"/> 하나가 소유하고, 개별 탭 베이커는
    /// 만들고 등록만 한 뒤 <see cref="Apply"/>를 불러 배치를 맡긴다(2026-10 탭 재구성 뒤로는 그 베이커들을 다시 돌리지 않는다).
    ///
    /// 바꾸는 것:
    ///  · 없앤 탭의 나브 버튼(RetiredNavs) 삭제 — 그 페이지는 SettingsLayoutBaker가 카드를 옮긴 뒤 지운다(먼저 돌린다)
    ///  · NavButtons 자식과 ContentArea 페이지를 Order 순서로 정렬
    ///  · 그룹이 바뀌는 자리에 얇은 구분선 삽입(그룹 헤더 텍스트는 두지 않는다 — 세로 예산 부족)
    ///  · 버튼 높이·간격을 컴팩트 값으로 통일하고 NavButtons 높이를 실제 내용 높이로, 나브 라벨을 Order.Label로
    ///  · PanelManager.tabs / NavRailSelection.Markers / SettingController.tabButtons 재작성
    ///
    /// 런타임 탭 인덱스는 UiRuntimeBootstrap.WireNavRail이 **Button을 가진 자식만** 모아
    /// 만들므로, 구분선이 자식으로 끼어도 인덱스는 UISettingEnums.TabsEnum과 일치한다.
    /// </summary>
    public static class SettingTabOrderBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string PanelPath = "GUI/TotalCanvas/SettingPanel";
        const string DividerPrefix = "Divider_";
        const string SelectedName = "Selected";
        const string LabelName = "Label";
        /// <summary>
        /// 나브 라벨 자동 크기의 하한(px) — 라벨 칸보다 긴 이름만 줄어든다(위는 UiTheme.FontSmall). 한국어 이름은 모두 FontSmall 그대로 들어가고, 영어
        /// 'Server connection'(스펙 §5-3)이 넘쳐 레일 밖으로 나가던 것을 막는다(2026-10-16 계획 검증 캡처).
        /// </summary>
        const float LabelMinSize = 12f;

        // 세로 치수는 Layout/NavRailMetrics 하나에서 — 런타임 '고급 설정 보기' 스위치(AdvancedViewSwitch)와 같은 상수를 본다(스펙 §2-3).
        /// <summary>탭 버튼 높이(px) — NavRailMetrics.ButtonHeight.</summary>
        const float ButtonHeight = NavRailMetrics.ButtonHeight;
        /// <summary>세로 레이아웃 간격(px) — NavRailMetrics.Spacing.</summary>
        const float Spacing = NavRailMetrics.Spacing;
        /// <summary>구분선 항목의 높이(px) — 가운데 1px 선 + 위아래 여백(NavRailMetrics.DividerHeight).</summary>
        const float DividerHeight = NavRailMetrics.DividerHeight;
        /// <summary>구분선의 좌우 여백(px).</summary>
        const float DividerInset = 10f;

        /// <summary>
        /// 탭 정본 순서. 인덱스가 곧 UISettingEnums.TabsEnum 값이고(SelfCheck가 강제),
        /// Group이 바뀌는 경계마다 구분선이 들어간다. Label은 나브 라벨(Nav_…/Label)에 굽는 탭 이름이다(번역 키 원문 — SettingsLayoutSpec의 상수라
        /// 번역 도구가 읽는다). 나브 오브젝트·페이지 이름은 내부 이름이라 그대로 둔다(Nav_기타의 라벨이 '일반').
        ///
        /// 순서 기준: 캐릭터 → 기능 → 관리 → 도움말 → 고급(맨 아래 따로 떨어진 묶음).
        /// 자주 여는 것을 위로, 한 번 정하면 잘 안 여는 것을 아래로 둔다. 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-1)으로
        /// 음성+사운드 → 소리·마이크(Voice), 잠금+비밀번호 → 잠금(Lock), 초기화 → 일반(Etc) 맨 아래 카드, 디버그 → 고급 전용 '개발자 도구'.
        /// 개발자 도구는 '고급 설정 보기'가 꺼져 있으면 런타임(SettingsViewFilter)이 버튼과 그 앞 구분선(Divider_고급)을 숨긴다.
        /// 캐릭터(Live2D)가 0번인 것은 유지 — 설정창을 열 때 선택되는 기본 탭이다
        /// (NavRailSelection.OnEnable → Select(0)).
        /// </summary>
        public static readonly (UISettingEnums.TabsEnum Tab, string Nav, string Page, string Group, string Label)[] Order =
        {
            (UISettingEnums.TabsEnum.Live2D,   "Nav_Live2D",   "Menu",       "캐릭터", SettingsLayoutSpec.TabCharacter),
            (UISettingEnums.TabsEnum.Graphic,  "Nav_그래픽",    "Graphic",    "캐릭터", SettingsLayoutSpec.TabGraphic),

            (UISettingEnums.TabsEnum.Jarvis,   "Nav_자비스",    "Jarvis",     "기능",   SettingsLayoutSpec.TabJarvis),
            (UISettingEnums.TabsEnum.Voice,    "Nav_음성",      "Voice",      "기능",   SettingsLayoutSpec.TabSoundMic),
            (UISettingEnums.TabsEnum.Server,   "Nav_서버",      "Monitoring", "기능",   SettingsLayoutSpec.TabServer),
            (UISettingEnums.TabsEnum.Etc,      "Nav_기타",      "Etc",        "기능",   SettingsLayoutSpec.TabGeneral),

            (UISettingEnums.TabsEnum.Lock,     "Nav_잠금",      "Lock",       "관리",   SettingsLayoutSpec.TabLock),
            (UISettingEnums.TabsEnum.Update,   "Nav_업데이트",   "Update",     "관리",   SettingsLayoutSpec.TabUpdate),

            (UISettingEnums.TabsEnum.Guide,    "Nav_가이드",    "Guide",      "도움말", SettingsLayoutSpec.TabHelp),
            (UISettingEnums.TabsEnum.About,    "Nav_About me", "About",      "도움말", SettingsLayoutSpec.TabAbout),

            (UISettingEnums.TabsEnum.Debug,    "Nav_디버그",    "Debug",      "고급",   SettingsLayoutSpec.TabDeveloper),
        };

        /// <summary>2026-10 탭 재구성으로 없앤 탭의 나브 버튼 — Apply가 지운다(페이지는 SettingsLayoutBaker가 카드를 옮긴 뒤 지운다 — SettingsLayoutSpec.RetiredPages).</summary>
        public static readonly string[] RetiredNavs = { "Nav_사운드", "Nav_비밀번호", "Nav_초기화" };

        /// <summary>탭 개수 — TabsEnum과 같아야 한다(SelfCheck).</summary>
        public static int TabCount => Order.Length;

        /// <summary>나브 오브젝트 이름 → 탭 인덱스. 개별 탭 베이커가 자기 자리를 확인할 때 쓴다.</summary>
        public static int TabIndexOfNav(string navName)
        {
            for (int i = 0; i < Order.Length; i++)
                if (Order[i].Nav == navName) return i;
            throw new Exception("Order에 없는 나브: " + navName);
        }

        /// <summary>NavButtons 안에서 그 나브가 몇 번째 **탭**인지(구분선은 세지 않는다). 없으면 -1.</summary>
        public static int TabPositionOfNav(Transform navButtons, string navName)
        {
            int pos = 0;
            foreach (Transform child in navButtons)
            {
                if (child.GetComponent<Button>() == null) continue;
                if (child.name == navName) return pos;
                pos++;
            }
            return -1;
        }

        /// <summary>MainScene을 열어 SettingPanel에 Apply를 적용하고 저장한다(SelfCheck는 Apply 안에서 돈다).</summary>
        [MenuItem("Tools/OpenMascotAI/Bake Setting Tab Order")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = FindInScene(scene, PanelPath) ?? throw new Exception(PanelPath + " 없음");
            Apply(panel);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[SettingTabOrderBaker] OK — " + string.Join(" / ", Order.Select(o => o.Nav + "=" + o.Label)));
        }

        /// <summary>
        /// 설정 패널 하나에 정본 순서를 적용한다(멱등). 개별 탭 베이커가 자기 탭을 만든 뒤
        /// SelfCheck 직전에 부른다 — 새 탭이 어디에 붙든 최종 자리는 여기서 정해진다.
        /// </summary>
        public static void Apply(Transform settingPanel)
        {
            var navRail = settingPanel.Find("NavRail") ?? throw new Exception("NavRail 없음");
            var navButtons = navRail.Find("NavButtons") ?? throw new Exception("NavButtons 없음");
            var contentArea = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");
            var selection = navRail.GetComponent<NavRailSelection>() ?? throw new Exception("NavRailSelection 없음");
            var pm = Object.FindFirstObjectByType<PanelManager>(FindObjectsInactive.Include) ?? throw new Exception("PanelManager 없음");
            var sc = Object.FindFirstObjectByType<SettingController>(FindObjectsInactive.Include) ?? throw new Exception("SettingController 없음");

            // 0) 없앤 탭의 나브 버튼을 지운다(2026-10 탭 재구성 — 재실행이면 이미 없다). 선택 마커·탭 버튼 배열은 아래 5)가 다시 쓴다.
            foreach (var retired in RetiredNavs)
            {
                var gone = navButtons.Find(retired);
                if (gone == null) continue;
                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(gone.gameObject);
                if (root != null && root != gone.gameObject)
                    throw new Exception(retired + "이 다른 프리팹 인스턴스(" + root.name + ") 안에 있어 지울 수 없다");
                Debug.Log("[SettingTabOrderBaker] 없앤 탭의 나브 버튼 삭제: " + retired);
                Object.DestroyImmediate(gone.gameObject);
            }

            // 1) 이제 필요 없는 구분선만 지운다. 남은 것은 아래에서 재사용한다 —
            //    매번 지웠다 새로 만들면 fileID가 바뀌어 내용이 같은데도 씬 diff가 생긴다.
            var wanted = new HashSet<string>();
            for (int i = 1; i < Order.Length; i++)
                if (Order[i].Group != Order[i - 1].Group) wanted.Add(DividerPrefix + Order[i].Group);
            for (int i = navButtons.childCount - 1; i >= 0; i--)
            {
                var child = navButtons.GetChild(i);
                if (child.name.StartsWith(DividerPrefix, StringComparison.Ordinal) && !wanted.Contains(child.name))
                    Object.DestroyImmediate(child.gameObject);
            }

            // 2) 정본 순서로 정렬 + 버튼 높이 통일
            var navs = new Transform[Order.Length];
            var pages = new Transform[Order.Length];
            for (int i = 0; i < Order.Length; i++)
            {
                navs[i] = navButtons.Find(Order[i].Nav) ?? throw new Exception("NavButtons/" + Order[i].Nav + " 없음");
                pages[i] = contentArea.Find(Order[i].Page) ?? throw new Exception("ContentArea/" + Order[i].Page + " 없음");
                navs[i].SetSiblingIndex(i);
                pages[i].SetSiblingIndex(i);

                var nrt = (RectTransform)navs[i];
                if (!Mathf.Approximately(nrt.sizeDelta.y, ButtonHeight))
                {
                    nrt.sizeDelta = new Vector2(nrt.sizeDelta.x, ButtonHeight);
                    MarkChanged(nrt);
                }

                // 탭 이름(나브 라벨) — 씬 TMP 본문이라 한국어 원문이 번역 키다(SceneLocalizer가 실행 때 바꾼다)
                var label = navs[i].Find(LabelName)?.GetComponent<TMP_Text>() ?? throw new Exception(Order[i].Nav + "/" + LabelName + " TMP 없음");
                if (label.text != Order[i].Label)
                {
                    label.text = Order[i].Label;
                    MarkChanged(label);
                }
                // 라벨 칸보다 긴 이름(영어)만 줄어든다 — 자동 크기 LabelMinSize~FontSmall(글자 크기 토큰 m_fontSize는 그대로 FontSmall)
                if (!label.enableAutoSizing || !Mathf.Approximately(label.fontSizeMin, LabelMinSize)
                    || !Mathf.Approximately(label.fontSizeMax, UiTheme.FontSmall))
                {
                    label.enableAutoSizing = true;
                    label.fontSizeMin = LabelMinSize;
                    label.fontSizeMax = UiTheme.FontSmall;
                    MarkChanged(label);
                }
            }

            // 3) 그룹 경계에 구분선 — 뒤에서부터 끼워 앞쪽 인덱스를 흔들지 않는다.
            for (int i = Order.Length - 1; i >= 1; i--)
            {
                if (Order[i].Group == Order[i - 1].Group) continue;
                var existing = navButtons.Find(DividerPrefix + Order[i].Group);
                var divider = (RectTransform)(existing != null ? existing : CreateDivider(navButtons, Order[i].Group));
                divider.SetSiblingIndex(navs[i].GetSiblingIndex());
                // 이미 있는 구분선도 지금 치수로(NavRailMetrics.DividerHeight — 2026-11-18 9 → 17px, 묶음 사이 여백). 선(Line)은 세로 가운데에
                // 붙어 있어 따라온다. 구분선을 다시 만들지 않아 fileID는 그대로다(1)과 같은 까닭).
                if (!Mathf.Approximately(divider.sizeDelta.y, DividerHeight))
                {
                    divider.sizeDelta = new Vector2(divider.sizeDelta.x, DividerHeight);
                    MarkChanged(divider);
                }
            }

            // 4) 레이아웃 값 — 간격과 컨테이너 높이를 실제 내용에 맞춘다.
            var vlg = navButtons.GetComponent<VerticalLayoutGroup>() ?? throw new Exception("NavButtons에 VerticalLayoutGroup 없음");
            if (!Mathf.Approximately(vlg.spacing, Spacing)) { vlg.spacing = Spacing; MarkChanged(vlg); }
            var brt = (RectTransform)navButtons;
            var content = ContentHeight();
            if (!Mathf.Approximately(brt.sizeDelta.y, content))
            {
                brt.sizeDelta = new Vector2(brt.sizeDelta.x, content);
                MarkChanged(brt);
            }

            // 5) 인덱스로 묶인 직렬화 배열 세 개를 같은 순서로 다시 쓴다.
            var markers = new GameObject[Order.Length];
            for (int i = 0; i < Order.Length; i++)
                markers[i] = navs[i].Find(SelectedName)?.gameObject
                             ?? throw new Exception(Order[i].Nav + "/" + SelectedName + " 없음");
            selection.Markers = markers;
            MarkChanged(selection);

            WriteList(pm, "tabs", pages.Select(p => (Object)p.gameObject).ToArray());
            WriteList(sc, "tabButtons", navs.Select(n => (Object)n.GetComponent<Button>()).ToArray());

            SelfCheck(settingPanel, navRail, navButtons, contentArea, selection, pm, sc);
        }

        /// <summary>구분선 항목 하나(1px 선을 세로 가운데 둔 빈 행)를 만든다.</summary>
        static Transform CreateDivider(Transform parent, string group)
        {
            var go = new GameObject(DividerPrefix + group, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, DividerHeight);

            var line = new GameObject("Line", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var lrt = (RectTransform)line.transform;
            lrt.SetParent(rt, false);
            lrt.anchorMin = new Vector2(0f, 0.5f);
            lrt.anchorMax = new Vector2(1f, 0.5f);
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.offsetMin = new Vector2(DividerInset, -0.5f);
            lrt.offsetMax = new Vector2(-DividerInset, 0.5f);
            var img = line.GetComponent<Image>();
            img.color = UiTheme.SurfaceBorder;
            img.raycastTarget = false;   // 좁은 레일에서 클릭을 먹지 않게

            return rt;
        }

        /// <summary>버튼 + 구분선 + 간격의 합(px) — NavRailMetrics.ButtonsHeight.</summary>
        static float ContentHeight() => NavRailMetrics.ButtonsHeight(Order.Length, DividerCount());

        /// <summary>Order에서 그룹이 바뀌는 경계 수 = 구분선 개수.</summary>
        static int DividerCount()
        {
            int n = 0;
            for (int i = 1; i < Order.Length; i++)
                if (Order[i].Group != Order[i - 1].Group) n++;
            return n;
        }

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>
        /// Apply 뒤 자가 검증 — Order와 TabsEnum의 개수·값 일치, 버튼/페이지 순서·높이·라벨, 그룹 경계마다 구분선 하나,
        /// 잔재 없음(없앤 나브·페이지 포함), Markers/tabs/tabButtons 배열 정합, 최소 창 크기에서 레일 세로 예산(메뉴 + '고급 설정 보기' 스위치 줄)
        /// 초과 여부. 어긋나면 예외.
        /// </summary>
        static void SelfCheck(Transform settingPanel, Transform navRail, Transform navButtons,
            Transform contentArea, NavRailSelection selection, PanelManager pm, SettingController sc)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            var enumCount = Enum.GetValues(typeof(UISettingEnums.TabsEnum)).Length;
            Must(Order.Length == enumCount, $"Order {Order.Length}개 != TabsEnum {enumCount}개");
            for (int i = 0; i < Order.Length; i++)
                Must((int)Order[i].Tab == i,
                    $"Order[{i}]가 {Order[i].Tab}(={(int)Order[i].Tab}) — TabsEnum 값과 자리가 어긋났다");

            // 버튼만 세었을 때의 순서가 곧 런타임 탭 인덱스다(WireNavRail과 같은 규칙).
            var buttons = new List<Transform>();
            foreach (Transform child in navButtons)
                if (child.GetComponent<Button>() != null) buttons.Add(child);
            Must(buttons.Count == Order.Length, $"탭 버튼 {buttons.Count}개 (기대 {Order.Length})");
            for (int i = 0; i < Order.Length; i++)
            {
                Must(buttons[i].name == Order[i].Nav, $"탭 {i}번이 {buttons[i].name} (기대 {Order[i].Nav})");
                Must(Mathf.Approximately(((RectTransform)buttons[i]).sizeDelta.y, ButtonHeight),
                    $"{Order[i].Nav} 높이 {((RectTransform)buttons[i]).sizeDelta.y} (기대 {ButtonHeight})");
                Must(contentArea.GetChild(i).name == Order[i].Page,
                    $"페이지 {i}번이 {contentArea.GetChild(i).name} (기대 {Order[i].Page})");
                var label = buttons[i].Find(LabelName)?.GetComponent<TMP_Text>();
                Must(label != null && label.text == Order[i].Label, $"{Order[i].Nav} 라벨 «{label?.text}» (기대 «{Order[i].Label}»)");
                Must(label.enableAutoSizing && Mathf.Approximately(label.fontSizeMin, LabelMinSize)
                     && Mathf.Approximately(label.fontSize, UiTheme.FontSmall),
                    $"{Order[i].Nav} 라벨 자동 크기 {label.enableAutoSizing}·하한 {label.fontSizeMin}·크기 {label.fontSize} (기대 켬·{LabelMinSize}·{UiTheme.FontSmall})");
            }
            foreach (var retired in RetiredNavs)
                Must(navButtons.Find(retired) == null, $"없앤 탭의 나브 버튼이 남아 있다 — {retired}");
            Must(contentArea.childCount == Order.Length,
                $"ContentArea 자식 {contentArea.childCount}개 (기대 {Order.Length}) — 없앤 페이지(Sound·Password·Reset)가 남았다(SettingsLayoutBaker 먼저)");

            // 구분선은 그룹이 바뀌는 자리에만, 그 자리마다 하나씩.
            for (int i = 1; i < Order.Length; i++)
            {
                bool boundary = Order[i].Group != Order[i - 1].Group;
                var gap = buttons[i].GetSiblingIndex() - buttons[i - 1].GetSiblingIndex();
                Must(gap == (boundary ? 2 : 1),
                    $"{Order[i].Nav} 앞의 구분선 상태가 그룹 경계와 다르다 (자식 간격 {gap}, 경계 {boundary})");
            }
            Must(navButtons.childCount == Order.Length + DividerCount(),
                $"NavButtons 자식 {navButtons.childCount}개 (기대 {Order.Length + DividerCount()}) — 잔재가 남았다");
            // 구분선 높이 — 세로 예산(ContentHeight·RequiredRailHeight)이 이 값으로 셈한다
            foreach (Transform child in navButtons)
                if (child.name.StartsWith(DividerPrefix, StringComparison.Ordinal))
                    Must(Mathf.Approximately(((RectTransform)child).sizeDelta.y, DividerHeight),
                        $"{child.name} 높이 {((RectTransform)child).sizeDelta.y} (기대 {DividerHeight})");

            Must(selection.Markers.Length == Order.Length, "Markers 길이 불일치");
            for (int i = 0; i < Order.Length; i++)
                Must(selection.Markers[i] != null && selection.Markers[i].transform.parent.name == Order[i].Nav,
                    $"Markers[{i}]가 {Order[i].Nav}의 것이 아님");
            Must(ListSize(pm, "tabs") == Order.Length && ListSize(sc, "tabButtons") == Order.Length, "직렬화 배열 길이 불일치");
            for (int i = 0; i < Order.Length; i++)
            {
                Must(ListRef(pm, "tabs", i) is GameObject page && page.name == Order[i].Page, $"tabs[{i}] != {Order[i].Page}");
                Must(ListRef(sc, "tabButtons", i) == buttons[i].GetComponent<Button>(), $"tabButtons[{i}] != {Order[i].Nav}");
            }

            // 세로가 실제로 들어가는지 — 창을 가장 작게 줄였을 때가 최악이다. 메뉴 맨 아래 '고급 설정 보기' 스위치 줄(런타임 AdvancedViewSwitch)까지 센다.
            var window = settingPanel.GetComponent<DraggableWindow>() ?? throw new Exception("SettingPanel에 DraggableWindow 없음");
            var navRect = (RectTransform)navButtons;
            var topInset = -navRect.anchoredPosition.y;
            Must(Mathf.Approximately(topInset, NavRailMetrics.TopInset),
                $"NavButtons 위 여백 {topInset} — NavRailMetrics.TopInset {NavRailMetrics.TopInset}과 다르다(스위치 줄 자리 계산이 어긋난다)");
            Must(Mathf.Approximately(navRect.sizeDelta.x, -2f * NavRailMetrics.SideInset),
                $"NavButtons 좌우 여백 {navRect.sizeDelta.x} — NavRailMetrics.SideInset × 2와 다르다(스위치 줄 폭이 메뉴와 어긋난다)");
            // NavRail은 세로 스트레치라 sizeDelta.y가 상하 여백의 합(음수)이다.
            var railAtMin = window.MinSize.y + ((RectTransform)navRail).sizeDelta.y;
            var need = NavRailMetrics.RequiredRailHeight(Order.Length, DividerCount());
            Must(need <= railAtMin,
                $"탭 {Order.Length}개 + 스위치 줄이 최소 창에서 레일을 넘는다 (필요 {need:F0} > 레일 {railAtMin:F0}) — " +
                "탭을 줄이거나 NavRailMetrics·DraggableWindow.MinSize.y를 고쳐라");
            Debug.Log($"[SettingTabOrderBaker] 세로 예산 — 메뉴 {ContentHeight():F0} + 스위치 줄 → 필요 {need:F0} / 레일 {railAtMin:F0}");
        }

        // ── 유틸 ────────────────────────────────────────────────────────────────
        /// <summary>"루트이름/자식/경로"를 씬 루트부터 따라가 찾는다. 없으면 null.</summary>
        static Transform FindInScene(Scene scene, string path)
        {
            int slash = path.IndexOf('/');
            string rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != rootName) continue;
                return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            }
            return null;
        }

        /// <summary>직렬화 배열/리스트 필드를 values로 통째로 다시 쓴다(길이 포함). 필드가 없으면 예외.</summary>
        static void WriteList(Component target, string listField, Object[] values)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(listField) ?? throw new Exception(target.GetType().Name + "." + listField + " 없음");
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>직렬화 배열 필드의 길이.</summary>
        static int ListSize(Component target, string listField) => new SerializedObject(target).FindProperty(listField).arraySize;

        /// <summary>직렬화 배열 필드의 index번째 오브젝트 참조.</summary>
        static Object ListRef(Component target, string listField, int index)
            => new SerializedObject(target).FindProperty(listField).GetArrayElementAtIndex(index).objectReferenceValue;

        /// <summary>프리팹 인스턴스 안의 변경은 Record를 불러야 씬에 오버라이드로 기록된다.</summary>
        static void MarkChanged(Component c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}
