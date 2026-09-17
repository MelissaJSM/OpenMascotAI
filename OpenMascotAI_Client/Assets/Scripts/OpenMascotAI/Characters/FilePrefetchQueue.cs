// ──────────────────────────────────────────────────────────────────────────────
// Characters/FilePrefetchQueue.cs
// 파일 바이트를 워커(Task.Run)에서 미리 읽어 두는 슬라이딩 윈도 큐 — 동시 발주 Window(3)개로 힙 피크를 묶는다.
// CharacterLoader.Assets(BeginPrefetch/IsPrefetchReady/TryTakePrefetched)가 moc3·텍스처 PNG에 쓴다. 읽기 함수 주입으로 EditMode 테스트.
// EN: Sliding-window prefetch queue that reads file bytes on worker tasks with at most Window(3) in flight,
//     bounding the managed-heap peak. Wrapped by CharacterLoader.Assets for moc3/texture reads; the read
//     function is injected so tests run without files.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 파일 읽기 프리패치 큐 — 경로 목록을 순서대로 워커(Task.Run)에서 읽되 동시 발주를 <see cref="Window"/>개로 제한한다(슬라이딩 윈도).
    /// CharacterLoader가 moc3·텍스처 PNG 읽기에 쓴다: 첫 Window개(moc3 + 텍스처 2장)만 선행 발주하고, 앞 파일을 <see cref="TryTake"/>할 때
    /// 대기열의 다음 하나를 발주한다 → 읽어 둔 바이트의 피크가 최대 Window개 파일분으로 묶인다(기동 동기 로드에서 전 텍스처 PNG가
    /// 동시에 LOH에 상주해 힙 피크가 오르던 것을 방지). 아직 발주 전인 경로를 <see cref="IsReady"/>/<see cref="TryTake"/>하면 그 자리에서 발주한다.
    /// 메인 스레드 전용(호출 직렬). 읽기 함수는 주입(테스트에서 파일 없이 검증).
    /// </summary>
    public sealed class FilePrefetchQueue
    {
        /// <summary>동시 발주 상한(읽기 중 + 읽어 둔 채 아직 take되지 않은 파일 수).</summary>
        public const int Window = 3;

        /// <summary>주입된 읽기 함수(실전은 File.ReadAllBytes) — 워커 스레드에서 호출된다.</summary>
        readonly Func<string, byte[]> _read;
        /// <summary>발주된 경로 → 읽기 Task(완료·실패 포함, take되면 제거).</summary>
        readonly Dictionary<string, Task<byte[]>> _inFlight = new Dictionary<string, Task<byte[]>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>아직 발주 전인 경로의 순서.</summary>
        readonly Queue<string> _waiting = new Queue<string>();
        /// <summary>_waiting의 집합 뷰(O(1) 포함 검사·중복 제거).</summary>
        readonly HashSet<string> _waitingSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>경로 목록을 순서대로 대기열에 넣고(중복·빈 값 제외) 첫 Window개를 즉시 발주한다.</summary>
        public FilePrefetchQueue(IEnumerable<string> paths, Func<string, byte[]> read)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
            if (paths != null)
                foreach (var p in paths)
                {
                    if (string.IsNullOrEmpty(p) || _waitingSet.Contains(p) || _inFlight.ContainsKey(p)) continue;   // 중복 경로는 한 번만
                    _waiting.Enqueue(p); _waitingSet.Add(p);
                }
            Fill();
        }

        /// <summary>현재 발주되어 있는(읽는 중 또는 읽어 둔) 경로 수 — 테스트·진단용.</summary>
        public int InFlightCount => _inFlight.Count;
        /// <summary>아직 발주 전인 경로 수 — 테스트·진단용.</summary>
        public int WaitingCount => _waiting.Count;

        /// <summary>이 경로가 큐(발주됨 또는 대기 중)에 있는가. 없으면 호출자가 직접 읽기로 폴백한다.</summary>
        public bool Contains(string path) => _inFlight.ContainsKey(path) || _waitingSet.Contains(path);

        /// <summary>이 경로의 읽기가 끝났는가. 큐에 없으면 true(폴백 직접 읽기). 아직 발주 전이면 지금 발주하고 false(코루틴은 프레임을 넘기며 기다린다).</summary>
        public bool IsReady(string path)
        {
            if (_inFlight.TryGetValue(path, out var t)) return t.IsCompleted;
            if (_waitingSet.Contains(path)) { StartNow(path); return _inFlight[path].IsCompleted; }
            return true;
        }

        /// <summary>결과를 꺼낸다(아직이면 블로킹 대기). 큐에서 제거해 바이트 수명을 소비자에게 넘기고, 대기열의 다음 파일을 발주한다.
        /// 큐에 없으면 false(error=""); 읽기 예외는 error 메시지로(AggregateException 없이 원 예외).</summary>
        public bool TryTake(string path, out byte[] bytes, out string error)
        {
            bytes = null; error = "";
            if (!_inFlight.TryGetValue(path, out var task))
            {
                if (!_waitingSet.Contains(path)) return false;
                StartNow(path);
                task = _inFlight[path];
            }
            _inFlight.Remove(path);
            try { bytes = task.GetAwaiter().GetResult(); return true; }
            catch (Exception e) { error = e.Message; return false; }
            finally { Fill(); }
        }

        /// <summary>대기 중인 특정 경로를 순서와 무관하게 지금 발주한다(대기열에서 제거).</summary>
        void StartNow(string path)
        {
            _waitingSet.Remove(path);
            // Queue에서 임의 항목 제거 — 남은 순서는 유지(대기열은 텍스처 수 수준이라 O(n) 재구성으로 충분)
            int n = _waiting.Count;
            for (int i = 0; i < n; i++)
            {
                var p = _waiting.Dequeue();
                if (!string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) _waiting.Enqueue(p);
            }
            Start(path);
        }

        /// <summary>발주 수가 Window 미만이면 대기열 앞에서부터 채운다(생성 직후·take 직후).</summary>
        void Fill()
        {
            while (_inFlight.Count < Window && _waiting.Count > 0)
            {
                var p = _waiting.Dequeue();
                _waitingSet.Remove(p);
                Start(p);
            }
        }

        /// <summary>경로 하나를 워커 Task로 발주한다. 읽기 예외는 Task에 담겨 TryTake에서 error로 나온다.</summary>
        void Start(string path)
        {
            var read = _read;
            _inFlight[path] = Task.Run(() => read(path));
        }
    }
}
