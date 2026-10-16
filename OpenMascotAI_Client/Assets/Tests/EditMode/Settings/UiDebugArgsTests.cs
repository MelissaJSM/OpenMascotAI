// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/UiDebugArgsTests.cs
// 검사·촬영용 인자 읽기(UiDebugArgs, 스펙 2026-10-16 character-app-ui §4-1·§10-1 나) — -uiview·-uilang·-uitextdump.
// EN: Readers for the -uiview, -uilang and -uitextdump debug flags.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class UiDebugArgsTests
    {
        static string[] Args(params string[] a) => a;

        [Test]
        public void View_SimpleAdvancedOrNothing()
        {
            Assert.That(UiDebugArgs.View(Args("OpenMascotAI.exe", "-uiview", "simple")), Is.False);
            Assert.That(UiDebugArgs.View(Args("x", "-UIVIEW", "Advanced")), Is.True);
            Assert.That(UiDebugArgs.View(Args("x", "-uiview", "expert")), Is.Null);
            Assert.That(UiDebugArgs.View(Args("x", "-uiview")), Is.Null, "값 없음");
            Assert.That(UiDebugArgs.View(Args("x", "-uiview", "-uilang", "en")), Is.Null, "다음 인자는 값이 아니다");
            Assert.That(UiDebugArgs.View(Args("x")), Is.Null);
            Assert.That(UiDebugArgs.View(null), Is.Null);
        }

        [Test]
        public void Language_KoEnOrNothing()
        {
            Assert.That(UiDebugArgs.Language(Args("x", "-uilang", "en")), Is.EqualTo("en"));
            Assert.That(UiDebugArgs.Language(Args("x", "-uilang", "KO")), Is.EqualTo("ko"));
            Assert.That(UiDebugArgs.Language(Args("x", "-uilang", "ja")), Is.Null);
            Assert.That(UiDebugArgs.Language(Args("x", "-uiview", "simple")), Is.Null);
        }

        [Test]
        public void TextDumpPath_TakesTheNextArgument()
        {
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump", @"C:\tmp\dump ko.json")), Is.EqualTo(@"C:\tmp\dump ko.json"));
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump", "  ")), Is.Null);
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump", "-logFile", "a.log")), Is.Null);
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump")), Is.Null);
        }
    }
}
