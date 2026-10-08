// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.LogRpc.cs
// ServerClient의 로그 RPC 조각 — 요청 op log_query(검색어 q 선택, C12)/log_delete/log_delete_all을 request_id와 함께 보내고, 응답 op
// log_query_result/log_delete_result/log_delete_all_result를 request_id로 짝지어 콜백한다(10초 타임아웃, 끊김 시 일괄 실패).
// LogRpcClient(로그창)가 Request* 공개 메서드를 메인 스레드에서 부른다. 세션 RPC(ServerClient.SessionRpc)도 같은 RegisterPending·
// ResolvePending·FlushPendingLogOps 표를 쓴다(log_query·세션 op는 타임아웃·끊김이면 TimedOut 응답).
// 스레드: ResolvePending은 수신 루프에서 불려 lock(_pendingLogOps)으로 표를 만지고 실행은 _main 큐로 넘긴다.
// 콜백은 항상 메인 스레드에서 정확히 한 번(성공·타임아웃·끊김 중 하나) 실행된다.
// EN: Log RPC partial: sends log_query/log_delete/log_delete_all with a request_id and correlates the *_result
//     replies back to callbacks with a 10 s timeout. The session RPC partial shares the same pending table. ResolvePending
//     runs on the receive loop under a lock; callbacks always fire exactly once on the main thread.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 로그 RPC(log_query/log_delete/log_delete_all 요청-응답 상관·타임아웃) 부분(partial).</summary>
    public partial class ServerClient
    {
        #region Log RPC (로그 원격 호출)

        /// <summary>
        /// 서버에 로그 목록을 요청한다(limit=0이면 최신 2000건 — 서버 상한, offset=0이면 처음부터). 응답의 truncated는 서버가 상한에 걸려
        /// 잘라 보냈는지(구버전 서버는 항상 false), 응답의 session_id는 이 목록이 속한 현재 세션(구버전 0).
        /// query는 서버 log_query의 선택 필드 q(부분 일치, 비면 전체 — C12). 응답의 선택 필드 window_start_log_id(대화 경계)는
        /// JsonUtility가 없음과 null을 가르지 못해 원문 JSON에서 따로 읽는다(LogWindowMarker.ParseWindowStart). 구버전 서버는 q를 무시하고 경계를 보내지 않는다 —
        /// 검색 결과 거르기는 로그창이 같은 규칙(LogSearch.Matches)으로 한 번 더 한다. 콜백은 메인 스레드에서 정확히 한 번(타임아웃·끊김이면 TimedOut=true인
        /// 빈 응답 — 로그창의 구버전 판정은 이것을 서버 답으로 치지 않는다, 보내기 전 미연결이면 TimedOut=false인 빈 응답).
        /// </summary>
        public void RequestLogQuery(int limit, int offset, string query, Action<LogQueryReply> onResult)
        {
            if (!IsOpen)
            {
                DebugLog.Verbose("Server not connected. Log query ignored.");
                onResult?.Invoke(new LogQueryReply());
                return;
            }

            var rid = Guid.NewGuid().ToString("N");
            RegisterPending(rid,
                json =>
                {
                    var res = JsonUtility.FromJson<LogQueryResult>(json);
                    onResult?.Invoke(new LogQueryReply
                    {
                        Logs = res?.logs ?? new List<LogData>(),
                        Truncated = res?.truncated ?? false,
                        WindowStart = LogWindowMarker.ParseWindowStart(json),
                        SessionId = res?.session_id ?? 0,
                    });
                },
                onTimeout: () => onResult?.Invoke(new LogQueryReply { TimedOut = true }));
            SendJson(new Packet<LogQueryPayload>
            {
                op = "log_query",
                data = new LogQueryPayload { request_id = rid, limit = limit, offset = offset, q = query ?? "" }
            });
        }

        /// <summary>
        /// 서버에 로그 1건 삭제를 요청합니다. 타임아웃/연결 끊김 시 false가 전달됩니다.
        /// </summary>
        public void RequestLogDelete(int logId, Action<bool> onDone)
        {
            if (!IsOpen)
            {
                DebugLog.Verbose("Server not connected. Log delete ignored.");
                onDone?.Invoke(false);
                return;
            }

            var rid = Guid.NewGuid().ToString("N");
            RegisterPending(rid,
                json =>
                {
                    var res = JsonUtility.FromJson<LogOpResult>(json);
                    onDone?.Invoke(res is { ok: true });
                },
                onTimeout: () => onDone?.Invoke(false));
            SendJson(new Packet<LogDeletePayload>
            {
                op = "log_delete",
                data = new LogDeletePayload { request_id = rid, log_id = logId }
            });
        }

        /// <summary>
        /// 서버에 로그 전체 삭제를 요청합니다. 타임아웃/연결 끊김 시 false가 전달됩니다.
        /// </summary>
        public void RequestLogDeleteAll(Action<bool> onDone)
        {
            if (!IsOpen)
            {
                DebugLog.Verbose("Server not connected. Log delete-all ignored.");
                onDone?.Invoke(false);
                return;
            }

            var rid = Guid.NewGuid().ToString("N");
            RegisterPending(rid,
                json =>
                {
                    var res = JsonUtility.FromJson<LogOpResult>(json);
                    onDone?.Invoke(res is { ok: true });
                },
                onTimeout: () => onDone?.Invoke(false));
            SendJson(new Packet<LogDeleteAllPayload>
            {
                op = "log_delete_all",
                data = new LogDeleteAllPayload { request_id = rid }
            });
        }

        /// <summary>
        /// pending 등록 + 타임아웃 코루틴 시작. (공개 RPC는 메인 스레드에서 호출된다고 가정 — 코루틴 시작 안전)
        /// </summary>
        private void RegisterPending(string rid, Action<string> onJson, Action onTimeout)
        {
            lock (_pendingLogOps)
            {
                _pendingLogOps[rid] = onJson;
                _pendingLogTimeouts[rid] = onTimeout;
            }
            StartCoroutine(LogOpTimeoutRoutine(rid));
        }

        /// <summary>
        /// LogOpTimeoutSec 경과 후에도 응답이 없으면 pending을 제거하고 타임아웃 콜백을 실행합니다.
        /// (응답이 먼저 도착했다면 pending에서 이미 제거되어 있으므로 자가 확인 후 조용히 종료)
        /// </summary>
        private IEnumerator LogOpTimeoutRoutine(string rid)
        {
            yield return new WaitForSeconds(LogOpTimeoutSec);

            Action onTimeout;
            lock (_pendingLogOps)
            {
                if (!_pendingLogTimeouts.TryGetValue(rid, out onTimeout)) yield break;
                _pendingLogOps.Remove(rid);
                _pendingLogTimeouts.Remove(rid);
            }

            DebugLog.Verbose($"[LogRPC] 응답 타임아웃 ({rid})");
            onTimeout?.Invoke(); // 코루틴은 메인 스레드에서 실행되므로 직접 호출해도 안전
        }

        /// <summary>
        /// 수신 스레드에서 호출: request_id로 pending 콜백을 찾아 메인 스레드 큐(_main)로 실행을 넘깁니다.
        /// </summary>
        private void ResolvePending(string json)
        {
            var rid = WsOpParser.QuickRequestId(json);
            if (string.IsNullOrEmpty(rid)) return;

            Action<string> onJson;
            lock (_pendingLogOps)
            {
                if (!_pendingLogOps.TryGetValue(rid, out onJson)) return; // 타임아웃으로 이미 제거된 늦은 응답
                _pendingLogOps.Remove(rid);
                _pendingLogTimeouts.Remove(rid);
            }

            _main.Enqueue(() => onJson(json));
        }

        /// <summary>
        /// 연결 종료/재연결 시 pending 전부를 타임아웃 콜백(빈 목록/false)으로 실패 처리합니다. 세션 op도 같은 표를 쓴다(TimedOut 응답).
        /// </summary>
        private void FlushPendingLogOps()
        {
            List<Action> timeouts;
            lock (_pendingLogOps)
            {
                if (_pendingLogTimeouts.Count == 0) return;
                timeouts = new List<Action>(_pendingLogTimeouts.Values);
                _pendingLogOps.Clear();
                _pendingLogTimeouts.Clear();
            }

            foreach (var onTimeout in timeouts)
            {
                var cb = onTimeout;
                _main.Enqueue(() => cb?.Invoke());
            }
        }

        #endregion
    }
}
