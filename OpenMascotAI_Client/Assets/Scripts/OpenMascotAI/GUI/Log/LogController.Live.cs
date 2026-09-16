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

        /// <summary>스크롤이 이 값 이하(맨 아래 근처)일 때만 새 행을 따라 내려간다 — 위로 올려 읽는 중이면 유지.</summary>
        private const float FollowBottomThreshold = 0.05f;

        #region Load / Reload (목록 재조회)

        /// <summary>서버에서 전체 목록을 받아 다시 그린다(열기·재연결 공용).</summary>
        private void LoadFromServer()
        {
            DeleteAllprefabs();
            _lastLogData = null;
            _pendingAppends.Clear();
            // 응답 전: 미연결이면 즉시 대기 안내(RequestLogQuery가 빈 목록을 바로 돌려준다), 연결이면 응답 후 판정.
            ShowEmptyHint(LogLiveView.EmptyHint(IsServerConnected(), 0));

            _logRpc.InQuiryLogData(0, 0, (list, truncated) =>
            {
                // 응답 도착 전에 패널이 닫혔으면 무시
                if (!_logsOpen) return;

                _lastLogData = list ?? new List<LogData>();
                _truncated = truncated;
                ShowEmptyHint(LogLiveView.EmptyHint(IsServerConnected(), _lastLogData.Count));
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

        /// <summary>로그창이 열려 있으면 목록을 다시 받는다 — ServerClient 헬스 OK(재연결)에서 호출.</summary>
        public void ReloadIfOpen()
        {
            if (!_logsOpen) return;
            LoadFromServer();
        }

        #endregion

        #region Append (log_added 푸시)

        /// <summary>서버 log_added 푸시 1건 — 열려 있는 로그창 맨 아래에 붙인다(메인 스레드).</summary>
        public void AppendLog(LogData log)
        {
            if (!_logsOpen || log == null) return;
            // 초기 목록이 아직 없거나 행을 만드는 중이면 보류 — 목록이 자리 잡은 뒤 중복 확인 후 붙인다.
            if (_lastLogData == null || _createPrefabsCoroutine != null)
            {
                _pendingAppends.Add(log);
                return;
            }
            AppendNow(log);
        }

        private void AppendNow(LogData log)
        {
            if (!LogLiveView.ShouldAppend(KnownIds(), log.id)) return;
            _lastLogData.Add(log);   // '대화만 보기' 재그리기·중복 판정의 기준 목록에도 편입

            bool conversationOnly = S.Current != null && S.Current.misc.logConversationOnly;
            if (!ChatLogFilter.ShouldShow(log.user, conversationOnly)) return;

            ShowEmptyHint(null);
            bool followBottom = scrollRect == null || scrollRect.verticalNormalizedPosition <= FollowBottomThreshold;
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

        private IEnumerable<int> KnownIds()
        {
            if (_lastLogData == null) yield break;
            foreach (var l in _lastLogData) yield return l.id;
        }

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

        private static bool IsServerConnected()
        {
            var client = GameManager.Instance != null ? GameManager.Instance.ServerClient : null;
            return client != null && client.IsConnected;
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
