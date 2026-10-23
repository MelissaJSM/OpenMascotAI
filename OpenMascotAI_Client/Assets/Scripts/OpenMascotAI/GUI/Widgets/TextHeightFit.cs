// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/TextHeightFit.cs
// 글 높이 맞춤(캐릭터 앱 C7·C8 Task 1) — 높이가 고정된 칸에 갇힌 안내 글을, 칸이 글을 따라 커지게 런타임에 바꾼다(씬은 그대로). 한글 줄바꿈을 현대 규칙
// (TMP Settings — 띄어쓰기에서만 끊는다)으로 바꾸면 줄이 하나 늘 수 있고, 일반 탭의 영어 안내 셋(알림 거르기·방해 금지·단축키)은 이미 말줄임으로 잘렸다.
// 대상은 Settings/SettingsLayoutSpec.FitTexts(GUI/TotalCanvas 기준 경로). 두 꼴: 글 자신이 카드의 줄(LayoutElement가 글에 — 일반 탭 안내 셋)이면 글이 칸이고,
// 칸 안에 늘여 담긴 글(감정 이미지 안내·표정·모션 창 안내 넷 — LayoutElement가 칸에)이면 칸에 세로 묶음을 달아(글의 안쪽 여백은 묶음 여백으로) 칸이 글의 선호
// 높이를 알게 한다. 고정 높이는 풀되 처음 높이를 바닥으로 두고(Layout/TextFitRules — 원래 들어가던 글은 그대로), 부모 카드가 자식 높이를 정하지 않으면(설정 창
// 카드) 칸에 ContentSizeFitter를 단다(자비스 행 견본의 안내 줄 TemplateRowFactory.Note와 같은 꼴). 글은 말줄임 대신 다 그린다. 멱등.
// 부르는 곳: UiRuntimeBootstrap.Install(정보 탭 배치 뒤 — 씬 글이 모두 있는 때, 한 번).
// EN: Lets fixed-height hint boxes grow with their text at runtime (scene untouched): releases the fixed height while keeping it as
//     the floor, adds a vertical group to a box that stretches its text, and a fitter when the parent card does not control child
//     height. Targets come from SettingsLayoutSpec.FitTexts.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>높이가 고정된 안내 칸이 글을 따라 커지게 — 표(SettingsLayoutSpec.FitTexts)의 글마다 한 번.</summary>
    public static class TextHeightFit
    {
        /// <summary>
        /// 표(SettingsLayoutSpec.FitTexts)의 글마다 Apply — 캔버스(GUI/TotalCanvas) 아래 경로의 TMP. 없는 경로는 경고 한 줄(씬 드리프트 — 그 글만 건너뛴다).
        /// 맞춘 수를 돌려주고 로그 한 줄을 남긴다("[UiBootstrap] 글 높이 맞춤 N/M곳" — 실빌드 확인이 본다).
        /// </summary>
        public static int InstallAll(RectTransform canvasRt)
        {
            if (canvasRt == null) return 0;
            int fitted = 0;
            foreach (var path in SettingsLayoutSpec.FitTexts)
            {
                var t = canvasRt.Find(path);
                var text = t != null ? t.GetComponent<TMP_Text>() : null;
                if (text == null) { Debug.LogWarning("[UiBootstrap] 글 높이 맞춤 — 글 없음(씬 드리프트?): " + path); continue; }
                if (Apply(text)) fitted++;
            }
            Debug.Log("[UiBootstrap] 글 높이 맞춤 " + fitted + "/" + SettingsLayoutSpec.FitTexts.Count + "곳");
            return fitted;
        }

        /// <summary>
        /// 글 하나의 칸이 글을 따라 커지게 한다(멱등 — 두 번 불러도 같다). 칸 = 글에 LayoutElement가 있으면 글 자신, 없고 글이 부모 칸에 세로로 늘여 담겼으며 그 칸에
        /// LayoutElement가 있으면 그 칸. 글이 없으면 false.
        /// </summary>
        public static bool Apply(TMP_Text text)
        {
            if (text == null) return false;
            var textRt = text.rectTransform;
            var box = BoxOf(textRt);
            text.overflowMode = TextOverflowModes.Overflow;   // 말줄임·잘림 대신 다 그린다 — 칸이 글을 따라 커진다
            if (box != textRt && !box.TryGetComponent(out HorizontalOrVerticalLayoutGroup _))
            {
                // 글을 늘여 담은 칸 — 세로 묶음이 글의 선호 높이를 칸의 선호 높이로 올린다. 글이 칸 가장자리에서 들어간 만큼은 묶음 여백으로(원래 자리 그대로)
                var (left, right, top, bottom) = TextFitRules.InsetOf(textRt.offsetMin.x, textRt.offsetMin.y, textRt.offsetMax.x, textRt.offsetMax.y);
                var group = box.gameObject.AddComponent<VerticalLayoutGroup>();
                group.padding = new RectOffset(left, right, top, bottom);
                group.childControlWidth = true;
                group.childControlHeight = true;
                group.childForceExpandWidth = true;
                group.childForceExpandHeight = false;
                // 글의 세로 정렬을 묶음 자리로(캐릭터 앱 C9 — C7·C8 검토 후속 M-1: 기본값 위 정렬이라 가운데 정렬이던 짧은 안내 글이 칸 맨 위로 붙었다)
                var align = TextFitRules.GroupAlignment(text.verticalAlignment == VerticalAlignmentOptions.Top, text.verticalAlignment == VerticalAlignmentOptions.Bottom);
                group.childAlignment = align == FitAlign.Top ? TextAnchor.UpperLeft : align == FitAlign.Bottom ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft;
            }
            if (!box.TryGetComponent(out LayoutElement element))
            {
                element = box.gameObject.AddComponent<LayoutElement>();
                element.minHeight = box.rect.height;   // 지금 높이를 바닥으로
            }
            var (min, preferred) = TextFitRules.Release(element.minHeight, element.preferredHeight);
            element.minHeight = min;
            element.preferredHeight = preferred;
            if (TextFitRules.NeedsSelfFitter(ParentControlsHeight(box)) && !box.TryGetComponent(out ContentSizeFitter _))
                box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            LayoutRebuilder.MarkLayoutForRebuild(box);
            return true;
        }

        /// <summary>높이를 정하는 칸 — 글에 LayoutElement가 있으면 글, 글이 세로로 늘여 담긴 부모 칸에 LayoutElement가 있으면 그 칸, 아니면 글.</summary>
        static RectTransform BoxOf(RectTransform textRt)
        {
            if (textRt.TryGetComponent(out LayoutElement _)) return textRt;
            var parent = textRt.parent as RectTransform;
            bool stretched = textRt.anchorMin.y <= 0f && textRt.anchorMax.y >= 1f;
            return parent != null && stretched && parent.TryGetComponent(out LayoutElement _) ? parent : textRt;
        }

        /// <summary>칸의 부모 묶음이 자식 높이를 정하는가(설정 창 카드는 꺼짐, 표정·모션 창 카드는 켜짐).</summary>
        static bool ParentControlsHeight(RectTransform box)
            => box.parent != null && box.parent.TryGetComponent(out HorizontalOrVerticalLayoutGroup group) && group.childControlHeight;
    }
}
