// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisExecutionLog.cs
// 도구 실행 기록(최근 N건) — JarvisDispatcher.HandleAsync가 메인스레드에서 Add하고,
// 설정 자비스 탭(JarvisTabController)이 Entries·Changed로 표를 그린다. JarvisHost.ExecutionLog가 소유.
// EN: Bounded in-memory log of recent tool executions. Appended by JarvisDispatcher on the main thread,
//     bound by the Jarvis settings tab via Entries/Changed. Owned by JarvisHost.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Jarvis
{
    /// <summary>실행 기록 1건 — 도구 이름·인자 요약·성공 여부·오류 코드·소요 시간.</summary>
    public sealed class JarvisExecutionEntry
    {
        /// <summary>실행 시각(Add가 비어 있으면 채운다)·도구·인자 요약·성공·오류 코드·소요 ms.</summary>
        public DateTime At; public string Tool; public string Summary; public bool Ok; public string Error; public long ElapsedMs;
        /// <summary>설정 탭 한 줄 표기 "HH:mm:ss tool(args) → ok|실패:code (ms)".</summary>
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
        /// <summary>Add/Clear 뒤 메인스레드에서 발생 — 설정 탭이 표를 다시 그린다.</summary>
        public event Action Changed;
        /// <summary>보관 상한(최소 1)을 정한다.</summary>
        public JarvisExecutionLog(int capacity) { _cap = Math.Max(1, capacity); }
        /// <summary>최신이 앞인 읽기 전용 뷰(복사본 아님 — 열람 중 Add하지 말 것).</summary>
        public IReadOnlyList<JarvisExecutionEntry> Entries => _entries.AsReadOnly();
        /// <summary>보관 중인 건수.</summary>
        public int Count => _entries.Count;
        /// <summary>맨 앞에 넣고 상한을 넘긴 오래된 것을 버린다. 메인스레드 전용.</summary>
        public void Add(JarvisExecutionEntry e)
        {
            if (e == null) return;
            if (e.At == default) e.At = DateTime.Now;
            _entries.Insert(0, e);
            while (_entries.Count > _cap) _entries.RemoveAt(_entries.Count - 1);
            Changed?.Invoke();
        }
        /// <summary>전부 비운다(설정 탭 "지우기"). 메인스레드 전용.</summary>
        public void Clear() { _entries.Clear(); Changed?.Invoke(); }
    }
}
