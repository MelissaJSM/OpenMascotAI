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
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "out", "sub", "c.txt")) || File.Exists(Path.Combine(_dir, "out", "c.txt")));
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

        [Test]
        public void Create_RegistersFifteenFileTools()
        {
            CollectionAssert.AreEquivalent(new[] { "open_path", "open_with", "list_dir", "find_files", "get_file_info", "read_text_file", "write_text_file", "create_folder", "rename", "copy", "move", "move_to_recycle_bin", "zip", "unzip", "recent_files" }, new List<string>(_tools.Keys));
            foreach (var t in _tools.Values) Assert.AreEqual("file", t.Category);
        }
    }
}
