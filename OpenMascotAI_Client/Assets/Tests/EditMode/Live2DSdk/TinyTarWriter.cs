using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace OpenMascotAI.EditorTools.Live2DSdk.Tests
{
    /// <summary>테스트용 최소 ustar 생성기 — 이름·바이트·타입만 받아 gzip으로 감싼다.</summary>
    public readonly struct TarItem
    {
        public readonly string Name; public readonly byte[] Data; public readonly char Type;
        public readonly bool SpacePaddedSize; public readonly string Prefix; public readonly bool GnuMagic;
        public TarItem(string name, byte[] data, char type = '0', bool spacePaddedSize = false, string prefix = null, bool gnuMagic = false)
        {
            Name = name; Data = data ?? new byte[0]; Type = type;
            SpacePaddedSize = spacePaddedSize; Prefix = prefix; GnuMagic = gnuMagic;
        }
        public static TarItem Text(string name, string text, string prefix = null) => new TarItem(name, Encoding.UTF8.GetBytes(text), prefix: prefix);
    }

    public static class TinyTarWriter
    {
        public static byte[] BuildGzip(IEnumerable<TarItem> items, byte[] trailer = null)
        {
            using var ms = new MemoryStream();
            using (var gz = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
            {
                foreach (var it in items)
                {
                    var h = new byte[512];
                    Encoding.ASCII.GetBytes(it.Name).CopyTo(h, 0);
                    Encoding.ASCII.GetBytes("0000644").CopyTo(h, 100);
                    Encoding.ASCII.GetBytes("0000000").CopyTo(h, 108);
                    Encoding.ASCII.GetBytes("0000000").CopyTo(h, 116);
                    var sizeOctal = System.Convert.ToString(it.Data.Length, 8);
                    Encoding.ASCII.GetBytes(sizeOctal.PadLeft(11, it.SpacePaddedSize ? ' ' : '0')).CopyTo(h, 124);
                    Encoding.ASCII.GetBytes("00000000000").CopyTo(h, 136);
                    for (int i = 148; i < 156; i++) h[i] = (byte)' ';
                    h[156] = (byte)it.Type;
                    if (it.GnuMagic)
                    {
                        // GNU 매직: magic "ustar "(공백)+version " \0" — offset 345는 prefix가 아니라 atime이다
                        Encoding.ASCII.GetBytes("ustar  \0").CopyTo(h, 257);
                        Encoding.ASCII.GetBytes("00000000000").CopyTo(h, 345);   // 가짜 atime(8진 11자리)
                    }
                    else
                    {
                        Encoding.ASCII.GetBytes("ustar").CopyTo(h, 257);
                        h[263] = (byte)'0'; h[264] = (byte)'0';
                        if (!string.IsNullOrEmpty(it.Prefix)) Encoding.ASCII.GetBytes(it.Prefix).CopyTo(h, 345);
                    }
                    int sum = 0; foreach (var b in h) sum += b;
                    Encoding.ASCII.GetBytes(System.Convert.ToString(sum, 8).PadLeft(6, '0') + "\0 ").CopyTo(h, 148);
                    gz.Write(h, 0, 512);
                    gz.Write(it.Data, 0, it.Data.Length);
                    int pad = (512 - it.Data.Length % 512) % 512;
                    if (pad > 0) gz.Write(new byte[pad], 0, pad);
                }
                gz.Write(new byte[1024], 0, 1024);   // 끝 표식: 빈 블록 2개
                if (trailer != null) gz.Write(trailer, 0, trailer.Length);
            }
            return ms.ToArray();
        }

        /// <summary>unitypackage 한 자산 = guid/asset(선택) + guid/asset.meta + guid/pathname.</summary>
        public static IEnumerable<TarItem> Asset(string guid, string pathname, byte[] asset, string meta = "fileFormatVersion: 2\n")
        {
            if (asset != null) yield return new TarItem(guid + "/asset", asset);
            yield return TarItem.Text(guid + "/asset.meta", meta);
            yield return TarItem.Text(guid + "/pathname", pathname);
        }
    }
}
