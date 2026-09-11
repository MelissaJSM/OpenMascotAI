using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>휴지통 $I 메타 파싱·복원 전제 조건 — 스펙 2026-09-11 §3.4.</summary>
    public class RecycleBinIndexTests
    {
        static byte[] V2(string path)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(2L); w.Write(123L); w.Write(DateTime.Now.ToFileTime());
            w.Write(path.Length + 1);
            w.Write(Encoding.Unicode.GetBytes(path + "\0"));
            return ms.ToArray();
        }

        static byte[] V1(string path)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(1L); w.Write(123L); w.Write(DateTime.Now.ToFileTime());
            var buf = new byte[520];
            Encoding.Unicode.GetBytes(path, 0, path.Length, buf, 0);
            w.Write(buf);
            return ms.ToArray();
        }

        [Test]
        public void Parse_Version2_Windows10()
        {
            Assert.IsTrue(RecycleBinIndex.TryParse(V2(@"C:\Users\me\Desktop\보고서.docx"), out var p));
            Assert.AreEqual(@"C:\Users\me\Desktop\보고서.docx", p);
        }

        [Test]
        public void Parse_ExposesDeletionTime()
        {
            var bytes = V2(@"C:\x\y.txt");
            Assert.IsTrue(RecycleBinIndex.TryParse(bytes, out _, out long at));
            Assert.AreEqual(BitConverter.ToInt64(bytes, 16), at);
        }

        [Test]
        public void Parse_Version1_Vista()
        {
            Assert.IsTrue(RecycleBinIndex.TryParse(V1(@"D:\old\a.txt"), out var p));
            Assert.AreEqual(@"D:\old\a.txt", p);
        }

        [Test]
        public void Parse_Garbage_Fails()
        {
            Assert.IsFalse(RecycleBinIndex.TryParse(null, out _));
            Assert.IsFalse(RecycleBinIndex.TryParse(new byte[10], out _));
            var bad = V2(@"C:\x"); bad[0] = 9;   // 모르는 버전
            Assert.IsFalse(RecycleBinIndex.TryParse(bad, out _));
            var trunc = V2(@"C:\long\path\file.txt"); Array.Resize(ref trunc, 30);
            Assert.IsFalse(RecycleBinIndex.TryParse(trunc, out _));
        }

        [Test]
        public void Restore_WhenOriginalExists_IsStale()
        {
            var tmp = Path.Combine(Path.GetTempPath(), "rb-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(tmp, "x");
            try
            {
                var r = RecycleBinIndex.Restore(tmp);
                Assert.IsFalse(r.Ok); Assert.AreEqual("undo_stale", r.Error);
            }
            finally { File.Delete(tmp); }
        }
    }
}
