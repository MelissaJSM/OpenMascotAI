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
        public TarItem(string name, byte[] data, char type = '0') { Name = name; Data = data ?? new byte[0]; Type = type; }
        public static TarItem Text(string name, string text) => new TarItem(name, Encoding.UTF8.GetBytes(text));
    }

    public static class TinyTarWriter
    {
        public static byte[] BuildGzip(IEnumerable<TarItem> items)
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
                    Encoding.ASCII.GetBytes(System.Convert.ToString(it.Data.Length, 8).PadLeft(11, '0')).CopyTo(h, 124);
                    Encoding.ASCII.GetBytes("00000000000").CopyTo(h, 136);
                    for (int i = 148; i < 156; i++) h[i] = (byte)' ';
                    h[156] = (byte)it.Type;
                    Encoding.ASCII.GetBytes("ustar").CopyTo(h, 257);
                    h[263] = (byte)'0'; h[264] = (byte)'0';
                    int sum = 0; foreach (var b in h) sum += b;
                    Encoding.ASCII.GetBytes(System.Convert.ToString(sum, 8).PadLeft(6, '0') + "\0 ").CopyTo(h, 148);
                    gz.Write(h, 0, 512);
                    gz.Write(it.Data, 0, it.Data.Length);
                    int pad = (512 - it.Data.Length % 512) % 512;
                    if (pad > 0) gz.Write(new byte[pad], 0, pad);
                }
                gz.Write(new byte[1024], 0, 1024);   // 끝 표식: 빈 블록 2개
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
