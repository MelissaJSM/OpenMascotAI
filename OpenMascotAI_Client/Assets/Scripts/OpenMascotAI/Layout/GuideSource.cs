// ──────────────────────────────────────────────────────────────────────────────
// Layout/GuideSource.cs
// 가이드 문서의 다운로드 주소·언어별 캐시 파일명·브라우저용 발행 주소를 정하는 순수 로직.
// GUI/Guide/GuideDocument가 언어 설정을 넘겨 묻는다. 본문 변환은 GuideMarkdown. 설명서 페이지 주소(DocPageUrl — 시작 화면 '켜는 방법 보기 ↗'·
// '방화벽 여는 방법 ↗', 스펙 2026-10-16 character-app-ui §8-2)는 관리 패널 js/docs.js docUrl과 같은 꼴이다.
// EN: Pure resolver for where the in-app guide comes from (raw repo URL), its per-language cache file
//     name and the public GitBook URL. Queried by GuideDocument; parsing lives in GuideMarkdown.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 가이드 문서를 어디서 가져올지 정하는 순수 로직.
    ///
    /// 왜 여기 있나: GuideDocument는 MonoBehaviour라 EditMode 테스트가 안 된다(CLAUDE.md 규칙 2).
    /// 주소를 잘못 만들면 사용자가 빈 가이드를 보게 되므로 판정만 떼어 테스트를 붙인다.
    ///
    /// 왜 깃북이 아니라 저장소 raw 경로인가: 깃북이 내보내는 마크다운의 이미지는
    /// "/files/&lt;id&gt;" 내부 참조라 그대로 받을 수 없고, 서명된 주소를 렌더된 HTML에서
    /// 긁어 와야 했다(그마저도 깃북이 서버 렌더를 항상 주지는 않았다). 저장소 raw 경로에서는
    /// 문서에 적힌 상대 경로가 GuideMarkdown.ResolveUrl로 그대로 풀린다.
    /// </summary>
    public static class GuideSource
    {
        // 저장소 raw 마크다운 루트 — 뒤에 언어 폴더(ko/en)가 붙는다
        const string RawBase =
            "https://raw.githubusercontent.com/MelissaJSM/OpenMascotAI/main/docs/manual/";
        // 깃북 발행 사이트(영어는 /en)
        const string SiteBase = "https://melissa-industry.gitbook.io/openmascotai";

        /// <summary>지원 언어로 정규화 — 모르는 값·빈 값은 한국어.</summary>
        static string Normalize(string language) => language == "en" ? "en" : "ko";

        /// <summary>앱이 본문을 받아올 주소.</summary>
        public static string DocUrlFor(string language) =>
            RawBase + Normalize(language) + "/client/guide.md";

        /// <summary>언어별 캐시 파일 이름 — 언어를 바꿨을 때 옛 캐시가 보이지 않게 나눈다.</summary>
        public static string CacheFileFor(string language) =>
            "guide_cache_" + Normalize(language) + ".md";

        /// <summary>브라우저로 열어 줄 발행 주소.</summary>
        public static string SiteUrlFor(string language) =>
            Normalize(language) == "en" ? SiteBase + "/en" : SiteBase;

        /// <summary>
        /// 설명서 한 페이지의 발행 주소 — 사이트 주소(언어별)에 페이지 경로(파일 경로, 확장자 없음 — "firewall"·"getting-started/install-server")를 붙인다.
        /// 관리 패널 js/docs.js docUrl과 같은 꼴(폴더 안 페이지는 깃북이 실제 슬러그로 보내고, 루트 페이지는 .gitbook.yaml의 redirects가 보낸다). 앞뒤 빗금은 뗀다.
        /// </summary>
        public static string DocPageUrl(string page, string language) =>
            SiteUrlFor(language) + "/" + (page ?? "").Trim().Trim('/');
    }
}
