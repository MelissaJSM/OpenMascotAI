using UnityEngine;
// ReSharper disable InconsistentNaming

namespace OpenMascotAI.GUI.Log
{
    /// <summary>
    /// 로그 항목의 고유 ID를 관리하는 컴포넌트입니다.
    /// UI 프리팹 등에 부착되어 개별 로그를 식별하는 데 사용됩니다.
    /// </summary>
    public class LogID : MonoBehaviour
    {
        #region Fields & Properties (필드 및 속성)

        [Tooltip("이 로그 항목의 고유 식별 번호입니다.")]
        [SerializeField] private int logIDNumber;

        /// <summary>
        /// 로그 ID 번호를 가져오거나 설정합니다.
        /// </summary>
        public int LogIDNumber
        {
            get => logIDNumber;
            set => logIDNumber = value;
        }

        #endregion
    }

    #region Static Helpers (정적 도우미)

    /// <summary>
    /// 우클릭 이벤트 발생 시 선택된 로그의 정보를 임시 저장하는 정적 클래스입니다.
    /// </summary>
    public static class RightClickVariable
    {
        /// <summary>
        /// 우클릭된 로그 UI 게임 오브젝트
        /// </summary>
        public static GameObject logObject;

        /// <summary>
        /// 우클릭된 로그의 ID 번호
        /// </summary>
        public static int logID;
        
        public static void Reset()
        {
            logObject = null;
            logID = 0;
        }
    }

    #endregion
}
