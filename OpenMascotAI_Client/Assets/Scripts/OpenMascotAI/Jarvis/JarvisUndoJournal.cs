// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisUndoJournal.cs
// 세션 되돌리기 저널 — JarvisDispatcher.ExecuteAsync가 성공 결과의 Undo를 Push하고,
// undo 도구(Tools/UndoTools: undo_last·list_undo)가 Take/Entries로 꺼내 실행한다. JarvisHost.UndoJournal이 소유.
// EN: Per-session undo stack of reversible tool actions. Pushed by the dispatcher after a successful call,
//     popped by the undo tools. Lives in memory only (cleared on restart by design).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis
{
    /// <summary>되돌릴 수 있는 작업 1건 — 디스패처가 성공한 ToolOutcome.Undo에서 만든다.</summary>
    public sealed class UndoEntry
    {
        /// <summary>기록 시각(Push가 비어 있으면 채운다).</summary>
        public DateTime At;
        /// <summary>원래 실행한 도구 이름.</summary>
        public string Tool;
        /// <summary>사람이 읽을 설명("이름 변경: a → b") — list_undo·undo_last 보고에 쓴다.</summary>
        public string Description;
        /// <summary>역연산. 전제가 어긋나면 Failure("undo_stale")를 돌려준다.</summary>
        public Func<Task<ToolOutcome>> Revert;
    }

    /// <summary>
    /// 세션 되돌리기 저널(최신이 앞, 상한 N). 앱을 껐다 켜면 비어 있다 — 재시작 뒤엔 파일 상태를 다시 검증해야 해
    /// 오탐이 늘고 실사용 요구도 아직 없다(스펙 2026-09-11 §7). 도구(스레드풀)와 디스패처가 함께 만지므로 락으로 감싼다.
    /// </summary>
    public sealed class JarvisUndoJournal
    {
        readonly int _cap;
        readonly object _gate = new object();
        readonly List<UndoEntry> _entries = new List<UndoEntry>();

        /// <summary>보관 상한(최소 1)을 정한다.</summary>
        public JarvisUndoJournal(int capacity) { _cap = Math.Max(1, capacity); }

        /// <summary>보관 중인 건수.</summary>
        public int Count { get { lock (_gate) return _entries.Count; } }
        /// <summary>최신이 앞인 스냅샷.</summary>
        public IReadOnlyList<UndoEntry> Entries { get { lock (_gate) return _entries.ToArray(); } }

        /// <summary>맨 앞에 넣는다. Revert가 없는 항목은 무시. 상한을 넘긴 가장 오래된 것은 버린다(그 작업은 더 못 되돌린다).</summary>
        public void Push(UndoEntry e)
        {
            if (e == null || e.Revert == null) return;
            if (e.At == default) e.At = DateTime.Now;
            lock (_gate)
            {
                _entries.Insert(0, e);
                while (_entries.Count > _cap) _entries.RemoveAt(_entries.Count - 1);
            }
        }

        /// <summary>최신부터 n개를 빼서 돌려준다(있는 만큼만).</summary>
        public List<UndoEntry> Take(int n)
        {
            lock (_gate)
            {
                n = Math.Max(0, Math.Min(n, _entries.Count));
                var taken = _entries.GetRange(0, n);
                _entries.RemoveRange(0, n);
                return taken;
            }
        }

        /// <summary>전부 비운다.</summary>
        public void Clear() { lock (_gate) _entries.Clear(); }
    }
}
