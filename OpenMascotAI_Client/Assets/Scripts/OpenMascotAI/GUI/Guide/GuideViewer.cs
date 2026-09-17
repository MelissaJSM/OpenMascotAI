// ──────────────────────────────────────────────────────────────────────────────
// GUI/Guide/GuideViewer.cs
// 내장 요약 가이드의 표시부 — 모달 뷰어(Show/Hide: 딤 + 카드 + 스크롤 본문, 가이드 팝업 '설명서' 버튼이 부름)와 설정창
// 가이드 탭 인라인 카드(BuildInline: GuideDocument가 원격·캐시 모두 실패했을 때의 3단 폴백). 본문 문자열 테이블은
// 짝 파일 GuideViewer.Sections.cs. 배선은 UiRuntimeBootstrap.Tabs.
// EN: Presentation half of the built-in guide summary — a modal scroll viewer (Show/Hide) and the inline card used
//     as GuideDocument's last-resort fallback. Section text lives in GuideViewer.Sections.cs.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.GUI.Guide
{
    /// <summary>
    /// 인앱 가이드 스크롤 문서 뷰어 (4차 공사 R2). 실빌드 피드백 "설명서를 누르면
    /// 웹사이트로 이동하는 게 아니라 이 화면에서 바로" 반영 — 가이드 팝업의 '설명서'
    /// 버튼이 브라우저 대신 이 뷰어를 연다. TotalCanvas 하위 임시 레이어
    /// (딤 55% + 다크 카드 660×560 중앙)를 런타임 생성하고 ✕에 통째 Destroy —
    /// ContextMenu와 동일 수명 모델(씬 무수정). 콘텐츠는 정적 문자열 테이블
    /// (현 기능 기준 한국어 신규 작성) — 섹션 헤더 Accent 14px 볼드, 본문 12px
    /// TextPrimary (TMP 리치 텍스트 단일 본문 + ScrollRect). 기존 웹 문서 URL은
    /// 하단 '웹 문서 열기' 보조 버튼으로 유지 — openWeb 델리게이트가 null이면
    /// (URL 경로 부재) 버튼 자체를 생략한다.
    /// 클릭스루는 ClickThroughController의 EventSystem 폴백(IsPointerOverGameObject)이
    /// 커버 — 등록 목록 밖 런타임 UI 규약(F4 ContextMenu와 동일 확인).
    /// </summary>
    public static partial class GuideViewer
    {
        // 2026-09-04 실측(본문이 작아 눈이 아프다) — 본문 18(FontBody)로 올리며 카드도 560×480 → 660×560.
        const float CardWidth = 660f;   // 모달 카드 폭(px)
        const float CardHeight = 560f;  // 모달 카드 높이(px)
        const float FooterHeight = 48f; // '웹 문서 열기' 버튼 밴드 (버튼 없으면 12px 패딩)

        static GameObject s_layer;   // 떠 있는 뷰어 레이어(TotalCanvas 말단) — null이면 닫힘. GuideViewerLifecycle이 외부 Destroy에도 비운다

        /// <summary>뷰어 표시 중 여부 — 호출측 재진입 가드용.</summary>
        public static bool IsOpen => s_layer != null;

        /// <summary>뷰어 표시. canvasRoot = TotalCanvas RectTransform(PanelManager.CanvasRect).
        /// font = 한글 폰트 참조(런타임 TMP 기본 폰트에는 한글이 없다 — W2 관례).
        /// openWeb = 기존 웹 문서 열기 경로(InstructionController.OnInstructionWebSite) —
        /// null이면 하단 보조 버튼 생략. 이미 떠 있으면 무시(중복 Show 가드).</summary>
        public static void Show(RectTransform canvasRoot, TMP_FontAsset font,
            System.Action openWeb)
        {
            if (s_layer != null) return; // 중복 Show 가드 — 연타 시 기존 뷰어 유지
            if (canvasRoot == null)
            {
                Debug.LogWarning("[GuideViewer] 캔버스 없음 — 표시 생략");
                return;
            }

            s_layer = new GameObject("GuideViewerLayer", typeof(RectTransform));
            var layerRt = (RectTransform)s_layer.transform;
            layerRt.SetParent(canvasRoot, false);
            layerRt.anchorMin = Vector2.zero;
            layerRt.anchorMax = Vector2.one;
            layerRt.offsetMin = Vector2.zero;
            layerRt.offsetMax = Vector2.zero;
            layerRt.SetAsLastSibling(); // 가이드 팝업 위 — 임시 레이어라 무해 (ContextMenu 관례)
            s_layer.AddComponent<GuideViewerLifecycle>();

            // 딤 55% — DarkDialog 딤과 동일 톤. raycastTarget으로 뒤 요소 클릭 차단(모달).
            // 딤 클릭 닫기는 없음 — 다이얼로그류는 ✕로만 닫는 기존 규약 유지.
            var dim = s_layer.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            dim.raycastTarget = true;

            // ── 카드 660×560 중앙 (DarkDialog 카드 규약: 그림자+RoundedWindow+타이틀바+✕)
            var card = NewRect("Card", layerRt);
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(CardWidth, CardHeight);
            card.anchoredPosition = Vector2.zero;

            var shadow = NewRect("Shadow", card);
            Stretch(shadow, UiTheme.ShadowSize);
            var shadowImg = shadow.gameObject.AddComponent<Image>();
            shadowImg.sprite = UiSprites.Shadow;
            shadowImg.type = Image.Type.Sliced;
            shadowImg.color = new Color(0f, 0f, 0f, 0.5f);
            shadowImg.raycastTarget = false;

            var bg = NewRect("Bg", card);
            Stretch(bg, 0f);
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.sprite = UiSprites.RoundedWindow;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = UiTheme.Background;
            bgImg.raycastTarget = true; // 카드 위 클릭이 딤/뒤 요소로 새지 않게

            var titleBar = NewRect("TitleBar", card);
            titleBar.anchorMin = new Vector2(0f, 1f);
            titleBar.anchorMax = Vector2.one;
            titleBar.pivot = new Vector2(0.5f, 1f);
            titleBar.offsetMin = new Vector2(0f, -UiTheme.TitleBarHeight);
            titleBar.offsetMax = Vector2.zero;
            var titleBarImg = titleBar.gameObject.AddComponent<Image>();
            titleBarImg.sprite = UiSprites.RoundedTitleBar;   // 위 코너만 라운드 — 하단 구분선과 직각으로 만난다
            titleBarImg.type = Image.Type.Sliced;
            titleBarImg.color = UiTheme.TitleBar;
            titleBarImg.raycastTarget = false;

            var titleRt = NewRect("Title", titleBar);
            Stretch(titleRt, 0f);
            titleRt.offsetMin = new Vector2(14f, 0f);
            titleRt.offsetMax = new Vector2(-46f, 0f); // ✕ 자리
            var title = titleRt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) title.font = font;
            title.text = OpenMascotAI.Localization.Loc.T("설명서");
            title.fontSize = UiTheme.FontTitle;
            title.color = UiTheme.TextPrimary;
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.raycastTarget = false;

            CreateClose(card, font);

            // ── 스크롤 본문 (타이틀바 아래 ~ 푸터 위)
            float footer = openWeb != null ? FooterHeight : 12f;
            var scrollArea = NewRect("ScrollArea", card);
            scrollArea.anchorMin = Vector2.zero;
            scrollArea.anchorMax = Vector2.one;
            scrollArea.offsetMin = new Vector2(14f, footer);
            scrollArea.offsetMax = new Vector2(-14f, -(UiTheme.TitleBarHeight + 6f));
            var scroll = scrollArea.gameObject.AddComponent<ScrollRect>();

            var viewport = NewRect("Viewport", scrollArea);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(-12f, 0f); // 스크롤바 자리
            viewport.gameObject.AddComponent<RectMask2D>();
            // 투명 레이캐스트 판 — 본문 텍스트는 raycastTarget=false라, 이 판이 없으면
            // 휠/드래그 이벤트가 카드 Bg(스크롤 밖)로 떨어져 스크롤이 안 된다.
            var viewportImg = viewport.gameObject.AddComponent<Image>();
            viewportImg.color = Color.clear;
            viewportImg.raycastTarget = true;

            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = new Vector2(2f, 0f);
            content.offsetMax = new Vector2(-8f, 0f);
            var body = content.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) body.font = font;
            body.richText = true;
            body.text = BuildBody();
            body.fontSize = UiTheme.FontBody; // 문서 본문 — 2026-09-04 실측 후 15→18
            body.color = UiTheme.TextPrimary;
            body.alignment = TextAlignmentOptions.TopLeft;
            body.lineSpacing = 6f;       // 줄 간격 — 문서 가독성 (스펙 R2)
            body.paragraphSpacing = 14f; // 문단·섹션 사이 띄움
            body.raycastTarget = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 슬림 스크롤바 (6px, 우측) — AutoHide: 본문이 짧으면 숨김
            var sbRt = NewRect("Scrollbar", scrollArea);
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = Vector2.one;
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-6f, 0f);
            sbRt.offsetMax = Vector2.zero;
            var sbBg = sbRt.gameObject.AddComponent<Image>();
            sbBg.sprite = UiSprites.RoundedControl;
            sbBg.type = Image.Type.Sliced;
            sbBg.color = new Color(1f, 1f, 1f, 0.06f);
            var handleRt = NewRect("Handle", sbRt);
            // 기본 sizeDelta(100×100)가 6px 트랙에서 106px 블록으로 넘친다 (최종 리뷰) —
            // 트랙 기준 stretch로 초기화, 이후 Scrollbar가 handleRect 축만 제어.
            Stretch(handleRt, 0f);
            var handleImg = handleRt.gameObject.AddComponent<Image>();
            handleImg.sprite = UiSprites.RoundedControl;
            handleImg.type = Image.Type.Sliced;
            handleImg.color = new Color(1f, 1f, 1f, 0.25f);
            var sb = sbRt.gameObject.AddComponent<Scrollbar>();
            sb.handleRect = handleRt;
            sb.targetGraphic = handleImg;
            sb.direction = Scrollbar.Direction.BottomToTop;

            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            // ── '웹 문서 열기' 보조 버튼 — 기존 URL 경로가 실재할 때만
            if (openWeb != null)
            {
                var webRt = NewRect("WebDocButton", card);
                webRt.anchorMin = new Vector2(1f, 0f);
                webRt.anchorMax = new Vector2(1f, 0f);
                webRt.pivot = new Vector2(1f, 0f);
                webRt.sizeDelta = new Vector2(120f, 30f);
                webRt.anchoredPosition = new Vector2(-14f, 10f);
                var webImg = webRt.gameObject.AddComponent<Image>();
                webImg.sprite = UiSprites.RoundedControl;
                webImg.type = Image.Type.Sliced;
                webImg.color = Color.white; // 실색은 틴트가 담당 (보조 버튼 = Surface 톤)
                var webBtn = webRt.gameObject.AddComponent<Button>();
                webBtn.targetGraphic = webImg;
                var colors = webBtn.colors;
                colors.normalColor = UiTheme.Surface;
                colors.highlightedColor = UiTheme.SurfaceBorder;
                colors.pressedColor = UiTheme.TrackOff;
                colors.fadeDuration = 0.08f;
                webBtn.colors = colors;
                webBtn.onClick.AddListener(() => openWeb()); // 뷰어는 열어 둔다 — 병행 열람
                var webLabelRt = NewRect("Label", webRt);
                Stretch(webLabelRt, 0f);
                var webLabel = webLabelRt.gameObject.AddComponent<TextMeshProUGUI>();
                if (font != null) webLabel.font = font;
                webLabel.text = OpenMascotAI.Localization.Loc.T("웹 문서 열기");
                webLabel.fontSize = UiTheme.FontSmall;
                webLabel.color = UiTheme.TextPrimary;
                webLabel.alignment = TextAlignmentOptions.Center;
                webLabel.raycastTarget = false;
            }
        }

        /// <summary>뷰어 닫기 — 레이어 통째 Destroy (✕/외부 공용 경로).</summary>
        public static void Hide()
        {
            if (s_layer == null) return;
            Object.Destroy(s_layer);
            s_layer = null;
        }

        /// <summary>
        /// 가이드 본문을 설정창 '가이드' 탭 안에 인라인으로 그린다 (6차).
        /// 별도 뷰어(Show)와 같은 섹션 테이블·같은 서식을 쓰되, 딤/타이틀바/✕ 없이
        /// 다른 탭과 동일한 카드 한 장으로만 구성한다. 본문은 코드 상수라 씬에 굽지 않고
        /// 매 기동 생성한다(채팅 행·컨텍스트 메뉴와 같은 성격).
        /// </summary>
        /// <returns>그린 섹션 수 — 호출부 로그용.</returns>
        public static int BuildInline(RectTransform content, TMP_FontAsset font)
        {
            if (content == null) return 0;

            var card = NewRect("Card", content);
            var cardImg = card.gameObject.AddComponent<Image>();
            cardImg.sprite = UiSprites.RoundedControl;
            cardImg.type = Image.Type.Sliced;
            cardImg.color = UiTheme.Surface;
            cardImg.raycastTarget = false;
            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 12, 12);
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
            var cardFitter = card.gameObject.AddComponent<ContentSizeFitter>();
            cardFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var bodyRt = NewRect("Body", card);
            var body = bodyRt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) body.font = font;
            body.richText = true;
            body.text = BuildBody();
            body.fontSize = UiTheme.FontBody; // 문서 본문 — 2026-09-04 실측 후 15→18
            body.color = UiTheme.TextPrimary;
            body.alignment = TextAlignmentOptions.TopLeft;
            body.lineSpacing = 6f;
            body.paragraphSpacing = 14f;
            body.raycastTarget = false;

            return Sections.Length;
        }

        /// <summary>섹션 테이블 → TMP 리치 텍스트 단일 본문.
        /// 헤더 = Accent 14px 볼드, 본문 = 컴포넌트 기본(12px TextPrimary).</summary>
        static string BuildBody()
        {
            var accent = ColorUtility.ToHtmlStringRGB(UiTheme.Accent);
            var sbText = new System.Text.StringBuilder();
            for (int i = 0; i < Sections.Length; i++)
            {
                if (i > 0) sbText.Append('\n');
                sbText.Append("<b><size=14><color=#").Append(accent).Append('>')
                      .Append(Sections[i].header).Append("</color></size></b>\n")
                      .Append(Sections[i].body).Append('\n');
            }
            return sbText.ToString();
        }

        /// <summary>✕ 닫기 — DarkDialog.CreateClose와 동일 비주얼 규약
        /// (평시 투명 틴트, 호버 Danger, 프레스 Danger×0.8). 닫기 경로만 Hide로 교체.</summary>
        static void CreateClose(RectTransform card, TMP_FontAsset font)
        {
            var closeRt = NewRect("Close", card);
            closeRt.anchorMin = Vector2.one;
            closeRt.anchorMax = Vector2.one;
            closeRt.pivot = Vector2.one;
            closeRt.sizeDelta = new Vector2(36f, 28f);
            closeRt.anchoredPosition = new Vector2(-6f, -6f);
            var closeImg = closeRt.gameObject.AddComponent<Image>();
            closeImg.sprite = UiSprites.RoundedControl;
            closeImg.type = Image.Type.Sliced;
            closeImg.color = Color.white;
            var btn = closeRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = closeImg;
            var colors = btn.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            var danger = UiTheme.Danger;
            colors.highlightedColor = new Color(danger.r, danger.g, danger.b, 0.85f);
            colors.pressedColor = new Color(
                danger.r * 0.8f, danger.g * 0.8f, danger.b * 0.8f, 0.95f);
            colors.selectedColor = colors.normalColor;   // 클릭 후 Selected(기본 0.96 불투명)로 흰 상자가 남지 않게
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            closeImg.CrossFadeColor(colors.normalColor, 0f, true, true); // 흰색→투명 페이드 번쩍임 방지(ContextMenu.BuildItem과 동일 원인)
            btn.onClick.AddListener(Hide);

            var xRt = NewRect("X", closeRt);
            Stretch(xRt, 0f);
            var x = xRt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) x.font = font;
            x.text = font != null && font.HasCharacter('✕') ? "✕" : "X";
            x.fontSize = UiTheme.FontSmall;
            x.color = UiTheme.TextPrimary;
            x.alignment = TextAlignmentOptions.Center;
            x.raycastTarget = false;
        }

        /// <summary>RectTransform만 가진 빈 GameObject를 parent 아래에 만든다.</summary>
        static RectTransform NewRect(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>부모 전체에 늘려 붙이되 expand(px)만큼 사방으로 더 키운다(그림자용).</summary>
        static void Stretch(RectTransform rt, float expand)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-expand, -expand);
            rt.offsetMax = new Vector2(expand, expand);
        }

        /// <summary>레이어 수명 관리 — 외부 Destroy(씬 전환 등)에도 정적 참조가
        /// 스테일 true로 남지 않게 (ContextMenuCloser와 동일 규약).</summary>
        sealed class GuideViewerLifecycle : MonoBehaviour
        {
            /// <summary>자기 레이어가 파괴되면 정적 참조를 비운다(Hide 경로·외부 Destroy 공용).</summary>
            void OnDestroy()
            {
                if (s_layer == gameObject) s_layer = null;
            }
        }
    }
}
