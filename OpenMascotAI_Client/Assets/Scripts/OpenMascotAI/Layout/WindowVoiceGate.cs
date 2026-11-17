// ──────────────────────────────────────────────────────────────────────────────
// Layout/WindowVoiceGate.cs
// 설정·로그 창이 열려 있는 동안 음성 녹음을 멈춰 두는 판정기 — 처음 연 창에서만 멈추고 마지막 창이 닫힐 때만 재개.
// GUI/SettingsUi/SettingController.Voice가 창 열기/닫기(잠금 포함) 때 OnWindowOpened/OnWindowClosed를 부른다.
// EN: Decides when to pause/resume mic recording around windows — pause on the first window opened, resume
//     only when the last one closes. Called by SettingController.Voice.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>재접속·시작 복원이 마이크를 켜 달라고 할 때 할 일(<see cref="WindowVoiceGate.MicOnRequest"/>).</summary>
    public enum MicOnAction
    {
        /// <summary>이미 켜져 있다 — 아무것도 하지 않는다(토글 API라 또 누르면 꺼진다).</summary>
        None,
        /// <summary>창 때문에 녹음을 멈춰 둔 동안이다 — 지금 켜지 않고 마지막 창이 닫힐 때 재개되게 기억만 한다.</summary>
        ResumeOnClose,
        /// <summary>지금 켠다.</summary>
        StartNow,
    }

    /// <summary>
    /// 창이 열려 있는 동안 음성 녹음을 멈춰 두기 위한 판정기.
    ///
    /// 설정·로그 창을 동시에 열 수 있게 되면서 "열면 멈추고 닫으면 재개"를 그대로 쓰면
    /// 어긋난다. 두 번째 창을 열 때 또 멈추면 '원래 녹음 중이었는지' 기억이 덮여 지워지고,
    /// 첫 창을 닫을 때 재개하면 아직 창이 남았는데 녹음이 되살아난다.
    ///
    /// 그래서 **처음 열린 창에서만 멈추고, 마지막 창이 닫힐 때만 재개**한다.
    /// 창 개수를 세지 않는 이유: 같은 창을 두 번 여는 등으로 셈이 어긋나면 녹음이 영영
    /// 멈춘 채 남는다. '멈춰 뒀는가' 한 가지만 기억하고, 남은 창 여부는 호출부가 알려준다.
    /// </summary>
    public sealed class WindowVoiceGate
    {
        /// <summary>
        /// 창을 열어 마이크·리얼톡이 쉬게 됐을 때 실행 동안 한 번 띄우는 안내(번역 키 — 점검 2026-11-17 K-11). 쓰는 곳에서 Loc.T로 번역한다. 사람 이름은 넣지 않는다.
        /// </summary>
        public const string PausedNotice = "설정·대화 기록 창이 열려 있는 동안 마이크와 리얼톡은 쉬어요. 창을 닫으면 다시 이어져요.";   // loc-key

        // 창 때문에 녹음을 멈춰 뒀는가 — 창 개수는 세지 않는다
        bool _paused;
        // 마지막 창이 닫힐 때 마이크를 다시 켤지(재개 기억) — 창을 열 때 녹음 중이었거나, 재접속 복원이 닫힐 때로 맡겨 뒀다
        bool _resume;

        /// <summary>지금 창 때문에 멈춰 둔 상태인가.</summary>
        public bool Paused => _paused;

        /// <summary>마지막 창이 닫힐 때 마이크를 다시 켤 기억이 있는가.</summary>
        public bool ResumeRemembered => _resume;

        /// <summary>재개 기억을 세우거나 지운다 — 창을 열 때 녹음 중이었는지(SettingController.VoiceRecordChecking), 복원이 닫힐 때로 맡김(RequestMicOn).</summary>
        public void RememberResume(bool on) => _resume = on;

        /// <summary>
        /// 창이 열린 동안 사용자가 마이크를 직접 켜거나 껐다(트레이·캐릭터 메뉴) — 그 선택이 이기므로 재개 기억을 버린다.
        /// 안 버리면 트레이로 켰다 끈 마이크가 창을 닫을 때 도로 켜진다(K2 검토 후속).
        /// </summary>
        public void ForgetResume() => _resume = false;

        /// <summary>마지막 창이 닫힐 때 — 재개할지(<see cref="ShouldResumeOnClose"/>) 정하고 기억은 어느 쪽이든 비운다.</summary>
        public bool TakeResumeOnClose(bool micRunning)
        {
            bool resume = ShouldResumeOnClose(_resume, micRunning);
            _resume = false;
            return resume;
        }

        /// <summary>
        /// 재접속·시작 복원(D27)이 마이크를 켜 달라고 할 때 — 이미 켜져 있으면 아무것도 하지 않는다(창이 열린 동안 트레이로 켠 마이크에
        /// 재개 기억을 세우면 창을 닫을 때 토글로 도로 꺼진다). 꺼져 있으면 창이 열린 동안은 닫힐 때 재개, 아니면 지금 켠다.
        /// </summary>
        public static MicOnAction MicOnRequest(bool gatePaused, bool micRunning)
            => micRunning ? MicOnAction.None : gatePaused ? MicOnAction.ResumeOnClose : MicOnAction.StartNow;

        /// <summary>
        /// 마지막 창이 닫힐 때 마이크를 다시 켤지 — 재개 기억(창 때문에 멈춰 뒀거나 복원이 맡겨 둔 것)이 있고 지금 꺼져 있을 때만.
        /// 토글 API라 이미 켜진 것을 누르면 꺼진다: 복원이 창이 열린 동안 재개 기억을 세운 뒤 그 사이 트레이로 켰으면 그대로 둔다(K2 재검토 3).
        /// </summary>
        public static bool ShouldResumeOnClose(bool resumeRemembered, bool micRunning) => resumeRemembered && !micRunning;

        /// <summary>창이 열렸다. 실제로 녹음을 멈춰야 하면 true(= 처음 열린 창).</summary>
        public bool OnWindowOpened()
        {
            if (_paused) return false;
            _paused = true;
            return true;
        }

        /// <summary>
        /// 창이 닫혔다. 실제로 녹음을 재개해야 하면 true(= 마지막 창이었다).
        /// </summary>
        /// <param name="anyStillOpen">닫은 뒤에도 남아 있는 창이 있는지.</param>
        public bool OnWindowClosed(bool anyStillOpen)
        {
            if (anyStillOpen || !_paused) return false;
            _paused = false;
            return true;
        }
    }
}
