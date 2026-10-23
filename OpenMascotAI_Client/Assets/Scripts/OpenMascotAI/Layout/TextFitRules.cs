// ──────────────────────────────────────────────────────────────────────────────
// Layout/TextFitRules.cs
// 글 높이 맞춤의 순수 규칙(캐릭터 앱 C7·C8 Task 1 — 한글 줄바꿈을 현대 규칙으로 바꾸며 높이가 고정된 안내 칸에서 글이 잘리지 않게). 고정 높이(LayoutElement의
// 최소·선호 높이)를 '글을 따른다'로 바꾸는 값(처음 높이가 바닥 — 칸이 줄어들지 않는다), 칸 스스로 높이를 맞춰야 하는지(부모 묶음이 자식 높이를 정하지 않을 때),
// 늘여 담긴 글의 안쪽 여백(칸에 세로 묶음을 달 때 원래 자리를 지킨다). 런타임은 GUI/Widgets/TextHeightFit. Unity를 모른다 — EditMode TextFitRulesTests.
// EN: Pure rules for letting a fixed-height hint box follow its text — release the preferred height while keeping the old
//     height as the floor, whether the box needs its own fitter, and the inset of a stretched text inside its box.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Layout
{
    /// <summary>글 높이 맞춤의 순수 규칙 — 고정 높이 풀기·자기 맞춤 여부·늘여 담긴 글의 안쪽 여백.</summary>
    public static class TextFitRules
    {
        /// <summary>
        /// 고정 높이(minHeight, preferredHeight — LayoutElement 값, 쓰지 않으면 -1)를 '글을 따른다'로 — 최소 높이는 두 값 가운데 큰 것(처음 높이가 바닥이라 칸이
        /// 줄어들지 않는다 — 한국어처럼 원래 들어가던 글은 그대로), 선호 높이는 -1(쓰지 않음 — 글의 선호 높이가 정한다).
        /// </summary>
        public static (float Min, float Preferred) Release(float minHeight, float preferredHeight)
            => (Math.Max(minHeight, preferredHeight), -1f);

        /// <summary>
        /// 부모 세로 묶음이 자식 높이를 정하지 않으면(설정 창 카드처럼 childControlHeight 꺼짐 — 자식의 사각형 높이를 그대로 쓴다) 칸 스스로 높이를 글에 맞춰야 한다
        /// (ContentSizeFitter). 정하면(표정·모션 창 카드) 부모가 칸의 선호 높이를 읽으므로 따로 맞추지 않는다.
        /// </summary>
        public static bool NeedsSelfFitter(bool parentControlsChildHeight) => !parentControlsChildHeight;

        /// <summary>
        /// 칸 안에 늘여 담긴 글(앵커 0~1)의 안쪽 여백(왼·오른·위·아래, px 반올림) — 글 사각형의 offsetMin(왼·아래)과 offsetMax(오른·위). 칸에 세로 묶음을 달면 묶음이
        /// 글의 자리를 정하므로 이 여백을 묶음의 padding으로 옮겨 글이 원래 자리에 남게 한다(예: 좌우 16px씩 들인 안내 글 — offsetMin (16, 0)·offsetMax (-16, 0)).
        /// </summary>
        public static (int Left, int Right, int Top, int Bottom) InsetOf(float offsetMinX, float offsetMinY, float offsetMaxX, float offsetMaxY)
            => ((int)Math.Round(offsetMinX), (int)Math.Round(-offsetMaxX), (int)Math.Round(-offsetMaxY), (int)Math.Round(offsetMinY));

        /// <summary>
        /// 칸에 단 세로 묶음이 글을 어디에 둘지 — 글의 세로 정렬을 그대로(위 정렬이면 위, 아래 정렬이면 아래, 그 밖(가운데·기준선 등)은 가운데). 칸이 처음 높이(바닥)보다
        /// 짧은 글을 담으면 묶음이 글 자리를 정하는데, 묶음의 기본값(위)이면 가운데 정렬이던 짧은 안내 글('켜진 모션이 없어서…')이 칸 맨 위로 붙었다(캐릭터 앱 C9 —
        /// C7·C8 검토 후속 M-1). 런타임(TextHeightFit)이 이 값을 묶음의 childAlignment로 바꾼다.
        /// </summary>
        public static FitAlign GroupAlignment(bool textTop, bool textBottom)
            => textTop ? FitAlign.Top : textBottom ? FitAlign.Bottom : FitAlign.Middle;
    }

    /// <summary>글 높이 맞춤 묶음이 글을 두는 세로 자리.</summary>
    public enum FitAlign { Top, Middle, Bottom }
}
