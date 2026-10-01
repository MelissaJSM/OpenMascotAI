// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/NotesStore.cs
// 메모·할 일 영속 저장소(notes.json·todos.json·notes_trash.json, JarvisJson 직렬화). JarvisHost가 데이터 폴더로 하나 만들어
// NotesTools에 게터로 넘긴다. 도구가 스레드풀에서 부르므로 목록 접근은 전부 _gate 락 안. 삭제는 휴지통 파일로 옮긴다.
// 파일 읽기·쓰기는 JarvisStoreFile(원자적 쓰기·깨진 파일 .corrupt 사본 격리·못 읽은 원본 보존, D25).
// 저장할 때마다 Changed를 알리고(설정창 자비스 탭 목록, F15), 그 목록의 삭제 버튼은 번호가 정확히 같은 것만 지운다(DeleteNoteById·DeleteTodoById).
// EN: Persistent note/todo store used by NotesTools. All list access is lock-protected (tools run on worker
//     threads); deletes append to a trash file instead of discarding. Files go through JarvisStoreFile (atomic
//     writes, corrupt-file quarantine); disk failures keep the in-memory state.
// ──────────────────────────────────────────────────────────────────────────────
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
        // 파일별 읽기·쓰기 규칙(원자적 쓰기·깨진 파일 격리·못 읽은 원본 보존, D25) — dir이 null이면 메모리 전용
        readonly JarvisStoreFile _notesFile, _todosFile, _trashFile;

        /// <summary>dir의 json 파일을 읽어 메모·할 일을 메모리에 올린다. dir이 null이면 저장은 조용히 실패하고 메모리에서만 동작한다.</summary>
        public NotesStore(string dir)
        {
            _dir = dir;
            _notesFile = new JarvisStoreFile(string.IsNullOrEmpty(dir) ? null : NotesFile);
            _todosFile = new JarvisStoreFile(string.IsNullOrEmpty(dir) ? null : TodosFile);
            _trashFile = new JarvisStoreFile(string.IsNullOrEmpty(dir) ? null : TrashFile);
            LoadNotes();
            LoadTodos();
        }

        /// <summary>최근 것이 앞. 내부 목록이 아니라 복사본을 돌려준다 — 밖에서 도는 동안 다른 스레드가 고쳐도 안전하게.</summary>
        public IReadOnlyList<Note> Notes { get { lock (_gate) return new List<Note>(_notes); } }
        /// <summary>할 일 목록 복사본(최근 것이 앞). Notes와 같은 규칙.</summary>
        public IReadOnlyList<Todo> Todos { get { lock (_gate) return new List<Todo>(_todos); } }

        /// <summary>
        /// 메모나 할 일을 바꿔 저장했다(자비스 도구든 설정창 삭제 버튼이든) — 설정창 자비스 탭 목록이 다시 그릴 표식을 남긴다(보고서 F15).
        /// 락을 잡은 채(도구 스레드일 수 있다) 부르므로 구독자는 표식만 남기고 곧바로 돌아와야 한다.
        /// </summary>
        public event Action Changed;

        /// <summary>
        /// 번호(id)가 정확히 같은 메모 하나를 휴지통 파일로 옮긴다(설정창 자비스 탭의 삭제 버튼, F15) — DeleteNote와 달리 제목으로는 찾지 않는다
        /// (그사이 자비스가 지운 번호와 제목이 같은 다른 메모를 지우지 않게). 지웠으면 true.
        /// </summary>
        public bool DeleteNoteById(string id)
        {
            var key = (id ?? "").Trim();
            if (key.Length == 0) return false;
            lock (_gate)
            {
                RetryNotesLoadBeforeFirstWrite();
                int idx = _notes.FindIndex(n => string.Equals(n.Id, key, StringComparison.Ordinal));
                if (idx < 0) return false;
                var gone = _notes[idx];
                _notes.RemoveAt(idx);
                AppendTrash(gone);
                SaveNotes();
                return true;
            }
        }

        /// <summary>번호(id)가 정확히 같은 할 일 하나를 지운다(설정창 자비스 탭의 삭제 버튼, F15). 같은 저장 경로(todos.json)에 쓴다. 지웠으면 true.</summary>
        public bool DeleteTodoById(string id)
        {
            var key = (id ?? "").Trim();
            if (key.Length == 0) return false;
            lock (_gate)
            {
                RetryTodosLoadBeforeFirstWrite();
                int idx = _todos.FindIndex(t => string.Equals(t.Id, key, StringComparison.Ordinal));
                if (idx < 0) return false;
                _todos.RemoveAt(idx);
                SaveTodos();
                return true;
            }
        }

        /// <summary>저장 뒤 변경 알림 — 구독자가 던져도 저장·도구 결과는 그대로 간다. _gate 안에서 부른다.</summary>
        void NotifyChanged()
        {
            try { Changed?.Invoke(); } catch (Exception) { }
        }

        /// <summary>메모 파일 경로.</summary>
        string NotesFile => Path.Combine(_dir ?? "", "notes.json");
        /// <summary>할 일 파일 경로.</summary>
        string TodosFile => Path.Combine(_dir ?? "", "todos.json");
        /// <summary>지운 메모가 쌓이는 휴지통 파일 경로(도구로는 되살리지 않는다 — 사용자가 직접 열어 본다).</summary>
        string TrashFile => Path.Combine(_dir ?? "", "notes_trash.json");

        // ── 메모 ────────────────────────────────────────────────────────────
        /// <summary>메모 추가(맨 앞) 후 저장. title이 비면 본문 첫 줄을 제목으로.</summary>
        public Note AddNote(string text, string title)
        {
            var body = (text ?? "").Trim();
            lock (_gate)
            {
                RetryNotesLoadBeforeFirstWrite();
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

        /// <summary>본문 첫 줄을 TitleMax자까지 잘라 제목으로. 비면 "메모".</summary>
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

        /// <summary>대소문자 무시 부분 일치(null 안전).</summary>
        static bool Contains(string haystack, string needle)
            => (haystack ?? "").IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>목록에서 빼서 휴지통 파일 뒤에 붙인다.</summary>
        public bool DeleteNote(string id)
        {
            var key = (id ?? "").Trim();
            if (key.Length == 0) return false;
            lock (_gate)
            {
                RetryNotesLoadBeforeFirstWrite();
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

        /// <summary>지운 메모를 휴지통 파일 끝에 붙인다. _gate 안에서 부른다(DeleteNote). 휴지통 파일이 깨져 있으면
        /// 그 파일은 .corrupt 사본으로 옮기고 새 휴지통을 시작한다(전에는 예외로 이번 삭제분이 휴지통에 남지 않았다).</summary>
        void AppendTrash(Note n)
        {
            try
            {
                var list = _trashFile.ReadList() ?? new List<object>();
                list.Add(NoteToMap(n));
                _trashFile.WriteList(list);
            }
            catch (Exception) { /* 휴지통을 못 써도 삭제 자체는 진행한다 */ }
        }

        // ── 할 일 ───────────────────────────────────────────────────────────
        /// <summary>할 일 추가(맨 앞, 미완료) 후 저장.</summary>
        public Todo AddTodo(string text)
        {
            lock (_gate)
            {
                RetryTodosLoadBeforeFirstWrite();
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

        /// <summary>id(없으면 본문 부분 일치)로 찾은 할 일을 완료 표시. 못 찾으면 false.</summary>
        public bool CompleteTodo(string id)
        {
            var key = (id ?? "").Trim();
            if (key.Length == 0) return false;
            lock (_gate)
            {
                RetryTodosLoadBeforeFirstWrite();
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

        /// <summary>할 일 목록 — "[id] [x]/[ ] 내용" 한 줄씩.</summary>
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
        // 파일 읽기·쓰기는 JarvisStoreFile(원자적 쓰기, 깨진 파일은 .corrupt 사본으로 옮기고 빈 목록, 못 읽은 원본은 덮기 전에 옮김 — D25).

        /// <summary>메모 → json 맵(created는 ISO 8601 "o" 형식).</summary>
        static Dictionary<string, object> NoteToMap(Note n) => new Dictionary<string, object>
        {
            ["id"] = n.Id, ["title"] = n.Title, ["text"] = n.Text,
            ["created"] = n.Created.ToString("o", CultureInfo.InvariantCulture),
        };

        /// <summary>json 맵의 문자열 필드(없거나 문자열이 아니면 null).</summary>
        static string Str(Dictionary<string, object> o, string key) => o.TryGetValue(key, out var v) ? v as string : null;

        /// <summary>json 맵의 시각 필드 — 못 읽으면 지금 시각(항목을 버리는 것보다 낫다).</summary>
        static DateTime Time(Dictionary<string, object> o, string key)
            => DateTime.TryParse(Str(o, key) ?? "", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d : DateTime.Now;

        /// <summary>기동 때 notes.json을 못 읽었으면(잠김) 첫 변경 직전에 한 번 다시 읽는다 — 성공하면 그 내용 위에 더한다(번호도 이어진다).
        /// _gate 안에서 부른다. 아직 아무것도 바꾸지 않았을 때만 기회가 있다(JarvisStoreFile.TakeRetryRead).</summary>
        void RetryNotesLoadBeforeFirstWrite()
        {
            if (_notesFile.TakeRetryRead()) LoadNotes();
        }

        /// <summary>RetryNotesLoadBeforeFirstWrite의 할 일 버전(todos.json).</summary>
        void RetryTodosLoadBeforeFirstWrite()
        {
            if (_todosFile.TakeRetryRead()) LoadTodos();
        }

        /// <summary>생성자에서 부르고(락 밖), 기동 때 못 읽었으면 첫 변경 직전에 _gate 안에서 한 번 더 부른다 — 목록을 파일 내용으로 바꾼다.</summary>
        void LoadNotes()
        {
            _notes.Clear(); _nextNote = 1;
            try
            {
                var root = _notesFile.ReadList();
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

        /// <summary>LoadNotes와 같은 규칙으로 할 일을 읽는다(생성자·첫 변경 전 다시 읽기). 다음 id는 읽은 최대 id + 1.</summary>
        void LoadTodos()
        {
            _todos.Clear(); _nextTodo = 1;
            try
            {
                var root = _todosFile.ReadList();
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

        /// <summary>메모 전체를 notes.json에 원자적으로 쓴다. _gate 안에서 부른다. 실패해도 메모리 상태는 살려둔다(JarvisStoreFile이 예외를 삼킨다).</summary>
        void SaveNotes()
        {
            var list = new List<object>();
            foreach (var n in _notes) list.Add(NoteToMap(n));
            _notesFile.WriteList(list);
            NotifyChanged();   // 자비스 탭 목록 갱신 표식(F15)
        }

        /// <summary>할 일 전체를 todos.json에 원자적으로 쓴다. _gate 안에서 부른다.</summary>
        void SaveTodos()
        {
            var list = new List<object>();
            foreach (var t in _todos)
                list.Add(new Dictionary<string, object>
                {
                    ["id"] = t.Id, ["text"] = t.Text, ["done"] = t.Done,
                    ["created"] = t.Created.ToString("o", CultureInfo.InvariantCulture),
                });
            _todosFile.WriteList(list);
            NotifyChanged();   // 자비스 탭 목록 갱신 표식(F15)
        }
    }
}
