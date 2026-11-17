// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/LogController.Live.cs
// LogController의 실시간 갱신 조각 — 서버 재조회(LoadFromServer/ReloadIfOpen)·log_added 푸시 이어 붙이기(AppendLog)·
// 빈 화면/표시 상한 안내 행. ServerClient가 헬스 OK 때 ReloadIfOpen을, log_added 수신 때 메인 스레드 큐로 AppendLog를 부른다.
// 검색 중이면(C12) 조회에 검색어(q)를 싣고 결과·푸시를 같은 규칙으로 거르며, 응답의 대화 경계(window_start_log_id)를 받아 둔다.
// 세션(2026-10-08): 응답의 session_id를 기억하고 다른 세션의 푸시는 거른다(붙인 푸시는 왼쪽 대화 목록에도 반영 — LogController.Sessions).
// 순수 판정(안내 문구·중복 여부·검색 일치)은 Server.Protocol.LogLiveView·LogSearch에 있다.
// EN: Live-update partial of LogController — reload on (re)connect, append server-pushed log_added rows, the empty/truncated
//     hint rows, session-aware pushes and the old-server probe hook. Driven by ServerClient callbacks on the main thread.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI.Log
{
    /// <summary>
    /// LogController의 실시간 갱신 부분(partial, 2026-09-11).
    /// 열 때 한 번만 받던 목록을 (1) 서버 (재)연결 헬스 OK 시 다시 받고, (2) 서버가 로그를 기록할 때마다
    /// 미는 log_added 푸시를 한 건씩 붙인다. 빈 화면에는 "서버 연결 대기"/"저장된 대화 없음" 안내를 띄워
    /// 두 상태를 구분한다(제보: 서버 꺼둔 채 로그창을 열고 서버를 켜도 빈 화면 그대로).
    /// </summary>
    public partial class LogController
    {
        /// <summary>초기 목록 응답 전·행 생성 코루틴 중에 도착한 푸시 — 목록이 자리 잡은 뒤 중복 확인 후 붙인다.</summary>
        private readonly List<LogData> _pendingAppends = new List<LogData>();

        /// <summary>빈 화면 안내 행(ChatRowBuilder.BuildHint). DeleteAllprefabs가 함께 지운다.</summary>
        private GameObject _emptyHint;

        /// <summary>목록 맨 위 "최근 N건만 표시" 안내 행(ChatRowBuilder.BuildHint 재사용). DeleteAllprefabs가 함께 지운다.</summary>
        private GameObject _truncatedNotice;

        /// <summary>서버 응답의 truncated — 다시 그릴 때(필터 토글 등)도 안내를 유지하기 위해 들고 있는다.</summary>
        private bool _truncated;

        /// <summary>서버 응답의 대화 경계 log id(window_start_log_id, C12) — 다시 그릴 때도 경계선을 같은 자리에 둔다. 구버전 서버면 null.</summary>
        private int? _windowStart;

        /// <summary>LoadFromServer 호출 번호 — 응답이 오기 전에 다시 조회(검색어 변경·재연결·닫았다 열기)했으면 먼저 보낸 요청의 늦은 응답을 버린다.</summary>
        private int _loadSeq;

        /// <summary>캐릭터가 답하는 중이라 목록 응답이 시간 초과로 끝났다 — 답이 끝나면 다시 읽는다(Update의 ReloadWhenServerIdle, 점검 2026-11-17 K-2).</summary>
        private bool _reloadWhenIdle;

        #region Load / Reload (목록 재조회)

        /// <summary>서버에서 목록을 받아 다시 그린다(열기·재연결·검색 공용) — 검색 중이면 그 검색어의 결과만.</summary>
        private void LoadFromServer()
        {
            if (SampleBlocks("log_query")) return;   // 예시 대화로 그리는 중(-logsample — LogController.Sample)
            DeleteAllprefabs();
            _lastLogData = null;
            _windowStart = null;
            _pendingAppends.Clear();
            var query = _query;
            int seq = ++_loadSeq;
            _reloadWhenIdle = false;
            // 응답 전: 미연결이면 즉시 대기 안내(RequestLogQuery가 빈 응답을 바로 돌려준다), 연결이면 응답 후 판정 —
            // 연결 중에 "대화 없음"·"검색 결과 없음"이 먼저 깜빡이지 않게 비워 둔다. 캐릭터가 답하는 중이면 서버가 그 턴 뒤에야 답하므로
            // 기다리는 까닭을 보인다(K-2).
            bool busyAtSend = IsServerBusy();
            ShowEmptyHint(LogLiveView.PendingHint(IsServerConnected(), busyAtSend));

            _logRpc.InQuiryLogData(0, 0, query, reply =>
            {
                // 응답 도착 전에 패널이 닫혔거나 그사이 다시 조회했으면 무시(새 요청의 응답이 그린다 — 같은 검색어로 두 번 물어도 한 번만 그린다)
                if (!_logsOpen || seq != _loadSeq) return;
                // 이 목록의 세션(구버전 0이면 그대로). 바뀌었으면(웹에서 전환된 뒤 검색만 다시 읽은 경우 등) 왼쪽 강조도 따라간다 — 목록 자리에 안내 줄
                // (목록 실패·구버전·연결 대기)이 떠 있으면 다시 그리지 않는다(RenderSessionRows가 안내를 지우고 빈 패널을 남긴다).
                if (reply.SessionId > 0 && reply.SessionId != _currentSessionId)
                {
                    _currentSessionId = reply.SessionId;
                    if (_sessionHint == null) RenderSessionRows();
                }
                // 구버전 판정 — session_list_result가 2초 안에 따라오는지(LogController.Sessions). 타임아웃·끊김 응답은 빼고 센다.
                if (!reply.TimedOut) OnLogQueryReplied();   // 합성 응답은 서버 답이 아니다

                var list = reply.Logs ?? new List<LogData>();
                // q를 모르는 구버전 서버는 전체를 보낸다 — 같은 규칙(부분 일치, 대소문자 무시)으로 한 번 더 거른다.
                if (query != null) list = list.FindAll(l => LogSearch.Matches(l.user, l.assistant, query));
                _lastLogData = list;
                _truncated = reply.Truncated;
                _windowStart = reply.WindowStart;
                string hint = LogSearch.EmptyHint(IsServerConnected(), _lastLogData.Count, query);
                if (reply.TimedOut && IsServerConnected())
                {
                    // 연결돼 있는데 응답이 없었다(10초) — "저장된 대화가 없어요"가 아니다(K-2). 캐릭터가 답하는 중이었으면(보낼 때든 지금이든)
                    // 서버가 그 턴 뒤에 답하려던 것이라, 답이 끝나면 다시 읽는다(ReloadWhenServerIdle). 그 밖의 시간 초과는 안내만 한다(다시 묻기를 되풀이하지 않게).
                    bool busy = busyAtSend || IsServerBusy();
                    hint = LogLiveView.TimedOutHint(true, busy);
                    _reloadWhenIdle = busy;
                }
                ShowEmptyHint(hint);
                if (_lastLogData.Count > 0)
                {
                    if (_createPrefabsCoroutine != null) StopCoroutine(_createPrefabsCoroutine);
                    _createPrefabsCoroutine = StartCoroutine(CreatePrefabsRoutine(_lastLogData));
                }
                else
                {
                    DebugLog.Verbose("불러올 로그 데이터가 없습니다.");
                    ShowTruncatedNotice(_truncated);   // 항상 false인 경로지만 일관되게 갱신
                    FlushPendingAppends();   // 빈 목록이어도 그사이 도착한 푸시는 붙인다
                }
            });
        }

        /// <summary>로그창이 열려 있으면 목록(오른쪽 로그·왼쪽 대화 목록)을 다시 받는다 — ServerClient 헬스 OK(재연결)·트레이 새 대화에서 호출.</summary>
        public void ReloadIfOpen()
        {
            if (!_logsOpen) return;
            LoadFromServer();
            LoadSessions();
        }

        /// <summary>캐릭터가 답하는 중이라 못 읽은 목록(_reloadWhenIdle)을 답이 끝난 뒤 다시 읽는다 — 창이 열려 있는 동안 Update가 매 프레임 부른다(K-2).</summary>
        private void ReloadWhenServerIdle()
        {
            if (!LogLiveView.ShouldReloadAfterBusy(_reloadWhenIdle, IsServerConnected(), IsServerBusy())) return;
            _reloadWhenIdle = false;
            ReloadIfOpen();
        }

        #endregion

        #region Append (log_added 푸시)

        /// <summary>서버 log_added 푸시 1건 — 열려 있는 로그창 맨 아래에 붙인다(메인 스레드).</summary>
        public void AppendLog(LogData log)
        {
            if (!_logsOpen || log == null) return;
            if (SampleBlocks("log_added")) return;   // 예시 대화 위에 실제 대화를 붙이지 않는다
            // 초기 목록이 아직 없거나 행을 만드는 중이면 보류 — 목록이 자리 잡은 뒤 중복 확인 후 붙인다.
            if (_lastLogData == null || _createPrefabsCoroutine != null)
            {
                _pendingAppends.Add(log);
                return;
            }
            AppendNow(log);
        }

        /// <summary>푸시 1건을 즉시 반영 — 중복 id·다른 세션이면 버리고, 왼쪽 대화 목록에 반영한 뒤 기준 목록에 넣고 '대화만 보기' 필터를 통과하면 행을 만든다.
        /// 사용자가 맨 아래 근처를 보고 있을 때만 새 행을 따라 내려간다.</summary>
        private void AppendNow(LogData log)
        {
            if (!LogLiveView.ShouldAppend(KnownIds(), log.id, log.session_id, _currentSessionId)) return;   // 다른 세션·중복 푸시는 거른다
            OnSessionLogAdded(log);  // 왼쪽 목록 반영(맨 위로·건수·자동 제목) — 검색으로 숨는 행도 목록에는 반영한다
            if (!LogSearch.Matches(log.user, log.assistant, _query)) return;   // 검색 중이면 결과에 드는 새 대화만 붙인다(C12)
            _lastLogData.Add(log);   // '대화만 보기' 재그리기·중복 판정의 기준 목록에도 편입

            bool conversationOnly = S.Current != null && S.Current.misc.logConversationOnly;
            if (!ChatLogFilter.ShouldShow(log.user, conversationOnly)) return;

            ShowEmptyHint(null);
            // 맨 아래 근처를 보고 있을 때만 새 행을 따라 내려간다 — 위로 올려 읽는 중이면 유지(말풍선과 같은 규칙, Layout/ScrollFollowRule).
            bool followBottom = scrollRect == null || OpenMascotAI.Layout.ScrollFollowRule.IsAtBottom(scrollRect.verticalNormalizedPosition);
            CreateSingleLogItem(log);
            if (followBottom) StartCoroutine(ScrollToBottomNextFrame());
        }

        /// <summary>보류된 푸시를 순서대로 붙인다 — 초기 생성 코루틴 종료·빈 목록 응답 직후.</summary>
        private void FlushPendingAppends()
        {
            if (_pendingAppends.Count == 0 || _lastLogData == null) return;
            var pending = _pendingAppends.ToArray();
            _pendingAppends.Clear();
            foreach (var log in pending) AppendNow(log);
        }

        /// <summary>받아둔 목록의 id 열거 — LogLiveView.ShouldAppend의 중복 판정 입력.</summary>
        private IEnumerable<int> KnownIds()
        {
            if (_lastLogData == null) yield break;
            foreach (var l in _lastLogData) yield return l.id;
        }

        /// <summary>이번 프레임과 다음 프레임에 각각 한 번씩 바닥에 고정한다 — 새 행의 레이아웃이 늦게 확정돼도 따라 내려가게.</summary>
        private IEnumerator ScrollToBottomNextFrame()
        {
            PinScrollToBottom();   // 이번 프레임 렌더 전에 고정
            yield return null;     // 늦게 확정되는 레이아웃 대비 한 번 더
            PinScrollToBottom();
        }

        #endregion

        #region Empty Hint (빈 화면 안내)

        /// <summary>안내 문구를 띄우거나(null이면) 지운다.</summary>
        private void ShowEmptyHint(string text)
        {
            if (_emptyHint != null)
            {
                Destroy(_emptyHint);
                _emptyHint = null;
            }
            if (string.IsNullOrEmpty(text) || chatContainer == null) return;
            _emptyHint = ChatRowBuilder.BuildHint(chatContainer, text, ChatFont());
        }

        /// <summary>ServerClient가 연결돼 있는가 — 빈 화면 안내를 "연결 대기"와 "대화 없음" 중 어느 쪽으로 낼지 정한다.</summary>
        private static bool IsServerConnected()
        {
            var client = GameManager.Instance != null ? GameManager.Instance.ServerClient : null;
            return client != null && client.IsConnected;
        }

        /// <summary>캐릭터가 답하는 중인가(ServerClient.IsBusyForSessionOps) — 그동안 서버는 목록·삭제 요청을 그 턴 뒤로 미룬다(K-1·K-2).</summary>
        private static bool IsServerBusy()
        {
            var client = GameManager.Instance != null ? GameManager.Instance.ServerClient : null;
            return client != null && client.IsBusyForSessionOps;
        }

        #endregion

        #region Truncated Notice (표시 상한 안내)

        /// <summary>목록 맨 위에 "최근 N건만 표시" 안내를 띄우거나 지운다 — 서버가 truncated=true를 보냈을 때만.
        /// 안내 행 생성 자체는 ChatRowBuilder.BuildHint를 재사용하고 SetAsFirstSibling으로 맨 위에 고정한다.</summary>
        private void ShowTruncatedNotice(bool show)
        {
            if (_truncatedNotice != null)
            {
                Destroy(_truncatedNotice);
                _truncatedNotice = null;
            }
            if (!show || chatContainer == null) return;
            _truncatedNotice = ChatRowBuilder.BuildHint(chatContainer, LogLiveView.HintTruncated, ChatFont());
            _truncatedNotice.transform.SetAsFirstSibling();
        }

        #endregion
    }
}
