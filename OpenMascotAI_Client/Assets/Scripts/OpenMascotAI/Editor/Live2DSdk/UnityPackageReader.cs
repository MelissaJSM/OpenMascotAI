using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>unitypackage 안의 자산 하나. Asset이 null이면 폴더(패키지에 asset 파일이 없다).</summary>
    public sealed class UnityPackageEntry
    {
        public string Guid;
        public string Pathname;
        public byte[] Asset;
        public string Meta;
    }

    /// <summary>
    /// unitypackage = gzip(tar). 엔트리는 `guid/asset`·`guid/asset.meta`·`guid/pathname` 세 파일뿐이다
    /// (32자 guid라 longname이 나오지 않는다). 512바이트 ustar 헤더, 8진 크기, 타입 '0'만 읽고 나머지는 건너뛴다.
    /// 순수 함수 — 스트림만 받는다(스펙 2026-09-16 live2d-sdk-in-repo §4.1).
    /// </summary>
    public static class UnityPackageReader
    {
        public static List<UnityPackageEntry> Read(Stream gzipStream)
        {
            var byGuid = new Dictionary<string, UnityPackageEntry>(StringComparer.Ordinal);
            using var gz = new GZipStream(gzipStream, CompressionMode.Decompress);
            var header = new byte[512];
            while (ReadExactly(gz, header, 512))
            {
                if (IsZeroBlock(header)) break;   // 끝 표식(빈 블록) — 첫 빈 블록에서 멈춘다
                string name = ReadString(header, 0, 100);
                string prefix = ReadString(header, 345, 155);
                if (prefix.Length > 0) name = prefix + "/" + name;
                if (name.StartsWith("./", StringComparison.Ordinal)) name = name.Substring(2);
                long size = ReadOctal(header, 124, 12);
                char type = (char)header[156];

                byte[] data = null;
                if (size > 0)
                {
                    data = new byte[size];
                    if (!ReadExactly(gz, data, (int)size)) throw new InvalidDataException("tar truncated at " + name);
                }
                int pad = (int)((512 - size % 512) % 512);
                if (pad > 0 && !ReadExactly(gz, new byte[pad], pad)) throw new InvalidDataException("tar truncated (pad) at " + name);

                if (type != '0' && type != '\0') continue;   // 디렉터리('5')·pax('x','g') 등은 데이터만 건너뛰었다
                var slash = name.IndexOf('/');
                if (slash <= 0 || name.IndexOf('/', slash + 1) >= 0) continue;
                var guid = name.Substring(0, slash);
                var leaf = name.Substring(slash + 1);
                if (!byGuid.TryGetValue(guid, out var e)) { e = new UnityPackageEntry { Guid = guid }; byGuid[guid] = e; }
                switch (leaf)
                {
                    case "asset": e.Asset = data ?? Array.Empty<byte>(); break;
                    case "asset.meta": e.Meta = data == null ? string.Empty : Encoding.UTF8.GetString(data); break;
                    case "pathname": e.Pathname = FirstLine(data); break;
                }
            }

            var list = new List<UnityPackageEntry>();
            foreach (var e in byGuid.Values) if (!string.IsNullOrEmpty(e.Pathname)) list.Add(e);
            list.Sort((a, b) => string.CompareOrdinal(a.Pathname, b.Pathname));
            return list;
        }

        static bool ReadExactly(Stream s, byte[] buf, int count)
        {
            int off = 0;
            while (off < count)
            {
                int n = s.Read(buf, off, count - off);
                if (n <= 0) return off == 0 ? false : throw new InvalidDataException("unexpected end of tar");
                off += n;
            }
            return true;
        }

        static bool IsZeroBlock(byte[] b) { for (int i = 0; i < b.Length; i++) if (b[i] != 0) return false; return true; }

        static string ReadString(byte[] b, int off, int len)
        {
            int end = off;
            while (end < off + len && b[end] != 0) end++;
            return Encoding.ASCII.GetString(b, off, end - off);
        }

        static long ReadOctal(byte[] b, int off, int len)
        {
            long v = 0;
            for (int i = off; i < off + len; i++)
            {
                byte c = b[i];
                if (c == 0 || c == (byte)' ') { if (v > 0 || i > off) break; continue; }
                if (c < (byte)'0' || c > (byte)'7') break;
                v = v * 8 + (c - (byte)'0');
            }
            return v;
        }

        static string FirstLine(byte[] data)
        {
            if (data == null) return null;
            var s = Encoding.UTF8.GetString(data);
            int nl = s.IndexOfAny(new[] { '\n', '\r' });
            return (nl >= 0 ? s.Substring(0, nl) : s).Trim();
        }
    }
}
