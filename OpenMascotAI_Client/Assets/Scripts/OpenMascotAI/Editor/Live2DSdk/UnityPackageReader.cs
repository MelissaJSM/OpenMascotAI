// ──────────────────────────────────────────────────────────────────────────────
// Editor/Live2DSdk/UnityPackageReader.cs
// .unitypackage(gzip으로 싼 tar)를 외부 라이브러리 없이 직접 풀어 guid별 {pathname, asset, asset.meta} 엔트리 목록으로 만드는 순수 파서.
// CubismCoreInstaller가 스트림을 넘겨 부르고, 결과는 CubismCorePlan이 받는다. EditMode 테스트 대상.
// EN: Minimal gzip+ustar reader for .unitypackage files: collects each guid's pathname, asset bytes and
//     .meta text into UnityPackageEntry records sorted by pathname. Pure (stream in, list out).
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>tar 안 폴더 이름이자 Unity 에셋 GUID(32자 hex).</summary>
        public string Guid;
        /// <summary>프로젝트 상대 경로(pathname 파일의 첫 줄).</summary>
        public string Pathname;
        /// <summary>에셋 본문 바이트. null이면 폴더 엔트리.</summary>
        public byte[] Asset;
        /// <summary>asset.meta 내용(없으면 null).</summary>
        public string Meta;
    }

    /// <summary>
    /// unitypackage = gzip(tar). 엔트리는 `guid/asset`·`guid/asset.meta`·`guid/pathname` 세 파일뿐이다
    /// (32자 guid라 longname이 나오지 않는다). 512바이트 ustar 헤더, 8진 크기, 타입 '0'만 읽고 나머지는 건너뛴다.
    /// 순수 함수 — 스트림만 받는다(스펙 2026-09-16 live2d-sdk-in-repo §4.1).
    /// </summary>
    public static class UnityPackageReader
    {
        /// <summary>
        /// gzip 스트림을 끝까지 읽어 pathname이 있는 엔트리만 경로 순으로 돌려준다.
        /// 스트림이 엔트리 중간에서 끊기면 InvalidDataException(GZip CRC 오류도 여기서 난다).
        /// </summary>
        public static List<UnityPackageEntry> Read(Stream gzipStream)
        {
            var byGuid = new Dictionary<string, UnityPackageEntry>(StringComparer.Ordinal);
            using var gz = new GZipStream(gzipStream, CompressionMode.Decompress);
            var header = new byte[512];
            var pad = new byte[512];
            while (ReadExactly(gz, header, 512))
            {
                if (IsZeroBlock(header)) break;   // 끝 표식(빈 블록) — 첫 빈 블록에서 멈춘다
                string name = ReadString(header, 0, 100);
                // offset 345는 POSIX ustar에서만 prefix다 — GNU 매직("ustar  \0")에선 atime이라 읽으면 안 된다.
                string prefix = IsPosixUstar(header) ? ReadString(header, 345, 155) : "";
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
                int padLen = (int)((512 - size % 512) % 512);
                if (padLen > 0 && !ReadExactly(gz, pad, padLen)) throw new InvalidDataException("tar truncated (pad) at " + name);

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

            // 끝 표식 뒤의 남은 바이트를 비운다 — GZipStream은 트레일러까지 읽어야 CRC를 검사한다(스펙 §4.3-1)
            var drain = new byte[8192];
            while (gz.Read(drain, 0, drain.Length) > 0) { }

            var list = new List<UnityPackageEntry>();
            foreach (var e in byGuid.Values) if (!string.IsNullOrEmpty(e.Pathname)) list.Add(e);
            list.Sort((a, b) => string.CompareOrdinal(a.Pathname, b.Pathname));
            return list;
        }

        /// <summary>POSIX ustar 헤더인지 — magic(257..262) == "ustar\0" && version(263..264) == "00".
        /// GNU tar의 매직 "ustar  \0"(공백 2개)은 offset 345가 prefix가 아니라 atime이라 구분해야 한다.</summary>
        static bool IsPosixUstar(byte[] h)
        {
            return h[257] == (byte)'u' && h[258] == (byte)'s' && h[259] == (byte)'t' && h[260] == (byte)'a' && h[261] == (byte)'r'
                && h[262] == 0 && h[263] == (byte)'0' && h[264] == (byte)'0';
        }

        /// <summary>정확히 count바이트를 채운다. 첫 바이트부터 EOF면 false(정상 종료), 중간에 끊기면 InvalidDataException.</summary>
        // false = 스트림 끝(정상 종료), 예외 = 엔트리 중간에서 잘림(손상)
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

        /// <summary>512바이트 블록이 전부 0인지(tar 끝 표식).</summary>
        static bool IsZeroBlock(byte[] b) { for (int i = 0; i < b.Length; i++) if (b[i] != 0) return false; return true; }

        /// <summary>헤더의 NUL 종료 ASCII 필드를 읽는다.</summary>
        static string ReadString(byte[] b, int off, int len)
        {
            int end = off;
            while (end < off + len && b[end] != 0) end++;
            return Encoding.ASCII.GetString(b, off, end - off);
        }

        /// <summary>헤더의 8진 숫자 필드(크기 등)를 읽는다. 선행 공백·NUL은 건너뛰고 숫자 뒤 첫 공백·NUL에서 멈춘다.</summary>
        static long ReadOctal(byte[] b, int off, int len)
        {
            long v = 0; bool started = false;
            for (int i = off; i < off + len; i++)
            {
                byte c = b[i];
                if (c == 0 || c == (byte)' ') { if (started) break; continue; }   // 선행 공백·0은 건너뛰고, 숫자 뒤의 공백·NUL에서 끝난다
                if (c < (byte)'0' || c > (byte)'7') break;
                started = true;
                v = v * 8 + (c - (byte)'0');
            }
            return v;
        }

        /// <summary>pathname 파일의 첫 줄(UTF-8, 양끝 공백 제거). data가 null이면 null.</summary>
        static string FirstLine(byte[] data)
        {
            if (data == null) return null;
            var s = Encoding.UTF8.GetString(data);
            int nl = s.IndexOfAny(new[] { '\n', '\r' });
            return (nl >= 0 ? s.Substring(0, nl) : s).Trim();
        }
    }
}
