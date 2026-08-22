using System;
using UnityEngine;

namespace OpenMascotAI.Layout
{
    public enum HorizontalSide
    {
        Left,
        Right
    }

    /// <summary>솔버 입력. 모든 좌표는 스크린 픽셀(원점 좌하단).
    /// 값 동등성(<see cref="Equals(LayoutInput)"/>)은 엔진이 "입력이 바뀐 프레임에만 Solve"하는 dirty 판정에 쓴다.</summary>
    public struct LayoutInput : IEquatable<LayoutInput>
    {
        public Rect CharacterRect;
        public Vector2 ScreenSize;

        public bool EmotionVisible;
        public Vector2 EmotionSize;
        public bool BubbleVisible;
        public Vector2 BubbleSize;
        public bool InputVisible;
        public Vector2 InputSize;

        public int IconCount;
        public Vector2 IconCellSize;
        /// <summary>상태등 그룹(VAD/WS 등 표시등 묶음)의 크기.</summary>
        public Vector2 StatusSize;

        public bool HasPreviousSide;
        public HorizontalSide PreviousSpeechSide;

        /// <summary>직전 프레임에 아이콘이 가로 모드였는지 (전환 플리커 방지용).</summary>
        public bool HasPreviousIconsHorizontal;
        public bool PreviousIconsHorizontal;

        /// <summary>요소 사이 간격(px).</summary>
        public float Spacing;
        /// <summary>화면 가장자리 최소 여백(px).</summary>
        public float EdgeMargin;

        /// <summary>모든 필드의 정확 비교(float은 == — 근사 없음). 한 필드라도 다르면 false.</summary>
        public bool Equals(LayoutInput o)
        {
            return CharacterRect == o.CharacterRect
                && ScreenSize.x == o.ScreenSize.x && ScreenSize.y == o.ScreenSize.y
                && EmotionVisible == o.EmotionVisible
                && EmotionSize.x == o.EmotionSize.x && EmotionSize.y == o.EmotionSize.y
                && BubbleVisible == o.BubbleVisible
                && BubbleSize.x == o.BubbleSize.x && BubbleSize.y == o.BubbleSize.y
                && InputVisible == o.InputVisible
                && InputSize.x == o.InputSize.x && InputSize.y == o.InputSize.y
                && IconCount == o.IconCount
                && IconCellSize.x == o.IconCellSize.x && IconCellSize.y == o.IconCellSize.y
                && StatusSize.x == o.StatusSize.x && StatusSize.y == o.StatusSize.y
                && HasPreviousSide == o.HasPreviousSide
                && PreviousSpeechSide == o.PreviousSpeechSide
                && HasPreviousIconsHorizontal == o.HasPreviousIconsHorizontal
                && PreviousIconsHorizontal == o.PreviousIconsHorizontal
                && Spacing == o.Spacing
                && EdgeMargin == o.EdgeMargin;
        }

        public override bool Equals(object obj) => obj is LayoutInput o && Equals(o);

        public override int GetHashCode()
            => HashCode.Combine(CharacterRect, ScreenSize, EmotionSize, BubbleSize, InputSize, IconCount, StatusSize, Spacing);
    }

    /// <summary>솔버 출력. 모든 Rect는 스크린 픽셀(원점 좌하단) 기준이다.</summary>
    public struct LayoutResult
    {
        public HorizontalSide SpeechSide;
        public Rect EmotionRect;
        public Rect BubbleRect;
        public Rect InputRect;
        public Rect[] IconRects;
        /// <summary>상태등 그룹(VAD/WS 등 표시등 묶음)의 배치 Rect.</summary>
        public Rect StatusRect;
        /// <summary>아이콘이 세로 스택 대신 가로 일렬로 전환됐는지.</summary>
        public bool IconsHorizontal;
    }
}
