using System;
using System.Collections.Generic;
using ProjectLucia.GUI;
using ProjectLucia.Status;
using UnityEngine;

namespace ProjectLucia.Server
{
    /// <summary>
    /// 클래스명은 씬 참조(GUID) 보존용 잔재입니다 — 실체는 서버 로그 RPC 프록시입니다.
    /// (2026-08-07 SQLite 전환 2단계: MySQL 직접 접근 제거, ServerClient의 WS RPC로 위임)
    /// </summary>
    // ReSharper disable once InconsistentNaming
    public class MySQLManager : MonoBehaviour
    {
        #region Private Fields (비공개 필드)

        private ServerClient _serverClient;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        private void Awake()
        {
            try
            {
                _serverClient = GameManager.Instance.ServerClient;
            }
            catch (Exception e)
            {
                // GameManager 미초기화 환경 방어. 가벼운 로그만 출력.
                Debug.Log($"[MySQLManager.Awake] 참고: {e.Message}");
            }
        }

        #endregion

        #region Log RPC Facade (로그 RPC 위임)

        /// <summary>
        /// 저장된 로그 데이터를 서버에 요청합니다. (limit=0이면 전체 조회)
        /// 응답은 메인 스레드에서 onResult로 전달되며, 미연결/타임아웃 시 빈 목록이 전달됩니다.
        /// </summary>
        public void InQuiryLogData(int limit, int offset, Action<List<LogData>> onResult)
        {
            if (_serverClient == null) { onResult?.Invoke(new List<LogData>()); return; }
            _serverClient.RequestLogQuery(limit, offset, onResult);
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

        #endregion
    }
}
