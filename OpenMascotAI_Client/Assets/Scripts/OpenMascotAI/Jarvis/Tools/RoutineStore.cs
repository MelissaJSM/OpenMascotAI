// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/RoutineStore.cs
// 사용자 정의 루틴(도구 호출 묶음)의 모델(RoutineStep·Routine)과 JSON 영속 저장소. JarvisHost.Bind가 routines.json으로 하나 만들고
// RoutineTools(routine 도구)가 save/find/delete를 부른다. 도구가 아니라 저장소 — 확인창·금지 도구 검사는 RoutineTools 쪽.
// 스레드: 공개 멤버 전부 락(_gate) — 도구는 스레드풀에서 부른다. 저장할 때마다 Changed를 알리고(설정창 자비스 탭 목록, F15),
// 그 목록의 삭제 버튼은 이름이 통째로 같은 것만 지운다(RemoveByName).
// EN: Model + JSON store for user-defined routines (named lists of tool calls). Created by JarvisHost, driven by
//     RoutineTools; every public member is lock-protected because tools run on the thread pool. Persists on each change.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>루틴 단계 1개 = 도구 호출 1건(이름 + 원본 인자).</summary>
    public sealed class RoutineStep
    {
        /// <summary>도구 이름(레지스트리 키).</summary>
        public string Tool;
        /// <summary>그 호출의 인자 원본(JSON 값 그대로 — 실행 시 ToolArgs로 감싼다).</summary>
        public Dictionary<string, object> Args = new Dictionary<string, object>();
    }

    /// <summary>저장된 루틴 하나 — 이름·저장 시각·단계 목록(순서대로 실행).</summary>
    public sealed class Routine
    {
        /// <summary>사용자가 부르는 이름(대소문자 무시 유일).</summary>
        public string Name;
        /// <summary>저장 시각(같은 이름으로 덮어쓰면 갱신).</summary>
        public DateTime Created;
        /// <summary>실행 순서대로의 단계(1~MaxSteps).</summary>
        public List<RoutineStep> Steps = new List<RoutineStep>();
    }

    /// <summary>
    /// 사용자 정의 루틴 영속 저장소(JSON 한 파일, 스펙 2026-09-11 루틴 §3.1). 변경 때마다 곧바로 쓴다.
    /// 금지 도구 검사는 레지스트리의 카테고리를 알아야 하므로 저장소가 아니라 RoutineTools가 한다.
    /// 도구(스레드풀)가 여러 곳에서 부르므로 공개 멤버 전부를 락으로 감싼다.
    /// </summary>
    public sealed class RoutineStore
    {
        /// <summary>저장 가능한 루틴 개수 상한 — 넘으면 Save가 ArgumentException.</summary>
        public const int MaxRoutines = 30;
        /// <summary>서버 jarvis_tools.ROUTINE_MAX_STEPS와 같아야 한다.</summary>
        public const int MaxSteps = 10;

        readonly string _file;                                     // routines.json 경로(null/빈 문자열이면 메모리 전용)
        readonly JarvisStoreFile _store;                           // 원자적 쓰기·깨진 파일 격리·못 읽은 원본 보존(D25)
        readonly object _gate = new object();                      // 목록·파일 쓰기를 함께 보호하는 단일 락
        readonly List<Routine> _routines = new List<Routine>();

        /// <summary>file(routines.json)을 읽어 시작한다 — 없으면 빈 목록, 손상되면 원본을 .corrupt 사본으로 옮기고 빈 목록(D25).</summary>
        public RoutineStore(string file) { _file = file; _store = new JarvisStoreFile(file); lock (_gate) Load(); }

        /// <summary>전체 루틴 스냅샷(배열 복사 — 훑는 동안 변경돼도 안전).</summary>
        public IReadOnlyList<Routine> All { get { lock (_gate) return _routines.ToArray(); } }
        /// <summary>저장된 루틴 수.</summary>
        public int Count { get { lock (_gate) return _routines.Count; } }

        /// <summary>
        /// 루틴을 바꿔 저장했다(자비스 도구든 설정창 삭제 버튼이든) — 설정창 자비스 탭 목록이 다시 그릴 표식을 남긴다(보고서 F15).
        /// 락을 잡은 채(도구 스레드일 수 있다) 부르므로 구독자는 표식만 남기고 곧바로 돌아와야 한다.
        /// </summary>
        public event Action Changed;

        /// <summary>
        /// 이름이 통째로 같은(대소문자 무시) 루틴 하나를 지운다(설정창 자비스 탭의 삭제 버튼, F15) — Delete와 달리 부분 일치로는 찾지 않는다
        /// ("출근"을 지우려다 "출근 모드"를 지우지 않게). 같은 저장 경로(routines.json)에 쓴다. 지웠으면 true.
        /// </summary>
        public bool RemoveByName(string name)
        {
            var key = (name ?? "").Trim();
            if (key.Length == 0) return false;
            lock (_gate)
            {
                RetryLoadBeforeFirstWrite();
                int n = _routines.RemoveAll(x => string.Equals(x.Name, key, StringComparison.OrdinalIgnoreCase));
                if (n > 0) Save();
                return n > 0;
            }
        }

        /// <summary>저장(같은 이름은 교체). 이름·단계 수·개수 상한 위반은 ArgumentException(도구가 bad_arg로 돌려준다).</summary>
        public Routine Save(string name, IList<RoutineStep> steps, DateTime now)
        {
            name = ValidateName(name);
            if (steps == null || steps.Count == 0) throw new ArgumentException("단계가 하나도 없어요");
            if (steps.Count > MaxSteps) throw new ArgumentException($"루틴 한 개는 {MaxSteps}단계까지예요 ({steps.Count}단계)");
            foreach (var s in steps)
                if (s == null || string.IsNullOrWhiteSpace(s.Tool)) throw new ArgumentException("도구 이름이 빈 단계가 있어요");
            var r = new Routine { Name = name, Created = now };
            foreach (var s in steps)
                r.Steps.Add(new RoutineStep { Tool = s.Tool.Trim(), Args = JarvisRecentCalls.DeepCopy(s.Args) });   // 중첩 값까지 사본
            lock (_gate)
            {
                RetryLoadBeforeFirstWrite();
                int idx = _routines.FindIndex(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                if (idx < 0 && _routines.Count >= MaxRoutines)
                    throw new ArgumentException($"루틴은 {MaxRoutines}개까지 저장할 수 있어요 — 안 쓰는 것을 지워 주세요");
                if (idx >= 0) _routines[idx] = r; else _routines.Add(r);
                Save();
            }
            return r;
        }

        /// <summary>이름 완전 일치(대소문자 무시) 우선, 없으면 부분 일치가 **하나**일 때만. 둘 이상이면 null — Candidates로 되묻는다.</summary>
        public Routine Find(string query)
        {
            var q = (query ?? "").Trim();
            if (q.Length == 0) return null;
            lock (_gate)
            {
                var exact = _routines.Find(x => string.Equals(x.Name, q, StringComparison.OrdinalIgnoreCase));
                if (exact != null) return exact;
                var partial = _routines.FindAll(x => x.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
                return partial.Count == 1 ? partial[0] : null;
            }
        }

        /// <summary>
        /// 이름이 통째로 같은(대소문자 무시) 루틴 — 예약 실행(F20)이 쓴다. 서버가 저장된 이름으로 바꿔 보낸 이름이라 부분 일치로 찾지 않는다
        /// (예약 뒤 그 루틴을 지우고 비슷한 이름을 새로 저장했을 때 다른 루틴이 돌지 않게). 없으면 null.
        /// </summary>
        public Routine FindExact(string name)
        {
            var q = (name ?? "").Trim();
            if (q.Length == 0) return null;
            lock (_gate) return _routines.Find(x => string.Equals(x.Name, q, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>부분 일치하는 이름들(모호할 때 사용자에게 보여 줄 후보).</summary>
        public List<string> Candidates(string query)
        {
            var q = (query ?? "").Trim();
            lock (_gate)
            {
                var list = new List<string>();
                if (q.Length == 0) return list;
                foreach (var r in _routines)
                    if (r.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) list.Add(r.Name);
                return list;
            }
        }

        /// <summary>Find 규칙으로 하나를 골라 지운다 — 없거나 모호하면 false(파일도 그대로).</summary>
        public bool Delete(string query)
        {
            lock (_gate) RetryLoadBeforeFirstWrite();   // 기동 때 못 읽었으면 찾기 전에 한 번 다시 읽는다(락은 재진입 가능)
            var r = Find(query);
            if (r == null) return false;
            lock (_gate)
            {
                int n = _routines.RemoveAll(x => ReferenceEquals(x, r));
                if (n > 0) Save();
                return n > 0;
            }
        }

        /// <summary>이름 검증·정리 — 비었거나 '='·줄바꿈 포함·60자 초과면 ArgumentException('='는 별칭 파일 형식과 충돌). Trim한 이름을 돌려준다.</summary>
        public static string ValidateName(string name)
        {
            var n = (name ?? "").Trim();
            if (n.Length == 0) throw new ArgumentException("루틴 이름이 비었어요");
            if (n.IndexOfAny(new[] { '=', '\n', '\r' }) >= 0) throw new ArgumentException("루틴 이름에 =나 줄바꿈은 쓸 수 없어요");
            if (n.Length > 60) throw new ArgumentException("루틴 이름이 너무 길어요 (60자까지)");
            return n;
        }

        // ── 영속 ────────────────────────────────────────────────────────────
        /// <summary>기동 때 routines.json을 못 읽었으면(잠김) 첫 변경 직전에 한 번 다시 읽는다 — 성공하면 옛 루틴 위에 더한다(검토 사소 5). 락 안에서 부른다.</summary>
        void RetryLoadBeforeFirstWrite()
        {
            if (_store.TakeRetryRead()) Load();
        }

        /// <summary>생성자에서, 그리고 기동 때 못 읽었으면 첫 변경 직전에 한 번 더 — 락을 잡은 채로 부른다. 손상된 파일은 빈 목록으로 시작한다
        /// (원본은 JarvisStoreFile이 .corrupt 사본으로 옮겨 다음 저장이 덮지 못한다).</summary>
        void Load()
        {
            _routines.Clear();
            try
            {
                if (!(_store.ReadList() is List<object> root)) return;
                foreach (var item in root)
                {
                    if (!(item is Dictionary<string, object> o)) continue;
                    if (!(o.TryGetValue("name", out var nv) && nv is string name) || name.Trim().Length == 0) continue;
                    var r = new Routine { Name = name.Trim() };
                    if (o.TryGetValue("created", out var cv) && cv is string cs
                        && DateTime.TryParse(cs, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var created))
                        r.Created = created;
                    if (o.TryGetValue("steps", out var sv) && sv is List<object> steps)
                        foreach (var st in steps)
                        {
                            if (!(st is Dictionary<string, object> so)) continue;
                            if (!(so.TryGetValue("tool", out var tv) && tv is string tool) || tool.Length == 0) continue;
                            var step = new RoutineStep { Tool = tool };
                            if (so.TryGetValue("args", out var av) && av is Dictionary<string, object> args) step.Args = args;
                            r.Steps.Add(step);
                        }
                    if (r.Steps.Count > 0) _routines.Add(r);
                }
            }
            catch (Exception) { _routines.Clear(); }
        }

        /// <summary>락을 잡은 채로만 부른다. 쓰기는 임시 파일 → 교체(원자적). 실패해도 메모리 상태는 살려둔다(JarvisStoreFile이 예외를 삼킨다).</summary>
        void Save()
        {
            if (string.IsNullOrEmpty(_file)) return;
            var list = new List<object>();
            foreach (var r in _routines)
            {
                var steps = new List<object>();
                foreach (var s in r.Steps) steps.Add(new Dictionary<string, object> { ["tool"] = s.Tool, ["args"] = s.Args ?? new Dictionary<string, object>() });
                list.Add(new Dictionary<string, object>
                {
                    ["name"] = r.Name, ["created"] = r.Created.ToString("o", CultureInfo.InvariantCulture), ["steps"] = steps,
                });
            }
            _store.WriteList(list);
            // 자비스 탭 목록 갱신 표식(F15) — 락 안이라 구독자는 표식만 남긴다. 구독자가 던져도 저장·도구 결과는 그대로 간다.
            try { Changed?.Invoke(); } catch (Exception) { }
        }
    }
}
