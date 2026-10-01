// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/ChatLogFilter.cs
// 로그창 "대화만 보기" 필터의 순수 판정 — LogData.user가 서버 센티널 "System:BackgroundEvent"(선톡 턴)인지로 가른다.
// LogController(Rows/Live)가 행을 그릴 때 ShouldShow를 부르고, 사용자 말풍선 자리에는 DisplayUserText(마커 대신 캡션, C12)를 쓴다.
// 순수 C#(Server.Protocol asmdef, EditMode 테스트 대상).
// EN: Pure predicate for the log window's "conversation only" filter: a row is a background (proactive) turn when
//     its user field equals the server sentinel. Used by LogController when rendering rows.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>
    /// 로그창 '대화만 보기' 필터.
    ///
    /// 서버는 사용자가 직접 친 대화가 아닌 턴 — 윈도우 알림 감지·화면 관찰로 캐릭터가
    /// 먼저 말을 건 경우 — 를 user 필드에 <see cref="BackgroundEventUser"/>를 넣어
    /// 기록한다(Core/server/handlers/notification.py · observe.py의 record_log).
    /// 그 한 문자열이 유일한 구분자라 DB 스키마를 건드리지 않고 걸러낼 수 있다.
    ///
    /// 정확히 일치할 때만 배경 이벤트로 본다 — 사용자가 그 문구를 대화 중에 인용해도
    /// 자기 말이 사라지면 안 된다.
    /// </summary>
    public static class ChatLogFilter
    {
        /// <summary>서버가 배경 이벤트 턴의 user 필드에 넣는 값. 서버와의 계약이라 바꾸려면 양쪽을 함께 고쳐야 한다.</summary>
        public const string BackgroundEventUser = "System:BackgroundEvent";

        /// <summary>이 턴이 사용자가 아니라 시스템이 띄운 것인가.</summary>
        public static bool IsBackgroundEvent(string user)
            => string.Equals(user, BackgroundEventUser, StringComparison.Ordinal);

        /// <summary>
        /// 먼저 말 건 턴의 사용자 말풍선 자리에 보일 캡션(C12) — 마커 원문(System:BackgroundEvent)이 그대로 보였다. 관찰(화면)과
        /// 알림 감지는 서버가 같은 마커로 기록해 로그만으로는 구분할 수 없으므로 둘 다 맞는 한 문장으로 쓴다.
        /// </summary>
        public static string BackgroundCaption => Loc.T("화면이나 알림을 보고 먼저 말함");

        /// <summary>사용자 칸 표시 문구 — 마커면 캡션, 아니면 원문 그대로(null은 ""). 마커 상수 자체는 서버 계약이라 바꾸지 않는다.</summary>
        public static string DisplayUserText(string user)
            => IsBackgroundEvent(user) ? BackgroundCaption : (user ?? "");

        /// <summary>지금 필터 상태에서 이 턴을 로그창에 그려야 하는가.</summary>
        /// <param name="user">LogData.user</param>
        /// <param name="conversationOnly">'대화만 보기'가 켜져 있는가</param>
        public static bool ShouldShow(string user, bool conversationOnly)
            => !conversationOnly || !IsBackgroundEvent(user);
    }
}
