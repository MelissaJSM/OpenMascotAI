using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 셸 게이트 판정(IsShellish)만 본다 — 실제 실행 경로는 프로세스를 띄우므로 테스트하지 않고,
    /// "셸 카테고리가 꺼져 있으면 시작 전에 거부"만 확인한다(거부는 Process.Start 전에 끝난다).
    /// </summary>
    public class ShellLaunchTests
    {
        [TestCase(@"C:\a\run.bat", "", true)]              // 스크립트는 인자와 무관
        [TestCase(@"C:\a\run.ps1", null, true)]
        [TestCase("cmd.exe", "/c dir", true)]
        [TestCase("cmd.exe", "", false)]                    // 콘솔 창만 열림
        [TestCase("Windows PowerShell", "-Command ls", true)]
        [TestCase(@"C:\x\a.lnk", "x", true)]                // 바로가기 + 인자 = 대상 불명의 임의 실행
        [TestCase(@"C:\x\a.lnk", "", false)]                // 그냥 열기
        [TestCase(@"C:\x\a.lnk", null, false)]
        [TestCase("explorer.exe", @"C:\Users\me\Desktop", false)]   // 폴더 열기는 자유
        [TestCase("탐색기", @"C:\Users\me\Desktop", false)]
        [TestCase("explorer.exe", @"C:\x\evil.exe", true)]           // 인자를 그대로 실행해 준다
        [TestCase("explorer.exe", "\"" + @"C:\x\evil.exe" + "\"", true)]      // 따옴표를 벗기고 본다
        [TestCase("explorer.exe", @"C:\x\evil.bat", true)]
        [TestCase("notepad.exe", "a.txt", false)]
        [TestCase("ms-settings:", null, false)]
        [TestCase(null, "x", false)]
        public void IsShellish_Table(string target, string args, bool expected)
            => Assert.AreEqual(expected, ShellLaunch.IsShellish(target, args));

        /// <summary>셸 카테고리가 꺼져 있으면 인자 붙은 바로가기는 실행되기 전에 막힌다.</summary>
        [Test]
        public void Open_ShellDisabled_RefusesShortcutWithArgs()
        {
            var s = new JarvisSettings { enabled = true, allowShell = false };
            var r = ShellLaunch.Open(@"C:\x\a.lnk", "-c calc", s);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual(ShellLaunch.ShellDisabled, r.Error);
        }

        /// <summary>허용 대상이 아니면(문서 등) 셸 게이트 전에 not_allowed로 끝난다.</summary>
        [Test]
        public void Open_RejectsNonExecutableTarget()
        {
            var r = ShellLaunch.Open(@"C:\x\a.txt", null, null);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("not_allowed", r.Error);
        }
    }
}
