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

        /// <summary>부록 S5 — 모델이 준 값을 스크립트에 끼우지 않고 자식 환경 변수로 넘겨 $env:로 읽는다. 따옴표가 섞여도 스크립트가 깨지지 않는다.</summary>
        [Test]
        public void Run_PassesEnvToChild_SurvivesQuotes()
        {
            var env = new System.Collections.Generic.Dictionary<string, string> { ["OMA_TAB_TITLE"] = "it's 치지직 \"x\"" };
            var r = PsRunner.Run("Write-Output $env:OMA_TAB_TITLE", 20, default, env);
            Assert.AreEqual(0, r.ExitCode, r.Stderr);
            StringAssert.Contains("it's 치지직", r.Stdout);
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
