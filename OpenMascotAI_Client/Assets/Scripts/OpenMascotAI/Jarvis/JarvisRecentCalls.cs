using System;
using System.Collections.Generic;

namespace OpenMascotAI.Jarvis
{
    /// <summary>성공한 도구 호출 1건 — 루틴으로 저장할 때 그대로 단계가 된다.</summary>
    public sealed class RecentCall
    {
        public DateTime At;
        public string Tool;
        public Dictionary<string, object> Args;
    }

    /// <summary>
    /// 세션 최근 실행 기록(최신이 앞, 상한 N) — "방금 한 것들을 출근 모드로 저장해"의 원천(스펙 2026-09-11 루틴 §3.2).
    /// 디스패처가 성공한 호출만 넣는다(self·screen 카테고리, 루틴 실행 중 단계는 제외). 재시작하면 비어 있다.
    /// 도구(스레드풀)와 디스패처가 함께 만지므로 락으로 감싼다.
    /// </summary>
    public sealed class JarvisRecentCalls
    {
        readonly int _cap;
        readonly object _gate = new object();
        readonly List<RecentCall> _entries = new List<RecentCall>();

        public JarvisRecentCalls(int capacity) { _cap = Math.Max(1, capacity); }

        public int Count { get { lock (_gate) return _entries.Count; } }

        public void Record(string tool, Dictionary<string, object> args)
        {
            if (string.IsNullOrEmpty(tool)) return;
            // 깊은 복사(JSON 왕복) — 중첩 배열·딕셔너리가 살아 있는 인자와 공유되면 나중 변형이 기록에 새어 든다.
            var e = new RecentCall { At = DateTime.Now, Tool = tool, Args = DeepCopy(args) };
            lock (_gate)
            {
                _entries.Insert(0, e);
                while (_entries.Count > _cap) _entries.RemoveAt(_entries.Count - 1);
            }
        }

        /// <summary>최근 n건을 **실행 순서대로**(오래된 것 먼저) — 루틴 단계 순서가 곧 실행 순서다.</summary>
        public List<RecentCall> Last(int n)
        {
            lock (_gate)
            {
                n = Math.Max(0, Math.Min(n, _entries.Count));
                var slice = _entries.GetRange(0, n);
                slice.Reverse();
                return slice;
            }
        }

        public void Clear() { lock (_gate) _entries.Clear(); }

        public static Dictionary<string, object> DeepCopy(Dictionary<string, object> args)
        {
            if (args == null || args.Count == 0) return new Dictionary<string, object>();
            try { return JarvisJson.Parse(JarvisJson.Write(args)) as Dictionary<string, object> ?? new Dictionary<string, object>(args); }
            catch (Exception) { return new Dictionary<string, object>(args); }
        }
    }
}
