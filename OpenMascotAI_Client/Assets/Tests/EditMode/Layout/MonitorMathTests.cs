using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    public class MonitorMathTests
    {
        [Test]
        public void PrimaryMonitor_TaskbarBottom()
        {
            // 1920x1080 주 모니터, 작업표시줄 높이 48 (아래)
            var r = MonitorMath.WorkAreaToUnity(
                0, 0, 1920, 1080,      // rcMonitor
                0, 0, 1920, 1032);     // rcWork
            Assert.That(r, Is.EqualTo(Rect.MinMaxRect(0f, 48f, 1920f, 1080f)));
        }

        [Test]
        public void SecondaryMonitor_NegativeVirtualCoords_TaskbarBottom()
        {
            // 주 모니터 왼쪽에 붙은 2560x1440 보조 모니터 (가상 좌표 음수)
            var r = MonitorMath.WorkAreaToUnity(
                -2560, -200, 0, 1240,
                -2560, -200, 0, 1192); // 작업표시줄 48 (아래)
            Assert.That(r, Is.EqualTo(Rect.MinMaxRect(0f, 48f, 2560f, 1440f)));
        }

        [Test]
        public void TaskbarLeft()
        {
            var r = MonitorMath.WorkAreaToUnity(
                0, 0, 1920, 1080,
                64, 0, 1920, 1080);
            Assert.That(r, Is.EqualTo(Rect.MinMaxRect(64f, 0f, 1920f, 1080f)));
        }

        [Test]
        public void TaskbarTop()
        {
            var r = MonitorMath.WorkAreaToUnity(
                0, 0, 1920, 1080,
                0, 40, 1920, 1080);
            Assert.That(r, Is.EqualTo(Rect.MinMaxRect(0f, 0f, 1920f, 1040f)));
        }
    }
}
