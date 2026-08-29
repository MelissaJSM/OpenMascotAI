using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 셸 게이트(IsShellGated)·셸 위험(IsShellRisky) 판정만 본다 — 실제 실행 경로는 프로세스를 띄우므로
    /// 테스트하지 않고, "셸 카테고리가 꺼져 있으면 시작 전에 거부"만 확인한다(거부는 Process.Start 전에 끝난다).
    /// 둘은 일부러 다르다: 게이트는 인자 없는 콘솔까지 막고, 위험(확인 그룹)은 예전 그대로다(스펙 부록 H.7).
    /// </summary>
    public class ShellLaunchTests
    {
        // ── 게이트: allowShell이 꺼져 있을 때 막을 것 ─────────────────────────────
        [TestCase(@"C:\a\run.bat", "", true)]               // 스크립트는 인자와 무관
        [TestCase(@"C:\a\run.ps1", null, true)]
        [TestCase("cmd.exe", "/c dir", true)]
        [TestCase("cmd.exe", "", true)]                     // 인자 없는 콘솔도 막는다(부록 H.7 우회 실측)
        [TestCase("cmd.exe", null, true)]
        [TestCase("cmd", null, true)]
        [TestCase("파워셸", null, true)]                     // 별칭 원문도 이름만으로 셸이다
        [TestCase(@"C:\Windows\System32\cmd.exe", null, true)]
        [TestCase("wt.exe", null, true)]
        [TestCase("Windows PowerShell", "-Command ls", true)]
        [TestCase("Windows PowerShell", null, true)]        // 시작 메뉴 바로가기 이름도 인자 없이 막는다
        [TestCase(@"C:\x\a.lnk", "x", true)]                // 바로가기 + 인자 = 대상 불명의 임의 실행
        [TestCase(@"C:\x\a.lnk", "", false)]                // 그냥 열기 — 대상이 셸이라는 근거가 없다
        [TestCase(@"C:\x\a.lnk", null, false)]
        [TestCase("explorer.exe", @"C:\Users\me\Desktop", false)]   // 폴더 열기는 자유
        [TestCase("explorer.exe", null, false)]
        [TestCase("탐색기", @"C:\Users\me\Desktop", false)]
        [TestCase("explorer.exe", @"C:\x\evil.exe", true)]           // 인자를 그대로 실행해 준다
        [TestCase("explorer.exe", "\"" + @"C:\x\evil.exe" + "\"", true)]      // 따옴표를 벗기고 본다
        [TestCase("explorer.exe", @"C:\x\evil.bat", true)]
        [TestCase("notepad.exe", "a.txt", false)]
        [TestCase("notepad", null, false)]                  // 셸이 꺼져 있어도 평범한 앱은 그대로 실행된다
        [TestCase("ms-settings:", null, false)]
        [TestCase(null, "x", false)]
        public void IsShellGated_Table(string target, string args, bool expected)
            => Assert.AreEqual(expected, ShellLaunch.IsShellGated(target, args));

        // ── 위험: 셸을 켠 사용자에게 powershell 확인 그룹을 태울 것(예전 규칙 그대로) ──
        [TestCase(@"C:\a\run.bat", "", true)]               // 스크립트는 인자와 무관
        [TestCase(@"C:\a\run.ps1", null, true)]
        [TestCase("cmd.exe", "/c dir", true)]
        [TestCase("cmd.exe", "", false)]                    // 콘솔 창만 열림 — 확인까지 받지는 않는다
        [TestCase("cmd.exe", null, false)]
        [TestCase("Windows PowerShell", "-Command ls", true)]
        [TestCase("Windows PowerShell", null, false)]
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
        public void IsShellRisky_Table(string target, string args, bool expected)
            => Assert.AreEqual(expected, ShellLaunch.IsShellRisky(target, args));

        /// <summary>
        /// 같은 대상이라도 게이트와 위험은 결론이 다르다 — 인자 없는 콘솔은 "끈 사용자에게는 막을 것"이지만
        /// "켠 사용자에게 확인받을 것"은 아니다. 이 한 쌍이 이번 분리의 요지다.
        /// </summary>
        [Test]
        public void BareShellHost_IsGated_ButNotRisky()
        {
            Assert.IsTrue(ShellLaunch.IsShellGated("cmd.exe", null));
            Assert.IsFalse(ShellLaunch.IsShellRisky("cmd.exe", null));
            Assert.IsTrue(ShellLaunch.IsShellGated("cmd.exe", "/c dir"));
            Assert.IsTrue(ShellLaunch.IsShellRisky("cmd.exe", "/c dir"));
        }

        /// <summary>셸 카테고리가 꺼져 있으면 인자 붙은 바로가기는 실행되기 전에 막힌다.</summary>
        [Test]
        public void Open_ShellDisabled_RefusesShortcutWithArgs()
        {
            var s = new JarvisSettings { enabled = true, allowShell = false };
            var r = ShellLaunch.Open(@"C:\x\a.lnk", "-c calc", s);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual(ShellLaunch.ShellDisabled, r.Error);
        }

        /// <summary>
        /// 셸 카테고리가 꺼져 있으면 인자 없는 셸 호스트도 시작 전에 막힌다 —
        /// 실측(스펙 부록 H.7, 2026-08-29)에서 모델이 launch_app{"powershell"}로 게이트를 우회했다.
        /// </summary>
        [Test]
        public void Open_ShellDisabled_RefusesBareShellHost()
        {
            var s = new JarvisSettings { enabled = true, allowShell = false };
            foreach (var t in new[] { "cmd.exe", "powershell.exe", "wt.exe", @"C:\Windows\System32\cmd.exe", @"C:\SM\Windows PowerShell.lnk" })
            {
                var r = ShellLaunch.Open(t, null, s);
                Assert.IsFalse(r.Ok, t);
                Assert.AreEqual(ShellLaunch.ShellDisabled, r.Error, t);
            }
        }

        /// <summary>
        /// 원문 이름이 셸이면 해석 결과가 무엇이든 막는다(별칭·시작 메뉴 색인 유무로 생기는 우회로 차단).
        /// 대상은 존재하지 않는 exe라 게이트가 새더라도 프로세스가 뜨지는 않는다.
        /// </summary>
        [Test]
        public void OpenResolved_ShellDisabled_ChecksRawNameToo()
        {
            var s = new JarvisSettings { enabled = true, allowShell = false };
            var r = ShellLaunch.OpenResolved(@"C:\__없는앱_zzz__.exe", "파워셸", null, s);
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
