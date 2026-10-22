// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/ReleaseFeed.cs
// GitHub Releases API(latest) 응답 해석 — 결과형 ReleaseInfo(태그·zip·크기·sha256 사이드카·자산 digest·릴리스 페이지 주소)·해석기 ReleaseFeed·외부 JSON용 스캐너 MiniJson.
// UpdateChecker.FetchLatest가 응답 본문을 TryParse에 넘긴다. 엔진 비의존 어셈블리라 JsonUtility를 쓰지 않는다.
// EN: Parses the GitHub "latest release" API response into ReleaseInfo (tag, win64 zip asset, optional sha256 sidecar)
//     using the MiniJson scanner; called from UpdateChecker.FetchLatest. Engine-free.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Intro
{
    /// <summary>latest 릴리스에서 우리가 쓰는 것만.</summary>
    public sealed class ReleaseInfo
    {
        /// <summary>릴리스 태그(tag_name, 예 "v1.2.6") — SemVer 비교·pendingTag/skippedVersion 기록에 쓴다.</summary>
        public string Tag = "";
        /// <summary>win64 zip 자산의 파일명.</summary>
        public string ZipName = "";
        /// <summary>win64 zip 자산의 browser_download_url.</summary>
        public string ZipUrl = "";
        /// <summary>zip 자산 크기(바이트) — 디스크 여유 검사용. 응답에 없으면 0(검사 생략).</summary>
        public long ZipSize;
        /// <summary>sha256 사이드카 자산 주소 — 없으면 빈 문자열(자산 digest·크기로 검증, D36).</summary>
        public string Sha256Url = "";
        /// <summary>zip 자산의 GitHub digest("sha256:…")에서 꺼낸 소문자 hex — 없거나 형식이 다르면 빈 문자열.</summary>
        public string ZipSha256 = "";
        /// <summary>릴리스 페이지 주소(html_url) — "변경 내용 보기"가 연다(A8 #14). 없으면 빈 문자열.</summary>
        public string HtmlUrl = "";
    }

    /// <summary>GitHub Releases API(latest) 응답 → 다운로드 대상.
    /// 자산 규약: `*-win64.zip`(필수) · `*-win64.zip.sha256`(선택). 여러 개면 첫 것.</summary>
    public static class ReleaseFeed
    {
        /// <summary>빌드 zip 자산 이름의 접미사(필수 자산).</summary>
        public const string ZipSuffix = "-win64.zip";
        /// <summary>sha256 사이드카 자산 이름의 접미사(선택 자산).</summary>
        public const string ShaSuffix = "-win64.zip.sha256";

        /// <summary>GitHub 자산 digest("sha256:&lt;64 hex&gt;", 대소문자 무시) → 소문자 hex. sha256이 아니거나 형식이 다르면 "".</summary>
        public static string ParseSha256Digest(string digest)
        {
            const string prefix = "sha256:";
            if (string.IsNullOrWhiteSpace(digest)) return "";
            var d = digest.Trim();
            if (!d.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return "";
            var hex = d.Substring(prefix.Length).ToLowerInvariant();
            if (hex.Length != 64) return "";
            foreach (char c in hex)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return "";
            return hex;
        }

        /// <summary>GitHub latest 릴리스 API URL.</summary>
        public static string LatestApiUrl(string owner, string repo) =>
            $"https://api.github.com/repos/{owner}/{repo}/releases/latest";

        /// <summary>응답 JSON → ReleaseInfo. tag_name·assets·win64 zip 중 하나라도 없으면 false에 error(사용자 표시용 문구).</summary>
        public static bool TryParse(string json, out ReleaseInfo info, out string error) => TryParse(json, out info, out error, out _);

        /// <summary>
        /// TryParse와 같고, 실패가 '최신 릴리스에 이 앱의 win64 zip이 없음'(서버만 올린 릴리스 등)이었으면 noClientZip = true — 설정창 업데이트 탭이 그 실패를
        /// '아직 올라온 새 버전이 없어요'로 보인다(관리 패널 업데이트 탭의 같은 규칙 U11, 캐릭터 앱 C4d). 다른 실패·성공은 false.
        /// </summary>
        public static bool TryParse(string json, out ReleaseInfo info, out string error, out bool noClientZip)
        {
            info = null; error = null; noClientZip = false;
            if (string.IsNullOrWhiteSpace(json)) { error = Loc.T("응답이 비어 있음"); return false; }
            try
            {
                var tag = MiniJson.FindString(json, "tag_name", 0, json.Length);
                if (string.IsNullOrEmpty(tag)) { error = Loc.T("tag_name 없음"); return false; }
                if (!MiniJson.FindArray(json, "assets", out int aStart, out int aEnd)) { error = Loc.T("assets 없음"); return false; }
                // 릴리스 페이지 주소는 최상위 키만 — author·uploader 안의 html_url(사람 프로필)과 섞이지 않는다(FindKey가 깊이를 본다).
                var r = new ReleaseInfo { Tag = tag, HtmlUrl = MiniJson.FindString(json, "html_url", 0, json.Length) ?? "" };
                foreach (var (s, e) in MiniJson.SplitObjects(json, aStart, aEnd))
                {
                    var name = MiniJson.FindString(json, "name", s, e) ?? "";
                    var url = MiniJson.FindString(json, "browser_download_url", s, e) ?? "";
                    if (name.EndsWith(ShaSuffix, StringComparison.OrdinalIgnoreCase))
                    {
                        if (r.Sha256Url.Length == 0 && url.Length > 0) r.Sha256Url = url;
                    }
                    else if (name.EndsWith(ZipSuffix, StringComparison.OrdinalIgnoreCase) && url.Length > 0 && r.ZipUrl.Length == 0)
                    {
                        r.ZipUrl = url; r.ZipName = name; r.ZipSize = MiniJson.FindLong(json, "size", s, e);
                        r.ZipSha256 = ParseSha256Digest(MiniJson.FindString(json, "digest", s, e));   // 없거나 null이면 ""(사이드카·크기로 검증)
                    }
                }
                if (r.ZipUrl.Length == 0) { error = Loc.F("'{0}' 자산 없음 (태그 {1})", ZipSuffix, tag); noClientZip = true; return false; }
                info = r; return true;
            }
            catch (Exception e) { error = Loc.F("JSON 해석 예외: {0}", e.Message); return false; }
        }
    }

    /// <summary>JSON 스캐너-lite — 문자열 안의 괄호·따옴표를 존중하며 '같은 깊이'의 키-값만 뽑는다.
    /// 우리가 만들지 않은 JSON(GitHub API)을 읽되, 엔진 비의존 어셈블리라 JsonUtility도 외부 파서도 들이지 않기 위함.</summary>
    internal static class MiniJson
    {
        /// <summary>[from,to) 구간 객체의 직속 키 "key": "value" → value(이스케이프 해제). 없으면 null.</summary>
        public static string FindString(string json, string key, int from, int to)
        {
            int i = FindKey(json, key, from, to); if (i < 0) return null;
            i = SkipWs(json, i, to);
            if (i >= to || json[i] != '"') return null;
            return ReadString(json, ref i, to);
        }

        /// <summary>정수만(GitHub size는 정수) — 실수·지수 표기는 지원하지 않는다.</summary>
        public static long FindLong(string json, string key, int from, int to)
        {
            int i = FindKey(json, key, from, to); if (i < 0) return 0;
            i = SkipWs(json, i, to); int st = i;
            while (i < to && (char.IsDigit(json[i]) || json[i] == '-')) i++;
            return long.TryParse(json.Substring(st, i - st), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        }

        /// <summary>최상위 객체의 직속 키 "key": [ ... ] — 대괄호 안 구간 [start,end).</summary>
        public static bool FindArray(string json, string key, out int start, out int end)
        {
            start = end = -1;
            int i = FindKey(json, key, 0, json.Length); if (i < 0) return false;
            i = SkipWs(json, i, json.Length);
            if (i >= json.Length || json[i] != '[') return false;
            int close = MatchBracket(json, i, '[', ']'); if (close < 0) return false;
            start = i + 1; end = close; return true;
        }

        /// <summary>[from,to) 안의 최상위 { ... } 객체들의 (start,end) — start는 '{', end는 '}' 다음.</summary>
        public static IEnumerable<(int, int)> SplitObjects(string json, int from, int to)
        {
            int i = from;
            while (i < to)
            {
                char ch = json[i];
                if (ch == '{')
                {
                    int c = MatchBracket(json, i, '{', '}'); if (c < 0 || c >= to) yield break;
                    yield return (i, c + 1); i = c + 1;
                }
                else if (ch == '"') ReadString(json, ref i, to);
                else i++;
            }
        }

        /// <summary>[from,to) 구간에서 같은 깊이의 "key": 를 찾아 ':' 다음 인덱스를 돌려준다. 없으면 -1.</summary>
        // 키 탐색 — 구간이 '{'로 시작하면 그 객체의 직속(깊이 1) 키만, 아니면 깊이 0 키만 본다.
        // 값 문자열 안의 같은 단어·중첩 객체의 같은 키는 건너뛴다. 반환: ':' 다음 인덱스.
        static int FindKey(string json, string key, int from, int to)
        {
            int first = SkipWs(json, from, to);
            int target = first < to && json[first] == '{' ? 1 : 0;
            int depth = 0, i = from;
            while (i < to)
            {
                char ch = json[i];
                if (ch == '"')
                {
                    var s = ReadString(json, ref i, to);
                    int j = SkipWs(json, i, to);
                    if (depth == target && s == key && j < to && json[j] == ':') return j + 1;
                    continue;
                }
                if (ch == '{' || ch == '[') depth++;
                else if (ch == '}' || ch == ']') depth--;
                i++;
            }
            return -1;
        }

        /// <summary>따옴표 문자열을 이스케이프를 풀어 읽는다(관대함 — 닫는 따옴표가 없으면 있는 데까지). i는 닫는 따옴표 다음으로.</summary>
        // json[i] == '"' 에서 시작, 닫는 따옴표 다음으로 i를 옮긴다.
        static string ReadString(string json, ref int i, int to)
        {
            var sb = new StringBuilder(); i++;
            while (i < to)
            {
                char c = json[i++];
                if (c == '"') return sb.ToString();
                if (c == '\\' && i < to)
                {
                    char e = json[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 <= to && int.TryParse(json.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp))
                            { sb.Append((char)cp); i += 4; }
                            break;
                        default: sb.Append(e); break;   // \" \\ \/
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();   // 닫는 따옴표 없음 — 있는 데까지
        }

        /// <summary>i부터 공백·BOM을 건너뛴 인덱스(to 상한).</summary>
        static int SkipWs(string json, int i, int to) { while (i < to && (char.IsWhiteSpace(json[i]) || json[i] == '\uFEFF')) i++; return i; }

        /// <summary>open 위치의 여는 괄호 o와 짝이 맞는 닫는 괄호 c의 인덱스. 없으면 -1.</summary>
        // json[open] == o. 짝이 맞는 닫힘 인덱스, 없으면 -1. 문자열 안의 괄호는 무시.
        static int MatchBracket(string json, int open, char o, char c)
        {
            int depth = 0;
            for (int i = open; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"') { ReadString(json, ref i, json.Length); i--; continue; }
                if (ch == o) depth++;
                else if (ch == c) { depth--; if (depth == 0) return i; }
            }
            return -1;
        }
    }
}
