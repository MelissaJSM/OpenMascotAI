using NUnit.Framework;
using OpenMascotAI.Notifications;

namespace OpenMascotAI.Notifications.Tests
{
    public class NotificationModeTests
    {
        [Test]
        public void ModeOff_DisablesBothWatchers()
        {
            Assert.That(NotificationMode.ToastEnabled(0), Is.False);
            Assert.That(NotificationMode.KakaoEnabled(0), Is.False);
        }

        [Test]
        public void ModeWindowsOnly_EnablesToastOnly()
        {
            Assert.That(NotificationMode.ToastEnabled(1), Is.True);
            Assert.That(NotificationMode.KakaoEnabled(1), Is.False);
        }

        [Test]
        public void ModeAll_EnablesBothWatchers()
        {
            Assert.That(NotificationMode.ToastEnabled(2), Is.True);
            Assert.That(NotificationMode.KakaoEnabled(2), Is.True);
        }
    }
}
