using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// Esc로 무엇을 닫을지(C13) — 맨 위 창(설정·로그·매핑)을 먼저, 창이 없으면 말풍선. 메뉴·확인 패널·잠금·팝업처럼
    /// Esc를 스스로 처리하는 것이 떠 있으면 손대지 않는다(같은 Esc로 두 개가 닫히지 않게).
    /// </summary>
    public class EscapeCloseRuleTests
    {
        static readonly EscapeWindow[] None = new EscapeWindow[0];

        [Test]
        public void TopmostOpenWindow_Wins()
        {
            var windows = new[]
            {
                new EscapeWindow(1, open: true, order: 5),
                new EscapeWindow(2, open: true, order: 9),
                new EscapeWindow(3, open: false, order: 12),
            };
            var t = EscapeCloseRule.Decide(false, false, false, windows, balloonOpen: true);
            Assert.AreEqual(EscapeTargetKind.Window, t.Kind);
            Assert.AreEqual(2, t.WindowId, "닫힌 창(3)은 순서가 높아도 대상이 아니다");
        }

        [Test]
        public void NoWindow_ClosesTheBalloon()
        {
            var t = EscapeCloseRule.Decide(false, false, false, new[] { new EscapeWindow(1, false, 3) }, balloonOpen: true);
            Assert.AreEqual(EscapeTargetKind.Balloon, t.Kind);
        }

        [Test]
        public void NothingOpen_DoesNothing()
        {
            Assert.AreEqual(EscapeTargetKind.None, EscapeCloseRule.Decide(false, false, false, None, false).Kind);
            Assert.AreEqual(EscapeTargetKind.None, EscapeCloseRule.Decide(false, false, false, null, false).Kind);
        }

        [Test]
        public void OverlayThatOwnsEscape_BlocksEverything()
        {
            var windows = new[] { new EscapeWindow(1, true, 1) };
            Assert.AreEqual(EscapeTargetKind.None, EscapeCloseRule.Decide(true, true, true, windows, true).Kind,
                "메뉴·자비스 확인·잠금·캡처 선택·펼친 드롭다운이 떠 있으면 그쪽이 Esc를 처리한다(가이드·팝업보다 먼저)");
        }

        [Test]
        public void GuideViewer_ClosesFirst_AboveEverythingElse()
        {
            // 가이드 뷰어는 캔버스 맨 끝 레이어(팝업·창보다 위)인데 Esc를 스스로 받지 않는다 — 라우터가 ✕와 같은 경로로 닫는다.
            var windows = new[] { new EscapeWindow(1, true, 1) };
            var t = EscapeCloseRule.Decide(false, guideOpen: true, popupOpen: true, windows, balloonOpen: true);
            Assert.AreEqual(EscapeTargetKind.Guide, t.Kind);
        }

        [Test]
        public void Popup_ClosesBeforeWindows()
        {
            // Dimmers 팝업(캐릭터 알림·초기화 확인 등)은 창보다 위에 그려지고 Esc를 스스로 받지 않는다 — 그 팝업의 ✕(취소)로 닫는다.
            var windows = new[] { new EscapeWindow(1, true, 1) };
            var t = EscapeCloseRule.Decide(false, guideOpen: false, popupOpen: true, windows, balloonOpen: true);
            Assert.AreEqual(EscapeTargetKind.Popup, t.Kind, "창은 그다음 Esc에 닫힌다");
        }
    }
}
