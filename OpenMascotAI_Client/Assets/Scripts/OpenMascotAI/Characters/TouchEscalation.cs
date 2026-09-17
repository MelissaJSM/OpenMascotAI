// ──────────────────────────────────────────────────────────────────────────────
// Characters/TouchEscalation.cs
// 같은 파츠 그룹을 10초 안에 반복 터치하면 반응 단계를 0→1→2로 올리는 순수 상태기계. 시각은 호출자가 넣는다.
// EmotialController가 그룹별 터치마다 OnTouch로 단계를 얻어 단계 클립/절차 반응을 고르고, 캐릭터 교체 시 Clear한다.
// EN: Pure state machine that escalates the touch-reaction stage (0 → 1 → 2) when the same part group is touched
//     repeatedly within ResetSeconds; time is injected. EmotialController queries it per touch and clears it
//     on character switch.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 민감 부위 반복 터치의 단계(0 창피 → 1 가림 → 2 화냄)를 결정하는 순수 상태기계(스펙 2026-08-28 §3).
    /// 시각(now)은 호출자 주입 — 단위 테스트 가능. 캐릭터 교체 시 소비자가 Clear를 호출한다.
    /// </summary>
    public sealed class TouchEscalation
    {
        /// <summary>직전 터치에서 이만큼(초) 지나면 연속 횟수를 1부터 다시 센다.</summary>
        public const float ResetSeconds = 10f;
        /// <summary>최고 단계(2 = 화냄). 그 이상 눌러도 유지된다.</summary>
        public const int MaxStage = 2;

        /// <summary>그룹 이름 → (마지막 터치 시각, 연속 횟수).</summary>
        readonly Dictionary<string, (float last, int count)> _state = new Dictionary<string, (float, int)>();

        /// <summary>터치 1회 기록 후 단계(0..MaxStage) 반환. 직전 터치에서 ResetSeconds가 지났으면 처음부터.</summary>
        public int OnTouch(string group, float now)
        {
            int count = _state.TryGetValue(group, out var s) && now - s.last <= ResetSeconds ? s.count + 1 : 1;
            _state[group] = (now, count);
            int stage = count - 1;
            return stage > MaxStage ? MaxStage : stage;
        }

        /// <summary>모든 그룹의 누적을 지운다(캐릭터 교체 시).</summary>
        public void Clear() => _state.Clear();
    }
}
