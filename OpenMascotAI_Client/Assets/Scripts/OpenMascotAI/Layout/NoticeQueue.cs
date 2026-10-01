// ──────────────────────────────────────────────────────────────────────────────
// Layout/NoticeQueue.cs
// "한 번만" 띄우는 안내 말풍선의 대기열(순수) — 캐릭터가 말하는 중이라 생략되면 RetrySec 뒤 다시 시도하고, 띄운 문구는 같은 실행
// 동안 다시 받지 않는다. GUI/Widgets/PendingNoticeRunner가 메인 씬에서 매 프레임 TryShowNext를 부른다(앱 폴더 쓰기 불가·버전 불일치·첫 실행 안내).
// 띄운 사실을 기록해야 하는 안내(첫 실행 안내, C14)는 Enqueue에 onShown을 넘긴다 — 실제로 띄웠을 때 한 번만 불린다.
// EN: Pure queue for one-time notices — retries a suppressed notice after RetrySec, shows one at a time, and never accepts a
//     text again once shown in this run. Drained every frame by the main-scene PendingNoticeRunner.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 한 번만 띄우는 안내 대기열(순수, 메인 스레드). 문구 자체가 키다 — 대기 중이거나 이미 띄운 문구는 다시 넣지 않는다.
    /// 시도 간격은 RetrySec: 생략(잠금·발화 중)된 뒤에도, 하나를 띄운 뒤에도 그만큼 기다린다(앞 말풍선을 곧바로 덮지 않게).
    /// </summary>
    public sealed class NoticeQueue
    {
        /// <summary>두 시도 사이의 최소 간격(초).</summary>
        public const float RetrySec = 4f;

        readonly List<string> _pending = new List<string>();
        readonly Dictionary<string, Action> _onShown = new Dictionary<string, Action>(StringComparer.Ordinal);   // 띄웠을 때 부를 콜백(선택)
        readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);   // 대기 중이거나 이미 띄운 문구
        float _lastTry = float.NegativeInfinity;

        /// <summary>띄울 문구가 남아 있는가.</summary>
        public bool HasPending => _pending.Count > 0;

        /// <summary>문구를 넣는다. 비었거나 대기 중·이미 띄운 문구면 false(그때 onShown은 버린다).
        /// onShown은 그 문구를 실제로 띄웠을 때 한 번 불린다 — 생략된 시도에서는 불리지 않는다.</summary>
        public bool Enqueue(string text, Action onShown = null)
        {
            if (string.IsNullOrWhiteSpace(text) || !_seen.Add(text)) return false;
            _pending.Add(text);
            if (onShown != null) _onShown[text] = onShown;
            return true;
        }

        /// <summary>같은 실행에서 여러 번 띄울 수 있는 안내를 넣는다(새 대화 시작 결과처럼 사용자가 다시 할 수 있는 동작의 결과) —
        /// 이미 대기 중인 같은 문구만 거르고, "한 번만" 기록(Enqueue)과는 섞이지 않는다. 비었으면 false.</summary>
        public bool EnqueueRepeatable(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || _pending.Contains(text)) return false;
            _pending.Add(text);
            return true;
        }

        /// <summary>
        /// 시도 간격이 지났으면 맨 앞 문구를 show로 띄워 본다(show가 true = 띄웠다). 띄웠으면 대기열에서 빼고 true.
        /// 생략됐으면(false) 남겨 두고 다음 간격 뒤에 다시 본다.
        /// </summary>
        public bool TryShowNext(float now, Func<string, bool> show)
        {
            if (_pending.Count == 0 || show == null || now - _lastTry < RetrySec) return false;
            _lastTry = now;
            var text = _pending[0];
            if (!show(text)) return false;
            _pending.RemoveAt(0);
            if (_onShown.TryGetValue(text, out var done))
            {
                _onShown.Remove(text);
                done();
            }
            return true;
        }
    }
}
