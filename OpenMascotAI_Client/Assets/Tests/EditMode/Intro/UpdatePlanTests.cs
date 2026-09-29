using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class UpdatePlanTests
    {
        [TestCase("OpenMascotAI_Data/Resources/x.bin", UpdateAction.SwapData)]
        [TestCase("OpenMascotAI_Data\\x.bin", UpdateAction.SwapData)]
        [TestCase("OpenMascotAI.exe", UpdateAction.Overwrite)]
        [TestCase("GameAssembly.dll", UpdateAction.Overwrite)]
        [TestCase("D3D12/D3D12Core.dll", UpdateAction.Overwrite)]
        [TestCase("CharacterPacks/Lucia/a.moc3", UpdateAction.Overwrite)]
        [TestCase("Characters/Lucia/a.moc3", UpdateAction.Forbidden)]
        [TestCase("characters/x", UpdateAction.Forbidden)]
        [TestCase("settings.json", UpdateAction.Forbidden)]
        [TestCase("_update/stage/x", UpdateAction.Forbidden)]
        [TestCase("OpenMascotAI_Data.new/x", UpdateAction.Forbidden)]
        [TestCase("OpenMascotAI_Data.old/x", UpdateAction.Forbidden)]
        // 자비스 데이터(메모·별칭·타이머·확인 기억·파일 색인)는 설정 파일 옆 Jarvis/ — zip에 섞여도 덮어쓰지 않는다(R5).
        [TestCase("Jarvis/Notes/memo.md", UpdateAction.Forbidden)]
        [TestCase("Jarvis/timers.json", UpdateAction.Forbidden)]
        [TestCase("jarvis\\aliases.txt", UpdateAction.Forbidden)]
        [TestCase("JarvisReadme.txt", UpdateAction.Overwrite)]
        public void Classify(string rel, UpdateAction expected) => Assert.AreEqual(expected, UpdatePlan.Classify(rel));

        [Test] public void OrderForCopy_ExeLast_DataAndForbiddenExcluded_CaseInsensitiveSort()
        {
            var order = UpdatePlan.OrderForCopy(new[]
                { "OpenMascotAI.exe", "z.dll", "OpenMascotAI_Data/a", "settings.json", "A.dll", "Characters/x", "b\\c.txt", "Jarvis/timers.json" });
            CollectionAssert.AreEqual(new[] { "A.dll", "b/c.txt", "z.dll", "OpenMascotAI.exe" }, order);
        }

        [TestCase("OpenMascotAI.exe", true)]
        [TestCase("a/b/c.txt", true)]
        [TestCase("a\\b.txt", true)]
        [TestCase("../x", false)]
        [TestCase("a/../../x", false)]
        [TestCase("..", false)]
        [TestCase("/abs", false)]
        [TestCase("\\abs", false)]
        [TestCase("C:/x", false)]
        [TestCase("", false)]
        [TestCase("a\\..\\b", false)]
        [TestCase("dir/", true)]
        [TestCase("C:\\x", false)]
        [TestCase("\\\\srv\\share", false)]
        public void IsSafeZipEntry(string name, bool ok) => Assert.AreEqual(ok, UpdatePlan.IsSafeZipEntry(name));

        [Test] public void RequiredFreeBytes_Is4x() => Assert.AreEqual(400L, UpdatePlan.RequiredFreeBytes(100));

        [Test] public void Paths_AreUnderUpdateDir()
        {
            var app = System.IO.Path.Combine("C:", "App");
            StringAssert.EndsWith(System.IO.Path.Combine("_update", "stage"), UpdatePlan.StageDir(app));
            StringAssert.EndsWith(System.IO.Path.Combine("_update", "download.zip"), UpdatePlan.ZipPath(app));
            StringAssert.EndsWith(System.IO.Path.Combine("_update", "apply.log"), UpdatePlan.ApplyLogPath(app));
        }
    }
}
