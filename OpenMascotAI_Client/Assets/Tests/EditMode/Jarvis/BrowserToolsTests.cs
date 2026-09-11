using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>get_browser_url의 순수 부분 — 브라우저 판정·창 선택·URL 정규화·출력 파싱(3차 스펙 §3). 실제 UIA는 수동 실측.</summary>
    public class BrowserToolsTests
    {
        [Test]
        public void IsBrowserProcess()
        {
            foreach (var p in new[] { "chrome", "msedge", "firefox", "brave", "whale", "opera", "vivaldi", "chromium", "Chrome.exe", "MSEDGE" })
                Assert.IsTrue(BrowserTools.IsBrowserProcess(p), p);
            foreach (var p in new[] { "notepad", "explorer", "", null, "chromedriver" })
                Assert.IsFalse(BrowserTools.IsBrowserProcess(p), p ?? "null");
        }

        [Test]
        public void NormalizeUrl()
        {
            Assert.AreEqual("https://example.com/path", BrowserTools.NormalizeUrl(" example.com/path "));
            Assert.AreEqual("http://localhost:8000/", BrowserTools.NormalizeUrl("http://localhost:8000/"));
            Assert.AreEqual("chrome://settings/", BrowserTools.NormalizeUrl("chrome://settings/"));
            Assert.AreEqual("about:blank", BrowserTools.NormalizeUrl("about:blank"));
            Assert.IsNull(BrowserTools.NormalizeUrl(""));
            Assert.IsNull(BrowserTools.NormalizeUrl(null));
            Assert.IsNull(BrowserTools.NormalizeUrl("오늘 날씨 어때"), "검색어 입력 중이면 주소가 아니다");
        }

        [Test]
        public void ParseOutput_FirstNonEmptyLine()
        {
            Assert.AreEqual("example.com", BrowserTools.ParseOutput("\r\n  \r\nexample.com\r\nsecond\r\n"));
            Assert.IsNull(BrowserTools.ParseOutput("   \r\n"));
            Assert.IsNull(BrowserTools.ParseOutput(null));
        }

        [Test]
        public void UiaScript_TargetsHandle_AndPrefersAddressEdit()
        {
            var s = BrowserTools.UiaScript(123456);
            StringAssert.Contains("FromHandle([IntPtr]123456)", s);
            StringAssert.Contains("UIAutomationClient", s);
            StringAssert.Contains("ControlType]::Document", s);
            StringAssert.Contains("ControlType]::Edit", s);
            StringAssert.DoesNotContain("FindAll(", s, "페이지 전체 트리를 끌어오지 않는다");
            StringAssert.Contains("FindFirst(", s);
            StringAssert.Contains("ValuePattern", s);
            Assert.Less(s.IndexOf("ControlType]::Document", StringComparison.Ordinal), s.IndexOf("ControlType]::Edit", StringComparison.Ordinal), "Document 값을 먼저 본다");
        }

        static Win32.WindowInfo W(long h, string proc, bool min = false) => new Win32.WindowInfo { Handle = (IntPtr)h, Process = proc, Title = proc + " title", Minimized = min };

        [Test]
        public void PickBrowserWindow_ForegroundFirst_ThenFirstVisibleBrowser()
        {
            var live = new List<Win32.WindowInfo> { W(1, "notepad"), W(2, "chrome", min: true), W(3, "msedge"), W(4, "firefox") };
            Assert.AreEqual((IntPtr)3, BrowserTools.PickBrowserWindow(live, (IntPtr)3).Handle, "포그라운드가 브라우저");
            Assert.AreEqual((IntPtr)3, BrowserTools.PickBrowserWindow(live, (IntPtr)1).Handle, "포그라운드가 메모장이면 최소화되지 않은 첫 브라우저");
            Assert.AreEqual((IntPtr)2, BrowserTools.PickBrowserWindow(new List<Win32.WindowInfo> { W(2, "chrome", min: true) }, IntPtr.Zero).Handle, "전부 최소화면 그중 첫 것");
            Assert.IsNull(BrowserTools.PickBrowserWindow(new List<Win32.WindowInfo> { W(1, "notepad") }, (IntPtr)1));
            Assert.IsNull(BrowserTools.PickBrowserWindow(null, IntPtr.Zero));
        }
    }
}
