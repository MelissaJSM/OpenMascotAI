using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>4차 스펙 — 유사 해석(별칭 단계)·브라우저 통째 닫기 가드·탭 스크립트·사용자 별칭 이름 목록.</summary>
    public class JarvisBatch4Tests
    {
        string _dir; JarvisPaths _paths;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "jarvis-b4-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _paths = new JarvisPaths(_dir, _dir, _ => null);
            UserAliases.Initialize(null);
        }

        [TearDown] public void TearDown() { UserAliases.Initialize(null); try { Directory.Delete(_dir, true); } catch { } }

        // ── AppAliases.ResolveTargetEx ──
        [Test]
        public void ResolveTargetEx_AsrSlip_AutoPicksAliasKey()
        {
            var t = AppAliases.ResolveTargetEx("위드", _paths, false, out var picked, out var sug);
            Assert.AreEqual("워드", picked, "'위드'는 별칭 '워드'로 알아듣는다");
            StringAssert.Contains("WINWORD", t.ToUpperInvariant());
            Assert.AreEqual(0, sug.Count);
        }

        [Test]
        public void ResolveTargetEx_KoreanPronunciationOfEnglishApp_AutoPicks_DespiteBothKeys()
        {
            var t = AppAliases.ResolveTargetEx("노숀", _paths, false, out var picked, out var sug);
            Assert.AreEqual("노션", picked, "노션/notion 두 키가 같은 exe라 동점이 아니다(리뷰 I1)");
            StringAssert.Contains("Notion", t); Assert.AreEqual(0, sug.Count);
            AppAliases.ResolveTargetEx("디스크", _paths, false, out var p2, out var s2);
            Assert.IsNull(p2, "'디스크'는 작업 관리자(task manager)로 자동 실행되지 않는다(리뷰 I2)");
            AppAliases.ResolveTargetEx("노트", _paths, false, out var p3, out _);
            Assert.IsNull(p3, "'노트'는 유니티로 자동 실행되지 않는다(리뷰 M1)");
        }

        [Test]
        public void FuzzyAliasName_ForProcessLookup()
        {
            Assert.AreEqual("워드", AppAliases.FuzzyAliasName("위드", out _));
            Assert.IsNull(AppAliases.FuzzyAliasName("파워셀", out var sug)); Assert.IsTrue(sug.Count > 0);
            Assert.IsNull(AppAliases.FuzzyAliasName(@"C:\x.exe", out _));
        }

        [Test]
        public void ResolveTargetEx_ShellHostLookalike_NeverAutoPicks()
        {
            var t = AppAliases.ResolveTargetEx("파워셀", _paths, false, out var picked, out var sug);
            Assert.IsNull(picked, "셸 호스트는 정확 일치만");
            Assert.AreEqual("파워셀", t);
            Assert.IsTrue(sug.Exists(s => s.IndexOf("powershell", StringComparison.OrdinalIgnoreCase) >= 0 || s == "파워셸"), string.Join(",", sug));
        }

        [Test]
        public void ResolveTargetEx_ExactAndPathLike_Untouched()
        {
            Assert.AreEqual("notepad.exe", AppAliases.ResolveTargetEx("메모장", _paths, false, out var p1, out var s1)); Assert.IsNull(p1); Assert.AreEqual(0, s1.Count);
            var missing = Path.Combine(_dir, "없는파일.exe");
            Assert.AreEqual(missing, AppAliases.ResolveTargetEx(missing, _paths, false, out var p2, out var s2), "경로처럼 생긴 입력은 유사 매칭하지 않는다");
            Assert.IsNull(p2); Assert.AreEqual(0, s2.Count);
        }

        [Test]
        public void ResolveTargetEx_UserAlias_JoinsCandidates()
        {
            UserAliases.Initialize(_dir);
            File.WriteAllText(UserAliases.FilePath, "회사 메신저 = " + Path.Combine(_dir, "msg.exe") + "\n");
            File.WriteAllText(Path.Combine(_dir, "msg.exe"), "");
            var t = AppAliases.ResolveTargetEx("회사메신져", _paths, false, out var picked, out _);
            Assert.AreEqual("회사 메신저", picked);
            StringAssert.EndsWith("msg.exe", t);
        }

        // ── AppTools 순수 헬퍼 ──
        [Test]
        public void PickProcessName_UniqueSkeleton_NotShell_NotTie()
        {
            Assert.AreEqual("Discord", AppTools.PickProcessName("디스코드", new[] { "Discord", "chrome", "notepad" }));
            Assert.IsNull(AppTools.PickProcessName("파워셀", new[] { "powershell" }), "셸 호스트 제외");
            Assert.AreEqual("wide", AppTools.PickProcessName("위드", new[] { "WINWORD", "wide" }), "WINWORD는 뼈대가 달라 wide만 남는다");
            Assert.IsNull(AppTools.PickProcessName("위드", new[] { "word", "wide" }), "동점이면 없음");
            Assert.AreEqual("chrome", AppTools.PickProcessName("chrome", new[] { "chrome" }));
        }

        [Test]
        public void BrowserTabGuard_OnlyForTitleFallbackOnBrowser()
        {
            var msg = AppTools.BrowserTabGuard("치지직", true, new[] { "chrome" });
            StringAssert.Contains("close_browser_tab('치지직')", msg); StringAssert.Contains("close_app('chrome')", msg);
            Assert.IsNull(AppTools.BrowserTabGuard("치지직", false, new[] { "chrome" }), "프로세스 이름으로 잡혔으면 그대로");
            Assert.IsNull(AppTools.BrowserTabGuard("크롬", true, new[] { "chrome" }), "브라우저 이름 자체면 통째 닫기");
            Assert.IsNull(AppTools.BrowserTabGuard("chrome", true, new[] { "chrome" }));
            Assert.IsNull(AppTools.BrowserTabGuard("카카오톡", true, new[] { "KakaoTalk" }), "브라우저가 아니면 기존 동작");
            Assert.IsNull(AppTools.BrowserTabGuard("x", true, new string[0]));
            Assert.IsNotNull(AppTools.BrowserTabGuard("치지직", true, new[] { "notepad", "chrome" }), "브라우저가 섞여 있어도 막는다(리뷰 I4)");
            Assert.IsNull(AppTools.BrowserTabGuard("Google Chrome", true, new[] { "chrome" }), "브라우저 정식 이름은 통째 닫기(리뷰 M4)");
            Assert.IsNull(AppTools.BrowserTabGuard("Microsoft Edge", true, new[] { "msedge" }));
        }

        [Test]
        public void IsBrowserTabQuery()
        {
            Assert.IsTrue(WindowTools.IsBrowserTabQuery("chrome", "치지직"));
            Assert.IsFalse(WindowTools.IsBrowserTabQuery("chrome", "크롬"));
            Assert.IsFalse(WindowTools.IsBrowserTabQuery("msedge", "edge"));
            Assert.IsFalse(WindowTools.IsBrowserTabQuery("chrome", "Google Chrome"));
            Assert.IsFalse(WindowTools.IsBrowserTabQuery("msedge", "Microsoft Edge"));
            Assert.IsFalse(WindowTools.IsBrowserTabQuery("notepad", "치지직"));
            Assert.IsFalse(WindowTools.IsBrowserTabQuery("chrome", ""));
        }

        // ── BrowserTools 탭 스크립트 ──
        [Test]
        public void TabScript_Shape_AndReadsTitleFromEnv()
        {
            // 부록 S5 — 탭 제목은 스크립트에 끼우지 않고 $env:OMA_TAB_TITLE로 읽는다(따옴표·특수문자 조립 틈 제거).
            var s = BrowserTools.TabScript(4242);
            StringAssert.Contains("FromHandle([IntPtr]4242)", s);
            StringAssert.Contains("$ct::Tab)", s); StringAssert.Contains("$ct::TabItem)", s);
            StringAssert.Contains("SelectionItemPattern", s); StringAssert.Contains("InvokePattern", s);
            StringAssert.Contains("$needle = [string]$env:OMA_TAB_TITLE", s);
            StringAssert.DoesNotContain("$needle = '", s, "제목 값을 스크립트에 끼우지 않는다");
            StringAssert.Contains("[string]$t.Current.Name", s, "이름이 null인 탭에서 죽지 않게");
            StringAssert.Contains("exit 4", s); StringAssert.Contains("exit 5", s);
            Assert.Less(s.IndexOf("$ct::Tab)", StringComparison.Ordinal), s.IndexOf("TreeScope]::Children", StringComparison.Ordinal), "탭 스트립을 먼저 찾고 자식만 훑는다");
        }

        [Test]
        public void ParseTabOutput()
        {
            BrowserTools.ParseTabOutput("tab: 치지직 - 방송\r\ntab: YouTube\r\nclosed: 치지직 - 방송\r\n", out var tabs, out var closed);
            CollectionAssert.AreEqual(new[] { "치지직 - 방송", "YouTube" }, tabs);
            Assert.AreEqual("치지직 - 방송", closed);
            BrowserTools.ParseTabOutput("", out var none, out var c2);
            Assert.AreEqual(0, none.Count); Assert.IsNull(c2);
        }

        // ── UserAliases.Names ──
        [Test]
        public void UserAliasNames_SplitByTargetKind()
        {
            UserAliases.Initialize(_dir);
            File.WriteAllText(UserAliases.FilePath, "우리 위키 = https://wiki.example.com\n회사 메신저 = C:\\\\apps\\\\msg.exe\n# 주석\n");
            CollectionAssert.AreEqual(new[] { "우리 위키" }, UserAliases.Names(sites: true));
            CollectionAssert.AreEqual(new[] { "회사 메신저" }, UserAliases.Names(sites: false));
            UserAliases.Initialize(null);
            Assert.AreEqual(0, UserAliases.Names(true).Count);
        }
    }
}
