// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/FileIndex.Scan.cs
// FileIndex(partial)의 구축 조각 — 전체 재스캔(RescanNow)·제외 규칙·ReadDirectoryChangesW 감시(Win32DirectoryWatcher) 증분 반영·
// 툼스톤 삭제·캐시 파일(v2) 저장/로드. Start의 백그라운드 스레드와 감시 콜백 스레드에서 돈다.
// EN: Build half of FileIndex: full rescan with throttling, exclusion rules, incremental create/delete handling
//     from the Win32 directory watchers, tombstone removal, and the debounced v2 cache file (tmp + rename).
// ──────────────────────────────────────────────────────────────────────────────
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
    // FileIndex — 색인 구축·파일 열거·상주 감시·캐시 (FileIndex.cs 분할)
    public static partial class FileIndex
    {
        // ── id 테이블 조작(구축) ─────────────────────────────────────────────
        /// <summary>항목 하나를 라이브 테이블에 추가하고 id를 돌려준다(부모 자식 맵·루트 목록 갱신 포함). Lock 안에서 부른다.</summary>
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

        /// <summary>루트 아래 상대 경로의 어느 구간이라도 제외 이름이면 참 — 감시 이벤트에 스캔과 같은 제외 규칙을 적용한다.</summary>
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
        /// <summary>루트마다 Win32DirectoryWatcher를 붙인다. 한 루트가 실패해도 나머지는 감시하고, 그 루트는 재스캔으로만 갱신된다.</summary>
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

        /// <summary>항목과 그 서브트리를 툼스톤(_names[i]=null)으로 만들고 부모 자식 맵에서 뗀다. id는 재사용하지 않는다(저장 시 압축).</summary>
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

        /// <summary>감시 유실(onLost) 뒤 2초 지나 전체 재스캔을 최저 우선순위로 한 번만 예약한다. 이미 예약돼 있으면 무시.</summary>
        static void QueueRescan()
        {
            if (Interlocked.Exchange(ref _rescanQueued, 1) == 1) return;
            CancellationToken token;
            lock (Lock) token = _cts != null ? _cts.Token : new CancellationToken(true);
            Task.Run(() =>
            {
                var thread = Thread.CurrentThread;
                var priority = thread.Priority;
                try
                {
                    thread.Priority = ThreadPriority.Lowest;
                    Thread.Sleep(2000);
                    if (!token.IsCancellationRequested) RescanNow(token);
                }
                catch (Exception e) { _log?.Invoke("[FileIndex] 재스캔 실패: " + e.Message); }
                finally
                {
                    Interlocked.Exchange(ref _rescanQueued, 0);
                    RestorePriority(thread, priority);   // 풀 스레드는 재사용된다 — Lowest로 돌려주지 않는다(P25)
                }
            });
        }

        // ── 캐시 (v2: 부모 인덱스|종류|이름, 저장 시 툼스톤 압축 재번호) ──────
        /// <summary>저장용 테이블 복사본 — 잠금 안에서 배열만 복사하고, 직렬화·디스크 쓰기는 잠금 밖에서 한다.</summary>
        sealed class CacheSnapshot
        {
            /// <summary>캐시 파일 경로.</summary>
            public string Path;
            /// <summary>라이브 테이블의 복사(툼스톤 포함 — WriteCacheFile이 압축한다).</summary>
            public string[] Names; public int[] Parents; public bool[] Dirs;
        }

        /// <summary>현재 테이블의 CacheSnapshot. Lock 안에서 부른다.</summary>
        static CacheSnapshot SnapshotLocked() => new CacheSnapshot
        {
            Path = _cachePath,
            Names = _names.ToArray(), Parents = _parents.ToArray(), Dirs = _dirs.ToArray(),
        };

        /// <summary>스냅샷을 v2 형식("부모|D/F|이름" 줄)으로 쓴다. 툼스톤과 그 자손은 빼고 id를 다시 매기며, tmp에 쓴 뒤 교체해 반쯤 쓴 파일이 남지 않게 한다.</summary>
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

        /// <summary>캐시 파일을 읽어 테이블을 채우고 _ready를 켠다. 헤더 불일치·손상 줄이 있으면 통째로 버린다(재스캔이 대신 만든다).</summary>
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

        /// <summary>SaveDebounceMs 뒤 저장을 예약한다(이미 예약돼 있으면 시계를 다시 민다).</summary>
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

        /// <summary>디바운스 타이머 콜백 — 변경이 있을 때만 스냅샷을 떠서 쓴다.</summary>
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
