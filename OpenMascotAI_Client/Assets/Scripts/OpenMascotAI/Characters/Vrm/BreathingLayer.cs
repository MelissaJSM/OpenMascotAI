using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>
    /// 절차적 호흡·체중 이동. 모션 클립과 무관하게 매 프레임 얹혀 "정지 느낌"을 없애는 층이다 —
    /// 클립이 하나도 없어도 캐릭터가 살아 있어 보이게 하는 것이 목적.
    ///
    /// 곡선은 대칭 사인파가 아니라 들숨이 빠르고 날숨이 느린 비대칭 곡선이다(실제 호흡의 리듬).
    /// 진폭은 과거 실측(±1~2°는 실모델에서 거의 안 보임)에 따라 올려 잡았다.
    ///
    /// <b>발 고정(2026-08-22)</b>: 예전엔 힙(루트) 위치를 상하 bob하고 힙 요/롤로 체중을 옮겼는데, 힙은 다리의 부모라 발까지 함께
    /// 떠올랐다 내려가 "공중에 떠서 부유하는" 모습이 됐다. 이제 호흡은 가슴 피치 + 척추 피치 + 어깨 들썩임, 체중 이동은 척추 요/롤로만
    /// 표현하고 힙은 위치·회전 모두 건드리지 않는다.
    /// </summary>
    public sealed class BreathingLayer
    {
        public const float BreathHz = 0.25f, ChestAmpDeg = 3f, SpineAmpDeg = 1.2f, ShoulderLiftAmpDeg = 1.2f, SwayYawAmp = 2.5f, SwayRollAmp = 1.8f, SwayHz = 0.07f;

        /// <summary>주기 중 들숨이 차지하는 비율. 0.4 = 들숨 40%·날숨 60%.</summary>
        public const float InhaleRatio = 0.4f;

        /// <summary>모션이 완전히 전개됐을 때의 호흡 배율. 0이면 모션 중 호흡이 사라져 오히려 뻣뻣해진다.</summary>
        public const float MotionDamp = 0.35f;

        public readonly struct Sampled
        {
            public readonly float ChestPitchDeg, SpinePitchDeg, ShoulderLiftDeg, SwayYawDeg, SwayRollDeg;
            public Sampled(float chest, float spine, float shoulder, float yaw, float roll)
            { ChestPitchDeg = chest; SpinePitchDeg = spine; ShoulderLiftDeg = shoulder; SwayYawDeg = yaw; SwayRollDeg = roll; }
        }

        /// <summary>위상 p∈[0,1) → −1..1. p=0이 날숨 끝(최소), p=InhaleRatio가 들숨 끝(최대). 주기 경계에서 연속.</summary>
        public static float BreathCurve(float p)
        {
            p -= Mathf.Floor(p);
            if (p < InhaleRatio)
                return Mathf.Sin(Mathf.PI * (p / InhaleRatio) - Mathf.PI * 0.5f);   // −1 → 1
            return Mathf.Cos(Mathf.PI * ((p - InhaleRatio) / (1f - InhaleRatio)));   // 1 → −1
        }

        /// <summary>모션 가중치(0..1)에 따른 호흡 배율 — 모션이 클수록 호흡을 줄여 이중 흔들림을 막는다.</summary>
        public static float ScaleForMotionWeight(float motionWeight)
            => Mathf.Lerp(1f, MotionDamp, Mathf.Clamp01(motionWeight));

        public Sampled Sample(float time)
        {
            float breath = BreathCurve(time * BreathHz);
            float sway = 2f * Mathf.PI * SwayHz * time;
            return new Sampled(ChestAmpDeg * breath, SpineAmpDeg * breath, ShoulderLiftAmpDeg * breath,
                               SwayYawAmp * Mathf.Sin(sway), SwayRollAmp * Mathf.Sin(sway * 0.7f + 1f));
        }
    }
}
