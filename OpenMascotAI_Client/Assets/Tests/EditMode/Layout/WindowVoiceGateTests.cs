using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    public class WindowVoiceGateTests
    {
        // ── 재접속·시작 복원이 마이크를 켜 달라고 할 때(D27, 검토 사소 3) ──

        [Test]
        public void MicOnRequest_AlreadyRunning_DoesNothing_EvenWhileWindowOpen()
        {
            // 창이 열린 동안 트레이로 마이크를 켠 뒤 재개 기억을 세우면, 창을 닫을 때 토글로 도로 꺼진다.
            Assert.That(WindowVoiceGate.MicOnRequest(gatePaused: true, micRunning: true), Is.EqualTo(MicOnAction.None));
            Assert.That(WindowVoiceGate.MicOnRequest(gatePaused: false, micRunning: true), Is.EqualTo(MicOnAction.None));
        }

        [Test]
        public void MicOnRequest_WindowOpen_MicOff_ResumesWhenWindowsClose()
            => Assert.That(WindowVoiceGate.MicOnRequest(gatePaused: true, micRunning: false), Is.EqualTo(MicOnAction.ResumeOnClose));

        [Test]
        public void MicOnRequest_NoWindow_MicOff_StartsNow()
            => Assert.That(WindowVoiceGate.MicOnRequest(gatePaused: false, micRunning: false), Is.EqualTo(MicOnAction.StartNow));

        // ── 마지막 창이 닫힐 때의 재개(K2 재검토 3) ──

        [Test]
        public void ResumeOnClose_RememberedAndMicOff_Resumes()
            => Assert.That(WindowVoiceGate.ShouldResumeOnClose(resumeRemembered: true, micRunning: false), Is.True);

        [Test]
        public void ResumeOnClose_MicTurnedOnWhileWindowOpen_DoesNotToggleItOff()
        {
            // 복원이 창이 열린 동안 재개 기억을 세우고 → 그 사이 트레이로 켬 → 창을 닫을 때 토글하면 도로 꺼진다.
            Assert.That(WindowVoiceGate.MicOnRequest(gatePaused: true, micRunning: false), Is.EqualTo(MicOnAction.ResumeOnClose));
            Assert.That(WindowVoiceGate.ShouldResumeOnClose(resumeRemembered: true, micRunning: true), Is.False);
        }

        [Test]
        public void ResumeOnClose_NothingRemembered_DoesNothing()
        {
            Assert.That(WindowVoiceGate.ShouldResumeOnClose(resumeRemembered: false, micRunning: false), Is.False);
            Assert.That(WindowVoiceGate.ShouldResumeOnClose(resumeRemembered: false, micRunning: true), Is.False);
        }

        // ── 재개 기억(K2 검토 후속) — 창이 열린 동안 사용자가 트레이로 직접 켜고 끈 마이크는 그 선택이 이긴다 ──

        [Test]
        public void ResumeMemory_RememberedThenTaken_ResumesOnceAndClears()
        {
            var g = new WindowVoiceGate();
            g.RememberResume(true);
            Assert.That(g.ResumeRemembered, Is.True);
            Assert.That(g.TakeResumeOnClose(micRunning: false), Is.True);
            Assert.That(g.ResumeRemembered, Is.False, "꺼낸 뒤에는 비운다");
            Assert.That(g.TakeResumeOnClose(micRunning: false), Is.False, "두 번 재개하지 않는다");
        }

        [Test]
        public void ResumeMemory_TrayOnThenOff_WhileWindowOpen_DoesNotTurnMicBackOnAtClose()
        {
            // 창을 열 때 녹음 중이었다(재개 기억) → 창이 열린 채 트레이로 켰다가 다시 껐다 → 창을 닫으면 마이크가 도로 켜졌다(K2 검토 후속).
            var g = new WindowVoiceGate();
            Assert.That(g.OnWindowOpened(), Is.True);
            g.RememberResume(true);
            g.ForgetResume();   // 트레이로 켬 — 사용자가 직접 정했다
            g.ForgetResume();   // 트레이로 끔
            Assert.That(g.OnWindowClosed(anyStillOpen: false), Is.True);
            Assert.That(g.TakeResumeOnClose(micRunning: false), Is.False, "사용자가 끈 마이크를 다시 켜지 않는다");
        }

        [Test]
        public void ResumeMemory_KeptWhenMicAlreadyOn_ButNotToggledOff()
        {
            // 재개 기억이 있어도 이미 켜져 있으면 토글하지 않는다(K2 재검토 3) — 꺼내기는 하므로 기억은 비워진다.
            var g = new WindowVoiceGate();
            g.RememberResume(true);
            Assert.That(g.TakeResumeOnClose(micRunning: true), Is.False);
            Assert.That(g.ResumeRemembered, Is.False);
        }

        [Test]
        public void FirstWindow_Pauses()
        {
            var g = new WindowVoiceGate();
            Assert.That(g.OnWindowOpened(), Is.True);
            Assert.That(g.Paused, Is.True);
        }

        [Test]
        public void SecondWindow_DoesNotPauseAgain()
        {
            // 또 멈추면 '원래 녹음 중이었는지' 기억이 덮여 지워진다.
            var g = new WindowVoiceGate();
            g.OnWindowOpened();
            Assert.That(g.OnWindowOpened(), Is.False);
        }

        [Test]
        public void ClosingOne_WhileAnotherOpen_DoesNotResume()
        {
            var g = new WindowVoiceGate();
            g.OnWindowOpened();
            g.OnWindowOpened();
            Assert.That(g.OnWindowClosed(anyStillOpen: true), Is.False);
            Assert.That(g.Paused, Is.True, "아직 창이 남았으니 멈춘 상태를 유지한다");
        }

        [Test]
        public void ClosingLast_Resumes()
        {
            var g = new WindowVoiceGate();
            g.OnWindowOpened();
            g.OnWindowOpened();
            g.OnWindowClosed(anyStillOpen: true);
            Assert.That(g.OnWindowClosed(anyStillOpen: false), Is.True);
            Assert.That(g.Paused, Is.False);
        }

        [Test]
        public void ClosingWhenNeverPaused_DoesNothing()
        {
            var g = new WindowVoiceGate();
            Assert.That(g.OnWindowClosed(anyStillOpen: false), Is.False);
        }

        [Test]
        public void ExtraClose_DoesNotResumeTwice()
        {
            // 닫기 경로가 여러 개라 같은 창이 두 번 닫혔다고 보고할 수 있다.
            var g = new WindowVoiceGate();
            g.OnWindowOpened();
            Assert.That(g.OnWindowClosed(anyStillOpen: false), Is.True);
            Assert.That(g.OnWindowClosed(anyStillOpen: false), Is.False);
        }

        [Test]
        public void ReopenAfterClose_PausesAgain()
        {
            var g = new WindowVoiceGate();
            g.OnWindowOpened();
            g.OnWindowClosed(anyStillOpen: false);
            Assert.That(g.OnWindowOpened(), Is.True, "다시 열면 다시 멈춰야 한다");
        }
    }
}
