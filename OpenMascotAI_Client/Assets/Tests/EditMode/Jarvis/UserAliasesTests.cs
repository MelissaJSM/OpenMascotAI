using System;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 사용자 별칭(aliases.txt) — 파서(순수)와 파일 재로드·내장표 우선순위.
    /// UserAliases는 전역 상태라 TearDown에서 반드시 미초기화로 되돌린다
    /// (AppAliases/WebTools 픽스처가 순서에 따라 오염되지 않게).
    /// </summary>
    public class UserAliasesTests
    {
        string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "omai-useralias-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            UserAliases.Initialize(null);
            try { Directory.Delete(_dir, true); } catch (Exception) { }
        }

        // ── Parse (순수) ────────────────────────────────────────────────────
        [Test]
        public void Parse_Basic()
        {
            var m = UserAliases.Parse("치지직생방 = https://chzzk.naver.com/lives\n포토샵 = C:\\a\\p.exe");
            Assert.AreEqual(2, m.Count);
            Assert.AreEqual("https://chzzk.naver.com/lives", m["치지직생방"]);
            Assert.AreEqual("C:\\a\\p.exe", m["포토샵"]);
        }

        [Test]
        public void Parse_IgnoresCommentsAndBlank()
        {
            var m = UserAliases.Parse("# 주석\n\n// 주석2\n  \r\na = b\n");
            Assert.AreEqual(1, m.Count);
            Assert.AreEqual("b", m["a"]);
        }

        [Test]
        public void Parse_KeepsEqualsInsideTarget()
        {
            var m = UserAliases.Parse("검색 = https://x.y/search?q=a=b");
            Assert.AreEqual("https://x.y/search?q=a=b", m["검색"]);
        }

        [TestCase("등호없는줄")]
        [TestCase("= 대상만")]
        [TestCase("이름만 =")]
        [TestCase("   =   ")]
        public void Parse_SkipsInvalidLine(string line)
            => Assert.AreEqual(0, UserAliases.Parse(line).Count);

        [Test]
        public void Parse_LastEntryWins()
        {
            var m = UserAliases.Parse("a = 1\na = 2");
            Assert.AreEqual("2", m["a"]);
        }

        [Test]
        public void Parse_KeysAreCaseInsensitive()
        {
            var m = UserAliases.Parse("Chzzk = https://chzzk.naver.com/");
            Assert.IsTrue(m.ContainsKey("chzzk"));
        }

        // ── 파일 조회·재로드 ─────────────────────────────────────────────────
        [Test]
        public void Lookup_Uninitialized_ReturnsNull()
        {
            UserAliases.Initialize(null);
            Assert.IsNull(UserAliases.Lookup("아무거나"));
        }

        [Test]
        public void Initialize_CreatesCommentedTemplate()
        {
            UserAliases.Initialize(_dir);
            var path = UserAliases.FilePath;
            Assert.IsTrue(File.Exists(path));
            StringAssert.StartsWith("#", File.ReadAllText(path).TrimStart());
            Assert.IsNull(UserAliases.Lookup("치지직생방"));   // 템플릿 예시는 주석 상태
        }

        [Test]
        public void Lookup_ReloadsWhenFileChanges()
        {
            UserAliases.Initialize(_dir);
            var path = UserAliases.FilePath;
            File.WriteAllText(path, "포토샵 = C:\\a\\p.exe");
            Assert.AreEqual("C:\\a\\p.exe", UserAliases.Lookup("포토샵"));

            File.WriteAllText(path, "포토샵 = C:\\b\\q.exe");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(10));   // 저장 시각 변화 보장
            Assert.AreEqual("C:\\b\\q.exe", UserAliases.Lookup("포토샵"));
        }

        // ── 내장표와의 우선순위 ──────────────────────────────────────────────
        [Test]
        public void AppResolve_UserAliasOverridesBuiltin()
        {
            UserAliases.Initialize(_dir);
            File.WriteAllText(UserAliases.FilePath, "메모장 = C:\\custom\\note.exe");
            Assert.AreEqual("C:\\custom\\note.exe", AppAliases.Resolve("메모장"));

            UserAliases.Initialize(null);
            Assert.AreEqual("notepad.exe", AppAliases.Resolve("메모장"));   // 미초기화면 내장표 그대로
        }

        [Test]
        public void SiteUrl_UserAliasOverridesBuiltin()
        {
            UserAliases.Initialize(_dir);
            File.WriteAllText(UserAliases.FilePath, "유튜브 = https://youtu.be/");
            Assert.AreEqual("https://youtu.be/", WebTools.SiteUrl("유튜브"));
        }

        [Test]
        public void SiteUrl_UserAppPath_FallsThroughToBuiltin()
        {
            // 앱 경로가 등록된 이름은 사이트 조회에서 제외 — 내장 사이트표가 그대로 이긴다
            UserAliases.Initialize(_dir);
            File.WriteAllText(UserAliases.FilePath, "유튜브 = C:\\x\\y.exe");
            Assert.AreEqual("https://www.youtube.com/", WebTools.SiteUrl("유튜브"));
        }

        // ── register_alias 실행부 ────────────────────────────────────────────
        static ToolOutcome Register(string name, string target)
            => UserAliases.RegisterAsync(name, target).GetAwaiter().GetResult();

        [Test]
        public void Register_InvalidName_Refused()
        {
            Assert.AreEqual("missing name", Register(null, "x").Error);
            Assert.AreEqual("invalid_name", Register("이름=금지", "x").Error);
        }

        [Test]
        public void Register_Uninitialized_NotReady()
        {
            UserAliases.Initialize(null);
            Assert.AreEqual("not_ready", Register("포토샵", "C:\\x.exe").Error);
        }

        [Test]
        public void Register_MissingAppPath_Refused()
        {
            // 모델이 지어낸 실행 경로가 별칭 파일에 눌러앉지 않게 — 실존 확인
            UserAliases.Initialize(_dir);
            var r = Register("포토샵", Path.Combine(_dir, "없는파일.exe"));
            Assert.AreEqual("target_not_found", r.Error);
        }

        [Test]
        public void Register_UnresolvableUrl_Refused()
        {
            // .invalid TLD는 RFC상 항상 NXDOMAIN — 오프라인에서도 DNS 실패로 같은 결과
            UserAliases.Initialize(_dir);
            var r = Register("가짜", "https://definitely-not-real-9x8y7z.invalid/");
            Assert.AreEqual("host_not_found", r.Error);
        }

        [Test]
        public void Register_ExistingAppPath_AppendsAndResolves()
        {
            UserAliases.Initialize(_dir);
            var exe = Path.Combine(_dir, "p.exe");
            File.WriteAllText(exe, "");
            var r = Register("포토샵", exe);
            Assert.IsTrue(r.Ok, r.Error + " " + r.Output);
            Assert.AreEqual(exe, UserAliases.Lookup("포토샵"));
            StringAssert.Contains("포토샵 = " + exe, File.ReadAllText(UserAliases.FilePath));   // 템플릿 주석 보존 + 추가
        }

        [Test]
        public void Register_SameNameAgain_LastWins()
        {
            UserAliases.Initialize(_dir);
            var a = Path.Combine(_dir, "a.exe"); File.WriteAllText(a, "");
            var b = Path.Combine(_dir, "b.exe"); File.WriteAllText(b, "");
            Assert.IsTrue(Register("도구", a).Ok);
            Assert.IsTrue(Register("도구", b).Ok);
            Assert.AreEqual(b, UserAliases.Lookup("도구"));
        }
    }
}
