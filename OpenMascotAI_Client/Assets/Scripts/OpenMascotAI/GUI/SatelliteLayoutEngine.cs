using System.Collections.Generic;
using OpenMascotAI.Layout;
using OpenMascotAI.Live2D;
using UnityEngine;

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 매 프레임 솔버를 호출해 위성 UI(RectTransform)를 스크린 좌표에 배치한다.
    /// 전제: 오버레이 캔버스, 각 요소는 pivot/anchor (0,0)으로 정규화됨(설치기 담당).
    /// </summary>
    public class SatelliteLayoutEngine : MonoBehaviour
    {
        public RectTransform Emotion;    // ThinkPanel
        public RectTransform Bubble;     // TalkingPanel
        public RectTransform InputField; // TextInput
        public RectTransform Status;     // StatusPanel
        public RectTransform[] Icons;    // OptionPanel의 버튼들 (개별 배치)

        public CharacterScreenBoundsProvider BoundsProvider;
        public float Spacing = 8f;
        public float EdgeMargin = 8f;
        /// <summary>캐릭터 스케일 factor에 연동되는 위성 UI 배율 (ScaleController가 갱신).</summary>
        public float UiScale = 1f;

        /// <summary>
        /// 입력창 전용 추가 축소 배율. 다른 위성 UI보다 작게 보이도록 UiScale에 곱한다.
        /// (localScale은 매 LateUpdate가 덮어쓰므로 씬에서 크기를 줄여도 되돌아간다 —
        ///  입력창 크기 조정은 반드시 이 상수를 통해야 한다.)
        /// </summary>
        public const float InputScaleFactor = 0.8f;

        HorizontalSide _prevSide;
        bool _hasPrev;
        bool _prevIconsHorizontal;
        bool _hasPrevIconsHorizontal;
        Rect[] _iconBuffer;
        readonly List<RectTransform> _activeIcons = new List<RectTransform>();

        public HorizontalSide CurrentSpeechSide => _prevSide;

        void LateUpdate()
        {
            if (BoundsProvider == null) return;
            BoundsProvider.Recalculate();
            if (!BoundsProvider.HasBounds) return;

            // 비활성 아이콘은 솔버 입력에서 제외 (invisible Rect 무효 계약 준수)
            _activeIcons.Clear();
            if (Icons != null)
                foreach (var icon in Icons)
                    if (IsShown(icon)) _activeIcons.Add(icon);

            int iconCount = _activeIcons.Count;
            if (_iconBuffer == null || _iconBuffer.Length != iconCount)
                _iconBuffer = new Rect[iconCount];

            float uiScale = Mathf.Clamp(UiScale, 0.6f, 1.4f);
            float inputScale = uiScale * InputScaleFactor;
            var input = new LayoutInput
            {
                CharacterRect = BoundsProvider.ScreenRect,
                ScreenSize = new Vector2(Screen.width, Screen.height),
                EmotionVisible = IsShown(Emotion),
                EmotionSize = ScaledSize(Emotion, uiScale),
                BubbleVisible = IsShown(Bubble),
                BubbleSize = ScaledSize(Bubble, uiScale),
                InputVisible = IsShown(InputField),
                InputSize = ScaledSize(InputField, inputScale),
                IconCount = iconCount,
                IconCellSize = iconCount > 0
                    ? ScaledSize(_activeIcons[0], uiScale) : Vector2.zero,
                StatusSize = ScaledSize(Status, uiScale),
                HasPreviousSide = _hasPrev,
                PreviousSpeechSide = _prevSide,
                HasPreviousIconsHorizontal = _hasPrevIconsHorizontal,
                PreviousIconsHorizontal = _prevIconsHorizontal,
                Spacing = Spacing * uiScale,
                EdgeMargin = EdgeMargin,
            };
            var result = SatelliteLayoutSolver.Solve(input, _iconBuffer);

            ApplyScale(Emotion, uiScale); Apply(Emotion, result.EmotionRect);
            ApplyScale(Bubble, uiScale); Apply(Bubble, result.BubbleRect);
            ApplyScale(InputField, inputScale); Apply(InputField, result.InputRect);
            ApplyScale(Status, uiScale); Apply(Status, result.StatusRect);
            for (int i = 0; i < _activeIcons.Count && i < result.IconRects.Length; i++)
            {
                ApplyScale(_activeIcons[i], uiScale);
                Apply(_activeIcons[i], result.IconRects[i]);
            }

            _prevSide = result.SpeechSide;
            _hasPrev = true;
            _prevIconsHorizontal = result.IconsHorizontal;
            _hasPrevIconsHorizontal = true;
        }

        static bool IsShown(RectTransform rt)
        {
            return rt != null && rt.gameObject.activeInHierarchy;
        }

        static Vector2 ScaledSize(RectTransform rt, float scale)
        {
            return rt != null ? rt.rect.size * scale : Vector2.zero;
        }

        static void Apply(RectTransform rt, Rect rect)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) return;
            // 오버레이 캔버스 + pivot(0,0): position = 스크린 픽셀 좌하단
            rt.position = new Vector3(rect.x, rect.y, 0f);
        }

        static void ApplyScale(RectTransform rt, float scale)
        {
            if (rt == null) return;
            rt.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
