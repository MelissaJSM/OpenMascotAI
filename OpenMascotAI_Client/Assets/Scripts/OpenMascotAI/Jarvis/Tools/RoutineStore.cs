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
        public string Tool;
        public Dictionary<string, object> Args = new Dictionary<string, object>();
    }

    public sealed class Routine
    {
        public string Name;
        public DateTime Created;
        public List<RoutineStep> Steps = new List<RoutineStep>();
    }

    /// <summary>
    /// 사용자 정의 루틴 영속 저장소(JSON 한 파일, 스펙 2026-09-11 루틴 §3.1). 변경 때마다 곧바로 쓴다.
    /// 금지 도구 검사는 레지스트리의 카테고리를 알아야 하므로 저장소가 아니라 RoutineTools가 한다.
    /// 도구(스레드풀)가 여러 곳에서 부르므로 공개 멤버 전부를 락으로 감싼다.
    /// </summary>
    public sealed class RoutineStore
    {
        public const int MaxRoutines = 30;
        /// <summary>서버 jarvis_tools.ROUTINE_MAX_STEPS와 같아야 한다.</summary>
        public const int MaxSteps = 10;

        readonly string _file;
        readonly object _gate = new object();
        readonly List<Routine> _routines = new List<Routine>();

        public RoutineStore(string file) { _file = file; lock (_gate) Load(); }

        public IReadOnlyList<Routine> All { get { lock (_gate) return _routines.ToArray(); } }
        public int Count { get { lock (_gate) return _routines.Count; } }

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
                r.Steps.Add(new RoutineStep { Tool = s.Tool.Trim(), Args = s.Args != null ? new Dictionary<string, object>(s.Args) : new Dictionary<string, object>() });
            lock (_gate)
            {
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

        public bool Delete(string query)
        {
            var r = Find(query);
            if (r == null) return false;
            lock (_gate)
            {
                int n = _routines.RemoveAll(x => ReferenceEquals(x, r));
                if (n > 0) Save();
                return n > 0;
            }
        }

        public static string ValidateName(string name)
        {
            var n = (name ?? "").Trim();
            if (n.Length == 0) throw new ArgumentException("루틴 이름이 비었어요");
            if (n.IndexOfAny(new[] { '=', '\n', '\r' }) >= 0) throw new ArgumentException("루틴 이름에 =나 줄바꿈은 쓸 수 없어요");
            if (n.Length > 60) throw new ArgumentException("루틴 이름이 너무 길어요 (60자까지)");
            return n;
        }

        // ── 영속 ────────────────────────────────────────────────────────────
        /// <summary>생성자 전용 — 락을 잡은 채로 부른다. 손상된 파일은 빈 목록으로 시작한다(다음 저장에서 덮어쓴다).</summary>
        void Load()
        {
            _routines.Clear();
            try
            {
                if (string.IsNullOrEmpty(_file) || !File.Exists(_file)) return;
                if (!(JarvisJson.Parse(File.ReadAllText(_file, Encoding.UTF8)) is List<object> root)) return;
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

        /// <summary>락을 잡은 채로만 부른다.</summary>
        void Save()
        {
            try
            {
                if (string.IsNullOrEmpty(_file)) return;
                var dir = Path.GetDirectoryName(_file);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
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
                File.WriteAllText(_file, JarvisJson.Write(list), Encoding.UTF8);
            }
            catch (Exception) { /* 디스크가 막혀도 메모리 상태는 살려둔다 */ }
        }
    }
}
