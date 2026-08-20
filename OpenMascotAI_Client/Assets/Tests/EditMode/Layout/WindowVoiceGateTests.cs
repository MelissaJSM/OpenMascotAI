using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    public class WindowVoiceGateTests
    {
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
