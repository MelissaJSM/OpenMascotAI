// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/IdleDeferral.cs
// "바쁜 동안 쌓아 두었다가 한가해지면 꺼내는" 대기 모델의 공통 기반 — 오래된 순 목록, 상한(넘치면 가장 오래된 것부터 버림), 나이(꺼낼 때 오래된 것 버림),
// 한가 여유(한가해진 뒤 일정 시간이 지나야 꺼냄, 다시 바빠지면 잰 시간을 지움, 꺼낸 직후에도 다시 잰다). 두 대기열이 이 위에 얇게 얹힌다:
// 서버가 보낸 선톡 재생 미루기(DeferredSpeechQueue, K8)와 클라가 보낼 알림 모으기(MissedNotificationQueue, K9 보고서 F14).
// 버리거나 꺼낸 항목은 호출자 목록으로 돌려줘 붙은 파일(카톡 캡처)을 정리할 수 있게 한다. 엔진 비의존, EditMode 테스트 대상. 메인 스레드 전용.
// EN: Shared core of the "hold while busy, release when idle" model used by both the deferred server-initiated speech queue (K8) and the
//     missed-notification collector (K9 F14): oldest-first list, capacity with drop-oldest, max age checked on take, and an idle grace
//     that restarts whenever the client gets busy again or an item is taken. Dropped items are reported so attached files can be cleaned up.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>한가해지면 꺼내는 대기 목록(순수, 메인 스레드). T = 항목 형식(참조형이면 꺼낸 뒤에도 같은 객체).</summary>
    public sealed class IdleDeferral<T>
    {
        readonly List<(T item, float at)> _items = new List<(T, float)>();   // 오래된 순
        float _idleSince = -1f;                                              // 한가해진 시각(-1 = 지금 한가하지 않다)

        /// <summary>담을 수 있는 항목 수 — 넘치면 가장 오래된 것부터 버린다.</summary>
        public int Capacity { get; }
        /// <summary>이보다 오래 기다린 항목은 꺼낼 때 버린다(초).</summary>
        public float MaxAgeSec { get; }
        /// <summary>한가해진 뒤 꺼내기까지의 여유(초).</summary>
        public float IdleGraceSec { get; }

        /// <summary>상한·나이·한가 여유를 정한다(상한은 1 이상).</summary>
        public IdleDeferral(int capacity, float maxAgeSec, float idleGraceSec)
        {
            Capacity = Math.Max(1, capacity);
            MaxAgeSec = maxAgeSec;
            IdleGraceSec = idleGraceSec;
        }

        /// <summary>담긴 항목 수.</summary>
        public int Count => _items.Count;

        /// <summary>i번째 항목(0 = 가장 오래된 것).</summary>
        public T this[int index] => _items[index].item;

        /// <summary>항목을 끝에 넣는다 — 상한을 넘으면 가장 오래된 것부터 버리고 dropped에 담는다(null이면 담지 않는다). 버린 수를 돌려준다.</summary>
        public int Push(T item, float now, List<T> dropped = null)
        {
            _items.Add((item, now));
            int n = 0;
            while (_items.Count > Capacity)
            {
                dropped?.Add(_items[0].item);
                _items.RemoveAt(0);
                n++;
            }
            return n;
        }



        /// <summary>그 항목을 뺀다(같음 비교는 EqualityComparer.Default) — 있었으면 true.</summary>
        public bool Remove(T item)
        {
            var eq = EqualityComparer<T>.Default;
            for (int i = 0; i < _items.Count; i++)
            {
                if (!eq.Equals(_items[i].item, item)) continue;
                _items.RemoveAt(i);
                return true;
            }
            return false;
        }

        /// <summary>꺼낼 때인가 — 항목이 있고 한가함(idle)이 IdleGraceSec 넘게 이어졌을 때. idle이 아니면 잰 시간을 지운다.</summary>
        public bool ShouldFlush(bool idle, float now)
        {
            if (!idle) { _idleSince = -1f; return false; }
            if (_idleSince < 0f) _idleSince = now;
            return _items.Count > 0 && now - _idleSince >= IdleGraceSec;
        }

        /// <summary>MaxAgeSec보다 오래 기다린 항목을 버리고 expired에 담는다(null이면 담지 않는다). 버린 수.</summary>
        public int Expire(float now, List<T> expired = null)
        {
            int n = 0;
            for (int i = 0; i < _items.Count;)
            {
                if (now - _items[i].at <= MaxAgeSec) { i++; continue; }
                expired?.Add(_items[i].item);   // 오래된 순 그대로
                _items.RemoveAt(i);
                n++;
            }
            return n;
        }

        /// <summary>오래된 항목을 먼저 버린 뒤 가장 오래된 항목을 꺼낸다 — 꺼내면 한가 여유를 다시 잰다(꺼낸 일이 처리되는 동안은 한가하지 않다).</summary>
        public bool TryTakeOldest(float now, out T item, List<T> expired = null)
        {
            Expire(now, expired);
            if (_items.Count == 0) { item = default; return false; }
            item = _items[0].item;
            _items.RemoveAt(0);
            _idleSince = -1f;
            return true;
        }

        /// <summary>오래된 항목을 먼저 버린 뒤 남은 항목을 오래된 순으로 모두 꺼낸다(비었으면 빈 목록) — 꺼냈으면 한가 여유를 다시 잰다.</summary>
        public List<T> TakeAll(float now, List<T> expired = null)
        {
            Expire(now, expired);
            var all = new List<T>(_items.Count);
            foreach (var e in _items) all.Add(e.item);
            if (_items.Count > 0) _idleSince = -1f;
            _items.Clear();
            return all;
        }

        /// <summary>전부 버리고 removed에 담는다(null이면 담지 않는다).</summary>
        public void Clear(List<T> removed = null)
        {
            if (removed != null) foreach (var e in _items) removed.Add(e.item);
            _items.Clear();
            _idleSince = -1f;
        }
    }
}
