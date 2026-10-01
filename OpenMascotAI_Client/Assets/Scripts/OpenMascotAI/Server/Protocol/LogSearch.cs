// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/LogSearch.cs
// 로그창 검색(C12)의 순수 규칙 — 검색어 정리(Normalize), 부분 일치(Matches, 대소문자 무시), 빈 결과 안내(EmptyHint), 결과 강조(Highlight, TMP 서식),
// 사용자 글을 서식 없이 글자 그대로 보이게 감싸기(Literal — 검색어 "<b>"가 굵게 읽히지 않게).
// GUI/Log/LogController가 툴바 검색 칸의 Enter로 서버 log_query에 q를 실어 보내고, 받은 목록·실시간 푸시를 같은 규칙으로 한 번 더 거른다
// (q를 모르는 구버전 서버여도 결과만 보이게). Server.Protocol asmdef — EditMode 테스트 대상.
// EN: Pure rules for the log window search: query normalisation, case-insensitive partial match (also applied client-side so an
//     older server that ignores q still shows only results), the empty-result hint, TMP highlight markup and Literal (noparse
//     wrapping that stays safe even when the text itself contains a closing noparse tag).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Text;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>
    /// 로그 검색 규칙. 서버 계약(S7): log_query 요청의 선택 필드 q(문자열, 부분 일치) — 없거나 빈 문자열이면 기존 동작(전체).
    /// 클라 쪽 일치 판정은 서버 LIKE와 같은 뜻(부분 일치, 대소문자 무시)이라 서버 결과를 지우지 않는다.
    /// </summary>
    public static class LogSearch
    {
        /// <summary>검색어 최대 길이 — 그보다 긴 입력은 자른다(서버 쿼리·강조 비용 상한).</summary>
        public const int MaxQueryLength = 100;

        // TMP 서식 끄기 구간. 그 안에서 TMP가 알아보는 태그는 닫는 태그(</noparse>, 대소문자 무시) 하나뿐이다.
        const string NoParseOpen = "<noparse>", NoParseClose = "</noparse>";
        /// <summary>닫는 태그에서 '&lt;' 뒤 글자 — 글 속 '&lt;' 바로 뒤에 이것이 오면 그 자리에서 구간을 나눈다(Literal).</summary>
        const string SlashNoParse = "/noparse";

        /// <summary>검색어 정리 — 앞뒤 공백을 떼고, 비면 null(= 검색 아님), 너무 길면 자른다. 가운데 공백은 그대로 둔다.</summary>
        public static string Normalize(string raw)
        {
            if (raw == null) return null;
            var q = raw.Trim();
            if (q.Length == 0) return null;
            return q.Length > MaxQueryLength ? q.Substring(0, MaxQueryLength) : q;
        }

        /// <summary>
        /// 사용자 말·캐릭터 답 중 한쪽에라도 검색어가 들어 있는가(대소문자 무시). 검색어가 없으면 언제나 true.
        /// 먼저 말 건 턴의 user 칸은 표식(<see cref="ChatLogFilter.BackgroundEventUser"/>)이라 찾지 않는다 — 서버 log_query(q)와 같은 규칙
        /// (화면엔 표식 대신 캡션이 보이니 "System"으로 찾았는데 그 턴이 걸리면 이상하다). 그 턴의 캐릭터 답은 그대로 찾는다.
        /// </summary>
        public static bool Matches(string user, string assistant, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            bool userSearchable = !ChatLogFilter.IsBackgroundEvent(user);
            return (userSearchable && Contains(user, query)) || Contains(assistant, query);
        }

        /// <summary>
        /// 빈 화면 안내 — 행이 있으면 null. 검색 중이고 연결돼 있으면 "'{검색어}'이(가) 들어간 대화가 없어요.",
        /// 끊겨 있거나 검색이 아니면 기존 안내(LogLiveView.EmptyHint: 연결 대기 / 저장된 대화 없음).
        /// </summary>
        public static string EmptyHint(bool serverConnected, int rowCount, string query)
        {
            if (rowCount > 0) return null;
            if (!string.IsNullOrEmpty(query) && serverConnected)
                return Loc.F("'{0}'이(가) 들어간 대화가 없어요.", Literal(query));   // 안내 행은 서식이 켜진 TMP — 검색어는 글자 그대로
            return LogLiveView.EmptyHint(serverConnected, rowCount);
        }

        /// <summary>
        /// 검색어와 일치하는 부분을 TMP &lt;mark&gt;로 감싼다(대소문자 무시, 원문의 대소문자는 그대로). 일치한 부분도 아닌 부분도 모두
        /// 글자 그대로(Literal 규칙의 &lt;noparse&gt;) 담아 본문·검색어의 꺾쇠가 서식으로 읽히지 않는다 — "&lt;b&gt;"로 찾으면 그 글자가 강조된다.
        /// 본문에 닫는 noparse 태그가 들어 있어도 안전하다. 검색어가 없거나 일치가 없으면 원문 그대로(기존 표시와 같다), null은 "".
        /// </summary>
        public static string Highlight(string text, string query, string markColorHex)
        {
            if (text == null) return "";
            if (string.IsNullOrEmpty(query)) return text;
            int at = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
            if (at < 0) return text;

            var sb = new StringBuilder(text.Length + 64);
            int pos = 0;
            while (at >= 0)
            {
                AppendLiteral(sb, text, pos, at - pos);
                sb.Append("<mark=").Append(markColorHex).Append('>');
                AppendLiteral(sb, text, at, query.Length);
                sb.Append("</mark>");
                pos = at + query.Length;
                at = pos < text.Length ? text.IndexOf(query, pos, StringComparison.OrdinalIgnoreCase) : -1;
            }
            AppendLiteral(sb, text, pos, text.Length - pos);
            return sb.ToString();
        }

        /// <summary>
        /// 글을 TMP 서식 해석 없이 글자 그대로 보이게 &lt;noparse&gt;로 감싼다(null·빈 글은 ""). noparse 안에서 TMP가 알아보는 태그는 닫는
        /// &lt;/noparse&gt;(대소문자 무시, 뒤에 속성이 붙어도) 하나뿐이라, 글 속 '&lt;' 바로 뒤에 "/noparse"가 오면 그 '&lt;' 다음에서 구간을 한 번
        /// 닫았다 다시 연다 — TMP는 태그를 읽다 '&lt;'를 만나면 그 태그를 버리므로 글 속 '&lt;'는 글자로 남고, 다시 연 구간의 "/noparse&gt;"는
        /// 앞에 '&lt;'가 없어 역시 글자다. 그래서 어떤 글이든 구간이 중간에 끝나 뒤가 서식으로 읽히는 일이 없다.
        /// </summary>
        public static string Literal(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 24);
            AppendLiteral(sb, s, 0, s.Length);
            return sb.ToString();
        }

        /// <summary>s[start..start+count)를 Literal 규칙으로 덧붙인다. count가 0 이하이면 아무것도 붙이지 않는다(빈 구간을 만들지 않는다).</summary>
        static void AppendLiteral(StringBuilder sb, string s, int start, int count)
        {
            if (count <= 0) return;
            int end = start + count;
            sb.Append(NoParseOpen);
            for (int i = start; i < end; i++)
            {
                char c = s[i];
                sb.Append(c);
                if (c == '<' && end - (i + 1) >= SlashNoParse.Length
                    && string.Compare(s, i + 1, SlashNoParse, 0, SlashNoParse.Length, StringComparison.OrdinalIgnoreCase) == 0)
                    sb.Append(NoParseClose).Append(NoParseOpen);
            }
            sb.Append(NoParseClose);
        }

        /// <summary>대소문자를 무시한 부분 일치(null 안전).</summary>
        static bool Contains(string text, string query)
            => !string.IsNullOrEmpty(text) && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
