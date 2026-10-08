// ──────────────────────────────────────────────────────────────────────────────
// Settings/ChatInputModeModel.cs
// 설정 "입력창 표시"(chat.iconFade, 드롭다운 인덱스)의 값 정의와 범위 정화 — 순수.
// 0 항상 표시 · 1 근접 시 표시 · 2 숨김(목소리로만). 숨김은 예전 "키보드 입력" 토글을 끈 것과 같다(스키마 v6에서 합침).
// IconVisibilityController(표시)·InputHandler(전송 판정)·HotkeyActionRouter(입력창 열기)·ChatSettings(정화)가 쓴다.
// EN: Pure model for the "input box" dropdown (chat.iconFade): 0 always, 1 when near, 2 hidden (voice only — the old
//     "keyboard input" toggle folded in at schema v6).
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Settings
{
    /// <summary>입력창 표시 방식(드롭다운 인덱스).</summary>
    public static class ChatInputModeModel
    {
        /// <summary>입력창 항상 표시.</summary>
        public const int Always = 0;
        /// <summary>마우스가 캐릭터 근처에 있을 때만 표시.</summary>
        public const int Near = 1;
        /// <summary>입력창 숨김 — 입력창이 사라지고 Enter로도 보낼 수 없다(목소리로만 대화).</summary>
        public const int Hidden = 2;
        /// <summary>기본값(근접 시 표시).</summary>
        public const int Default = Near;

        /// <summary>범위 밖(손으로 고친 값)은 기본값 — 모르는 값으로 입력창이 숨어 버리지 않게.</summary>
        public static int Clamp(int v) => v < Always || v > Hidden ? Default : v;

        /// <summary>입력창을 숨기는 값인가.</summary>
        public static bool IsHidden(int v) => Clamp(v) == Hidden;
    }
}
