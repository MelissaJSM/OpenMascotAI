using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.GUI
{
    /// <summary>LogController의 피드백/삭제 부분(partial).</summary>
    public partial class LogController
    {
        #region Feedback & Deletion (피드백 및 삭제)

        /// <summary>
        /// 피드백을 서버로 전송하고 UI 및 DB를 갱신합니다.
        /// </summary>
        public void FeedbackPrefabs(TMP_InputField input)
        {
            if (input == null) { EndRightAlertPanel(); return; }

            var logID = RightClickVariable.logID;
            var logGo = RightClickVariable.logObject;
            var feedbackText = input.text ?? string.Empty;

            if (logID <= 0 || logGo == null)
            {
                DebugLog.Verbose("피드백 대상이 올바르지 않습니다.");
                EndRightAlertPanel();
                return;
            }

            // 서버 전송
            _serverClient.SendFeedbackToServer(feedbackText, logID, (serverResponse) =>
            {
                if (string.IsNullOrEmpty(serverResponse))
                {
                    DebugLog.Verbose("❌ 서버 응답 실패");
                    EndRightAlertPanel();
                    return;
                }

                try
                {
                    string filtered = serverResponse;

                    // DB 업데이트는 서버가 feedback_result 시점에 직접 수행 — 클라이언트는 UI 갱신만 담당
                    // UI 즉시 반영 — [4차 F4] 코드 생성 행: 어시스턴트 ChatRow 참조로
                    // 본문 교체 + MarkFeedback(틴트·마커·재피드백 차단). 텍스트 길이가
                    // 변하므로 레이아웃 재계산을 명시 요청(ChatRow가 preferredHeight 재실측).
                    ChatRow assistantRow = null;
                    foreach (var row in logGo.GetComponentsInChildren<ChatRow>())
                    {
                        if (row.IsUser) continue;
                        assistantRow = row;
                        break;
                    }
                    if (assistantRow != null)
                    {
                        if (assistantRow.Text != null) assistantRow.Text.text = filtered;
                        ChatRowBuilder.MarkFeedback(assistantRow.gameObject);
                        LayoutRebuilder.MarkLayoutForRebuild((RectTransform)assistantRow.transform);
                    }
                    else DebugLog.Verbose("[LogController] 피드백 대상 어시스턴트 행 미발견 — UI 갱신 생략");
                }
                catch (Exception e)
                {
                    Debug.LogError($"피드백 처리 중 오류: {e.Message}");
                    _actionManager.ErrorCharacterAction(900, false);
                }
                finally
                {
                    RightClickVariable.Reset();
                    EndRightAlertPanel();
                }
            });
        }

        /// <summary>
        /// 선택된 로그를 삭제합니다.
        /// </summary>
        public void DeletePrefabs()
        {
            var logID = RightClickVariable.logID;
            var target = RightClickVariable.logObject;

            if (logID <= 0 || target == null)
            {
                EndRightAlertPanel();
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
            EndRightAlertPanel();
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
