using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>원자적 쓰기·옆으로 치우기 헬퍼(D22·D25 공용) — 설정 저장과 자비스 저장소가 같은 규칙을 쓴다.</summary>
    public class AtomicFileTests
    {
        string _dir;
        string PathOf(string name) => Path.Combine(_dir, name);

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "om-atomic-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void WriteAllText_NewFile_WritesAndLeavesNoTemp()
        {
            var p = PathOf("a.json");
            AtomicFile.WriteAllText(p, "[1]", new UTF8Encoding(false));
            Assert.AreEqual("[1]", File.ReadAllText(p));
            Assert.IsFalse(File.Exists(p + AtomicFile.TempSuffix), "임시 파일이 남으면 안 된다");
        }

        [Test]
        public void WriteAllText_ExistingFile_Replaces()
        {
            var p = PathOf("a.json");
            File.WriteAllText(p, "old");
            AtomicFile.WriteAllText(p, "new", new UTF8Encoding(false));
            Assert.AreEqual("new", File.ReadAllText(p));
            Assert.IsFalse(File.Exists(p + AtomicFile.TempSuffix));
        }

        [Test]
        public void WriteAllText_KeepsRequestedEncoding()
        {
            // 자비스 저장소는 BOM 있는 UTF-8로 써 왔다 — 헬퍼로 바꿔도 파일 모양이 같아야 한다.
            var p = PathOf("bom.json");
            AtomicFile.WriteAllText(p, "[]", Encoding.UTF8);
            var bytes = File.ReadAllBytes(p);
            Assert.AreEqual(0xEF, bytes[0]);
            Assert.AreEqual(0xBB, bytes[1]);
            Assert.AreEqual(0xBF, bytes[2]);
        }

        [Test]
        public void WriteAllText_WhenReplaceFails_ThrowsKeepsOriginalAndCleansTemp()
        {
            var p = PathOf("a.json");
            File.WriteAllText(p, "원본");
            using (new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.Catch<Exception>(() => AtomicFile.WriteAllText(p, "덮어쓰기", Encoding.UTF8));
                Assert.IsFalse(File.Exists(p + AtomicFile.TempSuffix), "실패해도 임시 파일은 치운다");
            }
            Assert.AreEqual("원본", File.ReadAllText(p), "본파일은 이전 내용 그대로");
        }

        [Test]
        public void SideFilePath_HasTagAndSecondsTimestamp()
        {
            var at = new DateTime(2026, 10, 1, 9, 30, 15);
            Assert.AreEqual(@"C:\x\settings.json.unreadable-20261001-093015.bak",
                AtomicFile.SideFilePath(@"C:\x\settings.json", "unreadable", at));
            Assert.AreEqual(@"C:\x\notes.json.corrupt-20261001-093015.bak",
                AtomicFile.SideFilePath(@"C:\x\notes.json", "corrupt", at));
        }

        [Test]
        public void MoveAside_MovesOriginal_ReturnsNewPath()
        {
            var p = PathOf("notes.json");
            File.WriteAllText(p, "{broken");
            var at = new DateTime(2026, 10, 1, 9, 30, 15);
            var moved = AtomicFile.MoveAside(p, "corrupt", at);
            Assert.AreEqual(AtomicFile.SideFilePath(p, "corrupt", at), moved);
            Assert.IsFalse(File.Exists(p), "원본은 치워진다");
            Assert.AreEqual("{broken", File.ReadAllText(moved));
        }

        [Test]
        public void MoveAside_SameSecondTwice_DoesNotOverwriteFirstBackup()
        {
            var p = PathOf("notes.json");
            var at = new DateTime(2026, 10, 1, 9, 30, 15);
            File.WriteAllText(p, "first");
            var a = AtomicFile.MoveAside(p, "corrupt", at);
            File.WriteAllText(p, "second");
            var b = AtomicFile.MoveAside(p, "corrupt", at);
            Assert.IsNotNull(b);
            Assert.AreNotEqual(a, b);
            Assert.AreEqual("first", File.ReadAllText(a));
            Assert.AreEqual("second", File.ReadAllText(b));
        }

        [Test]
        public void MoveAside_MissingFile_ReturnsNull()
            => Assert.IsNull(AtomicFile.MoveAside(PathOf("none.json"), "corrupt", DateTime.Now));

        [Test]
        public void MoveAside_LockedFile_ReturnsNullAndKeepsOriginal()
        {
            var p = PathOf("notes.json");
            File.WriteAllText(p, "keep");
            using (new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.IsNull(AtomicFile.MoveAside(p, "corrupt", DateTime.Now));
            Assert.AreEqual("keep", File.ReadAllText(p));
        }

        [Test]
        public void CopyAside_CopiesAndKeepsOriginal()
        {
            var p = PathOf("settings.json");
            File.WriteAllText(p, "real");
            var at = new DateTime(2026, 10, 1, 9, 30, 15);
            var copy = AtomicFile.CopyAside(p, "unreadable", at);
            Assert.AreEqual(AtomicFile.SideFilePath(p, "unreadable", at), copy);
            Assert.AreEqual("real", File.ReadAllText(copy));
            Assert.AreEqual("real", File.ReadAllText(p), "복사는 원본을 건드리지 않는다");
        }

        [Test]
        public void CopyAside_WhileAnotherWriterHoldsItShared_StillCopies()
        {
            // 동기화 도구·백신이 쓰기로 열어 두었어도 읽기 공유를 허락했으면 사본은 뜰 수 있어야 한다.
            var p = PathOf("settings.json");
            File.WriteAllText(p, "real");
            using (new FileStream(p, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
            {
                var copy = AtomicFile.CopyAside(p, "unreadable", DateTime.Now);
                Assert.IsNotNull(copy);
                Assert.AreEqual("real", File.ReadAllText(copy));
            }
        }

        [Test]
        public void CopyAside_ExclusiveLock_ReturnsNull()
        {
            var p = PathOf("settings.json");
            File.WriteAllText(p, "real");
            using (new FileStream(p, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.IsNull(AtomicFile.CopyAside(p, "unreadable", DateTime.Now));
            Assert.AreEqual(0, Directory.GetFiles(_dir, "*.bak").Length, "사본을 못 떴으면 흔적도 없다");
        }
    }
}
