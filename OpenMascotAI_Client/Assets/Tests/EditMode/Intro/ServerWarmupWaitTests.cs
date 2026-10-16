using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>
    /// 서버 준비 대기 판정(D21·K3 검토) — 준비 중(503) 사이에 끼는 시간 초과 한 번으로 바로 실패 화면이 뜨던 것을,
    /// 연속 2회까지는 일시 실패로 보고 계속 기다리게 했다. 상태 문구는 초가 바뀔 때만 갱신한다.
    /// </summary>
    public class ServerWarmupWaitTests
    {
        [Test]
        public void Constants()
        {
            Assert.AreEqual(2, ServerWarmupWait.TransientFailureMax);
            Assert.AreEqual(WarmupVerdict.Failed, default(WarmupVerdict), "초기화 안 된 판정이 계속 기다림·준비됨으로 읽히지 않게");
        }

        [Test]
        public void Ready_IsReady_EvenPastMax()
        {
            var w = new ServerWarmupWait();
            Assert.AreEqual(WarmupVerdict.Ready, w.Observe(ServerHealthStatus.Ready, 5f));
            Assert.AreEqual(WarmupVerdict.Ready, new ServerWarmupWait().Observe(ServerHealthStatus.Ready, IntroFlowModel.HealthWarmupMaxSec + 1f));
        }

        [Test]
        public void WarmingUp_KeepsWaiting_UntilMax()
        {
            var w = new ServerWarmupWait();
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.WarmingUp, 2f));
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.WarmingUp, IntroFlowModel.HealthWarmupMaxSec - 0.1f));
            Assert.AreEqual(WarmupVerdict.NotReady, w.Observe(ServerHealthStatus.WarmingUp, IntroFlowModel.HealthWarmupMaxSec));
        }

        [Test]
        public void UpToTwoConsecutiveFailures_AreTransient()
        {
            // 모델을 올리는 동안 서버가 바빠 3초 시간 초과가 한두 번 날 수 있다 — 세 번째 연속 실패에서야 실패 화면.
            var w = new ServerWarmupWait();
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.Failed, 5f));
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.Failed, 10f));
            Assert.AreEqual(WarmupVerdict.Failed, w.Observe(ServerHealthStatus.Failed, 15f));
        }

        [Test]
        public void WarmingUp_ResetsFailureStreak()
        {
            var w = new ServerWarmupWait();
            w.Observe(ServerHealthStatus.Failed, 5f);
            w.Observe(ServerHealthStatus.Failed, 10f);
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.WarmingUp, 12f));
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.Failed, 17f), "연속이 끊겼으니 다시 1회째");
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.Failed, 22f));
            Assert.AreEqual(WarmupVerdict.Failed, w.Observe(ServerHealthStatus.Failed, 27f));
        }

        [Test]
        public void TransientFailure_PastMax_IsNotReady()
        {
            var w = new ServerWarmupWait();
            Assert.AreEqual(WarmupVerdict.NotReady, w.Observe(ServerHealthStatus.Failed, IntroFlowModel.HealthWarmupMaxSec + 1f));
        }

        // ── 관리 패널이 '켜는 중'일 때(스펙 2026-10-16 character-app-ui §8-2 L3) — 포트를 열기 전의 연결 실패는 정상이다 ──

        [Test]
        public void PanelStarting_ConnectionFailures_KeepWaiting_UntilMax()
        {
            var w = new ServerWarmupWait();
            for (int i = 1; i <= 5; i++)
                Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.Refused, i * 5f, panelStarting: true), "연결 거절 " + i + "회째도 기다린다");
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.TimedOut, 40f, panelStarting: true));
            Assert.AreEqual(WarmupVerdict.NotReady, w.Observe(ServerHealthStatus.Refused, IntroFlowModel.HealthWarmupMaxSec, panelStarting: true), "180초를 넘기면 L5(가)");
        }

        [Test]
        public void PanelStarting_StillCountsAnswersFromOtherPrograms()
        {
            // 응답이 왔는데 준비 표지가 없다 — 패널이 켜는 중이어도 다른 프로그램의 응답은 일시 실패로 센다
            var w = new ServerWarmupWait();
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.OtherResponse, 5f, panelStarting: true));
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.OtherResponse, 10f, panelStarting: true));
            Assert.AreEqual(WarmupVerdict.Failed, w.Observe(ServerHealthStatus.OtherResponse, 15f, panelStarting: true));
        }

        [Test]
        public void PanelNotStarting_ConnectionFailuresCount()
        {
            var w = new ServerWarmupWait();
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.Refused, 5f, panelStarting: false));
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.Refused, 10f, panelStarting: false));
            Assert.AreEqual(WarmupVerdict.Failed, w.Observe(ServerHealthStatus.Refused, 15f, panelStarting: false));
        }

        [Test]
        public void PanelStarting_ThenReady_IsReady()
            => Assert.AreEqual(WarmupVerdict.Ready, new ServerWarmupWait().Observe(ServerHealthStatus.Ready, 30f, panelStarting: true));

        [Test]
        public void SecondChange_OnlyWhenWholeSecondMoves()
        {
            // 상태 문구(Loc.F)는 매 프레임이 아니라 보이는 초가 바뀔 때만 다시 만든다(K3 검토).
            var w = new ServerWarmupWait();
            Assert.IsTrue(w.TakeSecondChange(0.1f, out int s)); Assert.AreEqual(0, s);
            Assert.IsFalse(w.TakeSecondChange(0.9f, out _));
            Assert.IsTrue(w.TakeSecondChange(1.0f, out s)); Assert.AreEqual(1, s);
            Assert.IsFalse(w.TakeSecondChange(1.5f, out _));
            Assert.IsTrue(w.TakeSecondChange(3.2f, out s)); Assert.AreEqual(3, s, "프레임이 길게 멈춰 초를 건너뛰어도 지금 초를 준다");
        }

        [Test]
        public void SecondChange_NegativeElapsed_IsZero()
        {
            var w = new ServerWarmupWait();
            Assert.IsTrue(w.TakeSecondChange(-0.5f, out int s));
            Assert.AreEqual(0, s);
        }
    }
}
