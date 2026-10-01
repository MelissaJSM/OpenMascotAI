using NUnit.Framework;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>전역 캡처 핫키(D28) — 조건이 안 맞으면 눌림을 버리고 한 번 안내한다(묵힌 눌림이 재연결 순간 뒤늦게 발동하지 않게).</summary>
    public class CaptureHotkeyRulesTests
    {
        [TearDown] public void ResetLanguage() => Loc.ResetForTests();

        [Test]
        public void Locked_DropsSilently_EvenIfCaptureAllowed()
            => Assert.AreEqual(CaptureHotkeyVerdict.DropSilently, CaptureHotkeyRules.Judge(locked: true, canCapture: true, serverReady: true));

        [Test]
        public void Allowed_Captures()
            => Assert.AreEqual(CaptureHotkeyVerdict.Capture, CaptureHotkeyRules.Judge(false, true, false));

        [Test]
        public void NotAllowed_NotReady_IsNotConnected()
            => Assert.AreEqual(CaptureHotkeyVerdict.DropNotConnected, CaptureHotkeyRules.Judge(false, false, serverReady: false));

        [Test]
        public void NotAllowed_Ready_IsUnsupportedModel()
            => Assert.AreEqual(CaptureHotkeyVerdict.DropUnsupportedModel, CaptureHotkeyRules.Judge(false, false, serverReady: true));

        [Test]
        public void NoticeText_PerReason_NoPersonalNames()
        {
            Assert.AreEqual("서버에 연결된 뒤에 캡처할 수 있어요", CaptureHotkeyRules.NoticeText(CaptureHotkeyVerdict.DropNotConnected));
            StringAssert.Contains("이미지", CaptureHotkeyRules.NoticeText(CaptureHotkeyVerdict.DropUnsupportedModel));
            Assert.AreEqual("", CaptureHotkeyRules.NoticeText(CaptureHotkeyVerdict.Capture));
            Assert.AreEqual("", CaptureHotkeyRules.NoticeText(CaptureHotkeyVerdict.DropSilently));
            foreach (var v in new[] { CaptureHotkeyVerdict.DropNotConnected, CaptureHotkeyVerdict.DropUnsupportedModel })
            {
                StringAssert.DoesNotContain("멜리사", CaptureHotkeyRules.NoticeText(v));
                StringAssert.DoesNotContain("루시아", CaptureHotkeyRules.NoticeText(v));
            }
        }

        [Test]
        public void ShouldNotice_ThrottlesRepeatedPresses()
        {
            Assert.IsTrue(CaptureHotkeyRules.ShouldNotice(now: 0f, lastNoticeAt: float.NegativeInfinity), "첫 안내");
            Assert.IsFalse(CaptureHotkeyRules.ShouldNotice(1f, 0f), "연타는 한 번만");
            Assert.IsTrue(CaptureHotkeyRules.ShouldNotice(CaptureHotkeyRules.NoticeCooldownSec, 0f));
        }

        [Test]
        public void RegisterFailedText_NamesTheKeys()
        {
            StringAssert.Contains("Pause", CaptureHotkeyRules.RegisterFailedText(pauseFailed: true, shiftPauseFailed: false));
            StringAssert.DoesNotContain("Shift", CaptureHotkeyRules.RegisterFailedText(true, false));
            StringAssert.Contains("Shift+Pause", CaptureHotkeyRules.RegisterFailedText(false, true));
            var both = CaptureHotkeyRules.RegisterFailedText(true, true);
            StringAssert.Contains("Pause", both);
            StringAssert.Contains("Shift+Pause", both);
            Assert.AreEqual("", CaptureHotkeyRules.RegisterFailedText(false, false), "실패가 없으면 안내도 없다");
        }

        [Test]
        public void RegisterFailedText_English()
        {
            Loc.Init(Loc.English, "{\"entries\":[{\"ko\":\"다른 프로그램이 {0} 키를 쓰고 있어 화면 캡처 단축키로 등록하지 못했어요\"," +
                                  "\"en\":\"Another app is using {0}, so the screen capture shortcut could not be registered\",\"ctx\":\"\"}]}");
            Assert.AreEqual("Another app is using Pause, so the screen capture shortcut could not be registered",
                CaptureHotkeyRules.RegisterFailedText(true, false));
        }
    }
}
