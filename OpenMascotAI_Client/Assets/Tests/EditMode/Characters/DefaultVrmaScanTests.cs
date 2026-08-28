using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Characters.Vrm.Motion;

namespace OpenMascotAI.Characters.Tests
{
    public class DefaultVrmaScanTests
    {
        string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "vrma-scan-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        void Touch(string relative)
        {
            var path = Path.Combine(_root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, new byte[] { 0 });   // 내용은 무의미 — 스캔은 파일을 열지 않는다
        }

        [Test]
        public void Scan_GroupsFilesByKnownSubfolder()
        {
            Touch(Path.Combine("happy", "a.vrma"));
            Touch(Path.Combine("happy", "b.vrma"));
            Touch(Path.Combine("sad", "c.vrma"));

            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", diag);

            Assert.AreEqual(3, found.Count);
            Assert.AreEqual(2, found.FindAll(f => f.Bucket == "happy").Count);
            Assert.AreEqual(1, found.FindAll(f => f.Bucket == "sad").Count);
        }

        [Test]
        public void Scan_TreatsLooseFilesAsFallbackBucket()
        {
            Touch("legacy.vrma");
            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", diag);
            Assert.AreEqual(1, found.Count);
            Assert.AreEqual("neutral", found[0].Bucket, "하위 폴더 밖 파일은 폴백 버킷으로");
        }

        [Test]
        public void Scan_IgnoresUnknownSubfolder_ButRecordsDiagnostic()
        {
            Touch(Path.Combine("typo", "x.vrma"));
            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", diag);
            Assert.AreEqual(0, found.Count, "알 수 없는 폴더는 무시");
            Assert.AreEqual(1, diag.Count, "조용히 삼키지 말 것");
            StringAssert.Contains("typo", diag[0]);
        }

        [Test]
        public void Scan_IsCaseInsensitiveOnBucketNames()
        {
            Touch(Path.Combine("HAPPY", "a.vrma"));
            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", diag);
            Assert.AreEqual(1, found.Count);
            Assert.AreEqual("happy", found[0].Bucket, "정규화된 소문자 버킷명으로 돌려줄 것");
        }

        [Test]
        public void Scan_MissingRoot_ReturnsEmptyWithoutThrowing()
        {
            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(Path.Combine(_root, "nope"), DefaultVrmaScan.Moods, "neutral", diag);
            Assert.AreEqual(0, found.Count);
        }

        [Test]
        public void Scan_IgnoresNonVrmaFiles()
        {
            Touch(Path.Combine("happy", "readme.txt"));
            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", diag);
            Assert.AreEqual(0, found.Count);
        }

        [Test]
        public void BucketLists_MatchSpec()
        {
            CollectionAssert.AreEqual(new[] { "neutral", "happy", "sad", "angry", "loading" }, DefaultVrmaScan.Moods);
            // chest/lower(민감 부위 터치 반응 스펙 2026-08-28)로 확장 — VrmBoneGroups.TouchFolderOf와 짝을 이룬다
            CollectionAssert.AreEqual(new[] { "head", "body", "arm", "leg", "general", "chest", "lower" }, DefaultVrmaScan.Parts);
        }
    }
}
