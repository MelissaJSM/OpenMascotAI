// ──────────────────────────────────────────────────────────────────────────────
// Layout/HideCallbackSlot.cs
// 창 퇴장(Hide) 완료 콜백 보관함 — 정상 퇴장 완료(코루틴)와 외부 SetActive(false)(OnDisable) 두 경로 중 먼저 오는 쪽이
// 콜백을 정확히 1회 가져간다. 정상 완료는 콜백을 먼저 꺼내 두고 비활성화가 **끝난 뒤** 부른다(D33).
// GUI/Window/WindowAnimator가 Hide·Show·OnDisable·퇴장 완료에서 쓴다.
// EN: Holder for a window's hide-completion callback. Whichever path finishes first (normal completion or an external
//     SetActive(false) seen in OnDisable) takes it exactly once; normal completion runs it after deactivation returns.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 퇴장 완료 콜백 한 칸.
    ///
    /// 전에는 퇴장 코루틴이 SetActive(false)를 부르고, 콜백은 그 안에서 불리는 OnDisable이 실행했다.
    /// 그러면 콜백이 **비활성화가 진행 중인 동안** 돌아서, 콜백 안의 SetActive(부모 감정 카드 끄기·창 닫기 메서드)가
    /// "GameObject is already being activated or deactivated." 오류를 냈다(Player.log 3회, D33).
    /// 그래서 정상 완료는 <see cref="Complete"/>가 콜백을 먼저 꺼내 두고 → 비활성화 → 비활성화가 끝난 다음 콜백 순으로 돌린다.
    /// 외부 SetActive(false)로 닫힌 경우만 OnDisable이 <see cref="TakeOnDisable"/>로 가져가 부른다(유실 방지).
    /// </summary>
    public sealed class HideCallbackSlot
    {
        /// <summary>보류 중인 퇴장 완료 콜백 — 없으면 null.</summary>
        Action _pending;

        /// <summary>보류 중인 콜백이 있는가.</summary>
        public bool HasPending => _pending != null;

        /// <summary>Hide가 부른다 — 콜백을 보관한다(이미 있던 콜백은 대체된다: 기존 Hide 재호출 동작).</summary>
        public void Arm(Action onHidden) => _pending = onHidden;

        /// <summary>Show(재열기)가 부른다 — 닫힘이 아니므로 보류 콜백을 버린다.</summary>
        public void Cancel() => _pending = null;

        /// <summary>OnDisable이 부른다 — 외부 SetActive(false)로 닫힌 경우의 콜백을 한 번만 꺼내 준다(없으면 null).</summary>
        public Action TakeOnDisable()
        {
            var pending = _pending;
            _pending = null;
            return pending;
        }

        /// <summary>
        /// 정상 퇴장 완료 — 콜백을 먼저 꺼내 두고(그래야 비활성화 중 OnDisable이 가져가지 못한다) <paramref name="deactivate"/>
        /// (= SetActive(false))를 부른 뒤, 비활성화가 끝난 다음에 콜백을 부른다.
        /// </summary>
        public void Complete(Action deactivate)
        {
            var callback = _pending;
            _pending = null;
            deactivate?.Invoke();
            callback?.Invoke();
        }
    }
}
