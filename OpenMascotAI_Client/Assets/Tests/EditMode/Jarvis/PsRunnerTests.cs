using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class PsRunnerTests
    {
        [Test]
        public void Run_ReturnsStdoutUtf8()
        {
            var r = PsRunner.Run("Write-Output '한글 OK'", 20);
            Assert.AreEqual(0, r.ExitCode, r.Stderr);
            StringAssert.Contains("한글 OK", r.Stdout);
        }

        [Test]
        public void Run_TimesOut()
        {
            var r = PsRunner.Run("Start-Sleep -Seconds 5", 1);
            Assert.IsTrue(r.TimedOut);
        }

        [Test]
        public void Run_Cmd()
        {
            var r = PsRunner.RunCmd("echo hi", 20);
            StringAssert.Contains("hi", r.Stdout);
        }

        [Test]
        public void Escape_SingleQuotes()
        {
            Assert.AreEqual("it''s", PsRunner.Q("it's"));
        }
    }
}
