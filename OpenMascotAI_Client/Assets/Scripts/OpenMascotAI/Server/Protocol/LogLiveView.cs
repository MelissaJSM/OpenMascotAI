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

        /// <summary>캐릭터가 답하는 중이라 서버가 목록 요청에 아직 답하지 못할 때(점검 2026-11-17 K-2) — 서버는 진행 중인 턴 뒤에 목록을 돌려주는데
        /// 클라는 10초 뒤 빈 응답으로 끝내, 전에는 "저장된 대화가 없어요"로 보였다. 턴이 끝나면 창이 스스로 다시 읽는다.</summary>
        public static string HintServerBusy => Loc.T("캐릭터가 답하는 중이에요. 끝나면 대화 기록을 불러와요.");

        /// <summary>연결돼 있고 캐릭터가 답하는 중도 아닌데 목록 응답이 오지 않았을 때(시간 초과) — "저장된 대화 없음"과 구분한다(K-2).</summary>
        public static string HintLoadFailed => Loc.T("대화 기록을 불러오지 못했어요. 창을 닫았다가 다시 열어 주세요.");

        /// <summary>목록을 요청한 직후(응답 전)의 안내 — 미연결이면 연결 대기, 캐릭터가 답하는 중이면 그 안내, 그 밖에는 비워 둔다(null —
        /// "대화 없음"이 먼저 깜빡이지 않게).</summary>
        public static string PendingHint(bool serverConnected, bool serverBusy)
        {
            if (!serverConnected) return HintWaitingServer;
            return serverBusy ? HintServerBusy : null;
        }

        /// <summary>목록 응답이 시간 초과로 끝났을 때의 안내(K-2) — 미연결이면 연결 대기, 캐릭터가 답하는 중이었으면(보낼 때든 지금이든) 그 안내,
        /// 그 밖에는 "불러오지 못했어요". 어느 쪽도 "저장된 대화가 없어요"가 아니다(서버가 답하지 않았을 뿐이다).</summary>
        public static string TimedOutHint(bool serverConnected, bool serverBusy)
        {
            if (!serverConnected) return HintWaitingServer;
            return serverBusy ? HintServerBusy : HintLoadFailed;
        }

        /// <summary>답하는 중이라 못 읽은 목록을 지금 다시 읽을 것인가(K-2) — 기다리는 중이고, 연결돼 있고, 캐릭터가 답을 끝냈을 때만.</summary>
        public static bool ShouldReloadAfterBusy(bool waitingForIdle, bool serverConnected, bool serverBusy)
            => waitingForIdle && serverConnected && !serverBusy;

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
