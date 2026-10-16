// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/ServerWarmupWait.cs
// 서버 준비 대기 판정(순수, D21·K3 검토) — 준비 중(503 warming_up)을 본 뒤의 재확인 결과마다 계속 기다릴지·진행할지·실패할지 정한다.
// 준비 중 사이의 일시 실패(시간 초과 등)는 연속 TransientFailureMax회까지 참고, 상태 문구는 보이는 초가 바뀔 때만 갱신하게 알려 준다.
// EN: Pure decision for the intro's server warm-up wait — tolerates a couple of transient /health failures (timeouts while the
//     server loads models) between 503 warming_up replies, and tells the caller when the shown elapsed second changes.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Intro
{
    /// <summary>서버 준비 대기 재확인 한 번의 판정. 0값은 실패 — 초기화 안 된 값이 계속 기다림·준비됨으로 읽히지 않게.</summary>
    public enum WarmupVerdict { Failed, NotReady, KeepWaiting, Ready }

    /// <summary>
    /// 서버 준비 대기(인트로 ServerHealth 단계). 첫 결과가 준비 중(503)이거나, 응답이 없어도 이 컴퓨터의 관리 패널이 '켜는 중'일 때 만든다(원인이 Starting —
    /// IntroFlowController.WaitForServer). 그 밖의 첫 실패는 기다리지 않고 바로 원인 화면이다(C3 검토 후속 — 옛 설명은 503만 말했다).
    /// </summary>
    public sealed class ServerWarmupWait
    {
        /// <summary>준비 중 사이에 끼는 일시 실패를 이만큼 연달아까지는 참는다 — 모델을 올리는 동안 3초 시간 초과가 한두 번 날 수 있다.</summary>
        public const int TransientFailureMax = 2;

        int _failureStreak;
        int _shownSec = -1;

        /// <summary>
        /// 재확인 한 번의 결과로 다음 할 일을 정한다. elapsedSec = 준비 중을 처음 본 뒤 지난 시간.
        /// 준비됨이면 Ready(시간이 지났어도), 준비 중이면 연속 실패를 지우고 계속 기다림, 실패는 연속 TransientFailureMax회를 넘으면 Failed.
        /// 기다리기로 한 경우에도 HealthWarmupMaxSec을 넘겼으면 NotReady.
        /// </summary>
        public WarmupVerdict Observe(ServerHealthStatus status, float elapsedSec) => Observe(status, elapsedSec, panelStarting: false);

        /// <summary>
        /// panelStarting = 이 컴퓨터의 관리 패널이 지금 '켜는 중'이라고 했다(스펙 2026-10-16 character-app-ui §8-2 L3) — 서버가 포트를 열기 전의 연결 실패는
        /// 정상이라 실패로 세지 않고 준비 중처럼 기다린다(응답이 온 다른 실패 — 다른 프로그램의 응답 등 — 는 그대로 센다).
        /// </summary>
        public WarmupVerdict Observe(ServerHealthStatus status, float elapsedSec, bool panelStarting)
        {
            if (status == ServerHealthStatus.Ready) return WarmupVerdict.Ready;
            if (status == ServerHealthStatus.WarmingUp || (panelStarting && IntroFlowModel.IsTransportFailure(status))) _failureStreak = 0;
            else if (++_failureStreak > TransientFailureMax) return WarmupVerdict.Failed;
            return elapsedSec >= IntroFlowModel.HealthWarmupMaxSec ? WarmupVerdict.NotReady : WarmupVerdict.KeepWaiting;
        }

        /// <summary>상태 문구에 보일 경과 초(내림)가 바뀌었을 때만 true — 매 프레임 문구를 다시 만들지 않게.</summary>
        public bool TakeSecondChange(float elapsedSec, out int wholeSec)
        {
            wholeSec = elapsedSec <= 0f ? 0 : (int)elapsedSec;
            if (wholeSec == _shownSec) return false;
            _shownSec = wholeSec;
            return true;
        }
    }
}
