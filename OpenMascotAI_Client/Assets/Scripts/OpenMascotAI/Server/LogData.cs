// ──────────────────────────────────────────────────────────────────────────────
// Server/LogData.cs
// 대화 로그 1행 DTO — 서버 SQLite 로그 테이블과 1:1(log_query_result.logs[]·log_added.log). LogRpcClient/ServerClient.LogRpc가
// 받아 로그창(LogController)이 그린다. user가 "System:BackgroundEvent"면 선톡 턴(ChatLogFilter).
// EN: One conversation-log row as sent by the server (log_query_result.logs / log_added.log); rendered by the log window.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
// ReSharper disable InconsistentNaming

namespace OpenMascotAI.Server
{
    #region Data Structures (데이터 구조)

    /// <summary>
    /// 개별 대화 로그의 데이터를 담는 클래스입니다.
    /// 사용자 입력, AI 응답, 감정 상태, 시간 정보 등을 포함합니다.
    /// </summary>
    [Serializable]
    public class LogData
    {
        /// <summary>
        /// 로그의 고유 ID (데이터베이스 Primary Key 등)
        /// </summary>
        public int id;

        /// <summary>
        /// 사용자가 입력한 대화 내용
        /// </summary>
        public string user;

        /// <summary>
        /// AI(Assistant)가 응답한 대화 내용
        /// </summary>
        public string assistant;

        /// <summary>
        /// 당시 AI의 감정 상태
        /// </summary>
        public string emotion;

        /// <summary>
        /// 사용자가 대화를 입력한 시간
        /// </summary>
        public string userTime;

        /// <summary>
        /// AI가 응답한 시간
        /// </summary>
        public string assistantTime;

        /// <summary>이 행이 속한 대화 세션 id(스펙 2026-10-08 §5-1 — log_query_result.logs[]·log_added.log). 구버전 서버는 키가 없어 0.</summary>
        public int session_id;
    }

    /// <summary>
    /// log_query 응답 한 번(C12) — 행 목록·상한 잘림 여부·대화 경계 log id(선택, 구버전 서버는 null). LogRpcClient가 로그창에 넘긴다.
    /// 타임아웃·끊김이면 빈 목록·false·null에 TimedOut=true, 보내기 전 미연결이면 같은 빈 응답에 TimedOut=false.
    /// </summary>
    public sealed class LogQueryReply
    {
        /// <summary>행 목록(최신 LOG_QUERY_MAX_ROWS 안). 비어 있을 수 있지만 null은 아니다.</summary>
        public List<LogData> Logs = new List<LogData>();
        /// <summary>서버가 상한에 걸려 잘라 보냈는가.</summary>
        public bool Truncated;
        /// <summary>대화 경계 log id(그 다음 행부터 캐릭터가 기억하는 대화) — window_start_log_id, 없으면 null.</summary>
        public int? WindowStart;
        /// <summary>이 목록의 대화 세션 id(log_query_result.session_id). 구버전 서버·실패면 0.</summary>
        public int SessionId;
        /// <summary>응답 없이 10초가 지났거나 끊겼다(합성 응답 — 구버전 판정에 쓰지 않는다).</summary>
        public bool TimedOut;
    }

    // ServerSettingData 클래스는 MySQL 직접 접근 제거(2026-08-07)로 참조가 0건이 되어 삭제됨

    #endregion
}
