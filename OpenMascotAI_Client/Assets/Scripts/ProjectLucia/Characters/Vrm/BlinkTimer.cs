using System;
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>절차적 깜빡임(스펙 §4.3): 간격 평균 2.5s·편차 ±2s(Cubism AutoEyeBlink 계승), 감기 0.06s·뜨기 0.1s. Step은 blink 가중치(0~1)를 돌려준다.</summary>
    public sealed class BlinkTimer
    {
        public const float MeanSeconds = 2.5f, MaxDeviation = 2f, MinInterval = 0.5f, CloseSeconds = 0.06f, OpenSeconds = 0.1f;
        readonly Func<float> _rand01;
        float _untilNext, _phaseT; int _phase;   // 0 대기, 1 감기, 2 뜨기

        public BlinkTimer(Func<float> rand01 = null) { _rand01 = rand01 ?? (() => UnityEngine.Random.value); _untilNext = NextInterval(); }

        float NextInterval() => Mathf.Max(MinInterval, MeanSeconds + (_rand01() * 2f - 1f) * MaxDeviation);

        public float Step(float dt)
        {
            switch (_phase)
            {
                case 0:
                    _untilNext -= dt;
                    if (_untilNext > 0f) return 0f;
                    _phase = 1; _phaseT = 0f; return 0f;
                case 1:
                    _phaseT += dt;
                    if (_phaseT < CloseSeconds) return _phaseT / CloseSeconds;
                    _phase = 2; _phaseT = 0f; return 1f;
                default:
                    _phaseT += dt;
                    if (_phaseT < OpenSeconds) return 1f - _phaseT / OpenSeconds;
                    _phase = 0; _untilNext = NextInterval(); return 0f;
            }
        }
    }
}
