// ──────────────────────────────────────────────────────────────────────────────
// GUI/Lock/LockController.Preview.cs
// LockController의 미리보기 조각(-lockpreview — 설명서 그림 lock-screen.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획) — 잠금 상태(Lock.lockingOn)·settings.json·
// 녹음·다른 창은 그대로 두고 잠금 화면(잠금 카드 — 안내·비밀번호 칸·[확인]·[비밀번호를 잊었나요?])만 보였다가 숨긴다. 이미 잠겨 있으면 아무것도 하지 않는다.
// 부르는 곳: GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs(-lockpreview).
// EN: Lock-screen preview partial — shows the lock card without locking (no state, saving, mic or window changes) and hides it again.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using OpenMascotAI.GUI.Window;

namespace OpenMascotAI.GUI.Lock
{
    /// <summary>LockController의 잠금 화면 미리보기 부분(partial).</summary>
    public partial class LockController
    {
        /// <summary>미리보기로 보이는 중(잠금이 아니다) — HidePreview가 이것만 숨긴다.</summary>
        bool _previewing;

        /// <summary>
        /// 잠금 화면만 보인다(잠그지 않는다 — Lock.lockingOn·settings.json·녹음·설정 창은 그대로). 일반 잠금 글(LockText.Locked)과 잠금 본문 보기로 맞추고,
        /// 비밀번호 칸에 포커스를 주지 않는다(입력기를 잡지 않게). 잠금 카드(LockPanel/LockCard)를 돌려준다 — 이미 잠겨 있거나 카드가 없으면 null.
        /// </summary>
        public RectTransform ShowPreview()
        {
            if (Lock.lockingOn) return null;
            var lockPanel = _panelManager != null ? _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel] : null;
            var card = lockPanel != null ? lockPanel.transform.Find("LockCard") as RectTransform : null;
            if (card == null) return null;
            _previewing = true;
            ShowLockView();                      // 복구 확인 보기가 남아 있지 않게(Recovery 조각)
            UpdateLockToggleMessage(false);      // 일반 잠금 글
            SetActiveSafe(unlockAnnouncementObject, false);
            lockPanel.SetActive(true);
            if (lockPanel.TryGetComponent(out WindowAnimator anim)) anim.Show();
            return card;
        }

        /// <summary>미리보기를 숨긴다 — 미리보기로 보인 것이고 그사이 실제로 잠기지 않았을 때만(잠금 해제와 같은 사라지기).</summary>
        public void HidePreview()
        {
            if (!_previewing) return;
            _previewing = false;
            if (Lock.lockingOn) return;
            var lockPanel = _panelManager != null ? _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel] : null;
            if (lockPanel == null) return;
            if (lockPanel.TryGetComponent(out WindowAnimator anim)) anim.Hide();
            else lockPanel.SetActive(false);
        }
    }
}
