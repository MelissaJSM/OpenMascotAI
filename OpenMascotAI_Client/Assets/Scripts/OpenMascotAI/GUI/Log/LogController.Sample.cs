// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/LogController.Sample.cs
// LogController의 예시 대화 조각(-logsample — 설명서 그림 log.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획) — 예시 대화 파일(JSON — 서버 session_list_result·
// log_query_result와 같은 칸 이름)을 읽어 왼쪽 대화 목록과 말풍선을 서버에 묻지 않고 그린다. 예시로 그리는 동안(_sampleMode)에는 재조회·푸시·세션 요청·
// 삭제가 서버로 가지 않는다(LoadFromServer·LoadSessions·AppendLog·SwitchSession·새 대화·이름 바꾸기·삭제가 맨 앞에서 SampleBlocks를 본다). 창을 닫으면
// 끝난다(OnLogs). 아무것도 저장하지 않는다. 앞뒤 맞추기는 Server.Protocol.LogSampleRules(EditMode 테스트), 부르는 곳은 GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.
// EN: Example-conversation partial of LogController — renders the session list and bubbles from a JSON file without asking the server
//     (screenshot flag -logsample); while it is on, reloads, pushes, session requests and deletions do not reach the server.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.GUI.Log
{
    /// <summary>예시 대화 파일 — 서버 응답과 같은 칸 이름(JsonUtility). window_start_log_id가 0이면 대화 경계선을 그리지 않는다.</summary>
    [Serializable]
    public sealed class LogSampleFile
    {
        public int current_session_id;
        public List<SessionData> sessions;
        public List<LogData> logs;
        public int window_start_log_id;
    }

    /// <summary>LogController의 예시 대화 부분(partial).</summary>
    public partial class LogController
    {
        /// <summary>예시 대화로 그리는 중 — 서버 재조회·푸시·세션 요청·삭제를 하지 않는다(창을 닫으면 false).</summary>
        private bool _sampleMode;

        /// <summary>
        /// 예시 대화 파일로 창을 연다(이미 열려 있으면 그 자리에서 다시 그린다) — 서버에 아무것도 보내지 않고 저장하지 않는다. 파일을 못 읽거나 앞뒤가 맞지 않으면
        /// 그리지 않고 false(까닭은 로그 한 줄). 대화 목록은 서버와 같은 차례(SessionListView.Sort), 말풍선은 지금 대화의 행만 오래된 것부터.
        /// </summary>
        public bool ShowSample(string path)
        {
            LogSampleFile file;
            try { file = JsonUtility.FromJson<LogSampleFile>(File.ReadAllText(path)); }
            catch (Exception e) { Debug.LogWarning("[LogController] -logsample — 예시 파일을 읽지 못함: " + e.Message); return false; }
            if (file == null || file.sessions == null || file.logs == null)
            { Debug.LogWarning("[LogController] -logsample — 예시 파일에 sessions·logs가 없음"); return false; }

            var sessions = new List<SessionEntry>();
            foreach (var s in file.sessions)
                if (s != null) sessions.Add(new SessionEntry { Id = s.id, Title = s.title, CreatedAt = s.created_at, UpdatedAt = s.updated_at, Count = s.count });
            var rows = new List<LogSampleRow>();
            var byId = new Dictionary<int, LogData>();
            foreach (var l in file.logs)
            {
                if (l == null) continue;
                rows.Add(new LogSampleRow(l.id, l.session_id));
                byId[l.id] = l;
            }
            var problem = LogSampleRules.Problem(sessions, file.current_session_id, rows);
            if (problem != null) { Debug.LogWarning("[LogController] -logsample — 예시 파일이 맞지 않음: " + problem); return false; }

            _sampleMode = true;
            ++_loadSeq;   // 그 전에 보낸 log_query의 늦은 응답이 예시를 덮지 않게(LoadFromServer와 같은 버리기)
            if (!_logsOpen)
            {
                // OnLogs의 여는 길에서 서버에 묻는 것(LoadFromServer·LoadSessions)과 캐릭터 동작만 뺐다
                _logsOpen = true;
                _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LOGPanel].SetActive(true);
                _settingController.PauseVoiceForWindow();
                _settingController.CheckDimmer();
            }
            ResetSessionPane();   // 이름 바꾸기·판정 상태와 행을 비운다(늦은 session_list 응답도 버린다)
            _sessions.AddRange(SessionListView.Sort(sessions));
            _currentSessionId = file.current_session_id;
            RenderSessionRows();

            DeleteAllprefabs();
            _pendingAppends.Clear();
            _truncated = false;
            _windowStart = file.window_start_log_id > 0 ? file.window_start_log_id : (int?)null;
            _lastLogData = new List<LogData>();
            foreach (var id in LogSampleRules.CurrentRowIds(rows, file.current_session_id)) _lastLogData.Add(byId[id]);
            ShowEmptyHint(null);
            _createPrefabsCoroutine = StartCoroutine(CreatePrefabsRoutine(_lastLogData));
            GameManager.Instance?.ClickThrough?.RequestReevaluate();
            Debug.Log($"[LogController] -logsample — 예시 대화 {sessions.Count}개·말풍선 행 {_lastLogData.Count}개(서버에 묻지 않는다)");
            return true;
        }

        /// <summary>예시 대화로 그리는 중이면 true와 로그 한 줄 — 서버로 가는 길(재조회·푸시·세션 요청·삭제)이 맨 앞에서 부른다.</summary>
        private bool SampleBlocks(string what)
        {
            if (!_sampleMode) return false;
            Debug.Log("[LogController] -logsample — 예시 대화라 서버에 보내지 않음: " + what);
            return true;
        }
    }
}
