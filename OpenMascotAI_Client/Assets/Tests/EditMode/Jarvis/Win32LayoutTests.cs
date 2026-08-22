using System.Linq;
using System.Reflection;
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

        /// <summary>배치모드에는 보이는 창이 하나도 없을 수 있다 — 개수가 아니라 각 항목의 형태를 확인한다.</summary>
        [Test]
        public void ListWindows_ReturnsEntriesWithTitles()
        {
            var windows = Win32.ListWindows(pid => "");
            Assert.IsNotNull(windows);
            foreach (var w in windows)
            {
                Assert.IsFalse(string.IsNullOrEmpty(w.Title), "제목 없는 창이 목록에 들어감");
                Assert.Greater(w.Pid, 0, "pid가 0 이하");
                Assert.GreaterOrEqual(w.Monitor, 1, "모니터 번호는 1부터");
            }
        }

        /// <summary>
        /// IL2CPP는 클로저/인스턴스 델리게이트를 네이티브로 마샬할 수 없다(런타임 NotSupportedException).
        /// EnumWindows·EnumDisplayMonitors 콜백은 반드시 [AOT.MonoPInvokeCallback]이 붙은 static이어야 한다.
        /// </summary>
        [Test]
        public void Callbacks_AreStaticMethods()
        {
            var callbacks = typeof(Win32)
                .GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes(typeof(AOT.MonoPInvokeCallbackAttribute), false).Length > 0)
                .ToList();
            Assert.GreaterOrEqual(callbacks.Count, 2, "정적 P/Invoke 콜백이 2개 미만(EnumWindows·EnumDisplayMonitors)");
            Assert.IsTrue(callbacks.TrueForAll(m => m.IsStatic));
        }
    }
}
