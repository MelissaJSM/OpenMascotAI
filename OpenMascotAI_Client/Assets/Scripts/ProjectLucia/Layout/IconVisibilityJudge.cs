namespace ProjectLucia.Layout
{
    /// <summary>
    /// 근접 표시 판정: 진입 즉시 표시, 이탈 후 hideDelay 경과 시 숨김.
    /// 시간은 호출자가 주입(테스트 가능성).
    /// </summary>
    public sealed class IconVisibilityJudge
    {
        readonly float _hideDelay;
        bool _visible;
        float _lastInProximityTime = float.NegativeInfinity;

        public IconVisibilityJudge(float hideDelaySeconds)
        {
            _hideDelay = hideDelaySeconds;
        }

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
