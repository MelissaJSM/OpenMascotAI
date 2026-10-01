using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 파일 색인 — 매칭·제외·경계·캐시(순수)와 임시 폴더 스캔·증분(통합).
    /// FileIndex는 전역 상태라 TearDown에서 반드시 비활성으로 되돌린다.
    /// 상주 감시(FileSystemWatcher)는 타이밍 취약이라 여기서 다루지 않는다(수동 실측).
    /// </summary>
    public class FileIndexTests
    {
        string _root, _data;

        [SetUp]
        public void SetUp()
        {
            var baseDir = Path.Combine(Path.GetTempPath(), "omai-fileindex-" + Path.GetRandomFileName());
            _root = Path.Combine(baseDir, "root");
            _data = Path.Combine(baseDir, "data");
            Directory.CreateDirectory(_root);
            Directory.CreateDirectory(_data);
        }

        [TearDown]
        public void TearDown()
        {
            FileIndex.Start(null);
            try { Directory.Delete(Path.GetDirectoryName(_root), true); } catch (System.Exception) { }
        }

        // ── 기본 범위(D31 잔여, K3 검토) ────────────────────────────────────
        [Test]
        public void DefaultRoots_DownloadsComesFromKnownFolderLookup()
        {
            // 다운로드는 홈 아래 고정 이름이 아니라 JarvisPaths의 알려진 폴더 조회로 정한다 — 위치를 옮긴 PC에서 다른 곳을 색인했다.
            string home = Path.Combine(_root, "home"), moved = Path.Combine(_root, "MovedDownloads");
            var paths = new JarvisPaths(home, Path.Combine(home, "Desktop"), _ => null, null,
                                        key => key == JarvisPaths.DownloadsKey ? moved : null);
            var roots = FileIndex.DefaultRoots(paths);
            CollectionAssert.Contains(roots, moved);
            CollectionAssert.DoesNotContain(roots, Path.Combine(home, "Downloads"));
        }

        [Test]
        public void DefaultRoots_LookupFails_FallsBackToHomeDownloads()
        {
            string home = Path.Combine(_root, "home");
            var paths = new JarvisPaths(home, Path.Combine(home, "Desktop"), _ => null, null, _ => null);
            CollectionAssert.Contains(FileIndex.DefaultRoots(paths), Path.Combine(home, "Downloads"));
        }

        [Test]
        public void DefaultRoots_UnknownHome_NeverAddsRelativeDownloads()
        {
            // 홈을 모르면(빈 값) 상대 경로 "Downloads"를 루트로 넣지 않는다 — 작업 폴더 기준으로 엉뚱한 곳을 색인하지 않게(종전 가드 유지).
            var paths = new JarvisPaths("", "", _ => null, null, _ => null);
            foreach (var r in FileIndex.DefaultRoots(paths)) Assert.IsTrue(Path.IsPathRooted(r), r);
        }

        // ── 매칭(순수) ──────────────────────────────────────────────────────
        [TestCase("보고서", @"C:\u\문서\보고서_최종.txt", true)]
        [TestCase("*보고서*", @"C:\u\문서\보고서_최종.txt", true)]
        [TestCase("보고서", @"C:\u\문서\메모.txt", false)]
        [TestCase("*.png", @"C:\u\사진\a.png", true)]
        [TestCase("*.png", @"C:\u\사진\a.pngx", false)]
        [TestCase("repor?.txt", @"C:\u\report.txt", true)]
        [TestCase(@"문서\보고", @"C:\u\문서\보고서.txt", true)]     // '\' 포함 → 전체 경로 매칭
        [TestCase(@"사진\보고", @"C:\u\문서\보고서.txt", false)]
        public void BuildMatcher_Table(string pattern, string path, bool expected)
            => Assert.AreEqual(expected, FileIndex.BuildMatcher(pattern)(path));

        [TestCase(".git", true)]
        [TestCase(".venv", true)]
        [TestCase("node_modules", true)]
        [TestCase("Library", true)]
        [TestCase("__pycache__", true)]
        [TestCase("obj", true)]
        [TestCase("AppData", true)]   // 감시 이벤트는 이름 규칙만 보므로 프로필 감시의 Temp 폭주 차단
        [TestCase("venv", true)]      // 프로필 실측(2026-08-28) 상한 초과 주범 — 개발 캐시 4종
        [TestCase("Temp", true)]
        [TestCase("Logs", true)]
        [TestCase("Builds", true)]
        [TestCase("문서", false)]
        [TestCase("Libraries", false)]
        public void IsExcludedDirName_Table(string name, bool expected)
            => Assert.AreEqual(expected, FileIndex.IsExcludedDirName(name));

        [TestCase(@"C:\A\Docs\x.txt", @"C:\A\Docs", true)]
        [TestCase(@"C:\A\Docs", @"C:\A\Docs", true)]
        [TestCase(@"C:\A\Docs\", @"C:\A\Docs", true)]
        [TestCase(@"C:\A\DocsEvil\x.txt", @"C:\A\Docs", false)]   // 경계 확인 — 접두 문자열 오탐 금지
        [TestCase(@"C:\A", @"C:\A\Docs", false)]
        public void IsUnderRoot_Table(string path, string root, bool expected)
            => Assert.AreEqual(expected, FileIndex.IsUnderRoot(path, root));

        /// <summary>캐시 v2 왕복 — 저장 후 완전 리셋하고 재기동하면 재스캔(10초 지연) 전에
        /// 캐시 로드만으로 검색이 되는지. 포맷은 내부지만 왕복 동작으로 계약을 못 박는다.</summary>
        [Test]
        public void Cache_RoundTrips_AcrossRestart()
        {
            BuildTree();
            StartOnTemp();
            FileIndex.SaveCacheNowForTest();
            FileIndex.Start(null);   // 완전 리셋(비활성)
            Assert.IsNull(FileIndex.Search("보고서", 50));

            FileIndex.Start(_data, new[] { _root }, log: null, watch: false);
            for (int i = 0; i < 300 && !FileIndex.IsReady; i++) System.Threading.Thread.Sleep(10);
            Assert.IsTrue(FileIndex.IsReady, "캐시 로드만으로 준비돼야 한다(재스캔은 10초 뒤)");
            var r = FileIndex.Search("보고서", 50);
            Assert.AreEqual(1, r.Count);
            StringAssert.EndsWith("보고서.txt", r[0]);
        }

        // ── 기동 판정(P25) ──────────────────────────────────────────────────
        // 자비스가 꺼져 있으면(새 설치 기본) 색인 설정이 켜져 있어도 사용자 폴더를 훑지 않는다 — 새 설치 첫 실행에서
        // 27만 9천 개를 색인하고 감시하던 문제(보고서 P25). 판정 키가 같으면 JarvisHost가 재기동하지 않는다.
        [Test]
        public void PlanFor_JarvisOff_StopsIndex_EvenWhenIndexSettingIsOn()
        {
            var j = new OpenMascotAI.Settings.JarvisSettings { enabled = false, fileIndexOn = true, fileIndexWatch = true };
            Assert.IsFalse(FileIndex.PlanFor(j).run);
        }

        [Test]
        public void PlanFor_JarvisOn_FollowsIndexSettings()
        {
            var j = new OpenMascotAI.Settings.JarvisSettings { enabled = true, fileIndexOn = true, fileIndexAllDrives = true, fileIndexWatch = false };
            var plan = FileIndex.PlanFor(j);
            Assert.IsTrue(plan.run);
            Assert.IsTrue(plan.allDrives);
            Assert.IsFalse(plan.watch);
            j.fileIndexOn = false;
            Assert.IsFalse(FileIndex.PlanFor(j).run, "색인 설정을 끄면 자비스가 켜져 있어도 정지");
        }

        [Test]
        public void PlanFor_Stopped_KeyIgnoresScope()
        {
            // 꺼진 동안 범위·감시를 바꿔도 키가 같아 재기동(전체 재스캔)이 일어나지 않는다.
            var a = new OpenMascotAI.Settings.JarvisSettings { enabled = false, fileIndexAllDrives = false, fileIndexWatch = true };
            var b = new OpenMascotAI.Settings.JarvisSettings { enabled = false, fileIndexAllDrives = true, fileIndexWatch = false };
            var c = new OpenMascotAI.Settings.JarvisSettings { enabled = true, fileIndexOn = false, fileIndexAllDrives = true };
            Assert.AreEqual(FileIndex.PlanFor(a), FileIndex.PlanFor(b));
            Assert.AreEqual(FileIndex.PlanFor(a), FileIndex.PlanFor(c));
            Assert.AreEqual(FileIndex.PlanFor(a), FileIndex.PlanFor(null), "설정 없음도 정지");
        }

        // ── 통합(임시 폴더) ─────────────────────────────────────────────────
        void BuildTree()
        {
            File.WriteAllText(Path.Combine(_root, "보고서.txt"), "");
            Directory.CreateDirectory(Path.Combine(_root, "sub"));
            File.WriteAllText(Path.Combine(_root, "sub", "b.png"), "");
            Directory.CreateDirectory(Path.Combine(_root, ".git"));
            File.WriteAllText(Path.Combine(_root, ".git", "c.txt"), "");
            Directory.CreateDirectory(Path.Combine(_root, "node_modules"));
            File.WriteAllText(Path.Combine(_root, "node_modules", "d.js"), "");
        }

        void StartOnTemp()
        {
            FileIndex.Start(_data, new[] { _root }, log: null, watch: false);
            FileIndex.RescanNow();   // 백그라운드와 무관하게 결정적으로
        }

        [Test]
        public void Scan_IndexesFilesAndDirs_ExcludingNoise()
        {
            BuildTree();
            StartOnTemp();
            Assert.IsTrue(FileIndex.IsReady);
            var r = FileIndex.Search("보고서", 50);
            Assert.AreEqual(1, r.Count);
            StringAssert.EndsWith("보고서.txt", r[0]);
            CollectionAssert.AreEqual(new[] { "[dir] " + Path.Combine(_root, "sub") }, FileIndex.Search("sub", 50));
            Assert.AreEqual(0, FileIndex.Search("c.txt", 50).Count, ".git 안은 색인 제외");
            Assert.AreEqual(0, FileIndex.Search("d.js", 50).Count, "node_modules 안은 색인 제외");
        }

        [Test]
        public void Search_FallsBackToNull_WhenNotReadyOrOutsideRoot()
        {
            FileIndex.Start(null);
            Assert.IsNull(FileIndex.Search("x", 50), "미준비면 null(호출자 폴백)");
            BuildTree();
            StartOnTemp();
            Assert.IsNull(FileIndex.Search("x", 50, @"C:\definitely\outside"), "색인 밖 root면 null");
            Assert.IsNotNull(FileIndex.Search("보고서", 50, _root), "색인 루트 하위 root는 색인으로");
        }

        [Test]
        public void NotifyCreatedAndDeleted_UpdateIndex()
        {
            BuildTree();
            StartOnTemp();
            var extra = Path.Combine(_root, "새파일.md");
            File.WriteAllText(extra, "");
            FileIndex.NotifyCreated(extra, _root);
            Assert.AreEqual(1, FileIndex.Search("새파일", 50).Count);

            FileIndex.NotifyDeleted(Path.Combine(_root, "sub"));
            Assert.AreEqual(0, FileIndex.Search("b.png", 50).Count, "폴더 삭제는 하위까지 일괄 제거");
            Assert.AreEqual(0, FileIndex.Search("sub", 50).Count);
        }

        [Test]
        public void CandidateFiles_ListsIndexedFilesOnly_WithRootScopeAndNameFilter()
        {
            FileIndex.Start(null);
            Assert.IsNull(FileIndex.CandidateFiles(null, _ => true, 100), "미준비면 null(호출자 폴백)");
            BuildTree();
            StartOnTemp();
            var all = FileIndex.CandidateFiles(null, _ => true, 100);
            Assert.AreEqual(2, all.Count, "파일만 — 폴더·제외 폴더(.git/node_modules) 내부는 빠진다");
            CollectionAssert.Contains(all, Path.Combine(_root, "보고서.txt"));
            CollectionAssert.Contains(all, Path.Combine(_root, "sub", "b.png"));
            Assert.IsNull(FileIndex.CandidateFiles(@"C:\definitely\outside", _ => true, 100), "색인 밖 root면 null");
            CollectionAssert.AreEqual(new[] { Path.Combine(_root, "sub", "b.png") },
                FileIndex.CandidateFiles(Path.Combine(_root, "sub"), _ => true, 100));
            CollectionAssert.AreEqual(new[] { Path.Combine(_root, "sub", "b.png") },
                FileIndex.CandidateFiles(null, n => n.EndsWith(".png"), 100), "이름 필터는 색인 안에서 적용");
        }

        /// <summary>내용 검색이 색인 경로를 실제로 타는지 — 색인은 .git을 후보에서 빼고
        /// 기존 워크는 빼지 않으므로, 결과 차이가 곧 어느 경로를 탔는지의 증거다.</summary>
        [Test]
        public void FileGrep_RoutesThroughIndex_WhenReady_FallsBackWhenOff()
        {
            BuildTree();
            File.WriteAllText(Path.Combine(_root, ".git", "c.txt"), "needle\n");
            StartOnTemp();
            var paths = new JarvisPaths(_root, _root, _ => null);
            var args = new ToolArgs(new Dictionary<string, object> { ["query"] = "needle", ["root"] = _root, ["pattern"] = "*.txt" });

            var viaIndex = FileGrep.Search(paths, args, System.Threading.CancellationToken.None, 5000, 1000);
            Assert.IsTrue(viaIndex.Ok);
            StringAssert.Contains(FileGrep.NoMatchMessage, viaIndex.Output, "색인 경로면 .git는 후보에 없다");

            FileIndex.Start(null);   // 색인 끔 — 기존 워크 폴백
            var legacy = FileGrep.Search(paths, args, System.Threading.CancellationToken.None, 5000, 1000);
            Assert.IsTrue(legacy.Ok);
            StringAssert.Contains("c.txt", legacy.Output, "폴백 워크는 .git도 훑는다(종전 동작 보존)");
        }

        [Test]
        public void NotifyCreated_Directory_IndexesItsSubtree()
        {
            BuildTree();
            StartOnTemp();
            var moved = Path.Combine(_root, "옮긴폴더");
            Directory.CreateDirectory(moved);
            File.WriteAllText(Path.Combine(moved, "안쪽.txt"), "");
            FileIndex.NotifyCreated(moved, _root);   // 폴더째 이동 — 이벤트는 폴더 하나만 온다
            Assert.AreEqual(1, FileIndex.Search("안쪽", 50).Count);
        }
    }
}
