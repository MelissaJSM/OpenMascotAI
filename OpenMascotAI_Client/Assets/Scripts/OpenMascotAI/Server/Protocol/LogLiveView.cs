// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/LogLiveView.cs
// 로그창 실시간 갱신의 순수 판정 — 빈 화면 안내 문구 선택(EmptyHint)과 log_added 푸시 행의 중복 제거(ShouldAppend — 세션이 다른 푸시는 거른다).
// LogController(Live/Rows/Deletion)가 부른다. Server.Protocol asmdef — EditMode 테스트 대상.
// EN: Pure helpers for the live-updating log window: which empty-state hint to show, and whether a pushed
//     log_added row should be appended (valid id, not already drawn, not from another session). Used by LogController.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>
    /// 로그창 실시간 갱신(2026-09-11)의 순수 판정.
    /// 서버가 로그를 기록할 때마다 {op:"log_added", log:{...}}를 밀어 주고(Core/server/handlers/common.record_log),
    /// 클라는 열려 있는 로그창에 그 한 건만 붙인다. 재연결 재조회와 푸시가 겹쳐도 같은 id는 한 번만 그린다.
    /// </summary>
    public static class LogLiveView
    {
        /// <summary>서버 미연결 상태에서 대화 기록 창이 비어 있을 때 — "저장된 대화 없음"과 구분되는 안내.</summary>
        public static string HintWaitingServer => Loc.T("서버 연결을 기다리는 중…");

        /// <summary>서버는 연결됐지만 저장된 대화가 없을 때.</summary>
        public static string HintNoLogs => Loc.T("저장된 대화가 없어요.");   // 해요체(캐릭터 앱 C7 — 대화 기록 창)

        /// <summary>서버가 상한(LOG_QUERY_MAX_ROWS=2000)에 걸려 최근 것만 보냈을 때(2026-09-17 리뷰 후속 — truncated 필드).</summary>
        public static string HintTruncated => Loc.T("최근 2000건만 보여요");   // 해요체(캐릭터 앱 C7 — 대화 기록 창)

        /// <summary>빈 화면에 띄울 안내 문구. 행이 하나라도 있으면 null(안내 없음 — 끊겨도 받아둔 행은 남긴다).</summary>
        public static string EmptyHint(bool serverConnected, int rowCount)
        {
            if (rowCount > 0) return null;
            return serverConnected ? HintNoLogs : HintWaitingServer;
        }

        /// <summary>푸시된 행을 붙여야 하는가 — 유효한 id이고 아직 그려지지 않은 것만.</summary>
        public static bool ShouldAppend(IEnumerable<int> knownIds, int newId)
        {
            if (newId <= 0) return false;   // JsonUtility는 누락 필드를 0으로 채운다
            if (knownIds == null) return true;
            foreach (var id in knownIds)
                if (id == newId) return false;
            return true;
        }

        /// <summary>
        /// 세션 창(2026-10-08) — 푸시 행의 세션(sessionId)과 보고 있는 세션(currentSessionId)이 둘 다 알려져 있고(0보다 큼) 다르면 붙이지 않는다
        /// (웹에서 전환한 뒤 온 선톡 등). 어느 쪽이든 0(구버전 서버·세션을 아직 모름)이면 세션 조건 없이 기존 규칙만 본다.
        /// </summary>
        public static bool ShouldAppend(IEnumerable<int> knownIds, int newId, int sessionId, int currentSessionId)
        {
            if (sessionId > 0 && currentSessionId > 0 && sessionId != currentSessionId) return false;
            return ShouldAppend(knownIds, newId);
        }
    }
}
