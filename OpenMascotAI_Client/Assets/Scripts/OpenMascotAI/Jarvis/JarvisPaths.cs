// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisPaths.cs
// 파일 도구의 경로 인자 정규화·보호 폴더 판정. JarvisHost.Bind가 Default()로 만들어 JarvisToolSet.CreateAll에 넘기고,
// Tools/의 파일·앱 도구들이 Normalize/IsProtected를 부른다. 테스트는 home·desktop·env·알려진 폴더 조회를 주입한다.
// EN: Resolves tool path arguments (~, %ENV%, Korean folder aliases, desktop-relative) and decides whether a
//     path lies under a protected system root. Built once in JarvisHost.Bind and shared by the file tools.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>알려진 폴더 조회 키 — 문서·다운로드·사진·음악·동영상(knownFolder 함수가 받는 값).</summary>
        public const string DocumentsKey = "Documents", DownloadsKey = "Downloads", PicturesKey = "Pictures", MusicKey = "Music", VideosKey = "Videos";

        readonly string _home, _desktop;
        readonly Func<string, string> _env;
        readonly Func<string, string> _knownFolder;
        readonly string[] _protectedRoots;
        /// <summary>쓰기·이름변경 때 "막지는 않되 확인을 받는" 민감 위치(시작프로그램·앱 데이터·설정 파일 폴더, 부록 S4). IsProtected(차단)와 다르다.</summary>
        readonly string[] _sensitiveRoots;
        /// <summary>%NAME% 꼴 환경 변수 참조.</summary>
        static readonly Regex EnvVar = new Regex("%([A-Za-z_][A-Za-z0-9_]*)%");

        /// <summary>홈·바탕화면 경로와 환경 변수 조회 함수를 주입한다(테스트는 가짜 값을 넣는다).</summary>
        /// <param name="protectedRoots">쓰기·삭제를 막을 시스템 폴더. null이면 env로 기본값(%WINDIR%·Program Files·ProgramData\Microsoft)을 만든다.</param>
        /// <param name="knownFolder">알려진 폴더 조회(키 → 실제 경로, 모르면 null). null이거나 답이 없으면 홈 아래 고정 이름(Documents 등)으로 폴백한다.</param>
        public JarvisPaths(string home, string desktop, Func<string, string> env, IEnumerable<string> protectedRoots = null,
                           Func<string, string> knownFolder = null, IEnumerable<string> sensitiveRoots = null)
        {
            _home = home; _desktop = desktop; _env = env; _knownFolder = knownFolder;
            _protectedRoots = Prepare(protectedRoots ?? DefaultProtectedRoots(env));
            _sensitiveRoots = Prepare(sensitiveRoots ?? new string[0]);
        }

        /// <summary>
        /// 실제 사용자 프로필·바탕화면·프로세스 환경 변수·셸 알려진 폴더(SHGetKnownFolderPath)로 만든 인스턴스(런타임용).
        /// extraSensitive는 앱이 아는 민감 위치(설정 파일 폴더·persistentDataPath 등)를 더한다 — 시작프로그램 폴더는 여기서 자동으로 넣는다(부록 S4).
        /// </summary>
        public static JarvisPaths Default(IEnumerable<string> extraSensitive = null)
        {
            var sensitive = new List<string>();
            try { var sp = OpenMascotAI.Native.Win32.KnownFolderPath(OpenMascotAI.Native.Win32.FolderStartup); if (!string.IsNullOrWhiteSpace(sp)) sensitive.Add(sp); }
            catch (Exception) { }
            if (extraSensitive != null) sensitive.AddRange(extraSensitive);
            return new JarvisPaths(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                                   Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                                   Environment.GetEnvironmentVariable, null, ShellKnownFolder, sensitive);
        }

        /// <summary>조회 키 → SHGetKnownFolderPath. 모르는 키·실패는 null(폴백).</summary>
        static string ShellKnownFolder(string key)
        {
            switch (key)
            {
                case DocumentsKey: return OpenMascotAI.Native.Win32.KnownFolderPath(OpenMascotAI.Native.Win32.FolderDocuments);
                case DownloadsKey: return OpenMascotAI.Native.Win32.KnownFolderPath(OpenMascotAI.Native.Win32.FolderDownloads);
                case PicturesKey: return OpenMascotAI.Native.Win32.KnownFolderPath(OpenMascotAI.Native.Win32.FolderPictures);
                case MusicKey: return OpenMascotAI.Native.Win32.KnownFolderPath(OpenMascotAI.Native.Win32.FolderMusic);
                case VideosKey: return OpenMascotAI.Native.Win32.KnownFolderPath(OpenMascotAI.Native.Win32.FolderVideos);
                default: return null;
            }
        }

        /// <summary>사용자 프로필 폴더(~).</summary>
        public string Home => _home;
        /// <summary>바탕화면 폴더 — 상대 경로의 기준.</summary>
        public string Desktop => _desktop;

        /// <summary>기본 보호 루트 — WINDIR/SystemRoot/Program Files(x86)/ProgramData\Microsoft. env 조회가 던져도 건너뛴다.</summary>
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
            return UnderAny(p, _protectedRoots);
        }

        /// <summary>
        /// 쓰기·이름변경·복사·이동의 대상이 민감 위치(시작프로그램 폴더·앱 데이터·설정 파일 폴더) 안인가 — 막지는 않되 확인을 받는다(부록 S4).
        /// 여기에 쓰면 다음 로그인 때 자동 실행되거나 자비스 자신의 설정·허용 목록이 바뀔 수 있어서다. 판정 실패(이상한 경로)는 안전 쪽인 "민감함"으로.
        /// </summary>
        public bool IsSensitiveWriteTarget(string fullPath)
        {
            if (_sensitiveRoots.Length == 0) return false;
            if (string.IsNullOrWhiteSpace(fullPath)) return false;
            string p;
            try { p = Path.GetFullPath(fullPath.Trim().Trim('"')); } catch (Exception) { return true; }
            p = p.TrimEnd('\\', '/');
            return UnderAny(p, _sensitiveRoots);
        }

        /// <summary>정규화된 경로 p가 roots 중 하나와 같거나 그 하위(폴더 경계)인가.</summary>
        static bool UnderAny(string p, string[] roots)
        {
            foreach (var root in roots)
            {
                if (string.Equals(p, root, StringComparison.OrdinalIgnoreCase)) return true;
                if (p.Length > root.Length &&
                    p.StartsWith(root, StringComparison.OrdinalIgnoreCase) &&
                    (p[root.Length] == '\\' || p[root.Length] == '/')) return true;
            }
            return false;
        }

        /// <summary>
        /// 한글/영문 폴더 별칭("바탕화면", "documents", "~" 등) → 실제 경로. 모르는 별칭은 null.
        /// 문서·다운로드·사진·음악·동영상은 알려진 폴더 조회(SHGetKnownFolderPath)를 먼저 묻는다 — OneDrive 폴더 백업이나 위치를 옮긴 PC에서
        /// 홈 아래 고정 이름은 다른 곳을 가리켜 "문서에 저장해줘"가 엉뚱한 폴더에 썼다(D31). 조회가 답하지 못하면 고정 이름으로 폴백한다.
        /// </summary>
        public string KnownFolder(string alias)
        {
            switch ((alias ?? "").Trim().ToLowerInvariant())
            {
                case "desktop": case "바탕화면": case "바탕 화면": return _desktop;   // loc-ignore
                case "documents": case "문서": case "내 문서": return Known(DocumentsKey);   // loc-ignore
                case "downloads": case "다운로드": return Known(DownloadsKey);   // loc-ignore
                case "pictures": case "사진": case "그림": return Known(PicturesKey);   // loc-ignore
                case "music": case "음악": return Known(MusicKey);   // loc-ignore
                case "videos": case "동영상": case "비디오": return Known(VideosKey);   // loc-ignore
                case "home": case "홈": case "~": return _home;   // loc-ignore
                default: return null;
            }
        }

        /// <summary>알려진 폴더 조회 결과(비었거나 실패면 홈 아래 같은 이름 — 키가 곧 영문 폴더 이름이다).</summary>
        string Known(string key)
        {
            string found = null;
            try { found = _knownFolder?.Invoke(key); } catch (Exception) { found = null; }
            return string.IsNullOrWhiteSpace(found) ? Path.Combine(_home, key) : found;
        }

        /// <summary>
        /// 모델이 준 경로를 절대 경로로: 따옴표 제거 → %ENV% 치환 → 슬래시 통일 → ~ 확장 → 첫 세그먼트 별칭 치환 →
        /// 상대 경로는 바탕화면 기준 → GetFullPath. 빈 입력은 null. 존재 여부는 확인하지 않는다.
        /// </summary>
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
