// ──────────────────────────────────────────────────────────────────────────────
// Layout/VadLightRule.cs
// 음성 감지(VAD) 상태등 판정 규칙 — 모델 존재·마이크 동작·마이크 장치 고장·화자 오류·거부 점등을 우선순위대로 사유(VadLightReason) 하나로
// 접고, 그 사유에서 StatusLightState를 낸다. 사유는 호버 라벨(C6, StatusLightLabels)이 쓴다. 순수.
// GUI/Widgets/StatusLights가 RuntimeState 값을 매 프레임 넘겨 묻는다.
// EN: Pure priority rule turning VAD-model presence, mic state, speaker-verification error and the reject
//     flash into one reason (used by the hover label, C6) and the light state derived from it. Queried each frame by StatusLights.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>음성 감지 표시등이 그 색인 이유 — 호버 라벨("음성 입력: 듣는 중" 등)이 이것으로 문구를 고른다.</summary>
    public enum VadLightReason
    {
        /// <summary>음성 감지(VAD) 모델이 없다.</summary>
        NoModel,
        /// <summary>마이크가 끊겼거나 열리지 않아 멈췄다(D30).</summary>
        MicFault,
        /// <summary>마이크가 꺼져 있다.</summary>
        Off,
        /// <summary>화자 판정 오류(서버 화자 모델).</summary>
        SpeakerError,
        /// <summary>방금 등록되지 않은 목소리를 걸렀다(잠깐만).</summary>
        Rejected,
        /// <summary>듣는 중.</summary>
        Listening,
    }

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
            => Light(Reason(vadExists, micRunning, micFault, speakerError, rejectUntil, now));

        /// <summary>표시등이 그 색인 이유 — Decide와 같은 우선순위(색은 Light(사유)).</summary>
        public static VadLightReason Reason(bool vadExists, bool micRunning, bool micFault, bool speakerError,
                                            float rejectUntil, float now)
        {
            if (!vadExists) return VadLightReason.NoModel;
            if (!micRunning) return micFault ? VadLightReason.MicFault : VadLightReason.Off;
            if (speakerError) return VadLightReason.SpeakerError;
            if (RejectFlash.IsActive(rejectUntil, now)) return VadLightReason.Rejected;
            return VadLightReason.Listening;
        }

        /// <summary>사유 → 상태등 색 상태.</summary>
        public static StatusLightState Light(VadLightReason reason) => reason switch
        {
            VadLightReason.Off => StatusLightState.Off,
            VadLightReason.Rejected => StatusLightState.Rejected,
            VadLightReason.Listening => StatusLightState.On,
            _ => StatusLightState.Error,   // NoModel·MicFault·SpeakerError
        };
    }
}
