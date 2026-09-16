using System.Collections.Generic;
using OpenMascotAI.Layout;
using OpenMascotAI.Live2D;
using UnityEngine;

namespace OpenMascotAI.GUI.Satellite
{
    /// <summary>
    /// 솔버를 호출해 위성 UI(RectTransform)를 스크린 좌표에 배치한다.
    /// 전제: 오버레이 캔버스, 각 요소는 pivot/anchor (0,0)으로 정규화됨(설치기 담당).
    /// 유휴 비용: 솔버 입력(<see cref="LayoutInput"/>)이 직전 프레임과 같으면 Solve/Apply를 생략하고,
    /// 바운즈 재계산(Renderer 순회)은 모델 transform 변화·<see cref="BoundsPollInterval"/> 폴링·
    /// 안정화 수렴 중일 때만 돌린다. 회귀 안전망으로 <see cref="ForceInterval"/>마다 1회는 무조건 재평가한다.
    /// </summary>
    public class SatelliteLayoutEngine : MonoBehaviour
    {
        public RectTransform Emotion;    // ThinkPanel
        public RectTransform Bubble;     // TalkingPanel
        public RectTransform InputField; // TextInput
        public RectTransform Status;     // StatusPanel
        public RectTransform[] Icons;    // OptionPanel의 버튼들 (개별 배치)

        public CharacterScreenBoundsProvider BoundsProvider;
        public float Spacing = SatelliteLayoutSolver.DefaultSpacing;
        public float EdgeMargin = 8f;
        /// <summary>캐릭터 스케일 factor에 연동되는 위성 UI 배율 (ScaleController가 갱신).</summary>
        public float UiScale = 1f;

        /// <summary>
        /// 입력창 전용 추가 축소 배율. 다른 위성 UI보다 작게 보이도록 UiScale에 곱한다.
        /// (localScale은 LateUpdate의 Apply가 덮어쓰므로(입력 변화 시·ForceInterval(≤0.5s)마다) 씬에서 크기를 줄여도 되돌아간다 —
        ///  입력창 크기 조정은 반드시 이 상수를 통해야 한다.)
        /// </summary>
        public const float InputScaleFactor = 0.8f;

        /// <summary>모델 transform이 불변이어도 바운즈를 다시 재는 주기(초) — transform 밖 변화 안전망.
        /// Live2D 드로어블 모션(아이들·호흡·표정)은 transform을 바꾸지 않아 폴링으로만 잡힌다 — 30Hz(0.033s)로 둔다.
        /// 0.1s였을 때 CharacterScreenBoundsProvider의 스무딩(0.35/호출)이 호출 간격만큼 늦어져 체감 지연이 2배가 됐다.</summary>
        public const float BoundsPollInterval = 0.033f;
        /// <summary>입력이 불변이어도 Solve/Apply를 강제하는 주기(초) — 외부에서 위성 transform을 건드린 경우의 회귀 안전망.</summary>
        public const float ForceInterval = 0.5f;

        HorizontalSide _prevSide;
        bool _hasPrev;
        bool _prevIconsHorizontal;
        bool _hasPrevIconsHorizontal;
        Rect[] _iconBuffer;
        readonly List<RectTransform> _activeIcons = new List<RectTransform>();

        // dirty 판정 상태
        bool _dirty = true;          // MarkDirty / 최초 프레임
        bool _boundsSettled;         // 직전 Recalculate가 ScreenRect를 바꾸지 않았는지(안정화 수렴 완료)
        float _nextBoundsPollAt;
        float _nextForceAt;
        LayoutInput _lastInput;
        bool _hasLastInput;

        public HorizontalSide CurrentSpeechSide => _prevSide;

        /// <summary>다음 LateUpdate에서 바운즈 재계산·Solve·Apply를 강제한다(캐릭터 교체·배율 변경 등 외부 이벤트용).</summary>
        public void MarkDirty() { _dirty = true; }

        void LateUpdate()
        {
            if (BoundsProvider == null) return;
            float now = Time.unscaledTime;
            bool force = _dirty || now >= _nextForceAt;

            // 바운즈(Renderer 순회)는 필요할 때만: 강제·수렴 중·입력 변화·폴링 주기
            if (force || !_boundsSettled || BoundsProvider.NeedsRecalculate() || now >= _nextBoundsPollAt)
            {
                bool hadBounds = BoundsProvider.HasBounds;
                var prevRect = BoundsProvider.ScreenRect;
                BoundsProvider.Recalculate();
                _boundsSettled = BoundsProvider.HasBounds == hadBounds && BoundsProvider.ScreenRect == prevRect;
                _nextBoundsPollAt = now + BoundsPollInterval;
            }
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
            if (!force && _hasLastInput && input.Equals(_lastInput)) return; // 입력 불변 — Solve/Apply 생략
            _dirty = false;
            _nextForceAt = now + ForceInterval;
            _lastInput = input;
            _hasLastInput = true;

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
