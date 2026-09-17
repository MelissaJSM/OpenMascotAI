// ──────────────────────────────────────────────────────────────────────────────
// Layout/BoundsStabilizer.cs
// 캐릭터 스크린 Rect의 미세 진동을 데드밴드+지수 평활로 흡수하는 안정화기(위성 UI 배치 입력용).
// Live2D/CharacterScreenBoundsProvider가 매 프레임 Apply를, 캐릭터 교체 시 Reset을 부른다. 순수 로직·EditMode 테스트 대상.
// EN: Deadband + exponential smoothing for the character's screen rect so idle-motion jitter does not
//     shake the satellite UI. Driven per frame by CharacterScreenBoundsProvider; pure, EditMode-tested.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>위성 UI용 캐릭터 스크린 Rect 안정화 — idle 모션의 미세 진동을 흡수.
    /// 중심 이동 CenterDeadband px·크기 변화 SizeDeadband px 미만은 무시(이전 값 유지),
    /// 초과분은 지수 평활(SmoothFactor)로 수렴. 큰 이동(드래그)은 즉시 큰 폭으로 따라감.</summary>
    public sealed class BoundsStabilizer
    {
        /// <summary>중심 이동 무시 문턱(px) — 이 미만의 이동은 이전 Rect를 그대로 돌려준다.</summary>
        public const float CenterDeadband = 4f;
        /// <summary>크기 변화 무시 문턱(px, 가로·세로 각각).</summary>
        public const float SizeDeadband = 6f;
        /// <summary>문턱을 넘긴 프레임의 보간 비율(0..1) — 1이면 즉시 추종, 작을수록 느리게 수렴.</summary>
        public const float SmoothFactor = 0.35f;

        // 마지막으로 돌려준 Rect와 그 유효 여부(첫 Apply 전·Reset 뒤는 false)
        Rect _current;
        bool _has;

        /// <summary>원시 Rect를 넣고 안정화된 Rect를 받는다. 첫 호출은 그대로 채택, 이후 문턱 미만 변화는 무시하고
        /// 초과분만 SmoothFactor로 따라간다. 매 프레임 한 번, 메인스레드에서 부른다.</summary>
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

        /// <summary>이력을 버려 다음 Apply가 첫 호출처럼 원시값을 그대로 채택하게 한다(캐릭터 교체·리로드 시).</summary>
        public void Reset() { _has = false; }
    }
}
