// ──────────────────────────────────────────────────────────────────────────────
// Capture/Sampling/ObserveSendPolicy.cs
// 리얼톡 화면 관찰에서 "이번 프레임에 캡처해 보낼 것인가"를 정하는 순수 판정기(모드·UI 상태·최소 간격·유휴 정지, 유휴 재확인 스로틀).
// DesktopObserver가 인스턴스 하나를 들고 매 프레임 ShouldCapture를 부른다. EditMode 테스트 대상.
// EN: Pure per-frame gate for RealTalk screen capture (mode/UI/interval/idle-stop with a 1 s idle re-check throttle);
//     one instance per DesktopObserver.
// ──────────────────────────────────────────────────────────────────────────────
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
        const float IdleRecheckIntervalSec = 1f;   // 유휴로 거절한 뒤 다음 GetLastInputInfo 조회까지 미루는 시간(초)

        // float.NegativeInfinity — 첫 호출은 항상 유휴를 조회한다(스로틀 시작 전 상태).
        float _nextIdleCheckAt = float.NegativeInfinity;

        /// <summary>
        /// 캡처해도 되는가. 싼 조건부터 차례로 보고 마지막에만 idleSeconds()를 부른다.
        /// realTalkOn/chatting/uiBusy/hasActiveAnswer/processing: 모드·UI·응답 상태(하나라도 막히면 false).
        /// sinceLastSend/minInterval: 마지막 전송 뒤 경과·최소 간격(초). idleSeconds: 사용자 마지막 입력 뒤 경과(P/Invoke, null 허용).
        /// idleStopSeconds: 이 이상 유휴면 정지(0 이하 = 사용 안 함). now: 스로틀 기준 시각(초, 단조 증가).
        /// </summary>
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
