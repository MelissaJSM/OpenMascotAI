using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>메모 하나 — 제목은 사용자가 주지 않으면 첫 줄에서 뽑는다.</summary>
    public sealed class Note
    {
        public string Id; public string Title; public string Text; public DateTime Created;
    }

    /// <summary>할 일 하나.</summary>
    public sealed class Todo
    {
        public string Id; public string Text; public bool Done; public DateTime Created;
    }

    /// <summary>
    /// 메모·할 일 영속 저장소(폴더 하나에 notes.json·todos.json·notes_trash.json).
    /// 삭제는 곧바로 지우지 않고 휴지통 파일로 옮긴다 — 모델이 잘못 지워도 사용자가 되찾을 수 있어야 한다.
    /// </summary>
    public sealed class NotesStore
    {
        /// <summary>제목을 첫 줄에서 뽑을 때 자르는 길이.</summary>
        const int TitleMax = 40;

        readonly string _dir;
        /// <summary>도구는 스레드풀에서 돈다 — 목록을 만지는 곳은 전부 이 락 안(타이머 저장소와 같은 규칙).</summary>
        readonly object _gate = new object();
        readonly List<Note> _notes = new List<Note>();
        readonly List<Todo> _todos = new List<Todo>();
        int _nextNote = 1, _nextTodo = 1;

        public NotesStore(string dir)
        {
            _dir = dir;
            LoadNotes();
            LoadTodos();
        }

        /// <summary>최근 것이 앞. 내부 목록이 아니라 복사본을 돌려준다 — 밖에서 도는 동안 다른 스레드가 고쳐도 안전하게.</summary>
        public IReadOnlyList<Note> Notes { get { lock (_gate) return new List<Note>(_notes); } }
        public IReadOnlyList<Todo> Todos { get { lock (_gate) return new List<Todo>(_todos); } }

        string NotesFile => Path.Combine(_dir ?? "", "notes.json");
        string TodosFile => Path.Combine(_dir ?? "", "todos.json");
        string TrashFile => Path.Combine(_dir ?? "", "notes_trash.json");

        // ── 메모 ────────────────────────────────────────────────────────────
        public Note AddNote(string text, string title)
        {
            var body = (text ?? "").Trim();
            lock (_gate)
            {
                var n = new Note
                {
                    Id = _nextNote++.ToString(CultureInfo.InvariantCulture),
                    Title = string.IsNullOrWhiteSpace(title) ? FirstLineTitle(body) : title.Trim(),
                    Text = body,
                    Created = DateTime.Now,
                };
                _notes.Insert(0, n);
                SaveNotes();
                return n;
            }
        }

        static string FirstLineTitle(string body)
        {
            if (string.IsNullOrWhiteSpace(body)) return "메모";
            int nl = body.IndexOf('\n');
            var line = (nl < 0 ? body : body.Substring(0, nl)).Trim();
            if (line.Length == 0) return "메모";
            return line.Length <= TitleMax ? line : line.Substring(0, TitleMax);
        }

        /// <summary>제목·본문 부분 일치(대소문자 무시). query가 비면 최근 순 max개.</summary>
        public List<Note> Search(string query, int max)
        {
            int limit = Math.Max(1, max);
            var hits = new List<Note>();
            var q = (query ?? "").Trim();
            lock (_gate)
            {
                foreach (var n in _notes)
                {
                    if (hits.Count >= limit) break;
                    if (q.Length == 0 || Contains(n.Title, q) || Contains(n.Text, q)) hits.Add(n);
                }
            }
            return hits;
        }

        static bool Contains(string haystack, string needle)
            => (haystack ?? "").IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>목록에서 빼서 휴지통 파일 뒤에 붙인다.</summary>
        public bool DeleteNote(string id)
        {
            var key = (id ?? "").Trim();
            if (key.Length == 0) return false;
            lock (_gate)
            {
                int idx = _notes.FindIndex(n => string.Equals(n.Id, key, StringComparison.OrdinalIgnoreCase));
                if (idx < 0) idx = _notes.FindIndex(n => string.Equals(n.Title, key, StringComparison.OrdinalIgnoreCase));
                if (idx < 0) return false;
                var gone = _notes[idx];
                _notes.RemoveAt(idx);
                AppendTrash(gone);
                SaveNotes();
                return true;
            }
        }

        void AppendTrash(Note n)
        {
            try
            {
                EnsureDir();
                var list = ReadList(TrashFile) ?? new List<object>();
                list.Add(NoteToMap(n));
                File.WriteAllText(TrashFile, JarvisJson.Write(list), Encoding.UTF8);
            }
            catch (Exception) { /* 휴지통을 못 써도 삭제 자체는 진행한다 */ }
        }

        // ── 할 일 ───────────────────────────────────────────────────────────
        public Todo AddTodo(string text)
        {
            lock (_gate)
            {
                var t = new Todo
                {
                    Id = _nextTodo++.ToString(CultureInfo.InvariantCulture),
                    Text = (text ?? "").Trim(),
                    Done = false,
                    Created = DateTime.Now,
                };
                _todos.Insert(0, t);
                SaveTodos();
                return t;
            }
        }

        public bool CompleteTodo(string id)
        {
            var key = (id ?? "").Trim();
            if (key.Length == 0) return false;
            lock (_gate)
            {
                var t = _todos.Find(x => string.Equals(x.Id, key, StringComparison.OrdinalIgnoreCase))
                     ?? _todos.Find(x => Contains(x.Text, key));
                if (t == null) return false;
                t.Done = true;
                SaveTodos();
                return true;
            }
        }

        // ── 표시 ────────────────────────────────────────────────────────────
        /// <summary>메모 목록(제목만) — 본문은 read_notes로.</summary>
        public string FormatList()
        {
            var notes = Notes;
            if (notes.Count == 0) return "(저장된 메모가 없어요)";
            var sb = new StringBuilder();
            for (int i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                if (i > 0) sb.Append('\n');
                sb.Append('[').Append(n.Id).Append("] ").Append(n.Title)
                  .Append(" (").Append(n.Created.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(')');
            }
            return sb.ToString();
        }

        /// <summary>검색·읽기 결과(제목 + 본문).</summary>
        public string FormatNotes(List<Note> notes)
        {
            if (notes == null || notes.Count == 0) return "(찾은 메모가 없어요)";
            var sb = new StringBuilder();
            for (int i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                if (i > 0) sb.Append("\n\n");
                sb.Append('[').Append(n.Id).Append("] ").Append(n.Title)
                  .Append(" (").Append(n.Created.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(")\n")
                  .Append(n.Text);
            }
            return sb.ToString();
        }

        public string FormatTodos()
        {
            var todos = Todos;
            if (todos.Count == 0) return "(할 일이 없어요)";
            var sb = new StringBuilder();
            for (int i = 0; i < todos.Count; i++)
            {
                var t = todos[i];
                if (i > 0) sb.Append('\n');
                sb.Append('[').Append(t.Id).Append("] ").Append(t.Done ? "[x] " : "[ ] ").Append(t.Text);
            }
            return sb.ToString();
        }

        // ── 영속 ────────────────────────────────────────────────────────────
        void EnsureDir()
        {
            if (!string.IsNullOrEmpty(_dir)) Directory.CreateDirectory(_dir);
        }

        static List<object> ReadList(string file)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return null;
            return JarvisJson.Parse(File.ReadAllText(file, Encoding.UTF8)) as List<object>;
        }

        static Dictionary<string, object> NoteToMap(Note n) => new Dictionary<string, object>
        {
            ["id"] = n.Id, ["title"] = n.Title, ["text"] = n.Text,
            ["created"] = n.Created.ToString("o", CultureInfo.InvariantCulture),
        };

        static string Str(Dictionary<string, object> o, string key) => o.TryGetValue(key, out var v) ? v as string : null;

        static DateTime Time(Dictionary<string, object> o, string key)
            => DateTime.TryParse(Str(o, key) ?? "", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d : DateTime.Now;

        /// <summary>생성자에서만 부른다(락 밖) — 이후 목록 접근은 전부 _gate 안이다.</summary>
        void LoadNotes()
        {
            _notes.Clear(); _nextNote = 1;
            try
            {
                var root = ReadList(NotesFile);
                if (root == null) return;
                int max = 0;
                foreach (var item in root)
                {
                    if (!(item is Dictionary<string, object> o)) continue;
                    var n = new Note { Id = Str(o, "id"), Title = Str(o, "title") ?? "", Text = Str(o, "text") ?? "", Created = Time(o, "created") };
                    if (string.IsNullOrEmpty(n.Id)) continue;
                    if (int.TryParse(n.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v > max) max = v;
                    _notes.Add(n);
                }
                _nextNote = max + 1;
            }
            catch (Exception) { _notes.Clear(); _nextNote = 1; }
        }

        void LoadTodos()
        {
            _todos.Clear(); _nextTodo = 1;
            try
            {
                var root = ReadList(TodosFile);
                if (root == null) return;
                int max = 0;
                foreach (var item in root)
                {
                    if (!(item is Dictionary<string, object> o)) continue;
                    var t = new Todo
                    {
                        Id = Str(o, "id"), Text = Str(o, "text") ?? "",
                        Done = o.TryGetValue("done", out var dv) && dv is bool b && b,
                        Created = Time(o, "created"),
                    };
                    if (string.IsNullOrEmpty(t.Id)) continue;
                    if (int.TryParse(t.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v > max) max = v;
                    _todos.Add(t);
                }
                _nextTodo = max + 1;
            }
            catch (Exception) { _todos.Clear(); _nextTodo = 1; }
        }

        void SaveNotes()
        {
            try
            {
                EnsureDir();
                var list = new List<object>();
                foreach (var n in _notes) list.Add(NoteToMap(n));
                File.WriteAllText(NotesFile, JarvisJson.Write(list), Encoding.UTF8);
            }
            catch (Exception) { /* 디스크가 막혀도 메모리 상태는 살려둔다 */ }
        }

        void SaveTodos()
        {
            try
            {
                EnsureDir();
                var list = new List<object>();
                foreach (var t in _todos)
                    list.Add(new Dictionary<string, object>
                    {
                        ["id"] = t.Id, ["text"] = t.Text, ["done"] = t.Done,
                        ["created"] = t.Created.ToString("o", CultureInfo.InvariantCulture),
                    });
                File.WriteAllText(TodosFile, JarvisJson.Write(list), Encoding.UTF8);
            }
            catch (Exception) { /* 위와 같다 */ }
        }
    }
}
