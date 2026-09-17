// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/BlinkTimer.cs
// VRM 캐릭터의 절차적 눈 깜빡임 타이머(순수 상태 기계). VrmDriver가 Bind에서 만들고 ApplyExpressions에서 매 프레임 Step을 불러
// 결과를 "blink" 표정 가중치로 쓴다. UnityEngine 의존은 Mathf·Random.value뿐이라 EditMode 테스트에서 난수를 주입해 검증한다.
// EN: Procedural eye-blink timer for VRM characters (pure state machine: wait → close → open).
//     Created by VrmDriver.Bind and stepped every frame in ApplyExpressions; the returned weight drives the "blink" expression.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>절차적 깜빡임(스펙 §4.3): 간격 평균 2.5s·편차 ±2s(Cubism AutoEyeBlink 계승), 감기 0.06s·뜨기 0.1s. Step은 blink 가중치(0~1)를 돌려준다.</summary>
    public sealed class BlinkTimer
    {
        /// <summary>타이밍 상수(초): 평균 간격·간격 편차·최소 간격·감는 시간·뜨는 시간.</summary>
        public const float MeanSeconds = 2.5f, MaxDeviation = 2f, MinInterval = 0.5f, CloseSeconds = 0.06f, OpenSeconds = 0.1f;
        readonly Func<float> _rand01;   // 0..1 난수원 — 테스트가 주입, 기본은 UnityEngine.Random.value
        float _untilNext, _phaseT; int _phase;   // 0 대기, 1 감기, 2 뜨기

        /// <summary>rand01 = 0..1 난수원(테스트 주입용). null이면 UnityEngine.Random.value — MonoBehaviour 필드 초기화 시점에는 부를 수 없으니 Bind 이후에 생성한다.</summary>
        public BlinkTimer(Func<float> rand01 = null) { _rand01 = rand01 ?? (() => UnityEngine.Random.value); _untilNext = NextInterval(); }

        /// <summary>다음 깜빡임까지의 대기 시간(초)을 뽑는다 — 평균 ± 편차, 하한 MinInterval.</summary>
        float NextInterval() => Mathf.Max(MinInterval, MeanSeconds + (_rand01() * 2f - 1f) * MaxDeviation);

        /// <summary>dt(초)만큼 진행하고 이번 프레임의 눈 감김 가중치(0 = 뜸, 1 = 감음)를 돌려준다. 매 프레임 호출 전제.</summary>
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
