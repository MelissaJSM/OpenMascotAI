using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OpenMascotAI.EditorTools.Live2DSdk.Tests
{
    /// <summary>설치 목록·버전 검증 — 스펙 2026-09-16 live2d-sdk-in-repo §4.1·§6 테스트 5~9.</summary>
    public class CubismCorePlanTests
    {
        const string Root = "Assets/Live2D/Cubism/Plugins/";
        static readonly string[] Folders = { "Android", "Experimental", "HarmonyOS", "iOS", "Linux", "macOS", "Windows" };

        static UnityPackageEntry File(string path, byte b = 1) => new UnityPackageEntry { Guid = path, Pathname = path, Asset = new[] { b }, Meta = "m:" + path };
        static UnityPackageEntry Folder(string path) => new UnityPackageEntry { Guid = path, Pathname = path, Asset = null, Meta = "f:" + path };
        static UnityPackageEntry Info(string version) => new UnityPackageEntry { Guid = "info", Pathname = CubismSdkSpec.InfoPath, Asset = System.Text.Encoding.UTF8.GetBytes("id: 9\nversion: " + version + "\ncreated: x\n") };

        static CubismCorePlanResult Build(params UnityPackageEntry[] entries)
            => CubismCorePlan.Build(entries, "5-r.4.2", Root, Folders);

        [Test]
        public void KeepsOnlyPlatformFoldersAndTheirFolderEntries()
        {
            var r = Build(
                Info("5-r.4.2"),
                Folder(Root + "Windows"), Folder(Root + "Windows/x86_64"),
                File(Root + "Windows/x86_64/Live2DCubismCore.dll"),
                File(Root + "macOS/Live2DCubismCore.bundle"),
                File(Root + "Editor/CubismiOSPluginProcessor.cs"),
                File(Root + "LICENSE.md"),
                File("Assets/Live2D/Cubism/Framework/CubismModel.cs"),
                File("Assets/Live2D/Cubism/Samples/Models/Koharu/x.moc3"));
            Assert.IsTrue(r.Ok, r.Error.ToString());
            CollectionAssert.AreEquivalent(new[]
            {
                Root + "Windows", Root + "Windows/x86_64", Root + "Windows/x86_64/Live2DCubismCore.dll", Root + "macOS/Live2DCubismCore.bundle",
            }, r.Files.Select(f => f.Path));
            Assert.IsTrue(r.Files.First(f => f.Path == Root + "Windows").IsFolder);
            Assert.AreEqual("m:" + Root + "Windows/x86_64/Live2DCubismCore.dll", r.Files.First(f => f.Path.EndsWith(".dll")).Meta);
        }

        [Test]
        public void WrongVersion_FailsWithFoundVersion()
        {
            var r = Build(Info("5-r.5"), File(Root + "Windows/x86_64/Live2DCubismCore.dll"));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual(CubismCorePlanError.WrongVersion, r.Error);
            Assert.AreEqual("5-r.5", r.FoundVersion);
            Assert.AreEqual(0, r.Files.Count);
        }

        [Test]
        public void MissingInfo_Fails()
        {
            var r = Build(File(Root + "Windows/x86_64/Live2DCubismCore.dll"));
            Assert.AreEqual(CubismCorePlanError.NoInfo, r.Error);
        }

        [Test]
        public void NoPlatformFiles_FailsEmpty()
        {
            var r = Build(Info("5-r.4.2"), File("Assets/Live2D/Cubism/Framework/CubismModel.cs"));
            Assert.AreEqual(CubismCorePlanError.Empty, r.Error);
        }

        [Test]
        public void PathsAreProjectRelativeAsInPackage()
        {
            var r = Build(Info("5-r.4.2"), File(Root + "Linux/x86_64/libLive2DCubismCore.so"));
            Assert.AreEqual(Root + "Linux/x86_64/libLive2DCubismCore.so", r.Files.Single().Path);
        }

        [Test]
        public void SimilarPrefixOutsideFolders_IsRejected()
        {
            // "WindowsExtra"는 "Windows" 폴더가 아니다
            Assert.IsFalse(CubismCorePlan.IsPlatformPath(Root + "WindowsExtra/a.dll", Root, Folders));
            Assert.IsTrue(CubismCorePlan.IsPlatformPath(Root + "Windows", Root, Folders));
            Assert.IsTrue(CubismCorePlan.IsPlatformPath(Root + "Windows/x86/a.dll", Root, Folders));
        }

        [Test]
        public void PathTraversal_IsRejected()
        {
            Assert.IsFalse(CubismCorePlan.IsPlatformPath(Root + "Windows/../../../../evil.bat", Root, Folders));
            Assert.IsFalse(CubismCorePlan.IsPlatformPath(Root + "Windows/./x86_64/a.dll", Root, Folders));
            Assert.IsFalse(CubismCorePlan.IsPlatformPath(Root + "Windows//a.dll", Root, Folders));
            Assert.IsFalse(CubismCorePlan.IsPlatformPath(Root + "Windows\\..\\a.dll", Root, Folders));
            Assert.IsFalse(CubismCorePlan.IsPlatformPath(Root + "Windows/C:/a.dll", Root, Folders));
            Assert.IsTrue(CubismCorePlan.IsPlatformPath(Root + "Windows/x86_64/Live2DCubismCore.dll", Root, Folders));
        }

        [Test]
        public void ParseVersion_ReadsVersionLine()
        {
            Assert.AreEqual("5-r.4.2", CubismCorePlan.ParseVersion("id: 9\nversion: 5-r.4.2\nhash:\n  core: abc\n"));
            Assert.IsNull(CubismCorePlan.ParseVersion("id: 9\n"));
        }

        [Test]
        public void ParseVersion_IgnoresBom()
        {
            Assert.AreEqual("5-r.4.2", CubismCorePlan.ParseVersion("﻿id: 9\nversion: 5-r.4.2\n"));
        }

        [Test]
        public void InfoWithoutVersionLine_IsNoInfo()
        {
            var info = new UnityPackageEntry
            {
                Guid = "info",
                Pathname = CubismSdkSpec.InfoPath,
                Asset = System.Text.Encoding.UTF8.GetBytes("id: 9\ncreated: x\n"),
            };
            var r = Build(info, File(Root + "Windows/x86_64/Live2DCubismCore.dll"));
            Assert.AreEqual(CubismCorePlanError.NoInfo, r.Error);
        }
    }
}
