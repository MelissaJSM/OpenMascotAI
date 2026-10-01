using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>다중 인스턴스 방지(D23) — 이름 있는 뮤텍스, 재시작·업데이트가 넘기는 옛 pid 인자, 적용 모드 예외.</summary>
    public class SingleInstanceModelTests
    {
        [Test]
        public void MutexName_IsSessionLocal()
            => Assert.AreEqual(@"Local\OpenMascotAI.Client", SingleInstanceModel.MutexName);

        [Test]
        public void HandoffWait_IsTenSeconds()
            => Assert.AreEqual(10.0, SingleInstanceModel.HandoffWait.TotalSeconds);

        [Test]
        public void RelaunchArguments_RoundTrip()
        {
            var args = SingleInstanceModel.BuildRelaunchArguments(4242);
            Assert.AreEqual("--wait-pid 4242", args);
            Assert.IsTrue(SingleInstanceModel.TryParseWaitPid(new[] { "OpenMascotAI.exe", "--wait-pid", "4242" }, out int pid));
            Assert.AreEqual(4242, pid);
        }

        // 인자 목록은 '|'로 이어 쓴다(NUnit TestCase에 배열 하나만 넘기면 인자로 펼쳐질 수 있다).
        [TestCase("app.exe")]
        [TestCase("app.exe|--wait-pid")]
        [TestCase("app.exe|--wait-pid|abc")]
        [TestCase("app.exe|--wait-pid|-5")]
        [TestCase("app.exe|--wait-pid|0")]
        public void TryParseWaitPid_RejectsMissingOrBadValue(string joined)
        {
            Assert.IsFalse(SingleInstanceModel.TryParseWaitPid(joined.Split('|'), out int pid));
            Assert.AreEqual(0, pid);
        }

        [Test]
        public void TryParseWaitPid_NullArgs()
            => Assert.IsFalse(SingleInstanceModel.TryParseWaitPid(null, out _));

        // ── 뮤텍스가 이미 있을 때의 판정(검토 사소 1) ──

        [Test]
        public void Decide_NoExistingMutex_Runs()
        {
            Assert.AreEqual(InstanceDecision.Run, SingleInstanceModel.Decide(mutexExisted: false, waitedForOldPid: false, oldPidExited: false));
            Assert.AreEqual(InstanceDecision.Run, SingleInstanceModel.Decide(false, true, true));
        }

        [Test]
        public void Decide_ExistingMutex_NormalStart_FocusesExistingAndExits()
            => Assert.AreEqual(InstanceDecision.FocusExistingAndExit, SingleInstanceModel.Decide(true, waitedForOldPid: false, oldPidExited: false));

        [Test]
        public void Decide_RelaunchAfterOldExited_ButMutexExists_IsAnotherInstance()
            // 옛 프로세스는 끝났는데 뮤텍스가 있다 = 그 사이 다른 인스턴스가 떴다 — 평소 규칙대로.
            => Assert.AreEqual(InstanceDecision.FocusExistingAndExit, SingleInstanceModel.Decide(true, waitedForOldPid: true, oldPidExited: true));

        [Test]
        public void Decide_RelaunchWhileOldStillExiting_TakesOver_InsteadOfExiting()
            // 옛 프로세스가 10초 넘게 종료 중 — 여기서 끝내면 옛 것이 마저 끝난 뒤 아무것도 안 남는다. 넘겨받아 계속 뜬다.
            => Assert.AreEqual(InstanceDecision.TakeOverFromSlowExit, SingleInstanceModel.Decide(true, waitedForOldPid: true, oldPidExited: false));

        [Test]
        public void ApplyModeHelper_IsNotGuarded()
        {
            // 업데이트 적용 모드(-batchmode --apply-update)는 구 앱이 아직 뮤텍스를 쥔 채 뜬다 — 막으면 업데이트가 깨진다.
            var apply = UpdateFlowModel.BuildApplyArguments(@"C:\App", 7).Split(' ');
            var argv = new string[apply.Length + 1];
            argv[0] = "OpenMascotAI.exe";
            apply.CopyTo(argv, 1);
            Assert.IsFalse(SingleInstanceModel.ShouldGuard(argv));
        }

        [Test]
        public void NormalAndRelaunchedStarts_AreGuarded()
        {
            Assert.IsTrue(SingleInstanceModel.ShouldGuard(new[] { "OpenMascotAI.exe" }));
            Assert.IsTrue(SingleInstanceModel.ShouldGuard(new[] { "OpenMascotAI.exe", "--wait-pid", "12" }));
            Assert.IsTrue(SingleInstanceModel.ShouldGuard(null));
        }
    }
}
