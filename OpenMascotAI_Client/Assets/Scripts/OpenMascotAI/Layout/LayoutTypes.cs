// ──────────────────────────────────────────────────────────────────────────────
// Layout/LayoutTypes.cs
// 위성 UI 배치 솔버의 입출력 타입 — HorizontalSide·LayoutInput(dirty 판정용 값 비교)·LayoutResult.
// GUI/Satellite/SatelliteLayoutEngine이 매 프레임 LayoutInput을 채워 SatelliteLayoutSolver.Solve에 넘긴다.
// EN: Input/output value types for the satellite layout solver. Filled by SatelliteLayoutEngine each
//     frame; LayoutInput's exact equality drives the "solve only when changed" dirty check.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>캐릭터 기준 좌/우 — 말풍선 스택이 놓이는 쪽(아이콘 열은 반대쪽).</summary>
    public enum HorizontalSide
    {
        Left,
        Right
    }

    /// <summary>솔버 입력. 모든 좌표는 스크린 픽셀(원점 좌하단).
    /// 값 동등성(<see cref="Equals(LayoutInput)"/>)은 엔진이 "입력이 바뀐 프레임에만 Solve"하는 dirty 판정에 쓴다.</summary>
    public struct LayoutInput : IEquatable<LayoutInput>
    {
        /// <summary>캐릭터 실루엣의 스크린 Rect(BoundsStabilizer를 거친 값).</summary>
        public Rect CharacterRect;
        /// <summary>화면 크기(px).</summary>
        public Vector2 ScreenSize;

        /// <summary>머리 윗선이 유효한가 — false면 캐릭터 사각형 윗변을 기준선으로 쓴다(얼굴을 못 찾은 2D 모델 등).</summary>
        public bool HasHeadTop;
        /// <summary>머리 윗선의 스크린 y — 귀·모자·더듬이 끝이 아니라 머리통 위. 입력창 윗변이 여기에 온다(HasHeadTop일 때만 유효).</summary>
        public float HeadTopY;
        /// <summary>쉬는 자세의 실루엣(행별 가로 범위, 프로필 좌표). null이면 캐릭터 사각형 옆에 붙인다.</summary>
        public SilhouetteProfile Silhouette;
        /// <summary>프로필 좌표 원점(0,0)의 스크린 위치(px).</summary>
        public Vector2 SilhouetteOrigin;
        /// <summary>프로필 단위 1이 스크린에서 몇 px인가.</summary>
        public float SilhouetteScale;

        /// <summary>감정 카드 표시 여부 — false면 결과의 EmotionRect는 무효.</summary>
        public bool EmotionVisible;
        /// <summary>감정 카드 크기.</summary>
        public Vector2 EmotionSize;
        /// <summary>대화 말풍선 표시 여부.</summary>
        public bool BubbleVisible;
        /// <summary>대화 말풍선 크기.</summary>
        public Vector2 BubbleSize;
        /// <summary>텍스트 입력창 표시 여부.</summary>
        public bool InputVisible;
        /// <summary>텍스트 입력창 크기.</summary>
        public Vector2 InputSize;

        /// <summary>위성 아이콘 개수.</summary>
        public int IconCount;
        /// <summary>아이콘 한 칸 크기.</summary>
        public Vector2 IconCellSize;
        /// <summary>상태등 그룹(VAD/WS 등 표시등 묶음)의 크기.</summary>
        public Vector2 StatusSize;

        /// <summary>직전 프레임의 말풍선 방향이 있는지(히스테리시스용) — 첫 프레임은 false.</summary>
        public bool HasPreviousSide;
        /// <summary>직전 프레임의 말풍선 방향(HasPreviousSide일 때만 유효).</summary>
        public HorizontalSide PreviousSpeechSide;

        /// <summary>직전 프레임에 아이콘이 가로 모드였는지 (전환 플리커 방지용).</summary>
        public bool HasPreviousIconsHorizontal;
        /// <summary>직전 프레임 아이콘이 가로 모드였는지(HasPreviousIconsHorizontal일 때만 유효).</summary>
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
                && HasHeadTop == o.HasHeadTop && HeadTopY == o.HeadTopY
                && ReferenceEquals(Silhouette, o.Silhouette)   // 프로필은 캡처마다 새 인스턴스 — 내용 비교가 필요 없다
                && SilhouetteOrigin.x == o.SilhouetteOrigin.x && SilhouetteOrigin.y == o.SilhouetteOrigin.y
                && SilhouetteScale == o.SilhouetteScale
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

        /// <summary>박싱 경로의 동등 비교.</summary>
        public override bool Equals(object obj) => obj is LayoutInput o && Equals(o);

        /// <summary>주요 필드만 섞은 해시 — Equals와 일관되기만 하면 되고 충돌은 허용.</summary>
        public override int GetHashCode()
            => HashCode.Combine(CharacterRect, ScreenSize, EmotionSize, BubbleSize, InputSize, IconCount, StatusSize, Spacing);
    }

    /// <summary>솔버 출력. 모든 Rect는 스크린 픽셀(원점 좌하단) 기준이다.</summary>
    public struct LayoutResult
    {
        /// <summary>말풍선 스택이 놓인 쪽.</summary>
        public HorizontalSide SpeechSide;
        /// <summary>감정 카드 Rect — 입력의 EmotionVisible이 false였으면 기본값(무효).</summary>
        public Rect EmotionRect;
        /// <summary>대화 말풍선 Rect(BubbleVisible일 때만 유효).</summary>
        public Rect BubbleRect;
        /// <summary>텍스트 입력창 Rect(InputVisible일 때만 유효).</summary>
        public Rect InputRect;
        /// <summary>아이콘 Rect 배열(IconCount 길이). Solve에 넘긴 버퍼가 그대로 재사용될 수 있다.</summary>
        public Rect[] IconRects;
        /// <summary>상태등 그룹(VAD/WS 등 표시등 묶음)의 배치 Rect.</summary>
        public Rect StatusRect;
        /// <summary>아이콘이 세로 스택 대신 가로 일렬로 전환됐는지.</summary>
        public bool IconsHorizontal;
    }
}
