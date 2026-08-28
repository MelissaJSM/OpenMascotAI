using System.Collections.Generic;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 민감 부위 반복 터치의 단계(0 창피 → 1 가림 → 2 화냄)를 결정하는 순수 상태기계(스펙 2026-08-28 §3).
    /// 시각(now)은 호출자 주입 — 단위 테스트 가능. 캐릭터 교체 시 소비자가 Clear를 호출한다.
    /// </summary>
    public sealed class TouchEscalation
    {
        public const float ResetSeconds = 10f;
        public const int MaxStage = 2;

        readonly Dictionary<string, (float last, int count)> _state = new Dictionary<string, (float, int)>();

        /// <summary>터치 1회 기록 후 단계(0..MaxStage) 반환. 직전 터치에서 ResetSeconds가 지났으면 처음부터.</summary>
        public int OnTouch(string group, float now)
        {
            int count = _state.TryGetValue(group, out var s) && now - s.last <= ResetSeconds ? s.count + 1 : 1;
            _state[group] = (now, count);
            int stage = count - 1;
            return stage > MaxStage ? MaxStage : stage;
        }

        public void Clear() => _state.Clear();
    }
}
