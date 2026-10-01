using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// search_in_files(내용 grep) — 줄 번호·이름 필터·바이너리 회피·상한을 확인한다.
    /// 상한은 "말없이 자르지 않는다"가 핵심이라, 걸렸을 때 마지막 줄이 붙는지까지 본다.
    /// </summary>
    public class FileGrepTests
    {
        string _dir; JarvisPaths _paths; IJarvisTool _grep;

        [SetUp] public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "jarvis-grep-" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir);
            _paths = new JarvisPaths(_dir, _dir, _ => null);   // 바탕화면 = 임시 폴더 → root를 안 줘도 여기를 훑는다
            foreach (var t in FileTools.Create(_paths)) if (t.Name == "search_in_files") _grep = t;
            Assert.IsNotNull(_grep, "search_in_files 도구가 등록되지 않았어요");
        }
        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        ToolOutcome Run(string json) => Run(json, CancellationToken.None);
        ToolOutcome Run(string json, CancellationToken ct)
            => Task.Run(() => _grep.RunAsync(Args(json), null, ct)).GetAwaiter().GetResult();
        static ToolArgs Args(string json) => new ToolArgs((Dictionary<string, object>)JarvisJson.Parse(json));
        static string J(string p) => p.Replace("\\", "\\\\");
        string Root => "\"root\":\"" + J(_dir) + "\"";
        void Write(string name, string text) => File.WriteAllText(Path.Combine(_dir, name), text);
        string Full(params string[] parts) => Path.GetFullPath(Path.Combine(_dir, Path.Combine(parts)));
        static int Lines(string s) => s.Split('\n').Length;

        // ── 클라우드 전용 파일(D31) — 내용 검색 한 번에 OneDrive가 온라인 전용 파일을 줄줄이 내려받지 않게 건너뛴다 ──
        [TestCase(0x20u, false)]          // ARCHIVE — 보통 파일
        [TestCase(0x1000u, true)]         // OFFLINE
        [TestCase(0x400000u, true)]       // RECALL_ON_DATA_ACCESS — OneDrive 온라인 전용
        [TestCase(0x40000u, true)]        // RECALL_ON_OPEN
        [TestCase(0x401020u, true)]       // 온라인 전용 + OFFLINE + ARCHIVE
        [TestCase(0x80020u, false)]       // PINNED + ARCHIVE — 이 PC에 받아 둔 파일
        [TestCase(0xFFFFFFFFu, false)]    // 특성을 못 읽음 — 판단하지 않는다(호출부가 폴백)
        public void IsCloudPlaceholder(uint attrs, bool expected)
            => Assert.AreEqual(expected, FileGrep.IsCloudPlaceholder(attrs));

        [Test]
        public void FindsMatch_ReportsFileLineNumberAndLine()
        {
            Write("note.txt", "first line\nhello world\nlast line\n");
            var r = Run("{\"query\":\"HELLO\"," + Root + "}");   // 대소문자 무시
            Assert.IsTrue(r.Ok, r.Error);
            // 경로는 find_files처럼 절대 경로로 적는다 — 모델이 그대로 read_text_file·open_path에 다시 넘기는 경로다.
            Assert.AreEqual(Full("note.txt") + ":2: hello world", r.Output);
            var shown = r.Output.Split(new[] { ":2: " }, System.StringSplitOptions.None)[0];
            Assert.IsTrue(Path.IsPathRooted(shown), "결과 경로가 절대 경로가 아니에요: " + shown);
        }

        [Test]
        public void SearchesDefaultRoots_WhenRootOmitted()
        {
            Write("memo.md", "계약서 초안\n");
            var r = Run("{\"query\":\"계약\"}");
            Assert.IsTrue(r.Ok, r.Error);
            Assert.AreEqual(Full("memo.md") + ":1: 계약서 초안", r.Output);
        }

        [Test]
        public void Max_LimitsHitCount()
        {
            for (int i = 0; i < 5; i++) Write("hit" + i + ".txt", "needle here\n");
            var r = Run("{\"query\":\"needle\",\"max\":2," + Root + "}");
            Assert.IsTrue(r.Ok, r.Error);
            Assert.AreEqual(2, Lines(r.Output), "max를 넘겨 찾았어요: " + r.Output);
            StringAssert.DoesNotContain(FileGrep.LimitMessage, r.Output, "max는 사용자가 정한 개수라 상한 안내를 붙이지 않는다");
        }

        [Test]
        public void Pattern_FiltersByName_AndDefaultSkipsUnknownExtensions()
        {
            Write("report.md", "needle\n");
            Write("notes.txt", "needle\n");
            Write("blob.dat", "needle\n");

            var md = Run("{\"query\":\"needle\",\"pattern\":\"*.md\"," + Root + "}").Output;
            StringAssert.Contains("report.md", md);
            StringAssert.DoesNotContain("notes.txt", md);

            var def = Run("{\"query\":\"needle\"," + Root + "}").Output;   // 기본 확장자 목록에 .dat는 없다
            StringAssert.Contains("notes.txt", def);
            StringAssert.DoesNotContain("blob.dat", def);
        }

        [Test]
        public void BinaryFile_IsSkipped_NotGarbled()
        {
            var bytes = new List<byte>(Encoding.ASCII.GetBytes("needle"));
            bytes.AddRange(new byte[] { 0x00, 0x01, 0xFF, 0x00 });
            File.WriteAllBytes(Path.Combine(_dir, "blob.txt"), bytes.ToArray());   // 확장자는 텍스트, 내용은 바이너리
            var r = Run("{\"query\":\"needle\"," + Root + "}");
            Assert.IsTrue(r.Ok, r.Error);
            Assert.AreEqual(FileGrep.NoMatchMessage, r.Output);
        }

        [Test]
        public void HugeFile_IsSkipped()
        {
            File.WriteAllText(Path.Combine(_dir, "big.log"), "needle\n" + new string('x', (int)FileGrep.MaxFileBytes + 16));
            Assert.AreEqual(FileGrep.NoMatchMessage, Run("{\"query\":\"needle\"," + Root + "}").Output);
        }

        [Test]
        public void EmptyQuery_IsBadArg()
        {
            Assert.AreEqual("bad_arg", Run("{\"query\":\"   \"," + Root + "}").Error);
            Assert.AreEqual("bad_arg", Run("{" + Root + "}").Error);
        }

        [Test]
        public void NoMatch_IsSuccessWithMessage_NotFailure()
        {
            Write("note.txt", "nothing to see\n");
            var r = Run("{\"query\":\"needle\"," + Root + "}");
            Assert.IsTrue(r.Ok, "일치가 없다고 실패로 돌려주면 모델이 오류라고 오해한다");
            Assert.AreEqual(FileGrep.NoMatchMessage, r.Output);
        }

        [Test]
        public void Cancellation_StopsScan_AndSaysSo()
        {
            Write("note.txt", "needle\n");
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                var r = Run("{\"query\":\"needle\"," + Root + "}", cts.Token);
                Assert.IsTrue(r.Ok, r.Error);
                StringAssert.Contains(FileGrep.LimitMessage, r.Output);
            }
        }

        [Test]
        public void FileCap_And_TimeBudget_AppendLimitNotice()
        {
            for (int i = 0; i < 3; i++) Write("hit" + i + ".txt", "needle\n");
            var args = Args("{\"query\":\"needle\"," + Root + "}");

            var capped = FileGrep.Search(_paths, args, CancellationToken.None, FileGrep.TimeBudgetMs, 1);
            Assert.IsTrue(capped.Ok);
            StringAssert.Contains(FileGrep.LimitMessage, capped.Output);

            var timedOut = FileGrep.Search(_paths, args, CancellationToken.None, -1, FileGrep.MaxFilesScanned);
            Assert.IsTrue(timedOut.Ok);
            StringAssert.Contains(FileGrep.LimitMessage, timedOut.Output);
            StringAssert.Contains(FileGrep.NoMatchMessage, timedOut.Output, "한 개도 못 훑었으면 그 사실도 남는다");
        }

        [Test]
        public void LongLine_IsTruncated()
        {
            Write("long.txt", "needle " + new string('y', 400) + "\n");
            var head = Full("long.txt") + ":1: ";
            var line = Run("{\"query\":\"needle\"," + Root + "}").Output.Split('\n')[0];
            StringAssert.StartsWith(head, line, "경로는 길어도 자르지 않는다");
            var text = line.Substring(head.Length);
            Assert.AreEqual(FileGrep.MaxLineChars, text.Length, "줄이 잘리지 않았어요: " + text.Length);
            StringAssert.EndsWith("…", text);
        }

        [Test]
        public void SubfoldersAreSearched_WithAbsolutePath()
        {
            var sub = Path.Combine(_dir, "sub", "deep"); Directory.CreateDirectory(sub);
            File.WriteAllText(Path.Combine(sub, "buried.txt"), "line\nneedle\n");
            var r = Run("{\"query\":\"needle\"," + Root + "}");
            Assert.IsTrue(r.Ok, r.Error);
            Assert.AreEqual(Full("sub", "deep", "buried.txt") + ":2: needle", r.Output);
        }
    }
}
