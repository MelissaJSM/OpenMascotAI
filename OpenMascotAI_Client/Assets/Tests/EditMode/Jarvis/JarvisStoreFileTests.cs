using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>자비스 저장소 파일 규칙(D25) — 원자적 쓰기, 깨진 파일은 .corrupt-시각.bak으로 옮기고 빈 목록, 못 읽은 파일은 덮기 전에 옮긴다.</summary>
    public class JarvisStoreFileTests
    {
        string _dir;
        string PathOf(string name) => Path.Combine(_dir, name);

        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "jarvis-storefile-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        string[] Baks(string tag) => Directory.GetFiles(_dir, "*." + tag + "-*.bak");

        [Test]
        public void ReadList_MissingFile_IsNull_AndCreatesNothing()
        {
            var f = new JarvisStoreFile(PathOf("notes.json"));
            Assert.IsNull(f.ReadList());
            Assert.AreEqual(0, Directory.GetFiles(_dir).Length);
        }

        [Test]
        public void WriteThenRead_RoundTrips_WithoutTempFile()
        {
            var p = PathOf("sub/notes.json");   // 폴더가 없으면 만든다
            var f = new JarvisStoreFile(p);
            Assert.IsTrue(f.WriteList(new List<object> { new Dictionary<string, object> { ["id"] = "1" } }));
            Assert.IsFalse(File.Exists(p + ".tmp"), "임시 파일이 남으면 안 된다");
            var back = new JarvisStoreFile(p).ReadList();
            Assert.AreEqual(1, back.Count);
            Assert.AreEqual("1", ((Dictionary<string, object>)back[0])["id"]);
        }

        [TestCase("{not json")]
        [TestCase("{\"a\":1}")]   // 최상위가 배열이 아니면 우리 형식이 아니다
        [TestCase("")]
        public void ReadList_Corrupt_MovesOriginalToCorruptBak_ReturnsNull(string content)
        {
            var p = PathOf("todos.json");
            File.WriteAllText(p, content);
            Assert.IsNull(new JarvisStoreFile(p).ReadList());
            Assert.IsFalse(File.Exists(p), "깨진 원본은 치운다 — 다음 저장이 덮지 못하게");
            var baks = Baks(JarvisStoreFile.CorruptTag);
            Assert.AreEqual(1, baks.Length);
            Assert.AreEqual(content, File.ReadAllText(baks[0]));
        }

        [Test]
        public void ReadList_EmptyArray_IsNotCorrupt()
        {
            // 모두 지운 저장소는 "[]"로 남는다 — 손상으로 보고 옮기면 안 된다.
            var p = PathOf("todos.json");
            File.WriteAllText(p, "[]");
            var list = new JarvisStoreFile(p).ReadList();
            Assert.IsNotNull(list, "빈 배열은 정상 목록");
            Assert.AreEqual(0, list.Count);
            Assert.IsTrue(File.Exists(p), "제자리에 남는다");
            Assert.AreEqual(0, Directory.GetFiles(_dir, "*.bak").Length, "사본을 만들지 않는다");
        }

        [Test]
        public void TakeRetryRead_IsTrueOnce_AfterIoFailure_BeforeAnyWrite()
        {
            var p = PathOf("notes.json");
            File.WriteAllText(p, "[1]");
            var f = new JarvisStoreFile(p);
            Assert.IsFalse(f.TakeRetryRead(), "읽기에 실패한 적이 없으면 다시 읽을 일도 없다");
            using (new FileStream(p, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.IsNull(f.ReadList());
            Assert.IsTrue(f.TakeRetryRead(), "못 읽었으면 첫 쓰기 전에 한 번 다시 읽는다");
            Assert.IsFalse(f.TakeRetryRead(), "한 번뿐");
        }

        [Test]
        public void TakeRetryRead_IsFalse_AfterAWriteAttempt()
        {
            var p = PathOf("notes.json");
            File.WriteAllText(p, "[1]");
            var f = new JarvisStoreFile(p);
            using (new FileStream(p, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.IsNull(f.ReadList());
                Assert.IsFalse(f.WriteList(new List<object>()), "여전히 잠김 — 쓰지 않는다");
            }
            Assert.IsFalse(f.TakeRetryRead(), "쓰기를 시도한 뒤에는 메모리에 바뀐 것이 있어 다시 읽지 않는다");
        }

        [Test]
        public void SuccessfulReRead_ClearsPendingSetAside()
        {
            var p = PathOf("notes.json");
            File.WriteAllText(p, "[1]");
            var f = new JarvisStoreFile(p);
            using (new FileStream(p, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.IsNull(f.ReadList());
            Assert.IsTrue(f.TakeRetryRead());
            Assert.AreEqual(1, f.ReadList().Count, "잠금이 풀린 뒤 다시 읽으면 원본이 돌아온다");
            Assert.IsTrue(f.WriteList(new List<object> { 1.0, 2.0 }));
            Assert.AreEqual(0, Directory.GetFiles(_dir, "*.bak").Length, "다시 읽었으면 원본을 옆으로 치우지 않는다");
            Assert.AreEqual("[1,2]", File.ReadAllText(p).Trim());
        }

        [Test]
        public void ReadList_Locked_KeepsOriginal_ThenFirstWriteMovesItAsideBeforeWriting()
        {
            var p = PathOf("timers.json");
            File.WriteAllText(p, "[{\"id\":\"7\"}]");
            var f = new JarvisStoreFile(p);
            using (new FileStream(p, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.IsNull(f.ReadList(), "못 읽으면 빈 목록으로 시작");
            Assert.AreEqual("[{\"id\":\"7\"}]", File.ReadAllText(p), "읽기 실패는 원본을 건드리지 않는다");

            Assert.IsTrue(f.WriteList(new List<object>()));
            var baks = Baks(JarvisStoreFile.UnreadableTag);
            Assert.AreEqual(1, baks.Length, "못 읽은 원본은 덮기 전에 옆으로 옮긴다");
            Assert.AreEqual("[{\"id\":\"7\"}]", File.ReadAllText(baks[0]));
            Assert.AreEqual("[]", File.ReadAllText(p).Trim());

            Assert.IsTrue(f.WriteList(new List<object>()), "두 번째 저장은 평소대로");
            Assert.AreEqual(1, Baks(JarvisStoreFile.UnreadableTag).Length);
        }

        [Test]
        public void WriteList_WhenOriginalStillLocked_AfterFailedRead_SkipsWrite()
        {
            var p = PathOf("timers.json");
            File.WriteAllText(p, "[1]");
            var f = new JarvisStoreFile(p);
            using (new FileStream(p, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.IsNull(f.ReadList());
                Assert.IsFalse(f.WriteList(new List<object>()), "원본을 옮기지 못하면 쓰지 않는다");
            }
            Assert.AreEqual("[1]", File.ReadAllText(p), "원본 무손상");
        }

        [Test]
        public void WriteList_LockedTarget_ReturnsFalse_KeepsOriginal_NoTemp()
        {
            var p = PathOf("routines.json");
            var f = new JarvisStoreFile(p);
            Assert.IsTrue(f.WriteList(new List<object> { 1.0 }));
            using (new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.IsFalse(f.WriteList(new List<object> { 2.0 }));
            Assert.IsFalse(File.Exists(p + ".tmp"));
            Assert.AreEqual("[1]", File.ReadAllText(p).Trim());
        }

        [Test]
        public void NullOrEmptyPath_IsMemoryOnly()
        {
            var f = new JarvisStoreFile(null);
            Assert.IsNull(f.ReadList());
            Assert.IsFalse(f.WriteList(new List<object>()));
            Assert.IsFalse(new JarvisStoreFile("").WriteList(new List<object>()));
        }
    }
}
