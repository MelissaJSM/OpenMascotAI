// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/SessionRowBuilder.cs
// 로그 창 왼쪽 대화 목록의 행(스펙 2026-10-08 chat-sessions §6-2)을 코드로 만드는 팩토리 — ChatRowBuilder와 같은 방식(프리팹 없음, 폰트만 차용).
// 행 루트 = SessionRowId(세션 id·참조) + 투명 Image(레이캐스트) + Button(클릭 = 전환) + LayoutElement(높이 44). 제목(FontSmall·TextPrimary·한 줄 말줄임)
// 과 보조 줄(FontCaption·TextSecondary, "시각 · 건수"). 현재 세션은 바탕 AccentPressed, 나머지는 투명(호버 틴트만).
// 이름 바꾸기(BeginRename)는 툴바 검색 칸(TMP_InputField)을 런타임에 복제해 제목 자리에 올린다 — 처음부터 만드는 TMP 입력칸은 구조가 깨지기 쉽다.
// LogController.Sessions가 부른다. 우클릭 레이캐스트는 GetComponentInParent<SessionRowId>로 행을 찾는다.
// EN: Code-built rows for the session list (title + "time · count" caption, current-session highlight, click = switch) and the
//     inline rename field cloned from the toolbar search input. Called by LogController.Sessions.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Layout;
using OpenMascotAI.Server.Protocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OpenMascotAI.GUI.Widgets;

namespace OpenMascotAI.GUI.Log
{
    /// <summary>세션 행 식별·참조 컴포넌트(행 루트). LogController.Update의 우클릭 레이캐스트가 GetComponentInParent로 찾는다.</summary>
    public sealed class SessionRowId : MonoBehaviour
    {
        /// <summary>세션 id(서버 sessions.id).</summary>
        public int SessionId;
        /// <summary>제목 TMP(이름 바꾸는 동안 숨긴다).</summary>
        public TMP_Text Title;
        /// <summary>보조 줄 TMP("시각 · 건수").</summary>
        public TMP_Text Caption;
        /// <summary>행 바탕(현재 세션 강조·호버 틴트의 대상).</summary>
        public Image Background;
        /// <summary>행 버튼(클릭 = 전환).</summary>
        public Button Button;
    }

    /// <summary>대화 목록 행 생성·현재 표시·이름 바꾸기 입력칸.</summary>
    public static class SessionRowBuilder
    {
        /// <summary>행 높이(px).</summary>
        public const float RowHeight = 44f;
        const float PadX = 10f, PadTop = 4f, TitleHeight = 20f, CaptionHeight = 16f;
        /// <summary>이름 바꾸기 입력칸 높이(px) — 제목 줄을 덮고 캡션 위까지 조금 내려온다.</summary>
        const float RenameFieldHeight = 26f;
        static readonly Color Clear = new Color(1f, 1f, 1f, 0f);
        static readonly Color Hover = new Color(1f, 1f, 1f, 0.08f);
        static readonly Color Pressed = new Color(1f, 1f, 1f, 0.14f);

        /// <summary>행 하나를 parent(SessionScroll Content) 아래에 만든다. onClick(세션 id)은 전환.</summary>
        public static SessionRowId Build(Transform parent, SessionEntry s, bool current, TMP_FontAsset font, Action<int> onClick)
        {
            var rt = NewRect("SessionRow", parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;
            le.preferredHeight = RowHeight;

            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = UiSprites.RoundedControl;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = true;   // 우클릭 레이캐스트 히트·클릭 대상
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.ColorTint;
            int id = s.Id;
            if (onClick != null) btn.onClick.AddListener(() => onClick(id));

            var row = rt.gameObject.AddComponent<SessionRowId>();
            row.SessionId = id;
            row.Background = bg;
            row.Button = btn;
            row.Title = Line(rt, "Title", font, UiTheme.FontSmall, UiTheme.TextPrimary, PadTop, TitleHeight);
            row.Caption = Line(rt, "Caption", font, UiTheme.FontCaption, UiTheme.TextSecondary, PadTop + TitleHeight, CaptionHeight);
            Fill(row, s);
            SetCurrent(row, current);
            return row;
        }

        /// <summary>행 안 글 한 줄(위에서 top만큼 아래, 높이 height, 좌우 PadX) — 한 줄·말줄임·클릭 투과.</summary>
        static TMP_Text Line(RectTransform parent, string name, TMP_FontAsset font, float size, Color color, float top, float height)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(PadX, -(top + height));
            rt.offsetMax = new Vector2(-PadX, -top);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>제목·보조 줄을 세션 값으로 채운다(표시 규칙은 SessionListView).</summary>
        public static void Fill(SessionRowId row, SessionEntry s)
        {
            if (row == null || s == null) return;
            row.SessionId = s.Id;
            if (row.Title != null) row.Title.text = SessionListView.DisplayTitle(s.Title);
            if (row.Caption != null) row.Caption.text = SessionListView.Caption(s.UpdatedAt, s.Count, DateTime.Now);
        }

        /// <summary>
        /// 현재 세션 표시 — 현재면 바탕 AccentPressed(틴트 흰색), 아니면 흰 바탕에 알파 0 틴트(호버 8%·눌림 14%). 비활성(패널 잠금) 색은 평시와 같다.
        /// 틴트는 즉시 확정한다(Selectable이 기본 불투명 흰색에서 페이드하며 번쩍이는 것을 막는다 — ContextMenu와 같은 처리).
        /// </summary>
        public static void SetCurrent(SessionRowId row, bool current)
        {
            if (row == null || row.Background == null || row.Button == null) return;
            row.Background.color = current ? UiTheme.AccentPressed : Color.white;
            var c = row.Button.colors;
            c.normalColor = current ? Color.white : Clear;
            c.highlightedColor = current ? Color.white : Hover;
            c.pressedColor = current ? Color.white : Pressed;
            c.selectedColor = c.normalColor;
            c.disabledColor = c.normalColor;
            c.fadeDuration = 0.08f;
            row.Button.colors = c;
            row.Background.CrossFadeColor(c.normalColor, 0f, true, true);
        }

        /// <summary>
        /// 이름 바꾸기 시작 — template(툴바 검색 칸)을 행 아래에 복제해 제목 자리에 올리고 현재 제목을 넣어 포커스한다. 한 줄·40자·서식 끔·안내 문구 없음.
        /// 복제본의 영속 이벤트는 없고(베이커가 지웠다) 런타임 리스너는 Instantiate가 복사하지 않으므로 여기서 건 것만 남는다.
        /// Enter → onSubmit(입력 글), 포커스 상실 → onCancel. 실패(복제 불가)면 null.
        /// </summary>
        public static TMP_InputField BeginRename(SessionRowId row, TMP_InputField template, string currentTitle, Action<string> onSubmit, Action onCancel)
        {
            if (row == null || template == null) return null;
            var go = UnityEngine.Object.Instantiate(template.gameObject, row.transform);
            go.name = "RenameField";
            var field = go.GetComponent<TMP_InputField>();
            if (field == null) { UnityEngine.Object.Destroy(go); return null; }

            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(PadX - 4f, -(PadTop - 2f + RenameFieldHeight));
            rt.offsetMax = new Vector2(-(PadX - 4f), -(PadTop - 2f));

            field.onSubmit.RemoveAllListeners();
            field.onEndEdit.RemoveAllListeners();
            field.onValueChanged.RemoveAllListeners();
            field.onSelect.RemoveAllListeners();
            field.onDeselect.RemoveAllListeners();
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = SessionListView.TitleMaxChars;
            field.richText = false;
            field.restoreOriginalTextOnEscape = false;
            if (field.placeholder is TMP_Text ph) ph.text = "";
            field.SetTextWithoutNotify(currentTitle ?? "");
            field.onSubmit.AddListener(_ => onSubmit?.Invoke(field.text));
            field.onDeselect.AddListener(_ => onCancel?.Invoke());

            if (row.Title != null) row.Title.gameObject.SetActive(false);
            go.SetActive(true);
            field.ActivateInputField();
            return field;
        }

        /// <summary>이름 바꾸기 끝 — 입력칸을 지우고(리스너 먼저 떼서 Destroy가 onDeselect를 되부르지 않게) 제목을 다시 보인다.</summary>
        public static void EndRename(SessionRowId row, TMP_InputField field)
        {
            if (field != null)
            {
                field.onSubmit.RemoveAllListeners();
                field.onDeselect.RemoveAllListeners();
                UnityEngine.Object.Destroy(field.gameObject);
            }
            if (row != null && row.Title != null) row.Title.gameObject.SetActive(true);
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
}
