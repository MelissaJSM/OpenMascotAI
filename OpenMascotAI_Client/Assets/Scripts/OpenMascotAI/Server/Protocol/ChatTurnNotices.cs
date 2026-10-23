// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/ChatTurnNotices.cs
// 채팅 턴 말풍선 문구(C1) — 전송 직후 띄우는 "생각 중…"(✕로 취소할 수 있게)과, 서버 error op의 message를 사람 말로 감싼 안내
// (사유 한 줄 + 어디를 보면 되는지)와 그 표시 시간. ServerClient(SendMessageToServer·Protocol의 error 분기)가 부른다. 순수.
// 어디를 보면 되는지는 관리 패널 홈의 서버 상태다(스펙 2026-10-16 character-app-ui §5-2·§14-26, 캐릭터 앱 C9 — 옛 '모니터링 탭의 LLM 로그'는 이제 없는 이름이다:
// 모니터링 탭은 홈이 됐고 대화 모델 기록은 고급 '기록·진단'이다). 홈 이름은 부르는 쪽이 Intro/Model/PanelScreens.Home으로 넘긴다(이 어셈블리는 Intro를 모른다).
// EN: Speech-bubble copy for a chat turn (C1): the "thinking…" status shown right after sending (so the bubble's ✕ can cancel it)
//     and the human-readable wrapper for the server's error frame (one-line reason + where to look — the control panel's Home) with its
//     display time. Pure.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Text;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>
    /// 채팅 턴의 말풍선 문구. 서버의 error 프레임은 message(예외 문자열)를 그대로 싣는다 — 줄바꿈·긴 본문이 섞일 수 있어
    /// 한 줄로 접고 길면 자른다. 화면 문구는 번역 대상(Loc), 사유는 서버가 보낸 그대로(번역하지 않는다).
    /// </summary>
    public static class ChatTurnNotices
    {
        /// <summary>사유를 이 글자 수까지만 보인다 — 넘으면 자르고 말줄임표 한 글자를 붙인다(전문은 서버 LLM 로그에 있다).</summary>
        public const int MaxReasonChars = 120;
        /// <summary>오류 말풍선을 띄워 두는 최소 시간(초).</summary>
        public const float MinErrorSeconds = 5f;
        /// <summary>오류 말풍선을 띄워 두는 최대 시간(초).</summary>
        public const float MaxErrorSeconds = 8f;
        /// <summary>이 글자 수마다 1초씩 더 띄운다(최소~최대 사이에서).</summary>
        const float CharsPerExtraSecond = 25f;

        /// <summary>채팅을 보낸 직후 첫 문장 전까지 말풍선에 띄우는 상태 문구 — 말풍선 ✕로 응답 생성을 취소할 수 있다.</summary>
        public static string Thinking => Loc.T("생각 중…");

        /// <summary>
        /// 서버 error op 말풍선 — "답을 만들지 못했어요: {사유}" + 관리 패널 홈에서 서버 상태를 보라는 안내(스펙 §5-2). 사유가 비면 사유 없이 같은 안내.
        /// homeScreen = 관리 패널 홈 탭 이름(Intro/Model/PanelScreens.Home — 번역된 이름, 문구 게이트 ④가 관리 패널 번역과 대조한다).
        /// </summary>
        public static string ServerError(string serverMessage, string homeScreen)
        {
            var reason = Reason(serverMessage);
            return reason.Length == 0
                ? Loc.F("답을 만들지 못했어요. 관리 패널 {0}에서 서버 상태를 확인해 주세요.", homeScreen)
                : Loc.F("답을 만들지 못했어요: {0}\n관리 패널 {1}에서 서버 상태를 확인해 주세요.", reason, homeScreen);
        }

        /// <summary>서버 사유를 한 줄로 — 줄바꿈·탭·연속 공백을 공백 하나로 접고 앞뒤를 다듬은 뒤, MaxReasonChars를 넘으면 잘라 "…"를 붙인다.</summary>
        public static string Reason(string message)
        {
            if (string.IsNullOrEmpty(message)) return "";
            var sb = new StringBuilder(message.Length);
            bool pendingSpace = false;
            foreach (char c in message)
            {
                if (char.IsWhiteSpace(c)) { pendingSpace = sb.Length > 0; continue; }
                if (pendingSpace) { sb.Append(' '); pendingSpace = false; }
                sb.Append(c);
            }
            if (sb.Length > MaxReasonChars)
            {
                sb.Length = MaxReasonChars;
                sb.Append('…');
            }
            return sb.ToString();
        }

        /// <summary>오류 말풍선을 띄워 둘 시간(초) — 글이 길수록 길게, MinErrorSeconds~MaxErrorSeconds.</summary>
        public static float ErrorSeconds(string text)
        {
            int n = text?.Length ?? 0;
            float s = MinErrorSeconds + n / CharsPerExtraSecond;
            return Math.Min(MaxErrorSeconds, Math.Max(MinErrorSeconds, s));
        }
    }
}
