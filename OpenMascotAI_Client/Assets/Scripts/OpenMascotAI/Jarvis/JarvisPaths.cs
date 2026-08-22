using System;
using System.IO;
using System.Text.RegularExpressions;

namespace OpenMascotAI.Jarvis
{
    /// <summary>도구 경로 인자 정규화 — `~`·`%ENV%`·한글 별칭(바탕화면/문서/다운로드/사진)·상대경로(바탕화면 기준). 스펙 §4 머리말.</summary>
    public sealed class JarvisPaths
    {
        readonly string _home, _desktop;
        readonly Func<string, string> _env;
        static readonly Regex EnvVar = new Regex("%([A-Za-z_][A-Za-z0-9_]*)%");

        public JarvisPaths(string home, string desktop, Func<string, string> env) { _home = home; _desktop = desktop; _env = env; }

        public static JarvisPaths Default()
            => new JarvisPaths(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                               Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                               Environment.GetEnvironmentVariable);

        public string Home => _home;
        public string Desktop => _desktop;

        public string KnownFolder(string alias)
        {
            switch ((alias ?? "").Trim().ToLowerInvariant())
            {
                case "desktop": case "바탕화면": case "바탕 화면": return _desktop;
                case "documents": case "문서": case "내 문서": return Path.Combine(_home, "Documents");
                case "downloads": case "다운로드": return Path.Combine(_home, "Downloads");
                case "pictures": case "사진": case "그림": return Path.Combine(_home, "Pictures");
                case "music": case "음악": return Path.Combine(_home, "Music");
                case "videos": case "동영상": case "비디오": return Path.Combine(_home, "Videos");
                case "home": case "홈": case "~": return _home;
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
