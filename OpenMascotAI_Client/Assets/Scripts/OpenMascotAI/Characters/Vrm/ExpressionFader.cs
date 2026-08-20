using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>감정 표정 크로스페이드(스펙 2026-08-17 §4.1): 이전 1→0, 새 표정 0→1을 0.3초에. 키는 VRM 표정 키 문자열, "" = 없음.</summary>
    public sealed class ExpressionFader
    {
        public const float FadeSeconds = 0.3f;
        public string Current { get; private set; } = "";
        public float CurrentWeight { get; private set; }
        public string Previous { get; private set; } = "";
        public float PreviousWeight { get; private set; }

        public void SetTarget(string key)
        {
            key = key ?? "";
            if (key == Current) return;
            if (!string.IsNullOrEmpty(Current)) { Previous = Current; PreviousWeight = CurrentWeight; }
            Current = key; CurrentWeight = 0f;
        }

        public void Step(float dt)
        {
            float d = dt / FadeSeconds;
            if (!string.IsNullOrEmpty(Current)) CurrentWeight = Mathf.Min(1f, CurrentWeight + d);
            if (!string.IsNullOrEmpty(Previous))
            {
                PreviousWeight = Mathf.Max(0f, PreviousWeight - d);
                if (PreviousWeight <= 0f) Previous = "";
            }
        }
    }
}
