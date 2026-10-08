// ──────────────────────────────────────────────────────────────────────────────
// Server/SessionReply.cs
// 세션 RPC(ServerClient.SessionRpc)가 로그창에 넘기는 응답 모델 — 와이어 DTO(WirePayloads.SessionListResult/SessionOpResult)를 순수 모델
// (Server.Protocol.SessionEntry)로 옮기고, 타임아웃·끊김(TimedOut)·서버 실패(Ok=false)·보내기 전 미연결(NotConnected)을 가른다.
// 미연결이면 NotConnected=true인 합성 응답(서버 답이 아니다).
// EN: Reply models handed to the log window by the session RPC partial — converted from the wire DTOs, distinguishing a
//     timeout/disconnect (TimedOut), a server-side failure (Ok=false) and "never sent, no connection" (NotConnected, a
//     synthesized reply, not a server answer). Main thread.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server
{
    /// <summary>session_list 응답 — Sessions는 비어 있을 수 있지만 null은 아니다.</summary>
    public sealed class SessionListReply
    {
        /// <summary>서버가 ok=true로 답했다.</summary>
        public bool Ok;
        /// <summary>응답 없이 10초가 지났거나 그사이 연결이 끊겼다(미연결 즉시 실패는 false — NotConnected).</summary>
        public bool TimedOut;
        /// <summary>보내기 전에 연결이 없었다(합성 응답 — 서버 답이 아니다).</summary>
        public bool NotConnected;
        /// <summary>현재 세션 id(실패면 0).</summary>
        public int CurrentSessionId;
        /// <summary>세션 목록(서버 순서 그대로 — 정렬은 SessionListView.Sort).</summary>
        public List<SessionEntry> Sessions = new List<SessionEntry>();
        /// <summary>실패 사유(서버 error) — 성공이면 null 또는 빈 문자열(JsonUtility), IsNullOrEmpty로 판정.</summary>
        public string Error;
    }

    /// <summary>session_switch/rename/delete 응답 — op마다 뜻 있는 필드만 채워진다(나머지 0/null).</summary>
    public sealed class SessionOpReply
    {
        /// <summary>서버가 ok=true로 답했다.</summary>
        public bool Ok;
        /// <summary>응답 없이 10초가 지났거나 그사이 연결이 끊겼다(미연결 즉시 실패는 false — NotConnected).</summary>
        public bool TimedOut;
        /// <summary>보내기 전에 연결이 없었다(합성 응답 — 서버 답이 아니다).</summary>
        public bool NotConnected;
        /// <summary>switch: 전환된 세션 id.</summary>
        public int SessionId;
        /// <summary>rename: 서버가 정제해 저장한 제목.</summary>
        public string Title;
        /// <summary>delete: 지운 뒤의 현재 세션 id(현재였으면 새 현재).</summary>
        public int CurrentSessionId;
        /// <summary>실패 사유(서버 error) — 성공이면 null 또는 빈 문자열(JsonUtility), IsNullOrEmpty로 판정.</summary>
        public string Error;
    }
}
