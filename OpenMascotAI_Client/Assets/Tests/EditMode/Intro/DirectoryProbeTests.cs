using System.IO;
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>폴더 쓰기 가능 여부 확인(D36·A8 #17) — 앱 폴더에 쓸 수 없으면 VAD를 사용자 폴더로 받고, 기동 때 한 번 알린다.</summary>
    public class DirectoryProbeTests
    {
        string _root;

        [SetUp] public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "omai-probe-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown] public void TearDown() { try { Directory.Delete(_root, true); } catch { } }

        [Test]
        public void WritableFolder_IsTrue_AndLeavesNothingBehind()
        {
            Assert.IsTrue(DirectoryProbe.CanWrite(_root, out var kind));
            Assert.AreEqual(DownloadFailureKind.None, kind);
            Assert.AreEqual(0, Directory.GetFileSystemEntries(_root).Length, "시험 파일은 지운다");
        }

        [Test]
        public void MissingFolder_IsCreated()
        {
            var nested = Path.Combine(_root, "a", "Vad");
            Assert.IsTrue(DirectoryProbe.CanWrite(nested, out _));
            Assert.IsTrue(Directory.Exists(nested), "받을 폴더를 미리 만들어 둔다");
        }

        [Test]
        public void FolderBlockedByFile_IsFalse_WriteDenied()
        {
            // 같은 이름의 파일이 있어 폴더를 만들 수 없다 — 그 자리에는 쓸 수 없다.
            var blocker = Path.Combine(_root, "Vad");
            File.WriteAllText(blocker, "x");
            Assert.IsFalse(DirectoryProbe.CanWrite(blocker, out var kind));
            Assert.AreEqual(DownloadFailureKind.WriteDenied, kind);
        }

        [Test]
        public void EmptyPath_IsFalse()
        {
            Assert.IsFalse(DirectoryProbe.CanWrite("", out _));
            Assert.IsFalse(DirectoryProbe.CanWrite(null, out _));
        }
    }
}
