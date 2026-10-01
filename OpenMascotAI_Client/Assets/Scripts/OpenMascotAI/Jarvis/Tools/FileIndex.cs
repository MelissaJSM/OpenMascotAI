// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/FileIndex.cs
// FileIndex(partial)의 본체 조각 — 압축 테이블 상태·색인 범위(DefaultRoots/ProfileRoots/DriveRoots)·기동(Start)·중지(Stop).
// JarvisHost.Bind가 설정(fileIndexAllDrives·fileIndexWatch)에 따라 Start를 부르고, find_files(FileTools)·search_in_files(FileGrep)가 검색한다.
// 검색·조회 조각은 FileIndex.Query.cs, 스캔·감시·캐시 조각은 FileIndex.Scan.cs.
// EN: State, root selection and start/stop of the in-process file-name index (Everything-style "parent id + name"
//     table, ReadDirectoryChangesW watchers). Started by JarvisHost.Bind; queried by find_files and search_in_files.
//     All table access is under Lock because tools run on worker threads; Start/Stop return immediately on the caller.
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
    public static partial class FileIndex
    {
        /// <summary>데이터 폴더에 두는 캐시 파일 이름(JarvisHost가 dataDir을 준다).</summary>
        public const string CacheFileName = "FileIndex.cache";
        const string CacheHeader = "v2";   // v1(전체 경로 줄 목록)은 헤더 불일치로 버려지고 재스캔된다
        /// <summary>색인 항목 상한 — 압축 구조 기준 약 100MB. 넘으면 경고 로그 + 스캔 중단(검색은 계속 동작).</summary>
        public const int MaxEntries = 1_000_000;
        /// <summary>변경 뒤 캐시 저장까지의 디바운스(ms) — 감시 이벤트가 몰려도 디스크 쓰기는 30초에 한 번.</summary>
        const int SaveDebounceMs = 30_000;
        /// <summary>기동 직후 캐릭터·에셋 로딩과 디스크를 다투지 않도록 첫 전체 스캔을 미룬다.</summary>
        const int InitialScanDelayMs = 10_000;
        /// <summary>스캔 스로틀 — 이만큼 폴더를 훑을 때마다 잠깐 쉰다(할당 폭주 GC 정지·IO 독점 완화).</summary>
        const int DirsPerBreath = 64;
        /// <summary>DirsPerBreath마다 쉬는 시간(ms).</summary>
        const int ScanBatchSleepMs = 10;

        /// <summary>아래 모든 정적 상태의 잠금. 파일 열거·디스크 쓰기는 잠금 밖에서 하고 테이블 교체만 안에서 한다.</summary>
        static readonly object Lock = new object();

        // ── 압축 테이블 (모두 Lock 보호) ──
        // _names[i]가 null이면 툼스톤(삭제됨). _parents[i]<0이면 루트(이름 칸에 전체 경로). _children[dirId] = 이름→자식 id.
        static List<string> _names = new List<string>();
        static List<int> _parents = new List<int>();
        static List<bool> _dirs = new List<bool>();
        static Dictionary<int, Dictionary<string, int>> _children = new Dictionary<int, Dictionary<string, int>>();
        static List<int> _rootIds = new List<int>();
        /// <summary>툼스톤을 뺀 살아 있는 항목 수(Count가 돌려주는 값·상한 판정 기준).</summary>
        static int _live;

        static readonly List<IDisposable> _watchers = new List<IDisposable>();
        static string _cachePath;
        static string[] _roots = Array.Empty<string>();
        /// <summary>_ready: 검색 가능(캐시 로드 또는 첫 스캔 완료). _capReached: MaxEntries 초과로 일부 생략. _dirty: 캐시에 아직 안 쓴 변경 있음.</summary>
        static bool _ready, _capReached, _dirty;
        static Timer _saveTimer;
        static Action<string> _log;
        /// <summary>재스캔 예약 플래그(0/1, Interlocked) — 감시 유실이 연달아 와도 재스캔은 하나만.</summary>
        static int _rescanQueued;
        static CancellationTokenSource _cts;

        /// <summary>검색 가능한 상태인가 — 아니면 find_files·search_in_files가 실시간 열거로 폴백한다.</summary>
        public static bool IsReady { get { lock (Lock) return _ready; } }
        /// <summary>살아 있는 색인 항목 수(자비스 탭 표시용).</summary>
        public static int Count { get { lock (Lock) return _live; } }

        // ── 범위 ────────────────────────────────────────────────────────────
        /// <summary>
        /// 기본 색인 루트 — 주요 사용자 폴더 6종(스펙 ①). 존재하는 것만.
        /// 다운로드는 CSIDL이 없어 홈 아래 고정 이름을 썼는데, 위치를 옮긴 PC에서는 다른 곳을 가리켰다 — JarvisPaths의 알려진 폴더 조회
        /// (SHGetKnownFolderPath, 실패하면 홈 아래 고정 이름)를 쓴다(D31 잔여·K3 검토). 나머지는 BCL이 이미 옮긴 위치를 따른다.
        /// </summary>
        /// <param name="paths">다운로드 폴더 조회에 쓸 경로 해석기 — null이면 JarvisPaths.Default()(테스트는 가짜 조회를 넣는다).</param>
        public static string[] DefaultRoots(JarvisPaths paths = null)
        {
            var roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                DownloadsRoot(paths),
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            };
            return roots.Where(p => !string.IsNullOrEmpty(p))
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>다운로드 폴더 — 알려진 폴더 조회 결과가 절대 경로일 때만(홈을 몰라 상대 경로 "Downloads"가 되면 넣지 않는다, 종전 가드).</summary>
        static string DownloadsRoot(JarvisPaths paths)
        {
            try
            {
                var dir = (paths ?? JarvisPaths.Default()).KnownFolder("downloads");
                return !string.IsNullOrEmpty(dir) && Path.IsPathRooted(dir) ? dir : null;
            }
            catch (Exception) { return null; }   // 홈이 null이면 고정 이름 폴백(Path.Combine)이 던진다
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

        /// <summary>
        /// 색인 기동 판정 키(P25) — 자비스 모드(enabled)와 색인 사용(fileIndexOn)이 모두 켜져야 run=true이고, 그때만 범위·감시 설정을 싣는다.
        /// 하나라도 꺼져 있으면 범위·감시와 무관하게 같은 "정지" 키라서, 꺼진 동안 범위를 바꿔도 재기동(전체 재스캔)하지 않는다.
        /// 자비스가 꺼진 새 설치 기본값에서도 사용자 폴더 전체를 훑고 감시하던 문제(첫 실행 실측 279,097개)의 판정부 — JarvisHost.ApplyFileIndexSettings가 쓴다.
        /// </summary>
        public static (bool run, bool allDrives, bool watch) PlanFor(OpenMascotAI.Settings.JarvisSettings j)
            => j != null && j.enabled && j.fileIndexOn ? (true, j.fileIndexAllDrives, j.fileIndexWatch) : (false, false, false);

        /// <summary>
        /// 스레드풀 스레드의 우선순위를 되돌린다(실패는 무시). 색인 작업이 Lowest로 내린 풀 스레드는 다음 작업(Unity 작업·자비스 도구 등)에
        /// 재사용되므로 그대로 돌려주면 무관한 작업까지 느려진다(P25) — Lowest로 내린 곳은 finally에서 이걸 부른다.
        /// </summary>
        internal static void RestorePriority(Thread thread, ThreadPriority priority)
        {
            try { thread.Priority = priority; }
            catch (Exception) { }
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
                var thread = Thread.CurrentThread;
                var priority = thread.Priority;
                try
                {
                    thread.Priority = ThreadPriority.Lowest;
                    TryLoadCache();                              // 있으면 이 시점부터 검색 즉답
                    if (token.IsCancellationRequested) return;
                    if (watch) StartWatchers(token);
                    for (int waited = 0; waited < InitialScanDelayMs && !token.IsCancellationRequested; waited += 250)
                        Thread.Sleep(250);
                    if (token.IsCancellationRequested) return;
                    RescanNow(token);
                }
                catch (Exception e) { _log?.Invoke("[FileIndex] 색인 준비 실패: " + e.Message); }
                finally { RestorePriority(thread, priority); }   // 풀 스레드는 재사용된다 — Lowest로 돌려주지 않는다(P25)
            });
        }

        /// <summary>테이블을 빈 상태로 — Start가 이전 색인을 버릴 때. Lock 안에서 부른다.</summary>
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

    }
}
