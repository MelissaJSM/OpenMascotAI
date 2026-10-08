// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.SessionRpc.cs
// ServerClient의 대화 세션 RPC 조각(스펙 2026-10-08 chat-sessions §5-1·§6-2) — session_list/session_switch/session_rename/session_delete를
// request_id와 함께 보내고 *_result를 로그 RPC와 같은 RegisterPending(10초 타임아웃, 끊김 시 FlushPendingLogOps 일괄 실패)으로 짝지어
// SessionListReply/SessionOpReply로 콜백한다. LogRpcClient(로그창)가 메인 스레드에서 부른다. 콜백은 메인 스레드에서 정확히 한 번.
// EN: Session RPC partial — sends the four session ops with a request_id and correlates the *_result replies through the same
//     pending table (10 s timeout) as the log RPC; converts wire DTOs into reply models for the log window.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEngine;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 대화 세션 RPC 부분(partial).</summary>
    public partial class ServerClient
    {
        #region Session RPC (대화 세션 원격 호출)

        /// <summary>세션 목록을 요청한다(session_list). 미연결이면 빈 응답(Ok=false, TimedOut=false)을 바로 콜백한다.</summary>
        public void RequestSessionList(Action<SessionListReply> onResult)
        {
            if (!IsOpen)
            {
                DebugLog.Verbose("Server not connected. session_list ignored.");
                onResult?.Invoke(new SessionListReply());
                return;
            }
            var rid = Guid.NewGuid().ToString("N");
            RegisterPending(rid,
                json =>
                {
                    var res = JsonUtility.FromJson<SessionListResult>(json);
                    var reply = new SessionListReply
                    {
                        Ok = res != null && res.ok,
                        CurrentSessionId = res?.current_session_id ?? 0,
                        Error = res?.error,
                    };
                    if (res?.sessions != null)
                        foreach (var s in res.sessions)
                            if (s != null) reply.Sessions.Add(ToEntry(s));
                    onResult?.Invoke(reply);
                },
                onTimeout: () => onResult?.Invoke(new SessionListReply { TimedOut = true }));
            SendJson(new Packet<SessionListPayload> { op = "session_list", data = new SessionListPayload { request_id = rid } });
        }

        /// <summary>현재 세션을 바꾼다(session_switch) — 다음 턴부터 그 세션의 히스토리를 읽는다.</summary>
        public void RequestSessionSwitch(int sessionId, Action<SessionOpReply> onDone)
        {
            if (!SendSessionOp("session_switch", onDone, out var rid)) return;
            SendJson(new Packet<SessionSwitchPayload> { op = "session_switch", data = new SessionSwitchPayload { request_id = rid, session_id = sessionId } });
        }

        /// <summary>세션 제목을 바꾼다(session_rename, 1~40자 — 정제는 서버가).</summary>
        public void RequestSessionRename(int sessionId, string title, Action<SessionOpReply> onDone)
        {
            if (!SendSessionOp("session_rename", onDone, out var rid)) return;
            SendJson(new Packet<SessionRenamePayload> { op = "session_rename", data = new SessionRenamePayload { request_id = rid, session_id = sessionId, title = title ?? "" } });
        }

        /// <summary>세션을 지운다(session_delete) — 그 세션의 로그와 거기서 추출한 기억까지.</summary>
        public void RequestSessionDelete(int sessionId, Action<SessionOpReply> onDone)
        {
            if (!SendSessionOp("session_delete", onDone, out var rid)) return;
            SendJson(new Packet<SessionDeletePayload> { op = "session_delete", data = new SessionDeletePayload { request_id = rid, session_id = sessionId } });
        }

        /// <summary>세 op 공통 — 미연결이면 빈 응답을 콜백하고 false, 아니면 pending을 등록하고 request_id를 돌려준다.</summary>
        private bool SendSessionOp(string op, Action<SessionOpReply> onDone, out string rid)
        {
            rid = null;
            if (!IsOpen)
            {
                DebugLog.Verbose("Server not connected. " + op + " ignored.");
                onDone?.Invoke(new SessionOpReply());
                return false;
            }
            rid = Guid.NewGuid().ToString("N");
            RegisterPending(rid,
                json =>
                {
                    var res = JsonUtility.FromJson<SessionOpResult>(json);
                    onDone?.Invoke(new SessionOpReply
                    {
                        Ok = res != null && res.ok,
                        SessionId = res?.session_id ?? 0,
                        Title = res?.title,
                        CurrentSessionId = res?.current_session_id ?? 0,
                        Error = res?.error,
                    });
                },
                onTimeout: () => onDone?.Invoke(new SessionOpReply { TimedOut = true }));
            return true;
        }

        /// <summary>와이어 DTO → 순수 모델.</summary>
        private static SessionEntry ToEntry(SessionData d)
            => new SessionEntry { Id = d.id, Title = d.title ?? "", CreatedAt = d.created_at ?? "", UpdatedAt = d.updated_at ?? "", Count = d.count };

        #endregion
    }
}
