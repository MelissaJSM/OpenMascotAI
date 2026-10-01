using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>업데이트 적용기의 폴더 이동·삭제 재시도 — 권한·공유 위반만 짧은 백오프(0.2·0.5·1·2초)로 다시 해 본다. 대기는 주입.</summary>
    public class IoRetryTests
    {
        static IOException Sharing() => new IOException("sharing violation", unchecked((int)0x80070020));
        static IOException AccessDenied() => new IOException("access denied", unchecked((int)0x80070005));

        [Test]
        public void Backoff_IsShortAndIncreasing()
            => CollectionAssert.AreEqual(new long[] { 200, 500, 1000, 2000 }, Array.ConvertAll(IoRetry.Backoff, t => (long)Math.Round(t.TotalMilliseconds)));

        [Test]
        public void IsTransient_OnlyPermissionAndSharingViolations()
        {
            Assert.IsTrue(IoRetry.IsTransient(new UnauthorizedAccessException("x")));
            Assert.IsTrue(IoRetry.IsTransient(Sharing()));
            Assert.IsTrue(IoRetry.IsTransient(AccessDenied()));
            Assert.IsFalse(IoRetry.IsTransient(new IOException("disk full", unchecked((int)0x80070070))));
            Assert.IsFalse(IoRetry.IsTransient(new FileNotFoundException("x")));
            Assert.IsFalse(IoRetry.IsTransient(new DirectoryNotFoundException("x")));
            Assert.IsFalse(IoRetry.IsTransient(new ArgumentException("x")));
            Assert.IsFalse(IoRetry.IsTransient(null));
        }

        [Test]
        public void Success_FirstTry_DoesNotWait()
        {
            var waits = new List<TimeSpan>(); int calls = 0;
            IoRetry.Run(() => calls++, waits.Add);
            Assert.AreEqual(1, calls);
            Assert.IsEmpty(waits);
        }

        [Test]
        public void TransientTwice_ThenSucceeds_WaitsTheFirstTwoSteps()
        {
            var waits = new List<TimeSpan>(); int calls = 0;
            IoRetry.Run(() => { if (++calls <= 2) throw Sharing(); }, waits.Add);
            Assert.AreEqual(3, calls);
            CollectionAssert.AreEqual(new[] { IoRetry.Backoff[0], IoRetry.Backoff[1] }, waits);
        }

        [Test]
        public void AlwaysTransient_WaitsEveryStep_ThenRethrowsLastException()
        {
            var waits = new List<TimeSpan>(); int calls = 0;
            var ex = Assert.Throws<UnauthorizedAccessException>(() => IoRetry.Run(() => { calls++; throw new UnauthorizedAccessException("locked " + calls); }, waits.Add));
            Assert.AreEqual(IoRetry.Backoff.Length + 1, calls);
            Assert.AreEqual(IoRetry.Backoff.Length, waits.Count);
            StringAssert.Contains("locked " + calls, ex.Message, "마지막 예외를 그대로 던진다");
        }

        [Test]
        public void NonTransient_IsNotRetried()
        {
            var waits = new List<TimeSpan>(); int calls = 0;
            Assert.Throws<DirectoryNotFoundException>(() => IoRetry.Run(() => { calls++; throw new DirectoryNotFoundException("x"); }, waits.Add));
            Assert.AreEqual(1, calls);
            Assert.IsEmpty(waits);
        }

        [Test]
        public void Retry_IsLogged()
        {
            var log = new List<string>(); int calls = 0;
            IoRetry.Run(() => { if (++calls == 1) throw AccessDenied(); }, _ => { }, log.Add, "move data");
            Assert.AreEqual(1, log.Count);
            StringAssert.Contains("move data", log[0]);
        }

        [Test, Platform(Include = "Win")]
        public void RealDirectoryMove_RecoversWhenLockIsReleasedDuringWait()
        {
            // 백신·검색 색인이 갓 만든 파일을 잠깐 잡은 상황 — 안에 열린 파일이 있으면 Windows가 폴더 이름 바꾸기를 거부한다.
            // 첫 대기 동안 잠금이 풀리면 다시 해 본 이동이 성공해야 한다(UpdateApplierTests의 간헐 "Access denied"와 같은 유형).
            var root = Path.Combine(Path.GetTempPath(), "om-ioretry-" + Guid.NewGuid().ToString("N"));
            FileStream stream = null;
            try
            {
                var src = Path.Combine(root, "a"); var dst = Path.Combine(root, "b");
                Directory.CreateDirectory(src);
                var held = Path.Combine(src, "x.bin");
                File.WriteAllText(held, "x");
                stream = new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.None);
                int waits = 0;
                IoRetry.Run(() => Directory.Move(src, dst), _ => { waits++; stream.Dispose(); });
                Assert.IsTrue(Directory.Exists(dst));
                Assert.AreEqual(1, waits, "한 번 기다린 뒤 성공");
            }
            finally
            {
                stream?.Dispose();
                try { Directory.Delete(root, true); } catch { }
            }
        }
    }
}
