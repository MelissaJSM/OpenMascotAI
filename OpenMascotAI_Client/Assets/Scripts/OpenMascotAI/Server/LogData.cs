// ──────────────────────────────────────────────────────────────────────────────
// Server/LogData.cs
// 대화 로그 1행 DTO — 서버 SQLite 로그 테이블과 1:1(log_query_result.logs[]·log_added.log). LogRpcClient/ServerClient.LogRpc가
// 받아 로그창(LogController)이 그린다. user가 "System:BackgroundEvent"면 선톡 턴(ChatLogFilter).
// EN: One conversation-log row as sent by the server (log_query_result.logs / log_added.log); rendered by the log window.
// ──────────────────────────────────────────────────────────────────────────────
using System;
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
    }

    // ServerSettingData 클래스는 MySQL 직접 접근 제거(2026-08-07)로 참조가 0건이 되어 삭제됨

    #endregion
}
