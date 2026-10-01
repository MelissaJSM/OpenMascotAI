// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/LogWindowMarker.cs
// 로그창 대화 경계선(C12)의 순수 규칙 — log_query_result의 선택 필드 window_start_log_id를 원문 JSON에서 읽고(ParseWindowStart),
// 선을 그릴 자리(MarkerIndex)와 문구(MarkerText)를 정한다. GUI/Log/LogController가 목록을 그린 뒤 부른다. Server.Protocol asmdef — EditMode 테스트 대상.
// EN: Pure rules for the conversation-boundary line in the log window: reads the optional window_start_log_id from the raw
//     log_query_result JSON, picks the row index to draw the line above, and its caption.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>
    /// 경계 log id(서버 memoryState.window_start_log_id) — 그 id **다음** 행부터가 캐릭터가 대화 맥락으로 기억하는 범위다(서버 fetch_logs_after).
    /// 서버가 이 값을 옮기는 경우는 두 가지다: 사용자가 새 대화를 시작했을 때(K8의 new_conversation·관리 패널), 그리고 대화가 길어져
    /// 히스토리 예산을 넘었을 때의 자동 정리(trim_window). 로그 조회 응답만으로는 둘을 가를 수 없어 선 문구는 둘 다에 맞는 말로 둔다.
    /// 구버전 서버는 키가 없다 — 그때는 선을 그리지 않는다.
    /// </summary>
    public static class LogWindowMarker
    {
        const string Key = "\"window_start_log_id\"";

        /// <summary>선 문구 — 새 대화를 시작한 경계와 자동 정리 경계 모두에 맞는 말.</summary>
        public static string MarkerText => Loc.T("여기부터 캐릭터가 기억하는 대화");

        /// <summary>
        /// 원문 JSON의 최상위 window_start_log_id 정수. 없거나 null·숫자가 아님·0 이하면 null(= 선 없음).
        /// 대화 본문 안의 큰따옴표는 \" 로 이스케이프돼 있어 "키" 꼴(이름 바로 뒤 따옴표)은 진짜 키에서만 나온다.
        /// </summary>
        public static int? ParseWindowStart(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            int k = json.IndexOf(Key, StringComparison.Ordinal);
            if (k < 0) return null;
            int i = k + Key.Length;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            if (i >= json.Length || json[i] != ':') return null;
            i++;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            int start = i;
            if (i < json.Length && json[i] == '-') i++;
            while (i < json.Length && json[i] >= '0' && json[i] <= '9') i++;
            if (i == start) return null;                                   // null·문자열 등 숫자가 아님
            if (!int.TryParse(json.Substring(start, i - start), out int value)) return null;
            return value > 0 ? value : (int?)null;
        }

        /// <summary>
        /// 선을 그릴 자리 — 오름차순 id 목록에서 경계보다 큰 첫 행의 인덱스(그 행 위에 선). 경계 뒤로 아직 대화가 없으면 목록 끝(맨 아래).
        /// 선 위에 보이는 행이 없으면(첫 행부터 기억 범위) 그릴 뜻이 없어 -1. 경계가 없거나 목록이 비면 -1.
        /// </summary>
        public static int MarkerIndex(IReadOnlyList<int> ascendingIds, int? windowStart)
        {
            if (windowStart == null || windowStart.Value <= 0 || ascendingIds == null || ascendingIds.Count == 0) return -1;
            for (int i = 0; i < ascendingIds.Count; i++)
                if (ascendingIds[i] > windowStart.Value) return i == 0 ? -1 : i;
            return ascendingIds.Count;
        }
    }
}
