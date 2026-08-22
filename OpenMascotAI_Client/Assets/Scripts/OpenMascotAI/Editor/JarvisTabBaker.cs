using System;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 '자비스' 탭 베이크(1회, 멱등). MainScene의 SettingPanel에
    ///  - NavRail/NavButtons/Nav_자비스 (Nav_초기화 복제, 마지막), NavRailSelection.Markers[12]
    ///  - ContentArea/Jarvis (Reset 페이지 복제 → 카드 하나 + **행 템플릿 2종**)
    ///  - PanelManager.tabs[12] · SettingController.tabButtons[12] 등록
    /// 을 만들고 SelfCheck 뒤 씬을 저장한다.
    ///
    /// 다른 탭 베이커와 다른 점: 행을 씬에 굽지 않고 **템플릿만** 굽는다(RowTemplate/ToggleTemplate,
    /// 둘 다 비활성). 자비스 탭은 토글만 24개가 넘고 문구·순서가 스펙과 함께 자주 움직이므로,
    /// 행 조립은 런타임(JarvisTabController)이 템플릿을 복제해 수행한다 — 씬 재베이크 없이
    /// 항목을 바꿀 수 있고 씬 YAML도 부풀지 않는다. 배선(onClick/onValueChanged)은
    /// 5차 베이크 원칙대로 전부 런타임이다.
    /// 스킨 정규화(ControlSkinBaker.NormalizeTree)는 돌리지 않는다 — 복제 원본의 비주얼을 그대로 물려받는다.
    /// </summary>
    public static class JarvisTabBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        public const string NavName = "Nav_자비스";
        public const string PageName = "Jarvis";
        public const string RowTemplateName = "RowTemplate";       // 라벨 좌 + 버튼(ResetButton) 우
        public const string ToggleTemplateName = "ToggleTemplate"; // 라벨 좌 + 스위치 우
        public const string LabelName = "Label", ButtonName = "ResetButton";
        const int TabIndex = 12;   // UISettingEnums.TabsEnum.Jarvis
        const float RowHeight = 50f;

        [MenuItem("Tools/OpenMascotAI/Bake Jarvis Tab")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var settingPanel = FindInScene(scene, "GUI/TotalCanvas/SettingPanel") ?? throw new Exception("GUI/TotalCanvas/SettingPanel 없음");
            var navRail = settingPanel.Find("NavRail") ?? throw new Exception("NavRail 없음");
            var navButtons = navRail.Find("NavButtons") ?? throw new Exception("NavButtons 없음");
            var contentArea = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");

            // 멱등 — 재실행 시 기존 산출물 제거
            DestroyIfExists(navButtons, NavName);
            DestroyIfExists(contentArea, PageName);

            // 1) Nav 버튼 — Nav_초기화 복제
            var navSrc = navButtons.Find("Nav_초기화") ?? throw new Exception("Nav_초기화 없음(복제 원본)");
            var nav = Object.Instantiate(navSrc.gameObject, navButtons);
            nav.name = NavName; nav.transform.SetAsLastSibling();
            UnpackIfInstance(nav);
            SetText(nav.transform.Find("Label"), "자비스");
            var selected = nav.transform.Find("Selected")?.gameObject ?? throw new Exception("Nav 마커(Selected) 없음");
            selected.SetActive(false);
            ClearPersistentCallsInTree(nav.transform);
            ((RectTransform)navButtons).sizeDelta = new Vector2(-16f, 584f);   // 13 × 40 + 12 × 4 = 568 (+여유)

            // 2) 페이지 — Reset 복제 후 카드를 템플릿 보관소로 바꾼다
            var pageSrc = contentArea.Find("Reset") ?? throw new Exception("ContentArea/Reset 없음(복제 원본)");
            var page = Object.Instantiate(pageSrc.gameObject, contentArea);
            page.name = PageName; page.transform.SetAsLastSibling(); page.SetActive(false);
            UnpackIfInstance(page);
            var card = page.transform.Find("Viewport/Content/Card") ?? throw new Exception("Jarvis/Viewport/Content/Card 없음");
            SetText(card.Find("CardHeader"), "자비스 모드");

            // 2-1) 행 템플릿(ResetRow 재사용) — 이름만 바꾸고 비활성으로 남긴다.
            var rowTemplate = card.Find("ResetRow") ?? throw new Exception("Card/ResetRow 없음(행 템플릿)");
            rowTemplate.name = RowTemplateName;
            var rowRt = (RectTransform)rowTemplate;
            rowRt.sizeDelta = new Vector2(rowRt.sizeDelta.x, RowHeight);
            ClearPersistentCallsInTree(rowTemplate);
            rowTemplate.gameObject.SetActive(false);

            // 2-2) 토글 템플릿 — 기타 탭의 IsCaptureVisible 행을 통째 복제(스위치 비주얼 포함).
            //      ToggleSwitchVisual의 _toggle/_track/_knob 참조는 Instantiate가 서브트리 안으로 재매핑한다(SelfCheck).
            var toggleTemplate = CloneToggleTemplate(settingPanel, card);

            // 3) 직렬화 목록 등록
            var selection = navRail.GetComponent<NavRailSelection>() ?? throw new Exception("NavRailSelection 없음");
            var markers = selection.Markers.ToList();
            while (markers.Count < TabIndex + 1) markers.Add(null);
            markers[TabIndex] = selected;
            selection.Markers = markers.ToArray();
            EditorUtility.SetDirty(selection);

            var pm = FindComponent<PanelManager>("PanelManager");
            SetListElement(pm, "tabs", TabIndex, page);
            var sc = FindComponent<SettingController>("SettingController");
            SetListElement(sc, "tabButtons", TabIndex, nav.GetComponent<Button>());

            // 4) 검증 → 저장
            SelfCheck(navButtons, contentArea, nav, page, rowTemplate, toggleTemplate, selection, pm, sc);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[JarvisTabBaker] OK — " + PathOf(nav.transform) + " / " + PathOf(page.transform));
        }

        // ── 조립 ────────────────────────────────────────────────────────────────
        /// <summary>IsCaptureVisible 토글 행을 복제해 비활성 템플릿으로 만든다. 라벨은 24pt·NoWrap·말줄임·폭 540(스위치와 겹치지 않는 범위).</summary>
        static RectTransform CloneToggleTemplate(Transform settingPanel, Transform card)
        {
            var src = FindByName(settingPanel, "IsCaptureVisible") ?? throw new Exception("IsCaptureVisible 토글 행 없음(복제 원본)");
            var go = Object.Instantiate(src.gameObject, card);
            go.name = ToggleTemplateName;
            UnpackIfInstance(go);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, RowHeight);
            // 라벨 오브젝트 이름을 RowTemplate과 같은 "Label"로 통일 — 런타임 조립부의 경로 계약을 하나로.
            var label = rt.Find("Text (TMP)") ?? rt.Find(LabelName) ?? throw new Exception("토글 원본 라벨(Text (TMP)) 없음");
            label.name = LabelName;
            var tmp = label.GetComponent<TMP_Text>() ?? throw new Exception("토글 라벨 TMP 없음");
            tmp.fontSize = 24f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            ((RectTransform)label).sizeDelta = new Vector2(540f, 34f);
            ClearPersistentCallsInTree(rt);
            go.SetActive(false);
            return rt;
        }

        // ── 유틸 (UpdateTabBaker와 동일) ─────────────────────────────────────────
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
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        static T FindComponent<T>(string label) where T : Component =>
            Object.FindFirstObjectByType<T>(FindObjectsInactive.Include) ?? throw new Exception(label + " 없음");
        static void DestroyIfExists(Transform parent, string name)
        {
            var t = parent.Find(name); if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        static void UnpackIfInstance(GameObject go)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? PathOf(t) : "(null)"));
            tmp.text = text;
        }
        /// <summary>서브트리의 Button.onClick / Toggle.onValueChanged 영속 콜 제거 — 배선은 런타임 전용.</summary>
        static void ClearPersistentCallsInTree(Transform root)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(true)) ClearCalls(b, "m_OnClick");
            foreach (var t in root.GetComponentsInChildren<Toggle>(true)) ClearCalls(t, "onValueChanged");
        }
        static void ClearCalls(Component c, string eventField)
        {
            var so = new SerializedObject(c);
            var calls = so.FindProperty(eventField + ".m_PersistentCalls.m_Calls");
            if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
        static void SetListElement(Component target, string listField, int index, Object value)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(listField) ?? throw new Exception(target.GetType().Name + "." + listField + " 없음");
            if (list.arraySize < index + 1) list.arraySize = index + 1;
            list.GetArrayElementAtIndex(index).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        static int ListSize(Component target, string listField) => new SerializedObject(target).FindProperty(listField).arraySize;
        static Object ListRef(Component target, string listField, int index)
            => new SerializedObject(target).FindProperty(listField).GetArrayElementAtIndex(index).objectReferenceValue;
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        // ── 검증 ────────────────────────────────────────────────────────────────
        static void SelfCheck(Transform navButtons, Transform contentArea, GameObject nav, GameObject page,
            Transform rowTemplate, RectTransform toggleTemplate, NavRailSelection selection, PanelManager pm, SettingController sc)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            Must(navButtons.childCount == TabIndex + 1, $"NavButtons 자식 {navButtons.childCount}개 (기대 {TabIndex + 1})");
            Must(navButtons.GetChild(TabIndex).name == NavName, "Nav_자비스가 마지막이 아님");
            Must(nav.GetComponent<Button>().colors.normalColor.a < 0.01f, "Nav 버튼 normal 알파가 0이 아님(고스트 스킨 손실)");
            Must(nav.transform.Find("Label").GetComponent<TMP_Text>().text == "자비스", "Nav 라벨 텍스트");
            Must(contentArea.childCount == TabIndex + 1 && contentArea.GetChild(TabIndex).name == PageName, "ContentArea/Jarvis가 마지막 페이지가 아님");
            Must(!page.activeSelf, "페이지는 기본 비활성이어야 함");
            var sr = page.GetComponent<ScrollRect>();
            Must(sr != null && sr.content != null && sr.viewport != null && sr.content.IsChildOf(page.transform) && sr.viewport.IsChildOf(page.transform),
                "ScrollRect 참조가 복제 페이지 안을 가리키지 않음");

            var card = page.transform.Find("Viewport/Content/Card");
            Must(card != null, "Jarvis/Viewport/Content/Card 없음");
            Must(card.Find(RowTemplateName) == rowTemplate, "RowTemplate이 카드 자식이 아님");
            Must(card.Find(ToggleTemplateName) == (Transform)toggleTemplate, "ToggleTemplate이 카드 자식이 아님");
            Must(!rowTemplate.gameObject.activeSelf, "RowTemplate은 비활성이어야 함(런타임 복제 원본)");
            Must(!toggleTemplate.gameObject.activeSelf, "ToggleTemplate은 비활성이어야 함(런타임 복제 원본)");
            Must(card.Find("ResetRow") == null, "카드에 ResetRow가 남아 있음(RowTemplate으로 개명되어야 함)");
            Must(rowTemplate.Find(LabelName)?.GetComponent<TMP_Text>() != null, "RowTemplate/Label(TMP) 없음");
            Must(rowTemplate.Find(ButtonName)?.GetComponent<Button>() != null, "RowTemplate/ResetButton(Button) 없음");
            Must(toggleTemplate.GetComponent<Toggle>() != null, "ToggleTemplate에 Toggle 없음");
            Must(toggleTemplate.Find(LabelName)?.GetComponent<TMP_Text>() != null, "ToggleTemplate/Label(TMP) 없음");
            var toggleLabel = toggleTemplate.Find(LabelName).GetComponent<TMP_Text>();
            Must(Mathf.Approximately(toggleLabel.fontSize, 24f) && toggleLabel.textWrappingMode == TextWrappingModes.NoWrap, "토글 라벨 24pt/NoWrap");
            var tv = toggleTemplate.GetComponent<ToggleSwitchVisual>();
            Must(tv != null, "ToggleTemplate에 ToggleSwitchVisual 없음");
            var tso = new SerializedObject(tv);
            foreach (var f in new[] { "_toggle", "_track", "_knob" })
            {
                var obj = tso.FindProperty(f)?.objectReferenceValue as Component;
                Must(obj != null && obj.transform.IsChildOf(toggleTemplate), "ToggleSwitchVisual." + f + " 참조가 템플릿 밖을 가리킴");
            }

            foreach (var b in page.GetComponentsInChildren<Button>(true))
                Must(new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onClick 잔존: " + b.name);
            foreach (var t in page.GetComponentsInChildren<Toggle>(true))
                Must(new SerializedObject(t).FindProperty("onValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onValueChanged 잔존: " + t.name);

            Must(selection.Markers.Length == TabIndex + 1 && selection.Markers[TabIndex] == nav.transform.Find("Selected").gameObject, "NavRailSelection.Markers[12] 불일치");
            Must(ListSize(pm, "tabs") == TabIndex + 1 && ListRef(pm, "tabs", TabIndex) == page, "PanelManager.tabs[12]");
            Must(ListSize(sc, "tabButtons") == TabIndex + 1 && ListRef(sc, "tabButtons", TabIndex) == nav.GetComponent<Button>(), "SettingController.tabButtons[12]");

            var resetCard = contentArea.Find("Reset/Viewport/Content/Card");
            Must(resetCard != null && resetCard.Find("ResetRow") != null, "원본 Reset 페이지가 훼손됨(ResetRow 없음)");
            var captureRow = FindByName(contentArea, "IsCaptureVisible");
            Must(captureRow != null && !captureRow.IsChildOf(page.transform), "원본 IsCaptureVisible 행이 사라짐(복제 원본 훼손)");
        }
    }
}
