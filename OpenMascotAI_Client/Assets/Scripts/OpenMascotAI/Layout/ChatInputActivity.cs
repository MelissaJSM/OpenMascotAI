// ──────────────────────────────────────────────────────────────────────────────
// Layout/ChatInputActivity.cs
// 채팅 입력창을 "조작 중"으로 볼지의 순수 판정(C13) — 글이 있으면 조작 중, 비어 있으면 포커스가 있고 마지막 입력 뒤 10초 안일 때만.
// 보낸 뒤에도 입력창에 포커스를 두게 되면서(다음 말을 바로 치게) 빈 입력창의 포커스만으로 리얼톡 관찰이 계속 쉬거나 입력창 자동 숨김이
// 풀리지 않게 한다. GUI/InputHandler.IsInputText(→ Windows/Watchers/DesktopObserver)와 GUI/Widgets/IconVisibilityController가 쓴다.
// EN: Pure rule for whether the chat input counts as "being used": any text, or focus within 10 s of the last edit. Lets the
//     input keep focus after sending without permanently pausing RealTalk observation or the proximity auto-hide.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>입력창 조작 판정(순수, EditMode 테스트 대상).</summary>
    public static class ChatInputActivity
    {
        /// <summary>비어 있는 입력창에 포커스만 있을 때 조작 중으로 보는 시간(초) — 마지막 입력(글자·포커스 진입) 뒤 이만큼.</summary>
        public const float IdleSeconds = 10f;

        /// <summary>
        /// hasText: 입력창에 글(조합 중 글자 포함)이 있는가. focused: 입력창에 포커스가 있는가. secondsSinceLastEdit: 마지막 입력 뒤 흐른 초.
        /// 글이 있으면 언제나 조작 중 — 쓰다 만 글이 있는 동안에는 관찰이 끼어들지 않는다.
        /// </summary>
        public static bool IsActive(bool focused, bool hasText, float secondsSinceLastEdit)
            => hasText || (focused && secondsSinceLastEdit < IdleSeconds);
    }
}
