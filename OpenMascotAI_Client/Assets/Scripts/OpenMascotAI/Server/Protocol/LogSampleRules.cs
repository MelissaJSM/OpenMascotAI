// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/LogSampleRules.cs
// 예시 대화 파일(-logsample — 설명서 그림 log.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획)의 순수 규칙 — 대화 목록·지금 대화·말풍선 행의 앞뒤가 맞는지
// (Problem — 맞지 않으면 그 까닭 한 줄, 로그용)와 지금 대화의 행 차례(CurrentRowIds — 오래된 것부터). 파일 읽기(JsonUtility)와 그리기는
// GUI/Log/LogController.Sample이 한다. 서버에 아무것도 보내지 않는 길이고, 파일은 촬영 도구(scripts/docs/shoot_client.py — 같은 상한을 테스트가 읽는다)가 쓰는
// 예시 대화다 — 실제 대화를 넣지 않는다.
// EN: Pure checks for the -logsample example-conversation file (sessions, current session, rows) and the current session's row order.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>예시 대화 파일의 말풍선 행 하나 — id와 세션만(글은 그리는 쪽이 들고 있다).</summary>
    public readonly struct LogSampleRow
    {
        /// <summary>행 id(서버 로그 id와 같은 뜻 — 오름차순이 오래된 것부터).</summary>
        public readonly int Id;
        /// <summary>그 행이 속한 대화 세션 id.</summary>
        public readonly int SessionId;

        /// <summary>행 하나.</summary>
        public LogSampleRow(int id, int sessionId) { Id = id; SessionId = sessionId; }
    }

    /// <summary>예시 대화 파일의 앞뒤 맞추기와 지금 대화의 행 차례.</summary>
    public static class LogSampleRules
    {
        /// <summary>대화 목록 상한 — 창 왼쪽에 다 보이는 정도(그림용 예시라 많을 까닭이 없다).</summary>
        public const int MaxSessions = 12;
        /// <summary>행 상한 — 서버 표시 상한(최근 2000건)보다 훨씬 작게(예시 파일이 실제 기록을 통째로 옮긴 것이 아니게).</summary>
        public const int MaxRows = 60;

        /// <summary>
        /// 앞뒤가 맞으면 null, 아니면 까닭 한 줄(로그용 — 화면에 보이지 않는다). 대화가 1~MaxSessions개이고 id가 양수·겹치지 않으며, 지금 대화가 목록에 있고,
        /// 행이 1~MaxRows개이고 id가 양수·겹치지 않으며 모두 목록에 있는 대화에 속하고, 지금 대화의 행이 하나 이상이어야 한다.
        /// </summary>
        public static string Problem(IList<SessionEntry> sessions, int currentSessionId, IList<LogSampleRow> rows)
        {
            if (sessions == null || sessions.Count == 0) return "sessions 없음";   // loc-ignore — 로그용
            if (sessions.Count > MaxSessions) return "sessions가 " + MaxSessions + "개를 넘는다";   // loc-ignore — 로그용
            var ids = new HashSet<int>();
            foreach (var s in sessions)
            {
                if (s == null || s.Id <= 0) return "session id가 양수가 아니다";   // loc-ignore — 로그용
                if (!ids.Add(s.Id)) return "session id가 겹친다: " + s.Id;   // loc-ignore — 로그용
            }
            if (!ids.Contains(currentSessionId)) return "current_session_id가 목록에 없다: " + currentSessionId;   // loc-ignore — 로그용
            if (rows == null || rows.Count == 0) return "logs 없음";   // loc-ignore — 로그용
            if (rows.Count > MaxRows) return "logs가 " + MaxRows + "개를 넘는다";   // loc-ignore — 로그용
            var rowIds = new HashSet<int>();
            bool current = false;
            foreach (var r in rows)
            {
                if (r.Id <= 0) return "log id가 양수가 아니다";   // loc-ignore — 로그용
                if (!rowIds.Add(r.Id)) return "log id가 겹친다: " + r.Id;   // loc-ignore — 로그용
                if (!ids.Contains(r.SessionId)) return "log " + r.Id + "의 session_id가 목록에 없다: " + r.SessionId;   // loc-ignore — 로그용
                if (r.SessionId == currentSessionId) current = true;
            }
            return current ? null : "지금 대화의 행이 없다";   // loc-ignore — 로그용
        }

        /// <summary>지금 대화의 행 id — 오래된 것부터(id 오름차순 — 로그 창이 그리는 차례). 입력이 null이면 빈 목록.</summary>
        public static List<int> CurrentRowIds(IList<LogSampleRow> rows, int currentSessionId)
        {
            var list = new List<int>();
            if (rows == null) return list;
            foreach (var r in rows)
                if (r.SessionId == currentSessionId) list.Add(r.Id);
            list.Sort();
            return list;
        }
    }
}
