// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/DeferredSpeechQueue.cs
// 답변 재생 중에 도착한 선톡(외부 트리거 notify·하루 첫 인사 greeting)을 버리지 않고 현재 답변 뒤로 미루는 대기열(S7 검토 (a)).
// 서버는 이 둘을 이미 기록하고(외부 트리거는 202까지) 보냈으므로 클라가 버리면 사용자는 영영 못 듣는다. 스트리밍 턴은 첫 문장부터
// 종결(chat_end)까지 프레임을 모으고, 단발 결과(notification_result)는 한 프레임짜리 완결 항목이다. 상한 Capacity건 — 넘치면 가장
// 오래된 것을 버리고, MaxAgeSec보다 오래 기다린 것도 꺼낼 때 버린다. 종결이 "버림"이면(사용자가 말을 걸어 끊긴 턴 — 판정은 호출자,
// ChatTurnLedger.DropsDeferredTurn) 미뤄 말하지 않는다.
// 한가해진 뒤 IdleGraceSec이 지나면 가장 오래된 항목을 꺼내 ServerClient가 평소 수신 경로로 다시 흘린다(관찰 선톡은 대상이 아니다).
// 프레임 형식은 호출자가 정한다(제네릭) — Server.Protocol asmdef(엔진 비의존), EditMode 테스트 대상. 메인 스레드 전용.
// EN: Queue that defers server-initiated speech (external notify, first greeting of the day) that arrives while an answer is
//     playing, instead of dropping it. Collects a streamed turn's frames until chat_end (single-shot results are one-frame
//     entries), keeps at most Capacity entries (oldest dropped), drops entries older than MaxAgeSec, discards turns whose end the
//     caller marks as failed (user-cancelled), and hands the oldest entry back after the client has been idle for IdleGraceSec.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>미룬 선톡 대기열(순수, 메인 스레드). T = 호출자의 수신 프레임 형식.</summary>
    public sealed class DeferredSpeechQueue<T>
    {
        /// <summary>미뤄 둘 수 있는 항목 수 — 넘치면 가장 오래된 것을 버린다.</summary>
        public const int Capacity = 2;
        /// <summary>이보다 오래 기다린 항목은 꺼낼 때 버린다(초) — 몇 분 지난 알림을 뒤늦게 말하지 않는다.</summary>
        public const float MaxAgeSec = 300f;
        /// <summary>한가해진 뒤 미룬 말을 꺼내기까지의 여유(초) — 답이 끝나자마자 다음 말이 겹쳐 붙지 않게.</summary>
        public const float IdleGraceSec = 1f;

        /// <summary>미룬 항목 하나 — 스트리밍 턴(turn_id·프레임 여러 개) 또는 단발 결과(turn_id 없음·프레임 하나).</summary>
        sealed class Entry
        {
            /// <summary>스트리밍 턴의 turn_id — 단발 결과는 null.</summary>
            public string TurnId;
            /// <summary>미루기 시작한 시각(나이 판정 기준).</summary>
            public float At;
            /// <summary>도착 순서대로의 프레임.</summary>
            public readonly List<T> Frames = new List<T>();
        }

        readonly List<Entry> _entries = new List<Entry>();   // 오래된 순
        float _idleSince = -1f;                              // 한가해진 시각(-1 = 지금 한가하지 않다)

        /// <summary>미뤄 둔 항목 수.</summary>
        public int Count => _entries.Count;

        /// <summary>이 턴(turn_id)의 프레임을 모으는 중인가. 빈 값은 false.</summary>
        public bool Owns(string turnId) => Find(turnId) != null;

        /// <summary>스트리밍 턴을 미룬다(첫 프레임 포함) — 이미 모으는 턴이면 프레임만 덧붙인다. 넘쳐 버린 항목 수를 돌려준다.</summary>
        public int BeginTurn(string turnId, T first, float now)
        {
            var owned = Find(turnId);
            if (owned != null) { owned.Frames.Add(first); return 0; }
            var e = new Entry { TurnId = string.IsNullOrEmpty(turnId) ? null : turnId, At = now };
            e.Frames.Add(first);
            return Push(e);
        }

        /// <summary>단발 결과 하나를 완결된 항목으로 미룬다. 넘쳐 버린 항목 수를 돌려준다.</summary>
        public int AddComplete(T frame, float now)
        {
            var e = new Entry { TurnId = null, At = now };
            e.Frames.Add(frame);
            return Push(e);
        }

        /// <summary>모으는 턴에 프레임을 덧붙인다 — 모으는 턴이 아니면 false.</summary>
        public bool Append(string turnId, T frame)
        {
            var e = Find(turnId);
            if (e == null) return false;
            e.Frames.Add(frame);
            return true;
        }

        /// <summary>모으는 턴의 종결 — 종결 프레임을 끝에 붙인다(그 뒤로 같은 턴의 프레임은 오지 않는다). failed(사용자가 끊었다 등 — 호출자 판정)면 턴을 통째로 버린다.
        /// 모으는 턴이 아니면 false.</summary>
        public bool Complete(string turnId, T endFrame, bool failed)
        {
            var e = Find(turnId);
            if (e == null) return false;
            if (failed) { _entries.Remove(e); return true; }
            e.Frames.Add(endFrame);
            e.TurnId = null;   // 완결 — 더는 이 턴의 프레임을 모으지 않는다(늦게 온 같은 turn_id는 평소 경로에서 낡은 것으로 걸러진다)
            return true;
        }

        /// <summary>미룬 말을 꺼낼 때인가 — 항목이 있고, idle이 IdleGraceSec 넘게 이어졌을 때. idle이 아니면 잰 시간을 지운다.</summary>
        public bool ShouldFlush(bool idle, float now)
        {
            if (!idle) { _idleSince = -1f; return false; }
            if (_idleSince < 0f) _idleSince = now;
            return _entries.Count > 0 && now - _idleSince >= IdleGraceSec;
        }

        /// <summary>가장 오래된 항목의 프레임을 꺼낸다(대기열에서 빠진다 — 그 턴의 남은 프레임은 평소 경로로 간다). 오래된 항목은 먼저 버린다.
        /// 꺼낼 것이 없으면 false.</summary>
        public bool TryTake(float now, out List<T> frames)
        {
            _entries.RemoveAll(e => now - e.At > MaxAgeSec);
            if (_entries.Count == 0) { frames = null; return false; }
            var first = _entries[0];
            _entries.RemoveAt(0);
            _idleSince = -1f;   // 꺼낸 말이 재생되는 동안은 한가하지 않다 — 다음 항목은 다시 여유를 둔 뒤
            frames = first.Frames;
            return true;
        }

        /// <summary>전부 버린다(연결 끊김).</summary>
        public void Clear()
        {
            _entries.Clear();
            _idleSince = -1f;
        }

        /// <summary>모으는 중인 턴 항목(완결 전) — 없거나 빈 값이면 null.</summary>
        Entry Find(string turnId)
        {
            if (string.IsNullOrEmpty(turnId)) return null;
            for (int i = 0; i < _entries.Count; i++)
                if (_entries[i].TurnId == turnId) return _entries[i];
            return null;
        }

        /// <summary>항목을 끝에 넣고, 상한을 넘으면 가장 오래된 것부터 버린다 → 버린 수.</summary>
        int Push(Entry e)
        {
            _entries.Add(e);
            int dropped = 0;
            while (_entries.Count > Capacity) { _entries.RemoveAt(0); dropped++; }
            return dropped;
        }
    }
}
