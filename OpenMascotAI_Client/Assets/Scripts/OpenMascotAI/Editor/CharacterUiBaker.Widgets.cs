// ──────────────────────────────────────────────────────────────────────────────
// Editor/CharacterUiBaker.Widgets.cs — CharacterUiBaker의 위젯 팩토리 조각(partial).
// 설정 카드·매핑 창을 조립할 때 쓰는 행 생성기(드롭다운·스크롤바·버튼·확인·상태·안내·감정 이미지·목록·진단)와
// 기본 팩토리(NewUi/NewText/NewButton/Stretch), 직렬화 배선(WireSerialized)·영속 이벤트 제거(ClearPersistentCalls)를 담는다.
// 전부 CharacterUiBaker.Bake와 Prefabs 조각이 부르는 에디터 전용 정적 헬퍼.
// EN: Partial of CharacterUiBaker with the row/widget factories (dropdown, scrollbar, button, confirm, status, hint,
//     emotion-image, list, diagnostics) plus base UI factories and SerializedObject helpers used while baking.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>CharacterUiBaker의 위젯 팩토리(행·버튼·텍스트 등 UI 조각 생성) 부분(partial).</summary>
    public static partial class CharacterUiBaker
    {
        /// <summary><paramref name="labelSize"/>&gt;0이면 매핑 창용으로 라벨·드롭다운 글자를 축소하고 행 높이를 줄인다.
        /// 0(기본)이면 설정 카드 원래 모습 유지.</summary>
        static TMP_Dropdown AddDropdownRow(Transform card, Transform templateDropdownRow, string name, string label, string[] options, float labelSize = 0f)
        {
            var row = CloneRow(templateDropdownRow, card, name, label);
            var dd = row.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception("TMP_Dropdown 없음: " + name);
            dd.gameObject.name = "Dropdown";   // 원본(템플릿마다 다른 이름, 예 IconFadeDropDown) 대신 런타임이 찾기 쉬운 고정 이름으로
            dd.ClearOptions(); dd.AddOptions(options.ToList()); dd.SetValueWithoutNotify(0);
            if (labelSize > 0f)
            {
                var lbl = row.Find("Text (TMP)")?.GetComponent<TMP_Text>() ?? row.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) { lbl.enableAutoSizing = false; lbl.fontSize = labelSize; }
                // 드롭다운 안쪽 글자(캡션 Label · 템플릿 Item Label)는 별도 TMP다 — 행 라벨과 같은 크기로 맞춘다
                // (캡션이 라벨보다 작으면 "값만 작다"고 보인다는 실측 피드백, 2026-08-31).
                foreach (var t in dd.GetComponentsInChildren<TMP_Text>(true)) { t.enableAutoSizing = false; t.fontSize = labelSize; }
                row.sizeDelta = new Vector2(row.sizeDelta.x, MapRowH);
                var rle = row.GetComponent<LayoutElement>();
                if (rle != null) { rle.preferredHeight = MapRowH; if (rle.minHeight > 0f) rle.minHeight = MapRowH; }
            }
            // 복제 원본(드롭다운 행 템플릿, 구 UserGender → 현재 IconFade)이 아직 옛 배치면 여기서 바로잡는다 — 캐릭터 이름·표정 키가
            // 길어도 두 줄로 흐르지 않고, 라벨 오른쪽의 남는 폭을 드롭다운이 쓴다.
            SettingRowLayoutBaker.Normalize(dd);
            // 복제 원본이 구 스킨 SpriteSwap이면 상태 변화 때 배경이 통째로 갈아끼워진다.
            ControlSkinBaker.Normalize(dd);
            return dd;
        }

        /// <summary>스크롤바(슬라이더) 행 복제 — 라벨 + Scrollbar(이름 "Scrollbar"로 고정). 값 0..1은 컨트롤러가 실제 범위로 환산한다.
        /// 템플릿(L2dSize 행)의 상태 텍스트(L2dSizeBarStatus, "100%")는 구 SideBarManager가 채우던 것이라 복제본에서는 비운다.</summary>
        static Scrollbar AddScrollbarRow(Transform card, Transform templateScrollbarRow, string name, string label)
        {
            var row = CloneRow(templateScrollbarRow, card, name, label);
            var sb = row.GetComponentInChildren<Scrollbar>(true) ?? throw new Exception("Scrollbar 없음: " + name);
            sb.gameObject.name = "Scrollbar";
            sb.SetValueWithoutNotify(0.5f);
            var lbl = row.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            foreach (var t in row.GetComponentsInChildren<TMP_Text>(true))
                if (t != lbl && !t.transform.IsChildOf(sb.transform)) t.text = "";
            // 3D 뷰 설정 라벨("상하 회전 (3D)" 등)은 템플릿의 130px 라벨 열보다 넓다 — 열을 넓혀 두 줄을 막는다.
            SettingRowLayoutBaker.WidenScrollbarLabel(sb);
            AddSliderResetButton(row, sb);
            return sb;
        }

        /// <summary>
        /// 슬라이더 오른쪽 끝의 리셋 버튼. 손으로 기본값(회전 0°)에 맞추기가 어렵다는 피드백(2026-08-19).
        ///
        /// 템플릿(L2dSize 행)이 물려준 상태 텍스트(L2dSizeBarStatus, 사이즈 행의 "100%")는 이 카드에선
        /// 빈 문자열로 지워진 채 자리만 차지한다 — 그 잔재를 치우고 같은 자리에 버튼을 놓는다.
        /// 스크롤바 끝(-71)과 잔재 슬롯(-59) 사이 여유까지 써서 라벨이 여유롭게 들어가고,
        /// 스크롤바 길이는 건드리지 않는다.
        /// </summary>
        static void AddSliderResetButton(RectTransform row, Scrollbar sb)
        {
            DestroyIfExists(row, ResetButtonName);
            // 잔재 상태 텍스트 제거 — 빈 채로 두면 버튼과 겹쳐 레이캐스트를 먹는다.
            foreach (var t in row.GetComponentsInChildren<TMP_Text>(true).ToList())
                if (t.transform.parent == row && t.transform != row.Find("Text (TMP)") && !t.transform.IsChildOf(sb.transform))
                    Object.DestroyImmediate(t.gameObject);

            var btn = NewButton(ResetButtonName, row, "초기화", ResetButtonWidth, ButtonFontSize);
            var rt = (RectTransform)btn.transform;
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(ResetButtonWidth, ButtonH);
            rt.anchoredPosition = new Vector2(-RowRightPad, 0f);

            // 슬라이더 트랙 끝을 버튼 폭 + 간격만큼 물려 준다.
            // 템플릿의 트랙은 -71에서 끝나고 버튼도 -71에서 시작해 간격이 0이었다.
            var srt = (RectTransform)sb.transform;
            srt.offsetMax = new Vector2(-(RowRightPad + ResetButtonWidth + ResetButtonGap), srt.offsetMax.y);
        }

        /// <summary>버튼 행(기본 글자 크기, 라벨 폭 기반 버튼). 본체는 5인자 오버로드.</summary>
        static RectTransform AddButtonRow(Transform card, string name, params (string name, string label)[] buttons)
            => AddButtonRow(card, name, 0f, buttons);

        /// <summary>버튼 행(글자 크기 지정, 라벨 폭 기반 버튼). 본체는 5인자 오버로드.</summary>
        static RectTransform AddButtonRow(Transform card, string name, float fontSize, params (string name, string label)[] buttons)
            => AddButtonRow(card, name, fontSize, false, buttons);

        /// <summary><paramref name="fill"/>이면 버튼들이 행 폭을 균등하게 나눠 채운다(라벨 폭은 최소 폭으로만 작용).</summary>
        static RectTransform AddButtonRow(Transform card, string name, float fontSize, bool fill, params (string name, string label)[] buttons)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, ButtonH + 8f);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = ButtonH + 8f;
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 16, 4, 4); hlg.spacing = 8f; hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            foreach (var b in buttons)
            {
                var btn = NewButton(b.name, row, b.label, 0f, fontSize);
                if (!fill) continue;
                var ble = btn.GetComponent<LayoutElement>();
                ble.minWidth = ble.preferredWidth; ble.preferredWidth = -1f; ble.flexibleWidth = 1f;
            }
            return row;
        }

        /// <summary>인라인 확인 행 — [ConfirmText(빨강, 신축, 줄바꿈)] [ConfirmOk] [ConfirmCancel]. 표시/숨김과 배선은 컨트롤러가 한다.</summary>
        static RectTransform AddConfirmRow(Transform card, string name, string message, string okLabel, string cancelLabel)
        {
            var row = AddButtonRow(card, name, ("ConfirmOk", okLabel), ("ConfirmCancel", cancelLabel));
            var txt = NewText("ConfirmText", row, message, HintFontSize, UiTheme.Danger); txt.transform.SetAsFirstSibling();
            var le = txt.gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 1f; le.preferredHeight = ButtonH;
            txt.alignment = TextAlignmentOptions.MidlineLeft; txt.textWrappingMode = TextWrappingModes.Normal;
            return row;
        }

        /// <summary>상태 한 줄 행(24px, 회색 Text, 초기 빈 문자열) — 컨트롤러가 진행·오류 메시지를 채운다.</summary>
        static void AddStatusRow(Transform card, string name)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, 24f);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 24f;
            var txt = NewText("Text", row, "", HintFontSize, UiTheme.TextSecondary); Stretch((RectTransform)txt.transform, new Vector2(16f, 0), new Vector2(-16f, 0));
            txt.alignment = TextAlignmentOptions.MidlineLeft;
        }

        /// <summary>안내 문단(줄바꿈 허용, 회색 HintFontSize=FontSmall).</summary>
        static void AddHintRow(Transform card, string name, string text)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, 44f);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 44f;
            var txt = NewText("Text", row, text, HintFontSize, UiTheme.TextSecondary); Stretch((RectTransform)txt.transform, new Vector2(16f, 0), new Vector2(-16f, 0));
            txt.alignment = TextAlignmentOptions.MidlineLeft; txt.textWrappingMode = TextWrappingModes.Normal; txt.overflowMode = TextOverflowModes.Overflow;
        }

        /// <summary>
        /// 감정 이미지 슬롯 행: [Thumb(48, 둥근 Surface 프레임)/Picture(정비율)] [Label 신축] [ChangeButton] [ResetButton].
        /// 설정 행 프리팹은 라벨+위젯 2열 구조라 재사용하지 않고 새로 만든다. 라벨 글꼴은 이웃 행(IsTouchMotion) 라벨에서 복사.
        /// </summary>
        static RectTransform AddEmotionImageRow(Transform card, string name, string label)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, EmotionRowH);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = EmotionRowH;
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 16, 4, 4); hlg.spacing = 10f; hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;

            var frame = NewUi("Thumb", row); frame.sizeDelta = new Vector2(ThumbSize, ThumbSize);
            var fimg = frame.gameObject.AddComponent<Image>(); fimg.sprite = s_control; fimg.type = Image.Type.Sliced; fimg.color = UiTheme.Surface; fimg.raycastTarget = false;
            var fle = frame.gameObject.AddComponent<LayoutElement>(); fle.preferredWidth = ThumbSize; fle.preferredHeight = ThumbSize; fle.minWidth = ThumbSize; fle.minHeight = ThumbSize;
            var pic = NewUi("Picture", frame); Stretch(pic, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            var pimg = pic.gameObject.AddComponent<Image>(); pimg.preserveAspect = true; pimg.raycastTarget = false;

            var lbl = NewText("Label", row, label, s_rowLabel.fontSize, s_rowLabel.color);
            lbl.enableAutoSizing = s_rowLabel.enableAutoSizing; lbl.fontSizeMin = s_rowLabel.fontSizeMin; lbl.fontSizeMax = s_rowLabel.fontSizeMax; lbl.fontStyle = s_rowLabel.fontStyle;
            lbl.alignment = TextAlignmentOptions.MidlineLeft;
            var lle = lbl.gameObject.AddComponent<LayoutElement>(); lle.flexibleWidth = 1f; lle.preferredHeight = ThumbSize;

            NewButton("ChangeButton", row, "변경", EmotionButtonW);
            NewButton("ResetButton", row, "기본으로", EmotionButtonW);
            return row;
        }

        /// <summary>행 컨테이너 — 높이 제어형(childControlHeight=true, CSF 없음): 행의 LayoutElement 선호 높이 합이 곧 컨테이너 선호 높이라
        /// 부모 카드가 한 패스에 정확한 높이를 읽는다. 런타임이 MotionRow/PartGroupRow 프리팹을 채운다.</summary>
        static RectTransform AddListContainer(Transform card, string name)
        {
            var list = NewUi(name, card); list.sizeDelta = new Vector2(398f, 0f);
            var vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 2f; vlg.childControlWidth = true; vlg.childForceExpandWidth = true; vlg.childControlHeight = true; vlg.childForceExpandHeight = false;
            return list;
        }

        /// <summary>체크 0개 경고 행(스펙 2026-09-09 §5-4) — 기본 숨김, 컨트롤러가 켠다. 문구도 컨트롤러가 채운다.</summary>
        static void AddEmptyHint(Transform card)
        {
            AddHintRow(card, "EmptyHint", "");
            card.Find("EmptyHint").gameObject.SetActive(false);   // AddHintRow가 방금 만든 행 — 항상 존재
        }

        /// <summary>진단 문단 — TMP가 ILayoutElement로 글 높이를 말하고(줄바꿈 반영) 카드 VLG가 그 높이로 맞춘다(CSF 불필요). 최소 40.</summary>
        static void AddDiagnosticsText(Transform card, string name)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, 60f);
            var txt = row.gameObject.AddComponent<TextMeshProUGUI>();
            txt.font = s_font; txt.fontSize = DiagFontSize; txt.color = UiTheme.TextSecondary; txt.textWrappingMode = TextWrappingModes.Normal; txt.alignment = TextAlignmentOptions.TopLeft; txt.text = "(진단 없음)";
            var le = row.gameObject.AddComponent<LayoutElement>(); le.minHeight = 40f;
        }

        // ── 기본 팩토리(IntroSceneBaker 관례) ───────────────────────────────
        /// <summary>RectTransform만 가진 빈 UI 오브젝트(중앙 앵커·피벗, 부모 레이어 승계; 부모가 null이면 UI 레이어 5).</summary>
        static RectTransform NewUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            go.layer = parent != null ? parent.gameObject.layer : 5;
            return rt;
        }
        /// <summary>부모 가득 스트레치 앵커 + 주어진 인셋(offsetMin/Max).</summary>
        static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = offsetMin; rt.offsetMax = offsetMax; }
        /// <summary>TextMeshProUGUI 텍스트(캡처한 s_font, NoWrap·말줄임 기본). 정렬·줄바꿈은 호출부가 덮어쓴다.</summary>
        static TMP_Text NewText(string name, Transform parent, string text, float size, Color color)
        {
            var rt = NewUi(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = s_font; t.text = text; t.fontSize = size; t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }
        /// <summary>라벨 길이 기반 버튼 폭(최소 72) — 손으로 적어 둔 폭이 글자보다 좁아 잘리던 걸 막는다. 글자당 폭 = ButtonFontSize(한글 전각 ≈ 1em).</summary>
        static float ButtonWidth(string label) => Mathf.Max(72f, (label?.Length ?? 0) * ButtonFontSize + 28f);

        /// <summary><paramref name="width"/>/<paramref name="fontSize"/>가 0 이하면 각각 라벨 길이 기반 폭·<see cref="ButtonFontSize"/>.</summary>
        static Button NewButton(string name, Transform parent, string label, float width = 0f, float fontSize = 0f)
        {
            if (width <= 0f) width = ButtonWidth(label);
            if (fontSize <= 0f) fontSize = ButtonFontSize;
            var rt = NewUi(name, parent); rt.sizeDelta = new Vector2(width, ButtonH);
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = s_control; img.type = Image.Type.Sliced; img.color = UiTheme.Surface;
            var btn = rt.gameObject.AddComponent<Button>(); btn.targetGraphic = img;
            var colors = btn.colors; colors.highlightedColor = new Color(1, 1, 1, 0.9f); colors.pressedColor = UiTheme.AccentPressed; btn.colors = colors;
            var le = rt.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = width; le.preferredHeight = ButtonH; le.minHeight = ButtonH;
            var txt = NewText("Label", rt, label, fontSize, UiTheme.TextPrimary); Stretch((RectTransform)txt.transform, Vector2.zero, Vector2.zero);
            txt.alignment = TextAlignmentOptions.Center; txt.raycastTarget = false;
            return btn;
        }
        /// <summary>버튼 폭을 라벨 실측 폭에 맡긴다 — 베이크 시점 라벨로 굳힌 <see cref="ButtonWidth"/> 대신, 버튼 안 HLG(좌우 여백 14)가
        /// 라벨 TMP의 preferredWidth를 올려 보낸다. 런타임에 라벨이 더 긴 문구로 바뀌어도(매핑 창 만들기↔삭제) 잘리지 않는다.
        /// 높이는 LayoutElement(min/preferred = ButtonH, 우선순위 1)가 그대로 결정한다.
        /// flexible은 0으로 **명시**한다 — LayoutElement의 -1(미지정)은 우선순위 0인 HLG 값으로 떨어지고, HLG는 childForceExpand가
        /// 켜져 있으면 flexible 1을 보고해 버튼·액션 행이 남는 높이를 나눠 갖는다(2026-09-09 프로브 실측: 행 높이 40→181).</summary>
        static void FitButtonToLabel(Button btn, int sidePad = 14)
        {
            var le = btn.GetComponent<LayoutElement>() ?? btn.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = -1f; le.minWidth = -1f; le.flexibleWidth = 0f; le.flexibleHeight = 0f;
            var hlg = btn.GetComponent<HorizontalLayoutGroup>() ?? btn.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(sidePad, sidePad, 0, 0); hlg.spacing = 0f; hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
        }
        /// <summary>root 기준 경로의 TMP_Text 내용을 바꾼다. 경로에 TMP가 없으면 예외.</summary>
        static void SetText(Transform root, string path, string text)
        {
            var t = root.Find(path)?.GetComponent<TMP_Text>() ?? throw new Exception("텍스트 없음: " + path);
            t.text = text;
        }
        /// <summary>컴포넌트의 모든 UnityEvent 영속 리스너 제거(씬 배선 승계 방지).
        /// 반복자를 돌며 즉석 수정하면 이터레이터가 무효화되므로 **경로를 먼저 모으고** 나중에 지운다.</summary>
        static void ClearPersistentCalls(Component c)
        {
            if (c == null) return;
            var so = new SerializedObject(c);
            var paths = new List<string>();
            var it = so.GetIterator();
            while (it.NextVisible(true))
                if (it.name == "m_PersistentCalls")
                {
                    var calls = it.FindPropertyRelative("m_Calls");
                    if (calls != null && calls.arraySize > 0) paths.Add(calls.propertyPath);
                }
            if (paths.Count == 0) return;
            foreach (var p in paths) { var prop = so.FindProperty(p); if (prop != null) prop.arraySize = 0; }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        /// <summary>[SerializeField] private 필드를 SerializedObject로 배선한다(필드명 → 오브젝트). 필드가 없으면 예외 — 이름 오타를 베이크 시점에 잡는다.</summary>
        static void WireSerialized(Component target, Dictionary<string, Object> fields)
        {
            var so = new SerializedObject(target);
            foreach (var kv in fields)
            {
                var p = so.FindProperty(kv.Key) ?? throw new Exception($"{target.GetType().Name}.{kv.Key} 없음");
                p.objectReferenceValue = kv.Value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
