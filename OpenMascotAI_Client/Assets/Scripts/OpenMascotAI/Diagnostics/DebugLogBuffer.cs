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

    public readonly struct DebugLogEntry
    {
        public readonly DateTime Time;
        public readonly DebugLogLevel Level;
        public readonly string Message;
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
        public const int DefaultCapacity = 500;

        readonly DebugLogEntry[] _ring;
        readonly object _lock = new object();
        int _head;      // 다음 기록 위치
        int _count;
        long _version;

        public DebugLogBuffer(int capacity = DefaultCapacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _ring = new DebugLogEntry[capacity];
        }

        public int Capacity => _ring.Length;
        public int Count { get { lock (_lock) return _count; } }
        /// <summary>Add/Clear마다 1 증가.</summary>
        public long Version { get { lock (_lock) return _version; } }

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
