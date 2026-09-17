// ──────────────────────────────────────────────────────────────────────────────
// Layout/CharacterMenuGate.cs
// 캐릭터 우클릭 → 컨텍스트 메뉴 열기 판정(순수). Live2D/CharacterContextMenuController가 입력 상태를 넘겨 묻는다.
// EN: Pure gate deciding whether a right-click on the character opens the context menu; queried by
//     CharacterContextMenuController with the current pointer/UI state.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 캐릭터 우클릭으로 컨텍스트 메뉴를 열지 판정. Unity 입력에서 분리해 테스트한다.
    /// </summary>
    public static class CharacterMenuGate
    {
        /// <summary>네 조건이 모두 만족될 때만 메뉴를 연다.</summary>
        /// <param name="overUi">커서가 앱 UI 위 — 설정창·팝업 위에서는 열지 않는다.</param>
        /// <param name="onCharacter">커서가 캐릭터 실루엣 위 — 투명 여백은 바탕화면 몫이다.</param>
        /// <param name="pressing">좌클릭으로 캐릭터를 누르는/끄는 중 — 옮기던 도중 우클릭이 끼어들면
        /// 드래그가 끊기고 의도치 않은 위치에서 메뉴가 뜬다.</param>
        /// <param name="menuOpen">이미 메뉴가 떠 있음 — 닫는 것은 메뉴 자신의 몫이라 여기서 열지 않는다.</param>
        public static bool ShouldOpen(bool overUi, bool onCharacter, bool pressing, bool menuOpen)
            => !overUi && onCharacter && !pressing && !menuOpen;
    }
}
