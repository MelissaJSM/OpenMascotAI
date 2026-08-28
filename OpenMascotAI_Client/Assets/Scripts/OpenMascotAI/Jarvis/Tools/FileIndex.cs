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
    /// 권한 필수라 채택하지 않고, 일반 권한 스캔 + ReadDirectoryChangesW 상주 감시).
    ///
    /// - 기동: 캐시 로드(즉시 검색 가능) → 지연 후 백그라운드 전체 재스캔 대조 → 감시 증분.
    /// - find_files·search_in_files가 색인 경로를 먼저 타고, 미준비·범위 밖은 실시간 열거 폴백.
    /// - 도구는 워커 스레드에서 돌므로 모든 접근은 잠금 보호. UnityEngine 무의존(로그는 델리게이트).
    ///
    /// 저장 구조(2026-08-28 2차 개편): 전체 경로 문자열 사전 대신 Everything식
    /// "부모 id + 이름" 테이블 — 경로의 공통 접두사를 중복 저장하지 않아 항목당 메모리가
    /// 약 1/3이고, 그 덕에 상한을 30만 → 100만으로 올린다(모든 드라이브 범위의 전제).
    /// 루트 항목은 부모 -1에 이름이 전체 경로. 삭제는 툼스톤(_names[i]=null) — id가
    /// 안정적이어야 부모 참조·자식 맵이 깨지지 않는다(저장 시 압축 재번호).
    /// </summary>
    public static class FileIndex
    {
        public const string CacheFileName = "FileIndex.cache";
        const string CacheHeader = "v2";   // v1(전체 경로 줄 목록)은 헤더 불일치로 버려지고 재스캔된다
        /// <summary>색인 항목 상한 — 압축 구조 기준 약 100MB. 넘으면 경고 로그 + 스캔 중단(검색은 계속 동작).</summary>
        public const int MaxEntries = 1_000_000;
        const int SaveDebounceMs = 30_000;
        /// <summary>기동 직후 캐릭터·에셋 로딩과 디스크를 다투지 않도록 첫 전체 스캔을 미룬다.</summary>
        const int InitialScanDelayMs = 10_000;
        /// <summary>스캔 스로틀 — 이만큼 폴더를 훑을 때마다 잠깐 쉰다(할당 폭주 GC 정지·IO 독점 완화).</summary>
        const int DirsPerBreath = 64;
        const int ScanBatchSleepMs = 10;

        static readonly object Lock = new object();

        // ── 압축 테이블 (모두 Lock 보호) ──
        static List<string> _names = new List<string>();
        static List<int> _parents = new List<int>();
        static List<bool> _dirs = new List<bool>();
        static Dictionary<int, Dictionary<string, int>> _children = new Dictionary<int, Dictionary<string, int>>();
        static List<int> _rootIds = new List<int>();
        static int _live;

        static readonly List<IDisposable> _watchers = new List<IDisposable>();
        static string _cachePath;
        static string[] _roots = Array.Empty<string>();
        static bool _ready, _capReached, _dirty;
        static Timer _saveTimer;
        static Action<string> _log;
        static int _rescanQueued;
        static CancellationTokenSource _cts;

        public static bool IsReady { get { lock (Lock) return _ready; } }
        public static int Count { get { lock (Lock) return _live; } }

        // ── 범위 ────────────────────────────────────────────────────────────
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

        /// <summary>기본 범위 = 내 폴더(프로필) 전체(2026-08-28 단순화) — AppData 등은 제외 규칙이 걸러준다.</summary>
        public static string[] ProfileRoots()
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return string.IsNullOrEmpty(home) ? Array.Empty<string>() : new[] { home };
        }

        /// <summary>모든 드라이브 범위(설정 fileIndexAllDrives) — 준비된 고정 드라이브 루트.
        /// 시스템 폴더(Windows·Program Files·ProgramData)는 제외 이름 규칙이 걸러준다.</summary>
        public static string[] DriveRoots()
        {
            try
            {
                return DriveInfo.GetDrives()
                    .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
                    .Select(d => d.RootDirectory.FullName)
                    .ToArray();
            }
            catch (Exception) { return Array.Empty<string>(); }
        }

        // ── 기동·중지 ───────────────────────────────────────────────────────
        /// <summary>
        /// 기동(JarvisHost.Bind) — 메인스레드에서는 설정만 잡고 즉시 돌아온다. 캐시 로드·감시자
        /// 생성·전체 스캔은 전부 최저 우선순위 백그라운드 스레드에서 한다(실측: 기동 멈춤).
        /// dataDir가 null이면 비활성(테스트 격리·폴백만 동작). watch=false는 테스트용.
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
                ResetTablesLocked();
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
                    for (int waited = 0; waited < InitialScanDelayMs && !token.IsCancellationRequested; waited += 250)
                        Thread.Sleep(250);
                    if (token.IsCancellationRequested) return;
                    RescanNow(token);
                }
                catch (Exception e) { _log?.Invoke("[FileIndex] 색인 준비 실패: " + e.Message); }
            });
        }

        static void ResetTablesLocked()
        {
            _names = new List<string>(); _parents = new List<int>(); _dirs = new List<bool>();
            _children = new Dictionary<int, Dictionary<string, int>>();
            _rootIds = new List<int>(); _live = 0;
        }

        /// <summary>
        /// 감시·진행 중 스캔 중지 — 호출 스레드(메인일 수 있음)에서는 취소 신호만 보내고 즉시
        /// 돌아온다(실측: 동기 저장·감시 해제가 설정 커밋을 응답없음으로 만들었다). 감시자 해제와
        /// 캐시 저장은 스냅숏 캡처 후 백그라운드 — 앱 종료 직전이면 저장이 못 끝날 수 있는데,
        /// 캐시는 최적화일 뿐이라 다음 기동 재스캔이 대가다.
        /// </summary>
        public static void Stop()
        {
            List<IDisposable> watchers;
            CacheSnapshot save = null;
            lock (Lock)
            {
                _cts?.Cancel(); _cts = null;
                if (_watchers.Count == 0 && !_dirty) { _saveTimer?.Dispose(); _saveTimer = null; return; }
                watchers = new List<IDisposable>(_watchers);
                _watchers.Clear();
                _saveTimer?.Dispose(); _saveTimer = null;
                if (_dirty && _cachePath != null) { save = SnapshotLocked(); _dirty = false; }
            }
            Task.Run(() =>
            {
                foreach (var w in watchers) { try { w.Dispose(); } catch (Exception) { } }
                if (save != null) WriteCacheFile(save);
            });
        }

        // ── 검색 ────────────────────────────────────────────────────────────
        /// <summary>
        /// 색인 검색 — 준비 전이거나 rootFilter가 색인 밖이면 null(호출자가 실시간 열거로 폴백).
        /// 패턴은 find_files와 동일(*·?, 와일드카드 없으면 부분 일치), '\'가 들면 전체 경로 매칭
        /// (경로 매칭은 항목마다 경로를 조립하므로 이름 매칭보다 느리다 — 드문 사용을 전제).
        /// 결과는 경로 정렬(결정적), 폴더는 "[dir] " 프리픽스.
        /// </summary>
        public static List<string> Search(string pattern, int max, string rootFilter = null)
        {
            if (string.IsNullOrWhiteSpace(pattern) || max <= 0) return null;
            bool fullPath = pattern.IndexOf('\\') >= 0;
            var matcher = BuildMatcher(pattern);
            var picked = new List<KeyValuePair<string, bool>>();
            lock (Lock)
            {
                if (!_ready) return null;
                int rootId = -1;
                if (rootFilter != null && (rootId = ResolveIdLocked(rootFilter)) < 0) return null;
                for (int i = 0; i < _names.Count; i++)
                {
                    var name = _names[i];
                    if (name == null) continue;      // 툼스톤
                    if (_parents[i] < 0) continue;   // 루트 자체 — 이름 칸에 전체 경로가 들어 있어 이름 매칭이 오탐한다
                    if (rootId >= 0 && !IsDescendantLocked(i, rootId)) continue;
                    if (!fullPath)
                    {
                        if (!matcher(name)) continue;
                        picked.Add(new KeyValuePair<string, bool>(BuildPathLocked(i), _dirs[i]));
                    }
                    else
                    {
                        var p = BuildPathLocked(i);
                        if (!matcher(p)) continue;
                        picked.Add(new KeyValuePair<string, bool>(p, _dirs[i]));
                    }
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
        /// 내용 검색(search_in_files)의 후보 파일 열거 — 이름 필터를 색인 안에서 적용하고
        /// 통과한 것만 경로를 조립해 최대 maxPaths개 돌려준다(경로 정렬 — 예산에 걸려도 훑는
        /// 순서가 결정적이게). 준비 전이거나 rootFilter가 색인 밖이면 null(호출자 폴백).
        /// </summary>
        public static List<string> CandidateFiles(string rootFilter, Func<string, bool> nameFilter, int maxPaths)
        {
            if (nameFilter == null || maxPaths <= 0) return null;
            var picked = new List<string>();
            lock (Lock)
            {
                if (!_ready) return null;
                int rootId = -1;
                if (rootFilter != null && (rootId = ResolveIdLocked(rootFilter)) < 0) return null;
                for (int i = 0; i < _names.Count; i++)
                {
                    var name = _names[i];
                    if (name == null || _dirs[i]) continue;   // 파일만
                    if (rootId >= 0 && !IsDescendantLocked(i, rootId)) continue;
                    if (!nameFilter(name)) continue;
                    picked.Add(BuildPathLocked(i));
                    if (picked.Count >= maxPaths) break;
                }
            }
            picked.Sort(StringComparer.OrdinalIgnoreCase);
            return picked;
        }

        /// <summary>패턴 → 매처(순수). '\' 포함이면 전체 경로, 아니면 이름을 넣어 부른다.</summary>
        public static Func<string, bool> BuildMatcher(string pattern)
        {
            bool fullPath = pattern.IndexOf('\\') >= 0;
            bool hasWild = pattern.IndexOf('*') >= 0 || pattern.IndexOf('?') >= 0;
            if (!hasWild)
            {
                var needle = pattern.Trim();
                return s => Target(s, fullPath).IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            var trimmed = pattern.Trim();
            // "*q*" 순수 부분 일치는 정규식 없이 (대량 항목 × 정규식 비용 절감)
            if (trimmed.Length > 2 && trimmed[0] == '*' && trimmed[trimmed.Length - 1] == '*'
                && trimmed.IndexOf('*', 1) == trimmed.Length - 1 && trimmed.IndexOf('?') < 0)
            {
                var mid = trimmed.Substring(1, trimmed.Length - 2);
                return s => Target(s, fullPath).IndexOf(mid, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            var rx = new Regex("^" + Regex.Escape(trimmed).Replace(@"\*", ".*").Replace(@"\?", ".") + "$",
                               RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return s => rx.IsMatch(Target(s, fullPath));
        }

        static string Target(string s, bool fullPath)
        {
            if (fullPath) return s;
            int cut = s.LastIndexOf('\\');
            return cut >= 0 ? s.Substring(cut + 1) : s;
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

        // ── id 테이블 조작 (전부 Lock 안) ───────────────────────────────────
        static int AddEntryLocked(int parent, string name, bool isDir)
        {
            int id = _names.Count;
            _names.Add(name); _parents.Add(parent); _dirs.Add(isDir);
            if (isDir) _children[id] = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (parent >= 0) _children[parent][name] = id;
            else _rootIds.Add(id);
            _live++;
            return id;
        }

        static string BuildPathLocked(int id)
        {
            // 루트 이름이 전체 경로 — 위로 걸어 올라가며 이름을 모아 합친다
            var segs = new List<string>(12);
            for (int i = id; i >= 0; i = _parents[i]) segs.Add(_names[i]);
            var path = segs[segs.Count - 1];
            for (int k = segs.Count - 2; k >= 0; k--) path = Path.Combine(path, segs[k]);
            return path;
        }

        static bool IsDescendantLocked(int id, int ancestor)
        {
            for (int i = id; i >= 0; i = _parents[i]) if (i == ancestor) return true;
            return false;
        }

        /// <summary>경로 → 항목 id(-1 = 색인에 없음). 루트 매칭 후 자식 맵으로 구간을 내려간다.</summary>
        static int ResolveIdLocked(string path)
        {
            int rootId = -1; string rootPath = null;
            foreach (var rid in _rootIds)
            {
                var rp = _names[rid];
                if (rp == null || !IsUnderRoot(path, rp)) continue;
                if (rootPath == null || rp.Length > rootPath.Length) { rootId = rid; rootPath = rp; }
            }
            if (rootId < 0) return -1;
            var p = path.TrimEnd('\\'); var r = rootPath.TrimEnd('\\');
            if (p.Length == r.Length) return rootId;
            int cur = rootId;
            foreach (var seg in p.Substring(r.Length + 1).Split('\\'))
            {
                if (seg.Length == 0) continue;
                if (!_children.TryGetValue(cur, out var kids) || !kids.TryGetValue(seg, out cur)) return -1;
            }
            return cur;
        }

        // ── 스캔·제외 규칙 ──────────────────────────────────────────────────
        // AppData: 감시 이벤트는 이름 규칙만 보므로 프로필·드라이브 감시의 Temp 폭주 차단.
        // venv·Temp·Logs·Build(s): 프로필 실측(2026-08-28)의 상한 초과 주범(순수 개발 캐시 ≈ 9만).
        // Windows·Program Files·ProgramData: 모든 드라이브 범위용 시스템 폴더.
        // 같은 이름의 일반 폴더도 빠지는 비용은 감수하고 문서화한다(자비스 탭 안내 문구).
        static readonly HashSet<string> ExcludedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "node_modules", "__pycache__", "Library", "obj", "bin", "AppData",
            "venv", "Temp", "Logs", "Build", "Builds",
            "Windows", "Program Files", "Program Files (x86)", "ProgramData",
        };

        /// <summary>제외 폴더인가(순수) — '.' 시작(.git/.vs/.venv…)과 개발·시스템 노이즈 이름.</summary>
        public static bool IsExcludedDirName(string name)
            => !string.IsNullOrEmpty(name) && (name[0] == '.' || ExcludedNames.Contains(name));

        static bool PathHasExcludedSegment(string path, string underRoot)
        {
            var rel = path.Length > underRoot.Length ? path.Substring(underRoot.Length) : "";
            foreach (var seg in rel.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries))
                if (IsExcludedDirName(seg)) return true;
            return false;
        }

        /// <summary>전체 재스캔(동기) — 백그라운드 Task와 테스트가 함께 쓴다. 새 테이블을 만들어 통째 교체.
        /// 취소되면 반쯤 만든 결과를 버리고 기존 색인을 유지한다.</summary>
        public static void RescanNow(CancellationToken token = default)
        {
            string[] roots; lock (Lock) roots = _roots;
            var names = new List<string>(); var parents = new List<int>(); var dirs = new List<bool>();
            var children = new Dictionary<int, Dictionary<string, int>>(); var rootIds = new List<int>();
            int live = 0; bool cap = false;

            int Add(int parent, string name, bool isDir)
            {
                int id = names.Count;
                names.Add(name); parents.Add(parent); dirs.Add(isDir);
                if (isDir) children[id] = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                if (parent >= 0) children[parent][name] = id; else rootIds.Add(id);
                live++;
                return id;
            }

            int breath = 0;
            foreach (var root in roots)
            {
                if (cap || token.IsCancellationRequested) break;
                int rootId = Add(-1, root, true);
                var stack = new Stack<KeyValuePair<int, string>>();
                stack.Push(new KeyValuePair<int, string>(rootId, root));
                while (stack.Count > 0)
                {
                    if (token.IsCancellationRequested) return;
                    var (dirId, dirPath) = (stack.Peek().Key, stack.Peek().Value); stack.Pop();
                    IEnumerable<string> subs, files;
                    try { subs = Directory.EnumerateDirectories(dirPath); files = Directory.EnumerateFiles(dirPath); }
                    catch (Exception) { continue; }   // 접근 거부 등 — 그 가지만 포기
                    foreach (var d in subs)
                    {
                        var name = Path.GetFileName(d);
                        if (IsExcludedDirName(name)) continue;
                        try { if ((File.GetAttributes(d) & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue; }
                        catch (Exception) { continue; }
                        int id = Add(dirId, name, true);
                        if (live > MaxEntries) { cap = true; break; }
                        stack.Push(new KeyValuePair<int, string>(id, d));
                    }
                    if (cap) break;
                    foreach (var f in files)
                    {
                        Add(dirId, Path.GetFileName(f), false);
                        if (live > MaxEntries) { cap = true; break; }
                    }
                    if (cap) break;
                    // 스로틀 — 대량 스캔의 할당 폭주는 GC 정지로 메인스레드까지 멈추게 한다(실측).
                    if (++breath >= DirsPerBreath && token != default)
                    { breath = 0; Thread.Sleep(ScanBatchSleepMs); }
                }
            }
            if (token.IsCancellationRequested) return;
            lock (Lock)
            {
                _names = names; _parents = parents; _dirs = dirs;
                _children = children; _rootIds = rootIds; _live = live;
                _ready = true; _capReached = cap; _dirty = true;
            }
            ScheduleSave();
            _log?.Invoke($"[FileIndex] 색인 {live:N0}개 / 루트 {roots.Length}곳" + (cap ? " (상한 도달 — 일부 생략)" : ""));
        }

        // ── 상주 감시 (ReadDirectoryChangesW — Mono FSW의 정션 열거 문제 회피) ─
        static void StartWatchers(CancellationToken token)
        {
            string[] roots; lock (Lock) roots = _roots;
            foreach (var root in roots)
            {
                if (token.IsCancellationRequested) return;
                try
                {
                    string r = root;
                    var w = new Win32DirectoryWatcher(root,
                        onCreated: p => NotifyCreated(p, r),
                        onDeleted: NotifyDeleted,
                        onLost: QueueRescan);   // 버퍼 넘침·핸들 오류 — 이벤트 유실이므로 전체 대조
                    lock (Lock)
                    {
                        if (token.IsCancellationRequested) { w.Dispose(); return; }
                        _watchers.Add(w);
                    }
                }
                catch (Exception e) { _log?.Invoke($"[FileIndex] {root} 감시 실패(재스캔만으로 동작): {e.Message}"); }
            }
        }

        /// <summary>생성·이동 반영 — 중간 폴더가 색인에 없으면 만들어 내려가고, 폴더면 서브트리도 훑는다.</summary>
        public static void NotifyCreated(string path, string underRoot)
        {
            try
            {
                if (PathHasExcludedSegment(path, underRoot)) return;
                bool isDir = Directory.Exists(path);
                if (!isDir && !File.Exists(path)) return;   // 이미 사라짐(임시 파일 등)
                int id;
                lock (Lock)
                {
                    if (!_ready || _live > MaxEntries) { _capReached |= _live > MaxEntries; return; }
                    var parentPath = Path.GetDirectoryName(path);
                    if (parentPath == null) return;
                    int pid = EnsureDirChainLocked(parentPath);
                    if (pid < 0) return;   // 색인 루트 밖
                    var name = Path.GetFileName(path);
                    if (_children[pid].TryGetValue(name, out id)) { _dirty = true; }
                    else { id = AddEntryLocked(pid, name, isDir); _dirty = true; }
                }
                if (isDir) ScanSubtreeInto(path, id);
                ScheduleSave();
            }
            catch (Exception) { }
        }

        /// <summary>중간 폴더 체인 확보 — 경로 → id, 없으면 루트부터 만들며 내려간다(-1 = 루트 밖).</summary>
        static int EnsureDirChainLocked(string dirPath)
        {
            int found = ResolveIdLocked(dirPath);
            if (found >= 0) return found;
            var parent = Path.GetDirectoryName(dirPath);
            if (parent == null) return -1;
            int pid = EnsureDirChainLocked(parent);
            if (pid < 0) return -1;
            return AddEntryLocked(pid, Path.GetFileName(dirPath), true);
        }

        /// <summary>폴더째 이동 대응 — 이벤트는 폴더 하나만 오므로 안쪽을 훑어 채운다(항목별 짧은 잠금).</summary>
        static void ScanSubtreeInto(string dirPath, int dirId)
        {
            var stack = new Stack<KeyValuePair<int, string>>();
            stack.Push(new KeyValuePair<int, string>(dirId, dirPath));
            while (stack.Count > 0)
            {
                var top = stack.Pop();
                IEnumerable<string> subs, files;
                try { subs = Directory.EnumerateDirectories(top.Value); files = Directory.EnumerateFiles(top.Value); }
                catch (Exception) { continue; }
                foreach (var d in subs)
                {
                    var name = Path.GetFileName(d);
                    if (IsExcludedDirName(name)) continue;
                    int id;
                    lock (Lock)
                    {
                        if (_live > MaxEntries) { _capReached = true; return; }
                        if (!_children.TryGetValue(top.Key, out var kids)) return;   // 그 사이 삭제됨
                        if (!kids.TryGetValue(name, out id)) { id = AddEntryLocked(top.Key, name, true); _dirty = true; }
                    }
                    stack.Push(new KeyValuePair<int, string>(id, d));
                }
                foreach (var f in files)
                {
                    var name = Path.GetFileName(f);
                    lock (Lock)
                    {
                        if (_live > MaxEntries) { _capReached = true; return; }
                        if (!_children.TryGetValue(top.Key, out var kids)) return;
                        if (!kids.ContainsKey(name)) { AddEntryLocked(top.Key, name, false); _dirty = true; }
                    }
                }
            }
        }

        /// <summary>삭제 반영 — 폴더면 서브트리를 툼스톤으로 일괄 제거.</summary>
        public static void NotifyDeleted(string path)
        {
            lock (Lock)
            {
                int id = ResolveIdLocked(path);
                if (id < 0) return;
                TombstoneLocked(id);
                _dirty = true;
            }
            ScheduleSave();
        }

        static void TombstoneLocked(int id)
        {
            var name = _names[id];
            if (name == null) return;
            if (_children.TryGetValue(id, out var kids))
            {
                foreach (var childId in kids.Values.ToList()) TombstoneLocked(childId);
                _children.Remove(id);
            }
            int parent = _parents[id];
            if (parent >= 0 && _children.TryGetValue(parent, out var pk)) pk.Remove(name);
            else if (parent < 0) _rootIds.Remove(id);
            _names[id] = null;
            _live--;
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

        // ── 캐시 (v2: 부모 인덱스|종류|이름, 저장 시 툼스톤 압축 재번호) ──────
        sealed class CacheSnapshot
        {
            public string Path;
            public string[] Names; public int[] Parents; public bool[] Dirs;
        }

        static CacheSnapshot SnapshotLocked() => new CacheSnapshot
        {
            Path = _cachePath,
            Names = _names.ToArray(), Parents = _parents.ToArray(), Dirs = _dirs.ToArray(),
        };

        static void WriteCacheFile(CacheSnapshot s)
        {
            try
            {
                var sb = new StringBuilder(CacheHeader).Append('\n');
                var remap = new int[s.Names.Length];
                int next = 0;
                for (int i = 0; i < s.Names.Length; i++)
                {
                    if (s.Names[i] == null) { remap[i] = -2; continue; }   // 툼스톤
                    int parent = s.Parents[i];
                    int rp = parent < 0 ? -1 : remap[parent];
                    if (parent >= 0 && rp < 0) { remap[i] = -2; continue; }   // 부모가 툼스톤이면 함께 버림
                    remap[i] = next++;
                    sb.Append(rp).Append('|').Append(s.Dirs[i] ? 'D' : 'F').Append('|').Append(s.Names[i]).Append('\n');
                }
                var tmp = s.Path + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(s.Path)) File.Delete(s.Path);
                File.Move(tmp, s.Path);
            }
            catch (Exception e) { _log?.Invoke("[FileIndex] 캐시 저장 실패: " + e.Message); }
        }

        static void TryLoadCache()
        {
            try
            {
                string path; lock (Lock) path = _cachePath;
                if (path == null || !File.Exists(path)) return;
                var lines = File.ReadAllLines(path);
                if (lines.Length == 0 || lines[0] != CacheHeader) return;   // v1 등 — 버리고 재스캔
                var names = new List<string>(lines.Length); var parents = new List<int>(lines.Length);
                var dirs = new List<bool>(lines.Length);
                var children = new Dictionary<int, Dictionary<string, int>>(); var rootIds = new List<int>();
                for (int i = 1; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (line.Length == 0) continue;
                    int b1 = line.IndexOf('|'); if (b1 <= 0) return;
                    int b2 = line.IndexOf('|', b1 + 1); if (b2 < 0 || b2 != b1 + 2) return;
                    if (!int.TryParse(line.Substring(0, b1), out int parent)) return;
                    char kind = line[b1 + 1];
                    var name = line.Substring(b2 + 1);
                    int id = names.Count;
                    if (parent >= id || parent < -1) return;   // 손상 — 부모는 항상 앞에 온다
                    bool isDir = kind == 'D';
                    names.Add(name); parents.Add(parent); dirs.Add(isDir);
                    if (isDir) children[id] = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    if (parent >= 0) { if (!children.TryGetValue(parent, out var kids)) return; kids[name] = id; }
                    else rootIds.Add(id);
                }
                if (names.Count == 0) return;
                lock (Lock)
                {
                    _names = names; _parents = parents; _dirs = dirs;
                    _children = children; _rootIds = rootIds; _live = names.Count;
                    _ready = true;
                }
                _log?.Invoke($"[FileIndex] 캐시 로드 {names.Count:N0}개 — 백그라운드 재스캔으로 대조");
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
            CacheSnapshot save;
            lock (Lock)
            {
                if (!_dirty || _cachePath == null) return;
                save = SnapshotLocked();   // 복사만 잠금 안 — 직렬화·쓰기는 밖에서
                _dirty = false;
            }
            WriteCacheFile(save);
        }

        /// <summary>테스트용 — 디바운스를 기다리지 않고 지금 저장한다.</summary>
        public static void SaveCacheNowForTest() => SaveIfDirty();
    }
}
