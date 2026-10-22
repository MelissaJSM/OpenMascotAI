using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 설정창 하단(확인·취소·상태 줄) 판정(C3·C16, 캐릭터 앱 C5 — 스펙 2026-10-16 character-app-ui §9-1) — 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)과
    /// 인라인 확인 카드가 펼쳐진 동안은 버튼을 숨기고, 그 밖의 탭(서버 연결 탭 포함 — 옛 '[서버 설정 적용]으로 저장' 갈래는 없앴다)은 미저장 변경이 있을 때
    /// 확인을 강조하고 "저장하지 않은 변경이 있어요"를 띄운다. 언어를 바꾸는 [확인]은 먼저 묻는다.
    /// </summary>
    public class SettingsFooterModelTests
    {
        [Test]
        public void OrdinaryTab_Clean_ShowsButtons_NoHighlight_NoStatus()
        {
            var s = SettingsFooterModel.Decide(noSaveTab: false, confirmOpen: false, dirty: false);
            Assert.IsTrue(s.ShowButtons);
            Assert.IsTrue(s.OkInteractable);
            Assert.IsFalse(s.OkHighlighted);
            Assert.AreEqual(SettingsFooterStatus.None, s.Status);
        }

        [Test]
        public void OrdinaryTab_Dirty_HighlightsOk_AndSaysUnsaved()
        {
            // 서버 연결 탭도 이 갈래다 — [확인]이 저장하고 다시 연결한다(옛 서버 탭 잠금·안내 줄 없음)
            var s = SettingsFooterModel.Decide(noSaveTab: false, confirmOpen: false, dirty: true);
            Assert.IsTrue(s.ShowButtons);
            Assert.IsTrue(s.OkInteractable);
            Assert.IsTrue(s.OkHighlighted);
            Assert.AreEqual(SettingsFooterStatus.Unsaved, s.Status);
        }

        [Test]
        public void OpenConfirmCard_HidesButtons_ButStillSaysUnsaved()
        {
            // 인라인 확인 카드에 [취소]가 따로 있다 — 하단 [취소]까지 두 벌로 보이지 않게 숨긴다(스펙 §9-1 ⑥⑩, 일반 탭 '설정 초기화' 카드)
            var clean = SettingsFooterModel.Decide(noSaveTab: false, confirmOpen: true, dirty: false);
            Assert.IsFalse(clean.ShowButtons);
            Assert.IsFalse(clean.OkInteractable, "숨긴 확인은 잠가 둔다");
            Assert.IsFalse(clean.OkHighlighted);
            Assert.AreEqual(SettingsFooterStatus.None, clean.Status);
            var dirty = SettingsFooterModel.Decide(noSaveTab: false, confirmOpen: true, dirty: true);
            Assert.IsFalse(dirty.ShowButtons);
            Assert.AreEqual(SettingsFooterStatus.Unsaved, dirty.Status, "다른 칸에서 바꾼 것이 남아 있다는 사실은 알린다");
        }

        [Test]
        public void NoSaveTab_HidesButtons_ButStillSaysUnsavedWhenOtherTabsChanged()
        {
            var clean = SettingsFooterModel.Decide(noSaveTab: true, confirmOpen: false, dirty: false);
            Assert.IsFalse(clean.ShowButtons);
            Assert.IsFalse(clean.OkHighlighted);
            Assert.AreEqual(SettingsFooterStatus.None, clean.Status);

            var dirty = SettingsFooterModel.Decide(noSaveTab: true, confirmOpen: false, dirty: true);
            Assert.IsFalse(dirty.ShowButtons, "잠금·도움말·정보·개발자 도구에는 확인·취소가 없다");
            Assert.AreEqual(SettingsFooterStatus.Unsaved, dirty.Status, "다른 탭에서 바꾼 것이 남아 있다는 사실은 알린다");
        }

        [Test]
        public void StatusText_IsEmptyForNone_AndHaeyoForUnsaved()
        {
            Assert.AreEqual("", SettingsFooterModel.StatusText(SettingsFooterStatus.None));
            Assert.AreEqual("저장하지 않은 변경이 있어요", SettingsFooterModel.StatusText(SettingsFooterStatus.Unsaved));
            Assert.That(System.Enum.GetValues(typeof(SettingsFooterStatus)).Length, Is.EqualTo(2), "서버 탭 전용 문구 종류는 없앴다");
        }

        [Test]
        public void NoSaveTabs_AreLockHelpAboutAndDeveloperTools()
        {
            // 잠금 탭(잠그기·켤 때 잠그기·비밀번호 바꾸기 — 모두 바로 저장)이 C5에서 더해졌다(스펙 §2-2·§9-1 ⑥). 이름은 TabsEnum 이름 그대로
            foreach (var tab in new[] { "Lock", "Guide", "About", "Debug" })
                Assert.IsTrue(SettingsFooterModel.IsNoSaveTab(tab), tab);
            foreach (var tab in new[] { "Live2D", "Graphic", "Jarvis", "Voice", "Server", "Etc", "Update", "lock", "", null })
                Assert.IsFalse(SettingsFooterModel.IsNoSaveTab(tab), tab ?? "(null)");
        }

        [Test]
        public void MissingNoSaveTabs_NamesThoseNotInTheTabList()
        {
            var tabs = new[] { "Live2D", "Graphic", "Jarvis", "Voice", "Server", "Etc", "Lock", "Update", "Guide", "About", "Debug" };
            Assert.That(SettingsFooterModel.MissingNoSaveTabs(tabs), Is.Empty, "지금 11탭에 다 있다");
            Assert.That(SettingsFooterModel.MissingNoSaveTabs(new[] { "Live2D", "Lock", "Guide" }), Is.EqualTo(new[] { "About", "Debug" }));
            Assert.That(SettingsFooterModel.MissingNoSaveTabs(null), Has.Count.EqualTo(4));
        }

        [Test]
        public void LanguageRestart_AsksOnlyWhenTheSavedLanguageChanges()
        {
            // [확인]이 화면 언어를 바꾸면 앱이 다시 시작한다 — 그때만 먼저 묻는다(스펙 §9-2). 커밋 뒤 다시 시작을 정하는 판정과 같다
            Assert.IsTrue(SettingsFooterModel.NeedsLanguageRestartConfirm("ko", "en"));
            Assert.IsTrue(SettingsFooterModel.NeedsLanguageRestartConfirm("en", "ko"));
            Assert.IsTrue(SettingsFooterModel.NeedsLanguageRestartConfirm("ko", ""), "빈 값으로 바뀌어도 다시 시작한다");
            Assert.IsFalse(SettingsFooterModel.NeedsLanguageRestartConfirm("ko", "ko"));
            Assert.IsFalse(SettingsFooterModel.NeedsLanguageRestartConfirm(null, "en"), "저장된 언어가 없으면 다시 시작하지 않는다");
            Assert.IsFalse(SettingsFooterModel.NeedsLanguageRestartConfirm("ko", null), "고칠 판(Draft)이 없다");
        }

        [Test]
        public void CloseStep_EscapeFoldsTheModalFirst_ThenAnOpenConfirmCard()
        {
            // 닫기 확인 카드가 떠 있으면 Esc는 그 카드를 접고(계속 편집) ✕는 그대로 둔다 — 인라인 확인 카드보다 먼저
            Assert.AreEqual(SettingsCloseStep.HideAlert, SettingsFooterModel.CloseStep(alertVisible: true, confirmOpen: true, fromEscape: true));
            Assert.AreEqual(SettingsCloseStep.KeepAlert, SettingsFooterModel.CloseStep(alertVisible: true, confirmOpen: false, fromEscape: false));
            // 펼친 인라인 확인 카드(설정 초기화 등)는 첫 Esc가 접고 창은 남는다 — 다음 Esc가 창을 닫는다(C5·C6 검토 후속 I2)
            Assert.AreEqual(SettingsCloseStep.FoldConfirm, SettingsFooterModel.CloseStep(alertVisible: false, confirmOpen: true, fromEscape: true));
        }

        [Test]
        public void CloseStep_CloseButtonOrNothingOpen_GoesOnToTheUnsavedCheck()
        {
            // ✕는 펼친 카드가 있어도 지금처럼 닫으러 간다(미저장 변경이면 묻는다) — 펼쳐 둔 카드는 창을 다시 열 때 접힌다(SettingsSaveStatusView.OnOpened)
            Assert.AreEqual(SettingsCloseStep.Continue, SettingsFooterModel.CloseStep(alertVisible: false, confirmOpen: true, fromEscape: false));
            Assert.AreEqual(SettingsCloseStep.Continue, SettingsFooterModel.CloseStep(alertVisible: false, confirmOpen: false, fromEscape: true));
            Assert.AreEqual(SettingsCloseStep.Continue, SettingsFooterModel.CloseStep(alertVisible: false, confirmOpen: false, fromEscape: false));
        }
    }
}
