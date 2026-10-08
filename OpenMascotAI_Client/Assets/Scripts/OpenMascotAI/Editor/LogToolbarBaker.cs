// ──────────────────────────────────────────────────────────────────────────────
// Editor/LogToolbarBaker.cs
// MainScene 로그창(LogPanel) 툴바를 굽는 에디터 베이커 — '전체 삭제' 버튼을 오른쪽 앵커로 옮기고, 왼쪽에 '대화만 보기' 스위치(ConversationOnly,
// 기타 탭 IsCaptureVisible 행 복제)를, 그 사이에 검색 칸(SearchField, 서버 탭 IP 입력칸 복제 — C12)을 만들며, ChatScroll 위쪽에 툴바 높이+간격만큼
// 여백을 연다. 토글·검색 배선은 런타임(WireLogWindow → LogController.BindSearchField).
// 실행: 메뉴 Tools/OpenMascotAI/Bake Log Toolbar 또는 -executeMethod OpenMascotAI.EditorTools.LogToolbarBaker.Bake(저장)·Verify(저장 없이 검사).
// 멱등(있으면 제자리 정렬만). 씬만 저장한다(동적 폰트 아틀라스 — git 제외 사용자 파일 — 를 일부러 저장하지 않는다).
// LogSessionPaneBaker·NewConversationCardBaker가 상수(EdgeInset·ToolBarGap·ItemHeight)·헬퍼(FindInScene·MarkChanged·ClearAllPersistentCalls)를 공유한다.
// EN: Editor baker for the log window toolbar: right-anchors the "delete all" button, adds a "conversation only" switch cloned
//     from the settings toggle row, puts a search field between them (cloned from the server-tab IP input, rich text off, C12),
//     and opens a gap above the chat scroll. Menu item or -executeMethod ...LogToolbarBaker.Bake (saves) / Verify (checks only);
//     idempotent; the toggle and the search field are wired at runtime by WireLogWindow. Shares constants/helpers with
//     LogSessionPaneBaker and NewConversationCardBaker.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

using OpenMascotAI.GUI.Window;
using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 로그창 툴바 배치 베이크(멱등).
    ///
    /// '전체 삭제'는 툴바 **왼쪽 끝**에 붙어 있었다(왼쪽 앵커, 좌 여백 12px). 툴바에 다른
    /// 항목이 없어서 창을 넓히면 버튼만 왼쪽에 덩그러니 남고 오른쪽이 통째로 비었다
    /// (2026-08-26 제보). 파괴적 액션은 오른쪽 끝에 두는 편이 이 앱의 다른 창(설정 행의
    /// 버튼, 대화 상자 하단)과도 결이 맞는다.
    ///
    /// 오른쪽 앵커로 바꾸므로 창을 리사이즈해도 오른쪽 끝에서 같은 여백을 유지한다.
    /// 크기(96×28)와 세로 중앙 정렬은 그대로 둔다.
    ///
    /// 세로도 함께 본다: 채팅 영역이 툴바 바로 아래 0px에 붙어 있어 버튼 아래로 2px밖에
    /// 남지 않았다. 제목줄↔툴바와 같은 간격을 아래에도 줘 버튼 위아래를 맞춘다.
    /// </summary>
    public static class LogToolbarBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string ButtonPath = "GUI/TotalCanvas/LogPanel/ToolBar/AllDeleteButton";

        /// <summary>툴바 가장자리 여백(px). 옮기기 전 왼쪽 여백과 같은 값이라 시각적 무게가 유지된다.</summary>
        public const float EdgeInset = 12f;
        /// <summary>툴바와 채팅 영역 사이 간격(px). 제목줄↔툴바 간격과 같은 값이다.</summary>
        public const float ToolBarGap = 8f;

        const string SwitchSrcName = "IsCaptureVisible";   // 설정창 기타 탭의 스위치 행 (복제 원본)
        /// <summary>'대화만 보기' 토글 오브젝트 이름 — 런타임 배선(WireLogWindow)과의 계약.</summary>
        public const string FilterToggleName = "ConversationOnly";
        const string FilterLabel = "대화만 보기";
        /// <summary>토글 묶음(라벨 + 스위치)의 폭(px).</summary>
        const float FilterWidth = 172f;
        /// <summary>툴바 항목 높이(px) — LogSessionPaneBaker의 "+ 새 대화" 버튼도 같은 높이를 쓴다.</summary>
        public const float ItemHeight = 28f;
        /// <summary>묶음 안 라벨 폭(px). 남는 자리는 스위치가 오른쪽 끝에서 쓴다.</summary>
        const float FilterLabelWidth = 104f;
        /// <summary>툴바 라벨 글자 크기(px) — '전체 삭제' 버튼 라벨과 같은 값(공통 소형 크기).</summary>
        const float FilterLabelSize = UiTheme.FontSmall;

        /// <summary>검색 칸 복제 원본 — 서버 탭 IP 입력칸(스킨을 받은 둥근 입력칸, 안내 문구 포함).</summary>
        const string SearchSrcPath = "GUI/TotalCanvas/SettingPanel/ContentArea/Monitoring/Viewport/Content/Card/IP/IpInput";
        /// <summary>검색 칸 안내 문구(번역 키).</summary>
        public const string SearchPlaceholder = "대화 검색 · Enter";
        /// <summary>검색 칸과 양옆 항목 사이 간격(px).</summary>
        const float SearchGap = 8f;
        /// <summary>최소 창 폭에서도 검색 칸이 이만큼은 남아야 한다(px).</summary>
        const float SearchMinWidth = 120f;
        /// <summary>검색 칸 안쪽 글자 여백(좌우·위아래, px).</summary>
        const float SearchPadX = 10f, SearchPadY = 2f;

        /// <summary>
        /// 진입점. ToolBar에 LayoutGroup이 없는지 확인(앵커 배치 전제) → '전체 삭제' 오른쪽 앵커 → '대화만 보기' 토글 생성/정렬 →
        /// 검색 칸 생성/정렬(C12) → ChatScroll 위 여백 → SelfCheck(최소 창 폭에서 세 항목이 겹치지 않는지까지) 통과 시 씬 저장.
        /// 실패 시 예외로 중단(저장 안 함).
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Log Toolbar")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var button = FindInScene(scene, ButtonPath) ?? throw new Exception(ButtonPath + " 없음");
            var toolbar = button.parent as RectTransform ?? throw new Exception("ToolBar가 RectTransform이 아님");

            // 레이아웃 그룹이 붙으면 앵커 대신 그쪽이 자리를 정한다 — 조용히 무시되지 않도록 세운다.
            if (toolbar.GetComponent<LayoutGroup>() != null)
                throw new Exception("ToolBar에 LayoutGroup이 생겼다 — 앵커 배치가 무시되므로 이 베이커를 고쳐라");

            var rt = (RectTransform)button;
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-EdgeInset, 0f);
            MarkChanged(rt);

            var filter = EnsureFilterToggle(scene, toolbar);
            var search = EnsureSearchField(scene, toolbar, rt);

            var chat = toolbar.parent.Find("ChatScroll") as RectTransform
                       ?? throw new Exception("LogPanel/ChatScroll 없음");
            OpenGapBelowToolBar(toolbar, chat);

            SelfCheck(rt, toolbar, chat, filter, search);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log($"[LogToolbarBaker] OK — 버튼 오른쪽 여백 {EdgeInset}px, 채팅 영역 위 여백 {ChatTopInsetFor(toolbar):F0}px (툴바 아래 {ToolBarGap:F0}px)");
        }

        /// <summary>검증만(씬 저장 없음) — 세 항목 배치·검색 칸 구조·최소 창 폭 겹침.</summary>
        [MenuItem("Tools/OpenMascotAI/Verify Log Toolbar")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var button = FindInScene(scene, ButtonPath) as RectTransform ?? throw new Exception(ButtonPath + " 없음");
            var toolbar = button.parent as RectTransform;
            var chat = toolbar.parent.Find("ChatScroll") as RectTransform ?? throw new Exception("LogPanel/ChatScroll 없음");
            var filter = toolbar.Find(FilterToggleName) as RectTransform ?? throw new Exception(FilterToggleName + " 없음");
            var search = toolbar.Find(OpenMascotAI.GUI.Log.LogController.SearchFieldName) as RectTransform
                         ?? throw new Exception(OpenMascotAI.GUI.Log.LogController.SearchFieldName + " 없음");
            SelfCheck(button, toolbar, chat, filter, search);
            Debug.Log("[LogToolbarBaker] VERIFY OK");
        }

        /// <summary>
        /// 툴바 가운데 검색 칸(C12)을 만들거나 제자리에 맞춘다(멱등) — 서버 탭 IP 입력칸을 씬 인스턴스째 복제(스킨 외관 공유)해 언팩하고,
        /// '대화만 보기' 오른쪽 끝 + 간격부터 '전체 삭제' 왼쪽 끝 − 간격까지 가로로 늘린다(창을 넓히면 같이 넓어진다). 글자·안내는 툴바 크기(FontSmall),
        /// 한 줄, 영속 이벤트 없음(배선은 런타임 LogController.BindSearchField). 높이는 툴바 항목과 같다.
        /// </summary>
        static RectTransform EnsureSearchField(Scene scene, RectTransform toolbar, RectTransform deleteButton)
        {
            string name = OpenMascotAI.GUI.Log.LogController.SearchFieldName;
            var field = toolbar.Find(name) as RectTransform;
            if (field == null)
            {
                var src = FindInScene(scene, SearchSrcPath) ?? throw new Exception(SearchSrcPath + " 없음(검색 칸 복제 원본)");
                var go = UnityEngine.Object.Instantiate(src.gameObject, toolbar);
                go.name = name;
                if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                field = (RectTransform)go.transform;
            }
            field.SetSiblingIndex(1);   // 대화만 보기(0) · 검색(1) · 전체 삭제(2)
            field.anchorMin = new Vector2(0f, 0.5f);
            field.anchorMax = new Vector2(1f, 0.5f);
            field.pivot = new Vector2(0.5f, 0.5f);
            field.offsetMin = new Vector2(EdgeInset + FilterWidth + SearchGap, -ItemHeight * 0.5f);
            field.offsetMax = new Vector2(-(EdgeInset + deleteButton.sizeDelta.x + SearchGap), ItemHeight * 0.5f);
            MarkChanged(field);

            var input = field.GetComponent<TMP_InputField>() ?? throw new Exception("검색 칸에 TMP_InputField가 없다");
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.characterLimit = 100;
            input.restoreOriginalTextOnEscape = false;
            input.richText = false;   // 검색어의 꺾쇠를 서식으로 읽지 않는다 — "<b>"를 치면 글자 그대로 보인다(입력 글자 TMP에도 전파된다)
            input.pointSize = UiTheme.FontSmall;
            input.text = "";
            MarkChanged(input);

            var area = field.Find("Text Area") as RectTransform ?? throw new Exception("검색 칸 Text Area 없음");
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(SearchPadX, SearchPadY);
            area.offsetMax = new Vector2(-SearchPadX, -SearchPadY);
            MarkChanged(area);
            foreach (var t in new[] { input.textComponent, input.placeholder as TMP_Text })
            {
                if (t == null) throw new Exception("검색 칸 글자/안내 TMP 없음");
                t.fontSize = UiTheme.FontSmall;
                t.alignment = TextAlignmentOptions.MidlineLeft;
                // 입력 글자는 TMP_InputField(한 줄)가 씬을 열 때마다 PreserveWhitespaceNoWrap로 맞추므로 같은 값으로 굽는다 —
                // NoWrap으로 구우면 다음 배치가 그 값을 바꿔 다른 베이커의 씬 저장에 섞여 든다(K7 실측).
                t.textWrappingMode = t == input.textComponent ? TextWrappingModes.PreserveWhitespaceNoWrap : TextWrappingModes.NoWrap;
                if (t == input.textComponent) t.richText = false;   // input.richText가 이미 맞췄지만 저장되는 값으로 한 번 더 못 박는다
                MarkChanged(t);
            }
            var ph = (TMP_Text)input.placeholder;
            ph.text = SearchPlaceholder;
            ph.color = new Color(UiTheme.TextSecondary.r, UiTheme.TextSecondary.g, UiTheme.TextSecondary.b, 0.75f);
            ph.overflowMode = TextOverflowModes.Ellipsis;
            ph.raycastTarget = false;
            MarkChanged(ph);

            ClearAllPersistentCalls(field);
            return field;
        }

        /// <summary>서브트리 컴포넌트의 모든 UnityEvent 영속 호출을 지운다(입력칸 onEndEdit·onSubmit·onValueChanged 등 — 배선은 런타임 전용).</summary>
        internal static void ClearAllPersistentCalls(Transform root)
        {
            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                var so = new SerializedObject(c);
                // 경로를 먼저 모은 뒤 비운다 — 순회 중에 배열 크기를 바꾸면 반복자가 어긋난다.
                var paths = new System.Collections.Generic.List<string>();
                var it = so.GetIterator();
                while (it.NextVisible(true))
                    if (it.propertyType == SerializedPropertyType.Generic && it.isArray && it.propertyPath.EndsWith("m_PersistentCalls.m_Calls") && it.arraySize > 0)
                        paths.Add(it.propertyPath);
                if (paths.Count == 0) continue;
                foreach (var path in paths) so.FindProperty(path).arraySize = 0;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// 툴바 왼쪽의 '대화만 보기' 토글을 만들거나 제자리에 맞춘다(멱등).
        ///
        /// 설정창 기타 탭의 스위치 행(IsCaptureVisible)을 **씬 인스턴스째 복제**한다 —
        /// ToggleSwitchVisual의 _toggle/_track/_knob 직렬화 참조를 Instantiate가 서브트리
        /// 안으로 재매핑해 주고, 스킨 베이크를 받은 외관도 그대로 따라온다(프리팹에서 새로
        /// 만들면 구 스킨이 되살아난다). 원본의 영속 onValueChanged(캡처 토글)는 지운다 —
        /// 배선은 런타임(WireLogWindow) 전용이다.
        /// </summary>
        static RectTransform EnsureFilterToggle(Scene scene, RectTransform toolbar)
        {
            var existing = toolbar.Find(FilterToggleName) as RectTransform;
            if (existing == null)
            {
                var src = FindInScene(scene, "GUI/TotalCanvas/SettingPanel")?.GetComponentsInChildren<Transform>(true)
                    is { } all ? Array.Find(all, t => t.name == SwitchSrcName) : null;
                if (src == null) throw new Exception($"설정창에서 {SwitchSrcName} 스위치 행을 찾지 못했다(복제 원본)");
                var go = UnityEngine.Object.Instantiate(src.gameObject, toolbar);
                go.name = FilterToggleName;
                if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                existing = (RectTransform)go.transform;
            }

            existing.SetAsFirstSibling();          // 왼쪽 묶음이 먼저
            existing.anchorMin = new Vector2(0f, 0.5f);
            existing.anchorMax = new Vector2(0f, 0.5f);
            existing.pivot = new Vector2(0f, 0.5f);
            existing.anchoredPosition = new Vector2(EdgeInset, 0f);
            existing.sizeDelta = new Vector2(FilterWidth, ItemHeight);

            var label = existing.Find("Text (TMP)") ?? existing.Find("Label")
                        ?? throw new Exception("복제한 스위치 행에 라벨이 없다");
            label.name = "Label";
            var lrt = (RectTransform)label;
            lrt.anchorMin = new Vector2(0f, 0.5f);
            lrt.anchorMax = new Vector2(0f, 0.5f);
            lrt.pivot = new Vector2(0f, 0.5f);
            lrt.anchoredPosition = Vector2.zero;
            lrt.sizeDelta = new Vector2(FilterLabelWidth, ItemHeight);
            var tmp = label.GetComponent<TMP_Text>() ?? throw new Exception("라벨에 TMP가 없다");
            tmp.text = FilterLabel;
            tmp.fontSize = FilterLabelSize;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;

            // 스위치·구 체크박스 그래픽은 묶음 오른쪽 끝에 겹쳐 둔다(원본과 같은 관계).
            foreach (var child in new[] { "SwitchTrack", "Background" })
            {
                var c = existing.Find(child) as RectTransform;
                if (c == null) continue;
                c.anchorMin = new Vector2(1f, 0.5f);
                c.anchorMax = new Vector2(1f, 0.5f);
                c.pivot = new Vector2(1f, 0.5f);
                c.anchoredPosition = Vector2.zero;
            }

            foreach (var t in existing.GetComponentsInChildren<Toggle>(true))
            {
                var so = new SerializedObject(t);
                var calls = so.FindProperty("onValueChanged.m_PersistentCalls.m_Calls");
                if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
            }

            MarkChanged(existing);
            return existing;
        }

        /// <summary>
        /// 채팅 영역 위를 툴바만큼 + 간격만큼 비운다.
        ///
        /// ChatScroll이 툴바 바로 아래 0px에 붙어 있어 버튼 아래로 2px밖에 남지 않았다
        /// (2026-08-26 제보). 위쪽 제목줄과는 10px이 있어서 아래만 붙은 것처럼 보였다.
        /// 간격을 제목줄↔툴바와 같은 값으로 주면 버튼 기준 위아래가 10px로 맞는다.
        ///
        /// 툴바의 실제 위치·높이에서 계산한다 — 툴바가 커지거나 내려가도 따라간다.
        /// </summary>
        static void OpenGapBelowToolBar(RectTransform toolbar, RectTransform chat)
        {
            var wanted = -(ChatTopInsetFor(toolbar));
            if (Mathf.Approximately(chat.offsetMax.y, wanted)) return;   // 이미 맞다(멱등)
            chat.offsetMax = new Vector2(chat.offsetMax.x, wanted);
            MarkChanged(chat);
        }

        /// <summary>채팅 영역의 위쪽 여백(px) — 툴바 아래 끝 + 간격.</summary>
        static float ChatTopInsetFor(RectTransform toolbar)
            => -toolbar.anchoredPosition.y + toolbar.sizeDelta.y + ToolBarGap;

        /// <summary>
        /// 베이크 결과 검증 — 버튼 오른쪽 앵커/피벗/여백, 툴바 가로 스트레치, 최소 창(DraggableWindow.MinSize)에서 버튼이 툴바 안에 드는지,
        /// ChatScroll 위 여백·세로 스트레치, 툴바 자식 3개(대화만 보기·검색·전체 삭제 순서), 토글의 Toggle/ToggleSwitchVisual 참조 재매핑·
        /// 라벨 문구·영속 이벤트 없음, 검색 칸의 스트레치·간격·최소 폭·한 줄 입력·서식 해석 끔·안내 문구·영속 이벤트 없음,
        /// 최소 창 폭에서 세 항목이 겹치지 않는지. 실패 시 예외.
        /// </summary>
        static void SelfCheck(RectTransform button, RectTransform toolbar, RectTransform chat, RectTransform filter, RectTransform search)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            Must(Mathf.Approximately(button.anchorMin.x, 1f) && Mathf.Approximately(button.anchorMax.x, 1f),
                "버튼이 오른쪽 앵커가 아님 — 창을 넓히면 다시 왼쪽에 남는다");
            Must(Mathf.Approximately(button.pivot.x, 1f), "피벗이 오른쪽이 아님 — 여백 계산이 어긋난다");
            Must(Mathf.Approximately(button.anchoredPosition.x, -EdgeInset), $"오른쪽 여백이 {EdgeInset}px가 아님");
            Must(button.sizeDelta.x > 0f && button.sizeDelta.y > 0f, $"버튼 크기가 비정상: {button.sizeDelta}");
            Must(button.GetComponent<Button>() != null, "AllDeleteButton에 Button이 없다");

            // 툴바는 가로 스트레치라 폭이 창을 따라간다 — 최소 창에서도 버튼이 들어가는지 본다.
            // includeInactive: 로그창은 씬에서 꺼진 채 저장돼 있어 기본 탐색으로는 안 잡힌다.
            var window = toolbar.GetComponentInParent<DraggableWindow>(true)
                         ?? throw new Exception("LogPanel에서 DraggableWindow를 못 찾음");
            Must(Mathf.Approximately(toolbar.anchorMin.x, 0f) && Mathf.Approximately(toolbar.anchorMax.x, 1f),
                "ToolBar가 가로 스트레치가 아님 — 오른쪽 앵커가 창을 따라가지 못한다");
            var toolbarAtMin = window.MinSize.x + toolbar.sizeDelta.x;
            Must(EdgeInset + button.sizeDelta.x <= toolbarAtMin,
                $"최소 창에서 버튼이 툴바를 넘는다 (필요 {EdgeInset + button.sizeDelta.x:F0} > 툴바 {toolbarAtMin:F0})");

            // 채팅 영역이 툴바에 다시 붙지 않았는지 — 붙으면 버튼이 아래 영역과 맞닿아 보인다.
            Must(Mathf.Approximately(chat.offsetMax.y, -ChatTopInsetFor(toolbar)),
                $"ChatScroll 위쪽 여백이 {-chat.offsetMax.y:F0}px — 기대 {ChatTopInsetFor(toolbar):F0}px (툴바 아래 {ToolBarGap:F0}px 간격)");
            Must(Mathf.Approximately(chat.anchorMin.y, 0f) && Mathf.Approximately(chat.anchorMax.y, 1f),
                "ChatScroll이 세로 스트레치가 아님 — 위쪽 여백 계산이 성립하지 않는다");

            // 툴바는 왼쪽 '대화만 보기' 묶음 + 가운데 검색 칸(C12) + 오른쪽 '전체 삭제' 세 항목이다.
            Must(toolbar.childCount == 3,
                $"ToolBar 자식이 {toolbar.childCount}개 (기대 3) — 항목이 늘었으면 나란히 놓을 규칙을 정하고 이 베이커를 고쳐라");
            Must(filter.GetSiblingIndex() == 0 && search.GetSiblingIndex() == 1 && button.GetSiblingIndex() == 2,
                "툴바 순서가 대화만 보기 · 검색 · 전체 삭제가 아니다");

            Must(filter.GetComponent<Toggle>() != null, "'대화만 보기'에 Toggle이 없다");
            var visual = filter.GetComponent<ToggleSwitchVisual>();
            Must(visual != null, "'대화만 보기'에 ToggleSwitchVisual이 없다 — 스위치로 보이지 않는다");
            var vso = new SerializedObject(visual);
            foreach (var f in new[] { "_toggle", "_track", "_knob" })
            {
                var obj = vso.FindProperty(f)?.objectReferenceValue as Component;
                Must(obj != null && obj.transform.IsChildOf(filter),
                    $"ToggleSwitchVisual.{f} 참조가 묶음 밖을 가리킨다 — 복제가 재매핑되지 않았다");
            }
            var flabel = filter.Find("Label")?.GetComponent<TMP_Text>();
            Must(flabel != null && flabel.text == FilterLabel, $"'대화만 보기' 라벨 문구가 '{FilterLabel}'이 아니다");
            foreach (var t in filter.GetComponentsInChildren<Toggle>(true))
                Must(new SerializedObject(t).FindProperty("onValueChanged.m_PersistentCalls.m_Calls").arraySize == 0,
                    "'대화만 보기'에 영속 onValueChanged가 남아 있다(복제 원본의 캡처 토글 배선) — 배선은 런타임 전용");

            // 세 항목이 겹치지 않아야 한다 — 최소 창 폭에서가 최악이다.
            var filterRight = filter.anchoredPosition.x + filter.sizeDelta.x;
            var buttonLeft = toolbarAtMin - (EdgeInset + button.sizeDelta.x);
            Must(filterRight <= buttonLeft,
                $"최소 창에서 '대화만 보기'({filterRight:F0})가 '전체 삭제'({buttonLeft:F0})와 겹친다");

            // 검색 칸(C12) — 가로 스트레치, 양옆 항목과 간격, 최소 창에서도 쓸 만한 폭, 한 줄 입력·안내 문구·글자 크기 토큰·영속 이벤트 없음.
            Must(Mathf.Approximately(search.anchorMin.x, 0f) && Mathf.Approximately(search.anchorMax.x, 1f), "검색 칸이 가로 스트레치가 아님");
            var searchLeft = search.offsetMin.x;
            var searchRightAtMin = toolbarAtMin + search.offsetMax.x;
            Must(searchLeft >= filterRight + SearchGap - 0.5f, $"검색 칸({searchLeft:F0})이 '대화만 보기'({filterRight:F0})에 붙거나 겹친다");
            Must(searchRightAtMin <= buttonLeft - SearchGap + 0.5f, $"최소 창에서 검색 칸 오른쪽({searchRightAtMin:F0})이 '전체 삭제'({buttonLeft:F0})에 붙거나 겹친다");
            Must(searchRightAtMin - searchLeft >= SearchMinWidth, $"최소 창에서 검색 칸 폭 {searchRightAtMin - searchLeft:F0}px < {SearchMinWidth}px");
            Must(Mathf.Approximately(search.sizeDelta.y, ItemHeight), "검색 칸 높이가 툴바 항목 높이가 아님");
            var input = search.GetComponent<TMP_InputField>();
            Must(input != null && input.lineType == TMP_InputField.LineType.SingleLine, "검색 칸이 한 줄 입력칸이 아님");
            Must(input.textComponent != null && Mathf.Approximately(input.textComponent.fontSize, UiTheme.FontSmall), "검색 칸 글자 크기가 FontSmall이 아님");
            Must(!input.richText && !input.textComponent.richText, "검색 칸이 서식(rich text)을 해석한다 — '<b>' 같은 검색어가 글자로 보이지 않는다");
            var ph = input.placeholder as TMP_Text;
            Must(ph != null && ph.text == SearchPlaceholder && Mathf.Approximately(ph.fontSize, UiTheme.FontSmall), "검색 칸 안내 문구");
            foreach (var c in search.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                var it = new SerializedObject(c).GetIterator();
                while (it.NextVisible(true))
                    if (it.propertyType == SerializedPropertyType.Generic && it.propertyPath.EndsWith("m_PersistentCalls.m_Calls") && it.isArray)
                        Must(it.arraySize == 0, $"검색 칸에 영속 이벤트가 남아 있다: {c.GetType().Name}.{it.propertyPath} — 배선은 런타임 전용");
            }
        }

        /// <summary>"루트이름/자식/경로" 형식으로 씬 루트부터 Transform을 찾는다. 없으면 null.</summary>
        internal static Transform FindInScene(Scene scene, string path)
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

        /// <summary>프리팹 인스턴스 안의 변경은 Record를 불러야 씬에 오버라이드로 기록된다.</summary>
        internal static void MarkChanged(Component c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}
