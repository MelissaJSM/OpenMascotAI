// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/TimedLease.cs
// 시한부 잠금(순수 — 시각을 받는다, 캐릭터 앱 C3 검토 후속 I1) — 잡은 쪽이 다 쓰면 놓고(Release), 놓지 못하고 버려져도(코루틴이 오브젝트 꺼짐·씬 바뀜으로 끊기면
// Unity는 finally를 돌리지 않는다) 정한 때가 지나면 저절로 풀린다. 오래 걸리는 일은 단계마다 다시 잡아 끝을 늘린다(Hold).
// Server/ControlPanelFinder가 둘을 쓴다 — 배경 찾기의 차례(Busy — 서버 연결 탭·켜는 중 화면의 5초 간격 찾기를 겹쳐 띄우지 않게)와 [관리 패널 열기] 처리 중
// (Opening — 누른 것을 배경 찾기 때문에 버리지 않게, 열기는 한 번에 하나). EditMode TimedLeaseTests.
// EN: Pure time-boxed lock — released explicitly, or by itself once its deadline passes (an abandoned coroutine never runs its finally).
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Intro
{
    /// <summary>시한부 잠금 — 값 형식이라 필드로 두고 그 자리에서 고친다(복사본을 고치면 원본은 그대로다).</summary>
    public struct TimedLease
    {
        double _until;   // 풀리는 시각(부르는 쪽 시계 — Time.realtimeSinceStartup 등). 0값은 잡히지 않음.

        /// <summary>now에 잡혀 있는가.</summary>
        public bool IsHeld(double now) => now < _until;

        /// <summary>지금부터 seconds 동안 잡는다 — 이미 잡혀 있으면 끝을 now + seconds로 옮긴다(단계마다 다시 잡아 늘린다).</summary>
        public void Hold(double now, double seconds) => _until = now + seconds;

        /// <summary>바로 놓는다.</summary>
        public void Release() => _until = 0;
    }
}
