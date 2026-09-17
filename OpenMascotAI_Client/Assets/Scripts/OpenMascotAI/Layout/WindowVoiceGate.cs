// ──────────────────────────────────────────────────────────────────────────────
// Layout/WindowVoiceGate.cs
// 설정·로그 창이 열려 있는 동안 음성 녹음을 멈춰 두는 판정기 — 처음 연 창에서만 멈추고 마지막 창이 닫힐 때만 재개.
// GUI/SettingsUi/SettingController.Voice가 창 열기/닫기(잠금 포함) 때 OnWindowOpened/OnWindowClosed를 부른다.
// EN: Decides when to pause/resume mic recording around windows — pause on the first window opened, resume
//     only when the last one closes. Called by SettingController.Voice.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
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
        // 창 때문에 녹음을 멈춰 뒀는가 — 창 개수는 세지 않는다
        bool _paused;

        /// <summary>지금 창 때문에 멈춰 둔 상태인가.</summary>
        public bool Paused => _paused;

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
