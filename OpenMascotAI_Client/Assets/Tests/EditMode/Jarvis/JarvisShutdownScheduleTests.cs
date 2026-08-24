using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 지연 종료 예약 — 앱이 죽으면 도구 결과를 보고할 수 없으므로 "예약 + 즉시 응답 + 나중에 실행"이
    /// 성립해야 한다. 여기가 깨지면 사용자는 작별 인사를 듣지 못한 채 창이 사라지거나(너무 빠름),
    /// 종료를 시켰는데 영영 안 꺼진다(너무 느림).
    /// </summary>
    public class JarvisShutdownScheduleTests
    {
        [TestCase("quit", JarvisShutdownKind.Quit)]
        [TestCase("QUIT", JarvisShutdownKind.Quit)]
        [TestCase("  restart ", JarvisShutdownKind.Restart)]
        [TestCase("open_log", JarvisShutdownKind.None)]
        [TestCase("", JarvisShutdownKind.None)]
        [TestCase(null, JarvisShutdownKind.None)]
        public void Parse_KnowsOnlyQuitAndRestart(string action, JarvisShutdownKind expected)
            => Assert.AreEqual(expected, JarvisShutdownSchedule.Parse(action));

        [Test]
        public void Schedule_Twice_IsRefused()
        {
            var s = new JarvisShutdownSchedule();
            Assert.IsTrue(s.Schedule(JarvisShutdownKind.Quit, 100f));
            Assert.IsTrue(s.IsPending);
            // 두 번째 예약은 거절된다 — 받아 주면 대기 시각이 밀리거나 종류가 뒤집힌다.
            Assert.IsFalse(s.Schedule(JarvisShutdownKind.Restart, 100f));
            Assert.AreEqual(JarvisShutdownKind.Quit, s.Pending);
        }

        [Test]
        public void Schedule_None_IsIgnored()
        {
            var s = new JarvisShutdownSchedule();
            Assert.IsFalse(s.Schedule(JarvisShutdownKind.None, 0f));
            Assert.IsFalse(s.IsPending);
            Assert.IsFalse(s.ShouldFire(9999f, false, false, false));
        }

        [Test]
        public void ShouldFire_WaitsForFarewell_ThenForIdle()
        {
            var s = new JarvisShutdownSchedule();
            s.Schedule(JarvisShutdownKind.Quit, 100f);
            // 1) 인사가 시작될 틈(1.5초) 전에는 한가해도 실행하지 않는다.
            Assert.IsFalse(s.ShouldFire(100.5f, false, false, false));
            // 2) 틈이 지나도 서버가 말하는 중·확인 패널·도구 실행 중이면 기다린다.
            Assert.IsFalse(s.ShouldFire(103f, true, false, false));
            Assert.IsFalse(s.ShouldFire(103f, false, true, false));
            Assert.IsFalse(s.ShouldFire(103f, false, false, true));
            // 3) 인사가 끝나고 한가해지면 실행.
            Assert.IsTrue(s.ShouldFire(103f, false, false, false));
        }

        /// <summary>대화가 끝없이 이어져도 예약이 영원히 매달리면 안 된다 — 상한을 넘으면 조건 무시.</summary>
        [Test]
        public void ShouldFire_HardCap_FiresEvenWhileBusy()
        {
            var s = new JarvisShutdownSchedule();
            s.Schedule(JarvisShutdownKind.Restart, 0f);
            Assert.IsFalse(s.ShouldFire(JarvisShutdownSchedule.HardCapSec - 0.1f, true, true, true));
            Assert.IsTrue(s.ShouldFire(JarvisShutdownSchedule.HardCapSec, true, true, true));
        }

        [Test]
        public void Cancel_And_Take_ClearThePending()
        {
            var s = new JarvisShutdownSchedule();
            s.Schedule(JarvisShutdownKind.Quit, 0f);
            s.Cancel();
            Assert.IsFalse(s.IsPending);
            Assert.IsFalse(s.ShouldFire(1000f, false, false, false));

            s.Schedule(JarvisShutdownKind.Restart, 0f);
            Assert.AreEqual(JarvisShutdownKind.Restart, s.Take());
            Assert.IsFalse(s.IsPending, "한 번 집어 가면 다시 실행되지 않는다");
            Assert.AreEqual(JarvisShutdownKind.None, s.Take());
            // 집어 간 뒤에는 다시 예약할 수 있다(사용자가 취소하고 다시 시킬 수 있어야 한다).
            Assert.IsTrue(s.Schedule(JarvisShutdownKind.Quit, 0f));
        }

        /// <summary>도구 결과 문장 — 모델이 이 말을 받아 작별 인사를 만든다. 종류별로 달라야 한다.</summary>
        [Test]
        public void ReplyFor_DistinguishesQuitAndRestart()
        {
            Assert.AreEqual("곧 종료할게요", JarvisShutdownSchedule.ReplyFor(JarvisShutdownKind.Quit));
            Assert.AreEqual("곧 다시 시작할게요", JarvisShutdownSchedule.ReplyFor(JarvisShutdownKind.Restart));
            Assert.IsNull(JarvisShutdownSchedule.ReplyFor(JarvisShutdownKind.None));
            Assert.AreEqual("이미 종료 준비 중이에요", JarvisShutdownSchedule.AlreadyReply);
        }
    }
}
