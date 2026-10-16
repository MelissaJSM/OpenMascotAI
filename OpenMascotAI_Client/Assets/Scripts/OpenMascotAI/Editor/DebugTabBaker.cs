// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/DebugTabBaker.cs
// 설정창 '디버그' 탭(Nav_디버그 + ContentArea/Debug: 성능·캐릭터·윈도우·측정·로그 카드 5개)을 굽고 구 디버그 잔재(DebugCanvas·Reporter·기타 탭 토글 행)를
// 지우는 에디터 베이커. 탭 자리·구분선은 SettingTabOrderBaker.Apply가 정하고, onClick 배선은 런타임(UiRuntimeBootstrap.WireDebugTab)이 한다.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Debug Tab 또는 -batchmode -executeMethod OpenMascotAI.EditorTools.DebugTabBaker.Bake. 멱등(기존 산출물 제거 후 재생성).
// public 상수(카드·행·버튼 이름)는 런타임 배선과 DebugTabModel이 참조하는 경로 계약이다.
// EN: Editor baker for the settings "Debug" tab (5 cards: perf, character, window, measure, log) that also removes the legacy
//     debug canvas/reporter/toggle row. Menu item or -executeMethod ...DebugTabBaker.Bake; idempotent. Tab order comes from
//     SettingTabOrderBaker, click wiring from UiRuntimeBootstrap.WireDebugTab; the public name constants are the path contract.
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
    /// 설정창 '디버그' 탭 베이크(1회, 멱등). MainScene의 SettingPanel에
    ///  - NavRail/NavButtons/Nav_디버그 (Nav_초기화 복제), NavRailSelection.Markers[TabIndex]
    ///  - ContentArea/Debug (Reset 페이지 복제 → 카드 5개: PerfCard(FPS/메모리) · CharCard(현재/위치배율/바운즈)
    ///    · WindowCard(집중 모드/마우스/히트 파츠) · MeasureCard(측정 시작/정지·결과 복사 버튼 + MeasureResultRow 결과 텍스트)
    ///    · LogCard(FilterRow 버튼 6개 + LogRow ScrollRect 본문))
    ///  - PanelManager.tabs[TabIndex] · SettingController.tabButtons[TabIndex] 등록
    /// 을 만들고, 구 디버그 잔재를 **제거**한다: 루트 DebugCanvas("Canvas": HitList/MouseCoord/DebugText/FrameCounter),
    /// 루트 Reporter, 기타 탭의 디버그 토글 행(ToggleManager.toggles[1] → null)과 그 행만 담고 있던 빈 "디버그 설정" 카드
    /// (+ 비활성 잔재 DebugTitle), TextManager.texts[8..10] → null.
    /// onClick 배선은 전부 런타임(UiRuntimeBootstrap.WireDebugTab) — 5차 베이크 원칙.
    /// </summary>
    public static class DebugTabBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>NavRail 탭 버튼 오브젝트 이름.</summary>
        public const string NavName = "Nav_디버그";
        /// <summary>ContentArea 아래 페이지 오브젝트 이름 — CharacterUiBaker.SelfCheck가 디버그 탭 서브트리를 제외할 때도 쓴다.</summary>
        public const string PageName = "Debug";
        /// <summary>페이지 Content 아래 카드 5개의 이름.</summary>
        public const string PerfCard = "PerfCard", CharCard = "CharCard", WindowCard = "WindowCard", MeasureCard = "MeasureCard", LogCard = "LogCard";
        /// <summary>측정 카드의 버튼 행 / 결과 행 / 결과 텍스트 이름.</summary>
        public const string MeasureRow = "MeasureRow", MeasureResultRow = "MeasureResultRow", MeasureText = "MeasureText";
        /// <summary>측정 시작·정지 토글 버튼 / 결과 복사 버튼 이름.</summary>
        public const string MeasureToggle = "MeasureToggle", MeasureCopy = "MeasureCopy";
        /// <summary>성능 카드의 값 행 이름.</summary>
        public const string FpsRow = "FpsRow", MemoryRow = "MemoryRow";
        /// <summary>캐릭터 카드의 값 행 이름.</summary>
        public const string CharRow = "CharRow", PosScaleRow = "PosScaleRow", BoundsRow = "BoundsRow";
        /// <summary>윈도우·입력 카드의 값 행 이름.</summary>
        public const string FocusRow = "FocusRow", MouseRow = "MouseRow", HitRow = "HitRow";
        /// <summary>로그 카드의 필터 행 / 스크롤 행 / 로그 텍스트 이름과, 값 행 안의 값 라벨 오브젝트 이름(Value).</summary>
        public const string FilterRow = "FilterRow", LogRow = "LogRow", LogText = "LogText", ValueName = "Value";
        /// <summary>로그 레벨 필터 버튼 4개의 이름.</summary>
        public const string FilterVerbose = "FilterVerbose", FilterLog = "FilterLog", FilterWarning = "FilterWarning", FilterError = "FilterError";
        /// <summary>로그 복사 / 지우기 버튼 이름.</summary>
        public const string CopyButton = "CopyButton", ClearButton = "ClearButton";
        const int TabIndex = 11;            // UISettingEnums.TabsEnum.Debug
        const int DebugToggleIndex = 1;     // UISettingEnums.TogglesEnum.IsDebug (결번)
        static readonly int[] DeadTextIndices = { 8, 9, 10 };   // TextsEnum.MouseCoordText/HitText/DebugText (결번)
        /// <summary>로그 스크롤 뷰(LogRow)의 고정 높이(px).</summary>
        const float LogViewHeight = 360f;

        /// <summary>
        /// 진입점. 기존 Nav/페이지 제거 → Nav_초기화 복제 → Reset 페이지 복제 후 카드 5개 채움 → NavRailSelection.Markers·PanelManager.tabs·
        /// SettingController.tabButtons 등록 → 구 디버그 잔재 제거 → SettingTabOrderBaker.Apply → SelfCheck → 씬 저장.
        /// 실패 시 예외로 중단(저장 안 함). 에디터 메인스레드 전용.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Debug Tab")]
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
            SetText(nav.transform.Find("Label"), "디버그");
            var selected = nav.transform.Find("Selected")?.gameObject ?? throw new Exception("Nav 마커(Selected) 없음");
            selected.SetActive(false);
            ClearPersistentCallsInTree(nav.transform);

            // 2) 페이지 — Reset 복제. 카드를 먼저 3개 더 복제(각각 CardHeader + ResetRow 템플릿을 가진 상태)한 뒤 채운다.
            var pageSrc = contentArea.Find("Reset") ?? throw new Exception("ContentArea/Reset 없음(복제 원본)");
            var page = Object.Instantiate(pageSrc.gameObject, contentArea);
            page.name = PageName; page.transform.SetAsLastSibling(); page.SetActive(false);
            UnpackIfInstance(page);
            var content = page.transform.Find("Viewport/Content") ?? throw new Exception("Debug/Viewport/Content 없음");
            var card0 = content.Find("Card") ?? throw new Exception("Debug/Viewport/Content/Card 없음");
            var perf = card0; perf.name = PerfCard;
            var chr = Object.Instantiate(perf.gameObject, content).transform; chr.name = CharCard;
            var win = Object.Instantiate(perf.gameObject, content).transform; win.name = WindowCard;
            var measure = Object.Instantiate(perf.gameObject, content).transform; measure.name = MeasureCard;
            var log = Object.Instantiate(perf.gameObject, content).transform; log.name = LogCard;

            FillValueCard(perf, "성능", new[] { (FpsRow, "FPS"), (MemoryRow, "메모리") });
            FillValueCard(chr, "캐릭터", new[] { (CharRow, "현재"), (PosScaleRow, "위치·배율"), (BoundsRow, "화면 바운즈") });
            FillValueCard(win, "윈도우·입력", new[] { (FocusRow, "집중 모드"), (MouseRow, "마우스"), (HitRow, "히트 파츠") });
            FillMeasureCard(measure);
            FillLogCard(log);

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

            // 4) 구 디버그 잔재 제거
            var tm = FindComponent<ToggleManager>("ToggleManager");
            var txm = FindComponent<TextManager>("TextManager");
            RemoveLegacyDebugObjects(scene, settingPanel, pm, tm, txm);

            // 5) 검증 → 저장
            // 자리·구분선·치수는 순서 정본이 정한다 — 여기서는 만들고 등록만 한다.
            SettingTabOrderBaker.Apply(settingPanel);

            SelfCheck(scene, navButtons, contentArea, nav, page, selection, pm, sc, tm, txm);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[DebugTabBaker] OK — " + PathOf(nav.transform) + " / " + PathOf(page.transform));
        }

        // ── 조립 ────────────────────────────────────────────────────────────────
        /// <summary>카드 헤더를 바꾸고 ResetRow 템플릿으로 "라벨 / 값" 행들을 만든 뒤 템플릿을 지운다.</summary>
        static void FillValueCard(Transform card, string header, (string name, string label)[] rows)
        {
            SetText(card.Find("CardHeader"), header);
            var template = card.Find("ResetRow") ?? throw new Exception(card.name + "/ResetRow 없음(행 템플릿)");
            foreach (var (name, label) in rows)
            {
                var row = CloneRow(template, card, name, label);
                ReplaceButtonWithValue(row, "—");
            }
            Object.DestroyImmediate(template.gameObject);
        }

        /// <summary>측정 카드: MeasureRow(측정 시작/정지 · 측정 결과 복사 — 좌측 버튼 2개) + MeasureResultRow(여러 줄 TMP, 폭 stretch, 높이는 ContentSizeFitter).
        /// 카드 VLG는 childControlHeight=0이라 행의 sizeDelta.y(=피터가 갱신)를 그대로 쓴다 — LogText와 같은 원리, 스크롤 없이 카드가 늘어난다.</summary>
        static void FillMeasureCard(Transform card)
        {
            SetText(card.Find("CardHeader"), "측정");
            var template = card.Find("ResetRow") ?? throw new Exception(card.name + "/ResetRow 없음(행 템플릿)");
            var labelTmp = template.Find("Label").GetComponent<TMP_Text>();

            var row = CloneRow(template, card, MeasureRow, "");
            Object.DestroyImmediate(row.Find("Label").gameObject);   // 빈 라벨(죽은 레이캐스트 타깃) 제거 — FilterRow와 동일
            var proto = row.Find("ResetButton")?.GetComponent<Button>() ?? throw new Exception("MeasureRow/ResetButton 없음");
            MakeButton(row, proto, MeasureToggle, "측정 시작", UiTheme.Accent, left: true, x: 16f, width: 120f);
            MakeButton(row, proto, MeasureCopy, "측정 결과 복사", UiTheme.TextPrimary, left: true, x: 140f, width: 140f);
            Object.DestroyImmediate(proto.gameObject);

            var resultGo = new GameObject(MeasureResultRow, typeof(RectTransform));
            resultGo.layer = card.gameObject.layer;
            var result = (RectTransform)resultGo.transform; result.SetParent(card, false);
            result.sizeDelta = new Vector2(0f, 60f);
            var bg = resultGo.AddComponent<Image>(); bg.color = UiTheme.Background; bg.raycastTarget = false;
            var fitRow = resultGo.AddComponent<ContentSizeFitter>(); fitRow.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var vlg = resultGo.AddComponent<VerticalLayoutGroup>();   // 자식 TMP의 preferredHeight를 행 높이로 전달
            vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.padding = new RectOffset(0, 0, 0, 0);

            var textGo = new GameObject(MeasureText, typeof(RectTransform));
            textGo.layer = resultGo.layer;
            var trt = (RectTransform)textGo.transform; trt.SetParent(result, false);
            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.font = labelTmp.font; tmp.fontSize = UiTheme.FontMedium; tmp.color = UiTheme.TextPrimary; tmp.richText = false;
            tmp.parseCtrlCharacters = false;
            tmp.alignment = TextAlignmentOptions.TopLeft; tmp.textWrappingMode = TextWrappingModes.Normal; tmp.raycastTarget = false;
            tmp.margin = new Vector4(8f, 6f, 8f, 6f); tmp.text = "(측정 결과 없음)";

            Object.DestroyImmediate(template.gameObject);
        }

        /// <summary>로그 카드: FilterRow(필터 버튼 4 + 복사/지우기) + LogRow(ScrollRect + RectMask2D + LogText).</summary>
        static void FillLogCard(Transform card)
        {
            SetText(card.Find("CardHeader"), "로그");
            var template = card.Find("ResetRow") ?? throw new Exception(card.name + "/ResetRow 없음(행 템플릿)");
            var labelTmp = template.Find("Label").GetComponent<TMP_Text>();

            // FilterRow — 라벨 비우고, ResetButton을 원형으로 버튼 6개 배치(좌: 필터 4, 우: 지우기·복사)
            var filter = CloneRow(template, card, FilterRow, "");
            Object.DestroyImmediate(filter.Find("Label").gameObject);   // 빈 라벨(죽은 레이캐스트 타깃) 제거 — 폰트는 위 labelTmp로 이미 확보
            var proto = filter.Find("ResetButton")?.GetComponent<Button>() ?? throw new Exception("FilterRow/ResetButton 없음");
            // 최소 창 폭(패널 760px → 행 폭 ≈ 526)에서도 겹치지 않게: 좌측 4개(폭 80, 간격 4 → 348까지), 우측 2개(폭 70 → 366부터)
            MakeButton(filter, proto, FilterVerbose, "Verbose", UiTheme.Accent, left: true, x: 16f, width: 80f);
            MakeButton(filter, proto, FilterLog, "Log", UiTheme.Accent, left: true, x: 100f, width: 80f);
            MakeButton(filter, proto, FilterWarning, "Warn", UiTheme.Accent, left: true, x: 184f, width: 80f);
            MakeButton(filter, proto, FilterError, "Error", UiTheme.Accent, left: true, x: 268f, width: 80f);
            MakeButton(filter, proto, ClearButton, "지우기", UiTheme.TextPrimary, left: false, x: -16f, width: 70f);
            MakeButton(filter, proto, CopyButton, "복사", UiTheme.TextPrimary, left: false, x: -90f, width: 70f);
            Object.DestroyImmediate(proto.gameObject);

            // LogRow — 고정 높이 뷰(카드 VLG는 childControlHeight=0 → sizeDelta.y 사용)
            var rowGo = new GameObject(LogRow, typeof(RectTransform));
            rowGo.layer = card.gameObject.layer;
            var row = (RectTransform)rowGo.transform; row.SetParent(card, false);
            row.sizeDelta = new Vector2(0f, LogViewHeight);
            var bg = rowGo.AddComponent<Image>(); bg.color = UiTheme.Background; bg.raycastTarget = true;
            rowGo.AddComponent<RectMask2D>();
            var sr = rowGo.AddComponent<ScrollRect>();
            sr.horizontal = false; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f; sr.inertia = false;

            var textGo = new GameObject(LogText, typeof(RectTransform));
            textGo.layer = rowGo.layer;
            var trt = (RectTransform)textGo.transform; trt.SetParent(row, false);
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f); trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = Vector2.zero; trt.sizeDelta = new Vector2(0f, 40f);
            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.font = labelTmp.font; tmp.fontSize = UiTheme.FontMedium; tmp.color = UiTheme.TextPrimary; tmp.richText = true;
            tmp.parseCtrlCharacters = false;   // 로그 속 "\n"·"\t"·"\u####"(윈도우 경로 등)가 제어문자로 바뀌지 않게(DebugTabModel 요구)
            tmp.alignment = TextAlignmentOptions.TopLeft; tmp.textWrappingMode = TextWrappingModes.Normal; tmp.raycastTarget = false;
            tmp.margin = new Vector4(8f, 6f, 8f, 6f); tmp.text = "(로그 없음)";
            var fit = textGo.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = trt;   // viewport는 비워 둔다 → ScrollRect 자신의 RectTransform(RectMask2D가 마스크)

            Object.DestroyImmediate(template.gameObject);
        }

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

        /// <summary>행의 버튼(ResetButton)을 오른쪽 정렬 값 라벨(TMP 본문 크기, 폭 480, 말줄임)로 바꾼다.</summary>
        static void ReplaceButtonWithValue(RectTransform row, string initial)
        {
            var btn = row.Find("ResetButton") ?? throw new Exception(row.name + ": ResetButton 없음");
            var labelTmp = row.Find("Label").GetComponent<TMP_Text>();
            Object.DestroyImmediate(btn.gameObject);
            var go = new GameObject(ValueName, typeof(RectTransform));
            go.layer = row.gameObject.layer;
            var rt = (RectTransform)go.transform; rt.SetParent(row, false);
            rt.anchorMin = new Vector2(1f, 0.5f); rt.anchorMax = new Vector2(1f, 0.5f); rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-16f, 0f); rt.sizeDelta = new Vector2(480f, 34f);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = labelTmp.font; tmp.fontSize = UiTheme.FontBody; tmp.color = UiTheme.TextPrimary; tmp.text = initial;
            tmp.alignment = TextAlignmentOptions.MidlineRight; tmp.textWrappingMode = TextWrappingModes.NoWrap; tmp.overflowMode = TextOverflowModes.Ellipsis; tmp.raycastTarget = false;
        }

        /// <summary>원형 버튼을 복제해 한 행 안에 좌/우 기준으로 배치한다(라벨·색·폭 지정).</summary>
        static Button MakeButton(RectTransform row, Button proto, string name, string label, Color labelColor, bool left, float x, float width)
        {
            var go = Object.Instantiate(proto.gameObject, row); go.name = name;
            var rt = (RectTransform)go.transform;
            float ax = left ? 0f : 1f;
            rt.anchorMin = new Vector2(ax, 0.5f); rt.anchorMax = new Vector2(ax, 0.5f); rt.pivot = new Vector2(ax, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f); rt.sizeDelta = new Vector2(width, 34f);
            var tmp = go.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception(name + ": 라벨 TMP 없음");
            tmp.text = label; tmp.color = labelColor;
            var b = go.GetComponent<Button>(); b.interactable = true;
            ClearCalls(b, "m_OnClick");
            return b;
        }

        // ── 제거 ────────────────────────────────────────────────────────────────
        /// <summary>DebugCanvas·Reporter·기타 탭 디버그 토글 행(+빈 "디버그 설정" 카드·DebugTitle)을 지우고 참조 슬롯을 비운다. 대상이 없으면 건너뛴다(멱등).</summary>
        static void RemoveLegacyDebugObjects(Scene scene, Transform settingPanel, PanelManager pm, ToggleManager tm, TextManager txm)
        {
            // DebugCanvas — PanelManager.debugCanvas 참조 우선, 없으면 루트 "Canvas"(FrameCounter 자식 보유)로 식별
            var pmSo = new SerializedObject(pm);
            var dc = pmSo.FindProperty("debugCanvas");
            if (dc != null && dc.objectReferenceValue is Canvas canvas)
            {
                Object.DestroyImmediate(canvas.gameObject);
                dc.objectReferenceValue = null; pmSo.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "Canvas" && root.transform.Find("FrameCounter") != null) { Object.DestroyImmediate(root); break; }

            // Reporter(Unity-Logs-Viewer) 루트 오브젝트
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "Reporter") { Object.DestroyImmediate(root); break; }

            // 구 FrameCounter 두 번째 사본 — 루트 GUI 오브젝트에 잠들어 있던 컴포넌트. 스크립트 삭제(Task 5) 후 Missing Script로 남는다.
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "GUI" && GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(root) > 0)
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(root);

            // 기타 탭의 디버그 토글 행(프리팹 인스턴스 루트 "Debug") — toggles[1] 참조로 찾는다
            var tmSo = new SerializedObject(tm);
            var toggles = tmSo.FindProperty("toggles") ?? throw new Exception("ToggleManager.toggles 없음");
            if (toggles.arraySize > DebugToggleIndex)
            {
                var el = toggles.GetArrayElementAtIndex(DebugToggleIndex);
                if (el.objectReferenceValue is Toggle t)
                {
                    // 프리팹 인스턴스(Toggle.prefab) — 내부 오브젝트 파괴는 금지라 인스턴스 루트째 지운다
                    var victim = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject) ?? t.gameObject;
                    if (victim.name != "Debug") throw new Exception("toggles[1]이 'Debug' 행이 아님: " + victim.name);
                    Object.DestroyImmediate(victim);
                }
                el.objectReferenceValue = null;
                tmSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // 디버그 토글 행만 담고 있던 기타 탭의 "디버그 설정" 카드(이제 빈 52px 카드) — 재실행 시 toggles[1]이 이미 null이라 헤더 텍스트로 찾는다
            var emptyCard = FindCardByHeader(settingPanel, "디버그 설정");
            if (emptyCard != null) Object.DestroyImmediate(emptyCard.gameObject);
            // 기타 페이지의 비활성 잔재 DebugTitle(프리팹 인스턴스)
            var debugTitle = FindByName(settingPanel, "DebugTitle");
            if (debugTitle != null)
                Object.DestroyImmediate(PrefabUtility.GetOutermostPrefabInstanceRoot(debugTitle.gameObject) ?? debugTitle.gameObject);

            // TextManager.texts[8..10] — 오브젝트는 DebugCanvas와 함께 사라졌으므로 슬롯만 비운다
            var txSo = new SerializedObject(txm);
            var texts = txSo.FindProperty("texts") ?? throw new Exception("TextManager.texts 없음");
            foreach (var i in DeadTextIndices)
                if (texts.arraySize > i) texts.GetArrayElementAtIndex(i).objectReferenceValue = null;
            txSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // ── 유틸 ────────────────────────────────────────────────────────────────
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
        /// <summary>서브트리의 Button.onClick / Toggle.onValueChanged 영속 콜 제거 — 복제 원본의 씬 배선이 따라오지 않게.</summary>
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
        /// <summary>직렬화 리스트 필드의 i번째 오브젝트 참조(SelfCheck용 되읽기).</summary>
        static Object ListRef(Component target, string listField, int i) => new SerializedObject(target).FindProperty(listField).GetArrayElementAtIndex(i).objectReferenceValue;
        /// <summary>씬 루트부터의 전체 경로 문자열(로그·예외 메시지용).</summary>
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>
        /// 베이크 결과 검증 — 탭 위치(순서 정본과 일치)·Nav 고스트 스킨·페이지 비활성·ScrollRect 참조·카드/행/버튼 경로 계약·
        /// 템플릿 잔존 없음·영속 onClick 없음·직렬화 목록(Markers/tabs/tabButtons) 일치·잔재 제거 확인·원본(Reset 페이지, 기타 탭 행) 무손상. 실패 시 예외.
        /// </summary>
        static void SelfCheck(Scene scene, Transform navButtons, Transform contentArea, GameObject nav, GameObject page,
            NavRailSelection selection, PanelManager pm, SettingController sc, ToggleManager tm, TextManager txm)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            Must(SettingTabOrderBaker.TabIndexOfNav(NavName) == TabIndex, "TabIndex가 순서 정본과 다르다");
            Must(SettingTabOrderBaker.TabPositionOfNav(navButtons, NavName) == TabIndex, $"Nav_디버그가 {TabIndex}번째 탭이 아님");
            Must(nav.GetComponent<Button>().colors.normalColor.a < 0.01f, "Nav 버튼 normal 알파가 0이 아님(고스트 스킨 손실)");
            Must(nav.transform.Find("Label").GetComponent<TMP_Text>().text == "디버그", "Nav 라벨 텍스트");
            Must(contentArea.childCount == SettingTabOrderBaker.TabCount
                 && contentArea.GetChild(TabIndex).name == PageName,
                $"ContentArea/Debug가 {TabIndex}번째 페이지가 아님");
            Must(!page.activeSelf, "페이지는 기본 비활성이어야 함");
            var sr = page.GetComponent<ScrollRect>();
            Must(sr != null && sr.content != null && sr.viewport != null && sr.content.IsChildOf(page.transform) && sr.viewport.IsChildOf(page.transform), "페이지 ScrollRect 참조가 복제 페이지 안을 가리키지 않음");
            var content = page.transform.Find("Viewport/Content");
            foreach (var c in new[] { PerfCard, CharCard, WindowCard, MeasureCard, LogCard })
            {
                Must(content.Find(c) != null, "카드 없음: " + c);
                Must(content.Find(c + "/ResetRow") == null, "템플릿 ResetRow 잔존: " + c);
            }
            foreach (var (card, row) in new[] { (PerfCard, FpsRow), (PerfCard, MemoryRow), (CharCard, CharRow), (CharCard, PosScaleRow), (CharCard, BoundsRow), (WindowCard, FocusRow), (WindowCard, MouseRow), (WindowCard, HitRow) })
                Must(content.Find($"{card}/{row}/{ValueName}")?.GetComponent<TMP_Text>() != null, $"값 라벨 없음: {card}/{row}/{ValueName}");
            foreach (var b in new[] { FilterVerbose, FilterLog, FilterWarning, FilterError, CopyButton, ClearButton })
                Must(content.Find($"{LogCard}/{FilterRow}/{b}")?.GetComponent<Button>() != null, "필터 버튼 없음: " + b);
            Must(content.Find($"{LogCard}/{FilterRow}/ResetButton") == null, "FilterRow/ResetButton 원형 잔존");
            foreach (var b in new[] { MeasureToggle, MeasureCopy })
                Must(content.Find($"{MeasureCard}/{MeasureRow}/{b}")?.GetComponent<Button>() != null, "측정 버튼 없음: " + b);
            Must(content.Find($"{MeasureCard}/{MeasureRow}/ResetButton") == null, "MeasureRow/ResetButton 원형 잔존");
            Must(content.Find($"{MeasureCard}/{MeasureRow}/Label") == null, "MeasureRow/Label(빈 라벨) 잔존");
            var measureText = content.Find($"{MeasureCard}/{MeasureResultRow}/{MeasureText}")?.GetComponent<TextMeshProUGUI>();
            Must(measureText != null && !measureText.richText && !measureText.parseCtrlCharacters, "MeasureText 결손 또는 richText/parseCtrlCharacters 설정 불일치");
            Must(content.Find($"{MeasureCard}/{MeasureResultRow}")?.GetComponent<ContentSizeFitter>() != null, "MeasureResultRow ContentSizeFitter 없음");
            var logRow = content.Find($"{LogCard}/{LogRow}");
            var logSr = logRow != null ? logRow.GetComponent<ScrollRect>() : null;
            var logText = content.Find($"{LogCard}/{LogRow}/{LogText}")?.GetComponent<TextMeshProUGUI>();
            Must(logSr != null && logText != null && logSr.content == (RectTransform)logText.transform && logRow.GetComponent<RectMask2D>() != null, "LogRow ScrollRect/RectMask2D/LogText 구성 결손");
            Must(logText != null && logText.richText && !logText.parseCtrlCharacters, "LogText는 richText=true, parseCtrlCharacters=false");
            foreach (var b in page.GetComponentsInChildren<Button>(true))
                Must(new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onClick 잔존: " + b.name);
            Must(selection.Markers.Length == SettingTabOrderBaker.TabCount && selection.Markers[TabIndex] == nav.transform.Find("Selected").gameObject, $"NavRailSelection.Markers[{TabIndex}] 불일치");
            Must(ListSize(pm, "tabs") == SettingTabOrderBaker.TabCount && ListRef(pm, "tabs", TabIndex) == page, $"PanelManager.tabs[{TabIndex}]");
            Must(ListSize(sc, "tabButtons") == SettingTabOrderBaker.TabCount, "SettingController.tabButtons 길이 불일치");
            Must(ListRef(sc, "tabButtons", TabIndex) == nav.GetComponent<Button>(), $"tabButtons[{TabIndex}]이 새 Nav 버튼이 아님");
            // 제거 확인
            Must(ListSize(tm, "toggles") > DebugToggleIndex && ListRef(tm, "toggles", DebugToggleIndex) == null, "ToggleManager.toggles[1]이 비어 있지 않음");
            foreach (var i in DeadTextIndices) Must(ListRef(txm, "texts", i) == null, $"TextManager.texts[{i}]이 비어 있지 않음");
            foreach (var root in scene.GetRootGameObjects())
            {
                Must(root.name != "Reporter", "Reporter 루트 잔존");
                Must(!(root.name == "Canvas" && root.transform.Find("FrameCounter") != null), "DebugCanvas 루트 잔존");
                Must(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(root) == 0, "루트 " + root.name + "에 Missing Script 잔존");
            }
            var resetCard = contentArea.Find("Reset/Viewport/Content/Card");
            Must(resetCard != null && resetCard.Find("ResetRow") != null, "원본 Reset 페이지가 훼손됨(ResetRow 없음)");
            var etcCapture = FindByName(contentArea.parent, "IsCaptureVisible");   // settingPanel 전체에서
            Must(etcCapture != null, "기타 탭 IsCaptureVisible 토글 행이 사라짐(잘못된 행을 지웠을 가능성)");
            Must(FindCardByHeader(contentArea.parent, "디버그 설정") == null, "기타 탭 빈 '디버그 설정' 카드 잔존");
            Must(FindByName(contentArea.parent, "DebugTitle") == null, "기타 탭 DebugTitle 잔존");
            Must(content.Find($"{LogCard}/{FilterRow}/Label") == null, "FilterRow/Label(빈 라벨) 잔존");
        }
        /// <summary>root 서브트리(비활성 포함)에서 이름이 일치하는 첫 Transform. 없으면 null.</summary>
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        /// <summary>root 아래에서 이름이 "Card"이고 자식 CardHeader의 TMP 텍스트가 header인 카드를 찾는다(없으면 null).</summary>
        static Transform FindCardByHeader(Transform root, string header)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Card") continue;
                var h = t.Find("CardHeader");
                var tmp = h != null ? h.GetComponent<TMP_Text>() : null;
                if (tmp != null && tmp.text == header) return t;
            }
            return null;
        }
    }
}
