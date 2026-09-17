// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/ExpressionFader.cs
// VRM 감정 표정 크로스페이드 상태(순수 계산). VrmDriver.SetEmotionKey가 SetTarget으로 목표 키를 정하고,
// ApplyExpressions가 매 프레임 Step 뒤 Current/Previous 가중치를 읽어 표정에 준다.
// EN: Cross-fade state for VRM emotion expressions (pure): SetTarget picks the next key, Step advances weights,
//     and VrmDriver.ApplyExpressions reads Current/Previous each frame.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>감정 표정 크로스페이드(스펙 2026-08-17 §4.1): 이전 1→0, 새 표정 0→1을 0.3초에. 키는 VRM 표정 키 문자열, "" = 없음.</summary>
    public sealed class ExpressionFader
    {
        /// <summary>페이드 길이(초). 들어오는 쪽과 나가는 쪽이 같은 시간을 쓴다.</summary>
        public const float FadeSeconds = 0.3f;
        /// <summary>페이드인 중이거나 완전히 켜진 표정 키. "" = 표정 없음.</summary>
        public string Current { get; private set; } = "";
        /// <summary>Current의 가중치(0..1).</summary>
        public float CurrentWeight { get; private set; }
        /// <summary>페이드아웃 중인 직전 표정 키. 가중치가 0에 닿으면 ""로 돌아간다.</summary>
        public string Previous { get; private set; } = "";
        /// <summary>Previous의 가중치(0..1, 감소 중).</summary>
        public float PreviousWeight { get; private set; }

        /// <summary>새 목표 키를 정한다. 같은 키면 무시. 지금 켜져 있던 표정은 현재 가중치 그대로 Previous로 밀려 페이드아웃을 시작한다.</summary>
        public void SetTarget(string key)
        {
            key = key ?? "";
            if (key == Current) return;
            if (!string.IsNullOrEmpty(Current)) { Previous = Current; PreviousWeight = CurrentWeight; }
            Current = key; CurrentWeight = 0f;
        }

        /// <summary>dt(초)만큼 가중치를 진행한다 — Current는 1까지 올리고 Previous는 0까지 내린 뒤 비운다.</summary>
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
