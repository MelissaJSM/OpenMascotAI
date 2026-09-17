// ──────────────────────────────────────────────────────────────────────────────
// Layout/ThinkBalloonGeometry.cs
// 감정 카드(ThinkPanel) 기하 상수와 꼬리 배치 계산 — 순수. GUI/Satellite/ThinkBalloonView가 카드·꼬리·그림자를 그릴 때 읽는다.
// TailHeight는 SatelliteLayoutSolver.DefaultSpacing과 짝이다.
// EN: Geometry constants and tail placement for the emotion card. Read by ThinkBalloonView when laying out
//     the card, tail and shadow; TailHeight is paired with SatelliteLayoutSolver.DefaultSpacing.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 감정 카드(ThinkPanel 배경) 기하 — 스펙 2026-09-16 §3.1·§3.2. 순수 계산만 한다.
    /// ThinkPanel의 rect 크기는 카드 크기와 같고, 꼬리는 rect 밖으로 삐져나와 캐릭터 쪽 간격을 메운다
    /// (마스크가 없어 정상 렌더된다). 덕분에 카드의 정렬 모서리가 아래 대화 말풍선과 정확히 맞는다.
    /// 이름의 "ThinkBalloon"은 씬 오브젝트 ThinkPanel/ThinkCharacterImage에 맞춘 것이고,
    /// 사용자에게 보이는 이름과 문서 용어는 "감정 카드"다(EmotionCardPalette도 그쪽).
    /// </summary>
    public static class ThinkBalloonGeometry
    {
        /// <summary>카드 = ThinkPanel.sizeDelta.</summary>
        public static readonly Vector2 CardSize = new Vector2(168f, 152f);
        /// <summary>카드 안쪽 여백 — 감정 이미지가 놓이는 영역을 정한다.</summary>
        public const float Padding = 12f;
        /// <summary>꼬리 밑변(카드 모서리에 닿는 변).</summary>
        public const float TailBase = 18f;
        /// <summary>꼬리 높이 — 위성 간격(SatelliteLayoutSolver.DefaultSpacing)과 같게 두어 끝이 캐릭터 바운즈에 닿는다.
        /// 두 값이 어긋나면 ThinkBalloonGeometryTests가 깨진다.</summary>
        public const float TailHeight = 8f;
        /// <summary>테두리 두께 — 카드 본체와 꼬리에 같은 값을 쓴다.</summary>
        public const float BorderWidth = 2f;
        /// <summary>카드 아래 모서리에서 꼬리 중심까지.</summary>
        public const float TailBottomOffset = 36f;
        /// <summary>그림자가 카드 밖으로 번지는 거리.</summary>
        public const float ShadowSpread = 12f;
        /// <summary>그림자를 아래로 내리는 거리.</summary>
        public const float ShadowDrop = 3f;

        /// <summary>감정 이미지 영역 = 카드에서 Padding을 사방 뺀 크기.</summary>
        public static Vector2 ImageSize => new Vector2(CardSize.x - Padding * 2f, CardSize.y - Padding * 2f);

        /// <summary>
        /// 채움 삼각형을 카드 쪽으로 미는 거리. 축 방향으로 s를 밀면 빗변에는 s × (밑변/2)/빗변길이 만큼만
        /// 남으므로, 빗변에 수직 <see cref="BorderWidth"/>가 남도록 역산한다(≈ 2.68).
        /// </summary>
        public static float TailFillShift
        {
            get
            {
                float half = TailBase * 0.5f;
                float hyp = Mathf.Sqrt(TailHeight * TailHeight + half * half);
                return BorderWidth * hyp / half;
            }
        }

        /// <summary>꼬리 삼각형 하나의 앵커 위치·회전 — 테두리용과 채움용을 각각 받는다.</summary>
        public readonly struct TailPlacement
        {
            /// <summary>카드(중심 피벗) 기준 앵커 위치.</summary>
            public readonly Vector2 AnchoredPosition;
            /// <summary>z 회전(도). 기준 삼각형은 위를 향한다 — +90°면 왼쪽, -90°면 오른쪽.</summary>
            public readonly float ZRotation;
            /// <summary>값 묶음 생성.</summary>
            public TailPlacement(Vector2 anchoredPosition, float zRotation)
            {
                AnchoredPosition = anchoredPosition;
                ZRotation = zRotation;
            }
        }

        /// <summary>
        /// 꼬리 배치. <paramref name="side"/>는 위성 스택이 캐릭터의 어느 쪽에 있는지
        /// (<c>SatelliteLayoutEngine.CurrentSpeechSide</c>) — 오른쪽에 있으면 꼬리는 왼쪽을 향한다.
        /// <paramref name="border"/>가 false면 안쪽 채움 삼각형(카드 쪽으로 <see cref="TailFillShift"/> 이동).
        /// </summary>
        public static TailPlacement Tail(HorizontalSide side, bool border)
        {
            bool pointsLeft = side == HorizontalSide.Right;
            float outward = CardSize.x * 0.5f + TailHeight * 0.5f;
            float x = pointsLeft ? -outward : outward;
            if (!border) x += pointsLeft ? TailFillShift : -TailFillShift;
            float y = -CardSize.y * 0.5f + TailBottomOffset;
            return new TailPlacement(new Vector2(x, y), pointsLeft ? 90f : -90f);
        }
    }
}
