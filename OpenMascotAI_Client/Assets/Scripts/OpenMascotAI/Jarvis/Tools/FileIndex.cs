using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 파일 이름 색인 — Everything의 "미리 색인해 두고 즉시 검색" 원리의 자체 구현
    /// (2026-08-28 사용자 결정: 외부 프로그램 연동이 아니라 원리 구현. MFT 직독은 관리자
    /// 권한 필수라 채택하지 않고, 일반 권한으로 주요 사용자 폴더를 색인 + 상주 감시한다).
    ///
    /// - 기동: 캐시 로드(즉시 검색 가능) → 백그라운드 전체 재스캔으로 대조 → FileSystemWatcher 증분.
    /// - find_files가 색인 즉답 경로로 쓰고, 미준비·색인 밖 루트는 기존 실시간 열거로 폴백한다.
    /// - 도구는 워커 스레드에서 돌므로 모든 접근은 잠금 보호. UnityEngine 무의존(로그는 델리게이트).
    /// </summary>
    public static class FileIndex
    {
        public const string CacheFileName = "FileIndex.cache";
        const string CacheHeader = "v1";
        /// <summary>색인 항목 상한 — 문서 폴더 아래 대형 리포 등으로 폭발하면 여기서 멈춘다(검색은 계속 동작).</summary>
        public const int MaxEntries = 300_000;
        const int SaveDebounceMs = 30_000;

        static readonly object Lock = new object();
        // 키 = 전체 경로, 값 = 폴더 여부.
        static Dictionary<string, bool> _entries = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        static readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        static string _cachePath;
        static string[] _roots = Array.Empty<string>();
        static bool _ready, _capReached, _dirty;
        static Timer _saveTimer;
        static Action<string> _log;
        static int _rescanQueued;

        public static bool IsReady { get { lock (Lock) return _ready; } }
        public static int Count { get { lock (Lock) return _entries.Count; } }

        /// <summary>기본 색인 루트 — 주요 사용자 폴더 6종(스펙 ①). 존재하는 것만.</summary>
        public static string[] DefaultRoots()
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                string.IsNullOrEmpty(home) ? null : Path.Combine(home, "Downloads"),
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            };
            return roots.Where(p => !string.IsNullOrEmpty(p))
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>프로필 전체 범위(설정 fileIndexFullProfile) — AppData 등은 숨김 속성 제외 규칙이 걸러준다.</summary>
        public static string[] ProfileRoots()
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return string.IsNullOrEmpty(home) ? Array.Empty<string>() : new[] { home };
        }

        /// <summary>기동 직후 캐릭터·에셋 로딩과 디스크를 다투지 않도록 첫 전체 스캔을 미룬다.</summary>
        const int InitialScanDelayMs = 10_000;
        /// <summary>스캔 스로틀 — 이만큼 항목을 훑을 때마다 잠깐 쉰다(할당 폭주로 인한 GC 정지·IO 독점 완화).</summary>
        const int ScanBatch = 2048;
        const int ScanBatchSleepMs = 10;

        static CancellationTokenSource _cts;

        /// <summary>
        /// 기동(JarvisHost.Bind) — 메인스레드에서는 설정만 잡고 즉시 돌아온다. 캐시 로드·감시자
        /// 생성·전체 스캔은 전부 최저 우선순위 백그라운드 스레드에서 한다(실측 2026-08-28:
        /// 캐시 파싱·스캔의 할당 폭주가 기동 직후 화면 멈춤처럼 보였다). dataDir가 null이면
        /// 비활성(테스트 격리·폴백만 동작). watch=false는 테스트용.
        /// </summary>
        public static void Start(string dataDir, string[] roots = null, Action<string> log = null, bool watch = true)
        {
            Stop();
            CancellationToken token;
            lock (Lock)
            {
                _log = log;
                _cachePath = string.IsNullOrEmpty(dataDir) ? null : Path.Combine(dataDir, CacheFileName);
                _roots = (roots ?? DefaultRoots()).Where(Directory.Exists).ToArray();
                _entries = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                _ready = false; _capReached = false; _dirty = false;
                if (_cachePath == null || _roots.Length == 0) return;
                _cts = new CancellationTokenSource();
                token = _cts.Token;
            }
            Task.Run(() =>
            {
                try
                {
                    Thread.CurrentThread.Priority = ThreadPriority.Lowest;
                    TryLoadCache();                              // 있으면 이 시점부터 검색 즉답
                    if (token.IsCancellationRequested) return;
                    if (watch) StartWatchers(token);
                    // 첫 전체 스캔은 기동 러시가 끝난 뒤 — 그 전에는 캐시(또는 폴백)가 답한다.
                    for (int waited = 0; waited < InitialScanDelayMs && !token.IsCancellationRequested; waited += 250)
                        Thread.Sleep(250);
                    if (token.IsCancellationRequested) return;
                    RescanNow(token);
                }
                catch (Exception e) { _log?.Invoke("[FileIndex] 색인 준비 실패: " + e.Message); }
            });
        }

        /// <summary>
        /// 감시·진행 중 스캔 중지 — JarvisHost.OnDestroy·재기동(Start 서두)에서, 메인스레드에서 불린다.
        /// 호출 스레드에서는 취소 신호만 보내고 즉시 돌아온다(실측 2026-08-28: 설정 확인 커밋 때
        /// 여기서 감시자 해제 + 수십만 항목 동기 직렬화가 메인스레드를 잡아 응답없음). 감시자
        /// 해제(런타임에 따라 이벤트 스레드 합류를 기다릴 수 있다)와 캐시 저장은 백그라운드로 —
        /// 앱 종료 직전이면 저장이 못 끝날 수 있는데, 캐시는 최적화일 뿐이라 다음 기동 재스캔이 대가다.
        /// </summary>
        public static void Stop()
        {
            List<FileSystemWatcher> watchers;
            string savePath = null; Dictionary<string, bool> saveEntries = null;
            lock (Lock)
            {
                _cts?.Cancel(); _cts = null;
                if (_watchers.Count == 0 && !_dirty) { _saveTimer?.Dispose(); _saveTimer = null; return; }
                watchers = new List<FileSystemWatcher>(_watchers);
                _watchers.Clear();
                _saveTimer?.Dispose(); _saveTimer = null;
                if (_dirty && _cachePath != null)
                {
                    // 저장 대상을 여기서 캡처 — 곧이어 Start가 상태를 리셋해도 스냅숏은 살아남는다.
                    savePath = _cachePath; saveEntries = _entries; _dirty = false;
                }
            }
            Task.Run(() =>
            {
                foreach (var w in watchers) { try { w.EnableRaisingEvents = false; w.Dispose(); } catch (Exception) { } }
                if (savePath != null) SaveSnapshot(savePath, saveEntries);
            });
        }

        // ── 검색 ────────────────────────────────────────────────────────────
        /// <summary>
        /// 색인 검색 — 준비 전이거나 rootFilter가 색인 밖이면 null(호출자가 실시간 열거로 폴백).
        /// 패턴은 find_files와 동일(*·?, 와일드카드 없으면 부분 일치), '\'가 들면 전체 경로 매칭.
        /// 결과는 경로 정렬(결정적), 폴더는 "[dir] " 프리픽스.
        /// </summary>
        public static List<string> Search(string pattern, int max, string rootFilter = null)
        {
            if (string.IsNullOrWhiteSpace(pattern) || max <= 0) return null;
            var matcher = BuildMatcher(pattern);
            var picked = new List<KeyValuePair<string, bool>>();
            lock (Lock)
            {
                if (!_ready) return null;
                if (rootFilter != null && !_roots.Any(r => IsUnderRoot(rootFilter, r))) return null;
                foreach (var kv in _entries)
                {
                    if (rootFilter != null && !IsUnderRoot(kv.Key, rootFilter)) continue;
                    if (!matcher(kv.Key)) continue;
                    picked.Add(kv);
                    if (picked.Count >= 5000) break;   // 정렬 비용 상한 — 이 위는 어차피 max로 잘린다
                }
            }
            picked.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            var outLines = new List<string>(Math.Min(max, picked.Count));
            foreach (var kv in picked)
            {
                outLines.Add(kv.Value ? "[dir] " + kv.Key : kv.Key);
                if (outLines.Count >= max) break;
            }
            return outLines;
        }

        /// <summary>
        /// 내용 검색(search_in_files)의 후보 파일 열거 — 폴더 워크 없이 색인된 "파일"만 스냅숏으로
        /// 돌려준다(경로 정렬 — 예산에 걸려도 훑는 순서가 결정적이게). 이름 필터·내용 읽기는
        /// 호출자 몫. 준비 전이거나 rootFilter가 색인 밖이면 null(호출자가 기존 워크로 폴백).
        /// </summary>
        public static List<string> CandidateFiles(string rootFilter = null)
        {
            List<string> list;
            lock (Lock)
            {
                if (!_ready) return null;
                if (rootFilter != null && !_roots.Any(r => IsUnderRoot(rootFilter, r))) return null;
                list = new List<string>(_entries.Count);
                foreach (var kv in _entries)
                {
                    if (kv.Value) continue;   // 폴더 제외 — 내용 검색은 파일만
                    if (rootFilter != null && !IsUnderRoot(kv.Key, rootFilter)) continue;
                    list.Add(kv.Key);
                }
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        /// <summary>패턴 → 매처(순수). '\' 포함이면 전체 경로, 아니면 이름만 본다.</summary>
        public static Func<string, bool> BuildMatcher(string pattern)
        {
            bool fullPath = pattern.IndexOf('\\') >= 0;
            bool hasWild = pattern.IndexOf('*') >= 0 || pattern.IndexOf('?') >= 0;
            if (!hasWild)
            {
                // find_files가 *q*로 감싸기 전의 원문도 받을 수 있게 — 부분 일치.
                var needle = pattern.Trim();
                return path => Target(path, fullPath).IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            // "*q*" 순수 부분 일치는 정규식 없이 (30만 항목 × 정규식 비용 절감)
            var trimmed = pattern.Trim();
            if (trimmed.Length > 2 && trimmed[0] == '*' && trimmed[trimmed.Length - 1] == '*'
                && trimmed.IndexOf('*', 1) == trimmed.Length - 1 && trimmed.IndexOf('?') < 0)
            {
                var mid = trimmed.Substring(1, trimmed.Length - 2);
                return path => Target(path, fullPath).IndexOf(mid, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            var rx = new Regex("^" + Regex.Escape(trimmed).Replace(@"\*", ".*").Replace(@"\?", ".") + "$",
                               RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return path => rx.IsMatch(Target(path, fullPath));
        }

        static string Target(string path, bool fullPath)
        {
            if (fullPath) return path;
            int cut = path.LastIndexOf('\\');
            return cut >= 0 ? path.Substring(cut + 1) : path;
        }

        /// <summary>path가 root 자신 또는 그 하위인가 — "C:\A\DocsEvil"이 "C:\A\Docs"에 걸리지 않게 경계까지 본다(순수).</summary>
        public static bool IsUnderRoot(string path, string root)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root)) return false;
            var p = path.TrimEnd('\\'); var r = root.TrimEnd('\\');
            if (p.Length == r.Length) return string.Equals(p, r, StringComparison.OrdinalIgnoreCase);
            return p.Length > r.Length && p[r.Length] == '\\'
                   && p.StartsWith(r, StringComparison.OrdinalIgnoreCase);
        }

        // ── 스캔·제외 규칙 ──────────────────────────────────────────────────
        // AppData: 스캔은 숨김 속성으로 걸러지지만 감시 이벤트(NotifyCreated)는 이름 규칙만 보므로,
        // 프로필 전체 감시에서 Temp·브라우저 캐시 폭주가 색인으로 새지 않게 이름으로도 못 박는다.
        static readonly HashSet<string> ExcludedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "node_modules", "__pycache__", "Library", "obj", "bin", "AppData" };

        /// <summary>제외 폴더인가(순수) — '.' 시작(.git/.vs/.venv…)과 개발 노이즈 이름. 스펙의 색인 폭발 방지.</summary>
        public static bool IsExcludedDirName(string name)
            => !string.IsNullOrEmpty(name) && (name[0] == '.' || ExcludedNames.Contains(name));

        static bool PathHasExcludedSegment(string path, string underRoot)
        {
            // 루트 자신의 이름은 판정하지 않는다(사용자가 지정한 루트는 존중).
            var rel = path.Length > underRoot.Length ? path.Substring(underRoot.Length) : "";
            foreach (var seg in rel.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries))
                if (IsExcludedDirName(seg)) return true;
            return false;
        }

        /// <summary>전체 재스캔(동기) — 백그라운드 Task와 테스트가 함께 쓴다. 결과로 통째 교체.
        /// 취소되면 반쯤 만든 결과를 버리고 기존 색인을 유지한다.</summary>
        public static void RescanNow(CancellationToken token = default)
        {
            string[] roots; lock (Lock) roots = _roots;
            var fresh = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            bool cap = false;
            foreach (var root in roots)
                if (!ScanInto(fresh, root, token)) { cap = true; break; }
            if (token.IsCancellationRequested) return;
            lock (Lock) { _entries = fresh; _ready = true; _capReached = cap; _dirty = true; }
            ScheduleSave();
            _log?.Invoke($"[FileIndex] 색인 {fresh.Count:N0}개 / 루트 {roots.Length}곳" + (cap ? " (상한 도달 — 일부 생략)" : ""));
        }

        static bool ScanInto(Dictionary<string, bool> into, string root, CancellationToken token = default)
        {
            var stack = new Stack<string>();
            stack.Push(root);
            int sinceBreath = 0;
            while (stack.Count > 0)
            {
                if (token.IsCancellationRequested) return true;   // 취소 — 호출자가 결과를 버린다
                var dir = stack.Pop();
                IEnumerable<string> subs, files;
                try { subs = Directory.EnumerateDirectories(dir); files = Directory.EnumerateFiles(dir); }
                catch (Exception) { continue; }   // 접근 거부 등 — 그 가지만 포기
                foreach (var d in subs)
                {
                    var name = Path.GetFileName(d);
                    if (IsExcludedDirName(name)) continue;
                    try { if ((File.GetAttributes(d) & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue; }
                    catch (Exception) { continue; }
                    into[d] = true;
                    if (into.Count > MaxEntries) return false;
                    stack.Push(d);
                }
                foreach (var f in files)
                {
                    into[f] = false;
                    if (into.Count > MaxEntries) return false;
                }
                // 스로틀 — 대량 스캔의 문자열 할당 폭주는 GC 정지로 메인스레드까지 멈추게 한다
                // (실측 2026-08-28: 기동 직후 화면 멈춤). 배치마다 잠깐 쉬어 할당·IO를 시간에 편다.
                sinceBreath += 1;
                if (sinceBreath >= ScanBatch / 32)   // 디렉터리 단위 호흡(대략 배치당 수천 항목)
                {
                    sinceBreath = 0;
                    if (token != default) Thread.Sleep(ScanBatchSleepMs);
                }
            }
            return true;
        }

        // ── 상주 감시 ───────────────────────────────────────────────────────
        static void StartWatchers(CancellationToken token)
        {
            string[] roots; lock (Lock) roots = _roots;
            foreach (var root in roots)
            {
                if (token.IsCancellationRequested) return;
                try
                {
                    var w = new FileSystemWatcher(root)
                    {
                        IncludeSubdirectories = true,
                        InternalBufferSize = 64 * 1024,
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
                    };
                    string r = root;
                    w.Created += (_, e) => NotifyCreated(e.FullPath, r);
                    w.Deleted += (_, e) => NotifyDeleted(e.FullPath);
                    w.Renamed += (_, e) => { NotifyDeleted(e.OldFullPath); NotifyCreated(e.FullPath, r); };
                    w.Error += (_, __) => QueueRescan();   // 버퍼 넘침 — 이벤트 유실이므로 전체 대조
                    w.EnableRaisingEvents = true;
                    lock (Lock)
                    {
                        if (token.IsCancellationRequested) { w.EnableRaisingEvents = false; w.Dispose(); return; }
                        _watchers.Add(w);
                    }
                }
                catch (Exception e) { _log?.Invoke($"[FileIndex] {root} 감시 실패(재스캔만으로 동작): {e.Message}"); }
            }
        }

        /// <summary>생성·이동 반영 — 폴더면 그 서브트리도 훑는다(폴더째 이동 시 이벤트는 루트 하나만 온다).</summary>
        public static void NotifyCreated(string path, string underRoot)
        {
            try
            {
                if (PathHasExcludedSegment(path, underRoot)) return;
                bool isDir = Directory.Exists(path);
                if (!isDir && !File.Exists(path)) return;   // 이미 사라짐(임시 파일 등)
                lock (Lock)
                {
                    if (_entries.Count > MaxEntries) { _capReached = true; return; }
                    _entries[path] = isDir; _dirty = true;
                }
                if (isDir)
                {
                    var sub = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                    ScanInto(sub, path);
                    lock (Lock) { foreach (var kv in sub) _entries[kv.Key] = kv.Value; _dirty = true; }
                }
                ScheduleSave();
            }
            catch (Exception) { }
        }

        /// <summary>삭제 반영 — 폴더 삭제는 프리픽스 일괄 제거.</summary>
        public static void NotifyDeleted(string path)
        {
            lock (Lock)
            {
                if (!_entries.Remove(path))
                {
                    // 이미 없던 경로면 하위만 정리 시도(폴더 삭제 이벤트가 자식보다 먼저/만 올 수 있다)
                }
                var doomed = _entries.Keys.Where(k => IsUnderRoot(k, path)).ToList();
                foreach (var k in doomed) _entries.Remove(k);
                _dirty = true;
            }
            ScheduleSave();
        }

        static void QueueRescan()
        {
            if (Interlocked.Exchange(ref _rescanQueued, 1) == 1) return;
            CancellationToken token;
            lock (Lock) token = _cts != null ? _cts.Token : new CancellationToken(true);
            Task.Run(() =>
            {
                try
                {
                    Thread.CurrentThread.Priority = ThreadPriority.Lowest;
                    Thread.Sleep(2000);
                    if (!token.IsCancellationRequested) RescanNow(token);
                }
                catch (Exception e) { _log?.Invoke("[FileIndex] 재스캔 실패: " + e.Message); }
                finally { Interlocked.Exchange(ref _rescanQueued, 0); }
            });
        }

        // ── 캐시 ────────────────────────────────────────────────────────────
        /// <summary>캐시 본문 직렬화(순수) — 1행 버전 헤더, 폴더는 "D|" 프리픽스.</summary>
        public static string WriteCacheText(IEnumerable<KeyValuePair<string, bool>> entries)
        {
            var sb = new StringBuilder(CacheHeader).Append('\n');
            foreach (var kv in entries)
                sb.Append(kv.Value ? "D|" : "").Append(kv.Key).Append('\n');
            return sb.ToString();
        }

        /// <summary>캐시 본문 파싱(순수) — 헤더 불일치·빈 본문은 null(버리고 재스캔).</summary>
        public static Dictionary<string, bool> ParseCacheText(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var lines = text.Split('\n');
            if (lines.Length == 0 || lines[0].TrimEnd('\r') != CacheHeader) return null;
            var map = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < lines.Length; i++)
            {
                var line = lines[i].TrimEnd('\r');
                if (line.Length == 0) continue;
                if (line.StartsWith("D|", StringComparison.Ordinal)) map[line.Substring(2)] = true;
                else map[line] = false;
            }
            return map;
        }

        static void TryLoadCache()
        {
            try
            {
                if (_cachePath == null || !File.Exists(_cachePath)) return;
                var map = ParseCacheText(File.ReadAllText(_cachePath));
                if (map == null || map.Count == 0) return;
                lock (Lock) { _entries = map; _ready = true; }
                _log?.Invoke($"[FileIndex] 캐시 로드 {map.Count:N0}개 — 백그라운드 재스캔으로 대조");
            }
            catch (Exception e) { _log?.Invoke("[FileIndex] 캐시 로드 실패(재스캔으로 재구축): " + e.Message); }
        }

        static void ScheduleSave()
        {
            lock (Lock)
            {
                if (_cachePath == null) return;
                if (_saveTimer == null)
                    _saveTimer = new Timer(_ => SaveIfDirty(), null, SaveDebounceMs, Timeout.Infinite);
                else
                    _saveTimer.Change(SaveDebounceMs, Timeout.Infinite);
            }
        }

        static void SaveIfDirty()
        {
            string path; Dictionary<string, bool> entries;
            lock (Lock)
            {
                if (!_dirty || _cachePath == null) return;
                path = _cachePath;
                entries = _entries;   // 직렬화는 잠금 밖에서 — 수십만 항목을 잠금 안에서 만들면 감시 스레드가 줄선다
                _dirty = false;
            }
            SaveSnapshot(path, entries);
        }

        /// <summary>스냅숏 저장(호출 스레드에서 직렬화·쓰기 — 백그라운드 전용). entries는 캡처 후
        /// 드물게 이벤트가 겹쳐 쓸 수 있지만 캐시는 최적화라 근사치로 충분하다.</summary>
        static void SaveSnapshot(string path, Dictionary<string, bool> entries)
        {
            try
            {
                KeyValuePair<string, bool>[] snap;
                lock (Lock) snap = System.Linq.Enumerable.ToArray(entries);
                var text = WriteCacheText(snap);
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e) { _log?.Invoke("[FileIndex] 캐시 저장 실패: " + e.Message); }
        }
    }
}
