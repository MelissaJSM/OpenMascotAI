// ──────────────────────────────────────────────────────────────────────────────
// Layout/VadLightRule.cs
// 음성 감지(VAD) 상태등 판정 규칙 — 모델 존재·마이크 동작·마이크 장치 고장·화자 오류·거부 점등을 우선순위대로 StatusLightState 하나로 접는다. 순수.
// GUI/Widgets/StatusLights가 RuntimeState 값을 매 프레임 넘겨 묻는다.
// EN: Pure priority rule turning VAD-model presence, mic state, speaker-verification error and the reject
//     flash into one StatusLightState. Queried each frame by the StatusLights widget from RuntimeState.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 음성 감지 표시등이 어떤 상태를 보일지 정하는 규칙(순수). StatusLights는 출처를 읽어 넘기기만 한다 —
    /// 분기가 MonoBehaviour 안에 있으면 Time·마이크 없이는 검증할 수 없다.
    ///
    /// 우선순위: 모델 없음(Error) &gt; 마이크 꺼짐(장치 고장이면 Error, 아니면 Off) &gt; 화자 판정 오류(Error) &gt; 방금 거부(Rejected) &gt; 켜짐.
    /// 마이크 꺼짐이 화자 오류보다 앞서는 이유 — 꺼진 기능의 지난 오류를 빨갛게 켜두면 "지금 고장" 으로 읽힌다.
    /// 장치 고장(헤드셋 분리·마이크를 열지 못함, D30)은 지금 실제로 고장이므로 꺼진 상태에서도 빨갛게 보인다 — 회색이면 그냥 꺼 둔 것으로 읽힌다.
    /// </summary>
    public static class VadLightRule
    {
        /// <summary>장치 고장 표식 없이 판정(아래 오버로드의 micFault = false).</summary>
        public static StatusLightState Decide(bool vadExists, bool micRunning, bool speakerError,
                                              float rejectUntil, float now)
            => Decide(vadExists, micRunning, false, speakerError, rejectUntil, now);

        /// <summary>클래스 설명의 우선순위대로 판정. micFault = 마이크가 끊겼거나 열리지 않아 멈춘 상태(RuntimeState.MicFault),
        /// rejectUntil/now는 RejectFlash 규약(realtimeSinceStartup 초).</summary>
        public static StatusLightState Decide(bool vadExists, bool micRunning, bool micFault, bool speakerError,
                                              float rejectUntil, float now)
        {
            if (!vadExists) return StatusLightState.Error;
            if (!micRunning) return micFault ? StatusLightState.Error : StatusLightState.Off;
            if (speakerError) return StatusLightState.Error;
            if (RejectFlash.IsActive(rejectUntil, now)) return StatusLightState.Rejected;
            return StatusLightState.On;
        }
    }
}
