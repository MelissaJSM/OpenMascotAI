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
        /// 패스에서 계산하므로 여기서는 계층·스타일만 만든다.</summary>
        public static GameObject Build(Transform parent, bool isUser, string name,
            string text, string time, Sprite profileSprite, TMP_FontAsset refFont)
        {
            var rowRt = NewRect(isUser ? "UserRow" : "AssistantRow", parent);
            var row = rowRt.gameObject.AddComponent<ChatRow>();
            row.IsUser = isUser;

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
    /// 패스가 자동 재계산한다. 상태 없음(텍스트를 매번 실측).
    /// </summary>
    public sealed class ChatRow : MonoBehaviour, ILayoutElement, ILayoutGroup
    {
        public const float ProfileSize = 32f;
        public const float ProfileGap = 8f;
        public const float NameHeight = 18f; // FontCaption 13pt 한 줄(약 17px) 수용
        public const float NameGap = 4f;
        public const float BubblePadX = 14f;
        public const float BubblePadY = 10f;
        public const float TimeGap = 6f;
        public const float MaxBubbleFraction = 0.7f;

        public bool IsUser;
        /// <summary>어시스턴트 행이 쓰는 감정 이미지 슬롯(EmotionImageSlots) — 캐릭터/슬롯 이미지 변경 시 재대입 근거(사용자 행 null).</summary>
        public string EmotionSlot;

        public RectTransform Profile;   // 어시스턴트만 (사용자 행 null)
        public RectTransform NameRt;    // 어시스턴트만
        public TMP_Text NameText;       // 어시스턴트만
        public RectTransform Bubble;
        public Image BubbleImage;
        public RectTransform TextRt;
        public TMP_Text Text;
        public RectTransform TimeRt;
        public TMP_Text TimeText;

        RectTransform _rt;
        float _preferredHeight;
        Vector2 _bubbleSize;
        Vector2 _textSize;
        Vector2 _timeSize;

        RectTransform Rt => _rt != null ? _rt : _rt = (RectTransform)transform;

        // ── ILayoutElement ──────────────────────────────────────────────────
        // 가로: 부모 VLG(forceExpandWidth)가 폭을 강제하므로 요구치 없음.
        public float minWidth => 0f;
        public float preferredWidth => 0f;
        public float flexibleWidth => 0f;
        public float minHeight => _preferredHeight;
        public float preferredHeight => _preferredHeight;
        public float flexibleHeight => 0f;
        public int layoutPriority => 1;

        public void CalculateLayoutInputHorizontal() { }

        /// <summary>세로 입력 계산 — 레이아웃 규약상 가로 패스(폭 확정) 뒤에 불린다.
        /// 여기서 버블/텍스트/시간 크기를 실측해 preferredHeight를 산출한다.</summary>
        public void CalculateLayoutInputVertical()
        {
            float w = Rt.rect.width;
            float maxBubbleW = Mathf.Max(BubblePadX * 2f + 10f, w * MaxBubbleFraction);
            float maxTextW = maxBubbleW - BubblePadX * 2f;

            Vector2 pref = Text != null
                ? Text.GetPreferredValues(Text.text ?? "", maxTextW, float.PositiveInfinity)
                : Vector2.zero;
            _textSize = new Vector2(
                Mathf.Clamp(pref.x, 10f, maxTextW),
                Mathf.Max(pref.y, 18f)); // 빈 문자열도 1행 높이 확보
            _bubbleSize = new Vector2(
                _textSize.x + BubblePadX * 2f, _textSize.y + BubblePadY * 2f);

            _timeSize = TimeText != null
                ? TimeText.GetPreferredValues(TimeText.text ?? "",
                    float.PositiveInfinity, float.PositiveInfinity)
                : Vector2.zero;

            float head = IsUser ? 0f : NameHeight + NameGap;
            _preferredHeight = Mathf.Max(
                head + _bubbleSize.y, IsUser ? 0f : ProfileSize);
        }

        // ── ILayoutGroup ────────────────────────────────────────────────────
        public void SetLayoutHorizontal() { } // 자식 배치는 세로 패스에서 일괄 (크기 실측 뒤)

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
