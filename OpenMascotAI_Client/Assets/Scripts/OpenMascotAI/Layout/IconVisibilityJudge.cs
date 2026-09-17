// ──────────────────────────────────────────────────────────────────────────────
// Layout/IconVisibilityJudge.cs
// 캐릭터 근접 시 위성 아이콘을 보일지 판정(진입 즉시 표시·이탈 후 지연 숨김) — 순수 상태기계.
// GUI/Widgets/IconVisibilityController가 매 프레임 근접 여부와 시각을 넘겨 묻는다.
// EN: Pure show/hide judge for the proximity icons — visible immediately on approach, hidden only after
//     hideDelay seconds away. Ticked each frame by IconVisibilityController with injected time.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 근접 표시 판정: 진입 즉시 표시, 이탈 후 hideDelay 경과 시 숨김.
    /// 시간은 호출자가 주입(테스트 가능성).
    /// </summary>
    public sealed class IconVisibilityJudge
    {
        readonly float _hideDelay;
        bool _visible;
        // 마지막으로 근접했던 시각 — 처음엔 -∞라 근접한 적이 없으면 "지연 초과" 판정이 나지 않는다
        float _lastInProximityTime = float.NegativeInfinity;

        /// <summary>hideDelaySeconds = 이탈 뒤 숨기기까지 기다리는 시간(초).</summary>
        public IconVisibilityJudge(float hideDelaySeconds)
        {
            _hideDelay = hideDelaySeconds;
        }

        /// <summary>이번 프레임의 표시 여부. inProximity면 즉시 true(마지막 근접 시각 갱신), 아니면 hideDelay가 지난 뒤에야 false.
        /// now는 호출자가 주는 단조 증가 시각(초).</summary>
        public bool Update(bool inProximity, float now)
        {
            if (inProximity)
            {
                _lastInProximityTime = now;
                _visible = true;
                return true;
            }
            if (_visible && now - _lastInProximityTime > _hideDelay)
                _visible = false;
            return _visible;
        }
    }
}
