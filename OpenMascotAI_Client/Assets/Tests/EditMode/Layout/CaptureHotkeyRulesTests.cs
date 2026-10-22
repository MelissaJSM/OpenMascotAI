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
            var one = CaptureHotkeyRules.RegisterFailedText(new[] { ("Pause", 1409) });
            StringAssert.Contains("Pause", one);
            StringAssert.DoesNotContain("Shift", one);
            StringAssert.Contains("설정 '일반' 탭의 '단축키'", one, "바꾸는 곳을 알려 준다(옛 기타 탭 — 캐릭터 앱 C4c)");
            StringAssert.DoesNotContain("기타 탭", one);
            var both = CaptureHotkeyRules.RegisterFailedText(new[] { ("Pause", 1409), ("Ctrl+Alt+M", 1409) });
            StringAssert.Contains("Pause, Ctrl+Alt+M", both);
            Assert.AreEqual("", CaptureHotkeyRules.RegisterFailedText(new (string, int)[0]), "실패가 없으면 안내도 없다");
            Assert.AreEqual("", CaptureHotkeyRules.RegisterFailedText(null));
            StringAssert.DoesNotContain("멜리사", both);
            StringAssert.DoesNotContain("루시아", both);
        }

        [Test]
        public void RegisterFailedText_OnlyTheInUseErrorBlamesOtherPrograms()
        {
            var inUse = CaptureHotkeyRules.RegisterFailedText(new[] { ("Pause", 1409) });
            StringAssert.Contains("Windows나 다른 프로그램이 Pause", inUse, "1409 = 이미 등록된 조합");
            var other = CaptureHotkeyRules.RegisterFailedText(new[] { ("Ctrl+Alt+K", 5) });
            StringAssert.DoesNotContain("다른 프로그램", other, "1409가 아니면 다른 프로그램 탓을 하지 않는다");
            StringAssert.Contains("Ctrl+Alt+K", other);
            StringAssert.Contains("오류 5", other, "오류 코드를 적는다");
            StringAssert.Contains("'일반' 탭", other);
            var mixed = CaptureHotkeyRules.RegisterFailedText(new[] { ("Pause", 1409), ("Ctrl+Alt+K", 5), ("F13", 87), ("F14", 5) });
            StringAssert.Contains("다른 프로그램이 Pause 키", mixed);
            StringAssert.Contains("Ctrl+Alt+K, F13, F14", mixed);
            StringAssert.Contains("오류 5, 87", mixed, "같은 코드는 한 번만");
        }

        [Test]
        public void RegisterFailedText_English()
        {
            Loc.Init(Loc.English, "{\"entries\":[{\"ko\":\"Windows나 다른 프로그램이 {0} 키를 쓰고 있어 단축키로 등록하지 못했어요 — 설정 '일반' 탭의 '단축키'에서 바꿀 수 있어요\"," +
                                  "\"en\":\"Windows or another app is using {0}, so it could not be registered as a shortcut - change it under Settings, General tab, 'Shortcuts'\",\"ctx\":\"\"}," +
                                  "{\"ko\":\"{0} 키를 단축키로 등록하지 못했어요 (오류 {1}) — 설정 '일반' 탭의 '단축키'에서 바꿀 수 있어요\"," +
                                  "\"en\":\"Could not register {0} as a shortcut (error {1}) - change it under Settings, General tab, 'Shortcuts'\",\"ctx\":\"\"}]}");
            Assert.AreEqual("Windows or another app is using Pause, so it could not be registered as a shortcut - change it under Settings, General tab, 'Shortcuts'",
                CaptureHotkeyRules.RegisterFailedText(new[] { ("Pause", 1409) }));
            Assert.AreEqual("Could not register Ctrl+Alt+K as a shortcut (error 5) - change it under Settings, General tab, 'Shortcuts'",
                CaptureHotkeyRules.RegisterFailedText(new[] { ("Ctrl+Alt+K", 5) }));
        }
    }
}
