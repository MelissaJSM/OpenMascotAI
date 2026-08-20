using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>위성 UI용 캐릭터 스크린 Rect 안정화 — idle 모션의 미세 진동을 흡수.
    /// 중심 이동 CenterDeadband px·크기 변화 SizeDeadband px 미만은 무시(이전 값 유지),
    /// 초과분은 지수 평활(SmoothFactor)로 수렴. 큰 이동(드래그)은 즉시 큰 폭으로 따라감.</summary>
    public sealed class BoundsStabilizer
    {
        public const float CenterDeadband = 4f;
        public const float SizeDeadband = 6f;
        public const float SmoothFactor = 0.35f;

        Rect _current;
        bool _has;

        public Rect Apply(Rect raw)
        {
            if (!_has) { _current = raw; _has = true; return _current; }
            var curC = _current.center; var rawC = raw.center;
            var curS = _current.size;   var rawS = raw.size;
            bool moveBig = Vector2.Distance(curC, rawC) >= CenterDeadband;
            bool sizeBig = Mathf.Abs(rawS.x - curS.x) >= SizeDeadband
                        || Mathf.Abs(rawS.y - curS.y) >= SizeDeadband;
            if (!moveBig && !sizeBig) return _current;
            var c = Vector2.Lerp(curC, rawC, SmoothFactor);
            var s = Vector2.Lerp(curS, rawS, SmoothFactor);
            _current = new Rect(c - s * 0.5f, s);
            return _current;
        }

        public void Reset() { _has = false; }
    }
}
