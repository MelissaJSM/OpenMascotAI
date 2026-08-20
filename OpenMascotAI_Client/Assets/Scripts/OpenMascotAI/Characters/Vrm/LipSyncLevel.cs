using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>오디오 RMS → aa 가중치(스펙 §4.2). Cubism CubismAudioMouthInput 계승: Gain 2, 평활 시간 0.05s(프레임 무관).</summary>
    public sealed class LipSyncLevel
    {
        public const float Gain = 2f, SmoothSeconds = 0.05f;
        public float Value { get; private set; }

        public void Update(float rms, float dt)
        {
            float target = Mathf.Clamp01(rms * Gain);
            float k = 1f - Mathf.Exp(-Mathf.Max(0f, dt) / SmoothSeconds);
            Value = Mathf.Lerp(Value, target, k);
        }

        public void Reset() => Value = 0f;
    }
}
