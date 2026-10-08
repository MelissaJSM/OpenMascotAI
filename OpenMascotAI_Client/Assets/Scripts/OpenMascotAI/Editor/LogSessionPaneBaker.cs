// ──────────────────────────────────────────────────────────────────────────────
// Editor/LogSessionPaneBaker.cs
// MainScene 로그창(LogPanel)에 대화 세션 패널(스펙 2026-10-08 chat-sessions §6-1)을 굽는 에디터 베이커 — 왼쪽에 SessionPane(폭 176, 세로 스트레치:
// 위는 툴바 항목 띠 위·아래는 채팅 영역 아래)을 만들고 그 안에 NewButton("+ 새 대화", ToolBar/AllDeleteButton 복제)·SessionScroll(ChatScroll 복제, 행 없음,
// 행 간격 4)·Divider(1px)를 두며, ToolBar·ChatScroll의 왼쪽을 패널 오른쪽 + 간격으로 민다. 정렬 규칙: 버튼 띠는 툴바 항목과, 목록 위는 채팅 영역 위와
// 같은 높이. 창 최소 폭(DraggableWindow·WindowResizeGrip의 MinSize.x, 둘 다)은 560 + 196 = 756 고정(툴바가 밀린 196px만큼 넓혀
// LogToolbarBaker.Verify의 최소 폭 계산이 패널을 넣기 전과 같다). 새 대화 라벨은 TextPrimary(복제 원본의 Danger 빨강을 덮는다). 배선은 런타임(WireLogWindow →
// LogController.BindSessionPane). 실행: 메뉴 Tools/OpenMascotAI/Bake Log Session Pane 또는 -executeMethod OpenMascotAI.EditorTools.LogSessionPaneBaker.Bake
// (저장)·Verify(저장 없이 검사). 멱등. 베이크 뒤 LogToolbarBaker.Verify도 돌려 두 베이커가 서로를 깨지 않았는지 본다.
// EN: Editor baker for the log window's session pane: left pane with the "+ New chat" button (cloned delete-all button, aligned with
//     the toolbar items), the session scroll (cloned chat scroll, no rows, row spacing 4, top aligned with the chat area) and a divider;
//     shifts the toolbar/chat area right and pins the window minimum width to 756 (560 + the 196 px shift). Idempotent; wired at
//     runtime by WireLogWindow.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.GUI.Log;
using OpenMascotAI.GUI.Window;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OpenMascotAI.EditorTools
{
    /// <summary>로그창 대화 세션 패널 베이크(멱등) + 저장 없는 검증.</summary>
    public static class LogSessionPaneBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string PanelPath = "GUI/TotalCanvas/LogPanel";
        /// <summary>패널 폭(px).</summary>
        public const float PaneWidth = 176f;
        /// <summary>패널과 툴바·채팅 영역 사이 간격(px).</summary>
        public const float PaneGap = 8f;
        /// <summary>패널 왼쪽 여백(px) — 툴바 안 항목 여백과 같은 값.</summary>
        const float EdgeInset = LogToolbarBaker.EdgeInset;
        /// <summary>새 대화 버튼 높이(px) — 툴바 항목 높이와 같다.</summary>
        const float ItemHeight = LogToolbarBaker.ItemHeight;
        /// <summary>목록 행 간격(px) — 복제 원본(ChatScroll)의 14는 44px 세션 행에 너무 성기다. 패딩은 원본 그대로.</summary>
        const float RowSpacing = 4f;
        /// <summary>새 대화 버튼 라벨(씬에 구워져 번역 키가 된다 — Editor 폴더라 스캐너는 씬에서 모은다).</summary>
        public const string NewButtonLabel = "+ 새 대화";   // loc-key
        /// <summary>구분선 오브젝트 이름.</summary>
        public const string DividerName = "Divider";
        /// <summary>로그 창 최소 폭(px) — DraggableWindow·WindowResizeGrip의 MinSize.x(둘 다). 툴바가 밀린 만큼 넓혀 LogToolbarBaker.Verify의 최소 폭 계산이 전과 같다.</summary>
        public const float MinWindowWidth = 560f + 196f;   // 패널을 넣기 전 560 + 툴바가 밀린 폭(원래 왼쪽 0 → 196). 2026-10-08 첫 베이크 실측
        /// <summary>툴바·채팅 영역의 새 왼쪽 오프셋(px).</summary>
        static float ShiftedLeft => EdgeInset + PaneWidth + PaneGap;

        /// <summary>진입점 — 패널·버튼·스크롤·구분선 → 툴바/채팅 영역 이동 → 창 최소 폭(MinWindowWidth) → SelfCheck 통과 시 씬 저장.</summary>
        [MenuItem("Tools/OpenMascotAI/Bake Log Session Pane")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = LogToolbarBaker.FindInScene(scene, PanelPath) as RectTransform ?? throw new Exception(PanelPath + " 없음");
            var toolbar = panel.Find("ToolBar") as RectTransform ?? throw new Exception("LogPanel/ToolBar 없음");
            var chat = panel.Find("ChatScroll") as RectTransform ?? throw new Exception("LogPanel/ChatScroll 없음");
            var deleteButton = toolbar.Find("AllDeleteButton") as RectTransform ?? throw new Exception("ToolBar/AllDeleteButton 없음(복제 원본)");
            if (panel.GetComponent<LayoutGroup>() != null) throw new Exception("LogPanel에 LayoutGroup이 있다 — 앵커 배치 전제가 깨진다");

            var pane = EnsurePane(panel, toolbar, chat);
            var newButton = EnsureNewButton(pane, deleteButton);
            var scroll = EnsureSessionScroll(pane, chat);
            EnsureDivider(pane);
            ShiftRight(toolbar, chat);
            WidenMinSize(panel);

            SelfCheck(panel, pane, toolbar, chat, newButton, scroll);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log($"[LogSessionPaneBaker] OK — 패널 {PaneWidth}px, 툴바/채팅 왼쪽 {ShiftedLeft}px, 창 최소 폭 {MinWindowWidth:F0}px");
        }

        /// <summary>검증만(씬 저장 없음).</summary>
        [MenuItem("Tools/OpenMascotAI/Verify Log Session Pane")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = LogToolbarBaker.FindInScene(scene, PanelPath) as RectTransform ?? throw new Exception(PanelPath + " 없음");
            var toolbar = panel.Find("ToolBar") as RectTransform ?? throw new Exception("LogPanel/ToolBar 없음");
            var chat = panel.Find("ChatScroll") as RectTransform ?? throw new Exception("LogPanel/ChatScroll 없음");
            var pane = panel.Find(LogController.SessionPaneName) as RectTransform ?? throw new Exception("LogPanel/" + LogController.SessionPaneName + " 없음");
            var newButton = pane.Find(LogController.SessionNewButtonName) as RectTransform ?? throw new Exception(LogController.SessionNewButtonName + " 없음");
            var scroll = pane.Find(LogController.SessionScrollName) as RectTransform ?? throw new Exception(LogController.SessionScrollName + " 없음");
            SelfCheck(panel, pane, toolbar, chat, newButton, scroll);
            Debug.Log("[LogSessionPaneBaker] VERIFY OK");
        }

        /// <summary>패널 루트(CanvasGroup 포함) — 왼쪽 앵커·세로 스트레치, 왼쪽 여백 EdgeInset, 폭 PaneWidth, 위는 툴바 항목 띠 위·아래는 채팅 영역 아래.
        /// 툴바 위 = 채팅 영역 위 여백 − 툴바 높이 − 툴바 아래 간격(LogToolbarBaker가 검증하는 관계라 피벗·앵커 가정이 필요 없다). 툴바 항목(ItemHeight)은
        /// 툴바 안 세로 가운데라 항목 띠 위 = 툴바 위 − (툴바 높이 − ItemHeight)/2 — 패널 위를 여기에 두면 "+ 새 대화"가 툴바 항목과 같은 높이에 놓인다.</summary>
        static RectTransform EnsurePane(RectTransform panel, RectTransform toolbar, RectTransform chat)
        {
            var pane = panel.Find(LogController.SessionPaneName) as RectTransform;
            if (pane == null)
            {
                var go = new GameObject(LogController.SessionPaneName, typeof(RectTransform), typeof(CanvasGroup));
                pane = (RectTransform)go.transform;
                pane.SetParent(panel, false);
            }
            if (pane.GetComponent<CanvasGroup>() == null) pane.gameObject.AddComponent<CanvasGroup>();
            // 채팅 영역 바로 앞. 이미 앞에 있으면 제자리 — SetSiblingIndex(채팅 번호)를 그대로 쓰면 앞에 있던 패널이 채팅 영역 뒤로 가서
            // 재실행마다 순서가 뒤집힌다(멱등 깨짐).
            int chatIndex = chat.GetSiblingIndex();
            pane.SetSiblingIndex(pane.GetSiblingIndex() < chatIndex ? chatIndex - 1 : chatIndex);
            pane.anchorMin = new Vector2(0f, 0f);
            pane.anchorMax = new Vector2(0f, 1f);
            pane.pivot = new Vector2(0f, 1f);
            float top = chat.offsetMax.y + toolbar.sizeDelta.y + LogToolbarBaker.ToolBarGap;   // 음수(위 여백) — 툴바 위
            top -= (toolbar.sizeDelta.y - ItemHeight) * 0.5f;   // 툴바 항목 띠 위(32px 툴바 안 28px 항목이 가운데 → 2px 아래)
            pane.offsetMin = new Vector2(EdgeInset, chat.offsetMin.y);
            pane.offsetMax = new Vector2(EdgeInset + PaneWidth, top);
            LogToolbarBaker.MarkChanged(pane);
            return pane;
        }

        /// <summary>"+ 새 대화" — AllDeleteButton을 복제·언팩(외관 공유), 패널 위(= 툴바 항목 띠 위)에 가로 스트레치·높이 ItemHeight라 툴바 항목과 같은 띠에
        /// 놓인다. 라벨 교체(색은 TextPrimary — 복제 원본 라벨의 Danger 빨강은 파괴적 동작 전용), 영속 이벤트 제거.</summary>
        static RectTransform EnsureNewButton(RectTransform pane, RectTransform deleteButton)
        {
            var btn = pane.Find(LogController.SessionNewButtonName) as RectTransform;
            if (btn == null)
            {
                var go = UnityEngine.Object.Instantiate(deleteButton.gameObject, pane);
                go.name = LogController.SessionNewButtonName;
                if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                btn = (RectTransform)go.transform;
            }
            btn.SetAsFirstSibling();
            btn.anchorMin = new Vector2(0f, 1f);
            btn.anchorMax = new Vector2(1f, 1f);
            btn.pivot = new Vector2(0.5f, 1f);
            btn.offsetMin = new Vector2(0f, -ItemHeight);
            btn.offsetMax = new Vector2(0f, 0f);
            LogToolbarBaker.MarkChanged(btn);
            var label = btn.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception("NewButton 라벨 TMP 없음");
            label.text = NewButtonLabel;
            label.fontSize = UiTheme.FontSmall;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.alignment = TextAlignmentOptions.Center;
            label.color = UiTheme.TextPrimary;   // 툴바 '대화만 보기' 라벨과 같은 색 — 복제 원본('전체 삭제')의 Danger 빨강을 덮는다
            LogToolbarBaker.MarkChanged(label);
            LogToolbarBaker.ClearAllPersistentCalls(btn);   // 원본의 AlertDisplay 호출이 딸려 오면 누를 때마다 전체 삭제 카드가 뜬다
            return btn;
        }

        /// <summary>목록 스크롤 — ChatScroll을 복제·언팩(ScrollRect·Viewport·Content VLG 구조 공유), 위는 채팅 영역 위와 같은 높이(패널 위 기준 음수 오프셋)부터
        /// 바닥까지, 세로만, 자식 행 없음, 행 간격 RowSpacing(패딩은 원본 그대로), 복제본 밖(원본)을 가리키는 스크롤바 참조는 끊는다, 영속 이벤트 제거.</summary>
        static RectTransform EnsureSessionScroll(RectTransform pane, RectTransform chat)
        {
            var scroll = pane.Find(LogController.SessionScrollName) as RectTransform;
            if (scroll == null)
            {
                var go = UnityEngine.Object.Instantiate(chat.gameObject, pane);
                go.name = LogController.SessionScrollName;
                if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                scroll = (RectTransform)go.transform;
            }
            scroll.SetSiblingIndex(1);
            scroll.anchorMin = Vector2.zero;
            scroll.anchorMax = Vector2.one;
            scroll.pivot = new Vector2(0.5f, 0.5f);
            scroll.offsetMin = Vector2.zero;
            scroll.offsetMax = new Vector2(0f, chat.offsetMax.y - pane.offsetMax.y);   // 목록 위 = 채팅 영역 위(둘 다 패널 위 앵커라 차이가 패널 기준 오프셋)
            LogToolbarBaker.MarkChanged(scroll);
            var sr = scroll.GetComponent<ScrollRect>() ?? throw new Exception("SessionScroll에 ScrollRect 없음");
            sr.horizontal = false;
            sr.vertical = true;
            if (sr.horizontalScrollbar != null && !sr.horizontalScrollbar.transform.IsChildOf(scroll)) sr.horizontalScrollbar = null;
            if (sr.verticalScrollbar != null && !sr.verticalScrollbar.transform.IsChildOf(scroll)) sr.verticalScrollbar = null;
            LogToolbarBaker.MarkChanged(sr);
            var content = sr.content ?? throw new Exception("SessionScroll ScrollRect.content 없음");
            if (!content.IsChildOf(scroll)) throw new Exception("SessionScroll content가 복제본 밖(원본 ChatScroll)을 가리킨다");
            for (int i = content.childCount - 1; i >= 0; i--)   // 행은 런타임 전용 — 복제에 딸려 온 자식이 있으면 지운다
                UnityEngine.Object.DestroyImmediate(content.GetChild(i).gameObject);
            var vlg = content.GetComponent<VerticalLayoutGroup>() ?? throw new Exception("SessionScroll Content에 VerticalLayoutGroup 없음");
            vlg.spacing = RowSpacing;
            LogToolbarBaker.MarkChanged(vlg);
            LogToolbarBaker.ClearAllPersistentCalls(scroll);
            return scroll;
        }

        /// <summary>패널과 툴바·채팅 영역 사이 간격 한가운데의 1px 세로선(SurfaceBorder, 클릭 투과).</summary>
        static void EnsureDivider(RectTransform pane)
        {
            var div = pane.Find(DividerName) as RectTransform;
            if (div == null)
            {
                var go = new GameObject(DividerName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                div = (RectTransform)go.transform;
                div.SetParent(pane, false);
            }
            div.SetSiblingIndex(2);
            div.anchorMin = new Vector2(1f, 0f);
            div.anchorMax = new Vector2(1f, 1f);
            div.pivot = new Vector2(0.5f, 0.5f);
            div.offsetMin = new Vector2(PaneGap * 0.5f - 0.5f, 0f);
            div.offsetMax = new Vector2(PaneGap * 0.5f + 0.5f, 0f);
            LogToolbarBaker.MarkChanged(div);
            var img = div.GetComponent<Image>();
            img.sprite = null;
            img.color = UiTheme.SurfaceBorder;
            img.raycastTarget = false;
            LogToolbarBaker.MarkChanged(img);
        }

        /// <summary>툴바·채팅 영역의 왼쪽을 패널 오른쪽 + 간격으로(멱등 — 절대값).</summary>
        static void ShiftRight(RectTransform toolbar, RectTransform chat)
        {
            if (!Mathf.Approximately(toolbar.offsetMin.x, ShiftedLeft))
            {
                toolbar.offsetMin = new Vector2(ShiftedLeft, toolbar.offsetMin.y);
                LogToolbarBaker.MarkChanged(toolbar);
            }
            if (!Mathf.Approximately(chat.offsetMin.x, ShiftedLeft))
            {
                chat.offsetMin = new Vector2(ShiftedLeft, chat.offsetMin.y);
                LogToolbarBaker.MarkChanged(chat);
            }
        }

        /// <summary>창 최소 폭을 MinWindowWidth(756)로 맞춘다(멱등 — 절대값) — DraggableWindow와 ResizeGrip 둘 다(씬에 각각 직렬화돼 있다). 높이는 그대로.</summary>
        static void WidenMinSize(RectTransform panel)
        {
            var window = panel.GetComponent<DraggableWindow>() ?? throw new Exception("LogPanel에 DraggableWindow 없음");
            window.MinSize = new Vector2(MinWindowWidth, window.MinSize.y);
            LogToolbarBaker.MarkChanged(window);
            var grip = panel.GetComponentInChildren<WindowResizeGrip>(true);
            if (grip != null)
            {
                grip.MinSize = new Vector2(MinWindowWidth, grip.MinSize.y);
                LogToolbarBaker.MarkChanged(grip);
            }
        }

        /// <summary>
        /// 베이크 결과 검증 — 패널 앵커·여백·폭·CanvasGroup·위아래 정렬(위 = 툴바 항목 띠 위, 아래 = 채팅 영역 아래), 자식 순서(NewButton·SessionScroll·Divider),
        /// 버튼(패널 위에 붙음·라벨·라벨 색 TextPrimary·크기·Button·FontSmall), 스크롤(세로만·content가 안쪽·행 없음·행 간격·위가 채팅 영역 위와 같음),
        /// 구분선(간격 한가운데), 툴바·채팅 영역 왼쪽 = 패널 오른쪽 + 간격, 창 최소 폭 = MinWindowWidth·그립 일치, 패널 안 영속 이벤트 없음·글자 크기 토큰. 실패 시 예외.
        /// </summary>
        static void SelfCheck(RectTransform panel, RectTransform pane, RectTransform toolbar, RectTransform chat, RectTransform newButton, RectTransform scroll)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            Must(Mathf.Approximately(pane.anchorMin.x, 0f) && Mathf.Approximately(pane.anchorMax.x, 0f), "패널이 왼쪽 앵커가 아님");
            Must(Mathf.Approximately(pane.anchorMin.y, 0f) && Mathf.Approximately(pane.anchorMax.y, 1f), "패널이 세로 스트레치가 아님");
            Must(Mathf.Approximately(pane.offsetMin.x, EdgeInset), $"패널 왼쪽 여백이 {EdgeInset}px가 아님");
            Must(Mathf.Approximately(pane.offsetMax.x - pane.offsetMin.x, PaneWidth), $"패널 폭이 {PaneWidth}px가 아님");
            Must(pane.GetComponent<CanvasGroup>() != null, "패널에 CanvasGroup이 없다(요청 중 잠금)");
            Must(Mathf.Approximately(pane.offsetMin.y, chat.offsetMin.y), "패널 아래가 채팅 영역 아래와 다름");
            Must(Mathf.Approximately(pane.offsetMax.y, chat.offsetMax.y + toolbar.sizeDelta.y + LogToolbarBaker.ToolBarGap - (toolbar.sizeDelta.y - ItemHeight) * 0.5f),
                "패널 위가 툴바 항목 띠 위와 다름(새 대화 버튼이 툴바 항목과 어긋난다)");

            Must(pane.childCount == 3, $"패널 자식이 {pane.childCount}개 (기대 3: NewButton·SessionScroll·Divider)");
            Must(newButton.GetSiblingIndex() == 0 && scroll.GetSiblingIndex() == 1 && pane.Find(DividerName)?.GetSiblingIndex() == 2, "패널 자식 순서");

            Must(newButton.GetComponent<Button>() != null, "NewButton에 Button이 없다");
            Must(Mathf.Approximately(newButton.anchorMin.y, 1f) && Mathf.Approximately(newButton.anchorMax.y, 1f), "NewButton이 위 앵커가 아님");
            Must(Mathf.Approximately(newButton.anchorMin.x, 0f) && Mathf.Approximately(newButton.anchorMax.x, 1f), "NewButton이 가로 스트레치가 아님");
            Must(Mathf.Approximately(newButton.offsetMax.y - newButton.offsetMin.y, ItemHeight), $"NewButton 높이가 {ItemHeight}px가 아님");
            Must(Mathf.Approximately(newButton.offsetMax.y, 0f), "NewButton이 패널 위에 붙어 있지 않음");
            var label = newButton.GetComponentInChildren<TMP_Text>(true);
            Must(label != null && label.text == NewButtonLabel, $"NewButton 라벨이 '{NewButtonLabel}'이 아니다");
            Must(Mathf.Approximately(label.fontSize, UiTheme.FontSmall), "NewButton 라벨 글자 크기가 FontSmall이 아님");
            Must(ColorClose(label.color, UiTheme.TextPrimary), "NewButton 라벨 색이 TextPrimary가 아님(복제 원본의 Danger 빨강)");

            var sr = scroll.GetComponent<ScrollRect>();
            Must(sr != null && sr.vertical && !sr.horizontal, "SessionScroll이 세로 전용 ScrollRect가 아님");
            Must(sr.content != null && sr.content.IsChildOf(scroll), "SessionScroll content가 안쪽이 아님");
            Must(sr.content.childCount == 0, "SessionScroll Content에 구워진 자식이 있다(행은 런타임 전용)");
            Must(sr.verticalScrollbar == null || sr.verticalScrollbar.transform.IsChildOf(scroll), "SessionScroll이 바깥 스크롤바를 가리킨다");
            var vlg = sr.content.GetComponent<VerticalLayoutGroup>();
            Must(vlg != null && Mathf.Approximately(vlg.spacing, RowSpacing), $"SessionScroll Content 행 간격이 {RowSpacing}px가 아님");
            Must(Mathf.Approximately(scroll.offsetMax.y, chat.offsetMax.y - pane.offsetMax.y), "목록 위가 채팅 영역 위와 다름");
            Must(Mathf.Approximately(scroll.anchorMin.y, 0f) && Mathf.Approximately(scroll.offsetMin.y, 0f), "SessionScroll이 바닥까지 닿지 않는다");

            var div = pane.Find(DividerName)?.GetComponent<Image>();
            Must(div != null && !div.raycastTarget && ColorClose(div.color, UiTheme.SurfaceBorder), "구분선(Image·클릭 투과·SurfaceBorder)");
            Must(Mathf.Approximately(div.rectTransform.offsetMin.x, PaneGap * 0.5f - 0.5f), "구분선이 간격 한가운데가 아님");

            Must(Mathf.Approximately(toolbar.offsetMin.x, pane.offsetMax.x + PaneGap), $"툴바 왼쪽({toolbar.offsetMin.x:F0})이 패널 오른쪽 + {PaneGap}이 아님");
            Must(Mathf.Approximately(chat.offsetMin.x, pane.offsetMax.x + PaneGap), $"채팅 영역 왼쪽({chat.offsetMin.x:F0})이 패널 오른쪽 + {PaneGap}이 아님");

            var window = panel.GetComponent<DraggableWindow>() ?? throw new Exception("LogPanel에 DraggableWindow 없음");
            Must(Mathf.Approximately(window.MinSize.x, MinWindowWidth), $"창 최소 폭 {window.MinSize.x:F0}이 {MinWindowWidth:F0}이 아님");
            var grip = panel.GetComponentInChildren<WindowResizeGrip>(true);
            Must(grip == null || Mathf.Approximately(grip.MinSize.x, window.MinSize.x), "ResizeGrip.MinSize.x가 DraggableWindow.MinSize.x와 다름");

            var allowed = new System.Collections.Generic.HashSet<float> { UiTheme.FontHeading, UiTheme.FontDialog, UiTheme.FontBody, UiTheme.FontTitle, UiTheme.FontMedium, UiTheme.FontSmall };
            foreach (var t in pane.GetComponentsInChildren<TMP_Text>(true))
                Must(allowed.Contains(t.fontSize), $"글자 크기 {t.fontSize}가 UiTheme 토큰이 아님: {t.name}");
            foreach (var c in pane.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                var it = new SerializedObject(c).GetIterator();
                while (it.NextVisible(true))
                    if (it.propertyType == SerializedPropertyType.Generic && it.propertyPath.EndsWith("m_PersistentCalls.m_Calls") && it.isArray)
                        Must(it.arraySize == 0, $"패널에 영속 이벤트가 남아 있다: {c.GetType().Name}.{it.propertyPath} — 배선은 런타임 전용");
            }
        }

        /// <summary>씬 YAML 왕복(소수 자릿수)을 견디는 색 비교.</summary>
        static bool ColorClose(Color a, Color b)
            => Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f && Mathf.Abs(a.a - b.a) < 0.01f;
    }
}
