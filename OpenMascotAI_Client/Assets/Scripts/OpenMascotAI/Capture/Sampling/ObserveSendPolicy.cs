using System;

namespace OpenMascotAI.Capture.Sampling
{
    /// <summary>
    /// 리얼톡(화면 관찰) 캡처 여부 판정 — DesktopObserver.Update가 매 프레임 부른다(스펙 2026-09-02 §5-2).
    /// 싼 조건(모드·UI·간격)을 먼저 보고, 전부 통과했을 때만 idleSeconds(P/Invoke)를 부른다.
    /// idleStopSeconds가 0 이하면 유휴 정지를 쓰지 않는다.
    /// 유휴로 거절한 뒤에는 재확인을 1초 뒤로 미룬다(A3, 2026-09-17) — 유휴 300초를 넘긴 뒤에도
    /// sinceLastSend가 계속 minInterval을 넘기므로, 안 그러면 GetLastInputInfo P/Invoke가 매 프레임(60Hz) 영구 실행된다.
    /// 호출자당 인스턴스 하나를 들고 매 프레임 같은 인스턴스로 불러야 스로틀이 유지된다 — DesktopObserver가 필드로 보관.
    /// </summary>
    public sealed class ObserveSendPolicy
    {
        const float IdleRecheckIntervalSec = 1f;

        // float.NegativeInfinity — 첫 호출은 항상 유휴를 조회한다(스로틀 시작 전 상태).
        float _nextIdleCheckAt = float.NegativeInfinity;

        public bool ShouldCapture(
            bool realTalkOn, bool chatting, bool uiBusy, bool hasActiveAnswer, bool processing,
            float sinceLastSend, float minInterval,
            Func<double> idleSeconds, float idleStopSeconds, float now)
        {
            if (!realTalkOn || chatting || uiBusy || hasActiveAnswer || processing) return false;
            if (sinceLastSend < minInterval) return false;
            if (idleStopSeconds > 0f)
            {
                if (now < _nextIdleCheckAt) return false;   // 최근 유휴 판정을 1초 안에 다시 조회하지 않는다
                double idle = idleSeconds != null ? idleSeconds() : 0;
                if (idle >= idleStopSeconds)
                {
                    _nextIdleCheckAt = now + IdleRecheckIntervalSec;
                    return false;
                }
            }
            return true;
        }
    }
}
