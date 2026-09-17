// ──────────────────────────────────────────────────────────────────────────────
// Layout/WindowAnimMath.cs
// 창 등장·퇴장 애니메이션의 시간 진행(프레임 상한)과 진행도 곡선(smoothstep) — 순수 함수.
// GUI/Window/WindowAnimator가 매 프레임 Advance → Progress 순으로 부른다.
// EN: Pure timing math for window show/hide — per-frame step clamp and a smoothstep progress curve.
//     Driven each frame by WindowAnimator.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>창 등장·퇴장 진행도 계산.</summary>
    public static class WindowAnimMath
    {
        /// <summary>
        /// 한 프레임에 진행할 수 있는 시간의 상한.
        ///
        /// 왜 필요한가: 창을 여는 프레임은 내용 구성과 레이아웃 재계산으로 유독 길다.
        /// 흘러간 시간을 그대로 더하면 0.15초짜리 등장이 그 한 걸음에 끝나 버려서
        /// 사용자에게는 '열 때는 애니메이션이 없다'로 보인다(실측 증상). 상한을 두면
        /// 프레임이 아무리 길어도 최소 몇 프레임에 걸쳐 그려진다 — 느린 순간에는 실제
        /// 시간이 조금 늘어나지만, 보이지 않는 애니메이션보다 낫다.
        /// </summary>
        public const float MaxStepSeconds = 1f / 30f;

        /// <summary>경과 시간을 한 프레임분 진행시킨다.</summary>
        public static float Advance(float elapsed, float frameDelta) =>
            elapsed + Mathf.Min(Mathf.Max(0f, frameDelta), MaxStepSeconds);

        /// <summary>경과 시간 → 0~1 진행도(양 끝이 부드러운 곡선).</summary>
        public static float Progress(float elapsed, float duration)
        {
            if (duration <= 0f) return 1f;
            float p = Mathf.Clamp01(elapsed / duration);
            return p * p * (3f - 2f * p);
        }
    }
}
