// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/UndoTools.cs
// 자비스 도구 — 되돌리기(undo_last·list_undo). 확인 없음·스레드풀 실행. 저널(JarvisUndoJournal)은 호스트가 들고
// 디스패처가 각 도구의 WithUndo 결과를 쌓는다 — 여기서는 한 건씩 꺼내 Revert를 실행하고 결과를 문장으로 모은다.
// EN: Jarvis undo tools — undo_last (pops up to 5 journal entries one at a time and runs their Revert) and list_undo.
//     Safe/no-confirm; the journal itself is filled by JarvisDispatcher from ToolOutcome.WithUndo.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 되돌리기 도구(undo_last·list_undo). 저널은 호스트가 들고 디스패처가 채운다 — 여기서는 꺼내 실행만 한다.
    /// 둘 다 safe: 역연산이 무언가를 지울 때는 각 도구가 휴지통으로 보내도록 만들어져 있다(스펙 2026-09-11 §3.3).
    /// </summary>
    public static class UndoTools
    {
        /// <summary>undo_last(steps 1~5)·list_undo를 만든다. journal은 지연 getter — 호스트가 저널을 나중에 만들어도 도구 등록은 먼저 할 수 있다.</summary>
        public static IEnumerable<IJarvisTool> Create(Func<JarvisUndoJournal> journal)
        {
            yield return new LambdaTool("undo_last", JarvisCategories.Self, async (a, h, ct) =>
            {
                var j = Get(journal);
                if (j == null) return ToolOutcome.Failure("not_ready", "되돌리기 기록이 아직 준비되지 않았어요");
                int steps = Math.Max(1, Math.Min(5, a.GetInt("steps", 1)));
                if (j.Count == 0) return ToolOutcome.Failure("nothing_to_undo", "되돌릴 작업이 없어요");

                // 한 건씩 꺼내 실행한다 — 미리 다 꺼내 두면 디스패처 타임아웃·취소(새 채팅)에 걸렸을 때
                // 아직 손대지 않은 항목까지 저널에서 사라진다(리뷰 2026-09-11 #3).
                var sb = new StringBuilder();
                for (int i = 0; i < steps; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var taken = j.Take(1);
                    if (taken.Count == 0) break;
                    var e = taken[0];
                    ToolOutcome r;
                    try { r = await e.Revert().ConfigureAwait(false); }
                    catch (Exception ex) { r = ToolOutcome.Failure("undo_failed", ex.Message); }
                    if (sb.Length > 0) sb.Append('\n');
                    if (r != null && r.Ok) { sb.Append("되돌림: ").Append(e.Description); continue; }

                    // 실패 — 여기서 멈춘다. 더 오래된 항목은 아직 꺼내지 않았으니 저널에 그대로 있다.
                    sb.Append("실패: ").Append(e.Description).Append(" — ").Append(r?.Output ?? r?.Error ?? "알 수 없는 오류");
                    return ToolOutcome.Failure("undo_failed", sb.ToString());
                }
                return ToolOutcome.Success(sb.ToString());
            });

            yield return new LambdaTool("list_undo", JarvisCategories.Self, (a, h, ct) =>
            {
                var j = Get(journal);
                if (j == null) return Task.FromResult(ToolOutcome.Failure("not_ready", "되돌리기 기록이 아직 준비되지 않았어요"));
                var entries = j.Entries;
                if (entries.Count == 0) return Task.FromResult(ToolOutcome.Success("(되돌릴 작업이 없어요)"));
                var sb = new StringBuilder();
                for (int i = 0; i < entries.Count; i++)
                {
                    if (i > 0) sb.Append('\n');
                    sb.Append('[').Append(i + 1).Append("] ").Append(entries[i].At.ToString("HH:mm", CultureInfo.InvariantCulture)).Append(' ').Append(entries[i].Description);
                }
                return Task.FromResult(ToolOutcome.Success(sb.ToString()));
            });
        }

        /// <summary>저널 getter를 안전하게 호출 — 없거나 예외면 null(도구가 not_ready로 답한다).</summary>
        static JarvisUndoJournal Get(Func<JarvisUndoJournal> getter)
        {
            try { return getter?.Invoke(); } catch (Exception) { return null; }
        }
    }
}
