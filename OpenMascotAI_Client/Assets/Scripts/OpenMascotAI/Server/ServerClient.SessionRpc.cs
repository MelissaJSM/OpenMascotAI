// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.SessionRpc.cs
// ServerClient의 대화 세션 RPC 조각(스펙 2026-10-08 chat-sessions §5-1·§6-2) — session_list/session_switch/session_rename/session_delete를
// request_id와 함께 보내고 *_result를 로그 RPC와 같은 RegisterPending(10초 타임아웃, 끊김 시 FlushPendingLogOps 일괄 실패)으로 짝지어
// SessionListReply/SessionOpReply로 콜백한다. LogRpcClient(로그창)가 메인 스레드에서 부른다. 콜백은 메인 스레드에서 정확히 한 번 —
// 서버 답(ok 여부)·응답 해석 실패(Ok=false)·타임아웃/끊김(TimedOut)·보내기 전 미연결(NotConnected) 중 하나로 불린다.
// EN: Session RPC partial — sends the four session ops with a request_id and correlates the *_result replies through the same
//     pending table (10 s timeout) as the log RPC; converts wire DTOs into reply models for the log window. The callback fires
//     exactly once: server answer (a parse failure counts as Ok=false), TimedOut (timeout/disconnect), or NotConnected (never sent).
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

        /// <summary>세션 목록을 요청한다(session_list). 미연결이면 NotConnected 응답(Ok=false, TimedOut=false)을 바로 콜백한다.</summary>
        public void RequestSessionList(Action<SessionListReply> onResult)
        {
            if (!IsOpen)
            {
                DebugLog.Verbose("Server not connected. session_list ignored.");
                onResult?.Invoke(new SessionListReply { NotConnected = true });
                return;
            }
            var rid = Guid.NewGuid().ToString("N");
            RegisterPending(rid,
                json =>
                {
                    // 해석이 던지면 _main 드레인이 예외를 삼켜 콜백이 영영 안 불린다(타임아웃 엔트리도 이미 제거됨) — res=null로 두고 Ok=false 응답으로 이어 간다.
                    SessionListResult res;
                    try { res = JsonUtility.FromJson<SessionListResult>(json); }
                    catch (Exception e) { DebugLog.Verbose("[SessionRPC] 응답 해석 실패: " + e.Message); res = null; }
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

        /// <summary>세션 제목을 바꾼다(session_rename, 1~40자 — 정제는 서버가). 빈 제목(과 40자 초과)은 서버가 거부 → Ok=false(호출부가 미리 거른다).</summary>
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

        /// <summary>세 op 공통 — 미연결이면 NotConnected 응답을 콜백하고 false, 아니면 pending을 등록하고 request_id를 돌려준다.</summary>
        private bool SendSessionOp(string op, Action<SessionOpReply> onDone, out string rid)
        {
            rid = null;
            if (!IsOpen)
            {
                DebugLog.Verbose("Server not connected. " + op + " ignored.");
                onDone?.Invoke(new SessionOpReply { NotConnected = true });
                return false;
            }
            rid = Guid.NewGuid().ToString("N");
            RegisterPending(rid,
                json =>
                {
                    // 해석이 던지면 _main 드레인이 예외를 삼켜 콜백이 영영 안 불린다(타임아웃 엔트리도 이미 제거됨) — res=null로 두고 Ok=false 응답으로 이어 간다.
                    SessionOpResult res;
                    try { res = JsonUtility.FromJson<SessionOpResult>(json); }
                    catch (Exception e) { DebugLog.Verbose("[SessionRPC] 응답 해석 실패: " + e.Message); res = null; }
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
