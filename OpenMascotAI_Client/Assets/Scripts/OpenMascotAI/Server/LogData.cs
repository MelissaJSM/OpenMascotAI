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

        /// <summary>
        /// 피드백이 존재하는지 여부
        /// </summary>
        public bool isFeedback;

        /// <summary>
        /// 학습이 완료되었는지 여부 (학습 완료 시 수정/삭제 제한 등에 사용 가능)
        /// </summary>
        public bool isLearning;

        /// <summary>
        /// 사용자가 남긴 피드백 데이터 내용
        /// </summary>
        public string feedbackData;
    }

    // ServerSettingData 클래스는 MySQL 직접 접근 제거(2026-08-07)로 참조가 0건이 되어 삭제됨

    #endregion
}
