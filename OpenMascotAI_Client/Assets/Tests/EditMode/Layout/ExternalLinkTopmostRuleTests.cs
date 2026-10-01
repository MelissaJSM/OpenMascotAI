using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 외부 링크를 열 때의 최상위 판정(K3 후속) — 최상위 전체 화면 창이라 브라우저·탐색기가 그 아래 깔렸다.
    /// 링크를 열면 내리고, 설정창이 닫히거나 (한 번 다른 창으로 갔다가) 포커스가 돌아오면 되돌린다.
    /// </summary>
    public class ExternalLinkTopmostRuleTests
    {
        [Test]
        public void StartsTopmost()
            => Assert.IsTrue(new ExternalLinkTopmostRule().Topmost);

        [Test]
        public void OpeningALink_Lowers()
        {
            var r = new ExternalLinkTopmostRule();
            Assert.IsTrue(r.OnLinkOpened(), "바뀌었으면 true — 호출부가 창에 적용");
            Assert.IsFalse(r.Topmost);
            Assert.IsFalse(r.OnLinkOpened(), "이미 내려가 있으면 다시 적용할 것이 없다");
        }

        [Test]
        public void FocusReturn_AfterLeaving_Restores()
        {
            var r = new ExternalLinkTopmostRule();
            r.OnLinkOpened();
            Assert.IsFalse(r.OnFocusChanged(false), "브라우저가 포커스를 가져갔다 — 아직 그대로");
            Assert.IsFalse(r.Topmost);
            Assert.IsTrue(r.OnFocusChanged(true), "사용자가 다시 우리 창을 눌렀다 — 되돌린다");
            Assert.IsTrue(r.Topmost);
        }

        [Test]
        public void FocusEvent_BeforeLeaving_DoesNotRestore()
        {
            // 링크를 누른 순간 우리 창은 아직 포커스를 쥐고 있다 — 그 포커스 알림으로 되돌리면 브라우저가 다시 깔린다.
            var r = new ExternalLinkTopmostRule();
            r.OnLinkOpened();
            Assert.IsFalse(r.OnFocusChanged(true));
            Assert.IsFalse(r.Topmost);
        }

        [Test]
        public void SettingsClosed_Restores()
        {
            var r = new ExternalLinkTopmostRule();
            r.OnLinkOpened();
            Assert.IsTrue(r.OnSettingsClosed());
            Assert.IsTrue(r.Topmost);
            Assert.IsFalse(r.OnSettingsClosed(), "이미 최상위면 할 일이 없다");
        }

        [Test]
        public void NotLowered_IgnoresFocusChanges()
        {
            var r = new ExternalLinkTopmostRule();
            Assert.IsFalse(r.OnFocusChanged(false));
            Assert.IsFalse(r.OnFocusChanged(true));
            Assert.IsTrue(r.Topmost);
        }

        [Test]
        public void SecondLink_BeforeReturn_NeedsAnotherLeave()
        {
            var r = new ExternalLinkTopmostRule();
            r.OnLinkOpened();
            r.OnFocusChanged(false);
            r.OnLinkOpened();                       // 돌아오기 전에 또 다른 링크
            Assert.IsFalse(r.OnFocusChanged(true), "새 링크를 연 뒤의 첫 포커스는 아직 이전 문맥");
            r.OnFocusChanged(false);
            Assert.IsTrue(r.OnFocusChanged(true));
        }
    }
}
