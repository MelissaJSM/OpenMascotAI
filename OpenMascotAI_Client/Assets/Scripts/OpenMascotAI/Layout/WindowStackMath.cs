// ──────────────────────────────────────────────────────────────────────────────
// Layout/WindowStackMath.cs
// 창을 팝업 딤·잠금 경계 바로 아래로 올릴 때의 형제 인덱스 계산 — SetSiblingIndex의 제거-후-삽입 규칙 보정. 순수.
// GUI/Window/DraggableWindow가 창을 앞으로 가져올 때 부른다.
// EN: Pure sibling-index math for raising a window just below the popup/lock boundary, compensating for
//     SetSiblingIndex's remove-then-insert semantics. Called by DraggableWindow.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>창 겹침 순서 계산 — 한 캔버스 안에서는 형제 순서가 곧 그리기 순서다.</summary>
    public static class WindowStackMath
    {
        /// <summary>
        /// 창을 경계(팝업 딤·잠금) 바로 아래로 올릴 때 SetSiblingIndex에 넘길 값.
        ///
        /// SetSiblingIndex는 **제거한 뒤** 최종 인덱스가 i가 되도록 삽입한다. 창이 경계보다
        /// 아래에서 출발하면 제거 시점에 경계가 한 칸 내려오므로, 경계 인덱스를 그대로
        /// 넘기면 창이 경계 "위"로 올라가 버린다 — 그래서 boundary-1이 정답이다.
        /// 경계보다 위에서 출발하는 비정상 상태에서는 제거가 경계를 움직이지 않으므로
        /// boundary를 그대로 쓴다.
        /// </summary>
        public static int IndexBelowBoundary(int current, int boundary) =>
            current < boundary ? boundary - 1 : boundary;
    }
}
