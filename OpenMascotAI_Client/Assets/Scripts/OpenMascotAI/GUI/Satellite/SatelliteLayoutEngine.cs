// ──────────────────────────────────────────────────────────────────────────────
// GUI/Satellite/SatelliteLayoutEngine.cs
// 캐릭터 주변 위성 UI(감정 카드·말풍선·입력창·상태 패널·아이콘)를 매 프레임 캐릭터 스크린 바운드 기준으로 배치하는 MonoBehaviour.
// 위치 계산은 Layout/SatelliteLayoutSolver(순수)에 맡기고, 여기는 입력 수집·dirty 판정·RectTransform 적용만 한다.
// UiRuntimeBootstrap.Core가 Host에 붙여 참조를 배선하고, CharacterScaleController가 UiScale·MarkDirty로 갱신을 요청한다.
// EN: Places the satellite UI around the character each frame from its screen bounds. Solving is delegated to
//     SatelliteLayoutSolver; this component gathers input, skips unchanged frames and applies rects/scales.
//     Installed by UiRuntimeBootstrap.Core; CharacterScaleController drives UiScale and MarkDirty.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>감정 카드(ThinkPanel). 비활성이면 솔버 입력에서 빠진다.</summary>
        public RectTransform Emotion;    // ThinkPanel
        /// <summary>말풍선(TalkingPanel).</summary>
        public RectTransform Bubble;     // TalkingPanel
        /// <summary>채팅 입력창(TextInput) — 다른 위성보다 InputScaleFactor만큼 작게 배치.</summary>
        public RectTransform InputField; // TextInput
        /// <summary>상태 패널(StatusPanel). 실제 상태등 도킹은 StatusDock이 하므로 여기서는 자리만 준다.</summary>
        public RectTransform Status;     // StatusPanel
        /// <summary>개별 배치되는 옵션 아이콘들. 활성인 것만 솔버에 넘기고 첫 항목 크기를 셀 크기로 쓴다.</summary>
        public RectTransform[] Icons;    // OptionPanel의 버튼들 (개별 배치)

        /// <summary>캐릭터 스크린 바운드 출처. null이면 엔진은 아무것도 하지 않는다.</summary>
        public CharacterScreenBoundsProvider BoundsProvider;
        /// <summary>위성 사이 간격(px, uiScale 적용 전).</summary>
        public float Spacing = SatelliteLayoutSolver.DefaultSpacing;
        /// <summary>화면 가장자리에서 띄우는 최소 여백(px, 스케일 미적용).</summary>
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

        // 직전 프레임의 솔버 결정(말풍선 좌/우·아이콘 가로 여부) — 솔버에 되돌려 줘서 경계에서 좌우가 떨리지 않게 하는 히스테리시스 입력.
        HorizontalSide _prevSide;
        bool _hasPrev;
        bool _prevIconsHorizontal;
        bool _hasPrevIconsHorizontal;
        Rect[] _iconBuffer;          // 솔버가 채우는 아이콘 Rect 버퍼(개수가 같으면 재사용 — 프레임당 할당 없음)
        readonly List<RectTransform> _activeIcons = new List<RectTransform>();

        // dirty 판정 상태
        bool _dirty = true;          // MarkDirty / 최초 프레임
        bool _boundsSettled;         // 직전 Recalculate가 ScreenRect를 바꾸지 않았는지(안정화 수렴 완료)
        float _nextBoundsPollAt;
        float _nextForceAt;
        LayoutInput _lastInput;
        bool _hasLastInput;

        /// <summary>마지막 Solve가 정한 말풍선·감정 카드의 좌/우. ThinkBalloonView가 꼬리 방향에 쓴다(첫 Solve 전에는 기본값 Left).</summary>
        public HorizontalSide CurrentSpeechSide => _prevSide;

        /// <summary>다음 LateUpdate에서 바운즈 재계산·Solve·Apply를 강제한다(캐릭터 교체·배율 변경 등 외부 이벤트용).</summary>
        public void MarkDirty() { _dirty = true; }

        /// <summary>프레임 끝에서: (필요할 때만) 바운즈 재계산 → 솔버 입력 구성 → 입력이 직전과 같으면 종료 → Solve → 스케일·위치 적용.
        /// 캐릭터 이동·모션이 끝난 뒤 LateUpdate에서 돌아야 같은 프레임의 바운즈를 본다.</summary>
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

        /// <summary>위성이 배치 대상인가 — null이 아니고 계층상 활성.</summary>
        static bool IsShown(RectTransform rt)
        {
            return rt != null && rt.gameObject.activeInHierarchy;
        }

        /// <summary>rect 크기에 배율을 곱한 스크린 픽셀 크기(없으면 0). 솔버는 스케일 적용 후 크기로 계산한다.</summary>
        static Vector2 ScaledSize(RectTransform rt, float scale)
        {
            return rt != null ? rt.rect.size * scale : Vector2.zero;
        }

        /// <summary>솔버 결과 Rect의 좌하단을 위성의 position에 찍는다(비활성이면 건너뜀).</summary>
        static void Apply(RectTransform rt, Rect rect)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) return;
            // 오버레이 캔버스 + pivot(0,0): position = 스크린 픽셀 좌하단
            rt.position = new Vector3(rect.x, rect.y, 0f);
        }

        /// <summary>위성 localScale을 (scale, scale, 1)로 덮어쓴다 — 자식에 붙은 스케일 애니메이터를 무력화하므로 WindowAnimator 주석 참조.</summary>
        static void ApplyScale(RectTransform rt, float scale)
        {
            if (rt == null) return;
            rt.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
