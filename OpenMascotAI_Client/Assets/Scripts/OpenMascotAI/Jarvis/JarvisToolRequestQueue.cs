// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisToolRequestQueue.cs
// 아직 시작하지 않은 tool_request 대기열(JarvisHost.Pump — 턴당 순차, 한 번에 하나). 받은 시각을 함께 들고, 꺼낼 때 서버가 이미 기다리기를 그만뒀을
// 요청(JarvisToolWait.IsStale)은 실행하지 않고 timeout 결과로 닫는다(K10 검토 1). 앞의 일(예약 루틴·긴 도구)이 서버 대기보다 길면 서버는 timeout으로
// 넘어가 모델이 "실패"라고 말하는데, 그 뒤에 쌓인 요청을 그대로 실행하면 실패라고 말한 동작이 턴 뒤에 실제로 일어난다(부록 S14 ①).
// 새 채팅·종료는 FailAll로 전부 닫는다. 메인스레드 전용(잠금 없음). 순수.
// EN: Pending tool_request queue that remembers when each request arrived and closes, instead of running, requests the server has
//     already stopped waiting for (timeout), so an action the model reported as failed never happens after the turn. Pure.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>tool_request 대기열 — 받은 시각과 함께 쌓고, 서버 대기를 넘긴 요청은 실행하지 않고 닫는다.</summary>
    public sealed class JarvisToolRequestQueue
    {
        /// <summary>서버 대기를 넘겨 닫은 요청의 오류 코드 — 서버 대기 timeout과 같은 말.</summary>
        public const string StaleError = "timeout";

        readonly Queue<(ToolRequestMsg req, Action<ToolResultPayload> done, float receivedAt)> _q
            = new Queue<(ToolRequestMsg, Action<ToolResultPayload>, float)>();

        /// <summary>대기 중인 요청 수.</summary>
        public int Count => _q.Count;

        /// <summary>요청을 받은 시각(now, 초 — 호스트는 Time.unscaledTime)과 함께 쌓는다.</summary>
        public void Add(ToolRequestMsg req, Action<ToolResultPayload> done, float now) => _q.Enqueue((req, done, now));

        /// <summary>
        /// 다음에 돌릴 요청을 꺼낸다 — 앞에서부터 서버 대기를 넘긴 요청은 timeout 결과로 닫고(done 호출, onStale(요청, 기다린 초)로 알림) 건너뛴다.
        /// 돌릴 요청이 있으면 true(그 done은 호출자가 실행 뒤 부른다), 다 닫았거나 비었으면 false.
        /// </summary>
        public bool TryTake(float now, JarvisSettings s, out ToolRequestMsg req, out Action<ToolResultPayload> done,
                            Action<ToolRequestMsg, float> onStale = null)
        {
            while (_q.Count > 0)
            {
                var (r, d, at) = _q.Dequeue();
                float waited = now - at;
                if (JarvisToolWait.IsStale(r, s, waited))
                {
                    Close(d, ToolResultPayload.Failure(r?.call_id, StaleError,
                        "앞의 작업이 길어져 서버가 기다리는 시간 안에 시작하지 못했어요. 실행하지 않았어요."));   // loc-ignore 도구 결과(LLM 전용)
                    try { onStale?.Invoke(r, waited); } catch (Exception) { }
                    continue;
                }
                req = r; done = d;
                return true;
            }
            req = null; done = null;
            return false;
        }

        /// <summary>대기 중인 요청을 전부 reason으로 닫는다(새 채팅 인터럽트·종료). 콜백이 던져도 나머지를 닫는다.</summary>
        public void FailAll(string reason)
        {
            while (_q.Count > 0)
            {
                var (r, d, _) = _q.Dequeue();
                Close(d, ToolResultPayload.Failure(r?.call_id, reason));
            }
        }

        /// <summary>결과 콜백 호출(던져도 무시).</summary>
        static void Close(Action<ToolResultPayload> done, ToolResultPayload result)
        {
            try { done?.Invoke(result); } catch (Exception) { }
        }
    }
}
