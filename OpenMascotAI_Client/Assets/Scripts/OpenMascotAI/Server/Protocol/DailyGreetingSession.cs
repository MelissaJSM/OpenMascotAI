// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/DailyGreetingSession.cs
// 하루 첫 인사(보고서 F22)의 클라 판정 — 연결 하나에서 greeting op를 보낼지(설정 켬·오늘 인사 기록 없음·이번 연결에서 아직 안 보냄)와
// greeting_result를 받았을 때 "그날 인사함"으로 기록할 날짜(spoken·already_greeted일 때만 — 보낼 때 기록하면 끊긴 인사를 다시 못 한다,
// S7 검토 (b)). 결과 없이 끊기면(구 서버는 op를 몰라 결과가 없다) 다음 연결에서 다시 보낸다. 날짜는 클라 현지 날짜(yyyy-MM-dd)로,
// 보낸 시점의 날짜를 기록한다(자정 직전에 보낸 인사의 결과가 자정 뒤에 와도 그날 몫으로 남게).
// ServerClient(헬스 OK·greeting_result·끊김)가 쓴다. Server.Protocol asmdef — EditMode 테스트 대상. 메인 스레드 전용.
// EN: Client-side rules for the first greeting of the day (F22): whether to send the greeting op on this connection and which
//     date to record when greeting_result says it was spoken or already greeted (never on send). Without a result (disconnect,
//     old server) the next connection tries again. Dates are the client's local yyyy-MM-dd at send time.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Globalization;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>연결 수명 동안의 하루 첫 인사 상태(순수).</summary>
    public sealed class DailyGreetingSession
    {
        /// <summary>날짜 기록 형식(서버 greeting_state.json·기억 항목과 같은 yyyy-MM-dd).</summary>
        public const string DateFormat = "yyyy-MM-dd";
        /// <summary>서버 greeting_result.reason — 말했다.</summary>
        public const string ReasonSpoken = "spoken";
        /// <summary>서버 greeting_result.reason — 오늘 이미 인사했다(다른 클라이언트·이전 실행).</summary>
        public const string ReasonAlreadyGreeted = "already_greeted";

        bool _triedThisConnection;   // 이번 연결에서 이미 보냈다(결과와 무관) — 끊기면 지운다
        string _pendingDate;         // 결과를 기다리는 인사의 날짜(보낸 시점) — 없으면 null

        /// <summary>현지 시각 → 기록 날짜 문자열.</summary>
        public static string DateOf(DateTime local) => local.ToString(DateFormat, CultureInfo.InvariantCulture);

        /// <summary>결과를 기다리는 인사가 있는가.</summary>
        public bool Pending => _pendingDate != null;

        /// <summary>
        /// 이번 연결에서 인사를 보낼지 — 켜져 있고, 오늘 인사했다는 기록이 없고, 이번 연결에서 아직 보내지 않았을 때 true(보낸 것으로 표시하고
        /// 그 날짜를 결과 대기로 기억한다). 같은 연결에서는 결과가 무엇이든 다시 보내지 않는다.
        /// </summary>
        public bool TryBegin(bool enabled, string lastGreetingDate, string today)
        {
            if (!enabled || _triedThisConnection || string.IsNullOrEmpty(today)) return false;
            if (string.Equals(lastGreetingDate ?? "", today, StringComparison.Ordinal)) return false;
            _triedThisConnection = true;
            _pendingDate = today;
            return true;
        }

        /// <summary>
        /// 잠금 때문에 미뤘던 인사를 지금 보낼지 — 기다리는 인사가 있고 설정이 여전히 켜져 있을 때만 true. 그사이 "하루 첫 인사"를 껐으면
        /// 기다리던 인사를 거두고 false(이번 연결에서는 다시 보내지 않는다, K8 검토 5).
        /// </summary>
        public bool ConfirmDeferred(bool enabled)
        {
            if (_pendingDate == null) return false;
            if (enabled) return true;
            _pendingDate = null;
            return false;
        }

        /// <summary>greeting_result → 기록할 날짜(보낼 때의 날짜) 또는 null. spoken이거나 reason이 spoken·already_greeted일 때만 날짜를 준다.
        /// 기다리는 인사가 없으면 null.</summary>
        public string OnResult(bool spoken, string reason)
        {
            var date = _pendingDate;
            _pendingDate = null;
            return date != null && CountsAsGreeted(spoken, reason) ? date : null;
        }

        /// <summary>연결이 끊겼다 — 결과를 못 받은 인사는 잊고, 다음 연결에서 다시 판정한다.</summary>
        public void OnDisconnected()
        {
            _triedThisConnection = false;
            _pendingDate = null;
        }

        /// <summary>그날 인사를 마친 것으로 볼 결과인가(S7 검토 (b)).</summary>
        public static bool CountsAsGreeted(bool spoken, string reason)
            => spoken || reason == ReasonSpoken || reason == ReasonAlreadyGreeted;
    }
}
