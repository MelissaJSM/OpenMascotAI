// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/WebTools.cs
// 자비스 도구 — 웹(open_url·web_search_open·open_site·register_alias)과 URL 정규화·사이트 별칭표·DNS 존재 확인 헬퍼.
// 확인: register_alias만(alias_register 그룹). 메인스레드 불필요 — 열기는 ShellLaunch.OpenUrl(ShellExecuteW)이라 셸 게이트도 없다.
// open_url은 http/https만 받고 DNS 조회로 지어낸 도메인을 거른다; open_site는 사용자 별칭 → 내장표 → 구글 검색 폴백.
// EN: Jarvis web tools — open_url (http/https only, DNS-checked), web_search_open, open_site (user alias, then the
//     built-in site table, else a Google search) and register_alias (confirmed by the dispatcher). Also hosts
//     NormalizeUrl/HostResolvesAsync used by UserAliases and the browser tools.
// ──────────────────────────────────────────────────────────────────────────────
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

        /// <summary>
        /// 별칭 → 대표 URL. 여러 별칭(한글 포함)이 같은 사이트를 가리킨다.
        /// 모델이 모르는 사이트의 도메인을 지어내는 사례(2026-08-28)가 있어 국내외 주요
        /// 사이트를 폭넓게 등록한다 — 새 항목은 반드시 실존 도메인인지 확인하고 넣을 것.
        /// </summary>
        static readonly Dictionary<string, string> Sites = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // ── 포털·검색 ──
            ["naver"] = "https://www.naver.com/", ["네이버"] = "https://www.naver.com/",
            ["google"] = "https://www.google.com/", ["구글"] = "https://www.google.com/",
            ["daum"] = "https://www.daum.net/", ["다음"] = "https://www.daum.net/",
            ["nate"] = "https://www.nate.com/", ["네이트"] = "https://www.nate.com/",
            ["네이트판"] = "https://pann.nate.com/",
            ["bing"] = "https://www.bing.com/", ["빙"] = "https://www.bing.com/",
            ["yahoo"] = "https://www.yahoo.com/", ["야후"] = "https://www.yahoo.com/",
            ["duckduckgo"] = "https://duckduckgo.com/", ["덕덕고"] = "https://duckduckgo.com/",
            ["wikipedia"] = "https://www.wikipedia.org/", ["위키"] = "https://www.wikipedia.org/", ["위키백과"] = "https://www.wikipedia.org/",
            ["나무위키"] = "https://namu.wiki/", ["namu"] = "https://namu.wiki/",
            // ── 커뮤니티 ──
            ["디시인사이드"] = "https://www.dcinside.com/", ["디시"] = "https://www.dcinside.com/", ["dcinside"] = "https://www.dcinside.com/",
            ["에펨코리아"] = "https://www.fmkorea.com/", ["펨코"] = "https://www.fmkorea.com/", ["fmkorea"] = "https://www.fmkorea.com/",
            ["루리웹"] = "https://bbs.ruliweb.com/", ["ruliweb"] = "https://bbs.ruliweb.com/",
            ["클리앙"] = "https://www.clien.net/", ["clien"] = "https://www.clien.net/",
            ["뽐뿌"] = "https://www.ppomppu.co.kr/", ["ppomppu"] = "https://www.ppomppu.co.kr/",
            ["인벤"] = "https://www.inven.co.kr/", ["inven"] = "https://www.inven.co.kr/",
            ["아카라이브"] = "https://arca.live/", ["아카"] = "https://arca.live/", ["arca"] = "https://arca.live/",
            ["더쿠"] = "https://theqoo.net/", ["theqoo"] = "https://theqoo.net/",
            ["오늘의유머"] = "https://www.todayhumor.co.kr/", ["오유"] = "https://www.todayhumor.co.kr/",
            ["웃긴대학"] = "https://www.humoruniv.com/", ["웃대"] = "https://www.humoruniv.com/",
            ["보배드림"] = "https://www.bobaedream.co.kr/",
            ["엠엘비파크"] = "https://mlbpark.donga.com/", ["엠팍"] = "https://mlbpark.donga.com/",
            ["에브리타임"] = "https://everytime.kr/", ["에타"] = "https://everytime.kr/",
            ["블라인드"] = "https://www.teamblind.com/kr/", ["blind"] = "https://www.teamblind.com/kr/",
            ["퀘이사존"] = "https://quasarzone.com/", ["쿨엔조이"] = "https://coolenjoy.net/",
            ["다나와"] = "https://www.danawa.com/", ["danawa"] = "https://www.danawa.com/",
            ["reddit"] = "https://www.reddit.com/", ["레딧"] = "https://www.reddit.com/",
            // ── 스트리밍·영상 ──
            ["youtube"] = "https://www.youtube.com/", ["유튜브"] = "https://www.youtube.com/",
            ["치지직"] = "https://chzzk.naver.com/", ["chzzk"] = "https://chzzk.naver.com/",
            ["숲"] = "https://www.sooplive.co.kr/", ["soop"] = "https://www.sooplive.co.kr/", ["아프리카티비"] = "https://www.sooplive.co.kr/", ["아프리카tv"] = "https://www.sooplive.co.kr/",
            ["twitch"] = "https://www.twitch.tv/", ["트위치"] = "https://www.twitch.tv/",
            ["netflix"] = "https://www.netflix.com/", ["넷플릭스"] = "https://www.netflix.com/",
            ["티빙"] = "https://www.tving.com/", ["tving"] = "https://www.tving.com/",
            ["웨이브"] = "https://www.wavve.com/", ["wavve"] = "https://www.wavve.com/",
            ["왓챠"] = "https://watcha.com/", ["watcha"] = "https://watcha.com/",
            ["쿠팡플레이"] = "https://www.coupangplay.com/",
            ["디즈니플러스"] = "https://www.disneyplus.com/", ["disney plus"] = "https://www.disneyplus.com/",
            ["프라임비디오"] = "https://www.primevideo.com/",
            ["라프텔"] = "https://laftel.net/", ["laftel"] = "https://laftel.net/",
            ["니코니코"] = "https://www.nicovideo.jp/", ["niconico"] = "https://www.nicovideo.jp/",
            ["imdb"] = "https://www.imdb.com/",
            // ── 음악 ──
            ["멜론"] = "https://www.melon.com/", ["melon"] = "https://www.melon.com/",
            ["지니뮤직"] = "https://www.genie.co.kr/", ["지니"] = "https://www.genie.co.kr/",
            ["벅스"] = "https://music.bugs.co.kr/", ["bugs"] = "https://music.bugs.co.kr/",
            ["플로"] = "https://www.music-flo.com/", ["flo"] = "https://www.music-flo.com/",
            ["spotify"] = "https://open.spotify.com/", ["스포티파이"] = "https://open.spotify.com/",
            ["유튜브뮤직"] = "https://music.youtube.com/", ["youtube music"] = "https://music.youtube.com/",
            ["사운드클라우드"] = "https://soundcloud.com/", ["soundcloud"] = "https://soundcloud.com/",
            // ── 쇼핑·배달 ──
            ["coupang"] = "https://www.coupang.com/", ["쿠팡"] = "https://www.coupang.com/",
            ["11번가"] = "https://www.11st.co.kr/",
            ["지마켓"] = "https://www.gmarket.co.kr/", ["gmarket"] = "https://www.gmarket.co.kr/",
            ["옥션"] = "https://www.auction.co.kr/",
            ["무신사"] = "https://www.musinsa.com/", ["musinsa"] = "https://www.musinsa.com/",
            ["마켓컬리"] = "https://www.kurly.com/", ["컬리"] = "https://www.kurly.com/",
            ["당근마켓"] = "https://www.daangn.com/", ["당근"] = "https://www.daangn.com/",
            ["중고나라"] = "https://web.joongna.com/",
            ["번개장터"] = "https://m.bunjang.co.kr/", ["번장"] = "https://m.bunjang.co.kr/",
            ["알리익스프레스"] = "https://www.aliexpress.com/", ["알리"] = "https://www.aliexpress.com/", ["aliexpress"] = "https://www.aliexpress.com/",
            ["테무"] = "https://www.temu.com/", ["temu"] = "https://www.temu.com/",
            ["amazon"] = "https://www.amazon.com/", ["아마존"] = "https://www.amazon.com/",
            ["ebay"] = "https://www.ebay.com/", ["이베이"] = "https://www.ebay.com/",
            ["네이버쇼핑"] = "https://shopping.naver.com/",
            ["배달의민족"] = "https://www.baemin.com/", ["배민"] = "https://www.baemin.com/",
            ["요기요"] = "https://www.yogiyo.co.kr/",
            // ── 웹툰·독서 ──
            ["네이버웹툰"] = "https://comic.naver.com/",
            ["카카오웹툰"] = "https://webtoon.kakao.com/",
            ["카카오페이지"] = "https://page.kakao.com/",
            ["예스24"] = "https://www.yes24.com/", ["yes24"] = "https://www.yes24.com/",
            ["알라딘"] = "https://www.aladin.co.kr/",
            ["교보문고"] = "https://www.kyobobook.co.kr/",
            ["리디"] = "https://ridibooks.com/", ["리디북스"] = "https://ridibooks.com/",
            // ── 네이버·카카오 서비스 ──
            ["gmail"] = "https://mail.google.com/", ["지메일"] = "https://mail.google.com/",
            ["네이버카페"] = "https://cafe.naver.com/",
            ["네이버블로그"] = "https://blog.naver.com/",
            ["네이버뉴스"] = "https://news.naver.com/",
            ["네이버지도"] = "https://map.naver.com/",
            ["카카오맵"] = "https://map.kakao.com/",
            ["maps"] = "https://maps.google.com/", ["지도"] = "https://maps.google.com/", ["google maps"] = "https://maps.google.com/",
            ["papago"] = "https://papago.naver.com/", ["파파고"] = "https://papago.naver.com/",
            ["translate"] = "https://translate.google.com/", ["번역"] = "https://translate.google.com/",
            // ── AI·개발 ──
            ["chatgpt"] = "https://chatgpt.com/", ["챗gpt"] = "https://chatgpt.com/",
            ["claude"] = "https://claude.ai/", ["클로드"] = "https://claude.ai/",
            ["제미나이"] = "https://gemini.google.com/", ["gemini"] = "https://gemini.google.com/",
            ["퍼플렉시티"] = "https://www.perplexity.ai/", ["perplexity"] = "https://www.perplexity.ai/",
            ["딥엘"] = "https://www.deepl.com/", ["deepl"] = "https://www.deepl.com/",
            ["github"] = "https://github.com/", ["깃허브"] = "https://github.com/",
            ["gitlab"] = "https://gitlab.com/", ["깃랩"] = "https://gitlab.com/",
            ["스택오버플로"] = "https://stackoverflow.com/", ["stackoverflow"] = "https://stackoverflow.com/",
            ["허깅페이스"] = "https://huggingface.co/", ["huggingface"] = "https://huggingface.co/",
            ["캐글"] = "https://www.kaggle.com/", ["kaggle"] = "https://www.kaggle.com/",
            ["arxiv"] = "https://arxiv.org/",
            ["프로그래머스"] = "https://programmers.co.kr/",
            ["백준"] = "https://www.acmicpc.net/",
            ["벨로그"] = "https://velog.io/", ["velog"] = "https://velog.io/",
            ["티스토리"] = "https://www.tistory.com/", ["tistory"] = "https://www.tistory.com/",
            ["브런치"] = "https://brunch.co.kr/",
            // ── 생산성·협업 ──
            ["노션"] = "https://www.notion.so/", ["notion"] = "https://www.notion.so/",
            ["피그마"] = "https://www.figma.com/", ["figma"] = "https://www.figma.com/",
            ["슬랙"] = "https://slack.com/", ["slack"] = "https://slack.com/",
            ["줌"] = "https://zoom.us/", ["zoom"] = "https://zoom.us/",
            ["드롭박스"] = "https://www.dropbox.com/", ["dropbox"] = "https://www.dropbox.com/",
            ["구글드라이브"] = "https://drive.google.com/", ["google drive"] = "https://drive.google.com/",
            ["구글포토"] = "https://photos.google.com/",
            ["구글캘린더"] = "https://calendar.google.com/",
            ["구글독스"] = "https://docs.google.com/",
            ["텔레그램"] = "https://web.telegram.org/", ["telegram"] = "https://web.telegram.org/",
            // ── SNS ──
            ["x"] = "https://x.com/", ["트위터"] = "https://x.com/", ["twitter"] = "https://x.com/",
            ["instagram"] = "https://www.instagram.com/", ["인스타"] = "https://www.instagram.com/", ["인스타그램"] = "https://www.instagram.com/",
            ["페이스북"] = "https://www.facebook.com/", ["facebook"] = "https://www.facebook.com/",
            ["틱톡"] = "https://www.tiktok.com/", ["tiktok"] = "https://www.tiktok.com/",
            ["스레드"] = "https://www.threads.net/", ["threads"] = "https://www.threads.net/",
            ["핀터레스트"] = "https://www.pinterest.com/", ["pinterest"] = "https://www.pinterest.com/",
            ["링크드인"] = "https://www.linkedin.com/", ["linkedin"] = "https://www.linkedin.com/",
            ["픽시브"] = "https://www.pixiv.net/", ["pixiv"] = "https://www.pixiv.net/",
            // ── 뉴스 ──
            ["연합뉴스"] = "https://www.yna.co.kr/",
            ["bbc"] = "https://www.bbc.com/",
            ["cnn"] = "https://edition.cnn.com/",
            // ── 취업 ──
            ["원티드"] = "https://www.wanted.co.kr/",
            ["사람인"] = "https://www.saramin.co.kr/",
            ["잡코리아"] = "https://www.jobkorea.co.kr/",
            // ── 여행·생활·공공 ──
            ["야놀자"] = "https://www.yanolja.com/",
            ["여기어때"] = "https://www.goodchoice.kr/",
            ["에어비앤비"] = "https://www.airbnb.co.kr/", ["airbnb"] = "https://www.airbnb.co.kr/",
            ["인터파크"] = "https://www.interpark.com/",
            ["정부24"] = "https://www.gov.kr/",
            ["홈택스"] = "https://www.hometax.go.kr/",
            ["기상청"] = "https://www.weather.go.kr/",
            // ── 게임 ──
            ["steam"] = "https://store.steampowered.com/", ["스팀"] = "https://store.steampowered.com/",
            ["에픽게임즈"] = "https://store.epicgames.com/", ["epic games"] = "https://store.epicgames.com/",
            ["오피지지"] = "https://www.op.gg/", ["opgg"] = "https://www.op.gg/",
            // ── 기타 해외 ──
            ["애플"] = "https://www.apple.com/", ["apple"] = "https://www.apple.com/",
            ["마이크로소프트"] = "https://www.microsoft.com/", ["microsoft"] = "https://www.microsoft.com/",
        };

        /// <summary>별칭 → URL. 사용자 별칭(URL로 정규화되는 것만) 우선, 다음 내장 Sites 표. 없으면 null.</summary>
        public static string SiteUrl(string alias)
        {
            if (string.IsNullOrWhiteSpace(alias)) return null;
            // 사용자 별칭이 내장표보다 우선(2026-08-28) — URL로 정규화되는 값만 사이트로 본다
            // (앱 경로가 등록된 이름이면 open_site가 아니라 launch_app 쪽에서 잡힌다).
            var user = UserAliases.Lookup(alias);
            if (user != null)
            {
                var normalized = NormalizeUrl(user);
                if (normalized != null) return normalized;
            }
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

        /// <summary>검색 엔진별 결과 페이지 URL(naver/youtube/bing/duckduckgo, 그 외·null은 google). query는 URL 인코딩.</summary>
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
            // ConfigureAwait(false) — 메인스레드를 막고 결과를 기다리는 호출자(EditMode 테스트의
            // GetResult 등)와 교착하지 않게 연속 실행을 스레드풀로 보낸다(디스패처 주석의 함정).
            var done = await Task.WhenAny(lookup, Task.Delay(2000)).ConfigureAwait(false);
            if (done != lookup)
            {
                // 시간 초과 — 늦게 끝난 조회의 예외가 미관찰 예외로 남지 않게 관찰만 붙인다
                _ = lookup.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                return true;
            }
            try { return lookup.Result.Length > 0; }
            catch { return false; }   // SocketException = 미등록 도메인
        }

        /// <summary>웹 도구 4종을 만든다 — open_url·web_search_open·open_site는 확인 없음, register_alias만 alias_register 확인.</summary>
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

            // 사용자 별칭 등록(2026-08-28) — 항상 확인(alias_register)을 거친 뒤 aliases.txt에 기록
            yield return new LambdaTool("register_alias", JarvisCategories.Web,
                (a, h, ct) => UserAliases.RegisterAsync(a.GetString("name"), a.GetString("target")),
                risk: a => OpenMascotAI.Settings.JarvisRiskGroups.AliasRegister);
        }

        /// <summary>기본 브라우저로 열기 — ShellLaunch.OpenUrl(셸 게이트 없음, 성공 문구 "opened …").</summary>
        static ToolOutcome Open(string url) => ShellLaunch.OpenUrl(url, "opened " + url);
    }
}
