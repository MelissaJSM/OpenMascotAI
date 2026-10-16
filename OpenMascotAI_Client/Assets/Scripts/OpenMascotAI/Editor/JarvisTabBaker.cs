// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/JarvisTabBaker.cs
// 설정창 '자비스' 탭(Nav_자비스 + ContentArea/Jarvis)을 굽는 에디터 베이커 — 페이지에는 카드 하나와 비활성 행 템플릿 2종(RowTemplate·ToggleTemplate)만 두고,
// 실제 행 조립·배선은 런타임 JarvisTabController가 템플릿을 복제해 수행한다. 탭 자리·구분선은 SettingTabOrderBaker.Apply가 정한다.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Jarvis Tab 또는 -batchmode -executeMethod OpenMascotAI.EditorTools.JarvisTabBaker.Bake. 멱등(기존 산출물 제거 후 재생성).
// public 상수(템플릿·라벨·버튼 이름)는 SoundTabBaker/VoiceTabBaker·TemplateRowFactory가 공유하는 경로 계약.
// EN: Editor baker for the settings "Jarvis" tab: bakes only the nav button, one card and two inactive row templates
//     (label+button, label+switch); JarvisTabController clones them at runtime. Menu item or -executeMethod ...JarvisTabBaker.Bake;
//     idempotent. The public name constants are the path contract shared with other tab bakers and TemplateRowFactory.
// ──────────────────────────────────────────────────────────────────────────────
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
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 '자비스' 탭 베이크(1회, 멱등). MainScene의 SettingPanel에
    ///  - NavRail/NavButtons/Nav_자비스 (Nav_초기화 복제), NavRailSelection.Markers[TabIndex]
    ///  - ContentArea/Jarvis (Reset 페이지 복제 → 카드 하나 + **행 템플릿 2종**)
    ///  - PanelManager.tabs[TabIndex] · SettingController.tabButtons[TabIndex] 등록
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
        /// <summary>NavRail 탭 버튼 오브젝트 이름.</summary>
        public const string NavName = "Nav_자비스";
        /// <summary>ContentArea 아래 페이지 오브젝트 이름.</summary>
        public const string PageName = "Jarvis";
        /// <summary>행 템플릿 오브젝트 이름 — 런타임(TemplateRowFactory)과 다른 탭 베이커가 같은 이름을 쓴다.</summary>
        public const string RowTemplateName = "RowTemplate";       // 라벨 좌 + 버튼(ResetButton) 우
        /// <summary>토글 행 템플릿 오브젝트 이름.</summary>
        public const string ToggleTemplateName = "ToggleTemplate"; // 라벨 좌 + 스위치 우
        /// <summary>템플릿 안 라벨 / 버튼 오브젝트 이름(경로 계약).</summary>
        public const string LabelName = "Label", ButtonName = "ResetButton";
        const int TabIndex = 2;   // UISettingEnums.TabsEnum.Jarvis
        /// <summary>템플릿 행 높이(px) — 설정 탭의 다른 행과 같은 값.</summary>
        const float RowHeight = 50f;
        /// <summary>행 라벨의 왼쪽 여백(px). 행 템플릿·복제 원본의 기존 값과 같다.</summary>
        const float LabelLeftInset = 16f;
        /// <summary>라벨과 스위치 사이 최소 간격(px).</summary>
        const float LabelGap = 8f;
        /// <summary>라벨 높이(px). 50px 행 안에서 세로 중앙.</summary>
        const float LabelHeight = 34f;

        /// <summary>
        /// 진입점. 기존 Nav/페이지 제거 → Nav_초기화 복제 → Reset 페이지 복제(카드 하나만 남김) → ResetRow를 RowTemplate으로 개명·비활성 →
        /// IsCaptureVisible 행을 ToggleTemplate으로 복제 → Markers/tabs/tabButtons 등록 → SettingTabOrderBaker.Apply → SelfCheck → 씬 저장.
        /// 실패 시 예외로 중단(저장 안 함). 에디터 메인스레드 전용.
        /// </summary>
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

            // 2) 페이지 — Reset 복제 후 카드를 템플릿 보관소로 바꾼다
            var pageSrc = contentArea.Find("Reset") ?? throw new Exception("ContentArea/Reset 없음(복제 원본)");
            var page = Object.Instantiate(pageSrc.gameObject, contentArea);
            page.name = PageName; page.transform.SetAsLastSibling(); page.SetActive(false);
            UnpackIfInstance(page);

            // 복제 원본이 자기 몫으로 갖는 카드는 따라오면 안 된다 — 초기화 탭의 인라인 확인
            // 카드(ResetTabBaker)가 그렇다. 자비스 페이지는 Card 하나(템플릿 보관소)만 쓴다.
            var pageContent = page.transform.Find("Viewport/Content") ?? throw new Exception("Jarvis/Viewport/Content 없음");
            for (int i = pageContent.childCount - 1; i >= 0; i--)
            {
                var child = pageContent.GetChild(i);
                if (child.name != "Card") Object.DestroyImmediate(child.gameObject);
            }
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
            // 자리만 확보한다 — 최종 배열은 SettingTabOrderBaker.Apply가 순서대로 다시 쓴다.
            while (markers.Count < SettingTabOrderBaker.TabCount) markers.Add(null);
            markers[TabIndex] = selected;
            selection.Markers = markers.ToArray();
            EditorUtility.SetDirty(selection);

            var pm = FindComponent<PanelManager>("PanelManager");
            SetListElement(pm, "tabs", TabIndex, page);
            var sc = FindComponent<SettingController>("SettingController");
            SetListElement(sc, "tabButtons", TabIndex, nav.GetComponent<Button>());

            // 4) 검증 → 저장
            // 자리·구분선·치수는 순서 정본이 정한다 — 여기서는 만들고 등록만 한다.
            SettingTabOrderBaker.Apply(settingPanel);

            SelfCheck(navButtons, contentArea, nav, page, rowTemplate, toggleTemplate, selection, pm, sc);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[JarvisTabBaker] OK — " + PathOf(nav.transform) + " / " + PathOf(page.transform));
        }

        // ── 조립 ────────────────────────────────────────────────────────────────
        /// <summary>IsCaptureVisible 토글 행을 복제해 비활성 템플릿으로 만든다.
        /// 라벨은 본문 크기(UiTheme.FontBody)·NoWrap·말줄임에, 왼쪽 16px부터 스위치 앞까지 **가로 스트레치** —
        /// 창을 넓히면 라벨도 함께 넓어진다(SettingRowLayoutBaker가 드롭다운에 하는 것과 같은 규칙).</summary>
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
            tmp.fontSize = UiTheme.FontBody;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            StretchLabel((RectTransform)label, rt);
            ClearPersistentCallsInTree(rt);
            go.SetActive(false);
            return rt;
        }

        /// <summary>
        /// 토글 행 라벨을 왼쪽 여백부터 스위치 앞까지 늘린다.
        ///
        /// 원본(기타 탭 IsCaptureVisible)은 라벨이 **고정 폭**이라 창을 아무리 넓혀도 긴 문구가
        /// 말줄임으로 잘렸다(2026-08-26 제보). 자비스 탭은 "이름 — 설명" 형식이라 라벨이 길다.
        /// 오른쪽 여백은 스위치 폭을 하드코딩하지 않고 형제들의 실제 왼쪽 끝에서 구한다 —
        /// 스위치 비주얼이 바뀌어도 겹치지 않는다.
        /// </summary>
        static void StretchLabel(RectTransform label, RectTransform row)
        {
            float rightInset = LabelLeftInset;   // 형제가 없으면 좌우 대칭 여백
            foreach (Transform child in row)
            {
                if (child == label) continue;
                var c = child as RectTransform;
                if (c == null || !Mathf.Approximately(c.anchorMin.x, 1f) || !Mathf.Approximately(c.anchorMax.x, 1f))
                    continue;   // 행 오른쪽에 붙은 것만 라벨의 자리를 뺏는다
                // 오른쪽 앵커 기준 왼쪽 끝(음수). 가장 왼쪽까지 온 형제가 라벨의 한계선이다.
                var leftEdge = c.anchoredPosition.x - c.sizeDelta.x * c.pivot.x;
                rightInset = Mathf.Max(rightInset, -leftEdge + LabelGap);
            }

            label.anchorMin = new Vector2(0f, 0.5f);
            label.anchorMax = new Vector2(1f, 0.5f);
            label.pivot = new Vector2(0f, 0.5f);
            label.offsetMin = new Vector2(LabelLeftInset, -LabelHeight * 0.5f);
            label.offsetMax = new Vector2(-rightInset, LabelHeight * 0.5f);
        }

        // ── 유틸 (UpdateTabBaker와 동일) ─────────────────────────────────────────
        /// <summary>"루트이름/자식/경로" 형식으로 씬 루트부터 Transform을 찾는다. 없으면 null.</summary>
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
        /// <summary>root 서브트리(비활성 포함)에서 이름이 일치하는 첫 Transform. 없으면 null.</summary>
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        /// <summary>열린 씬에서 컴포넌트 T 하나(비활성 포함). 없으면 label을 담은 예외.</summary>
        static T FindComponent<T>(string label) where T : Component =>
            Object.FindFirstObjectByType<T>(FindObjectsInactive.Include) ?? throw new Exception(label + " 없음");
        /// <summary>parent 직계에 같은 이름의 자식이 있으면 즉시 파괴(멱등 재베이크용).</summary>
        static void DestroyIfExists(Transform parent, string name)
        {
            var t = parent.Find(name); if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        /// <summary>프리팹 인스턴스 루트면 완전히 언팩 — 복제본 구조를 자유롭게 바꾸기 위해.</summary>
        static void UnpackIfInstance(GameObject go)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        /// <summary>Transform의 TMP_Text 내용을 바꾼다. t가 null이거나 TMP가 없으면 예외.</summary>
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
        /// <summary>직렬화 UnityEvent 필드(eventField)의 영속 콜 배열을 비운다. 필드가 없으면 조용히 지나간다.</summary>
        static void ClearCalls(Component c, string eventField)
        {
            var so = new SerializedObject(c);
            var calls = so.FindProperty(eventField + ".m_PersistentCalls.m_Calls");
            if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
        /// <summary>직렬화 리스트 필드의 index 원소를 value로 쓴다(필요하면 길이를 늘린다). 필드가 없으면 예외.</summary>
        static void SetListElement(Component target, string listField, int index, Object value)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(listField) ?? throw new Exception(target.GetType().Name + "." + listField + " 없음");
            if (list.arraySize < index + 1) list.arraySize = index + 1;
            list.GetArrayElementAtIndex(index).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        /// <summary>직렬화 리스트 필드의 길이(SelfCheck용 되읽기).</summary>
        static int ListSize(Component target, string listField) => new SerializedObject(target).FindProperty(listField).arraySize;
        /// <summary>직렬화 리스트 필드의 index번째 오브젝트 참조(SelfCheck용 되읽기).</summary>
        static Object ListRef(Component target, string listField, int index)
            => new SerializedObject(target).FindProperty(listField).GetArrayElementAtIndex(index).objectReferenceValue;
        /// <summary>씬 루트부터의 전체 경로 문자열(로그·예외 메시지용).</summary>
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>
        /// 베이크 결과 검증 — 탭 위치(순서 정본과 일치)·Nav 고스트 스킨·페이지 비활성·ScrollRect 참조·카드 하나만·템플릿 2종(비활성, 라벨/버튼/Toggle 존재)·
        /// 토글 라벨 크기/NoWrap/가로 스트레치/형제 미침범·ToggleSwitchVisual 참조가 템플릿 안·영속 이벤트 없음·직렬화 목록 일치·원본 무손상. 실패 시 예외.
        /// </summary>
        static void SelfCheck(Transform navButtons, Transform contentArea, GameObject nav, GameObject page,
            Transform rowTemplate, RectTransform toggleTemplate, NavRailSelection selection, PanelManager pm, SettingController sc)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            Must(SettingTabOrderBaker.TabIndexOfNav(NavName) == TabIndex, "TabIndex가 순서 정본과 다르다");
            Must(SettingTabOrderBaker.TabPositionOfNav(navButtons, NavName) == TabIndex, $"Nav_자비스가 {TabIndex}번째 탭이 아님");
            Must(nav.GetComponent<Button>().colors.normalColor.a < 0.01f, "Nav 버튼 normal 알파가 0이 아님(고스트 스킨 손실)");
            Must(nav.transform.Find("Label").GetComponent<TMP_Text>().text == "자비스", "Nav 라벨 텍스트");
            Must(contentArea.childCount == SettingTabOrderBaker.TabCount
                 && contentArea.GetChild(TabIndex).name == PageName,
                $"ContentArea/Jarvis가 {TabIndex}번째 페이지가 아님");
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
            Must(card.parent.childCount == 1, $"Jarvis/Viewport/Content 자식이 {card.parent.childCount}개 — 복제 원본(초기화 탭)의 카드가 따라왔다");
            Must(rowTemplate.Find(LabelName)?.GetComponent<TMP_Text>() != null, "RowTemplate/Label(TMP) 없음");
            Must(rowTemplate.Find(ButtonName)?.GetComponent<Button>() != null, "RowTemplate/ResetButton(Button) 없음");
            Must(toggleTemplate.GetComponent<Toggle>() != null, "ToggleTemplate에 Toggle 없음");
            Must(toggleTemplate.Find(LabelName)?.GetComponent<TMP_Text>() != null, "ToggleTemplate/Label(TMP) 없음");
            var toggleLabel = toggleTemplate.Find(LabelName).GetComponent<TMP_Text>();
            Must(Mathf.Approximately(toggleLabel.fontSize, 24f) && toggleLabel.textWrappingMode == TextWrappingModes.NoWrap, "토글 라벨 24pt/NoWrap");
            var toggleLabelRt = (RectTransform)toggleLabel.transform;
            Must(Mathf.Approximately(toggleLabelRt.anchorMin.x, 0f) && Mathf.Approximately(toggleLabelRt.anchorMax.x, 1f),
                "토글 라벨이 가로 스트레치가 아님 → 폭이 고정이라 창을 넓혀도 긴 문구가 말줄임으로 잘린다");
            foreach (Transform sib in toggleTemplate)
            {
                var c = sib as RectTransform;
                if (c == null || c == toggleLabelRt) continue;
                if (!Mathf.Approximately(c.anchorMin.x, 1f) || !Mathf.Approximately(c.anchorMax.x, 1f)) continue;
                var sibLeft = c.anchoredPosition.x - c.sizeDelta.x * c.pivot.x;
                Must(toggleLabelRt.offsetMax.x <= sibLeft + 0.01f,
                    $"토글 라벨이 '{sib.name}'을 침범한다 (라벨 끝 {toggleLabelRt.offsetMax.x:F0} > 형제 왼쪽 {sibLeft:F0})");
            }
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

            Must(selection.Markers.Length == SettingTabOrderBaker.TabCount && selection.Markers[TabIndex] == nav.transform.Find("Selected").gameObject, $"NavRailSelection.Markers[{TabIndex}] 불일치");
            Must(ListSize(pm, "tabs") == SettingTabOrderBaker.TabCount && ListRef(pm, "tabs", TabIndex) == page, $"PanelManager.tabs[{TabIndex}]");
            Must(ListSize(sc, "tabButtons") == SettingTabOrderBaker.TabCount && ListRef(sc, "tabButtons", TabIndex) == nav.GetComponent<Button>(), "SettingController.tabButtons[{TabIndex}]");

            var resetCard = contentArea.Find("Reset/Viewport/Content/Card");
            Must(resetCard != null && resetCard.Find("ResetRow") != null, "원본 Reset 페이지가 훼손됨(ResetRow 없음)");
            var captureRow = FindByName(contentArea, "IsCaptureVisible");
            Must(captureRow != null && !captureRow.IsChildOf(page.transform), "원본 IsCaptureVisible 행이 사라짐(복제 원본 훼손)");
        }
    }
}
