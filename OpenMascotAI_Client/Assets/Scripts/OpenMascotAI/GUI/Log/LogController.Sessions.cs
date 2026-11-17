// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/LogController.Sessions.cs
// LogController의 대화 세션 조각(스펙 2026-10-08 chat-sessions §6-2) — 로그 창 왼쪽 패널(LogPanel/SessionPane, LogSessionPaneBaker가 굽고
// UiRuntimeBootstrap.WireLogWindow가 BindSessionPane으로 넘긴다)의 목록 읽기(LoadSessions)·행 그리기·전환(SwitchSession)·"+ 새 대화"
// (BeginNewConversationFromPane — 트레이와 같은 흐름 NewConversationRequest.Preflight·Send, C5·C6 검토 후속 M8)·우클릭 메뉴(이름 바꾸기 = 검색 칸 복제 입력칸, 이 대화 삭제 =
// 기존 확인 카드의 세션 모드)·log_added 푸시 반영(행 맨 위로·건수)·구버전 서버 판정(SessionSupportProbe — log_query_result 뒤 2초 안에
// session_list_result가 없으면 안내 한 줄 + 새 대화 버튼 숨김)·요청 중 패널 잠금(CanvasGroup.interactable). 순수 규칙은 Server.Protocol.SessionListView.
// 짝 파일: LogController(열기/닫기·우클릭·Enter 폴링)·.Live(로그 응답에서 세션 id·푸시 필터)·.Deletion(확인 카드 응답).
// EN: Session partial of the log window — binds the baked left pane, lists/switches/creates/renames/deletes sessions over the session RPC,
//     mirrors log_added pushes into the list, detects an old server by reply ordering, and locks the pane while a request is in flight.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Localization;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.GUI.Widgets;

namespace OpenMascotAI.GUI.Log
{
    /// <summary>LogController의 대화 세션 부분(partial).</summary>
    public partial class LogController
    {
        /// <summary>왼쪽 패널 오브젝트 이름 — LogSessionPaneBaker가 굽고 WireLogWindow가 이 이름으로 찾는다.</summary>
        public const string SessionPaneName = "SessionPane";
        /// <summary>패널 위 "+ 새 대화" 버튼 이름.</summary>
        public const string SessionNewButtonName = "NewButton";
        /// <summary>패널의 목록 스크롤(ChatScroll 복제) 이름.</summary>
        public const string SessionScrollName = "SessionScroll";

        private CanvasGroup _sessionPane;                 // 패널 루트(요청 중 interactable=false)
        private Transform _sessionContent;                // SessionScroll/Viewport/Content — 행·안내가 붙는 곳
        private GameObject _sessionNewButton;             // 구버전 서버면 숨긴다
        private GameObject _sessionHint;                  // 목록 자리의 안내 한 줄(ChatRowBuilder.BuildHint)
        private readonly List<SessionEntry> _sessions = new List<SessionEntry>();   // 마지막으로 받은 목록(정렬 뒤)
        private int _currentSessionId;                    // 보고 있는(=서버 현재) 세션. 0 = 아직 모름(구버전·응답 전)
        private bool _sessionsUnsupported;                // 구버전 서버 판정 결과
        private bool _sessionListFailed;                  // 목록을 못 읽어 실패 안내 중 — 다음 log_added 푸시 때 다시 읽는다(OnSessionLogAdded)
        private readonly SessionSupportProbe _sessionProbe = new SessionSupportProbe();
        private Coroutine _sessionProbeCo;
        private int _sessionLoadSeq;                      // LoadSessions 호출 번호 — 늦은 응답 버리기(LoadFromServer의 _loadSeq와 같은 방식)
        private bool _paneBusy;                           // 세션 요청 진행 중(전환·새로·이름·삭제)
        private int _sessionOpSeq;                        // 창을 닫을 때마다 +1 — 닫기 전에 보낸 전환·새로·이름·삭제의 늦은 응답 버리기(새로 연 창의 잠금을 옛 응답이 풀지 않게)
        private SessionRowId _renameRow;                  // 이름 바꾸는 중인 행
        private TMP_InputField _renameField;              // 그 입력칸(검색 칸 복제)
        private bool _renameDone;                         // 확정·취소를 한 번만(Enter의 onSubmit 뒤 onDeselect가 또 온다)
        private int _renameSubmitFrame = -1;              // 원시 Enter 폴링과 onSubmit이 같은 프레임에 겹쳐도 한 번만

        /// <summary>보고 있는 세션 id(0 = 모름).</summary>
        public int CurrentSessionId => _currentSessionId;

        #region Pane Binding (패널 배선)

        /// <summary>부트스트랩이 LogPanel/SessionPane을 넘긴다(1회) — 새 대화 버튼·목록 Content를 찾고 버튼을 건다. 없으면 세션 기능 없이 예전처럼 동작.</summary>
        public void BindSessionPane(RectTransform pane)
        {
            if (pane == null) return;
            _sessionPane = pane.GetComponent<CanvasGroup>();
            if (_sessionPane == null) _sessionPane = pane.gameObject.AddComponent<CanvasGroup>();
            var btnTr = pane.Find(SessionNewButtonName);
            var btn = btnTr != null ? btnTr.GetComponent<Button>() : null;
            if (btn != null)
            {
                _sessionNewButton = btn.gameObject;
                btn.onClick.AddListener(BeginNewConversationFromPane);
            }
            else DebugLog.Verbose("[LogController] SessionPane/" + SessionNewButtonName + " 미발견 — 새 대화 버튼 배선 생략");
            var scrollTr = pane.Find(SessionScrollName);
            var scroll = scrollTr != null ? scrollTr.GetComponent<ScrollRect>() : null;
            _sessionContent = scroll != null ? scroll.content : null;
            if (_sessionContent == null) DebugLog.Verbose("[LogController] SessionPane/" + SessionScrollName + " Content 미발견 — 대화 목록 생략");
        }

        /// <summary>창을 닫을 때 — 이름 바꾸기·판정 코루틴·행·상태를 모두 비운다(다시 열면 서버에서 새로 받는다).</summary>
        private void ResetSessionPane()
        {
            CancelRename();
            StopSessionProbe();
            _sessionProbe.Reset();
            ++_sessionLoadSeq;
            ++_sessionOpSeq;
            ClearSessionRows();
            _sessions.Clear();
            _currentSessionId = 0;
            _sessionsUnsupported = false;
            _sessionListFailed = false;
            SetNewButtonVisible(true);   // 구버전 판정으로 숨겼던 버튼을 되돌린다 — 다시 열어 또 구버전이면 프로브가 다시 숨긴다
            LockPane(false);
        }

        /// <summary>요청 중 패널 잠금 — 겹친 전환·삭제를 막는다(§9 "마지막 요청이 이긴다" 대신 아예 겹치지 않게).</summary>
        private void LockPane(bool on)
        {
            _paneBusy = on;
            if (_sessionPane != null) _sessionPane.interactable = !on;
        }

        /// <summary>"+ 새 대화" 버튼을 보이거나 숨긴다(구버전 서버면 숨김). 버튼이 없는 구 씬이면 아무것도 안 한다.</summary>
        private void SetNewButtonVisible(bool on)
        {
            if (_sessionNewButton != null) _sessionNewButton.SetActive(on);
        }

        #endregion

        #region List (목록 읽기·그리기)

        /// <summary>서버에서 세션 목록을 받아 그린다(열기·재연결·새로·삭제 뒤). 미연결이면 대기 안내. 응답이 늦거나 실패하면 안내 한 줄(구버전 판정은 OnLogQueryReplied).</summary>
        private void LoadSessions()
        {
            if (SampleBlocks("session_list")) return;   // 예시 대화로 그리는 중(-logsample — LogController.Sample)
            if (_sessionContent == null) return;
            int seq = ++_sessionLoadSeq;
            CancelRename();
            StopSessionProbe();
            _sessionProbe.Reset();
            if (!IsServerConnected())
            {
                ClearSessionRows();
                ShowSessionHint(LogLiveView.HintWaitingServer);
                return;
            }
            _sessionProbe.Sent();
            _logRpc.ListSessions(reply =>
            {
                if (!_logsOpen || seq != _sessionLoadSeq) return;
                if (reply.NotConnected)
                {
                    // 보내기 직전에 끊겼다(합성 응답 — 서버 답이 아니라 구버전 판정에 쓰지 않는다). 재연결 때 ReloadIfOpen이 다시 읽는다.
                    _sessionProbe.Reset();
                    ClearSessionRows();
                    ShowSessionHint(LogLiveView.HintWaitingServer);
                    return;
                }
                if (reply.TimedOut)
                {
                    // 10초 안전망(타임아웃·끊김) — 프로브를 무장 해제한다(이후 검색의 log_query_result가 유예를 시작하지 않게).
                    // 구버전 판정은 순서 규칙(OnLogQueryReplied)이 이미 했을 것이고, 여기는 목록만 못 읽은 것으로 안내한다.
                    StopSessionProbe();
                    _sessionProbe.Reset();
                    if (!_sessionsUnsupported) { ClearSessionRows(); ShowSessionHint(SessionListView.HintLoadFailed); _sessionListFailed = true; }
                    return;
                }
                _sessionProbe.Answered();
                StopSessionProbe();
                _sessionsUnsupported = false;      // 늦게라도 답하면 구버전이 아니다
                SetNewButtonVisible(true);
                if (!reply.Ok)
                {
                    ClearSessionRows();
                    ShowSessionHint(SessionListView.HintLoadFailed);
                    _sessionListFailed = true;
                    return;
                }
                _sessions.Clear();
                _sessions.AddRange(SessionListView.Sort(reply.Sessions));
                if (reply.CurrentSessionId > 0) _currentSessionId = reply.CurrentSessionId;
                _sessionListFailed = false;
                RenderSessionRows();
            });
        }

        /// <summary>받아둔 목록으로 행을 다시 만든다(현재 세션 강조 포함). 이름 바꾸는 중이면 그 입력칸은 사라진다(호출부가 가린다).</summary>
        private void RenderSessionRows()
        {
            CancelRename();
            ClearSessionRows();
            if (_sessionContent == null) return;
            var font = ChatFont();
            foreach (var s in _sessions)
                SessionRowBuilder.Build(_sessionContent, s, s.Id == _currentSessionId, font, SwitchSession);
        }

        /// <summary>행·안내를 전부 지운다.</summary>
        private void ClearSessionRows()
        {
            _sessionHint = null;
            if (_sessionContent == null) return;
            foreach (Transform child in _sessionContent) Destroy(child.gameObject);
        }

        /// <summary>목록 자리에 안내 한 줄(null이면 지우기만).</summary>
        private void ShowSessionHint(string text)
        {
            if (_sessionHint != null) { Destroy(_sessionHint); _sessionHint = null; }
            if (string.IsNullOrEmpty(text) || _sessionContent == null) return;
            _sessionHint = ChatRowBuilder.BuildHint(_sessionContent, text, ChatFont());
        }

        #endregion

        #region Old Server Probe (구버전 서버 판정, §6-5)

        /// <summary>log_query_result가 왔다(LoadFromServer 응답 콜백) — session_list를 보내 놓고 기다리는 중이면 유예(2초)를 재기 시작한다.</summary>
        private void OnLogQueryReplied()
        {
            if (!_sessionProbe.Waiting) return;
            _sessionProbe.LogQueryArrived(Time.realtimeSinceStartup);
            if (_sessionProbeCo == null) _sessionProbeCo = StartCoroutine(SessionProbeRoutine());
        }

        /// <summary>유예(OldServerGraceSec)만큼 기다린 뒤에도 창이 열려 있고 session_list_result가 없으면 구버전으로 판정한다.</summary>
        private IEnumerator SessionProbeRoutine()
        {
            yield return new WaitForSecondsRealtime(SessionListView.OldServerGraceSec);
            _sessionProbeCo = null;
            if (_logsOpen && _sessionProbe.IsUnsupported(Time.realtimeSinceStartup)) ApplySessionsUnsupported();
        }

        /// <summary>돌고 있는 구버전 판정 코루틴을 멈춘다(프로브 상태는 그대로 — 호출부가 필요하면 Reset).</summary>
        private void StopSessionProbe()
        {
            if (_sessionProbeCo != null) { StopCoroutine(_sessionProbeCo); _sessionProbeCo = null; }
        }

        /// <summary>구버전 서버 — 목록 자리에 안내 한 줄, 새 대화 버튼 숨김. 로그 목록·검색·삭제·트레이 새 대화는 그대로다. 늦은 응답이 오면 LoadSessions 콜백이 되돌린다.</summary>
        private void ApplySessionsUnsupported()
        {
            _sessionsUnsupported = true;
            CancelRename();
            ClearSessionRows();
            ShowSessionHint(SessionListView.HintUnsupported);
            SetNewButtonVisible(false);
            LockPane(false);
        }

        #endregion

        #region Switch / New (전환·새 대화)

        /// <summary>
        /// 서버가 턴을 처리하는 중이면(ServerClient.IsBusyForSessionOps) 세션 요청을 보내지 않고 말풍선으로 안내한다. 전환·이름·삭제는 서버 연결 큐에서
        /// 진행 중인 턴 뒤에 처리되는데 클라는 10초 RPC 타임아웃으로 실패 처리하므로(1005~1007), 그 뒤 서버가 조용히 수행해 창이 어긋난다
        /// (전환이면 다음 말의 푸시가 세션 가드에 걸려 안 보인다). 거절했으면 true. 목록 읽기·"+ 새 대화"는 쓰지 않는다(새 대화는 자체 바쁨 인식 타임아웃).
        /// </summary>
        private bool RefuseIfServerBusy()
        {
            if (SampleBlocks("session_switch·rename·delete")) return true;   // 예시 대화의 세션은 서버에 없다(-logsample)
            var server = GameManager.Instance != null ? GameManager.Instance.ServerClient : null;
            if (server == null || !server.IsBusyForSessionOps) return false;
            PendingNoticeRunner.Queue.EnqueueRepeatable(SessionListView.NoticeServerBusy);
            return true;
        }

        /// <summary>행 클릭 — 현재 세션을 바꾸고(서버 포인터) 오른쪽 로그를 그 세션으로 다시 읽는다. 요청 중·같은 세션·이름 바꾸는 중이면 무시,
        /// 서버가 턴을 처리하는 중이면 안내만(RefuseIfServerBusy).</summary>
        public void SwitchSession(int sessionId)
        {
            if (_paneBusy || sessionId <= 0 || sessionId == _currentSessionId || _renameField != null) return;
            if (RefuseIfServerBusy()) return;
            LockPane(true);
            int op = _sessionOpSeq;
            _logRpc.SwitchSession(sessionId, reply =>
            {
                if (!_logsOpen || op != _sessionOpSeq) return;   // 닫혔거나 닫았다 다시 연 창 — 옛 응답은 버린다(잠금은 닫기가 이미 풀었다)
                LockPane(false);
                if (!reply.Ok) { _actionManager.ErrorCharacterAction(1005, false); return; }
                _currentSessionId = reply.SessionId > 0 ? reply.SessionId : sessionId;
                RenderSessionRows();
                LoadFromServer();
            });
        }

        /// <summary>"+ 새 대화" — 확인 카드 없이 바로. 흐름(연결·기다리는 요청 확인 → 보내기 → 결과마다 말풍선 안내)은 트레이 '새 대화 시작'과 같은
        /// NewConversationRequest.Preflight·Send 하나다(C5·C6 검토 후속 M8) — 이 창은 보내는 동안 패널을 잠그고, 시작됐으면 로그·목록을 다시 읽는다.
        /// created=false(빈 세션 재사용)면 "이미 새 대화예요"만.</summary>
        private void BeginNewConversationFromPane()
        {
            if (SampleBlocks("new_conversation")) return;   // 예시 대화로 그리는 중(-logsample)
            var server = GameManager.Instance != null ? GameManager.Instance.ServerClient : null;
            var queue = PendingNoticeRunner.Queue;
            if (!NewConversationRequest.Preflight(server != null && server.IsConnected, server != null && server.NewConversationPending,
                    text => queue.EnqueueRepeatable(text)))
                return;
            if (_paneBusy) return;   // 전환·이름·삭제 요청 중 — 패널이 잠겨 UI로는 닿지 않고, '새 대화를 시작하는 중' 안내는 맞지 않아 조용히
            CancelRename();
            LockPane(true);
            int op = _sessionOpSeq;
            bool unlocked = false;
            NewConversationRequest.Send(server.RequestNewConversation, text => queue.EnqueueRepeatable(text), outcome =>
            {
                // 시간 초과 안내 뒤 늦은 실제 결과로 한 번 더 불릴 수 있다 — 잠금은 이 창(op)에서 한 번만 푼다(그사이 건 전환·이름·삭제의 잠금을 풀지 않게).
                if (!unlocked && op == _sessionOpSeq) { unlocked = true; LockPane(false); }
                if (outcome == NewConversationOutcome.Started && op == _sessionOpSeq) ReloadIfOpen();   // 트레이 경로와 같은 재조회(열려 있을 때만)
            }, () => LockPane(false));
        }

        #endregion

        #region Context Menu / Rename / Delete (우클릭·이름·삭제)

        /// <summary>세션 행 우클릭 메뉴 — 이름 바꾸기·이 대화 삭제(LogController.Update가 SessionRowId 히트 때 부른다).</summary>
        private void ShowSessionContextMenu(SessionRowId row)
        {
            if (row == null) return;
            int id = row.SessionId;
            var items = new List<(string label, System.Action run)>
            {
                (Loc.T("이름 바꾸기"), () => BeginRename(row)),
                (Loc.T(OpenMascotAI.Layout.LogDeletePrompt.SessionTitle), () => ConfirmDeleteSession(id)),   // 확인 카드 머리도 이 이름(캐릭터 앱 C9)
            };
            var canvasRect = _panelManager != null ? _panelManager.CanvasRect : null;
            OpenMascotAI.GUI.Widgets.ContextMenu.Show(canvasRect, Input.mousePosition, items.ToArray(), ChatFont());
        }

        /// <summary>이름 바꾸기 시작 — 툴바 검색 칸을 복제해 제목 자리에 올린다(검색 칸이 없는 구 씬이면 아무것도 안 한다).</summary>
        private void BeginRename(SessionRowId row)
        {
            if (row == null || _searchField == null || _paneBusy) return;
            CancelRename();
            int i = SessionListView.IndexOf(_sessions, row.SessionId);
            string current = i >= 0 ? (_sessions[i].Title ?? "") : "";
            _renameRow = row;
            _renameDone = false;
            _renameField = SessionRowBuilder.BeginRename(row, _searchField, current, SubmitRenameText, CancelRename);
            if (_renameField == null) _renameRow = null;
        }

        /// <summary>원시 Enter(한글 조합 중에는 onSubmit이 오지 않는다 — 검색 칸과 같은 이유) — 같은 프레임에 두 경로로 와도 한 번만.</summary>
        private void SubmitRename()
        {
            if (_renameField == null || Time.frameCount == _renameSubmitFrame) return;
            _renameSubmitFrame = Time.frameCount;
            SubmitRenameText(_renameField.text);
        }

        /// <summary>확정 — 입력칸을 거두고, 바뀐 제목(1~40자)이면 서버에 보낸다. 비었거나 같거나 너무 길면 아무것도 안 하고, 서버가 턴을 처리하는 중이면 안내만.</summary>
        private void SubmitRenameText(string text)
        {
            if (_renameDone) return;
            _renameDone = true;
            var row = _renameRow;
            var field = _renameField;
            _renameRow = null;
            _renameField = null;
            SessionRowBuilder.EndRename(row, field);
            if (row == null) return;
            int id = row.SessionId;
            string title = (text ?? "").Trim();
            int i = SessionListView.IndexOf(_sessions, id);
            string before = i >= 0 ? (_sessions[i].Title ?? "").Trim() : "";
            if (title.Length == 0 || title.Length > SessionListView.TitleMaxChars || title == before) return;
            if (RefuseIfServerBusy()) return;
            LockPane(true);
            int op = _sessionOpSeq;
            _logRpc.RenameSession(id, title, reply =>
            {
                if (!_logsOpen || op != _sessionOpSeq) return;   // 닫혔거나 닫았다 다시 연 창 — 옛 응답은 버린다(잠금은 닫기가 이미 풀었다)
                LockPane(false);
                if (!reply.Ok) { _actionManager.ErrorCharacterAction(1006, false); return; }
                int j = SessionListView.IndexOf(_sessions, id);
                if (j >= 0) _sessions[j].Title = string.IsNullOrEmpty(reply.Title) ? title : reply.Title;
                RenderSessionRows();
            });
        }

        /// <summary>취소(포커스 상실·다른 곳 클릭·창 닫기·목록 다시 그리기) — 입력칸을 거두고 제목을 되돌린다. 확정 뒤에 또 오는 onDeselect는 무시된다.</summary>
        private void CancelRename()
        {
            if (_renameField == null && _renameRow == null) return;
            _renameDone = true;
            var row = _renameRow;
            var field = _renameField;
            _renameRow = null;
            _renameField = null;
            SessionRowBuilder.EndRename(row, field);
        }

        /// <summary>'이 대화 삭제' — 기존 확인 카드(AllDeleteAlert)를 세션 모드 문구로 띄운다. 답은 DeleteAllLogs(bool)이 받아 LastAnsweredSessionId로 DeleteSessionNow를 부른다.</summary>
        private void ConfirmDeleteSession(int sessionId)
        {
            if (_paneBusy) return;
            if (!_sampleMode && RefuseIfServerBusy()) return;   // 캐릭터가 답하는 중이면 카드를 열기 전에 안내(점검 2026-11-17 K-1 — DeleteSessionNow의 가드는 그대로)
            if (!_deletePrompt.BeginSession(sessionId)) return;
            _deleteTarget = null;
            ShowDeleteConfirm();
        }

        /// <summary>확인을 받은 세션을 지운다 — 성공하면 목록을 다시 읽고, 응답의 현재 세션이 보고 있던 것과 다르거나(현재를 몰랐으면 포함) 보고 있던 세션을
        /// 지웠으면(응답에 새 현재가 없어도 — 방어) 로그도 다시 읽는다. 서버가 턴을 처리하는 중이면 보내지 않고 안내만.</summary>
        private void DeleteSessionNow(int sessionId)
        {
            if (sessionId <= 0) return;
            OpenMascotAI.GUI.Widgets.ContextMenu.Close();
            if (RefuseIfServerBusy()) return;
            LockPane(true);
            int op = _sessionOpSeq;
            _logRpc.DeleteSession(sessionId, reply =>
            {
                if (!_logsOpen || op != _sessionOpSeq) return;   // 닫혔거나 닫았다 다시 연 창 — 옛 응답은 버린다(잠금은 닫기가 이미 풀었다)
                LockPane(false);
                if (!reply.Ok) { _actionManager.ErrorCharacterAction(1007, false); return; }
                bool currentChanged = (reply.CurrentSessionId > 0 && reply.CurrentSessionId != _currentSessionId) || sessionId == _currentSessionId;
                if (reply.CurrentSessionId > 0) _currentSessionId = reply.CurrentSessionId;
                LoadSessions();
                if (currentChanged) LoadFromServer();
            });
        }

        #endregion

        #region Push (log_added 반영)

        /// <summary>붙인 푸시 한 건을 목록에 반영 — 그 세션 행을 맨 위로·건수+1·시각. 현재 세션 제목이 비어 있었으면(첫 말) 서버가 채운 자동 제목을 다시 읽는다
        /// (먼저 말 건 관찰·알림 행은 서버가 제목을 만들지 않아 빼고 — 리얼톡만 있는 세션이 푸시마다 헛 RPC를 내지 않게).
        /// 이름 바꾸는 중이면 다시 그리지 않는다(입력칸을 지키려고 — 다음 갱신 때 반영). 목록을 못 읽은 상태(실패 안내 중)면 반영 대신 목록을 다시 읽는다(복구 경로).</summary>
        private void OnSessionLogAdded(LogData log)
        {
            if (log == null || _sessionsUnsupported || _sessionContent == null) return;
            if (_sessionListFailed && !_paneBusy) { LoadSessions(); return; }   // 시간 초과·실패 뒤 — 서버가 다시 답할 수 있게 된 지금 목록을 새로 받는다
            int sid = log.session_id > 0 ? log.session_id : _currentSessionId;
            if (sid <= 0) return;
            bool touched = SessionListView.Touch(_sessions, sid, log.assistantTime);
            if (_renameField != null) return;
            if (touched) RenderSessionRows();
            int i = SessionListView.IndexOf(_sessions, _currentSessionId);
            if (i >= 0 && string.IsNullOrWhiteSpace(_sessions[i].Title) && !ChatLogFilter.IsBackgroundEvent(log.user)) LoadSessions();
        }

        #endregion
    }
}
