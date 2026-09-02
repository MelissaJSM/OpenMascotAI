using System;

namespace OpenMascotAI.Capture.Sampling
{
    /// <summary>
    /// 리얼톡(화면 관찰) 캡처 여부 판정 — DesktopObserver.Update가 매 프레임 부른다(스펙 2026-09-02 §5-2).
    /// 순수 함수: 싼 조건(모드·UI·간격)을 먼저 보고, 전부 통과했을 때만 idleSeconds(P/Invoke)를 한 번 부른다.
    /// idleStopSeconds가 0 이하면 유휴 정지를 쓰지 않는다.
    /// </summary>
    public static class ObserveSendPolicy
    {
        public static bool ShouldCapture(
            bool realTalkOn, bool chatting, bool uiBusy, bool hasActiveAnswer, bool processing,
            float sinceLastSend, float minInterval,
            Func<double> idleSeconds, float idleStopSeconds)
        {
            if (!realTalkOn || chatting || uiBusy || hasActiveAnswer || processing) return false;
            if (sinceLastSend < minInterval) return false;
            if (idleStopSeconds > 0f)
            {
                double idle = idleSeconds != null ? idleSeconds() : 0;
                if (idle >= idleStopSeconds) return false;
            }
            return true;
        }
    }
}
