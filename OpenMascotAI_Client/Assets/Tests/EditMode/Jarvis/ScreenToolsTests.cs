using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>save_screenshot의 경로 해석 — 폴더/확장자/기본 위치와 덮어쓰기 확인 판정.</summary>
    public class ScreenToolsTests
    {
        string _dir; JarvisPaths _paths;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "jarvis-scr-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _paths = new JarvisPaths(_dir, _dir, _ => null);
        }

        [TearDown]
        public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        [Test]
        public void DefaultPath_GoesToPicturesScreenshots()
        {
            var p = ScreenTools.DefaultPath(_paths);
            StringAssert.Contains("Screenshots", p);
            StringAssert.EndsWith(".jpg", p);
            StringAssert.StartsWith("screenshot_", Path.GetFileName(p));
        }

        [Test]
        public void ResolveTarget_NoArg_UsesDefault()
        {
            var p = ScreenTools.ResolveTarget(_paths, null);
            StringAssert.Contains("Screenshots", p);
            StringAssert.EndsWith(".jpg", p);
        }

        [Test]
        public void ResolveTarget_Folder_GetsGeneratedNameInside()
        {
            var folder = Path.Combine(_dir, "shots");
            Directory.CreateDirectory(folder);
            var p = ScreenTools.ResolveTarget(_paths, "shots");
            Assert.AreEqual(folder, Path.GetDirectoryName(p));
            StringAssert.EndsWith(".jpg", p);
        }

        [Test]
        public void ResolveTarget_ForcesJpegExtension_ButKeepsJpeg()
        {
            Assert.AreEqual(Path.Combine(_dir, "a.jpg"), ScreenTools.ResolveTarget(_paths, "a.png"));
            Assert.AreEqual(Path.Combine(_dir, "a.jpeg"), ScreenTools.ResolveTarget(_paths, "a.jpeg"));
            Assert.AreEqual(Path.Combine(_dir, "a.JPG"), ScreenTools.ResolveTarget(_paths, "a.JPG"));   // 대소문자는 그대로 둔다
        }

        [Test]
        public void TargetExists_AndRiskGroup_AgreeOnOverwrite()
        {
            var tools = new Dictionary<string, IJarvisTool>();
            foreach (var t in ScreenTools.Create(_paths)) tools[t.Name] = t;
            var save = tools["save_screenshot"];

            Assert.IsFalse(ScreenTools.TargetExists(_paths, "shot.png"));
            Assert.IsNull(save.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["path"] = "shot.png" })));

            File.WriteAllBytes(Path.Combine(_dir, "shot.jpg"), new byte[] { 1 });   // .png → .jpg로 바뀐 자리
            Assert.IsTrue(ScreenTools.TargetExists(_paths, "shot.png"));
            Assert.AreEqual("file_overwrite", save.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["path"] = "shot.png" })));

            // 인자가 없으면 매번 새 시각 이름이라 덮어쓸 일이 없다.
            Assert.IsNull(save.RiskGroup(new ToolArgs(null)));
        }
    }
}
