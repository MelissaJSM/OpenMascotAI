// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/DetailToggle.cs
// '▸ 자세히' 접힘 줄(스펙 2026-10-16 character-app-ui §5-1, 공통 설계 §5-4 — 오류의 원문·코드·경로는 여기에만) — 강조색 한 줄 "▸ 자세히"를 누르면
// 아래에 회색 글과 [복사]가 펼쳐진다. 글이 비면 줄째 숨는다. 펼친 글은 기본 화면 글 검사가 건너뛴다(UiTextRole.Detail).
// 판정(머리 글·복사 글·보일지)은 Layout/DetailToggleModel. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지). 빌린 글꼴에 ▸·▾가 없으면
// (앱 글꼴 Galmuri11 — 빈 네모로 나왔다) 머리 표시를 ▶·▼로 그린다.
// 만드는 법: DetailToggle.Create(부모, 글꼴 빌릴 TMP, 이름, 글자 크기) — 세로 레이아웃 안에 넣으면 제 높이를 알린다(ContentSizeFitter). 글자 크기를 주지 않으면
// UiTheme.FontSmall(설정 창), 시작 화면(1920×1080 기준 캔버스)은 크게 준다(줄 높이도 그에 맞춰 늘어난다).
// 쓰는 곳: 시작 화면 실패(Intro/IntroView — C3)·서버 연결 탭 상태 카드(GUI/SettingsUi/ServerStatusExtras — C3)·업데이트 탭 확인 실패(UpdateTabController — C4d).
// 정보 탭 '▸ 사용한 라이브러리'(GUI/SettingsUi/AboutTabView — C4d)는 링크가 든 씬 줄을 그대로 접으므로 이 부품 대신 같은 펼침 표시 규칙(DrawsSmallGlyphs ·
// DetailToggleModel.FoldHeader)만 쓴다. 다음 단계: 내 목소리 실패 코드·캐릭터 가져오기 실패 창·표정·모션 창 오류.
// EN: The "Details" fold — an accent "▸ Details" line that expands grey raw text plus a Copy button; hidden when empty; the
//     expanded text is skipped by the simple-view text check. Built at runtime via Create (optional font size for the intro canvas).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>'▸ 자세히' 접힘 줄 — 원문·코드·경로를 펼쳐 보이고 복사한다.</summary>
    public sealed class DetailToggle : MonoBehaviour
    {
        /// <summary>머리 줄 높이(px).</summary>
        const float LineHeight = 24f;

        /// <summary>펼침이 바뀌면(사용자가 눌렀을 때 포함) — 시작 화면이 자동 진행을 멈추는 데 쓴다(스펙 §8-3).</summary>
        public event Action<bool> ExpandedChanged;
        /// <summary>펼쳐 있는가.</summary>
        public bool Expanded { get; private set; }
        /// <summary>펼칠 글(원문·코드·경로).</summary>
        public string Detail { get; private set; } = "";

        TMP_Text _header, _body, _copyLabel;
        GameObject _bodyGo;
        bool _smallGlyphs = true;   // 빌린 글꼴이 ▸·▾를 그리는가 — 아니면 ▶·▼(DetailToggleModel.HeaderText)
        float _copiedAt = -1f;   // [복사]를 누른 시각(unscaledTime) — 음수면 누르지 않음

        /// <summary>
        /// parent 아래에 접힘 줄을 만든다(처음엔 접힘·글 없음이라 숨어 있다 — SetDetail로 글을 넣으면 보인다). 글꼴은 fontSource에서 빌린다(런타임 TMP 기본
        /// 글꼴에는 한글이 없다). fontSize가 0 이하면 UiTheme.FontSmall, 줄 높이는 글자 크기의 1.6배(LineHeight보다 작지 않게). parent·fontSource가 없으면 null.
        /// </summary>
        public static DetailToggle Create(Transform parent, TMP_Text fontSource, string name = "DetailToggle", float fontSize = 0f)
        {
            if (parent == null || fontSource == null) return null;
            float size = fontSize > 0f ? fontSize : UiTheme.FontSmall;
            float line = Mathf.Max(LineHeight, size * 1.6f);
            var root = NewRect(name, parent);
            var rootLayout = root.gameObject.AddComponent<VerticalLayoutGroup>();
            rootLayout.childControlWidth = true; rootLayout.childControlHeight = true;
            rootLayout.childForceExpandWidth = true; rootLayout.childForceExpandHeight = false;
            rootLayout.spacing = 2f;
            root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var toggle = root.gameObject.AddComponent<DetailToggle>();
            toggle._smallGlyphs = DrawsSmallGlyphs(fontSource.font);
            var headerBtn = NewButton("Header", root, fontSource, UiTheme.Accent, size, line, out toggle._header);
            headerBtn.onClick.AddListener(() => toggle.SetExpanded(!toggle.Expanded));

            var body = NewRect("Body", root);
            var bodyLayout = body.gameObject.AddComponent<VerticalLayoutGroup>();
            bodyLayout.childControlWidth = true; bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true; bodyLayout.childForceExpandHeight = false;
            bodyLayout.spacing = 2f;
            toggle._bodyGo = body.gameObject;
            UiTextRole.Mark(toggle._bodyGo, UiTextRole.Kind.Detail);   // 펼친 글·[복사]는 기본 화면 글 검사 밖

            var textRt = NewRect("Text", body);
            toggle._body = textRt.gameObject.AddComponent<TextMeshProUGUI>();
            Style(toggle._body, fontSource, UiTheme.TextSecondary, size);
            toggle._body.textWrappingMode = TextWrappingModes.Normal;
            toggle._body.richText = false;   // 원문의 <…>가 서식으로 바뀌지 않게

            var copyBtn = NewButton("CopyButton", body, fontSource, UiTheme.Accent, size, line, out toggle._copyLabel);
            copyBtn.onClick.AddListener(toggle.OnCopyClicked);

            toggle.Refresh();
            toggle._bodyGo.SetActive(false);
            root.gameObject.SetActive(false);   // 글이 생기면(SetDetail) 보인다
            return toggle;
        }

        /// <summary>펼칠 글을 바꾼다 — 비면 접고 줄째 숨긴다, 있으면 보인다(펼침은 그대로).</summary>
        public void SetDetail(string detail)
        {
            Detail = detail ?? "";
            if (_body != null) _body.text = Detail;
            bool has = DetailToggleModel.HasDetail(Detail);
            if (!has) SetExpanded(false);
            if (gameObject.activeSelf != has) gameObject.SetActive(has);
        }

        /// <summary>펼치거나 접는다. 바뀌었으면 ExpandedChanged.</summary>
        public void SetExpanded(bool on)
        {
            bool changed = Expanded != on;
            Expanded = on;
            if (_bodyGo != null && _bodyGo.activeSelf != on) _bodyGo.SetActive(on);
            Refresh();
            if (changed) ExpandedChanged?.Invoke(on);
        }

        /// <summary>[복사] — 펼친 글을 클립보드로, 잠깐 "복사했어요".</summary>
        void OnCopyClicked()
        {
            GUIUtility.systemCopyBuffer = Detail;
            _copiedAt = Time.unscaledTime;
            Refresh();
        }

        /// <summary>"복사했어요"가 지나면 "복사"로 되돌린다.</summary>
        void Update()
        {
            if (_copiedAt >= 0f && !DetailToggleModel.JustCopied(Time.unscaledTime, _copiedAt))
            {
                _copiedAt = -1f;
                Refresh();
            }
        }

        /// <summary>머리 글(▸/▾)과 [복사] 글을 지금 상태로.</summary>
        void Refresh()
        {
            if (_header != null) _header.text = DetailToggleModel.HeaderText(Expanded, _smallGlyphs);
            if (_copyLabel != null) _copyLabel.text = DetailToggleModel.CopyLabel(DetailToggleModel.JustCopied(Time.unscaledTime, _copiedAt));
        }

        // ── 만들기 도우미 ──
        /// <summary>RectTransform 하나 달린 빈 오브젝트(왼쪽 위 기준).</summary>
        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            return rt;
        }

        /// <summary>글자 버튼 한 줄 — 투명 판(누르는 자리) + 글자. 높이는 line(글자 크기 size).</summary>
        static Button NewButton(string name, Transform parent, TMP_Text fontSource, Color color, float size, float line, out TMP_Text label)
        {
            var rt = NewRect(name, parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = line;
            le.preferredHeight = line;
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = Color.clear;   // 누르는 자리만 — 보이지 않는다
            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = hit;
            var textRt = NewRect("Label", rt);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            label = textRt.gameObject.AddComponent<TextMeshProUGUI>();
            Style(label, fontSource, color, size);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return btn;
        }

        /// <summary>글꼴이 작은 펼침 표시(▸·▾)를 그리는가 — 아니면 ▶·▼(DetailToggleModel.HeaderText·FoldHeader의 smallGlyphs). 정보 탭 접힘 줄도 같은 규칙으로 고른다.</summary>
        public static bool DrawsSmallGlyphs(TMP_FontAsset font) => CanDraw(font, DetailToggleModel.ClosedGlyph + DetailToggleModel.OpenGlyph);

        /// <summary>글꼴(대체 글꼴 포함, 동적 글꼴이면 원본에서 더해 보고)이 glyphs의 글자를 모두 그리는가 — 글꼴을 모르면 그린다고 본다.</summary>
        static bool CanDraw(TMP_FontAsset font, string glyphs)
        {
            if (font == null) return true;
            foreach (char c in glyphs)
                if (!font.HasCharacter(c, true, true)) return false;
            return true;
        }

        /// <summary>글자 꼴 — 빌린 글꼴·글자 크기 size·클릭 통과.</summary>
        static void Style(TMP_Text t, TMP_Text fontSource, Color color, float size)
        {
            t.font = fontSource.font;
            t.fontSharedMaterial = fontSource.fontSharedMaterial;
            t.fontSize = size;
            t.color = color;
            t.raycastTarget = false;
        }
    }
}
