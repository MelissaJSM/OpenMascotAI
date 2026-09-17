// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/UserAliases.cs
// 사용자 별칭 파일(aliases.txt, "이름 = 대상") 읽기·등록·편집 열기. 도구가 아니라 정적 저장소 —
// JarvisHost.Bind가 Initialize, WebTools.SiteUrl·AppAliases가 Lookup, register_alias 도구(WebTools)가 RegisterAsync,
// 설정 자비스 탭 버튼이 OpenForEdit를 부른다. 저장 시각 변화로 자동 재로드, 조회는 정적 락으로 스레드 안전.
// EN: User alias file (aliases.txt, "name = target") — takes precedence over the built-in site/app tables and Start-menu
//     search. Initialized by JarvisHost, queried by WebTools/AppAliases, appended by the register_alias tool (which the
//     dispatcher confirms). Auto-reloads when the file's mtime changes; lookups are lock-protected.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 사용자 별칭(사이트·앱) — 자비스 데이터 폴더의 aliases.txt를 "이름 = 대상" 한 줄 형식으로
    /// 읽어 내장 별칭표(AppAliases·WebTools.Sites)와 시작 메뉴 검색보다 우선 적용한다
    /// (2026-08-28 사용자 요청 — 내장표로 못 덮는 개인 사이트·특이 설치 경로용).
    /// 파일 저장 시각이 바뀌면 다음 조회에서 자동 재로드 — 앱 재시작 불필요.
    /// 도구는 워커 스레드에서도 돌므로 조회는 잠금으로 보호한다.
    /// </summary>
    public static class UserAliases
    {
        /// <summary>자비스 데이터 폴더 안의 별칭 파일 이름.</summary>
        public const string FileName = "aliases.txt";

        static readonly object Lock = new object();   // _path·_map·_stamp와 파일 추가 쓰기를 보호
        static string _path;                          // 별칭 파일 전체 경로(null = 미초기화)
        static Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // 마지막으로 읽은 표
        static DateTime _stamp;                       // _map을 읽었을 때의 파일 저장 시각(UTC) — 바뀌면 재로드

        /// <summary>
        /// 기동 시(JarvisHost.Bind, 메인스레드) 데이터 폴더로 초기화 — 템플릿이 없으면 만든다.
        /// null을 주면 비활성(미초기화) 상태로 되돌린다(테스트 격리용).
        /// </summary>
        public static void Initialize(string dataDir)
        {
            lock (Lock)
            {
                _path = string.IsNullOrEmpty(dataDir) ? null : Path.Combine(dataDir, FileName);
                _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _stamp = default;
            }
            try { EnsureTemplate(); } catch (Exception) { }   // 템플릿은 편의 — 실패해도 조회는 동작
        }

        /// <summary>별칭 파일 전체 경로(미초기화면 null) — 설정 탭 안내 표시용.</summary>
        public static string FilePath { get { lock (Lock) return _path; } }

        /// <summary>등록된 이름 목록 — sites=true면 URL 대상, false면 앱 경로 대상(설명 주입·유사 매칭 후보용). 미초기화면 빈 목록.</summary>
        public static List<string> Names(bool sites)
        {
            var list = new List<string>();
            lock (Lock)
            {
                Reload();
                foreach (var kv in _map)
                {
                    bool isSite = WebTools.NormalizeUrl(kv.Value) != null;
                    if (isSite == sites) list.Add(kv.Key);
                }
            }
            return list;
        }

        /// <summary>이름 → 대상(URL 또는 실행 경로). 미등록·미초기화면 null.</summary>
        public static string Lookup(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            lock (Lock)
            {
                Reload();
                return _map.TryGetValue(name.Trim(), out var v) ? v : null;
            }
        }

        /// <summary>파일이 바뀌었을 때만 표를 다시 읽는다 — 파일이 사라지면 빈 표, IO 오류면 이전 표 유지.</summary>
        // Lock 안에서만 부른다. 파일 저장 시각이 그대로면 아무 것도 안 한다(조회당 stat 1회).
        static void Reload()
        {
            if (_path == null) return;
            try
            {
                if (!File.Exists(_path))
                {
                    if (_map.Count > 0) { _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); _stamp = default; }
                    return;
                }
                var stamp = File.GetLastWriteTimeUtc(_path);
                if (stamp == _stamp) return;
                _map = Parse(File.ReadAllText(_path));
                _stamp = stamp;
            }
            catch (Exception) { }   // 일시적 IO(저장 중 등) — 마지막으로 읽은 표 유지
        }

        /// <summary>
        /// "이름 = 대상" 한 줄 형식 파서(순수 로직). #·//로 시작하면 주석, 빈 줄 무시,
        /// 같은 이름이 여러 번이면 마지막 것이 이긴다. '='가 없거나 이름/대상이 비면 그 줄만 건너뛴다.
        /// 대상 안의 '='는 보존한다(URL 쿼리 등) — 첫 '=' 기준으로만 나눈다.
        /// </summary>
        public static Dictionary<string, string> Parse(string text)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(text)) return map;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r').Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var name = line.Substring(0, eq).Trim();
                var target = line.Substring(eq + 1).Trim();
                if (name.Length == 0 || target.Length == 0) continue;
                map[name] = target;
            }
            return map;
        }

        /// <summary>
        /// register_alias 도구의 실행부 — 검증(이름 형식·대상 실존) 후 파일 끝에 한 줄 추가한다.
        /// 파서가 "마지막 것이 이긴다"라 같은 이름 재등록은 자연히 갱신이 된다.
        /// URL은 open_url과 같은 DNS 존재 확인, 앱 경로는 파일 실존 확인 — 모델이 지어낸
        /// 대상이 별칭 파일에 눌러앉는 것을 막는다(확인 패널은 디스패처의 alias_register 등급이 담당).
        /// </summary>
        public static async System.Threading.Tasks.Task<ToolOutcome> RegisterAsync(string name, string target)
        {
            if (string.IsNullOrWhiteSpace(name)) return ToolOutcome.Failure("missing name");
            name = name.Trim();
            if (name.IndexOfAny(new[] { '=', '\n', '\r' }) >= 0)
                return ToolOutcome.Failure("invalid_name", "이름에 =나 줄바꿈은 쓸 수 없어요");
            if (string.IsNullOrWhiteSpace(target)) return ToolOutcome.Failure("missing target");
            target = target.Trim();
            if (target.IndexOfAny(new[] { '\n', '\r' }) >= 0)
                return ToolOutcome.Failure("invalid_target", "대상에 줄바꿈은 쓸 수 없어요");

            string path;
            lock (Lock) path = _path;
            if (path == null) return ToolOutcome.Failure("not_ready", "자비스 데이터 폴더가 아직 준비되지 않았어요");

            var url = WebTools.NormalizeUrl(target);
            if (url != null)
            {
                // ConfigureAwait(false) — 파일 추가는 스레드 무관(잠금 보호), 블로킹 대기 호출자와 교착 방지
                if (!await WebTools.HostResolvesAsync(url).ConfigureAwait(false))
                    return ToolOutcome.Failure("host_not_found", "존재하지 않는 주소예요 — 정확한 주소를 확인해 주세요");
                target = url;
            }
            else
            {
                var probe = target.Trim('"');
                if (!File.Exists(probe) && !Directory.Exists(probe))
                    return ToolOutcome.Failure("target_not_found", "대상 파일을 찾을 수 없어요 — 실행 파일의 전체 경로로 알려 주세요");
            }

            try
            {
                EnsureTemplate();
                lock (Lock)
                {
                    var prefix = "";
                    try
                    {
                        var existing = File.Exists(path) ? File.ReadAllText(path) : "";
                        if (existing.Length > 0 && !existing.EndsWith("\n")) prefix = Environment.NewLine;
                    }
                    catch (Exception) { }
                    File.AppendAllText(path, prefix + name + " = " + target + Environment.NewLine,
                                       new System.Text.UTF8Encoding(false));
                    _stamp = default;   // 쓰기 직후 저장 시각 해상도와 무관하게 다음 조회에서 재로드
                }
            }
            catch (Exception e) { return ToolOutcome.Failure("io_error", e.Message); }
            return ToolOutcome.Success($"등록했어요: {name} = {target}");
        }

        /// <summary>편집용으로 파일 열기(자비스 탭 버튼) — 없으면 안내 주석이 든 템플릿을 먼저 만든다.</summary>
        public static ToolOutcome OpenForEdit()
        {
            string path;
            lock (Lock) path = _path;
            if (path == null) return ToolOutcome.Failure("not_ready", "자비스 데이터 폴더가 아직 준비되지 않았어요");
            try { EnsureTemplate(); }
            catch (Exception e) { return ToolOutcome.Failure("io_error", e.Message); }
            return ShellLaunch.OpenDocument(path, null, "사용자 별칭 파일을 열었어요");
        }

        /// <summary>파일이 없으면 안내 주석 템플릿을 만든다(있으면 아무 것도 안 함). IO 예외는 호출자가 처리.</summary>
        static void EnsureTemplate()
        {
            string path;
            lock (Lock) path = _path;
            if (path == null || File.Exists(path)) return;
            // BOM 포함 UTF-8 — 메모장이 한글 인코딩을 확실히 알아보게
            File.WriteAllText(path, Template, new System.Text.UTF8Encoding(true));
        }

        /// <summary>새 별칭 파일의 초기 내용 — 형식 설명과 주석 처리된 예시(테스트가 파서와 대조한다).</summary>
        internal const string Template =
            "# 자비스 사용자 별칭 — 한 줄에 하나, \"이름 = 대상\" 형식\n" +
            "# 대상이 http(s):// 주소면 사이트로, 실행 파일 경로면 앱으로 동작합니다.\n" +
            "# 여기 등록한 이름은 내장 별칭·시작 메뉴 검색보다 우선하고, 저장하면 바로 반영됩니다.\n" +
            "#\n" +
            "# 예시 (앞의 #을 지우면 활성화):\n" +
            "# 치지직생방 = https://chzzk.naver.com/lives\n" +
            "# 포토샵 = C:\\Program Files\\Adobe\\Adobe Photoshop 2025\\Photoshop.exe\n";
    }
}
