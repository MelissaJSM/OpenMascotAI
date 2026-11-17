// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/LogController.Deletion.cs
// LogController의 삭제 조각 — 우클릭 '대화 한 건 삭제'(DeletePrefabs, RightClickVariable 기준)와 툴바 [전체 삭제](AlertDisplay)가 같은 확인 카드
// (LogPanel/AllDeleteAlert)를 띄우고, 카드의 [삭제]/[취소](씬 영속 호출 DeleteAllLogs(bool))가 Layout/LogDeletePrompt 상태로 할 일을 정한다(C5).
// 서버는 로그와 함께 그 대화에서 추출한 기억도 지우므로(직접 적은 기억은 남는다) 두 문구 모두 그 사실을 알린다. 생성된 행 전부 제거(DeleteAllprefabs).
// 세 번째 모드 = 세션 삭제(2026-10-08) — 왼쪽 대화 목록의 '이 대화 삭제'도 같은 카드를 세션 문구로 띄우고, [삭제]는 LogController.Sessions의 DeleteSessionNow로 간다.
// 카드 머리는 연 버튼·메뉴 이름이고(LogDeletePrompt.Title), 카드는 불투명 판으로 보인다(ModalCardLook — 캐릭터 앱 C9).
// 실제 삭제는 LogRpcClient가 서버에 보내고, UI 제거는 ok 콜백(메인 스레드)에서 한다. 전체 삭제가 실패하면 말풍선 대사(그대로)에 더해 창 안 맨 아래에 이유 후보와
// 할 일을 적은 한 줄을 보인다(ShowDeleteAllFailedNotice — 글은 Layout/LogDeletePrompt.AllFailedLine, 스펙 2026-10-16 character-app-ui §5-2·§9-4, 캐릭터 앱 C6).
// EN: Deletion partial of LogController — the per-entry delete and "delete all" share one confirmation card (C5) whose answer
//     is routed through LogDeletePrompt, plus a session delete mode (2026-10-08); all texts warn that extracted memories are
//     deleted too. Server RPC first, UI removal only on the ok callback; a failed "delete all" also leaves an in-window line.
// ──────────────────────────────────────────────────────────────────────────────
using TMPro;
using UnityEngine;
using OpenMascotAI.Layout;
using OpenMascotAI.Server.Protocol;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.GUI.Log
{
    /// <summary>LogController의 로그 삭제 부분(partial).</summary>
    public partial class LogController
    {
        #region Deletion (로그 삭제)

        /// <summary>
        /// 우클릭 '대화 한 건 삭제' — 바로 지우지 않고 확인 카드(LogDeletePrompt.OneMessage — "여기서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요")를 띄운다(C5).
        /// 예전엔 확인 없이 즉시 지워, 대화 한 줄을 지웠는데 캐릭터가 기억하던 사실까지 사라졌다. 실제 삭제는 카드의 [삭제](DeleteAllLogs(true))가 한다.
        /// </summary>
        public void DeletePrefabs()
        {
            var logID = RightClickVariable.logID;
            var target = RightClickVariable.logObject;
            RightClickVariable.Reset();   // 메뉴 선택 상태는 바로 놓는다 — 대상은 확인 카드 상태가 들고 있다

            // 캐릭터가 답하는 중이면 카드를 열지 않고 안내만(점검 2026-11-17 K-1 — 세션 전환·이름 변경과 같은 가드). 예시 대화(-logsample)는 막지 않는다.
            if (!_sampleMode && RefuseIfServerBusy()) return;
            if (logID <= 0 || target == null || !_deletePrompt.BeginOne(logID)) return;
            _deleteTarget = target;
            ShowDeleteConfirm();
        }

        /// <summary>
        /// 확인 카드를 현재 모드(한 건/전체/세션)의 머리·문구로 띄운다 — 같은 카드를 세 경로가 함께 쓴다. 머리는 카드를 연 버튼·메뉴 이름(옛 프리팹 글 '알림' 대신 —
        /// 캐릭터 앱 C9), 딤은 불투명 판으로 보이게(GUI/Widgets/ModalCardLook — 설정 창 가운데 카드와 같다, 멱등).
        /// </summary>
        private void ShowDeleteConfirm()
        {
            if (alertDisplay == null) return;
            if (_deleteMessage == null)
            {
                var t = alertDisplay.transform.Find("Alert/Main/Text (TMP)");
                _deleteMessage = t != null ? t.GetComponent<TMP_Text>() : null;
            }
            if (_deleteTitle == null)
            {
                var h = alertDisplay.transform.Find("Alert/Head/Text (TMP)");
                _deleteTitle = h != null ? h.GetComponent<TMP_Text>() : null;
            }
            if (_deleteMessage != null) _deleteMessage.text = _deletePrompt.Message;
            if (_deleteTitle != null) _deleteTitle.text = _deletePrompt.Title;
            ModalCardLook.Apply(alertDisplay);
            alertDisplay.SetActive(true);
        }

        /// <summary>확인 카드를 응답 없이 닫는다(로그창 닫기) — 다음에 툴바로 열면 전체 삭제 문구로 시작한다.</summary>
        private void CancelDeleteConfirm()
        {
            _deletePrompt.Reset();
            _deleteTarget = null;
            if (alertDisplay != null && alertDisplay.activeSelf) alertDisplay.SetActive(false);
        }

        /// <summary>확인을 받은 한 건을 서버에서 지우고, 성공하면 그 행과 받아둔 목록에서 뺀다.</summary>
        private void DeleteOneNow(int logID, GameObject target)
        {
            if (logID <= 0) return;
            if (SampleBlocks("delete_log")) return;   // 예시 대화의 행은 서버에 없다(-logsample)
            // 카드를 열어 둔 사이 캐릭터가 답하기 시작했으면 보내지 않는다 — 서버는 그 턴 뒤에 지우는데 클라는 10초 뒤 실패로 알렸다(K-1).
            if (RefuseIfServerBusy()) return;
            _logRpc.DeleteLogData(logID, ok =>
            {
                if (ok)
                {
                    if (target != null) Destroy(target);
                    // 받아둔 목록에서도 제거 — '대화만 보기' 재그리기·log_added 중복 판정 기준이라 남겨 두면 되살아난다
                    _lastLogData?.RemoveAll(l => l.id == logID);
                    if (_lastLogData != null)
                        ShowEmptyHint(LogSearch.EmptyHint(IsServerConnected(), _lastLogData.Count, _query));
                }
                else
                {
                    _actionManager.ErrorCharacterAction(1003, false);
                }
            });
        }

        /// <summary>
        /// 확인 카드의 [삭제](true)/[취소](false) — 씬 버튼의 영속 호출이 부른다. 카드가 한 건 삭제로 열렸으면 그 한 건을, 왼쪽 목록의 '이 대화 삭제'로
        /// 열렸으면 그 세션을, 툴바 [전체 삭제]로 열렸으면 전체를 지운다(LogDeletePrompt가 판정, C5). 서버는 지운 대화에서 추출한 기억도 함께 지운다.
        /// </summary>
        public void DeleteAllLogs(bool confirm)
        {
            var target = _deleteTarget;
            _deleteTarget = null;
            var action = _deletePrompt.Answer(confirm);
            alertDisplay?.SetActive(false);
            if (action == LogDeleteAction.None) return;
            if (action == LogDeleteAction.DeleteOne)
            {
                DeleteOneNow(_deletePrompt.LastAnsweredId, target);
                return;
            }
            if (action == LogDeleteAction.DeleteSession)
            {
                DeleteSessionNow(_deletePrompt.LastAnsweredSessionId);   // 왼쪽 목록의 '이 대화 삭제'(LogController.Sessions)
                return;
            }
            if (action != LogDeleteAction.DeleteAll) return;   // 앞에서 처리하지 않은 모드가 전체 삭제로 흘러들지 않게
            if (SampleBlocks("delete_all")) return;   // 예시 대화로 그리는 중에는 실제 기록을 지우지 않는다(-logsample)
            // 카드를 열어 둔 사이 캐릭터가 답하기 시작했으면 보내지 않는다 — "지우지 못했어요" 뒤 턴이 끝나면 서버가 실제로 지웠다(K-1).
            if (RefuseIfServerBusy()) return;

            OpenMascotAI.GUI.Widgets.ContextMenu.Close(); // 삭제될 행을 가리키던 컨텍스트 메뉴 정리 (스테일 대상 방지)
            // memoryState(요약 상태) 리셋은 서버가 원자적으로 처리 — 클라이언트 측 후처리 없음
            _logRpc.AllDeleteLogData(ok =>
            {
                if (ok)
                {
                    DeleteAllprefabs();
                    _lastLogData?.Clear();
                    ShowEmptyHint(LogLiveView.EmptyHint(IsServerConnected(), 0));
                    _currentSessionId = 0;   // 서버가 세션을 전부 지우고 빈 세션 하나를 새로 만들었다 — 목록을 다시 읽는다
                    LoadSessions();
                }
                else
                {
                    _actionManager.ErrorCharacterAction(1004, false);   // 말풍선 대사는 그대로(공통 설계 §10)
                    ShowDeleteAllFailedNotice();
                }
            });
        }

        /// <summary>전체 삭제 실패 한 줄(창 안 맨 아래 — ChatRowBuilder.BuildHint 꼴). DeleteAllprefabs가 함께 지운다.</summary>
        private GameObject _deleteFailedNotice;

        /// <summary>
        /// 대화 기록 창 [전체 삭제]가 실패했을 때 창 안 맨 아래에 이유 후보와 할 일을 적은 한 줄을 보인다(스펙 §5-2·§9-4 — 서버 응답에는 ok만 있어 이유를 모른다; 사유 코드는
        /// 2단계). 경고 색, 두세 줄로 감겨도 잘리지 않게 높이는 글을 따른다(최소 48px — 빈 화면 안내와 같다). 다시 실패하면 새로 쓰고, 목록을 다시 읽으면
        /// (LoadFromServer → DeleteAllprefabs) 사라진다. 무인 미리보기(-confirmpreview logfail)도 부른다 — 만든 줄을 돌려준다(대화 목록이 없으면 null): 대화 목록은
        /// 사용자 데이터 표지라 글 쏟기가 건너뛰므로 미리보기가 이 줄의 글을 따로 모은다.
        /// </summary>
        public GameObject ShowDeleteAllFailedNotice()
        {
            if (_deleteFailedNotice != null)
            {
                Destroy(_deleteFailedNotice);
                _deleteFailedNotice = null;
            }
            if (chatContainer == null) return null;
            _deleteFailedNotice = ChatRowBuilder.BuildHint(chatContainer, LogDeletePrompt.AllFailedLine(OpenMascotAI.Intro.PanelScreens.Data), ChatFont());
            _deleteFailedNotice.name = "DeleteFailedNotice";
            if (_deleteFailedNotice.TryGetComponent(out UnityEngine.UI.LayoutElement le)) { le.minHeight = 48f; le.preferredHeight = -1f; }
            if (_deleteFailedNotice.TryGetComponent(out TMP_Text text)) text.color = UiTheme.Warning;
            _deleteFailedNotice.transform.SetAsLastSibling();
            PinScrollToBottom();
            return _deleteFailedNotice;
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
            _deleteFailedNotice = null;   // 전체 삭제 실패 한 줄도 마찬가지(캐릭터 앱 C6)
            _windowMarker = null;      // 대화 경계선도 마찬가지(C12)
            if (chatContainer == null) return;

            foreach (Transform child in chatContainer)
            {
                Destroy(child.gameObject);
            }
        }

        #endregion
    }
}
