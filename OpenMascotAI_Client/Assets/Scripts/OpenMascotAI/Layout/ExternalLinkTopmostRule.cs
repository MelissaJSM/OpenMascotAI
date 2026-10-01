// ──────────────────────────────────────────────────────────────────────────────
// Layout/ExternalLinkTopmostRule.cs
// 외부 링크(브라우저·탐색기)를 열 때 메인 창 최상위 판정(순수, K3 후속) — 메인 창은 최상위 전체 화면이라 링크로 연 브라우저가 그 아래 깔렸다.
// 링크를 열면 최상위를 내리고, 설정창이 닫히거나 (한 번 다른 창으로 포커스를 넘긴 뒤) 우리 창에 포커스가 돌아오면 되돌린다.
// 인트로의 IntroTopmostRule과 같은 방식(TransparentApp.Topmost 플래그 + SetWindows). GUI/Widgets/ExternalLinks가 쓴다.
// EN: Pure topmost rule for opening external links from the main window (K3 follow-up): drop HWND_TOPMOST when a link opens,
//     restore it when the settings window closes or focus comes back after having left. Same approach as IntroTopmostRule.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 외부 링크 최상위 판정(단일 스레드). 링크를 누른 순간 우리 창은 아직 포커스를 쥐고 있어서, 그 포커스 알림으로 되돌리면 막 뜬 브라우저가
    /// 다시 깔린다 — 그래서 "한 번 포커스를 잃은 뒤" 돌아온 포커스만 되돌림 신호로 본다.
    /// </summary>
    public sealed class ExternalLinkTopmostRule
    {
        bool _lowered;   // 링크로 최상위를 내려 둔 상태
        bool _sawBlur;   // 내린 뒤 포커스를 한 번 잃었다(브라우저·탐색기가 가져갔다)

        /// <summary>지금 최상위여야 하는가.</summary>
        public bool Topmost => !_lowered;

        /// <summary>외부 링크를 열기 직전 — 최상위를 내린다. 바뀌었으면 true(호출부가 창에 적용). 이미 내려가 있으면 포커스 기록만 새로 시작한다.</summary>
        public bool OnLinkOpened()
        {
            _sawBlur = false;
            if (_lowered) return false;
            _lowered = true;
            return true;
        }

        /// <summary>앱 포커스 변화(OnApplicationFocus). 내려 둔 뒤 포커스를 잃었다가 다시 얻으면 되돌린다 — 바뀌었으면 true.</summary>
        public bool OnFocusChanged(bool focused)
        {
            if (!_lowered) return false;
            if (!focused) { _sawBlur = true; return false; }
            if (!_sawBlur) return false;
            _lowered = false;
            _sawBlur = false;
            return true;
        }

        /// <summary>설정창이 닫혔다 — 내려 둔 최상위를 되돌린다. 바뀌었으면 true.</summary>
        public bool OnSettingsClosed()
        {
            if (!_lowered) return false;
            _lowered = false;
            _sawBlur = false;
            return true;
        }
    }
}
