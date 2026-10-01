using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 설정창 하단(확인·취소·상태 줄) 판정(C3·C16) — 저장할 것이 없는 탭은 버튼을 숨기고, 서버 탭은 확인을 잠근 이유를 보이며,
    /// 그 밖의 탭은 미저장 변경이 있을 때 확인을 강조하고 "저장 안 된 변경 있음"을 띄운다.
    /// </summary>
    public class SettingsFooterModelTests
    {
        [Test]
        public void OrdinaryTab_Clean_ShowsButtons_NoHighlight_NoStatus()
        {
            var s = SettingsFooterModel.Decide(noSaveTab: false, serverTab: false, dirty: false);
            Assert.IsTrue(s.ShowButtons);
            Assert.IsTrue(s.OkInteractable);
            Assert.IsFalse(s.OkHighlighted);
            Assert.AreEqual(SettingsFooterStatus.None, s.Status);
        }

        [Test]
        public void OrdinaryTab_Dirty_HighlightsOk_AndSaysUnsaved()
        {
            var s = SettingsFooterModel.Decide(noSaveTab: false, serverTab: false, dirty: true);
            Assert.IsTrue(s.ShowButtons);
            Assert.IsTrue(s.OkInteractable);
            Assert.IsTrue(s.OkHighlighted);
            Assert.AreEqual(SettingsFooterStatus.Unsaved, s.Status);
        }

        [Test]
        public void ServerTab_LocksOk_AndExplainsWhy_EvenWhenDirty()
        {
            // 서버 탭의 확정 경로는 '서버 설정 적용' — 확인이 잠긴 이유를 버튼 옆에 적는다(강조는 누를 수 없는 버튼에 하지 않는다).
            foreach (var dirty in new[] { false, true })
            {
                var s = SettingsFooterModel.Decide(noSaveTab: false, serverTab: true, dirty: dirty);
                Assert.IsTrue(s.ShowButtons, "취소는 그대로 쓸 수 있다");
                Assert.IsFalse(s.OkInteractable);
                Assert.IsFalse(s.OkHighlighted);
                Assert.AreEqual(SettingsFooterStatus.ServerApplyOnly, s.Status);
            }
        }

        [Test]
        public void NoSaveTab_HidesButtons_ButStillSaysUnsavedWhenOtherTabsChanged()
        {
            var clean = SettingsFooterModel.Decide(noSaveTab: true, serverTab: false, dirty: false);
            Assert.IsFalse(clean.ShowButtons);
            Assert.IsFalse(clean.OkHighlighted);
            Assert.AreEqual(SettingsFooterStatus.None, clean.Status);

            var dirty = SettingsFooterModel.Decide(noSaveTab: true, serverTab: false, dirty: true);
            Assert.IsFalse(dirty.ShowButtons, "가이드·About·디버그·초기화에는 확인·취소가 없다");
            Assert.AreEqual(SettingsFooterStatus.Unsaved, dirty.Status, "다른 탭에서 바꾼 것이 남아 있다는 사실은 알린다");
        }

        [Test]
        public void StatusText_IsEmptyForNone_AndDistinctOtherwise()
        {
            Assert.AreEqual("", SettingsFooterModel.StatusText(SettingsFooterStatus.None));
            var unsaved = SettingsFooterModel.StatusText(SettingsFooterStatus.Unsaved);
            var server = SettingsFooterModel.StatusText(SettingsFooterStatus.ServerApplyOnly);
            Assert.IsNotEmpty(unsaved);
            Assert.IsNotEmpty(server);
            Assert.AreNotEqual(unsaved, server);
        }
    }
}
