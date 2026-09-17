// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/NotesTools.cs
// 자비스 notes 카테고리 도구(take_note·read_notes·list_notes·delete_note·add_todo·list_todos·complete_todo).
// JarvisToolSet.CreateAll이 NotesStore 게터와 함께 등록. delete_note만 recycle 그룹 확인창, 나머지는 확인 없음. 스레드풀 실행(NotesStore가 락으로 보호).
// EN: Note/todo tools over NotesStore. Only delete_note asks for confirmation (recycle group); the store is
//     lock-protected so the tools run on the thread pool. Arg errors become bad_arg via StoreTool.With.
// ──────────────────────────────────────────────────────────────────────────────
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

        /// <summary>메모·할 일 도구 7종을 만든다. store는 게터 — 호스트가 저장소를 나중에 만들어도(Bind 순서) 깨지지 않는다.</summary>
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

        /// <summary>StoreTool.With의 메모용 껍데기 — 저장소 미준비는 not_ready, 나머지 예외는 notes_failed 코드로.</summary>
        static Task<ToolOutcome> With(Func<NotesStore> store, Func<NotesStore, ToolOutcome> body)
            => StoreTool.With(store, body, "메모 저장소가 아직 준비되지 않았어요", "notes_failed");
    }
}
