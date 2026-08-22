using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 메모·할 일 도구(take_note·read_notes·list_notes·delete_note·add_todo·list_todos·complete_todo).
    /// 저장은 NotesStore가 하고, 여기서는 인자 해석과 사람이 읽을 문장만 만든다.
    /// </summary>
    public static class NotesTools
    {
        /// <summary>read_notes가 한 번에 돌려주는 최대 개수 — 본문까지 붙이므로 넉넉히 잡으면 응답이 잘린다.</summary>
        const int ReadMax = 20, ReadDefault = 5;

        public static IEnumerable<IJarvisTool> Create(Func<NotesStore> store)
        {
            yield return new LambdaTool("take_note", JarvisCategories.Notes, (a, h, ct) => With(store, s =>
            {
                var text = a.GetString("text", "");
                if (string.IsNullOrWhiteSpace(text)) return ToolOutcome.Failure("bad_arg", "적을 내용이 없어요");
                var n = s.AddNote(text, a.GetString("title"));
                return ToolOutcome.Success($"[{n.Id}] '{n.Title}' 메모했어요");
            }));

            yield return new LambdaTool("read_notes", JarvisCategories.Notes, (a, h, ct) => With(store, s =>
            {
                int max = Math.Max(1, Math.Min(ReadMax, a.GetInt("max", ReadDefault)));
                return ToolOutcome.Success(s.FormatNotes(s.Search(a.GetString("query"), max)));
            }));

            yield return new LambdaTool("list_notes", JarvisCategories.Notes,
                (a, h, ct) => With(store, s => ToolOutcome.Success(s.FormatList())));

            // 휴지통 그룹 — 메모는 notes_trash.json으로 옮겨지지만 사용자에겐 "지운다"로 보이므로 확인 대상이다.
            yield return new LambdaTool("delete_note", JarvisCategories.Notes, (a, h, ct) => With(store, s =>
            {
                var id = a.GetString("id");
                return s.DeleteNote(id)
                    ? ToolOutcome.Success($"메모 '{id}' 지웠어요(휴지통에 남아 있어요)")
                    : ToolOutcome.Failure("not_found", $"메모 '{id}'을(를) 못 찾았어요");
            }), risk: a => JarvisRiskGroups.Recycle);

            yield return new LambdaTool("add_todo", JarvisCategories.Notes, (a, h, ct) => With(store, s =>
            {
                var text = a.GetString("text", "");
                if (string.IsNullOrWhiteSpace(text)) return ToolOutcome.Failure("bad_arg", "할 일 내용이 없어요");
                var t = s.AddTodo(text);
                return ToolOutcome.Success($"[{t.Id}] '{t.Text}' 추가했어요");
            }));

            yield return new LambdaTool("list_todos", JarvisCategories.Notes,
                (a, h, ct) => With(store, s => ToolOutcome.Success(s.FormatTodos())));

            yield return new LambdaTool("complete_todo", JarvisCategories.Notes, (a, h, ct) => With(store, s =>
            {
                var id = a.GetString("id");
                return s.CompleteTodo(id)
                    ? ToolOutcome.Success($"할 일 '{id}' 끝냈어요")
                    : ToolOutcome.Failure("not_found", $"할 일 '{id}'을(를) 못 찾았어요");
            }));
        }

        static Task<ToolOutcome> With(Func<NotesStore> store, Func<NotesStore, ToolOutcome> body)
        {
            NotesStore s;
            try { s = store?.Invoke(); } catch (Exception) { s = null; }
            if (s == null) return Task.FromResult(ToolOutcome.Failure("not_ready", "메모 저장소가 아직 준비되지 않았어요"));
            try { return Task.FromResult(body(s)); }
            catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("notes_failed", e.Message)); }
        }
    }
}
