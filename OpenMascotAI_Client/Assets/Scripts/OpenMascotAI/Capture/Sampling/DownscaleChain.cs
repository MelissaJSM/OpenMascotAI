// ──────────────────────────────────────────────────────────────────────────────
// Capture/Sampling/DownscaleChain.cs
// GPU 축소(Capture/TextureScaler)의 단계 계획(반씩 줄이다 목표 크기로 맞춤)과 단계별 임시 자원 수명 관리 — 순수 코드(엔진 의존 없음).
// 자원은 제네릭이라 실제로는 RenderTexture, 테스트에서는 가짜 객체를 넣는다. EditMode 테스트 대상.
// EN: Pure planning (halve until near the target, then fit) and temporary-resource lifetime handling for the GPU downscale
//     in Capture/TextureScaler; generic over the resource type so tests can pass fakes.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Capture.Sampling
{
    /// <summary>
    /// 단계적 축소의 순수 부분. 쌍선형 한 번에 크게 줄이면 건너뛴 텍셀이 계단·글자 깨짐으로 남아, 목표의 2배 이상이면 반씩(2×2 평균) 줄인다.
    /// Run은 단계마다 대상 자원을 얻고 이전 단계 자원을 돌려주며, 예외가 나면 그때까지 얻은 자원을 모두 돌려준 뒤 다시 던진다.
    /// </summary>
    public static class DownscaleChain
    {
        /// <summary>
        /// srcW×srcH → dstW×dstH 축소 단계(각 단계의 결과 크기). 다음 절반이 목표 이상인 동안 반씩 줄이고, 마지막에 목표 크기로 맞춘다 —
        /// 반으로 줄인 크기가 목표와 같으면 같은 크기 복사를 덧붙이지 않는다. 목표가 원본과 같거나 크면(확대)·크기가 0 이하면 빈 목록(축소 없음).
        /// </summary>
        public static List<(int width, int height)> Plan(int srcW, int srcH, int dstW, int dstH)
        {
            var steps = new List<(int width, int height)>();
            if (srcW <= 0 || srcH <= 0 || dstW <= 0 || dstH <= 0 || dstW > srcW || dstH > srcH) return steps;
            if (dstW == srcW && dstH == srcH) return steps;
            int w = srcW, h = srcH;
            while (w / 2 >= dstW && h / 2 >= dstH)
            {
                w /= 2; h /= 2;
                steps.Add((w, h));
            }
            if (w != dstW || h != dstH) steps.Add((dstW, dstH));
            return steps;
        }

        /// <summary>
        /// 단계마다 acquire(w, h)로 대상 자원을 얻어 blit(이전 단계 결과 — 첫 단계는 null = 원본, 대상)한 뒤 이전 단계 자원을 release한다.
        /// 마지막 대상을 돌려준다(읽은 뒤 release는 호출자 몫). acquire·blit·release 어디서 예외가 나도 그때까지 얻은 자원(현재 대상 포함)을
        /// 모두 release하고 예외를 다시 던진다. 단계가 없으면 null(아무것도 얻지 않는다).
        /// </summary>
        public static T Run<T>(IReadOnlyList<(int width, int height)> steps, Func<int, int, T> acquire, Action<T, T> blit, Action<T> release) where T : class
        {
            if (steps == null || steps.Count == 0) return null;
            T previous = null, current = null;
            try
            {
                foreach (var (w, h) in steps)
                {
                    current = acquire(w, h);
                    blit(previous, current);
                    var old = previous;
                    previous = current;
                    current = null;
                    if (old != null) release(old);
                }
                return previous;
            }
            catch
            {
                if (current != null) release(current);
                if (previous != null) release(previous);
                throw;
            }
        }
    }
}
