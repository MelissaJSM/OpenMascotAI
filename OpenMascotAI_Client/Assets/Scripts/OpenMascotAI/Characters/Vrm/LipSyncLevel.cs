// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/LipSyncLevel.cs
// VRM 립싱크 입 벌림 값(순수 계산). VrmDriver.ApplyExpressions가 TTS AudioSource의 RMS를 재서 매 프레임 Update에 넣고
// Value를 "aa" 표정 가중치로 쓴다.
// EN: Smoothed mouth-open level for VRM lip sync (pure): audio RMS × gain, exponentially smoothed.
//     VrmDriver.ApplyExpressions feeds it each frame and writes Value to the "aa" expression.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>오디오 RMS → aa 가중치(스펙 §4.2). Cubism CubismAudioMouthInput 계승: Gain 2, 평활 시간 0.05s(프레임 무관).</summary>
    public sealed class LipSyncLevel
    {
        /// <summary>RMS 배율과 지수 평활 시정수(초).</summary>
        public const float Gain = 2f, SmoothSeconds = 0.05f;
        /// <summary>평활된 입 벌림 가중치(0..1).</summary>
        public float Value { get; private set; }

        /// <summary>이번 프레임 RMS(0..1 근방)를 반영한다. 프레임률과 무관하게 SmoothSeconds 시정수로 수렴한다.</summary>
        public void Update(float rms, float dt)
        {
            float target = Mathf.Clamp01(rms * Gain);
            float k = 1f - Mathf.Exp(-Mathf.Max(0f, dt) / SmoothSeconds);
            Value = Mathf.Lerp(Value, target, k);
        }

        /// <summary>입을 즉시 닫는다(재생 중단 등).</summary>
        public void Reset() => Value = 0f;
    }
}
