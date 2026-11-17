// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/ContextMenu.cs
// 커서 위치에 뜨는 다크 컨텍스트 메뉴(정적 유틸). 항목 배열을 받아 TotalCanvas 아래 임시 레이어를 만들고
// 항목 실행·바깥 클릭·ESC에 통째로 지운다. 채팅 로그 우클릭(LogController)과 캐릭터 우클릭 트레이 메뉴
// (UiRuntimeBootstrap.Tray)가 Show를 부른다. 폭 계산·항목 모델·카드 위치는 Layout/ContextMenuModel(순수).
// 창 배율(C15): 카드 루트에 UiScale(WindowScaleApplier가 설정 확인 때 정한다)을 곱하고, 뒤집기·가로 클램프는 배율을 곱한 크기로 판정한다
// (ContextMenuModel.Place — 카드가 배율로 커서 위·아래 중 넓은 쪽보다 커지면 FitScale로 들어가는 만큼만). 바깥 클릭 캐처는 배율과 무관하게 화면 전체.
// EN: Cursor-anchored dark context menu. Builds a throwaway layer (fullscreen catcher + card) under
//     TotalCanvas and destroys it on item click / outside click / ESC. Called by the chat log and the
//     tray menu; width math lives in ContextMenuModel.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// 커서 위치 다크 컨텍스트 메뉴 (4차 공사 R3). 구 중앙 팝업(RightClickAlert)
    /// 대체 — TotalCanvas 하위 임시 레이어(풀스크린 투명 캐처 + 메뉴 카드)를 만들고
    /// 항목 실행/바깥 클릭/ESC에 통째로 Destroy한다. 카드 위치는 화면 경계 클램프
    /// (오버레이 캔버스 scaleFactor 1 — 스크린 픽셀 = 캔버스 로컬, 설치기 보장). 카드에는 창 배율(UiScale, C15)을 곱하고
    /// 배치는 배율을 곱한 크기로 판정한다(ContextMenuModel.Place·FitScale).
    /// 캐처가 떠 있는 동안 전 화면이 레이캐스트 타겟이라 클릭스루 판정은
    /// ClickThroughController의 EventSystem 폴백(IsPointerOverGameObject)이 커버
    /// (실코드 확인 — 등록 목록 밖 런타임 UI 커버 규약).
    /// 단순 목록(채팅 로그)과 구분선·토글 체크가 섞인 목록(트레이 항목) 양쪽을 같은 카드로 그린다.
    /// </summary>
    public static class ContextMenu
    {
        // 폭 관련 상수·계산은 ContextMenuModel(순수 로직·테스트 대상)에 있다.
        const float ItemHeight = 32f;
        const float Pad = ContextMenuModel.Pad;
        const float SeparatorHeight = 9f;
        const float LabelIndentWithCheck = ContextMenuModel.LabelIndentWithCheck;
        const float LabelIndentPlain = ContextMenuModel.LabelIndentPlain;
        /// <summary>구분선을 항목보다 좌우로 들여 넣는 총량. 선이 카드 가장자리까지 닿지 않게 한다.</summary>
        const float SeparatorInset = 16f;

        /// <summary>현재 떠 있는 임시 레이어(ContextMenuLayer). 메뉴가 없으면 null — Close()와 Closer.OnDestroy가 비운다.
        /// 정적이므로 메뉴는 앱 전체에 한 번에 하나만 뜬다.</summary>
        static GameObject s_layer;

        /// <summary>메뉴 표시 중 여부 — 호출측 재진입 가드(우클릭 중복 오픈 방지)용.</summary>
        public static bool IsOpen => s_layer != null;

        /// <summary>떠 있는 메뉴 카드(없으면 null) — 무인 촬영(-contextmenu, 캐릭터 앱 C7·C8)이 화면 사각형과 글을 남길 때 쓴다.</summary>
        public static RectTransform OpenCard => s_layer != null ? s_layer.transform.Find("Menu") as RectTransform : null;

        /// <summary>
        /// 창 배율(C15) — 다음에 여는 메뉴 카드 루트에 곱한다(1·1.25·1.5). WindowScaleApplier가 부팅·설정 확인 때 정한다. 기본 1(예전 그대로).
        /// 카드가 이 배율로 화면보다 커지면 들어가는 만큼만 키운다(ContextMenuModel.FitScale).
        /// </summary>
        public static float UiScale = 1f;

        /// <summary>기존 호출부(채팅 로그) 호환 오버로드 — 구분선·체크가 없는 단순 목록.</summary>
        public static void Show(RectTransform canvasRoot, Vector2 screenPos,
            (string label, System.Action run)[] items, TMP_FontAsset font)
        {
            ContextMenuItem[] converted = null;
            if (items != null)
            {
                converted = new ContextMenuItem[items.Length];
                for (int i = 0; i < items.Length; i++)
                    converted[i] = new ContextMenuItem(items[i].label, items[i].run);
            }
            Show(canvasRoot, screenPos, converted, font);
        }

        /// <summary>커서 위치에 메뉴 표시. run이 null인 항목은 비활성(회색) 표시.
        /// canvasRoot = TotalCanvas RectTransform(PanelManager.CanvasRect) — 임시
        /// 레이어의 부모이자 클램프 기준. 재호출 시 기존 메뉴는 먼저 닫는다.</summary>
        public static void Show(RectTransform canvasRoot, Vector2 screenPos,
            ContextMenuItem[] items, TMP_FontAsset font)
        {
            Close();
            if (canvasRoot == null || items == null || items.Length == 0)
            {
                Debug.LogWarning("[ContextMenu] 캔버스/항목 없음 — 표시 생략");
                return;
            }

            s_layer = new GameObject("ContextMenuLayer", typeof(RectTransform));
            var layerRt = (RectTransform)s_layer.transform;
            layerRt.SetParent(canvasRoot, false);
            layerRt.anchorMin = Vector2.zero;
            layerRt.anchorMax = Vector2.one;
            layerRt.offsetMin = Vector2.zero;
            layerRt.offsetMax = Vector2.zero;
            layerRt.SetAsLastSibling(); // 팝업/잠금 포함 최상단 — 임시 레이어라 무해
            s_layer.AddComponent<ContextMenuCloser>();

            // 풀스크린 투명 캐처 — 좌클릭 바깥 닫기 (우클릭/ESC는 Closer가 담당).
            // Image 알파 0이어도 raycastTarget은 유효 — 뒤 UI 오클릭을 차단(모달성).
            // 숨은 역할: 캐릭터 메뉴 재오픈 방어도 겸한다 — 실행 순서상 Closer가 먼저 돌아
            // IsOpen이 이미 false여도, 재오픈을 실제로 막는 건 이 캐처의 레이캐스트다
            // (EventSystem.IsPointerOverGameObject → 컨트롤러의 overUi 가드). 없애거나
            // raycastTarget을 끄면 "우클릭으로 안 닫히고 위치만 옮겨 다니는" 증상이 생긴다.
            var catcher = NewRect("Catcher", layerRt);
            catcher.anchorMin = Vector2.zero;
            catcher.anchorMax = Vector2.one;
            catcher.offsetMin = Vector2.zero;
            catcher.offsetMax = Vector2.zero;
            var catcherImg = catcher.gameObject.AddComponent<Image>();
            catcherImg.color = Color.clear;
            catcherImg.raycastTarget = true;
            var catcherBtn = catcher.gameObject.AddComponent<Button>();
            catcherBtn.transition = Selectable.Transition.None;
            catcherBtn.onClick.AddListener(Close);

            // 메뉴 카드 — 커서 좌상단 기준(pivot(0,1)) + 화면 경계 클램프.
            // 구분선은 항목보다 얇다 — 개수 × 고정높이로는 카드가 뜬다.
            float cardH = Pad * 2f;
            bool hasCheckColumn = false;
            for (int i = 0; i < items.Length; i++)
            {
                cardH += items[i].IsSeparator ? SeparatorHeight : ItemHeight;
                if (items[i].Checked != null) hasCheckColumn = true;
            }
            var canvasSize = canvasRoot.rect.size;
            // 위치는 폭이 확정된 뒤(항목 라벨 실측 후) 한 번에 정한다 — 아래 ContextMenuModel.Place. 세로는 커서에서 아래로 펴고, 모자라면 위로 뒤집어
            // 커서를 카드 모서리에 둔다(클램프로 밀어 올리면 커서가 메뉴 한가운데 얹혀 곧바로 누른 좌클릭이 엉뚱한 항목을 실행한다 — 트레이 항목 메뉴는 455px).

            var card = NewRect("Menu", layerRt);
            card.anchorMin = Vector2.zero;
            card.anchorMax = Vector2.zero;
            card.pivot = new Vector2(0f, 1f);
            card.sizeDelta = new Vector2(ContextMenuModel.MinCardWidth, cardH);
            card.anchoredPosition = screenPos;   // 임시 — 라벨 실측 뒤 Place로 확정

            var shadow = NewRect("Shadow", card);
            shadow.anchorMin = Vector2.zero;
            shadow.anchorMax = Vector2.one;
            shadow.offsetMin = new Vector2(-UiTheme.ShadowSize, -UiTheme.ShadowSize);
            shadow.offsetMax = new Vector2(UiTheme.ShadowSize, UiTheme.ShadowSize);
            var shadowImg = shadow.gameObject.AddComponent<Image>();
            shadowImg.sprite = UiSprites.Shadow;
            shadowImg.type = Image.Type.Sliced;
            shadowImg.color = new Color(0f, 0f, 0f, 0.5f);
            shadowImg.raycastTarget = false;

            var bg = NewRect("Bg", card);
            bg.anchorMin = Vector2.zero;
            bg.anchorMax = Vector2.one;
            bg.offsetMin = Vector2.zero;
            bg.offsetMax = Vector2.zero;
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.sprite = UiSprites.RoundedControl;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = UiTheme.Surface;
            bgImg.raycastTarget = true; // 카드 여백 클릭이 캐처(닫기)로 새지 않게

            // 누적 오프셋 — 항목과 구분선의 높이가 달라 인덱스 × 고정높이를 쓸 수 없다.
            float offsetY = Pad;
            float maxLabelW = 0f;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].IsSeparator) BuildSeparator(card, i, offsetY);
                else
                {
                    var label = BuildItem(card, i, items[i], offsetY, hasCheckColumn, font);
                    // 라벨 실측 — 폰트를 키운 뒤 고정 168px에 긴 라벨("상태등 왼쪽에 표시")이 꽉 차던 문제(2026-09-04).
                    maxLabelW = Mathf.Max(maxLabelW, label.GetPreferredValues(label.text).x);
                }
                offsetY += items[i].IsSeparator ? SeparatorHeight : ItemHeight;
            }
            float cardW = ContextMenuModel.CardWidth(maxLabelW, hasCheckColumn);   // 라벨 실측은 로컬 단위(배율 전) — 폭도 로컬
            card.sizeDelta = new Vector2(cardW, cardH);
            // 창 배율(C15) — 카드 루트에만 곱한다(캐처는 화면 전체 그대로). 배치는 배율을 곱한 크기로 판정해 화면 밖으로 나가지 않게.
            var local = new Vector2(cardW, cardH);
            float scale = ContextMenuModel.FitScale(UiScale, local, canvasSize, screenPos);   // 커서 위·아래 중 넓은 쪽에 맞춘다(K10 검토 2)
            card.localScale = new Vector3(scale, scale, 1f);
            card.anchoredPosition = ContextMenuModel.Place(screenPos, local, canvasSize, scale);
        }

        /// <summary>메뉴 닫기 — 레이어 통째 Destroy (항목 실행/캐처/ESC 공용 경로).</summary>
        public static void Close()
        {
            if (s_layer == null) return;
            Object.Destroy(s_layer);
            s_layer = null;
        }

        /// <summary>항목 한 줄을 만들고 라벨 TMP를 돌려준다(카드 폭 실측용).</summary>
        static TMP_Text BuildItem(RectTransform card, int index, ContextMenuItem item,
            float offsetY, bool hasCheckColumn, TMP_FontAsset font)
        {
            var itemRt = NewRect("Item_" + index, card);
            itemRt.anchorMin = new Vector2(0f, 1f);
            itemRt.anchorMax = new Vector2(1f, 1f);
            itemRt.pivot = new Vector2(0.5f, 1f);
            itemRt.anchoredPosition = new Vector2(0f, -offsetY);
            itemRt.sizeDelta = new Vector2(-Pad * 2f, ItemHeight);

            bool enabled = item.Run != null;
            if (enabled)
            {
                var bg = itemRt.gameObject.AddComponent<Image>();
                bg.sprite = UiSprites.RoundedControl;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white; // 평시 투명은 normalColor 틴트가 담당
                var btn = itemRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                var colors = btn.colors;
                colors.normalColor = new Color(1f, 1f, 1f, 0f);
                colors.highlightedColor = new Color(1f, 1f, 1f, 0.08f); // 호버 하이라이트
                colors.pressedColor = new Color(1f, 1f, 1f, 0.14f);
                colors.selectedColor = colors.normalColor;   // 클릭 후 Selected(기본 0.96 불투명)로 흰 상자가 남지 않게
                colors.fadeDuration = 0.08f;
                btn.colors = colors;
                // 틴트를 즉시 확정한다 — 위 대입 순서(targetGraphic → colors)는 Selectable이 CanvasRenderer 기본색(불투명 흰색)에서
                // normalColor(알파 0)로 fadeDuration 동안 페이드하게 만들어, 메뉴가 열릴 때 항목들이 흰 사각형으로 한 번
                // 번쩍인다(2026-08-22 빌드 실측). duration 0의 CrossFadeColor는 진행 중 트윈을 끊고 바로 적용한다.
                bg.CrossFadeColor(colors.normalColor, 0f, true, true);
                var run = item.Run;
                btn.onClick.AddListener(() =>
                {
                    Close();
                    run(); // Close 뒤 실행 — 델리게이트는 레이어와 독립
                });
            }

            // 토글 표시 — 켜짐은 강조색 점, 꺼짐은 흐린 빈 동그라미(점검 2026-11-17 CU-03: 꺼진 스위치에는 아무 표시가 없어 '새 대화 시작' 같은 실행 항목과
            // 똑같이 보였다). 폰트 글리프(✓·○)는 폰트에 없으면 두부가 되므로 같은 원 스프라이트로 그린다.
            if (item.Checked != null)
            {
                bool on = item.Checked == true;
                var dot = NewRect("Check", itemRt);
                dot.anchorMin = new Vector2(0f, 0.5f);
                dot.anchorMax = new Vector2(0f, 0.5f);
                dot.pivot = new Vector2(0.5f, 0.5f);
                dot.sizeDelta = new Vector2(8f, 8f);
                // 8px 점을 라벨 들여쓰기(10)와 체크 열 폭(26) 사이에 시각적으로 중앙 배치한다.
                dot.anchoredPosition = new Vector2(LabelIndentPlain + 4f, 0f);
                var dotImg = dot.gameObject.AddComponent<Image>();
                dotImg.sprite = UiSprites.Circle;
                dotImg.color = on ? UiTheme.Accent : UiTheme.TrackOff;
                dotImg.raycastTarget = false;
                if (!on)
                {
                    // 빈 동그라미 — 가운데에 카드 바탕색 원을 한 겹 얹어 테두리(2px)만 남긴다(새 그림 없이)
                    var hole = NewRect("Hole", dot);
                    hole.anchorMin = new Vector2(0.5f, 0.5f);
                    hole.anchorMax = new Vector2(0.5f, 0.5f);
                    hole.pivot = new Vector2(0.5f, 0.5f);
                    hole.sizeDelta = new Vector2(4f, 4f);
                    hole.anchoredPosition = Vector2.zero;
                    var holeImg = hole.gameObject.AddComponent<Image>();
                    holeImg.sprite = UiSprites.Circle;
                    holeImg.color = UiTheme.Surface;
                    holeImg.raycastTarget = false;
                }
            }

            var labelRt = NewRect("Label", itemRt);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            // 체크 열이 있는 메뉴는 라벨을 밀어 꺼진 토글과 켜진 토글의 글자 시작점을 맞춘다.
            labelRt.offsetMin = new Vector2(hasCheckColumn ? LabelIndentWithCheck : LabelIndentPlain, 0f);
            labelRt.offsetMax = new Vector2(-LabelIndentPlain, 0f);
            var text = labelRt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = item.Label ?? "";
            text.fontSize = UiTheme.FontSmall;
            text.color = enabled ? UiTheme.TextPrimary : UiTheme.TextSecondary;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>항목 그룹 사이의 가는 선. 클릭 대상이 아니다.</summary>
        static void BuildSeparator(RectTransform card, int index, float offsetY)
        {
            var rt = NewRect("Sep_" + index, card);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -(offsetY + SeparatorHeight * 0.5f));
            rt.sizeDelta = new Vector2(-Pad * 2f - SeparatorInset, 1f);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = UiTheme.SurfaceBorder;
            img.raycastTarget = false;
        }

        /// <summary>RectTransform만 가진 빈 오브젝트를 parent 아래에 만든다(worldPositionStays=false).</summary>
        static RectTransform NewRect(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>레이어 수명 관리 — ESC/우클릭·휠클릭 닫기 + 파괴 시 정적 참조 정리
        /// (씬 전환 등 외부 Destroy에도 IsOpen이 스테일 true로 남지 않게).</summary>
        sealed class ContextMenuCloser : MonoBehaviour
        {
            // 오픈 프레임 스탬프 — 메뉴를 연 우클릭의 GetMouseButtonDown(1)이 생성
            // 프레임의 Update에서 그대로 true라 표시 전에 닫히는 고전 패턴 방어
            // (실행 순서상 재현이 안 되더라도 방어적 유지 — 리뷰 반영).
            int _openFrame;

            /// <summary>메뉴를 연 프레임 번호를 기억한다(Update의 잔여 입력 무시용).</summary>
            void Awake() { _openFrame = Time.frameCount; }

            /// <summary>ESC·우클릭·휠클릭이면 메뉴를 닫는다. 좌클릭 바깥 닫기는 캐처 Button이 맡는다.</summary>
            void Update()
            {
                if (Time.frameCount == _openFrame) return; // 연 프레임의 잔여 입력 무시
                if (Input.GetKeyDown(KeyCode.Escape)
                    || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
                    Close();
            }

            /// <summary>레이어가 어떤 경로로든 파괴되면 정적 참조를 비워 IsOpen이 스테일 true로 남지 않게 한다.</summary>
            void OnDestroy()
            {
                if (s_layer == gameObject) s_layer = null;
            }
        }
    }
}
