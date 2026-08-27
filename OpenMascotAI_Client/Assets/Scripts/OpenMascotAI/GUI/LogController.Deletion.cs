using UnityEngine;

namespace OpenMascotAI.GUI
{
    /// <summary>LogController의 로그 삭제 부분(partial).</summary>
    public partial class LogController
    {
        #region Deletion (로그 삭제)

        /// <summary>
        /// 선택된 로그를 삭제합니다.
        /// </summary>
        public void DeletePrefabs()
        {
            var logID = RightClickVariable.logID;
            var target = RightClickVariable.logObject;

            if (logID <= 0 || target == null)
            {
                RightClickVariable.Reset();
                return;
            }

            _mySQLManager.DeleteLogData(logID, ok =>
            {
                if (ok)
                {
                    Destroy(target);
                }
                else
                {
                    _actionManager.ErrorCharacterAction(1003, false);
                }
            });

            // 메뉴 닫기/선택 해제는 삭제 응답과 의도적으로 분리 — 메뉴는 즉시 닫고, 실제 UI 제거는 서버 ok 콜백에서 수행
            RightClickVariable.Reset();
        }

        /// <summary>
        /// 모든 로그를 삭제합니다.
        /// </summary>
        public void DeleteAllLogs(bool confirm)
        {
            if (!confirm) { alertDisplay?.SetActive(false); return; }

            ContextMenu.Close(); // 삭제될 행을 가리키던 컨텍스트 메뉴 정리 (스테일 대상 방지)
            // memoryState(요약 상태) 리셋은 서버가 원자적으로 처리 — 클라이언트 측 후처리 없음
            _mySQLManager.AllDeleteLogData(ok =>
            {
                if (ok)
                {
                    DeleteAllprefabs();
                }
                else
                {
                    _actionManager.ErrorCharacterAction(1004, false);
                }
            });
            alertDisplay?.SetActive(false);
        }

        /// <summary>
        /// 생성된 모든 로그 아이템 프리팹을 제거합니다.
        /// </summary>
        public void DeleteAllprefabs()
        {
            if (_createPrefabsCoroutine != null)
            {
                StopCoroutine(_createPrefabsCoroutine);
                _createPrefabsCoroutine = null;
            }

            if (chatContainer == null) return;

            foreach (Transform child in chatContainer)
            {
                Destroy(child.gameObject);
            }
        }

        #endregion
    }
}
