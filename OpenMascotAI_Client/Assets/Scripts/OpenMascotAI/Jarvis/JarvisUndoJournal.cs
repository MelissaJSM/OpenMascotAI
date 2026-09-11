using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis
{
    /// <summary>되돌릴 수 있는 작업 1건 — 디스패처가 성공한 ToolOutcome.Undo에서 만든다.</summary>
    public sealed class UndoEntry
    {
        public DateTime At;
        public string Tool;
        public string Description;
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

        public JarvisUndoJournal(int capacity) { _cap = Math.Max(1, capacity); }

        public int Count { get { lock (_gate) return _entries.Count; } }
        /// <summary>최신이 앞인 스냅샷.</summary>
        public IReadOnlyList<UndoEntry> Entries { get { lock (_gate) return _entries.ToArray(); } }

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

        public void Clear() { lock (_gate) _entries.Clear(); }
    }
}
