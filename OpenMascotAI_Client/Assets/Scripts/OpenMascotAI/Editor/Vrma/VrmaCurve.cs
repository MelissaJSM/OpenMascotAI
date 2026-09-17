// ──────────────────────────────────────────────────────────────────────────────
// Editor/Vrma/VrmaCurve.cs
// VRMA 저작용 순수 수학 — 단조성 가드가 붙은 Catmull-Rom(Hermite) 키 보간(Sample)과 결정적 값-노이즈(Noise).
// VrmaBuilder.SampleAt이 본 축마다 부르고, EditMode 테스트(VrmaCurveTests)가 성질을 검증한다.
// EN: Pure math for VRMA authoring — monotonicity-guarded Catmull-Rom/Hermite key interpolation (Sample) and
//     deterministic 1-D value noise (Noise). Called per bone axis from VrmaBuilder.SampleAt; covered by EditMode tests.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenMascotAI.Vrma
{
    /// <summary>
    /// 절차적 모션 저작용 순수 수학. Unity 씬·에셋에 의존하지 않아 EditMode 테스트로 전부 검증된다.
    /// 보간은 비균등 키 간격을 지원하는 Catmull-Rom(= 이웃 차분으로 접선을 잡은 3차 Hermite) —
    /// 기존 VrmaTestGenerator의 Mathf.Lerp 직선 보간이 "각져 보인다"는 피드백의 직접 원인이었다(스펙 §1.2).
    /// 접선에는 Fritsch-Carlson 단조성 가드(부호 규칙 + 크기 제한)를 적용해, 홀드(평탄/근접평탄
    /// 구간)나 비대칭 극값에서 중심차분 접선이 만드는 오버슈트를 없앤다 — 대칭 극값에서는 원래도
    /// 중심차분이 0이었고, 접선 크기가 이웃 시컨트의 3배를 넘지 않는 단조 통과 구간에서는 가드가
    /// 걸리지 않으므로 결과가 그대로다. 부호 규칙만으로는 "정확히 평탄"한 홀드만 잡고 살짝 드리프트한
    /// 홀드(예: 70 → 70.5)는 놓친다 — 크기 제한이 그 틈을 마저 막아, 이 가드는 항상 참으로 세그먼트
    /// 단조성을 보장한다(순수 사인 규칙만으로는 이 보장이 성립하지 않았다).
    /// </summary>
    public static class VrmaCurve
    {
        /// <summary>세그먼트 폭/시컨트 분모가 사실상 0으로 취급되는 문턱(초 단위). 중복·근접 키 타임스탬프를 흡수한다.</summary>
        const float MinDt = 1e-6f; // seconds

        /// <summary>
        /// 시간 오름차순 키 사이를 C1 연속으로 보간한다. 범위 밖은 끝값으로 클램프하고, 키가 1개면
        /// 그 값을 반환한다. 키가 0개면 0f를 반환한다 — 저작 도구에서 빈 채널은 "무변화"를 뜻하므로
        /// 의도된 동작이다. t가 NaN이면 걸러내지 않고 그대로 NaN이 전파된다(호출부의 계산 버그를
        /// 조용히 숨기지 않기 위함).
        /// </summary>
        /// <exception cref="ArgumentNullException">times 또는 values가 null이면, 어느 쪽인지 이름과 함께 던진다.</exception>
        /// <exception cref="ArgumentException">
        /// times.Count와 values.Count가 다르면 던진다. 검증 없이 진행하면 나중에 Secant() 안쪽에서
        /// 원인을 알기 어려운 IndexOutOfRangeException으로 죽으므로, 저작 도구답게 원인을 바로 알 수
        /// 있게 미리 검사한다.
        /// </exception>
        public static float Sample(IReadOnlyList<float> times, IReadOnlyList<float> values, float t)
        {
            if (times == null) throw new ArgumentNullException(nameof(times));
            if (values == null) throw new ArgumentNullException(nameof(values));
            if (times.Count != values.Count)
                throw new ArgumentException(
                    $"VrmaCurve.Sample: times.Count ({times.Count}) != values.Count ({values.Count})");

            int n = times.Count;
            if (n == 0) return 0f;
            if (n == 1 || t <= times[0]) return values[0];
            if (t >= times[n - 1]) return values[n - 1];

            int i = 0;
            while (i < n - 2 && t >= times[i + 1]) i++;   // t는 [times[i], times[i+1])

            float t0 = times[i], t1 = times[i + 1];
            float dt = t1 - t0;
            if (dt <= MinDt) return values[i + 1];   // 근접·중복 키(스텝 홀드) — 뒤 키 값으로 점프
            float s = (t - t0) / dt;                 // 세그먼트 안 정규화 시각 0..1

            // 접선은 단위 시간당 기울기라 세그먼트 폭 dt를 곱해 Hermite 기저의 스케일에 맞춘다.
            float m0 = Tangent(times, values, i) * dt;
            float m1 = Tangent(times, values, i + 1) * dt;

            // 3차 Hermite 기저 — h00·h01은 양끝 값, h10·h11은 양끝 접선의 가중치.
            float s2 = s * s, s3 = s2 * s;
            float h00 = 2f * s3 - 3f * s2 + 1f;
            float h10 = s3 - 2f * s2 + s;
            float h01 = -2f * s3 + 3f * s2;
            float h11 = s3 - s2;
            return h00 * values[i] + h10 * m0 + h01 * values[i + 1] + h11 * m1;
        }

        /// <summary>
        /// 키 i의 접선(단위 시간당). 내부 키는 양옆 중심차분, 끝 키는 한쪽 할선이 기본이다. 단, 내부
        /// 키에는 표준 Fritsch-Carlson 단조성 가드를 두 단계로 적용한다:
        /// (1) 부호 규칙 — 좌우 시컨트의 부호가 다르거나 둘 중 하나가 0이면 접선을 0으로 강제한다.
        ///     그 지점이 평탄 구간(홀드)이거나 국소 극값이라는 뜻이므로, 오버슈트보다는 접선 0이 맞다.
        /// (2) 크기 제한 — 부호가 같아도 중심차분 접선이 이웃 시컨트의 3배를 넘으면 그 한도로 자른다.
        ///     부호 규칙만으로는 "정확히 평탄"한 홀드만 잡고, 살짝 드리프트한 홀드(예: 70 → 70.5)는
        ///     중심차분이 여전히 커서 놓친다 — 크기 제한이 그 틈을 막아, 세그먼트가 항상 두 끝값
        ///     사이에 머무는 단조성을 보장한다.
        /// </summary>
        static float Tangent(IReadOnlyList<float> times, IReadOnlyList<float> values, int i)
        {
            int n = times.Count;
            if (i <= 0) return Secant(times, values, 0, 1);
            if (i >= n - 1) return Secant(times, values, n - 2, n - 1);

            float left = Secant(times, values, i - 1, i);
            float right = Secant(times, values, i, i + 1);
            if (left * right <= 0f) return 0f;   // 부호가 다르거나(반대 방향) 한쪽이 0 — 평탄/극값 가드

            float m = Secant(times, values, i - 1, i + 1);
            float lim = 3f * Mathf.Min(Mathf.Abs(left), Mathf.Abs(right));   // 크기 제한 — 드리프트한 홀드 대응
            return Mathf.Clamp(m, -lim, lim);
        }

        /// <summary>키 a→b의 할선 기울기(값/초). 두 키가 MinDt보다 가까우면 0(0 나누기 방지 겸 홀드 취급).</summary>
        static float Secant(IReadOnlyList<float> times, IReadOnlyList<float> values, int a, int b)
        {
            float d = times[b] - times[a];
            return d <= MinDt ? 0f : (values[b] - values[a]) / d;
        }

        /// <summary>
        /// 결정적 1차원 값-노이즈(value noise), 결과 −1..1. 완전 주기적인 사인파만 쓰면 기계적으로
        /// 보이므로 미세 오프셋을 얹는 용도다(스펙 §4.2).
        ///
        /// t*freq를 좌표로 삼아 정수 격자점마다 (seed, 격자 인덱스)를 32비트 정수 해시해 −1..1 난수를
        /// 배정하고, 그 사이를 smoothstep(3f²−2f³, 양끝 미분 0이라 C1)으로 보간한다. 결과는 두 격자값의
        /// 볼록조합이라 항상 [min(v0,v1), max(v0,v1)] 안에 있고, 격자점 자체에서는 −1..1 전 범위에
        /// 닿는다 — 실측상 여러 시드·시간을 스윕하면 절대값이 쉽게 0.5~1 부근까지 올라간다(과거
        /// Mathf.PerlinNoise 버전처럼 ±0.3 근처로 짓눌리지 않는다).
        ///
        /// seed는 곱셈-xorshift 파이널라이저로 해시하므로 큰 값·음수·GetHashCode() 유래 값도 서로 잘
        /// 갈라진 궤적을 낸다. 과거 Mathf.PerlinNoise(t*freq, seed*7.31f+0.5f) 버전은 Unity Perlin
        /// 격자가 256-주기라 시드 차이 35마다 같은 셀에 겹쳐 사실상 같은 노이즈가 나오는 결함이
        /// 있었다(피어슨 상관 0.956 실측) — 이 구현은 그런 선형 매핑을 쓰지 않으므로 그 결함이 없다.
        ///
        /// freq는 클립 길이 동안 격자 셀을 여러 개(최소 서너 개) 가로지르도록 고른다. 한두 셀만
        /// 가로지르면 그 구간에서 노이즈가 사실상 상수(포즈가 조용히 틀어진 것처럼) 취급된다.
        /// 실측 가이드: freq ≈ 6 / clipDuration이면 셀을 충분히(≈98~100%의 시드에서) 가로지른다 —
        /// freq 0.35처럼 셀을 1~2개만 가로지르면 시드의 절반 정도(158/301 실측)에서만 진폭이
        /// 유의미하게(>0.2) 나온다.
        ///
        /// 저작 시 주의: 이 노이즈로 만든 값을 <see cref="Sample"/>에 태울 때, 오실레이션을 극값에서만
        /// 키프레임하면(예: {10,−10,10,−10}) 모든 내부 키가 국소 극값이라 Tangent()의 부호 규칙 가드가
        /// 전부 0으로 만들어버려, 그 구간이 SmoothStep과 사실상 구별 안 되게(실측 최대 차이 0.000004)
        /// 평평해진다 — 노이즈/커브 자체의 결함이 아니라 올바른 가드 동작이다. 영교차 지점에도 중간
        /// 키(예: {10,0,−10,0,10})를 넣어야 그 지점의 속도가 되살아난다.
        /// </summary>
        public static float Noise(int seed, float t, float freq)
        {
            // 격자 좌표 x = t·freq — 정수부가 격자 셀, 소수부가 셀 안 위치.
            float x = t * freq;
            int i0 = Mathf.FloorToInt(x);
            int i1 = i0 + 1;
            float frac = x - i0;

            float v0 = LatticeValue(seed, i0);
            float v1 = LatticeValue(seed, i1);

            float fade = frac * frac * (3f - 2f * frac); // smoothstep, C1: 양끝에서 미분 0
            return Mathf.Lerp(v0, v1, fade);
        }

        /// <summary>격자점 i에서의 결정적 난수, −1..1.</summary>
        static float LatticeValue(int seed, int i)
        {
            uint h = Hash32(seed, i);
            return (h / (float)uint.MaxValue) * 2f - 1f;
        }

        /// <summary>정수 (seed, i) 쌍을 32비트로 결합·확산한다(곱셈-xorshift 파이널라이저, murmur3 fmix 계열).</summary>
        static uint Hash32(int seed, int i)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u + (uint)i * 0x85EBCA77u;
                h ^= h >> 15;
                h *= 0xC2B2AE3Du;
                h ^= h >> 13;
                h *= 0x27D4EB2Fu;
                h ^= h >> 16;
                return h;
            }
        }
    }
}
