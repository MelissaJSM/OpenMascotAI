using System.Runtime.InteropServices;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tests
{
    public class Win32LayoutTests
    {
        [Test]
        public void Input_Is40BytesOnX64()
        {
            Assert.AreEqual(40, Marshal.SizeOf(typeof(Win32.INPUT)));
        }

        [Test]
        public void Rect_Is16Bytes()
        {
            Assert.AreEqual(16, Marshal.SizeOf(typeof(Win32.RECT)));
        }

        [Test]
        public void ListMonitors_ReturnsAtLeastOne()
        {
            var monitors = Win32.ListMonitors();
            Assert.GreaterOrEqual(monitors.Count, 1);
        }

        [Test]
        public void ListWindows_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => Win32.ListWindows(pid => ""));
        }
    }
}
