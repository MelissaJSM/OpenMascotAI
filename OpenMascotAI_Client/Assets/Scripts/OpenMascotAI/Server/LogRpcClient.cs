// ──────────────────────────────────────────────────────────────────────────────
// Server/LogRpcClient.cs
// 로그창(LogController)이 쓰는 얇은 파사드 MonoBehaviour — ServerClient.LogRpc의 log_query/log_delete/log_delete_all과
// ServerClient.SessionRpc의 session_list/session_switch/session_rename/session_delete에 위임하고, ServerClient가 없으면
// (GameManager 미초기화) 실패값을 즉시 콜백한다. GameManager가 참조를 들고 있다. 메인 스레드.
// EN: Thin facade the log window calls; forwards to ServerClient's log RPC (log_query / log_delete / log_delete_all) and session
//     RPC (session_list / session_switch / session_rename / session_delete), and answers with failure values immediately when
//     no ServerClient is available. Main thread.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.GUI;
using UnityEngine;

namespace OpenMascotAI.Server
{
    /// <summary>
    /// 서버 로그 RPC 프록시입니다. 옛 이름 MySQLManager — .meta GUID를 유지해 개명(2026-09-17).
    /// (2026-08-07 SQLite 전환 2단계: MySQL 직접 접근 제거, ServerClient의 WS RPC로 위임)
    /// </summary>
    public class LogRpcClient : MonoBehaviour
    {
        #region Private Fields (비공개 필드)

        private ServerClient _serverClient;   // 실제 RPC를 수행하는 통신 허브 — null이면 모든 요청이 즉시 실패값 콜백

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager에서 ServerClient 참조를 얻는다. 없으면 로그만 남기고 null로 둔다.</summary>
        private void Awake()
        {
            try
            {
                _serverClient = GameManager.Instance.ServerClient;
            }
            catch (Exception e)
            {
                // GameManager 미초기화 환경 방어. 가벼운 로그만 출력.
                Debug.Log($"[LogRpcClient.Awake] 참고: {e.Message}");
            }
        }

        #endregion

        #region Log RPC Facade (로그 RPC 위임)

        /// <summary>
        /// 저장된 로그를 서버에 요청한다(limit=0이면 최신 2000건 — 서버 상한). query는 서버 log_query의 q(부분 일치, null·빈 문자열이면 전체, C12).
        /// 응답(LogQueryReply)에는 목록·잘림 여부·대화 경계(window_start_log_id, 구버전 서버면 null)·현재 세션 id(SessionId, 구버전 서버면 0)가
        /// 실려 메인 스레드에서 전달되며, 미연결/타임아웃이면 빈 응답이 전달된다.
        /// </summary>
        public void InQuiryLogData(int limit, int offset, string query, Action<LogQueryReply> onResult)
        {
            if (_serverClient == null) { onResult?.Invoke(new LogQueryReply()); return; }
            _serverClient.RequestLogQuery(limit, offset, query, onResult);
        }

        /// <summary>
        /// 특정 로그 1건 삭제를 서버에 요청합니다. 미연결/타임아웃 시 false가 전달됩니다.
        /// </summary>
        public void DeleteLogData(int logId, Action<bool> onDone)
        {
            if (_serverClient == null) { onDone?.Invoke(false); return; }
            _serverClient.RequestLogDelete(logId, onDone);
        }

        /// <summary>
        /// 모든 로그 삭제를 서버에 요청합니다. (요약 상태 리셋은 서버가 원자적으로 처리)
        /// 미연결/타임아웃 시 false가 전달됩니다.
        /// </summary>
        public void AllDeleteLogData(Action<bool> onDone)
        {
            if (_serverClient == null) { onDone?.Invoke(false); return; }
            _serverClient.RequestLogDeleteAll(onDone);
        }

        /// <summary>세션 목록을 요청한다(session_list). ServerClient가 없거나 미연결이면 NotConnected 응답(Ok=false)이 바로 전달된다.</summary>
        public void ListSessions(Action<SessionListReply> onResult)
        {
            if (_serverClient == null) { onResult?.Invoke(new SessionListReply { NotConnected = true }); return; }
            _serverClient.RequestSessionList(onResult);
        }

        /// <summary>현재 세션 전환을 요청한다(session_switch).</summary>
        public void SwitchSession(int sessionId, Action<SessionOpReply> onDone)
        {
            if (_serverClient == null) { onDone?.Invoke(new SessionOpReply { NotConnected = true }); return; }
            _serverClient.RequestSessionSwitch(sessionId, onDone);
        }

        /// <summary>세션 제목 변경을 요청한다(session_rename).</summary>
        public void RenameSession(int sessionId, string title, Action<SessionOpReply> onDone)
        {
            if (_serverClient == null) { onDone?.Invoke(new SessionOpReply { NotConnected = true }); return; }
            _serverClient.RequestSessionRename(sessionId, title, onDone);
        }

        /// <summary>세션 삭제를 요청한다(session_delete) — 로그와 거기서 추출한 기억까지 지워진다.</summary>
        public void DeleteSession(int sessionId, Action<SessionOpReply> onDone)
        {
            if (_serverClient == null) { onDone?.Invoke(new SessionOpReply { NotConnected = true }); return; }
            _serverClient.RequestSessionDelete(sessionId, onDone);
        }

        #endregion
    }
}
