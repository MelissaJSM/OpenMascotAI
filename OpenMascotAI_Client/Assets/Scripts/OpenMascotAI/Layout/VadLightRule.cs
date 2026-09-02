namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 음성 감지 표시등이 어떤 상태를 보일지 정하는 규칙(순수). StatusLights는 출처를 읽어 넘기기만 한다 —
    /// 분기가 MonoBehaviour 안에 있으면 Time·마이크 없이는 검증할 수 없다.
    ///
    /// 우선순위: 모델 없음(Error) &gt; 마이크 꺼짐(Off) &gt; 화자 판정 오류(Error) &gt; 방금 거부(Rejected) &gt; 켜짐.
    /// 마이크 꺼짐이 화자 오류보다 앞서는 이유 — 꺼진 기능의 지난 오류를 빨갛게 켜두면 "지금 고장" 으로 읽힌다.
    /// </summary>
    public static class VadLightRule
    {
        public static StatusLightState Decide(bool vadExists, bool micRunning, bool speakerError,
                                              float rejectUntil, float now)
        {
            if (!vadExists) return StatusLightState.Error;
            if (!micRunning) return StatusLightState.Off;
            if (speakerError) return StatusLightState.Error;
            if (RejectFlash.IsActive(rejectUntil, now)) return StatusLightState.Rejected;
            return StatusLightState.On;
        }
    }
}
