// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/AccessToken.cs
// 서버 접속 토큰(보안 S2 2단계)의 클라 쪽 순수 규칙 — 입력값 정리·형식(서버 config_service.access_token_problem과 같은 규칙)·
// 서버 탭 안내 문구, 그리고 접속이 거부됐는지 가리는 /health 확인 결과 판정(401 토큰 틀림·429 실패가 많음)과 재접속 간격.
// ClientWebSocket은 핸드셰이크 거부(401·429)의 상태 코드를 예외에 남기지 않아, 접속이 실패하면 ServerClient가 /health를
// Bearer 머리글과 함께 한 번 물어 그 응답으로 가른다. 거부면 재접속을 길게 미뤄 서버의 주소별 실패 한도(1분 10회)를 넘지 않는다.
// Server.Protocol asmdef(엔진 비의존) — EditMode 테스트 대상.
// EN: Pure client-side rules for the optional server access token: input normalisation and format (same as the server's
//     validator), server-tab hint copy, classification of the /health probe used after a failed WebSocket connect (401 wrong
//     token, 429 too many failures) and the reconnect delay that keeps the client under the server's failure limit.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Globalization;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>접속 토큰 입력 규칙 — 길이·문자 집합은 서버(관리 패널이 만드는 토큰)와 같다. 토큰 값 자체는 어디에도 출력하지 않는다.</summary>
    public static class AccessTokenRules
    {
        /// <summary>토큰 최소 길이(서버 ACCESS_TOKEN_MIN_CHARS).</summary>
        public const int MinChars = 16;
        /// <summary>토큰 최대 길이(서버 ACCESS_TOKEN_MAX_CHARS).</summary>
        public const int MaxChars = 128;

        /// <summary>입력값 정리 — 앞뒤 공백(붙여 넣을 때 딸려 오는 줄바꿈 포함)을 지운다. null은 빈 문자열.</summary>
        public static string Normalize(string raw) => (raw ?? "").Trim();

        /// <summary>서버가 받아 주는 모양인가 — 정리한 값이 MinChars~MaxChars자이고 영문·숫자와 . _ ~ - 만 쓴다.</summary>
        public static bool IsWellFormed(string token)
        {
            var t = Normalize(token);
            if (t.Length < MinChars || t.Length > MaxChars) return false;
            foreach (char c in t)
            {
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')
                          || c == '.' || c == '_' || c == '~' || c == '-';
                if (!ok) return false;
            }
            return true;
        }

        /// <summary>
        /// HTTP 머리글(Authorization: Bearer)에 실을 수 있는 값인가 — 정리한 값의 모든 글자가 공백·눈에 보이는 ASCII(0x20~0x7E)일 때만(빈 값은 true).
        /// 한글 같은 ASCII 밖 글자나 제어 문자가 든 값을 UnityWebRequest.SetRequestHeader에 넘기면 요청을 만들다 실패해 그 코루틴이 멈춘다 —
        /// 저장된 접속 코드에 한글이 섞이면 시작 화면의 서버 확인이 거기서 멈출 수 있었다(점검 2026-11-17 K-7). 형식 검사(IsWellFormed)보다 느슨하다:
        /// 형식이 틀려도 실을 수는 있는 값은 그대로 보내 서버가 거절하게 둔다(안내는 '접속 코드가 맞지 않아요').
        /// </summary>
        public static bool IsHeaderSafe(string token)
        {
            foreach (char c in Normalize(token))
                if (c < 0x20 || c > 0x7E) return false;
            return true;
        }

        /// <summary>머리글에 실을 수 없는 글자가 든 접속 코드를 만났을 때 한 번 띄우는 말풍선 안내(K-7) — 무슨 일인지·할 일.</summary>
        public static string UnusableNotice => Loc.T("접속 코드에 쓸 수 없는 글자(한글 등)가 들어 있어요. 설정 창 '서버 연결' 탭에서 접속 코드를 다시 붙여 넣어 주세요.");

        /// <summary>
        /// 서버 연결 탭 '접속 코드' 행 아래의 기본 안내(스펙 2026-10-16 character-app-ui §3-5 — 옛 '접속 토큰', 캐릭터 앱 C4c). 관리 패널 화면 이름 '기기 연결'은
        /// Intro/Model/PanelScreens.Devices와 같은 말(이 어셈블리는 Intro를 참조하지 않아 글로 둔다). 씬에 구운 같은 줄의 글(Settings/SettingsLayoutSpec.AccessCodeHint)과
        /// 같은 글이다 — EditMode UiText/SceneTextSourcesTests가 견준다.
        /// </summary>
        public static string DefaultHint => Loc.T("다른 컴퓨터의 서버에 붙을 때만 넣어요. 서버 PC 관리 패널 '기기 연결'에서 만든 코드를 붙여 넣으세요.");

        /// <summary>형식이 맞지 않을 때의 안내 — 서버 규칙을 그대로 알려 준다.</summary>
        public static string FormatHint => Loc.F("접속 코드는 {0}~{1}자의 영문·숫자와 . _ ~ - 만 쓸 수 있어요", MinChars, MaxChars);

        /// <summary>입력값에 맞는 안내 줄 — 비었거나 형식이 맞으면 기본 안내, 형식이 틀리면 형식 안내.</summary>
        public static string Hint(string token) => HintIsWarning(token) ? FormatHint : DefaultHint;

        /// <summary>안내 줄을 경고 색으로 칠할지 — 값이 있는데 형식이 틀렸을 때만.</summary>
        public static bool HintIsWarning(string token) => Normalize(token).Length > 0 && !IsWellFormed(token);
    }

    /// <summary>접속 실패 뒤 /health 확인 한 번의 판정.</summary>
    public enum AccessVerdict
    {
        /// <summary>서버가 응답했고 토큰 문제는 아니다(200·503 등) — 접속 실패는 다른 이유다.</summary>
        Reachable,
        /// <summary>응답을 받지 못했다(서버 꺼짐·주소 틀림·시간 초과) — 토큰과 무관하다.</summary>
        Unreachable,
        /// <summary>401 — 접속 토큰이 없거나 틀렸다.</summary>
        TokenRejected,
        /// <summary>429 — 토큰이 여러 번 틀려 서버가 이 주소를 잠시 막았다.</summary>
        RateLimited,
    }

    /// <summary>접속 거부 판정과 재접속 간격(보안 S2 2단계, S7 검토 (d)).</summary>
    public static class AccessProbe
    {
        /// <summary>거부된 뒤 다시 시도하기까지의 최소 간격(초) — 서버의 주소별 실패 창(60초)과 같아 한 창에 1~2번만 시도한다.</summary>
        public const float DeniedRetrySec = 60f;
        /// <summary>Retry-After를 믿는 상한(초) — 그보다 긴 값은 이 값으로 줄인다.</summary>
        public const float MaxRetryAfterSec = 300f;

        /// <summary>/health 확인 결과 → 판정. 전송 오류·응답 코드 없음은 Unreachable, 401은 TokenRejected, 429는 RateLimited, 그 밖의 응답은 Reachable.</summary>
        public static AccessVerdict Classify(long status, bool transportError)
        {
            if (transportError || status <= 0) return AccessVerdict.Unreachable;
            if (status == 401) return AccessVerdict.TokenRejected;
            if (status == 429) return AccessVerdict.RateLimited;
            return AccessVerdict.Reachable;
        }

        /// <summary>토큰 문제로 거부됐는가(TokenRejected·RateLimited).</summary>
        public static bool IsDenied(AccessVerdict verdict)
            => verdict == AccessVerdict.TokenRejected || verdict == AccessVerdict.RateLimited;

        /// <summary>Retry-After 머리글(초 단위 정수)을 읽는다 — 없거나 숫자가 아니면 0, 음수는 0, MaxRetryAfterSec을 넘으면 그 값.</summary>
        public static float ParseRetryAfter(string header)
        {
            if (!int.TryParse((header ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int sec) || sec <= 0) return 0f;
            return Math.Min(sec, MaxRetryAfterSec);
        }

        /// <summary>
        /// 다음 재접속까지 기다릴 초. 거부가 아니면 지금 백오프 그대로. 토큰이 틀렸으면 백오프와 DeniedRetrySec 중 큰 값,
        /// 실패가 많아 막혔으면 Retry-After까지 더해 셋 중 가장 큰 값(상한 MaxRetryAfterSec) — 몰아서 다시 틀려 막힘이 길어지지 않게.
        /// </summary>
        public static float NextDelay(AccessVerdict verdict, float backoff, float retryAfterSec)
        {
            if (!IsDenied(verdict)) return backoff;
            float wait = Math.Max(backoff, DeniedRetrySec);
            if (verdict == AccessVerdict.RateLimited) wait = Math.Max(wait, retryAfterSec);
            return Math.Min(wait, MaxRetryAfterSec);
        }

        /// <summary>서버 연결 탭 상태 줄 문구 — 거부일 때만, 아니면 빈 문자열(용어 '접속 코드' — 스펙 2026-10-16 character-app-ui §5-2).</summary>
        public static string StatusText(AccessVerdict verdict)
        {
            switch (verdict)
            {
                case AccessVerdict.TokenRejected: return Loc.T("접속 코드가 맞지 않아요");
                case AccessVerdict.RateLimited: return Loc.T("접속 코드가 여러 번 틀려 잠시 기다리는 중이에요");
                default: return "";
            }
        }

        /// <summary>처음 거부됐을 때 한 번 띄우는 말풍선 안내(사람 이름 없이 — 무슨 일인지·할 일).</summary>
        public static string Notice => Loc.T("서버가 접속을 거절했어요. 설정 창 '서버 연결' 탭의 접속 코드를 확인해 주세요.");
    }
}
