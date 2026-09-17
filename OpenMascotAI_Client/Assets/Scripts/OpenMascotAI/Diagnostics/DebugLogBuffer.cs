// ──────────────────────────────────────────────────────────────────────────────
// Diagnostics/DebugLogBuffer.cs
// 디버그 로그의 자료형 — 레벨 비트 마스크(DebugLogLevel)·한 줄 항목(DebugLogEntry)·스레드 안전 고정 용량 링 버퍼(DebugLogBuffer).
// DebugLog가 채우고 DebugTabController/DebugTabModel이 Snapshot으로 읽는다. 엔진 비의존(EditMode 테스트).
// EN: Data types for the debug log: level flags, one entry, and a thread-safe fixed-capacity ring buffer.
//     Filled by DebugLog, read via Snapshot() by the debug tab; no engine dependency.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Diagnostics
{
    /// <summary>디버그 탭 로그 레벨(비트 마스크 — 필터 조합용).</summary>
    [Flags]
    public enum DebugLogLevel
    {
        None = 0,
        Verbose = 1,   // DebugLog.Verbose — 탭 버퍼에만 기록(Unity 콘솔·Player.log 미경유)
        Log = 2,
        Warning = 4,
        Error = 8,     // Error / Exception / Assert
        All = Verbose | Log | Warning | Error,
    }

    /// <summary>로그 한 줄 — 기록 시각·레벨·메시지(null은 ""로).</summary>
    public readonly struct DebugLogEntry
    {
        /// <summary>기록 시각(로컬 시간, DateTime.Now).</summary>
        public readonly DateTime Time;
        /// <summary>레벨 — 단일 비트(Verbose/Log/Warning/Error 중 하나).</summary>
        public readonly DebugLogLevel Level;
        /// <summary>메시지 본문. 줄바꿈이 있을 수 있다(표시 시 DebugTabModel.FormatLine이 공백으로 바꾼다).</summary>
        public readonly string Message;
        /// <summary>항목을 만든다. message가 null이면 빈 문자열로 저장한다.</summary>
        public DebugLogEntry(DateTime time, DebugLogLevel level, string message)
        {
            Time = time; Level = level; Message = message ?? "";
        }
    }

    /// <summary>
    /// 고정 용량 링 버퍼 — 가득 차면 가장 오래된 것부터 덮어쓴다(O(1)). 모든 공개 멤버는 락으로 보호한다
    /// (Unity 로그 훅은 워커 스레드에서도 불린다). 소비자는 <see cref="Version"/>이 바뀌었을 때만 다시 그린다.
    /// </summary>
    public sealed class DebugLogBuffer
    {
        /// <summary>기본 용량(줄 수) — DebugLog.Buffer가 이 값으로 만들어진다.</summary>
        public const int DefaultCapacity = 500;

        readonly DebugLogEntry[] _ring;
        readonly object _lock = new object();
        int _head;      // 다음 기록 위치
        int _count;     // 유효 항목 수(용량에 닿으면 고정)
        long _version;  // Add/Clear마다 증가 — 소비자의 변경 감지용

        /// <summary>capacity줄짜리 링을 만든다. 0 이하면 ArgumentOutOfRangeException.</summary>
        public DebugLogBuffer(int capacity = DefaultCapacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _ring = new DebugLogEntry[capacity];
        }

        /// <summary>링 용량(줄 수).</summary>
        public int Capacity => _ring.Length;
        /// <summary>현재 들어 있는 항목 수(최대 Capacity).</summary>
        public int Count { get { lock (_lock) return _count; } }
        /// <summary>Add/Clear마다 1 증가.</summary>
        public long Version { get { lock (_lock) return _version; } }

        /// <summary>한 줄을 기록한다 — 가득 차 있으면 가장 오래된 줄을 덮어쓴다. 어느 스레드에서 불러도 된다.</summary>
        public void Add(DebugLogLevel level, string message, DateTime time)
        {
            lock (_lock)
            {
                _ring[_head] = new DebugLogEntry(time, level, message);
                _head = (_head + 1) % _ring.Length;
                if (_count < _ring.Length) _count++;
                _version++;
            }
        }

        /// <summary>오래된 것 → 최신 순. mask에 포함된 레벨만.</summary>
        public List<DebugLogEntry> Snapshot(DebugLogLevel mask = DebugLogLevel.All)
        {
            lock (_lock)
            {
                var list = new List<DebugLogEntry>(_count);
                int start = (_head - _count + _ring.Length) % _ring.Length;
                for (int i = 0; i < _count; i++)
                {
                    var e = _ring[(start + i) % _ring.Length];
                    if ((e.Level & mask) != 0) list.Add(e);
                }
                return list;
            }
        }

        /// <summary>모든 항목을 비운다(Version은 올라간다 — 소비자가 빈 상태로 다시 그리도록).</summary>
        public void Clear()
        {
            lock (_lock)
            {
                Array.Clear(_ring, 0, _ring.Length);
                _head = 0; _count = 0; _version++;
            }
        }
    }
}
