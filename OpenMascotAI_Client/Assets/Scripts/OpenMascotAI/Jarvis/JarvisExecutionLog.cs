using System;
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Jarvis
{
    public sealed class JarvisExecutionEntry
    {
        public DateTime At; public string Tool; public string Summary; public bool Ok; public string Error; public long ElapsedMs;
        public override string ToString()
            => $"{At:HH:mm:ss} {Tool}({Summary}) → {(Ok ? "ok" : Loc.F("실패:{0}", Error))} ({ElapsedMs}ms)";
    }

    /// <summary>
    /// 최근 N건 실행 기록(최신이 앞). 설정 탭 '최근 실행 기록'과 로그창 [JARVIS] 라인의 원천.
    /// 메인스레드 전용 — UI가 바로 바인딩하므로 Add/Clear/Entries는 메인스레드에서만 호출·열람한다
    /// (도구는 스레드풀에서 끝날 수 있으므로, 호출자는 로그 반영을 메인스레드로 마샬링해야 한다).
    /// </summary>
    public sealed class JarvisExecutionLog
    {
        readonly int _cap;
        readonly List<JarvisExecutionEntry> _entries = new List<JarvisExecutionEntry>();
        public event Action Changed;
        public JarvisExecutionLog(int capacity) { _cap = Math.Max(1, capacity); }
        public IReadOnlyList<JarvisExecutionEntry> Entries => _entries.AsReadOnly();
        public int Count => _entries.Count;
        public void Add(JarvisExecutionEntry e)
        {
            if (e == null) return;
            if (e.At == default) e.At = DateTime.Now;
            _entries.Insert(0, e);
            while (_entries.Count > _cap) _entries.RemoveAt(_entries.Count - 1);
            Changed?.Invoke();
        }
        public void Clear() { _entries.Clear(); Changed?.Invoke(); }
    }
}
