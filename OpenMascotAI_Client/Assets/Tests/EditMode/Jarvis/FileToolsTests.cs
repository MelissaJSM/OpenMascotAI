using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class FileToolsTests
    {
        string _dir; JarvisPaths _paths; Dictionary<string, IJarvisTool> _tools;
        [SetUp] public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "jarvis-ft-" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir);
            _paths = new JarvisPaths(_dir, _dir, _ => null);   // 바탕화면 = 임시 폴더 → 상대경로가 여기로 온다
            _tools = new Dictionary<string, IJarvisTool>(); foreach (var t in FileTools.Create(_paths)) _tools[t.Name] = t;
        }
        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }
        ToolOutcome Run(string name, string json) => Task.Run(() => _tools[name].RunAsync(new ToolArgs((Dictionary<string, object>)JarvisJson.Parse(json)), null, CancellationToken.None)).GetAwaiter().GetResult();
        static string J(string p) => p.Replace("\\", "\\\\");

        [Test]
        public void Write_Read_Append_Info_Rename_Copy_Move_Zip_Unzip_List_Find()
        {
            Assert.IsTrue(Run("write_text_file", "{\"path\":\"a.txt\",\"text\":\"hello\"}").Ok);
            Assert.AreEqual("hello", Run("read_text_file", "{\"path\":\"a.txt\"}").Output);
            Assert.IsTrue(Run("write_text_file", "{\"path\":\"a.txt\",\"text\":\" world\",\"append\":true}").Ok);
            Assert.AreEqual("hello world", Run("read_text_file", "{\"path\":\"a.txt\"}").Output);
            StringAssert.Contains("11 B", Run("get_file_info", "{\"path\":\"a.txt\"}").Output);
            Assert.IsTrue(Run("create_folder", "{\"path\":\"sub\"}").Ok);
            Assert.IsTrue(Run("rename", "{\"path\":\"a.txt\",\"new_name\":\"b.txt\"}").Ok);
            Assert.IsTrue(Run("copy", "{\"src\":\"b.txt\",\"dst\":\"sub\\\\c.txt\"}").Ok);
            Assert.IsTrue(Run("move", "{\"src\":\"b.txt\",\"dst\":\"sub\\\\d.txt\"}").Ok);
            Assert.IsFalse(File.Exists(Path.Combine(_dir, "b.txt")));
            Assert.IsTrue(Run("zip", "{\"paths\":[\"sub\"],\"dst\":\"sub.zip\"}").Ok);
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "sub.zip")));
            Assert.IsTrue(Run("unzip", "{\"src\":\"sub.zip\",\"dst\":\"out\"}").Ok);
            // 폴더를 압축하면 폴더 이름이 엔트리 앞에 붙는다(sub/c.txt) — 풀면 out/sub/c.txt.
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "out", "sub", "c.txt")),
                          "zip 엔트리 경로가 바뀌었어요: " + string.Join(", ", Directory.GetFiles(Path.Combine(_dir, "out"), "*", SearchOption.AllDirectories)));
            var ls = Run("list_dir", "{\"path\":\"sub\"}").Output;
            StringAssert.Contains("c.txt", ls); StringAssert.Contains("d.txt", ls);
            var f = Run("find_files", "{\"pattern\":\"*.txt\",\"root\":\"" + J(_dir) + "\"}").Output;
            StringAssert.Contains("c.txt", f);
        }

        [Test]
        public void Overwrite_RiskGroup_OnlyWhenTargetExists()
        {
            var w = _tools["write_text_file"];
            Assert.IsNull(w.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["path"] = "new.txt", ["text"] = "x" })));
            File.WriteAllText(Path.Combine(_dir, "ex.txt"), "x");
            Assert.AreEqual("file_overwrite", w.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["path"] = "ex.txt", ["text"] = "y" })));
            Assert.IsNull(w.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["path"] = "ex.txt", ["text"] = "y", ["append"] = true })));
            var cp = _tools["copy"];
            Assert.AreEqual("file_overwrite", cp.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["src"] = "ex.txt", ["dst"] = "ex.txt" })));
            Assert.AreEqual("recycle", _tools["move_to_recycle_bin"].RiskGroup(new ToolArgs(new Dictionary<string, object>())));
            Assert.AreEqual("file_overwrite", _tools["move"].RiskGroup(new ToolArgs(new Dictionary<string, object> { ["src"] = "a", ["dst"] = "ex.txt" })));
        }

        [Test]
        public void ReadText_RejectsBinaryAndLimits()
        {
            File.WriteAllBytes(Path.Combine(_dir, "bin.exe"), new byte[] { 1, 2, 3 });
            Assert.IsFalse(Run("read_text_file", "{\"path\":\"bin.exe\"}").Ok);
            File.WriteAllText(Path.Combine(_dir, "big.txt"), new string('x', 10000));
            Assert.AreEqual(4000, Run("read_text_file", "{\"path\":\"big.txt\"}").Output.Length);
            Assert.AreEqual(100, Run("read_text_file", "{\"path\":\"big.txt\",\"max_chars\":100}").Output.Length);
        }

        [Test]
        public void MissingPath_Fails()
        {
            Assert.AreEqual("file_not_found", Run("read_text_file", "{\"path\":\"nope.txt\"}").Error);
            Assert.AreEqual("not_found", Run("open_path", "{\"path\":\"nope\"}").Error);
        }

        // ── 셸/스크립트 가드 · 위험 등급 · 시스템 폴더 보호 ─────────────────
        static ToolArgs A(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }

        [Test]
        public void OpenWith_ShellHostApp_IsPowershellRisk_AndBlockedWhenShellOff()
        {
            var ow = _tools["open_with"];
            Assert.AreEqual("powershell", ow.RiskGroup(A("app", "powershell.exe", "path", "a.txt")));
            Assert.AreEqual("powershell", ow.RiskGroup(A("app", "파워셸", "path", "a.txt")));
            Assert.AreEqual("powershell", ow.RiskGroup(A("app", "notepad", "path", "a.ps1")));
            // 앱이 무엇이든 대상이 실행 파일이면 코드가 돈다 — explorer로 열면 그냥 실행이다.
            Assert.AreEqual("powershell", ow.RiskGroup(A("app", "explorer.exe", "path", @"C:\x\evil.exe")));
            Assert.AreEqual("powershell", ow.RiskGroup(A("app", "notepad", "path", @"C:\x\evil.exe")));
            // 앱이 바로가기·시작 메뉴 셸 이름이면 대상이 안 보인다.
            Assert.AreEqual("powershell", ow.RiskGroup(A("app", @"C:\x\ps.lnk", "path", "a.txt")));
            Assert.AreEqual("powershell", ow.RiskGroup(A("app", "Windows PowerShell", "path", "a.txt")));
            Assert.IsNull(ow.RiskGroup(A("app", "notepad", "path", "a.txt")));
            Assert.IsNull(ow.RiskGroup(A("app", "탐색기", "path", "a.txt")));   // 탐색기로 문서 열기는 자유

            // 셸 카테고리가 꺼져 있으면 프로세스를 시작하기 전에 거부한다.
            var host = new FakeHost(); host.Settings.allowShell = false;
            File.WriteAllText(Path.Combine(_dir, "a.txt"), "x");
            var r = Task.Run(() => ow.RunAsync(A("app", "powershell.exe", "path", "a.txt"), host, CancellationToken.None)).GetAwaiter().GetResult();
            Assert.IsFalse(r.Ok); Assert.AreEqual("shell_disabled", r.Error);
            // 별칭("cmd"·"파워셸")으로 불러도 같다 — 게이트는 원문과 해석된 경로를 둘 다 본다.
            foreach (var app in new[] { "cmd", "파워셸", @"C:\Windows\System32\cmd.exe" })
            {
                var r2 = Task.Run(() => ow.RunAsync(A("app", app, "path", "a.txt"), host, CancellationToken.None)).GetAwaiter().GetResult();
                Assert.IsFalse(r2.Ok, app); Assert.AreEqual("shell_disabled", r2.Error, app);
            }
        }

        [Test]
        public void OpenPath_OutsideDocMediaAllowlist_IsPowershellRisk()
        {
            var op = _tools["open_path"];
            Assert.AreEqual("powershell", op.RiskGroup(A("path", "x.bat")));
            Assert.AreEqual("powershell", op.RiskGroup(A("path", @"C:\tools\setup.exe")));
            Assert.AreEqual("powershell", op.RiskGroup(A("path", "a.lnk")));
            Assert.AreEqual("powershell", op.RiskGroup(A("path", "disk.iso")));   // 허용 목록 밖 = 확인(부록 S4 ③)
            Assert.IsNull(op.RiskGroup(A("path", "x.txt")));
            Assert.IsNull(op.RiskGroup(A("path", "song.mp3")));
            Assert.IsNull(op.RiskGroup(A()));
        }

        /// <summary>부록 S4 ② — 실행·스크립트 파일을 만들거나(append 포함) 이름을 그것으로 바꾸거나 그 대상으로 복사·이동하면 확인.</summary>
        [Test]
        public void WriteRenameCopyMove_CodeExtension_IsPowershellRisk()
        {
            Assert.AreEqual("powershell", _tools["write_text_file"].RiskGroup(A("path", "run.bat", "text", "x")));
            Assert.AreEqual("powershell", _tools["write_text_file"].RiskGroup(A("path", "run.bat", "text", "x", "append", true)));
            Assert.AreEqual("powershell", _tools["write_text_file"].RiskGroup(A("path", "hook.py", "text", "x", "append", true)));
            Assert.IsNull(_tools["write_text_file"].RiskGroup(A("path", "memo.txt", "text", "x", "append", true)));   // 문서 추가 = 안전
            Assert.AreEqual("powershell", _tools["rename"].RiskGroup(A("path", "a.txt", "new_name", "evil.bat")));
            Assert.IsNull(_tools["rename"].RiskGroup(A("path", "a.txt", "new_name", "ok.txt")));
            Assert.AreEqual("powershell", _tools["copy"].RiskGroup(A("src", "a", "dst", "x.exe")));
            Assert.AreEqual("powershell", _tools["move"].RiskGroup(A("src", "a", "dst", "x.ps1")));
        }

        /// <summary>부록 S4 ② — 시작프로그램·앱 데이터 같은 민감 위치에 쓰면 확인한다(막지는 않되).</summary>
        [Test]
        public void Write_ToSensitiveLocation_IsPowershellRisk()
        {
            var startup = Path.Combine(_dir, "Startup"); Directory.CreateDirectory(startup);
            var paths = new JarvisPaths(_dir, _dir, _ => null, null, null, new[] { startup });
            var tools = new Dictionary<string, IJarvisTool>();
            foreach (var t in FileTools.Create(paths)) tools[t.Name] = t;
            Assert.AreEqual("powershell", tools["write_text_file"].RiskGroup(A("path", Path.Combine(startup, "note.txt"), "text", "x")));
            Assert.AreEqual("powershell", tools["copy"].RiskGroup(A("src", "a", "dst", Path.Combine(startup, "sub", "x.txt"))));
            Assert.IsNull(tools["write_text_file"].RiskGroup(A("path", Path.Combine(_dir, "plain.txt"), "text", "x")));   // 민감 위치 밖 새 문서 = 안전
        }

        [Test]
        public void Zip_Unzip_RiskGroups_OnlyWhenTargetInTheWay()
        {
            var zip = _tools["zip"]; var unzip = _tools["unzip"];
            Assert.IsNull(zip.RiskGroup(A("paths", "sub", "dst", "new")));
            File.WriteAllText(Path.Combine(_dir, "have.zip"), "x");
            Assert.AreEqual("file_overwrite", zip.RiskGroup(A("paths", "sub", "dst", "have.zip")));
            Assert.AreEqual("file_overwrite", zip.RiskGroup(A("paths", "sub", "dst", "have")));   // .zip 보정 뒤 판정

            Assert.IsNull(unzip.RiskGroup(A("src", "have.zip", "dst", "nowhere")));
            var outDir = Path.Combine(_dir, "full"); Directory.CreateDirectory(outDir);
            Assert.IsNull(unzip.RiskGroup(A("src", "have.zip", "dst", "full")));                  // 비어 있으면 안 묻는다
            File.WriteAllText(Path.Combine(outDir, "old.txt"), "x");
            Assert.AreEqual("file_overwrite", unzip.RiskGroup(A("src", "have.zip", "dst", "full")));
        }

        [Test]
        public void Rename_RejectsPathsInNewName()
        {
            File.WriteAllText(Path.Combine(_dir, "r.txt"), "x");
            Assert.AreEqual("invalid_name", Run("rename", "{\"path\":\"r.txt\",\"new_name\":\"sub\\\\r.txt\"}").Error);
            Assert.AreEqual("invalid_name", Run("rename", "{\"path\":\"r.txt\",\"new_name\":\"sub/r.txt\"}").Error);
            Assert.AreEqual("invalid_name", Run("rename", "{\"path\":\"r.txt\",\"new_name\":\"../r.txt\"}").Error);
            Assert.AreEqual("invalid_name", Run("rename", "{\"path\":\"r.txt\",\"new_name\":\"C:/r.txt\"}").Error);
            Assert.IsTrue(Run("rename", "{\"path\":\"r.txt\",\"new_name\":\"ok.txt\"}").Ok);
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "ok.txt")));
        }

        [Test]
        public void ProtectedSystemPaths_AreRefusedForWrites_ButReadsStayOpen()
        {
            // 가짜 시스템 폴더를 주입한다 — 진짜 C:\Windows를 건드리지 않고 규칙만 확인한다.
            var win = Path.Combine(_dir, "FakeWin"); Directory.CreateDirectory(win);
            var paths = new JarvisPaths(_dir, _dir, _ => null, new[] { win });
            var tools = new Dictionary<string, IJarvisTool>();
            foreach (var t in FileTools.Create(paths)) tools[t.Name] = t;
            ToolOutcome R(string name, string json)
                => Task.Run(() => tools[name].RunAsync(new ToolArgs((Dictionary<string, object>)JarvisJson.Parse(json)), null, CancellationToken.None)).GetAwaiter().GetResult();

            var zipSrc = Path.Combine(_dir, "z"); Directory.CreateDirectory(zipSrc);
            File.WriteAllText(Path.Combine(zipSrc, "f.txt"), "x");
            System.IO.Compression.ZipFile.CreateFromDirectory(zipSrc, Path.Combine(_dir, "a.zip"));

            var target = J(Path.Combine(win, "hack.txt"));
            Assert.AreEqual("protected_path", R("write_text_file", "{\"path\":\"" + target + "\",\"text\":\"x\"}").Error);
            Assert.AreEqual("protected_path", R("copy", "{\"src\":\"a.txt\",\"dst\":\"" + target + "\"}").Error);
            Assert.AreEqual("protected_path", R("move", "{\"src\":\"a.txt\",\"dst\":\"" + target + "\"}").Error);
            Assert.AreEqual("protected_path", R("move_to_recycle_bin", "{\"path\":\"" + J(win) + "\"}").Error);
            Assert.AreEqual("protected_path", R("zip", "{\"paths\":[\"a\"],\"dst\":\"" + J(Path.Combine(win, "x.zip")) + "\"}").Error);
            Assert.AreEqual("protected_path", R("unzip", "{\"src\":\"a.zip\",\"dst\":\"" + target + "\"}").Error);
            Assert.IsFalse(File.Exists(Path.Combine(win, "hack.txt")));

            // 읽기는 그대로 허용 — 시스템 폴더를 들여다보는 것까지 막지는 않는다.
            File.WriteAllText(Path.Combine(win, "note.txt"), "hello");
            Assert.AreEqual("hello", R("read_text_file", "{\"path\":\"" + J(Path.Combine(win, "note.txt")) + "\"}").Output);
            StringAssert.Contains("note.txt", R("list_dir", "{\"path\":\"" + J(win) + "\"}").Output);
        }

        [Test]
        public void Create_RegistersSixteenFileTools()
        {
            CollectionAssert.AreEquivalent(new[] { "open_path", "open_with", "list_dir", "find_files", "search_in_files", "get_file_info", "read_text_file", "write_text_file", "create_folder", "rename", "copy", "move", "move_to_recycle_bin", "zip", "unzip", "recent_files" }, new List<string>(_tools.Keys));
            foreach (var t in _tools.Values) Assert.AreEqual("file", t.Category);
        }
    }
}
