using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        [Test]
        public void StageOfName_AcceptsLeadingToken_AndEmbedded2DToken()
        {
            // 3D 규약: 파일명이 sN_로 시작. 2D 자동 생성물(스펙 2026-09-09 §4-2): "_sN_" 토큰을 포함(oma_ 접두사가 앞에 온다).
            Assert.AreEqual(0, DefaultVrmaScan.StageOfName("s0_cover_flinch.vrma"));
            Assert.AreEqual(2, DefaultVrmaScan.StageOfName("S2_stomp_angry"));
            Assert.AreEqual(1, DefaultVrmaScan.StageOfName("oma_touch_chest_s1_shrink_shake.motion3.json"));
            Assert.AreEqual(2, DefaultVrmaScan.StageOfName("live2d/oma_touch_lower_s2_stomp_angry.motion3.json"));
            Assert.AreEqual(0, DefaultVrmaScan.StageOfName("sub\\oma_touch_chest_s0_flinch.motion3.json"));
            Assert.AreEqual(-1, DefaultVrmaScan.StageOfName("s3_too_high.vrma"));
            Assert.AreEqual(-1, DefaultVrmaScan.StageOfName("oma_touch_shy.motion3.json"));
            Assert.AreEqual(-1, DefaultVrmaScan.StageOfName("oma_idle_sad_sigh.motion3.json"));   // "_s" 뒤가 숫자가 아님
            Assert.AreEqual(-1, DefaultVrmaScan.StageOfName(""));
            Assert.AreEqual(-1, DefaultVrmaScan.StageOfName(null));
        }

        [Test]
        public void StageOfName_BundledVrmaNamesNeverCarryEmbeddedToken()
        {
            // 동봉 3D 클립은 앞머리 규약만 쓴다 — 이름 어딘가에 "_sN_"이 끼어 있으면 2D 규약과 충돌하므로 여기서 고정한다.
            var root = System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "CharacterPacks", "DefaultVrma");
            Assume.That(System.IO.Directory.Exists(root), "DefaultVrma 폴더 없음");
            foreach (var f in System.IO.Directory.GetFiles(root, "*.vrma", System.IO.SearchOption.AllDirectories))
            {
                var name = System.IO.Path.GetFileName(f);
                int lead = name.Length >= 3 && (name[0] == 's' || name[0] == 'S') && name[2] == '_' && char.IsDigit(name[1]) ? name[1] - '0' : -1;
                Assert.AreEqual(lead, DefaultVrmaScan.StageOfName(name), name + ": 앞머리 규약 결과와 다르다(_sN_ 토큰 오탐)");
            }
        }

        [Test]
        public void ScanKeys_ListsRelativeKeysUnderDefaultVrma_ForAllThreeFamilies()
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "oma_scan_" + System.Guid.NewGuid().ToString("N"));
            var dv = System.IO.Path.Combine(root, CharacterPaths.DefaultVrmaDirName);
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dv, "idle", "happy"));
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dv, "touch", "chest"));
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dv, "touch", "Unknown"));
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dv, "react", "sad"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "idle", "happy", "sway.vrma"), "");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "touch", "chest", "s1_shrink_back.vrma"), "");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "touch", "root.vrma"), "");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "touch", "Unknown", "x.vrma"), "");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "react", "sad", "droop.vrma"), "");
                var keys = DefaultVrmaScan.ScanKeys(root, null);
                CollectionAssert.AreEquivalent(new[] { "idle/happy/sway.vrma", "touch/chest/s1_shrink_back.vrma", "touch/root.vrma", "react/sad/droop.vrma" }, keys);
                Assert.IsTrue(keys.All(k => k == CharacterPaths.NormalizeRelative(k)));
            }
            finally { System.IO.Directory.Delete(root, true); }
        }

        [Test]
        public void Scan_FoundCarriesKey_RelativeToDefaultVrmaRoot()
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "oma_scan_" + System.Guid.NewGuid().ToString("N"));
            var dv = System.IO.Path.Combine(root, CharacterPaths.DefaultVrmaDirName);
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dv, "idle", "sad"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "idle", "sad", "a.vrma"), "");
                var found = DefaultVrmaScan.Scan(CharacterPaths.DefaultVrmaIdleDir(root), DefaultVrmaScan.Moods, "neutral", null, CharacterPaths.DefaultVrmaRoot(root));
                Assert.AreEqual(1, found.Count);
                Assert.AreEqual("idle/sad/a.vrma", found[0].Key);
                Assert.AreEqual("sad", found[0].Bucket);
            }
            finally { System.IO.Directory.Delete(root, true); }
        }

        [Test]
        public void Scan_KeyUsesNormalizedBucketName_NotOnDiskFolderCase()
        {
            // 사용자가 직접 만든 touch/Chest 같은 표기가 키에 그대로 새면 ordinal 비교(builtinDisabled)와 어긋난다.
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "oma_scan_" + System.Guid.NewGuid().ToString("N"));
            var dv = System.IO.Path.Combine(root, CharacterPaths.DefaultVrmaDirName);
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dv, "touch", "Chest"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "touch", "Chest", "x.vrma"), "");
                var found = DefaultVrmaScan.Scan(CharacterPaths.DefaultVrmaTouchDir(root), DefaultVrmaScan.Parts, "general", null, CharacterPaths.DefaultVrmaRoot(root));
                Assert.AreEqual(1, found.Count);
                Assert.AreEqual("chest", found[0].Bucket);
                Assert.AreEqual("touch/chest/x.vrma", found[0].Key);
            }
            finally { System.IO.Directory.Delete(root, true); }
        }

        [Test]
        public void Scan_EmptyKeyRoot_IsTreatedAsUnkeyed_WithoutThrowing()
        {
            Touch(Path.Combine("happy", "a.vrma"));
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", null, "");
            Assert.AreEqual(1, found.Count);
            Assert.AreEqual("", found[0].Key, "빈 keyRoot는 키 없음 — Path.GetFullPath(\"\")를 부르면 예외다");
        }

        [Test]
        public void Scan_FileOutsideKeyRoot_LeavesKeyEmpty_AndRecordsDiagnostic()
        {
            Touch("loose.vrma");
            Touch(Path.Combine("happy", "a.vrma"));
            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", diag, Path.Combine(_root, "elsewhere"));
            Assert.AreEqual(2, found.Count);
            foreach (var f in found) Assert.AreEqual("", f.Key, "루트 밖이면 파일명으로 때우지 말 것");
            Assert.AreEqual(2, diag.Count, "조용히 삼키지 말 것");
            StringAssert.Contains("루트 밖", diag[0]);
        }
    }
}
