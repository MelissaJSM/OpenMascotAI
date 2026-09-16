using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace OpenMascotAI.EditorTools.Live2DSdk.Tests
{
    /// <summary>unitypackage(tar.gz) 파서 — 스펙 2026-09-16 live2d-sdk-in-repo §6 테스트 1~4.</summary>
    public class UnityPackageReaderTests
    {
        static List<UnityPackageEntry> Read(IEnumerable<TarItem> items)
            => UnityPackageReader.Read(new MemoryStream(TinyTarWriter.BuildGzip(items)));

        [Test]
        public void FileEntry_YieldsGuidPathBytesMeta()
        {
            var bytes = new byte[] { 1, 2, 3 };
            var items = TinyTarWriter.Asset("abc123", "Assets/X/a.dll", bytes, "fileFormatVersion: 2\nguid: abc123\n");
            var e = Read(items).Single();
            Assert.AreEqual("abc123", e.Guid);
            Assert.AreEqual("Assets/X/a.dll", e.Pathname);
            CollectionAssert.AreEqual(bytes, e.Asset);
            StringAssert.Contains("guid: abc123", e.Meta);
        }

        [Test]
        public void FolderEntry_HasNullAsset()
        {
            var e = Read(TinyTarWriter.Asset("d1", "Assets/X/Folder", asset: null)).Single();
            Assert.IsNull(e.Asset);
            Assert.AreEqual("Assets/X/Folder", e.Pathname);
        }

        [Test]
        public void EmptyFile_HasEmptyNotNullAsset()
        {
            var e = Read(TinyTarWriter.Asset("e1", "Assets/X/empty.txt", new byte[0])).Single();
            Assert.IsNotNull(e.Asset);
            Assert.AreEqual(0, e.Asset.Length);
        }

        [Test]
        public void Pathname_UsesFirstLineOnly()
        {
            var items = new List<TarItem>
            {
                new TarItem("p1/asset", new byte[] { 9 }),
                TarItem.Text("p1/asset.meta", "m"),
                TarItem.Text("p1/pathname", "Assets/X/a.dll\n00"),
            };
            Assert.AreEqual("Assets/X/a.dll", Read(items).Single().Pathname);
        }

        [Test]
        public void Padding_IsSkippedBetweenEntries()
        {
            var big = Enumerable.Range(0, 700).Select(i => (byte)i).ToArray();   // 512 경계에 안 걸리는 크기
            var items = TinyTarWriter.Asset("g1", "Assets/X/big.bin", big)
                .Concat(TinyTarWriter.Asset("g2", "Assets/X/small.bin", new byte[] { 7 }));
            var list = Read(items);
            Assert.AreEqual(2, list.Count);
            Assert.AreEqual(700, list.First(e => e.Guid == "g1").Asset.Length);
            Assert.AreEqual(1, list.First(e => e.Guid == "g2").Asset.Length);
        }

        [Test]
        public void EntriesWithoutPathname_AreDropped_AndDotSlashPrefixIsTolerated()
        {
            var items = new List<TarItem>
            {
                new TarItem("orphan/asset", new byte[] { 1 }),                 // pathname 없음 → 버린다
                new TarItem("./ds1/asset", new byte[] { 2 }),
                TarItem.Text("./ds1/pathname", "Assets/X/b.bin"),
                new TarItem("dir1/", new byte[0], '5'),                       // 디렉터리 엔트리는 무시
            };
            var list = Read(items);
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual("ds1", list[0].Guid);
        }

        [Test]
        public void Result_IsSortedByPathname()
        {
            var items = TinyTarWriter.Asset("z", "Assets/b", new byte[] { 1 })
                .Concat(TinyTarWriter.Asset("a", "Assets/a", new byte[] { 1 }));
            var list = Read(items);
            Assert.AreEqual("Assets/a", list[0].Pathname);
            Assert.AreEqual("Assets/b", list[1].Pathname);
        }

        [Test]
        public void Octal_AcceptsSpacePaddedSize()
        {
            // BSD/GNU 계열은 크기 필드를 "   3522\0"처럼 선행 공백으로 채운다 — 앞의 두 번째 공백에서 끊기면 안 된다.
            var bytes = Enumerable.Range(0, 700).Select(i => (byte)i).ToArray();
            var items = new List<TarItem>
            {
                new TarItem("sp1/asset", bytes, spacePaddedSize: true),
                TarItem.Text("sp1/asset.meta", "m"),
                TarItem.Text("sp1/pathname", "Assets/X/space.bin"),
            };
            var e = Read(items).Single();
            CollectionAssert.AreEqual(bytes, e.Asset);
        }

        [Test]
        public void PosixUstarPrefix_IsJoinedToName()
        {
            var items = new List<TarItem>
            {
                new TarItem("asset", new byte[] { 5 }, prefix: "abc"),
                TarItem.Text("asset.meta", "m", prefix: "abc"),
                TarItem.Text("pathname", "Assets/X/prefixed.bin", prefix: "abc"),
            };
            var e = Read(items).Single();
            Assert.AreEqual("abc", e.Guid);
            Assert.AreEqual("Assets/X/prefixed.bin", e.Pathname);
        }

        [Test]
        public void GnuMagic_IgnoresOffset345()
        {
            // GNU 매직에선 offset 345가 atime이다 — prefix로 잘못 읽으면 이름이 깨진다.
            var items = new List<TarItem>
            {
                new TarItem("g1/asset", new byte[] { 6 }, gnuMagic: true),
                TarItem.Text("g1/asset.meta", "m"),
                TarItem.Text("g1/pathname", "Assets/X/gnu.bin"),
            };
            var e = Read(items).Single();
            Assert.AreEqual("g1", e.Guid);
            Assert.AreEqual("Assets/X/gnu.bin", e.Pathname);
        }

        [Test]
        public void TrailingGarbageAfterEndMarker_IsTolerated()
        {
            var items = TinyTarWriter.Asset("g9", "Assets/X/g9.bin", new byte[] { 3 });
            var trailer = Enumerable.Repeat((byte)0xFF, 1024).ToArray();
            var list = UnityPackageReader.Read(new MemoryStream(TinyTarWriter.BuildGzip(items, trailer)));
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual("g9", list[0].Guid);
        }

        [Test]
        public void CorruptedGzip_Throws()
        {
            var items = TinyTarWriter.Asset("gc", "Assets/X/gc.bin", new byte[] { 4 });
            var bytes = TinyTarWriter.BuildGzip(items);
            int i = bytes.Length / 2;
            bytes[i] ^= 0x55;
            Assert.Catch<System.Exception>(() => UnityPackageReader.Read(new MemoryStream(bytes)));
        }

        [Test]
        public void PreviewPngLeaf_IsIgnored()
        {
            var items = new List<TarItem>
            {
                new TarItem("p1/asset", new byte[] { 1, 2 }),
                TarItem.Text("p1/asset.meta", "m"),
                TarItem.Text("p1/pathname", "Assets/X/p.dll"),
                new TarItem("p1/preview.png", new byte[] { 9, 9, 9, 9 }),
            };
            var e = Read(items).Single();
            Assert.AreEqual("p1", e.Guid);
            CollectionAssert.AreEqual(new byte[] { 1, 2 }, e.Asset);
        }
    }
}
