// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/LogController.Deletion.cs
// LogController의 삭제 조각 — 우클릭 '대화 삭제'(DeletePrefabs, RightClickVariable 기준)·전체 삭제 확인(DeleteAllLogs)·
// 생성된 행 전부 제거(DeleteAllprefabs). 실제 삭제는 LogRpcClient가 서버에 보내고, UI 제거는 ok 콜백(메인 스레드)에서 한다.
// EN: Deletion partial of LogController — single-entry delete from the context menu, delete-all confirmation,
//     and clearing every generated row. Server RPC first, UI removal only on the ok callback.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using OpenMascotAI.Server.Protocol;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.GUI.Log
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

            _logRpc.DeleteLogData(logID, ok =>
            {
                if (ok)
                {
                    Destroy(target);
                    // 받아둔 목록에서도 제거 — '대화만 보기' 재그리기·log_added 중복 판정 기준이라 남겨 두면 되살아난다
                    _lastLogData?.RemoveAll(l => l.id == logID);
                    if (_lastLogData != null)
                        ShowEmptyHint(LogLiveView.EmptyHint(IsServerConnected(), _lastLogData.Count));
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

            OpenMascotAI.GUI.Widgets.ContextMenu.Close(); // 삭제될 행을 가리키던 컨텍스트 메뉴 정리 (스테일 대상 방지)
            // memoryState(요약 상태) 리셋은 서버가 원자적으로 처리 — 클라이언트 측 후처리 없음
            _logRpc.AllDeleteLogData(ok =>
            {
                if (ok)
                {
                    DeleteAllprefabs();
                    _lastLogData?.Clear();
                    ShowEmptyHint(LogLiveView.EmptyHint(IsServerConnected(), 0));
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

            _emptyHint = null;         // 안내 행도 chatContainer 자식이라 아래에서 함께 지워진다
            _truncatedNotice = null;   // "최근 N건만 표시" 안내도 마찬가지
            if (chatContainer == null) return;

            foreach (Transform child in chatContainer)
            {
                Destroy(child.gameObject);
            }
        }

        #endregion
    }
}
