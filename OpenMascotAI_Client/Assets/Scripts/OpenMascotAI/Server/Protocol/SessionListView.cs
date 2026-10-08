// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/SessionListView.cs
// 로그 창 왼쪽 "대화 목록"(스펙 2026-10-08 chat-sessions §6-3)의 순수 규칙 — 행 모델(SessionEntry), 정렬·제목·시각·캡션·푸시 반영·문구
// (SessionListView), 구버전 서버 판정(SessionSupportProbe: log_query_result 뒤 OldServerGraceSec 안에 session_list_result가 없으면 구버전).
// GUI/Log/LogController.Sessions·SessionRowBuilder가 쓴다. Server.Protocol asmdef(엔진 참조 없음) — EditMode 테스트 대상.
// EN: Pure rules for the log window's session list — row model, sort/title/time/caption helpers, applying a log_added push,
//     the user-facing strings, and the old-server probe (no session_list_result within the grace period after log_query_result).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>세션 한 줄 — 서버 session_list_result.sessions[] 한 건을 엔진 의존 없이 옮긴 것(Server/WirePayloads.SessionData → 이것).</summary>
    public sealed class SessionEntry
    {
        /// <summary>세션 id(서버 sessions.id).</summary>
        public int Id;
        /// <summary>제목(비면 "새 대화"로 보인다 — DisplayTitle).</summary>
        public string Title;
        /// <summary>만든 시각("yyyy-MM-dd HH:mm:ss").</summary>
        public string CreatedAt;
        /// <summary>마지막 활동 시각(같은 형식) — 정렬 키.</summary>
        public string UpdatedAt;
        /// <summary>그 세션의 로그 행 수(관찰 행 포함).</summary>
        public int Count;
    }

    /// <summary>대화 목록의 정렬·표시 규칙과 문구.</summary>
    public static class SessionListView
    {
        /// <summary>구버전 판정 유예(초) — log_query_result를 받은 뒤 이만큼 안에 session_list_result가 없으면 구버전 서버(§6-5).</summary>
        public const float OldServerGraceSec = 2f;
        /// <summary>손 제목 상한(서버 session_service.TITLE_MAX_CHARS와 같다).</summary>
        public const int TitleMaxChars = 40;

        const string TimeFormat = "yyyy-MM-dd HH:mm:ss";   // 서버 _now_str이 내는 유일한 모양 — Sort의 서수 비교도 이 모양을 전제로 한다

        /// <summary>제목이 비었을 때(아직 아무 말도 안 한 세션) 보이는 이름.</summary>
        public static string EmptyTitle => Loc.T("새 대화");
        /// <summary>구버전 서버 안내(목록 자리에 한 줄).</summary>
        public static string HintUnsupported => Loc.T("이 서버는 대화 목록을 지원하지 않아요");
        /// <summary>목록 응답이 실패·시간 초과했을 때의 안내.</summary>
        public static string HintLoadFailed => Loc.T("대화 목록을 읽지 못했어요");
        /// <summary>서버가 턴을 처리하는 중이라 전환·이름 바꾸기·삭제를 보내지 않았을 때의 말풍선 안내 — 연결 큐에서 턴 뒤에 묶이면 10초 타임아웃으로
        /// 실패 처리된 뒤 서버가 조용히 수행해 창이 어긋난다(LogController.Sessions).</summary>
        public static string NoticeServerBusy => Loc.T("캐릭터가 답하는 중이에요. 끝난 뒤 다시 해 주세요.");

        /// <summary>표시 제목 — 비거나 공백뿐이면 EmptyTitle, 아니면 앞뒤 공백을 뗀 제목.</summary>
        public static string DisplayTitle(string title) => string.IsNullOrWhiteSpace(title) ? EmptyTitle : title.Trim();

        /// <summary>updated_at 내림차순, 같으면 id 내림차순(서버 list_sessions와 같은 순서). null 항목은 버린다. 입력이 null이면 빈 목록.</summary>
        public static List<SessionEntry> Sort(IEnumerable<SessionEntry> sessions)
        {
            var list = new List<SessionEntry>();
            if (sessions != null)
                foreach (var s in sessions)
                    if (s != null) list.Add(s);
            // 비교가 id까지 전순서라 List.Sort(불안정)여도 결과는 결정적이다.
            list.Sort((a, b) =>
            {
                int c = string.CompareOrdinal(b.UpdatedAt ?? "", a.UpdatedAt ?? "");
                return c != 0 ? c : b.Id.CompareTo(a.Id);
            });
            return list;
        }

        /// <summary>서버 시각 문자열("yyyy-MM-dd HH:mm:ss") 해석. 다른 모양이거나 실패면 false.</summary>
        public static bool TryParseTime(string text, out DateTime time)
            => DateTime.TryParseExact((text ?? "").Trim(), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

        /// <summary>보조 줄의 시각 — 오늘이면 "HH:mm", 올해면 "M/d", 그 외 "yyyy-MM-dd", 해석 실패면 "".</summary>
        public static string TimeLabel(string updatedAt, DateTime now)
        {
            if (!TryParseTime(updatedAt, out var t)) return "";
            if (t.Date == now.Date) return t.ToString("HH:mm", CultureInfo.InvariantCulture);
            if (t.Year == now.Year) return t.ToString("M/d", CultureInfo.InvariantCulture);
            return t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>보조 줄("14:02 · 12") — 시각이 없으면 건수만. 건수는 0 아래로 내려가지 않는다.</summary>
        public static string Caption(string updatedAt, int count, DateTime now)
        {
            string time = TimeLabel(updatedAt, now);
            string n = Math.Max(0, count).ToString(CultureInfo.InvariantCulture);
            return time.Length == 0 ? n : time + " · " + n;
        }

        /// <summary>id의 행 번호. 없으면 -1.</summary>
        public static int IndexOf(IReadOnlyList<SessionEntry> list, int id)
        {
            if (list == null) return -1;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].Id == id) return i;
            return -1;
        }

        /// <summary>log_added 푸시 반영 — 그 세션 행을 맨 위로 올리고 건수를 1 늘리며, 시각이 있으면 마지막 활동 시각으로 쓴다. 목록에 없으면(목록이 null이어도) false.
        /// time은 서버 형식 'yyyy-MM-dd HH:mm:ss'여야 정렬 키가 유지된다(UpdatedAt을 서수 비교로 정렬한다).</summary>
        public static bool Touch(List<SessionEntry> list, int id, string time)
        {
            int i = IndexOf(list, id);
            if (i < 0) return false;
            var s = list[i];
            s.Count = Math.Max(0, s.Count) + 1;
            if (!string.IsNullOrWhiteSpace(time)) s.UpdatedAt = time.Trim();
            list.RemoveAt(i);
            list.Insert(0, s);
            return true;
        }
    }

    /// <summary>
    /// 구버전 서버 판정(§6-5, 순수) — 로그 창을 열 때 log_query와 session_list를 같이 보내면 같은 연결 큐를 지나므로, log_query_result가
    /// 왔는데 그 뒤 OldServerGraceSec 안에 session_list_result가 없으면 구버전(op를 모르고 조용히 버린다)이다. 고정 타임아웃만으로는
    /// 긴 턴 뒤에 둘 다 늦는 새 서버를 오판한다. 판정 뒤라도 응답이 오면(Answered) 되돌린다.
    /// </summary>
    public sealed class SessionSupportProbe
    {
        const float Epsilon = 0.01f;   // WaitForSecondsRealtime이 유예만큼 기다린 직후의 부동소수 오차

        bool _sent, _answered;
        float? _deadline;

        /// <summary>session_list를 보냈고 아직 응답이 없다.</summary>
        public bool Waiting => _sent && !_answered;

        /// <summary>창을 닫았다 — 전부 잊는다.</summary>
        public void Reset() { _sent = false; _answered = false; _deadline = null; }

        /// <summary>session_list를 보냈다(열기·재연결·다시 읽기).</summary>
        public void Sent() { _sent = true; _answered = false; _deadline = null; }

        /// <summary>log_query_result가 왔다(now = realtimeSinceStartup) — 기다리는 중이면 첫 번째 것만 유예의 기준이 된다.</summary>
        public void LogQueryArrived(float now)
        {
            if (Waiting && _deadline == null) _deadline = now + SessionListView.OldServerGraceSec;
        }

        /// <summary>session_list_result가 왔다(성공·실패 무관) — 구버전이 아니다.</summary>
        public void Answered() { _answered = true; _deadline = null; }

        /// <summary>지금(now) 구버전으로 봐야 하는가 — 기다리는 중이고 유예가 지났을 때만.</summary>
        public bool IsUnsupported(float now) => Waiting && _deadline != null && now + Epsilon >= _deadline.Value;
    }
}
