using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>웹 도구(open_url·web_search_open·open_site). URL은 http/https만 허용 — file:/javascript: 등은 거부.</summary>
    public static class WebTools
    {
        /// <summary>진짜 스킴은 "://"가 따라온다 — "localhost:8080/x"의 앞부분은 스킴이 아니라 호스트다.</summary>
        static readonly Regex SchemeRegex = new Regex(@"^([a-zA-Z][a-zA-Z0-9+.\-]*)://");
        /// <summary>"//" 없이 쓰는 스킴들 — 웹이 아니므로 https를 붙이지 않고 그대로 거부한다.</summary>
        static readonly Regex BareSchemeRegex = new Regex(@"^(mailto|ms-settings|ms-screenclip|javascript|vbscript|data|file|tel|steam):", RegexOptions.IgnoreCase);

        /// <summary>별칭 → 대표 URL. 여러 별칭(한글 포함)이 같은 사이트를 가리킨다.</summary>
        static readonly Dictionary<string, string> Sites = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["youtube"] = "https://www.youtube.com/", ["유튜브"] = "https://www.youtube.com/",
            ["netflix"] = "https://www.netflix.com/", ["넷플릭스"] = "https://www.netflix.com/",
            ["gmail"] = "https://mail.google.com/", ["지메일"] = "https://mail.google.com/",
            ["github"] = "https://github.com/", ["깃허브"] = "https://github.com/",
            ["naver"] = "https://www.naver.com/", ["네이버"] = "https://www.naver.com/",
            ["google"] = "https://www.google.com/", ["구글"] = "https://www.google.com/",
            ["chatgpt"] = "https://chatgpt.com/", ["챗gpt"] = "https://chatgpt.com/",
            ["claude"] = "https://claude.ai/", ["클로드"] = "https://claude.ai/",
            ["twitch"] = "https://www.twitch.tv/", ["트위치"] = "https://www.twitch.tv/",
            ["reddit"] = "https://www.reddit.com/",
            ["x"] = "https://x.com/", ["트위터"] = "https://x.com/", ["twitter"] = "https://x.com/",
            ["instagram"] = "https://www.instagram.com/", ["인스타"] = "https://www.instagram.com/", ["인스타그램"] = "https://www.instagram.com/",
            ["steam"] = "https://store.steampowered.com/", ["스팀"] = "https://store.steampowered.com/",
            ["wikipedia"] = "https://www.wikipedia.org/", ["위키"] = "https://www.wikipedia.org/", ["위키백과"] = "https://www.wikipedia.org/",
            ["maps"] = "https://maps.google.com/", ["지도"] = "https://maps.google.com/", ["google maps"] = "https://maps.google.com/",
            ["papago"] = "https://papago.naver.com/", ["파파고"] = "https://papago.naver.com/",
            ["translate"] = "https://translate.google.com/", ["번역"] = "https://translate.google.com/",
            ["coupang"] = "https://www.coupang.com/", ["쿠팡"] = "https://www.coupang.com/",
        };

        public static string SiteUrl(string alias)
        {
            if (string.IsNullOrWhiteSpace(alias)) return null;
            return Sites.TryGetValue(alias.Trim(), out var url) ? url : null;
        }

        /// <summary>
        /// 별칭 URL, 없으면 구글 검색 URL 폴백(fallback=true). unknown_site로 끝내면 모델이
        /// 검색 재시도를 하다 말을 흐리는 실측(2026-08-28)이 있어, 모르는 사이트는 여기서
        /// 바로 검색 결과 창을 연다. 빈 별칭만 null.
        /// </summary>
        public static string SiteOrSearchUrl(string alias, out bool fallback)
        {
            fallback = false;
            var url = SiteUrl(alias);
            if (url != null) return url;
            if (string.IsNullOrWhiteSpace(alias)) return null;
            fallback = true;
            return SearchUrl("google", alias.Trim());
        }

        public static string SearchUrl(string engine, string query)
        {
            string q = Uri.EscapeDataString(query ?? "");
            switch ((engine ?? "google").Trim().ToLowerInvariant())
            {
                case "naver": return "https://search.naver.com/search.naver?query=" + q;
                case "youtube": return "https://www.youtube.com/results?search_query=" + q;
                case "bing": return "https://www.bing.com/search?q=" + q;
                case "duckduckgo": return "https://duckduckgo.com/?q=" + q;
                default: return "https://www.google.com/search?q=" + q;
            }
        }

        /// <summary>스킴이 없으면 https://를 붙이고, http/https 외 스킴(file:/javascript: 등)은 거부한다.</summary>
        public static string NormalizeUrl(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var u = raw.Trim();
            var m = SchemeRegex.Match(u);
            if (m.Success)
            {
                var scheme = m.Groups[1].Value.ToLowerInvariant();
                if (scheme != "http" && scheme != "https") return null;
            }
            else if (BareSchemeRegex.IsMatch(u)) return null;
            else u = "https://" + u;
            if (!Uri.TryCreate(u, UriKind.Absolute, out var uri)) return null;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return null;
            return u;
        }

        /// <summary>
        /// URL의 호스트가 DNS에 실제로 존재하는가 — 모델이 한글 사이트명을 로마자화해
        /// 도메인을 지어내는 사례(실측 2026-08-28: 에펨코리아→effemkorea.co.kr,
        /// 익헨→inxen.co.kr, 둘 다 미등록)를 열기 전에 거른다.
        /// IP 리터럴은 조회 없이 통과. 조회가 2초를 넘기거나 예외 유형이 애매하면
        /// 여는 쪽으로 봐준다(오프라인·인트라넷 오탐 방지) — 못 거른 주소는
        /// 브라우저의 세이프 브라우징이 마지막 안전망이다.
        /// </summary>
        public static async Task<bool> HostResolvesAsync(string url)
        {
            string host;
            try
            {
                host = new Uri(url).Host;
                if (System.Net.IPAddress.TryParse(host, out _)) return true;
            }
            catch { return false; }
            var lookup = System.Net.Dns.GetHostAddressesAsync(host);
            var done = await Task.WhenAny(lookup, Task.Delay(2000));
            if (done != lookup)
            {
                // 시간 초과 — 늦게 끝난 조회의 예외가 미관찰 예외로 남지 않게 관찰만 붙인다
                _ = lookup.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                return true;
            }
            try { return lookup.Result.Length > 0; }
            catch { return false; }   // SocketException = 미등록 도메인
        }

        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("open_url", JarvisCategories.Web, async (a, h, ct) =>
            {
                var url = NormalizeUrl(a.GetString("url"));
                if (url == null) return ToolOutcome.Failure("invalid_url", "http/https URL만 열 수 있어요");
                if (!await HostResolvesAsync(url))
                    return ToolOutcome.Failure("host_not_found",
                        "존재하지 않는 주소예요 — 정확한 주소를 모르면 사이트 이름으로 web_search_open을 써서 찾아보세요");
                return Open(url);
            });

            yield return new LambdaTool("web_search_open", JarvisCategories.Web, (a, h, ct) =>
            {
                var query = a.GetString("query");
                if (string.IsNullOrWhiteSpace(query)) return Task.FromResult(ToolOutcome.Failure("missing query"));
                return Task.FromResult(Open(SearchUrl(a.GetString("engine"), query)));
            });

            yield return new LambdaTool("open_site", JarvisCategories.Web, (a, h, ct) =>
            {
                var alias = a.GetString("alias");
                var url = SiteOrSearchUrl(alias, out bool fallback);
                if (url == null) return Task.FromResult(ToolOutcome.Failure("missing alias"));
                if (!fallback) return Task.FromResult(Open(url));
                return Task.FromResult(ShellLaunch.OpenUrl(url,
                    $"등록된 사이트가 아니라 구글 검색 결과를 열었어요: {alias}"));
            });
        }

        static ToolOutcome Open(string url) => ShellLaunch.OpenUrl(url, "opened " + url);
    }
}
