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
        const string RawBase =
            "https://raw.githubusercontent.com/MelissaJSM/OpenMascotAI/main/docs/manual/";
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
    }
}
