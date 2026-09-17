// ──────────────────────────────────────────────────────────────────────────────
// Editor/SettingTabOrderBaker.cs
// MainScene 설정창 탭 순서의 정본(Order 표). NavButtons·ContentArea 페이지를 그 순서로 정렬하고 그룹 경계 구분선·버튼 높이를 맞춘 뒤
// PanelManager.tabs / NavRailSelection.Markers / SettingController.tabButtons 를 같은 순서로 다시 쓴다.
// 메뉴 Tools/OpenMascotAI/Bake Setting Tab Order 또는 -executeMethod ...SettingTabOrderBaker.Bake. 멱등(구분선은 재사용).
// 개별 탭 베이커(SoundTabBaker·UpdateTabBaker·VoiceTabBaker 등)는 탭을 만든 뒤 Apply(panel)를 불러 배치를 맡긴다.
// EN: Single source of truth for the settings-window tab order. Sorts nav buttons and content pages,
//     inserts group dividers, normalizes button height and rewrites the three index-bound serialized arrays.
//     Idempotent; other tab bakers call Apply() after creating their tab.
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
    /// 이제 순서·구분선·치수는 <see cref="Order"/> 하나가 소유하고, 개별 탭 베이커는
    /// 만들고 등록만 한 뒤 <see cref="Apply"/>를 불러 배치를 맡긴다.
    ///
    /// 바꾸는 것:
    ///  · NavButtons 자식과 ContentArea 페이지를 Order 순서로 정렬
    ///  · 그룹이 바뀌는 자리에 얇은 구분선 삽입(그룹 헤더 텍스트는 두지 않는다 — 세로 예산 부족)
    ///  · 버튼 높이·간격을 컴팩트 값으로 통일하고 NavButtons 높이를 실제 내용 높이로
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

        /// <summary>탭 버튼 높이(px). 라벨이 13.5pt라 30px로도 넉넉하다 — 14탭이 최소 창(560) 레일 520에 들어가도록 32에서 줄였다(필요 515).</summary>
        const float ButtonHeight = 30f;
        /// <summary>세로 레이아웃 간격(px).</summary>
        const float Spacing = 3f;
        /// <summary>구분선 항목의 높이(px) — 가운데 1px 선 + 위아래 여백.</summary>
        const float DividerHeight = 9f;
        /// <summary>구분선의 좌우 여백(px).</summary>
        const float DividerInset = 10f;

        /// <summary>
        /// 탭 정본 순서. 인덱스가 곧 UISettingEnums.TabsEnum 값이고(SelfCheck가 강제),
        /// Group이 바뀌는 경계마다 구분선이 들어간다.
        ///
        /// 순서 기준: 캐릭터·화면 → 대화·기능 → 보안 → 관리 → 도움말.
        /// 자주 여는 것을 위로, 한 번 정하면 잘 안 여는 것을 아래로 둔다.
        /// 캐릭터(Live2D)가 0번인 것은 유지 — 설정창을 열 때 선택되는 기본 탭이다
        /// (NavRailSelection.OnEnable → Select(0)).
        /// </summary>
        public static readonly (UISettingEnums.TabsEnum Tab, string Nav, string Page, string Group)[] Order =
        {
            (UISettingEnums.TabsEnum.Live2D,   "Nav_Live2D",   "Menu",       "캐릭터"),
            (UISettingEnums.TabsEnum.Graphic,  "Nav_그래픽",    "Graphic",    "캐릭터"),

            (UISettingEnums.TabsEnum.Jarvis,   "Nav_자비스",    "Jarvis",     "기능"),
            (UISettingEnums.TabsEnum.Voice,    "Nav_음성",      "Voice",      "기능"),
            (UISettingEnums.TabsEnum.Sound,    "Nav_사운드",    "Sound",      "기능"),
            (UISettingEnums.TabsEnum.Server,   "Nav_서버",      "Monitoring", "기능"),
            (UISettingEnums.TabsEnum.Etc,      "Nav_기타",      "Etc",        "기능"),

            (UISettingEnums.TabsEnum.Lock,     "Nav_잠금",      "Lock",       "보안"),
            (UISettingEnums.TabsEnum.Password, "Nav_비밀번호",   "Password",   "보안"),

            (UISettingEnums.TabsEnum.Update,   "Nav_업데이트",   "Update",     "관리"),
            (UISettingEnums.TabsEnum.Reset,    "Nav_초기화",    "Reset",      "관리"),
            (UISettingEnums.TabsEnum.Debug,    "Nav_디버그",    "Debug",      "관리"),

            (UISettingEnums.TabsEnum.Guide,    "Nav_가이드",    "Guide",      "도움말"),
            (UISettingEnums.TabsEnum.About,    "Nav_About me", "About",      "도움말"),
        };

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
            Debug.Log("[SettingTabOrderBaker] OK — " + string.Join(" / ", Order.Select(o => o.Nav)));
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
            }

            // 3) 그룹 경계에 구분선 — 뒤에서부터 끼워 앞쪽 인덱스를 흔들지 않는다.
            for (int i = Order.Length - 1; i >= 1; i--)
            {
                if (Order[i].Group == Order[i - 1].Group) continue;
                var existing = navButtons.Find(DividerPrefix + Order[i].Group);
                var divider = existing != null ? (RectTransform)existing : CreateDivider(navButtons, Order[i].Group);
                divider.SetSiblingIndex(navs[i].GetSiblingIndex());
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

        /// <summary>버튼 + 구분선 + 간격의 합(px).</summary>
        static float ContentHeight()
        {
            int dividers = DividerCount();
            int children = Order.Length + dividers;
            return Order.Length * ButtonHeight + dividers * DividerHeight + (children - 1) * Spacing;
        }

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
        /// Apply 뒤 자가 검증 — Order와 TabsEnum의 개수·값 일치, 버튼/페이지 순서·높이, 그룹 경계마다 구분선 하나,
        /// 잔재 없음, Markers/tabs/tabButtons 배열 정합, 최소 창 크기에서 레일 세로 예산 초과 여부. 어긋나면 예외.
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
            }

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

            // 세로가 실제로 들어가는지 — 창을 가장 작게 줄였을 때가 최악이다.
            var window = settingPanel.GetComponent<DraggableWindow>() ?? throw new Exception("SettingPanel에 DraggableWindow 없음");
            var topInset = -((RectTransform)navButtons).anchoredPosition.y;
            // NavRail은 세로 스트레치라 sizeDelta.y가 상하 여백의 합(음수)이다.
            var railAtMin = window.MinSize.y + ((RectTransform)navRail).sizeDelta.y;
            var need = topInset + ContentHeight();
            Must(need <= railAtMin,
                $"탭 {Order.Length}개가 최소 창에서 레일을 넘는다 (필요 {need:F0} > 레일 {railAtMin:F0}) — " +
                "ButtonHeight/Spacing을 줄이거나 DraggableWindow.MinSize.y를 키워라");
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
