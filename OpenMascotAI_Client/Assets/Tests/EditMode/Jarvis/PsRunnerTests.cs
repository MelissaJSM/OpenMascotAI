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

        [Test]
        public void Run_Canceled_KillsProcessAndReportsCanceled()
        {
            // 새 채팅 인터럽트(취소)는 타임아웃과 달라야 한다 — 프로세스는 죽이고 Canceled로 알린다.
            var cts = new System.Threading.CancellationTokenSource(300);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = PsRunner.Run("Start-Sleep -Seconds 30", 60, cts.Token);
            sw.Stop();
            Assert.IsTrue(r.Canceled, "취소 플래그");
            Assert.IsFalse(r.TimedOut, "취소는 타임아웃이 아니다");
            Assert.Less(sw.ElapsedMilliseconds, 20000, "취소 즉시 돌아와야 한다");
        }
    }
}
