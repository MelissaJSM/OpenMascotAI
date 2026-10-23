// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/ChatRowBuilder.cs
// 로그창 채팅 행을 코드로 생성하는 팩토리(ChatRowBuilder)와 행 내부를 수동 배치하는 레이아웃 컴포넌트(ChatRow).
// LogController.Rows의 CreateSingleLogItem이 CreateEntry→Build(사용자 행)→Build(어시스턴트 행) 순으로 부르고,
// LogController.Live가 빈 화면·표시 상한 안내에 BuildHint를 쓴다. 먼저 말 건 턴의 사용자 칸은 BuildCaption(캡션 한 줄, C12),
// 대화 경계는 BuildWindowMarker(가운데 문구 + 양쪽 선, C12)다. 프리팹 없음 — 폰트만 LOGPanel에서 차용.
// 말풍선 행은 화면 문구(검색어 강조 서식이 붙을 수 있다)와 별도로 원문(ChatRow.RawText)을 들고 있어 우클릭 '복사'가 원문을 쓴다.
// ChatRow는 텍스트 실측을 (텍스트·폭·글자 크기·폰트) 키로 기억한다(Layout/TextMeasureCache, P27) — 행이 많을 때 강제 레이아웃마다
// 전 행을 다시 재던 O(N²) 비용을 없앤다.
// EN: Code-built chat rows for the log window: ChatRowBuilder creates the entry/user/assistant hierarchy,
//     ChatRow measures TMP text (cached per text/width/font size/font) and lays out bubble/profile/time by hand.
//     Called from LogController partials.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.GUI.Log
{
    /// <summary>
    /// 카톡풍 다크 채팅 행 코드 생성 (4차 공사 R5). 구 LogData 프리팹(밝은 스킨·
    /// 388 고정·내부 절대 배치 — 3차 W4 실측 개조 불가 판정)을 폐기하고 행을 전부
    /// 코드로 만든다. 구조:
    ///   LogEntry(LogID+VLG — 한 대화 왕복 단위, 삭제/우클릭 식별 지점)
    ///     └ UserRow(ChatRow)      : 우측 Accent 버블 + 시간(좌측 외측 하단)
    ///     └ AssistantRow(ChatRow) : 좌측 프로필 32px 원형 + 이름 + Surface 버블
    ///                               + 시간(우측 외측 하단)
    /// 폭 전략: Content VLG가 childControlWidth+forceExpand로 행 폭을 강제하고
    /// (WideWindowBuilder.BuildLog — F4에서 388 중앙정렬 폴백을 교체), 행 내부는
    /// ChatRow(ILayoutElement+ILayoutGroup)가 수동 배치 — 버블 최대 폭 70%·TMP
    /// 줄바꿈 실측 높이·시간 외측 정렬은 레이아웃 그룹 조합으로는 부정확해서
    /// 순수 계산이 안전하다. 리사이즈 시 부모 레이아웃 패스가 재계산을 보장.
    /// </summary>
    public static class ChatRowBuilder
    {
        /// <summary>같은 대화 왕복(사용자→어시스턴트) 안의 행 간격.</summary>
        const float RowGap = 6f;

        /// <summary>대화 왕복 1건의 래퍼 생성 — LogID를 여기(엔트리 루트)에 부착해
        /// 우클릭 GetComponentInParent&lt;LogID&gt; 히트와 개별 삭제 Destroy가 사용자·
        /// 어시스턴트 행을 한 단위로 다루게 한다 (구 프리팹의 루트 LogID와 등가).</summary>
        public static RectTransform CreateEntry(Transform parent, int logId)
        {
            var rt = NewRect("LogEntry", parent);
            var id = rt.gameObject.AddComponent<LogID>();
            id.LogIDNumber = logId;
            var vlg = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(0, 0, 0, 0);
            vlg.spacing = RowGap;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;  // 행 폭 = 엔트리 폭 = Content 폭
            vlg.childControlHeight = true;     // 행 높이 = ChatRow.preferredHeight
            vlg.childForceExpandHeight = false;
            return rt;
        }

        /// <summary>채팅 행 1개 생성. isUser=true면 우측 Accent 버블(이름/프로필 없음),
        /// false면 좌측 프로필+이름+Surface 버블. 폭·높이·배치는 ChatRow가 레이아웃
        /// 패스에서 계산하므로 여기서는 계층·스타일만 만든다.
        /// text는 화면 문구(검색어 강조 서식 포함 가능), rawText는 우클릭 '복사'가 쓸 원문(null이면 text — C12).</summary>
        public static GameObject Build(Transform parent, bool isUser, string name,
            string text, string time, Sprite profileSprite, TMP_FontAsset refFont, string rawText = null)
        {
            var rowRt = NewRect(isUser ? "UserRow" : "AssistantRow", parent);
            var row = rowRt.gameObject.AddComponent<ChatRow>();
            row.IsUser = isUser;
            row.RawText = rawText ?? text ?? "";

            if (!isUser)
            {
                // 프로필 32px 원형 — Circle 스프라이트 Graphic을 Mask로 써서 감정
                // 스프라이트를 원형 클립 (showMaskGraphic=true라 스프라이트 없거나
                // 여백일 때 Surface 원판이 배경 폴백으로 보인다).
                var prof = NewRect("Profile", rowRt);
                var profImg = prof.gameObject.AddComponent<Image>();
                profImg.sprite = UiSprites.Circle;
                profImg.color = UiTheme.Surface;
                profImg.raycastTarget = false;
                var mask = prof.gameObject.AddComponent<Mask>();
                mask.showMaskGraphic = true;
                if (profileSprite != null)
                {
                    var pic = NewRect("Picture", prof);
                    pic.anchorMin = Vector2.zero;
                    pic.anchorMax = Vector2.one;
                    pic.offsetMin = Vector2.zero;
                    pic.offsetMax = Vector2.zero;
                    var picImg = pic.gameObject.AddComponent<Image>();
                    picImg.sprite = profileSprite;
                    picImg.preserveAspect = true;
                    picImg.raycastTarget = false;
                }
                row.Profile = prof;

                var nameRt = NewRect("Name", rowRt);
                var nameTxt = nameRt.gameObject.AddComponent<TextMeshProUGUI>();
                if (refFont != null) nameTxt.font = refFont;
                nameTxt.text = name ?? "";
                nameTxt.fontSize = UiTheme.FontCaption;
                nameTxt.color = UiTheme.TextSecondary;
                nameTxt.alignment = TextAlignmentOptions.MidlineLeft;
                nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
                nameTxt.overflowMode = TextOverflowModes.Ellipsis;
                nameTxt.raycastTarget = false;
                row.NameRt = nameRt;
                row.NameText = nameTxt;
            }

            var bubble = NewRect("Bubble", rowRt);
            var bubbleImg = bubble.gameObject.AddComponent<Image>();
            bubbleImg.sprite = UiSprites.RoundedWindow; // 12px 코너 — 말풍선 라운드
            bubbleImg.type = Image.Type.Sliced;
            bubbleImg.color = isUser ? UiTheme.AccentPressed : UiTheme.Surface;
            bubbleImg.raycastTarget = true; // 우클릭 레이캐스트 히트 지점 (LogID는 엔트리)
            row.Bubble = bubble;
            row.BubbleImage = bubbleImg;

            var textRt = NewRect("Text", bubble);
            var tmp = textRt.gameObject.AddComponent<TextMeshProUGUI>();
            if (refFont != null) tmp.font = refFont;
            tmp.text = text ?? "";
            tmp.fontSize = UiTheme.FontMedium; // 말풍선 본문 = "읽는 텍스트"(2026-09-04 메뉴별 재조정)
            // AccentPressed(중간 보라) 위 TextPrimary(거의 흰색)는 대비 충분 — 실측
            // 판단: Accent 25% 톤보다 사용자/어시스턴트 구분이 또렷하다 (스펙 R5).
            tmp.color = UiTheme.TextPrimary;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = true;
            row.Text = tmp;
            row.TextRt = textRt;

            var timeRt = NewRect("Time", rowRt);
            var timeTmp = timeRt.gameObject.AddComponent<TextMeshProUGUI>();
            if (refFont != null) timeTmp.font = refFont;
            timeTmp.text = time ?? "";
            timeTmp.fontSize = UiTheme.FontCaption;
            timeTmp.color = UiTheme.TextSecondary;
            timeTmp.alignment = isUser
                ? TextAlignmentOptions.BottomRight : TextAlignmentOptions.BottomLeft;
            timeTmp.textWrappingMode = TextWrappingModes.NoWrap;
            timeTmp.raycastTarget = false;
            row.TimeRt = timeRt;
            row.TimeText = timeTmp;

            return rowRt.gameObject;
        }

        /// <summary>빈 화면 안내 행(서버 연결 대기·저장된 대화 없음 — 2026-09-11). 가운데 정렬 보조 텍스트 한 줄,
        /// 부모 VLG(childControlHeight)에 LayoutElement로 높이를 공급한다. LogID가 없어 우클릭·삭제 대상이 아니다.</summary>
        public static GameObject BuildHint(Transform parent, string text, TMP_FontAsset refFont)
        {
            var rt = NewRect("EmptyHint", parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 48f;
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (refFont != null) tmp.font = refFont;
            tmp.text = text ?? "";
            tmp.fontSize = UiTheme.FontSmall;
            tmp.color = UiTheme.TextSecondary;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return rt.gameObject;
        }

        /// <summary>
        /// 먼저 말 건 턴(알림 감지·화면 관찰)의 사용자 칸 — 말풍선 대신 오른쪽 정렬 캡션 한 줄("화면이나 알림을 보고 먼저 말함", C12).
        /// 예전에는 서버 마커 원문(System:BackgroundEvent)이 사용자 말풍선에 그대로 보였다. 사람 말이 아니므로 말풍선도 시각도 두지 않고,
        /// 우클릭 대상도 아니다(raycastTarget 끔 — 복사·삭제는 캐릭터 말풍선에서). 부모 엔트리 VLG에 LayoutElement로 높이를 준다.
        /// </summary>
        public static GameObject BuildCaption(Transform parent, string text, TMP_FontAsset refFont)
        {
            var rt = NewRect("BackgroundCaption", parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 20f;
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (refFont != null) tmp.font = refFont;
            tmp.text = text ?? "";
            tmp.fontSize = UiTheme.FontCaption;
            tmp.color = UiTheme.TextSecondary;
            tmp.alignment = TextAlignmentOptions.MidlineRight;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            return rt.gameObject;
        }

        /// <summary>
        /// 대화 경계선(C12) — 가운데 문구("여기부터 캐릭터가 기억하는 대화")와 그 양쪽의 1px 선. 선은 문구 폭만큼 비켜 가므로 창 폭이 바뀌어도
        /// 문구를 가로지르지 않는다(문구 폭은 만들 때 한 번 잰다 — 창 폭과 무관하다). LogID가 없어 우클릭·삭제 대상이 아니다.
        /// </summary>
        public static GameObject BuildWindowMarker(Transform parent, string text, TMP_FontAsset refFont)
        {
            var rt = NewRect("WindowMarker", parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 28f;

            var labelRt = NewRect("Label", rt);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            var tmp = labelRt.gameObject.AddComponent<TextMeshProUGUI>();
            if (refFont != null) tmp.font = refFont;
            tmp.text = text ?? "";
            tmp.fontSize = UiTheme.FontCaption;
            tmp.color = UiTheme.TextSecondary;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;

            float half = tmp.GetPreferredValues(tmp.text).x * 0.5f + 10f;   // 문구 반폭 + 선과의 간격
            MarkerLine(rt, "LineLeft", new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), 0f, -half);
            MarkerLine(rt, "LineRight", new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), half, 0f);
            return rt.gameObject;
        }

        /// <summary>경계선 한쪽 — 세로 가운데 1px, 가로는 앵커 사이에서 left/right만큼 안으로.</summary>
        static void MarkerLine(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, float left, float right)
        {
            var line = NewRect(name, parent);
            line.anchorMin = anchorMin;
            line.anchorMax = anchorMax;
            line.pivot = new Vector2(0.5f, 0.5f);
            line.offsetMin = new Vector2(left, -0.5f);
            line.offsetMax = new Vector2(right, 0.5f);
            var img = line.gameObject.AddComponent<Image>();
            img.color = UiTheme.SurfaceBorder;
            img.raycastTarget = false;
        }

        /// <summary>RectTransform만 가진 빈 GameObject를 parent 아래에 만든다(worldPositionStays=false).</summary>
        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }
    }

    /// <summary>
    /// 채팅 행 레이아웃 — 부모 VLG(childControlWidth/Height)에 preferredHeight를
    /// 공급(ILayoutElement)하고, 자기 자식(프로필/이름/버블/텍스트/시간)을 수동
    /// 배치(ILayoutGroup — SetLayoutVertical 시점엔 행 폭이 확정돼 있다). 버블 폭은
    /// 행 폭 70% 상한에서 TMP 실측(preferred)으로 수축 — 창 리사이즈 시 레이아웃
    /// 패스가 자동 재계산한다. 실측은 (텍스트·폭·글자 크기·폰트) 키로 한 건씩 기억한다(P27) —
    /// TMP GetPreferredValues는 캐시가 없어, 강제 레이아웃 1회가 전 행 × 실측이었다. 키에 폭이 있어 리사이즈는 다시 잰다.
    /// </summary>
    public sealed class ChatRow : MonoBehaviour, ILayoutElement, ILayoutGroup
    {
        /// <summary>어시스턴트 프로필 원의 지름(px).</summary>
        public const float ProfileSize = 32f;
        /// <summary>프로필과 이름/버블 사이 가로 간격(px).</summary>
        public const float ProfileGap = 8f;
        /// <summary>어시스턴트 이름 줄 높이(px).</summary>
        public const float NameHeight = 18f; // FontCaption 13pt 한 줄(약 17px) 수용
        /// <summary>이름 줄과 버블 사이 세로 간격(px).</summary>
        public const float NameGap = 4f;
        /// <summary>버블 안쪽 가로 패딩(px) — 텍스트 폭 = 버블 폭 − 2×BubblePadX.</summary>
        public const float BubblePadX = 14f;
        /// <summary>버블 안쪽 세로 패딩(px).</summary>
        public const float BubblePadY = 10f;
        /// <summary>버블과 바깥쪽 시간 텍스트 사이 간격(px).</summary>
        public const float TimeGap = 6f;
        /// <summary>버블 최대 폭 = 행 폭 × 이 비율(카톡풍 70%) — 단, 버블 옆 시간 글이 행 안에 들어갈 자리는 남긴다(Layout/ChatBubbleWidth, 캐릭터 앱 C11).</summary>
        public const float MaxBubbleFraction = 0.7f;

        /// <summary>true면 사용자 행(우측 정렬·프로필/이름 없음), false면 어시스턴트 행. Build가 설정.</summary>
        public bool IsUser;
        /// <summary>말풍선 원문 — 화면 문구(Text.text)에는 검색어 강조 서식이 붙을 수 있어 우클릭 '복사'는 이것을 쓴다(C12).</summary>
        public string RawText;
        /// <summary>어시스턴트 행이 쓰는 감정 이미지 슬롯(EmotionImageSlots) — 캐릭터/슬롯 이미지 변경 시 재대입 근거(사용자 행 null).</summary>
        public string EmotionSlot;

        /// <summary>프로필 원(Mask 루트). 자식 "Picture"에 실제 감정 스프라이트 — RefreshProfiles가 교체한다.</summary>
        public RectTransform Profile;   // 어시스턴트만 (사용자 행 null)
        /// <summary>이름 텍스트의 RectTransform.</summary>
        public RectTransform NameRt;    // 어시스턴트만
        /// <summary>이름 텍스트(FontCaption·TextSecondary).</summary>
        public TMP_Text NameText;       // 어시스턴트만
        /// <summary>말풍선 루트 — 우클릭 레이캐스트 히트 지점(raycastTarget=true).</summary>
        public RectTransform Bubble;
        /// <summary>말풍선 배경 Image(사용자 AccentPressed / 어시스턴트 Surface).</summary>
        public Image BubbleImage;
        /// <summary>본문 텍스트의 RectTransform(버블 안쪽 패딩만큼 들여 배치).</summary>
        public RectTransform TextRt;
        /// <summary>본문 텍스트 — CalculateLayoutInputVertical이 GetPreferredValues로 실측한다.</summary>
        public TMP_Text Text;
        /// <summary>시간 텍스트의 RectTransform(버블 바깥쪽 하단).</summary>
        public RectTransform TimeRt;
        /// <summary>시간 텍스트(FontCaption).</summary>
        public TMP_Text TimeText;

        RectTransform _rt;
        float _preferredHeight;   // 세로 패스에서 산출한 행 높이 — ILayoutElement가 부모 VLG에 공급
        Vector2 _bubbleSize;
        Vector2 _textSize;
        Vector2 _timeSize;
        // 본문·시간 실측 캐시(P27) — 같은 텍스트·폭·글자 크기·폰트면 TMP 실측을 건너뛴다.
        readonly TextMeasureCache _textMeasure = new TextMeasureCache();
        readonly TextMeasureCache _timeMeasure = new TextMeasureCache();

        /// <summary>자기 RectTransform(지연 캐시).</summary>
        RectTransform Rt => _rt != null ? _rt : _rt = (RectTransform)transform;

        // ── ILayoutElement ──────────────────────────────────────────────────
        // 가로: 부모 VLG(forceExpandWidth)가 폭을 강제하므로 요구치 없음.
        /// <summary>가로 최소 폭 — 요구 없음(0).</summary>
        public float minWidth => 0f;
        /// <summary>가로 선호 폭 — 요구 없음(0).</summary>
        public float preferredWidth => 0f;
        /// <summary>가로 유연 폭 — 요구 없음(0).</summary>
        public float flexibleWidth => 0f;
        /// <summary>세로 최소 높이 = 실측 행 높이.</summary>
        public float minHeight => _preferredHeight;
        /// <summary>세로 선호 높이 = 실측 행 높이(부모 VLG childControlHeight가 쓴다).</summary>
        public float preferredHeight => _preferredHeight;
        /// <summary>세로 유연 높이 — 없음(0).</summary>
        public float flexibleHeight => 0f;
        /// <summary>레이아웃 우선순위 1 — 같은 오브젝트의 다른 ILayoutElement(없음)보다 앞선다.</summary>
        public int layoutPriority => 1;

        /// <summary>가로 입력 계산 — 할 일 없음(폭은 부모가 강제).</summary>
        public void CalculateLayoutInputHorizontal() { }

        /// <summary>세로 입력 계산 — 레이아웃 규약상 가로 패스(폭 확정) 뒤에 불린다.
        /// 여기서 버블/텍스트/시간 크기를 실측해 preferredHeight를 산출한다.</summary>
        public void CalculateLayoutInputVertical()
        {
            float w = Rt.rect.width;
            // 시간 글을 먼저 재고, 버블 최대 폭에서 그 자리를 남긴다(캐릭터 앱 C11 — 70%까지 넓어진 어시스턴트 버블 옆 시간이 행 밖으로 잘렸다)
            _timeSize = Measure(TimeText, float.PositiveInfinity, _timeMeasure);
            float lead = IsUser ? 0f : ProfileSize + ProfileGap;
            float maxBubbleW = ChatBubbleWidth.Max(w, lead, TimeGap, _timeSize.x, MaxBubbleFraction, BubblePadX * 2f + 10f);
            float maxTextW = maxBubbleW - BubblePadX * 2f;

            Vector2 pref = Measure(Text, maxTextW, _textMeasure);
            _textSize = new Vector2(
                Mathf.Clamp(pref.x, 10f, maxTextW),
                Mathf.Max(pref.y, 18f)); // 빈 문자열도 1행 높이 확보
            _bubbleSize = new Vector2(
                _textSize.x + BubblePadX * 2f, _textSize.y + BubblePadY * 2f);

            float head = IsUser ? 0f : NameHeight + NameGap;
            _preferredHeight = Mathf.Max(
                head + _bubbleSize.y, IsUser ? 0f : ProfileSize);
        }

        /// <summary>
        /// TMP 선호 크기(폭 maxWidth 안에서 줄바꿈, 높이 무제한) — (텍스트·폭·글자 크기·폰트 에셋) 키가 같으면 cache의 값을 쓴다(P27).
        /// 텍스트가 없으면 0. 같은 행은 레이아웃 패스마다 같은 키로 불리므로, 행을 추가할 때의 강제 레이아웃이 기존 행을 다시 재지 않는다.
        /// </summary>
        static Vector2 Measure(TMP_Text text, float maxWidth, TextMeasureCache cache)
        {
            if (text == null) return Vector2.zero;
            string s = text.text ?? "";
            if (cache.TryGet(s, maxWidth, text.fontSize, text.font, out var size)) return size;
            size = text.GetPreferredValues(s, maxWidth, float.PositiveInfinity);
            cache.Store(s, maxWidth, text.fontSize, text.font, size);
            return size;
        }

        // ── ILayoutGroup ────────────────────────────────────────────────────
        /// <summary>가로 배치 — 할 일 없음(SetLayoutVertical에서 일괄 배치).</summary>
        public void SetLayoutHorizontal() { } // 자식 배치는 세로 패스에서 일괄 (크기 실측 뒤)

        /// <summary>자식 배치 — CalculateLayoutInputVertical이 잰 크기로 프로필/이름/버블/텍스트/시간을 좌상단 기준 절대 배치한다.
        /// 사용자 행은 버블 우변을 행 우변에 붙이고, 어시스턴트 행은 프로필 옆에 이름→버블을 쌓는다.</summary>
        public void SetLayoutVertical()
        {
            float w = Rt.rect.width;
            if (IsUser)
            {
                // 우측 정렬: 버블 우변 = 행 우변, 시간은 버블 좌측 외측 하단.
                float bubbleX = w - _bubbleSize.x;
                Place(Bubble, bubbleX, 0f, _bubbleSize);
                Place(TextRt, BubblePadX, BubblePadY, _textSize);
                Place(TimeRt, bubbleX - TimeGap - _timeSize.x,
                    _bubbleSize.y - _timeSize.y, _timeSize);
            }
            else
            {
                // 좌측 정렬: 프로필 → (이름 / 버블), 시간은 버블 우측 외측 하단.
                float left = ProfileSize + ProfileGap;
                float bubbleTop = NameHeight + NameGap;
                Place(Profile, 0f, 0f, new Vector2(ProfileSize, ProfileSize));
                Place(NameRt, left + 2f, 0f,
                    new Vector2(Mathf.Max(0f, w - left - 2f), NameHeight));
                Place(Bubble, left, bubbleTop, _bubbleSize);
                Place(TextRt, BubblePadX, BubblePadY, _textSize);
                Place(TimeRt, left + _bubbleSize.x + TimeGap,
                    bubbleTop + _bubbleSize.y - _timeSize.y, _timeSize);
            }
        }

        /// <summary>좌상단 기준 수동 배치 (앵커/피벗 (0,1) 통일).</summary>
        static void Place(RectTransform rt, float x, float yTop, Vector2 size)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -yTop);
            rt.sizeDelta = size;
        }
    }
}
