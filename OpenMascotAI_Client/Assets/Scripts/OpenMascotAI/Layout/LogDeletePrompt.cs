// ──────────────────────────────────────────────────────────────────────────────
// Layout/LogDeletePrompt.cs
// 로그창 삭제 확인 카드의 상태(C5) — 툴바 [전체 삭제]와 말풍선 우클릭 '대화 한 건 삭제'(옛 '대화 삭제')가 같은 확인 카드(LogPanel/AllDeleteAlert)를 쓴다.
// 세 번째 모드 = 세션 삭제(2026-10-08) — 로그 창 왼쪽 대화 목록의 우클릭 '이 대화 삭제'도 같은 카드다.
// 어느 쪽으로 열렸는지(한 건이면 그 로그 id, 세션이면 그 세션 id)와 카드 문구·머리(그 카드를 연 버튼·메뉴 이름 — 캐릭터 앱 C9)를 들고, [삭제]/[취소] 응답을
// 할 일로 바꾼다. 순수.
// 서버는 로그를 지울 때 그 대화에서 추출한 기억도 지운다(직접 적은 기억은 남는다) — 세 문구 모두 그 사실을 알린다. 한 건(로그 한 줄 — 내 말과 그 답, 캐릭터가
// 먼저 건 말이면 그 말 하나 — LogController.Rows가 한 항목에 쌓는다)과 세션(그 대화의 모든 말)은 카드 머리('대화 한 건 삭제'·'이 대화 삭제')와 글로 가른다(캐릭터 앱
// C9 — C7·C8 검토 후속 I-4: 둘 다 '이 대화를 지울까요?'로 읽혔고, 세션 쪽 '목록에서 지울까요'는 영구 삭제를 가볍게 들리게 했다). 한 건 글의 옛 괄호 '(내 말과 그 답)'은
// 캐릭터가 먼저 건 말 행에 맞지 않아 뺐다(캐릭터 앱 C10 — C9 검토 후속).
// 전체 삭제 문구(AllMessage)는 씬 카드 문구의 원문이기도 하다(LogDeleteConfirmBaker가 굽고 SelfCheck로 대조 — 2026-10-23 캐릭터 앱 C7이 세 문구를 해요체로 바꾸며
// 씬 글은 SettingsLayoutSpec.ChatHistoryDeleteAllText(같은 글 — EditMode UiText/SceneTextSourcesTests가 맞춘다)로 SettingsLayoutBaker가 바꿨다).
// 전체 삭제가 실패하면 창 안에 이유 후보와 할 일을 적은 한 줄(AllFailedLine — 스펙 2026-10-16 character-app-ui §5-2·§9-4, 캐릭터 앱 C6)을 보인다 — 서버 응답에는
// ok만 있어 이유를 모른다(사유 코드는 2단계). 말풍선 대사는 그대로 둔다.
// EN: State of the log window's delete confirmation card (C5): one card serves "delete all", the per-entry "delete" item,
//     and (2026-10-08) deleting a session from the session list; remembers which (and the log or session id), provides the
//     copy (all warn that extracted memories go too), and turns the Delete/Cancel answer into the action to run. Pure.
//     AllMessage is also the baked scene text. AllFailedLine is the in-window line shown when deleting everything fails.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>확인 카드 응답의 결과 — 할 일.</summary>
    public enum LogDeleteAction
    {
        /// <summary>아무것도 하지 않는다(취소).</summary>
        None,
        /// <summary>카드를 연 한 건(LastAnsweredId)을 지운다.</summary>
        DeleteOne,
        /// <summary>전체를 지운다.</summary>
        DeleteAll,
        /// <summary>카드를 연 대화 세션(LastAnsweredSessionId)을 지운다 — 로그 창 왼쪽 목록의 '이 대화 삭제'(2026-10-08).</summary>
        DeleteSession,
    }

    /// <summary>
    /// 삭제 확인 카드 상태. 기본은 전체 삭제 모드 — 카드를 열 때마다 BeginAll/BeginOne/BeginSession이 모드를 다시 정하므로
    /// 한 건 삭제로 열었던 카드를 툴바 [전체 삭제]로 다시 열어도 한 건 문구가 남지 않는다.
    /// </summary>
    public sealed class LogDeletePrompt
    {
        /// <summary>전체 삭제 문구(번역 키·씬 원문).</summary>
        public const string AllMessage = "대화 기록을 모두 지울까요?\n이 대화들에서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.\n(직접 적은 기억은 남아요)";   // loc-key
        /// <summary>한 건 삭제 문구(번역 키) — 지우는 것은 로그 한 줄(내 말과 그 답, 캐릭터가 먼저 건 말이면 그 말 하나 — 그래서 괄호로 풀지 않는다, 캐릭터 앱 C10)이다.</summary>
        public const string OneMessage = "이 대화 한 건을 지울까요?\n여기서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.";   // loc-key
        /// <summary>세션 삭제 문구(번역 키) — 대화 기록 창 왼쪽 목록의 '이 대화 삭제'(스펙 2026-10-08 §6-2). 그 대화의 모든 말이 지워진다.</summary>
        public const string SessionMessage = "이 대화를 지울까요?\n이 대화의 모든 말과 거기서 뽑아낸 기억이 지워지고 되돌릴 수 없어요.";   // loc-key

        /// <summary>전체 삭제 카드 머리 — 툴바 [전체 삭제] 버튼 이름(씬 글과 같은 번역 키).</summary>
        public const string AllTitle = "전체 삭제";   // loc-key
        /// <summary>한 건 삭제 카드 머리 — 말풍선 우클릭 메뉴 '대화 한 건 삭제'(LogController가 그 항목 이름으로도 쓴다 — 옛 '대화 삭제'는 세션 '이 대화 삭제'와 헷갈렸다, I-4).</summary>
        public const string OneTitle = "대화 한 건 삭제";   // loc-key
        /// <summary>세션 삭제 카드 머리 — 왼쪽 대화 목록 우클릭 메뉴 '이 대화 삭제'(LogController.Sessions가 그 항목 이름으로도 쓴다).</summary>
        public const string SessionTitle = "이 대화 삭제";   // loc-key

        int _pendingId;          // 한 건 삭제 대상 로그 id(0 = 아님)
        int _pendingSessionId;   // 세션 삭제 대상 세션 id(0 = 아님) — 둘 중 많아야 하나만 0보다 크고, 둘 다 0이면 전체 삭제 모드

        /// <summary>한 건 삭제 확인으로 열려 있는가.</summary>
        public bool IsSingle => _pendingId > 0;
        /// <summary>세션 삭제 확인으로 열려 있는가.</summary>
        public bool IsSession => _pendingSessionId > 0;
        /// <summary>한 건 삭제 대상 로그 id(다른 모드면 0).</summary>
        public int PendingId => _pendingId;
        /// <summary>세션 삭제 대상 세션 id(다른 모드면 0).</summary>
        public int PendingSessionId => _pendingSessionId;
        /// <summary>마지막으로 [삭제]를 받은 한 건의 로그 id — Answer가 DeleteOne을 돌려준 뒤 호출부가 읽는다.</summary>
        public int LastAnsweredId { get; private set; }
        /// <summary>마지막으로 [삭제]를 받은 세션 id — Answer가 DeleteSession을 돌려준 뒤 호출부가 읽는다.</summary>
        public int LastAnsweredSessionId { get; private set; }

        /// <summary>지금 카드에 보일 문구(현재 언어).</summary>
        public string Message => IsSession ? Loc.T(SessionMessage) : IsSingle ? Loc.T(OneMessage) : Loc.T(AllMessage);

        /// <summary>
        /// 지금 카드 머리(현재 언어) — 카드를 연 버튼·메뉴 이름(하려던 일 — 캐릭터 앱 C9: 옛 머리는 알림 팝업 프리팹의 '알림'이었다. 실패 알림 제목과 같은 규칙).
        /// </summary>
        public string Title => IsSession ? Loc.T(SessionTitle) : IsSingle ? Loc.T(OneTitle) : Loc.T(AllTitle);

        /// <summary>
        /// 전체 삭제가 실패했을 때 창 안에 보일 한 줄(스펙 §5-2·§9-4) — 이유 후보 둘(연결이 끊김·자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못함 — 그때는 지우지
        /// 않는다)과 할 일(관리 패널의 그 탭에서 확인). dataTab = 관리 패널 '데이터' 탭 이름(Intro/Model/PanelScreens.Data — 이 어셈블리는 Intro를 모른다).
        /// </summary>
        public static string AllFailedLine(string dataTab)
            => Loc.F("대화 기록을 지우지 못했어요. 연결이 끊겼거나, 자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못했을 수 있어요(그때는 지우지 않아요). 관리 패널 '{0}' 탭에서 확인해 주세요.", dataTab);

        /// <summary>툴바 [전체 삭제]로 연다.</summary>
        public void BeginAll() { _pendingId = 0; _pendingSessionId = 0; }

        /// <summary>우클릭 '대화 한 건 삭제'로 연다. id가 유효하지 않으면(0 이하) 열지 않고 false.</summary>
        public bool BeginOne(int logId)
        {
            if (logId <= 0) return false;
            _pendingId = logId;
            _pendingSessionId = 0;
            return true;
        }

        /// <summary>목록 우클릭 '이 대화 삭제'로 연다. id가 유효하지 않으면 열지 않고 false.</summary>
        public bool BeginSession(int sessionId)
        {
            if (sessionId <= 0) return false;
            _pendingSessionId = sessionId;
            _pendingId = 0;
            return true;
        }

        /// <summary>[삭제](true)/[취소](false) 응답 — 할 일을 돌려주고 전체 모드로 돌아간다.</summary>
        public LogDeleteAction Answer(bool confirm)
        {
            int id = _pendingId, sid = _pendingSessionId;
            _pendingId = 0;
            _pendingSessionId = 0;
            if (!confirm) return LogDeleteAction.None;
            if (sid > 0) { LastAnsweredSessionId = sid; return LogDeleteAction.DeleteSession; }
            if (id > 0) { LastAnsweredId = id; return LogDeleteAction.DeleteOne; }
            return LogDeleteAction.DeleteAll;
        }

        /// <summary>로그창이 닫힐 때 — 응답 없이 전체 모드로 돌아간다. 카드의 ✕는 카드만 끄고 이것을 부르지 않는다
        /// (남은 모드는 다음에 열 때 BeginAll/BeginOne/BeginSession이 다시 정한다).</summary>
        public void Reset() { _pendingId = 0; _pendingSessionId = 0; }
    }
}
