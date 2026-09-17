// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/TemplateRowFactory.cs
// 베이커가 카드 안에 구운 비활성 템플릿(RowTemplate·SliderTemplate 등)을 복제해 행(제목·버튼 행·안내문·빈 행·슬라이더)을 만드는 정적 헬퍼.
// SoundTabController·VoiceTabController가 쓴다(JarvisTabController는 같은 규칙의 자체 헬퍼를 유지).
// EN: Static helpers that clone baked inactive row templates into header/button/note/blank/slider rows at runtime;
//     used by SoundTabController and VoiceTabController.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 베이크된 비활성 템플릿(RowTemplate = 라벨+버튼, SliderTemplate = 라벨+스크롤바+값)을 복제해 행을 만든다.
    /// JarvisTabController의 행 헬퍼와 같은 규칙(높이·색·글자 크기)이다 — 카드가 여럿이 되면서 공용으로 뺐다.
    /// 오브젝트 이름 계약: 라벨 "Label"(자비스 템플릿) 또는 "Text (TMP)"(슬라이더 템플릿), 버튼 "ResetButton", 값 "Value".
    /// </summary>
    public static class TemplateRowFactory
    {
        /// <summary>템플릿 안 버튼 오브젝트 이름(자비스 템플릿과 공유).</summary>
        public const string ButtonName = "ResetButton";
        /// <summary>슬라이더 템플릿의 값 텍스트 오브젝트 이름.</summary>
        public const string ValueName = "Value";

        /// <summary>템플릿을 card 아래에 복제해 활성화하고 이름을 붙인다.</summary>
        public static RectTransform Clone(RectTransform template, Transform card, string name)
        {
            var go = UnityEngine.Object.Instantiate(template.gameObject, card);
            go.name = name;
            go.SetActive(true);
            return (RectTransform)go.transform;
        }

        /// <summary>행의 라벨 TMP — 자비스 템플릿("Label")과 슬라이더 템플릿("Text (TMP)") 두 이름을 모두 받는다.</summary>
        public static TMP_Text LabelOf(Transform row)
            => (row.Find("Label") ?? row.Find("Text (TMP)"))?.GetComponent<TMP_Text>();

        /// <summary>런타임 제거 — 같은 프레임 레이아웃에서 빠지도록 먼저 비활성.</summary>
        public static void Kill(Transform t)
        {
            if (t == null) return;
            t.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(t.gameObject);
        }

        /// <summary>구역 제목 행 — 버튼 없는 40px, 액센트 볼드(JarvisTabController.Header와 동일 규칙).</summary>
        public static void Header(RectTransform rowTemplate, Transform card, string text)
        {
            var row = Clone(rowTemplate, card, "Header_" + text);
            row.sizeDelta = new Vector2(row.sizeDelta.x, 40f);
            Kill(row.Find(ButtonName));
            var tmp = LabelOf(row);
            if (tmp == null) return;
            tmp.text = text; tmp.color = UiTheme.Accent; tmp.fontStyle = FontStyles.Bold; tmp.fontSize = UiTheme.FontHeading;
        }

        /// <summary>라벨 + 버튼. 버튼을 돌려줘 호출자가 활성/문구를 바꾼다.</summary>
        public static Button Row(RectTransform rowTemplate, Transform card, string label, string buttonText, Action onClick)
        {
            var row = Clone(rowTemplate, card, "Row_" + label);
            var tmp = LabelOf(row);
            if (tmp != null) tmp.text = label;
            var btn = row.Find(ButtonName)?.GetComponent<Button>();
            if (btn == null) { Debug.LogWarning("[TemplateRow] 행 버튼 결손 — " + label); return null; }
            var btnLabel = btn.GetComponentInChildren<TMP_Text>(true);
            if (btnLabel != null) { btnLabel.text = buttonText; btnLabel.color = UiTheme.TextPrimary; }
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        /// <summary>여러 줄 안내문 — 버튼 제거, 내용 높이에 맞춰 늘어난다(JarvisTabController.NoteText와 동일).</summary>
        public static TMP_Text Note(RectTransform rowTemplate, Transform card, string text)
        {
            var row = Clone(rowTemplate, card, "Note");
            Kill(row.Find(ButtonName));
            var tmp = LabelOf(row);
            if (tmp == null) return null;
            tmp.text = text; tmp.color = UiTheme.TextSecondary; tmp.fontSize = UiTheme.FontMedium; tmp.fontStyle = FontStyles.Normal;
            tmp.alignment = TextAlignmentOptions.TopLeft; tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow; tmp.margin = new Vector4(16f, 6f, 16f, 6f); tmp.raycastTarget = false;
            var vlg = row.gameObject.AddComponent<VerticalLayoutGroup>();   // 자식 TMP의 preferredHeight를 행 높이로 전달
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.padding = new RectOffset(0, 0, 0, 0);
            row.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            row.gameObject.AddComponent<LayoutElement>().minHeight = 40f;
            return tmp;
        }

        /// <summary>
        /// 버튼만 뗀 빈 행 — 라벨은 남기고(호출자가 용도에 맞게 다시 꾸민다) 자식을 직접 붙일 자리로 쓴다.
        /// 파형 행처럼 템플릿에 없는 그래픽을 런타임에 얹을 때 쓴다(씬 재베이크 없이).
        /// </summary>
        public static RectTransform Blank(RectTransform rowTemplate, Transform card, string name, float height = 56f)
        {
            var row = Clone(rowTemplate, card, name);
            row.sizeDelta = new Vector2(row.sizeDelta.x, height);
            Kill(row.Find(ButtonName));
            return row;
        }

        /// <summary>라벨 + 스크롤바 + 값 텍스트. (스크롤바, 값 TMP)를 돌려준다.</summary>
        public static (Scrollbar bar, TMP_Text value) Slider(RectTransform sliderTemplate, Transform card, string label)
        {
            var row = Clone(sliderTemplate, card, "Slider_" + label);
            var tmp = LabelOf(row);
            if (tmp != null) tmp.text = label;
            var bar = row.GetComponentInChildren<Scrollbar>(true);
            var value = row.Find(ValueName)?.GetComponent<TMP_Text>();
            if (bar == null || value == null) Debug.LogWarning("[TemplateRow] 슬라이더 템플릿 결손 — " + label);
            return (bar, value);
        }
    }
}
