// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/IntroTopmostRule.cs
// 인트로 창의 최상위(HWND_TOPMOST) 판정(순수) — 질문 화면에서 [변경 내용 보기]로 브라우저를 띄우면 최상위를 내리고, 질문에 답하면 되돌린다.
// 서버 실패 화면의 [관리 패널 열기]·설명서 링크(스펙 2026-10-16 character-app-ui §8-3, 캐릭터 앱 C3)도 같은 규칙 — 다른 창을 띄우기 직전에 OnNotesOpened,
// [다시 시도]·[서버 없이 시작]으로 화면을 떠나면 OnPromptAnswered.
// IntroFlowController가 IntroView.ExternalOpening·결정 때 부르고, 바뀌었을 때만 TransparentApp.SetTopmost로 창에 적용한다(K3 검토).
// EN: Pure topmost rule for the intro window — drop HWND_TOPMOST while the user reads the release notes the prompt opened in
//     the browser (otherwise the browser lands underneath the full-screen intro), restore it once the prompt is answered.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Intro
{
    /// <summary>
    /// 인트로 창 최상위 판정(순수, 단일 스레드). 인트로는 최상위 전체 화면(어둠막 82%)이라 OpenURL로 뜬 브라우저가 그 아래 깔려
    /// "변경 내용을 보고 나서 고르기"가 안 됐다. 링크를 누른 동안만 내리고, 질문에 답하면(어느 버튼이든) 되돌린다.
    /// 질문 화면 전체 동안 내리지 않는 이유 — 인트로는 버튼 밖 클릭을 바탕화면으로 흘려보내므로, 그 클릭을 받은 앱이 위로 올라와 질문을 덮는다.
    /// </summary>
    public sealed class IntroTopmostRule
    {
        bool _lowered;   // 링크로 브라우저를 띄워 최상위를 내려 둔 상태

        /// <summary>지금 최상위여야 하는가.</summary>
        public bool Topmost => !_lowered;

        /// <summary>[변경 내용 보기]를 눌렀다 — 최상위를 내린다. 바뀌었으면 true(호출부가 창에 적용).</summary>
        public bool OnNotesOpened()
        {
            if (_lowered) return false;
            _lowered = true;
            return true;
        }

        /// <summary>질문에 답했다(어느 버튼이든) — 최상위로 되돌린다. 바뀌었으면 true.</summary>
        public bool OnPromptAnswered()
        {
            if (!_lowered) return false;
            _lowered = false;
            return true;
        }
    }
}
