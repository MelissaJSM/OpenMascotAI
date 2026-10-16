// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/UpdateTabBaker.cs
// MainScene 설정창에 '업데이트' 탭(Nav_업데이트 + ContentArea/Update: 현재/최신 버전·최신 확인·변경 내용 보기·시작 시 확인 토글·지금 업데이트 행)을 굽고
// PanelManager.tabs / SettingController.tabButtons / NavRailSelection.Markers / ToggleManager.toggles[13]에 등록하는 베이커.
// 메뉴 Tools/OpenMascotAI/Bake Update Tab 또는 -executeMethod ...UpdateTabBaker.Bake. 멱등(기존 나브·페이지 삭제 후 재생성).
// [변경 내용 보기] 행만 기존 페이지에 더하는 증분 베이크: -executeMethod ...UpdateTabBaker.BakeReleaseNotesRow(멱등, 페이지를 다시 만들지 않는다 — A8 #14).
// 저장 없이 전체 SelfCheck만 돌리기: -executeMethod ...UpdateTabBaker.VerifyBakedScene.
// 최종 탭 순서는 SettingTabOrderBaker.Apply가, 버튼·토글 배선은 런타임 UiRuntimeBootstrap이 맡는다.
// EN: Scene baker for the Update settings tab. Clones the Reset nav/page shells, rebuilds the card rows
//     (version labels, check button, startup toggle, update-now button), registers the serialized slots
//     and defers ordering to SettingTabOrderBaker. Idempotent; wiring is runtime-only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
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
    /// 설정창 '업데이트' 탭 베이크(1회, 멱등). MainScene의 SettingPanel에
    ///  - NavRail/NavButtons/Nav_업데이트 (Nav_초기화 복제),  NavRailSelection.Markers[TabIndex]
    ///  - ContentArea/Update (Reset 페이지 복제 → 행 5개: 현재 버전 / 최신 버전 / 최신 확인 / 시작 시 확인 토글 / 지금 업데이트)
    ///  - PanelManager.tabs[TabIndex] · SettingController.tabButtons[TabIndex] · ToggleManager.toggles[13] 등록
    /// 을 만들고 SelfCheck 뒤 씬을 저장한다. onClick/onValueChanged 배선은 전부 런타임(UiRuntimeBootstrap) — 5차 베이크 원칙.
    /// 스킨 정규화(ControlSkinBaker.NormalizeTree)는 돌리지 않는다 — 복제 원본의 비주얼을 그대로 물려받는다.
    /// </summary>
    public static class UpdateTabBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>NavButtons 아래 나브 버튼 오브젝트 이름(SettingTabOrderBaker.Order와 일치해야 한다).</summary>
        public const string NavName = "Nav_업데이트";
        /// <summary>ContentArea 아래 페이지 오브젝트 이름.</summary>
        public const string PageName = "Update";
        /// <summary>시작 시 업데이트 확인 토글 행 이름(toggles[13]).</summary>
        public const string ToggleName = "IsUpdateCheckOnStartup";
        /// <summary>카드 안 행 오브젝트 이름 — 런타임(UiRuntimeBootstrap)이 이 경로로 찾아 배선한다.</summary>
        public const string CurrentRow = "CurrentVersionRow", LatestRow = "LatestVersionRow", CheckRow = "CheckRow", UpdateNowRow = "UpdateNowRow";
        /// <summary>행 안 버튼·값 라벨 오브젝트 이름.</summary>
        public const string CheckButtonName = "CheckButton", UpdateNowButtonName = "UpdateNowButton", ValueName = "Value";
        /// <summary>[변경 내용 보기] 행·버튼 이름(A8 #14) — UpdateTabController가 "ReleaseNotesRow/ReleaseNotesButton"으로 찾는다.</summary>
        public const string ReleaseNotesRow = "ReleaseNotesRow", ReleaseNotesButtonName = "ReleaseNotesButton";
        /// <summary>[변경 내용 보기] 행 왼쪽 설명과 버튼 라벨(씬 문구 — 런타임 SceneLocalizer가 번역한다).</summary>
        const string ReleaseNotesRowLabel = "이번 릴리스에서 바뀐 점을 봅니다", ReleaseNotesLabel = "변경 내용 보기";
        const int TabIndex = 9;      // UISettingEnums.TabsEnum.Update
        const int ToggleIndex = 13;   // UISettingEnums.TogglesEnum.IsUpdateCheckOnStartup

        /// <summary>
        /// MainScene을 열어 나브·페이지·행 5개를 만들고 직렬화 슬롯에 등록한 뒤 SettingTabOrderBaker.Apply → SelfCheck → 저장.
        /// 복제 원본(Nav_초기화·Reset 페이지·IsCaptureVisible 행)이 없으면 예외로 중단.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Update Tab")]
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
            SetText(nav.transform.Find("Label"), "업데이트");
            var selected = nav.transform.Find("Selected")?.gameObject ?? throw new Exception("Nav 마커(Selected) 없음");
            selected.SetActive(false);
            ClearPersistentCallsInTree(nav.transform);

            // 2) 페이지 — Reset 복제 후 카드 내용 재구성
            var pageSrc = contentArea.Find("Reset") ?? throw new Exception("ContentArea/Reset 없음(복제 원본)");
            var page = Object.Instantiate(pageSrc.gameObject, contentArea);
            page.name = PageName; page.transform.SetAsLastSibling(); page.SetActive(false);
            UnpackIfInstance(page);
            var card = page.transform.Find("Viewport/Content/Card") ?? throw new Exception("Update/Viewport/Content/Card 없음");
            SetText(card.Find("CardHeader"), "업데이트");
            var rowTemplate = card.Find("ResetRow") ?? throw new Exception("Card/ResetRow 없음(행 템플릿)");

            var curRow = CloneRow(rowTemplate, card, CurrentRow, "현재 버전");
            ReplaceButtonWithValue(curRow, UpdateTabModelIdle());
            var latRow = CloneRow(rowTemplate, card, LatestRow, "최신 버전");
            ReplaceButtonWithValue(latRow, UpdateTabModelIdle());
            var chkRow = CloneRow(rowTemplate, card, CheckRow, "GitHub에서 최신 릴리스를 조회합니다");
            RenameButton(chkRow, CheckButtonName, "최신 버전 확인", UiTheme.TextPrimary, interactable: true);
            // [변경 내용 보기](A8 #14) — 확인 결과에 릴리스 페이지가 있을 때만 런타임이 켠다(기본 비활성·보조 버튼 색)
            var notesRow = CloneRow(rowTemplate, card, ReleaseNotesRow, ReleaseNotesRowLabel);
            RenameButton(notesRow, ReleaseNotesButtonName, ReleaseNotesLabel, UiTheme.TextSecondary, interactable: false);
            var toggleRow = CloneToggleRow(settingPanel, card, ToggleName, "시작할 때 업데이트 확인");
            var updRow = CloneRow(rowTemplate, card, UpdateNowRow, "내려받아 적용하고 다시 시작합니다");
            RenameButton(updRow, UpdateNowButtonName, "지금 업데이트", UiTheme.Accent, interactable: false);
            Object.DestroyImmediate(rowTemplate.gameObject);   // 복제 페이지 안의 원본 ResetRow 제거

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
            var tm = FindComponent<ToggleManager>("ToggleManager");
            SetListElement(tm, "toggles", ToggleIndex, toggleRow.GetComponent<Toggle>());

            // 4) 검증 → 저장
            // 자리·구분선·치수는 순서 정본이 정한다 — 여기서는 만들고 등록만 한다.
            SettingTabOrderBaker.Apply(settingPanel);

            SelfCheck(navButtons, contentArea, nav, page, toggleRow, selection, pm, sc, tm);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[UpdateTabBaker] OK — " + PathOf(nav.transform) + " / " + PathOf(page.transform));
        }

        /// <summary>
        /// 증분 베이크(A8 #14) — 이미 구워진 업데이트 페이지에 [변경 내용 보기] 행 하나만 더한다(있으면 재사용해 문구·상태만 맞춘다).
        /// 페이지를 통째로 다시 만드는 Bake는 다른 베이커가 그 뒤 손댄 값과 fileID까지 바꾸므로, 행 추가만 필요할 때는 이 진입점을 쓴다.
        /// 행은 최신 확인 행(CheckRow)을 복제해 바로 아래에 두고, 버튼은 기본 비활성·보조 색. SelfCheck 뒤 씬을 저장한다.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Update Tab Release Notes Row")]
        public static void BakeReleaseNotesRow()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var settingPanel = FindInScene(scene, "GUI/TotalCanvas/SettingPanel") ?? throw new Exception("GUI/TotalCanvas/SettingPanel 없음");
            var card = settingPanel.Find("ContentArea/" + PageName + "/Viewport/Content/Card") ?? throw new Exception("업데이트 탭 Card 없음(Bake 먼저)");
            var checkRow = card.Find(CheckRow) ?? throw new Exception("CheckRow 없음(복제 원본)");

            var row = card.Find(ReleaseNotesRow);
            if (row == null)
            {
                var go = Object.Instantiate(checkRow.gameObject, card);
                go.name = ReleaseNotesRow;
                row = go.transform;
                var btn = row.Find(CheckButtonName) ?? throw new Exception("복제한 행에 CheckButton 없음");
                btn.name = ReleaseNotesButtonName;
            }
            row.SetSiblingIndex(checkRow.GetSiblingIndex() + 1);
            row.gameObject.SetActive(true);
            ClearPersistentCallsInTree(row);
            SetText(row.Find("Label"), ReleaseNotesRowLabel);
            var notesBtn = row.Find(ReleaseNotesButtonName) ?? throw new Exception(ReleaseNotesRow + ": " + ReleaseNotesButtonName + " 없음");
            var b = notesBtn.GetComponent<Button>() ?? throw new Exception(ReleaseNotesButtonName + ": Button 없음");
            b.interactable = false;
            var tmp = notesBtn.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception(ReleaseNotesButtonName + ": 라벨 TMP 없음");
            tmp.text = ReleaseNotesLabel; tmp.color = UiTheme.TextSecondary;
            ((RectTransform)notesBtn).sizeDelta = new Vector2(Mathf.Max(160f, ReleaseNotesLabel.Length * 14f + 40f), 34f);

            SelfCheckReleaseNotesRow(card);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[UpdateTabBaker] OK — " + PathOf(row));
        }

        /// <summary>
        /// 검증만(씬 저장 없음) — 이미 구워진 업데이트 탭에 전체 SelfCheck(행 구성·등록·스킨·토글 라벨·[변경 내용 보기] 행)를 돌린다.
        /// 증분 베이크(BakeReleaseNotesRow) 뒤에도 전체 규칙이 맞는지 확인할 때 쓴다. 어긋나면 예외(배치 실행은 실패로 끝난다).
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Verify Update Tab")]
        public static void VerifyBakedScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var settingPanel = FindInScene(scene, "GUI/TotalCanvas/SettingPanel") ?? throw new Exception("GUI/TotalCanvas/SettingPanel 없음");
            var navRail = settingPanel.Find("NavRail") ?? throw new Exception("NavRail 없음");
            var navButtons = navRail.Find("NavButtons") ?? throw new Exception("NavButtons 없음");
            var contentArea = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");
            var nav = navButtons.Find(NavName)?.gameObject ?? throw new Exception(NavName + " 없음");
            var page = contentArea.Find(PageName)?.gameObject ?? throw new Exception("ContentArea/" + PageName + " 없음");
            var toggleRow = page.transform.Find("Viewport/Content/Card/" + ToggleName) as RectTransform ?? throw new Exception(ToggleName + " 없음");
            var selection = navRail.GetComponent<NavRailSelection>() ?? throw new Exception("NavRailSelection 없음");
            SelfCheck(navButtons, contentArea, nav, page, toggleRow, selection,
                FindComponent<PanelManager>("PanelManager"), FindComponent<SettingController>("SettingController"), FindComponent<ToggleManager>("ToggleManager"));
            Debug.Log("[UpdateTabBaker] VERIFY OK — " + PathOf(page.transform));
        }

        /// <summary>
        /// [변경 내용 보기] 행 검증 — 최신 확인 행 바로 아래·활성, 버튼 존재·기본 비활성·영속 onClick 없음, 문구, 글자 크기가 최신 확인 행과 같은지(테마 토큰).
        /// Bake(전체)와 BakeReleaseNotesRow(증분) 둘 다 부른다. 어긋나면 예외.
        /// </summary>
        static void SelfCheckReleaseNotesRow(Transform card)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var row = card.Find(ReleaseNotesRow);
            var check = card.Find(CheckRow);
            Must(row != null && row.gameObject.activeSelf, ReleaseNotesRow + " 없음 또는 비활성");
            Must(check != null && row.GetSiblingIndex() == check.GetSiblingIndex() + 1, ReleaseNotesRow + "가 CheckRow 바로 아래가 아님");
            var btn = row.Find(ReleaseNotesButtonName)?.GetComponent<Button>();
            Must(btn != null, ReleaseNotesButtonName + " 없음");
            Must(!btn.interactable, ReleaseNotesButtonName + "은 기본 비활성(확인 결과가 켠다)");
            Must(new SerializedObject(btn).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onClick 잔존: " + ReleaseNotesButtonName);
            var label = row.Find("Label")?.GetComponent<TMP_Text>();
            var btnLabel = btn.GetComponentInChildren<TMP_Text>(true);
            Must(label != null && label.text == ReleaseNotesRowLabel, "행 설명 문구");
            Must(btnLabel != null && btnLabel.text == ReleaseNotesLabel, "버튼 라벨 문구");
            var checkLabel = check.Find("Label")?.GetComponent<TMP_Text>();
            var checkBtnLabel = check.Find(CheckButtonName)?.GetComponentInChildren<TMP_Text>(true);
            Must(checkLabel != null && Mathf.Approximately(label.fontSize, checkLabel.fontSize), "행 설명 글자 크기가 최신 확인 행과 다름");
            Must(checkBtnLabel != null && Mathf.Approximately(btnLabel.fontSize, checkBtnLabel.fontSize), "버튼 라벨 글자 크기가 최신 확인 행과 다름");
        }

        // ── 조립 ────────────────────────────────────────────────────────────────
        /// <summary>버전 값 라벨의 초기 자리표시 문자열.</summary>
        static string UpdateTabModelIdle() => "—";   // UpdateTabModel.IdleText와 같은 값(에디터 asmdef에서 Intro 참조를 늘리지 않기 위해 리터럴)

        /// <summary>ResetRow(라벨 좌 + 버튼 우) 복제. 라벨 교체, 서브트리 영속 콜 제거, 행 높이 50.</summary>
        static RectTransform CloneRow(Transform template, Transform parent, string name, string label)
        {
            var go = Object.Instantiate(template.gameObject, parent);
            go.name = name; go.SetActive(true);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(0f, 50f);
            SetText(rt.Find("Label"), label);
            ClearPersistentCallsInTree(rt);
            return rt;
        }

        /// <summary>행의 버튼(ResetButton)을 오른쪽 정렬 값 라벨(TMP)로 바꾼다.</summary>
        static void ReplaceButtonWithValue(RectTransform row, string initial)
        {
            var btn = row.Find("ResetButton") ?? throw new Exception(row.name + ": ResetButton 없음");
            var labelTmp = row.Find("Label").GetComponent<TMP_Text>();
            Object.DestroyImmediate(btn.gameObject);
            var go = new GameObject(ValueName, typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(row, false);
            rt.anchorMin = new Vector2(1f, 0.5f); rt.anchorMax = new Vector2(1f, 0.5f); rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-16f, 0f); rt.sizeDelta = new Vector2(340f, 34f);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = labelTmp.font; tmp.fontSize = UiTheme.FontBody; tmp.color = UiTheme.TextPrimary; tmp.text = initial;
            tmp.alignment = TextAlignmentOptions.MidlineRight; tmp.textWrappingMode = TextWrappingModes.NoWrap; tmp.overflowMode = TextOverflowModes.Ellipsis; tmp.raycastTarget = false;
        }

        /// <summary>행의 버튼 이름·문구·색·활성 상태 변경.</summary>
        static void RenameButton(RectTransform row, string name, string label, Color labelColor, bool interactable)
        {
            var btn = row.Find("ResetButton") ?? throw new Exception(row.name + ": ResetButton 없음");
            btn.name = name;
            var b = btn.GetComponent<Button>(); b.interactable = interactable;
            var tmp = btn.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception(name + ": 라벨 TMP 없음");
            tmp.text = label; tmp.color = labelColor;
            ((RectTransform)btn).sizeDelta = new Vector2(Mathf.Max(160f, label.Length * 14f + 40f), 34f);
        }

        /// <summary>IsCaptureVisible 토글 행을 통째 복제(스위치 비주얼 포함). ToggleSwitchVisual 참조는 Instantiate가 서브트리 안으로 재매핑한다 — SelfCheck에서 확인.</summary>
        static RectTransform CloneToggleRow(Transform settingPanel, Transform parent, string name, string label)
        {
            var src = FindByName(settingPanel, "IsCaptureVisible") ?? throw new Exception("IsCaptureVisible 토글 행 없음(복제 원본)");
            var go = Object.Instantiate(src.gameObject, parent);
            go.name = name; go.SetActive(true);
            UnpackIfInstance(go);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, 50f);
            SetText(rt.Find("Text (TMP)"), label);
            // 원본(IsCaptureVisible) 라벨은 폭 290 고정 — "시작할 때 업데이트 확인"은 두 줄로 접혀 50px 행을 넘친다(리뷰). 같은 카드의 본문 크기 행과 맞춘다.
            var labelTmp = rt.Find("Text (TMP)").GetComponent<TMP_Text>();
            labelTmp.fontSize = UiTheme.FontBody;
            labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
            labelTmp.overflowMode = TextOverflowModes.Ellipsis;
            ((RectTransform)labelTmp.transform).sizeDelta = new Vector2(540f, 34f);   // 스위치(우측 -16, 폭 56)와 겹치지 않는 범위
            ClearPersistentCallsInTree(rt);
            return rt;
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
        /// <summary>root 서브트리(비활성 포함)에서 이름이 name인 첫 트랜스폼. 없으면 null.</summary>
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        /// <summary>씬에서 T 컴포넌트 하나(비활성 포함)를 찾는다. 없으면 label을 담은 예외.</summary>
        static T FindComponent<T>(string label) where T : Component =>
            Object.FindFirstObjectByType<T>(FindObjectsInactive.Include) ?? throw new Exception(label + " 없음");
        /// <summary>parent 직속 자식 name이 있으면 즉시 파괴한다(멱등 재실행용).</summary>
        static void DestroyIfExists(Transform parent, string name)
        {
            var t = parent.Find(name); if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        /// <summary>복제본이 프리팹 인스턴스 루트면 완전히 언팩한다.</summary>
        static void UnpackIfInstance(GameObject go)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        /// <summary>t의 TMP 텍스트를 text로 바꾼다. TMP가 없으면 예외.</summary>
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
        /// <summary>컴포넌트 c의 UnityEvent 필드(eventField)에 직렬화된 영속 콜 목록을 비운다.</summary>
        static void ClearCalls(Component c, string eventField)
        {
            var so = new SerializedObject(c);
            var calls = so.FindProperty(eventField + ".m_PersistentCalls.m_Calls");
            if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
        /// <summary>직렬화 배열/리스트 필드의 index 자리에 value를 쓴다(짧으면 늘린다). 필드가 없으면 예외.</summary>
        static void SetListElement(Component target, string listField, int index, Object value)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(listField) ?? throw new Exception(target.GetType().Name + "." + listField + " 없음");
            if (list.arraySize < index + 1) list.arraySize = index + 1;
            list.GetArrayElementAtIndex(index).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        /// <summary>직렬화 배열 필드의 길이.</summary>
        static int ListSize(Component target, string listField) => new SerializedObject(target).FindProperty(listField).arraySize;
        /// <summary>로그·예외 메시지용 계층 경로("루트/자식/…").</summary>
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>
        /// 저장 전 자가 검증 — 탭 인덱스·나브 스킨/라벨, 페이지 비활성·ScrollRect 참조, 행 5개 존재·템플릿 제거, 버튼/값 라벨,
        /// ToggleSwitchVisual 참조 재매핑, 영속 이벤트 부재, Markers/tabs/tabButtons/toggles 등록, 원본 Reset 페이지 보존, 토글 라벨 서식. 어긋나면 예외.
        /// </summary>
        static void SelfCheck(Transform navButtons, Transform contentArea, GameObject nav, GameObject page, RectTransform toggleRow,
            NavRailSelection selection, PanelManager pm, SettingController sc, ToggleManager tm)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            Must(SettingTabOrderBaker.TabIndexOfNav(NavName) == TabIndex, "TabIndex가 순서 정본과 다르다");
            Must(SettingTabOrderBaker.TabPositionOfNav(navButtons, NavName) == TabIndex, $"Nav_업데이트가 {TabIndex}번째 탭이 아님");
            Must(nav.GetComponent<Button>().colors.normalColor.a < 0.01f, "Nav 버튼 normal 알파가 0이 아님(고스트 스킨 손실)");
            Must(contentArea.childCount == SettingTabOrderBaker.TabCount
                 && contentArea.GetChild(TabIndex).name == PageName,
                $"ContentArea/Update가 {TabIndex}번째 페이지가 아님");
            Must(!page.activeSelf, "페이지는 기본 비활성이어야 함");
            var sr = page.GetComponent<ScrollRect>();
            Must(sr != null && sr.content != null && sr.viewport != null && sr.content.IsChildOf(page.transform) && sr.viewport.IsChildOf(page.transform), "ScrollRect 참조가 복제 페이지 안을 가리키지 않음");
            var card = page.transform.Find("Viewport/Content/Card");
            foreach (var n in new[] { CurrentRow, LatestRow, CheckRow, ReleaseNotesRow, ToggleName, UpdateNowRow }) Must(card.Find(n) != null, "행 없음: " + n);
            SelfCheckReleaseNotesRow(card);
            Must(card.Find("ResetRow") == null, "템플릿 ResetRow가 남아 있음");
            Must(card.Find(CurrentRow + "/" + ValueName)?.GetComponent<TMP_Text>() != null, "CurrentVersionRow/Value 없음");
            Must(card.Find(CheckRow + "/" + CheckButtonName)?.GetComponent<Button>() != null, "CheckButton 없음");
            Must(card.Find(UpdateNowRow + "/" + UpdateNowButtonName)?.GetComponent<Button>()?.interactable == false, "UpdateNowButton은 기본 비활성");
            var tv = toggleRow.GetComponent<ToggleSwitchVisual>();
            Must(tv != null, "토글 행에 ToggleSwitchVisual 없음");
            var tso = new SerializedObject(tv);
            foreach (var f in new[] { "_toggle", "_track", "_knob" })
            {
                var obj = tso.FindProperty(f)?.objectReferenceValue as Component;
                Must(obj != null && obj.transform.IsChildOf(toggleRow), "ToggleSwitchVisual." + f + " 참조가 복제 행 밖을 가리킴");
            }
            foreach (var b in page.GetComponentsInChildren<Button>(true))
                Must(new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onClick 잔존: " + b.name);
            Must(selection.Markers.Length == SettingTabOrderBaker.TabCount && selection.Markers[TabIndex] == nav.transform.Find("Selected").gameObject, $"NavRailSelection.Markers[{TabIndex}] 불일치");
            Must(ListSize(pm, "tabs") == SettingTabOrderBaker.TabCount, "PanelManager.tabs 길이 불일치");
            Must(ListSize(sc, "tabButtons") == SettingTabOrderBaker.TabCount, "SettingController.tabButtons 길이 불일치");
            // 뒤에 구운 베이커들(StartupRow·RealTalkLookupRow·RestoreLastStateRow)이 toggles를 더 늘렸다 — 이 탭의 칸(13)까지 있으면 된다(옛 "정확히 14"는 낡은 검사).
            Must(ListSize(tm, "toggles") >= ToggleIndex + 1, $"ToggleManager.toggles 길이가 {ToggleIndex + 1}보다 짧음");
            foreach (var t in page.GetComponentsInChildren<Toggle>(true))
                Must(new SerializedObject(t).FindProperty("onValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onValueChanged 잔존: " + t.name);
            Must(new SerializedObject(pm).FindProperty("tabs").GetArrayElementAtIndex(TabIndex).objectReferenceValue == page, $"PanelManager.tabs[{TabIndex}]이 새 페이지가 아님");
            Must(new SerializedObject(tm).FindProperty("toggles").GetArrayElementAtIndex(ToggleIndex).objectReferenceValue == toggleRow.GetComponent<Toggle>(), "ToggleManager.toggles[13]이 새 토글이 아님");
            var resetCard = contentArea.Find("Reset/Viewport/Content/Card");
            Must(resetCard != null && resetCard.Find("ResetRow") != null, "원본 Reset 페이지가 훼손됨(ResetRow 없음)");
            Must(nav.transform.Find("Label").GetComponent<TMP_Text>().text == "업데이트", "Nav 라벨 텍스트");
            var toggleLabel = toggleRow.Find("Text (TMP)").GetComponent<TMP_Text>();
            // 토글 라벨은 본문 토큰(CloneToggleRow가 UiTheme.FontBody로 둔다) — 옛 리터럴 24는 폰트 스케일 통일(b6f83090) 뒤 낡은 검사였다.
            Must(Mathf.Approximately(toggleLabel.fontSize, UiTheme.FontBody) && toggleLabel.textWrappingMode == TextWrappingModes.NoWrap, "토글 라벨 FontBody/NoWrap");
        }
    }
}
