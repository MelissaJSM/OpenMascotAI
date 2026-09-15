using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenMascotAI.Jarvis
{
    /// <summary>도구 경로 인자 정규화 — `~`·`%ENV%`·한글 별칭(바탕화면/문서/다운로드/사진)·상대경로(바탕화면 기준). 스펙 §4 머리말.</summary>
    public sealed class JarvisPaths
    {
        readonly string _home, _desktop;
        readonly Func<string, string> _env;
        readonly string[] _protectedRoots;
        static readonly Regex EnvVar = new Regex("%([A-Za-z_][A-Za-z0-9_]*)%");

        /// <param name="protectedRoots">쓰기·삭제를 막을 시스템 폴더. null이면 env로 기본값(%WINDIR%·Program Files·ProgramData\Microsoft)을 만든다.</param>
        public JarvisPaths(string home, string desktop, Func<string, string> env, IEnumerable<string> protectedRoots = null)
        {
            _home = home; _desktop = desktop; _env = env;
            _protectedRoots = Prepare(protectedRoots ?? DefaultProtectedRoots(env));
        }

        public static JarvisPaths Default()
            => new JarvisPaths(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                               Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                               Environment.GetEnvironmentVariable);

        public string Home => _home;
        public string Desktop => _desktop;

        static IEnumerable<string> DefaultProtectedRoots(Func<string, string> env)
        {
            if (env == null) yield break;
            string Get(string name) { try { return env(name); } catch (Exception) { return null; } }
            yield return Get("WINDIR");
            yield return Get("SystemRoot");
            yield return Get("ProgramFiles");
            yield return Get("ProgramFiles(x86)");
            var pd = Get("ProgramData");
            if (!string.IsNullOrWhiteSpace(pd)) yield return Path.Combine(pd, "Microsoft");
        }

        /// <summary>정규화 + 끝의 구분자 제거 — 접두 비교가 폴더 경계에서만 맞도록.</summary>
        static string[] Prepare(IEnumerable<string> roots)
        {
            var list = new List<string>();
            foreach (var r in roots)
            {
                if (string.IsNullOrWhiteSpace(r)) continue;
                string full;
                try { full = Path.GetFullPath(r.Trim()); } catch (Exception) { full = r.Trim(); }
                full = full.TrimEnd('\\', '/');
                if (full.Length > 0 && !list.Contains(full, StringComparer.OrdinalIgnoreCase)) list.Add(full);
            }
            return list.ToArray();
        }

        /// <summary>
        /// 시스템 폴더(%WINDIR%·Program Files·ProgramData\Microsoft) 안인가 — 쓰기·삭제 도구가 막는 판정.
        /// 읽기는 막지 않는다. 판정에 실패하면(경로가 이상하면) 안전 쪽인 "보호됨"으로 답한다.
        /// </summary>
        public bool IsProtected(string fullPath)
        {
            if (_protectedRoots.Length == 0) return false;
            if (string.IsNullOrWhiteSpace(fullPath)) return false;
            string p;
            try { p = Path.GetFullPath(fullPath.Trim().Trim('"')); } catch (Exception) { return true; }
            p = p.TrimEnd('\\', '/');
            foreach (var root in _protectedRoots)
            {
                if (string.Equals(p, root, StringComparison.OrdinalIgnoreCase)) return true;
                if (p.Length > root.Length &&
                    p.StartsWith(root, StringComparison.OrdinalIgnoreCase) &&
                    (p[root.Length] == '\\' || p[root.Length] == '/')) return true;
            }
            return false;
        }

        public string KnownFolder(string alias)
        {
            switch ((alias ?? "").Trim().ToLowerInvariant())
            {
                case "desktop": case "바탕화면": case "바탕 화면": return _desktop;   // loc-ignore
                case "documents": case "문서": case "내 문서": return Path.Combine(_home, "Documents");   // loc-ignore
                case "downloads": case "다운로드": return Path.Combine(_home, "Downloads");   // loc-ignore
                case "pictures": case "사진": case "그림": return Path.Combine(_home, "Pictures");   // loc-ignore
                case "music": case "음악": return Path.Combine(_home, "Music");   // loc-ignore
                case "videos": case "동영상": case "비디오": return Path.Combine(_home, "Videos");   // loc-ignore
                case "home": case "홈": case "~": return _home;   // loc-ignore
                default: return null;
            }
        }

        public string Normalize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var p = raw.Trim().Trim('"');
            p = EnvVar.Replace(p, m => _env(m.Groups[1].Value) ?? m.Value);
            p = p.Replace('/', '\\');
            if (p == "~") return _home;
            if (p.StartsWith("~\\")) p = Path.Combine(_home, p.Substring(2));
            // 한글/영문 별칭 접두 (예: "바탕화면\a.txt", "문서\x")
            int sep = p.IndexOf('\\');
            string head = sep < 0 ? p : p.Substring(0, sep);
            var known = KnownFolder(head);
            if (known != null) p = sep < 0 ? known : Path.Combine(known, p.Substring(sep + 1));
            if (!Path.IsPathRooted(p)) p = Path.Combine(_desktop, p);
            try { return Path.GetFullPath(p); } catch { return p; }
        }
    }
}
