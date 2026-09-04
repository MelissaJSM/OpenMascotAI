using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 깃북 마크다운 → TMP 리치 텍스트 변환 검증 (6차 F15).
    /// 실제 문서(약 2만 자, 헤딩 25·표 8·이미지 9)에서 실측한 형태를 표본으로 삼는다.
    /// </summary>
    public class GuideMarkdownTests
    {
        static string TextOf(string md) =>
            string.Join("\n", GuideMarkdown.Parse(md)
                .Where(b => b.Kind == GuideBlockKind.Text).Select(b => b.Text));

        [Test]
        public void Heading_BecomesSizedBold()
        {
            var t = TextOf("### 설정 화면");
            Assert.That(t, Does.Contain("설정 화면"));
            Assert.That(t, Does.Contain("<b>"), "헤딩은 굵게 표시돼야 한다");
            Assert.That(t, Does.Contain("<size="), "헤딩은 본문보다 큰 크기를 가져야 한다");
        }

        [Test]
        public void HeadingLevels_HaveDecreasingSize()
        {
            int SizeOf(string md)
            {
                var t = TextOf(md);
                int i = t.IndexOf("<size=") + 6;
                int j = t.IndexOf('>', i);
                return int.Parse(t.Substring(i, j - i));
            }
            Assert.That(SizeOf("# 제목"), Is.GreaterThan(SizeOf("### 소제목")),
                "H1이 H3보다 커야 한다");
        }

        [Test]
        public void Bold_And_Italic_AreConverted()
        {
            Assert.That(TextOf("**굵게** 그리고 *기울임*"),
                Does.Contain("<b>굵게</b>").And.Contain("<i>기울임</i>"));
        }

        [Test]
        public void Link_BecomesClickableMarkup()
        {
            var t = TextOf("[깃북](https://example.com/doc)");
            Assert.That(t, Does.Contain("<link=\"https://example.com/doc\">"));
            Assert.That(t, Does.Contain("깃북"));
        }

        [Test]
        public void BulletList_UsesMiddleDot()
        {
            Assert.That(TextOf("- 첫째\n- 둘째"), Does.Contain("· 첫째").And.Contain("· 둘째"));
        }

        [Test]
        public void Figure_BecomesImageBlock()
        {
            const string md =
                "<figure><img src=\"https://cdn.example.com/a.png\" alt=\"\"><figcaption><p>설명</p></figcaption></figure>";
            var blocks = GuideMarkdown.Parse(md);
            var img = blocks.SingleOrDefault(b => b.Kind == GuideBlockKind.Image);
            Assert.That(img, Is.Not.Null, "figure는 이미지 블록이 돼야 한다");
            Assert.That(img.ImageUrl, Is.EqualTo("https://cdn.example.com/a.png"));
            Assert.That(img.Text, Does.Contain("설명"), "figcaption은 캡션으로 남아야 한다");
        }

        [Test]
        public void ImageSplitsSurroundingText_IntoSeparateBlocks()
        {
            const string md = "앞 문단\n\n<figure><img src=\"u\" alt=\"\"></figure>\n\n뒤 문단";
            var blocks = GuideMarkdown.Parse(md);
            Assert.That(blocks.Select(b => b.Kind),
                Is.EqualTo(new[] { GuideBlockKind.Text, GuideBlockKind.Image, GuideBlockKind.Text }));
            Assert.That(blocks[0].Text, Does.Contain("앞 문단"));
            Assert.That(blocks[2].Text, Does.Contain("뒤 문단"));
        }

        [Test]
        public void Table_BecomesTableBlock_WithHeaderAndRows()
        {
            // 2026-09-04 실측: 본문 18pt에서 <mspace> 고정폭 표가 내용 폭을 넘겨 줄바꿈되며 열이 겹쳤다.
            // 표는 텍스트가 아니라 셀 단위 블록으로 넘겨 GUI가 진짜 표(가로 레이아웃)로 그린다.
            const string md = "| 항목 | 최소 |\n| --- | --- |\n| RAM | **8GB** |";
            var blocks = GuideMarkdown.Parse(md);
            var table = blocks.SingleOrDefault(b => b.Kind == GuideBlockKind.Table);
            Assert.That(table, Is.Not.Null, "표는 Table 블록이 돼야 한다");
            Assert.That(table.Rows.Count, Is.EqualTo(2), "구분행(---)은 행이 아니다");
            Assert.That(table.Rows[0], Is.EqualTo(new[] { "항목", "최소" }), "0행 = 머리행");
            Assert.That(table.Rows[1][0], Is.EqualTo("RAM"));
            Assert.That(table.Rows[1][1], Is.EqualTo("<b>8GB</b>"), "셀 안 인라인 서식은 유지");
            Assert.That(TextOf(md), Does.Not.Contain("<mspace"), "고정폭 텍스트 표는 더 쓰지 않는다");
        }

        [Test]
        public void Table_SplitsSurroundingText_IntoSeparateBlocks()
        {
            const string md = "앞 문단\n\n| a | b |\n| --- | --- |\n| 1 | 2 |\n\n뒤 문단";
            var blocks = GuideMarkdown.Parse(md);
            Assert.That(blocks.Select(b => b.Kind),
                Is.EqualTo(new[] { GuideBlockKind.Text, GuideBlockKind.Table, GuideBlockKind.Text }));
            Assert.That(blocks[0].Text, Does.Contain("앞 문단"));
            Assert.That(blocks[2].Text, Does.Contain("뒤 문단"));
        }

        [Test]
        public void Table_RaggedRows_ArePaddedToColumnCount()
        {
            const string md = "| a | b | c |\n| --- | --- | --- |\n| 1 | 2 |";
            var table = GuideMarkdown.Parse(md).Single(b => b.Kind == GuideBlockKind.Table);
            Assert.That(table.Rows[1].Length, Is.EqualTo(3), "짧은 행은 빈 셀로 채워 열 수를 맞춘다");
            Assert.That(table.Rows[1][2], Is.EqualTo(""));
        }

        [Test]
        public void ColumnWeights_FollowContentLength_WithFloor()
        {
            // 짧은 "항목" 열은 좁게, 긴 사양 열은 넓게 — 단 어떤 열도 MinColumnShare 아래로는 안 내려간다.
            var rows = new System.Collections.Generic.List<string[]>
            {
                new[] { "항목", "최소 사양 (Minimum)", "권장 사양 (Recommended)" },
                new[] { "CPU", "Intel Core i3 / AMD Ryzen 3 이상 (듀얼 코어 이상 필수)", "Intel Core i5 / AMD Ryzen 5 이상" },
            };
            var w = GuideMarkdown.ColumnWeights(rows);
            Assert.That(w.Length, Is.EqualTo(3));
            Assert.That(w.Sum(), Is.EqualTo(1f).Within(0.001f), "가중치 합 = 1");
            Assert.That(w[0], Is.LessThan(w[1]).And.LessThan(w[2]), "짧은 열이 좁다");
            Assert.That(w[0], Is.GreaterThanOrEqualTo(GuideMarkdown.MinColumnShare - 0.001f), "하한");
            Assert.That(w[1], Is.GreaterThan(w[2]), "가장 긴 내용의 열이 가장 넓다");
        }

        [Test]
        public void ColumnWeights_EmptyOrNull_ReturnsEmpty()
        {
            Assert.That(GuideMarkdown.ColumnWeights(null), Is.Empty);
            Assert.That(GuideMarkdown.ColumnWeights(new System.Collections.Generic.List<string[]>()), Is.Empty);
        }

        [Test]
        public void HtmlTags_AreStrippedFromText()
        {
            // 깃북 마크다운에는 <mark>, <br> 같은 인라인 HTML이 섞여 온다.
            var t = TextOf("보통 <mark style=\"color:red;\">강조</mark> 끝");
            Assert.That(t, Does.Contain("강조"));
            Assert.That(t, Does.Not.Contain("<mark"), "TMP가 모르는 태그는 제거돼야 한다");
        }

        // ── 실제 깃북 문서에서 실측한 형태들 ────────────────────────────────────

        [Test]
        public void EscapedAsterisks_AreUnescaped()
        {
            // 실측: "\*\*히요리 에디션\*\*" — 깃북이 별표를 이스케이프해 보낸다.
            var t = TextOf(@"본 가이드는 \*\*히요리 에디션\*\* 기준입니다.");
            Assert.That(t, Does.Contain("히요리 에디션"));
            Assert.That(t, Does.Not.Contain(@"\*"), "역슬래시 이스케이프가 그대로 보이면 안 된다");
        }

        [Test]
        public void RepeatedHeadingMarkers_AreCollapsed()
        {
            // 실측: "# # 📘 Project Lucia ..." — 제목 줄에 마커가 두 번 들어온다.
            var t = TextOf("# # 제목입니다");
            Assert.That(t, Does.Contain("제목입니다"));
            Assert.That(t, Does.Not.Contain("# 제목"), "중복 마커가 본문에 남으면 안 된다");
        }

        [Test]
        public void LeadingGitbookNotice_IsDropped()
        {
            // 깃북이 문서 맨 앞에 넣는 llms.txt 안내 인용문 — 사용자에겐 소음이다.
            const string md = "> For the complete documentation index, see [llms.txt](https://x/llms.txt).\n\n# 진짜 제목\n\n본문";
            var t = TextOf(md);
            Assert.That(t, Does.Contain("진짜 제목").And.Contain("본문"));
            Assert.That(t, Does.Not.Contain("llms.txt"), "머리말 인용문은 제거돼야 한다");
        }

        [Test]
        public void TableCell_LineBreak_BecomesNewline_InsideCell()
        {
            // 실측: "<p>Intel Core i3 …<br>(듀얼 코어 이상 필수)</p>" — 셀이 스스로 접히는 진짜 표라
            // <br>은 셀 안 줄바꿈으로 살린다(고정폭 표 시절엔 열 정렬 때문에 공백으로 접었다).
            const string md = "| 항목 | 값 |\n| --- | --- |\n| CPU | <p>i5 이상<br>쿼드 코어</p> |";
            var table = GuideMarkdown.Parse(md).Single(b => b.Kind == GuideBlockKind.Table);
            Assert.That(table.Rows[1][1], Is.EqualTo("i5 이상\n쿼드 코어"));
            Assert.That(table.Rows[1][1], Does.Not.Contain("<p>"), "HTML 태그는 제거");
        }

        [Test]
        public void Blockquote_AfterHeading_KeepsContent_DropsMarker()
        {
            // 실측: "> (경고 이모지) **주의사항**\n>\n> * 본 프로그램은 …" — '>'가 그대로 화면에 찍혔다(2026-09-04).
            const string md = "# 제목\n\n> **주의사항**\n>\n> * 첫째 항목\n> 본문 줄";
            var t = TextOf(md);
            Assert.That(t, Does.Contain("<b>주의사항</b>"));
            Assert.That(t, Does.Contain("· 첫째 항목"), "인용문 안 목록도 목록으로");
            Assert.That(t, Does.Contain("본문 줄"));
            // 태그 끝(</size>)의 '>'는 줄 끝에 올 수 있으니 줄 머리만 본다.
            Assert.That(t.Split('\n').Any(l => l.TrimStart().StartsWith(">")), Is.False, "인용 마커가 줄 머리에 남으면 안 된다");
        }

        [Test]
        public void Emoji_IsStripped_FontHasNoGlyph()
        {
            // 실측: "### (모니터 이모지) 시스템 요구 사양", "> (경고 이모지) 주의사항" — UI 폰트에 이모지 글리프가 없어
            // 두부 상자로 찍힌다(2026-09-04). 서로게이트 쌍·U+2600대 기호·변형 선택자(FE0F)를 걷어낸다.
            var t = TextOf("### \uD83D\uDDA5\uFE0F 시스템 요구 사양\n\n\u26A0\uFE0F 주의 \uD83D\uDCD8 안내");
            Assert.That(t, Does.Contain("시스템 요구 사양").And.Contain("주의").And.Contain("안내"));
            Assert.That(t, Does.Not.Contain("\uD83D").And.Not.Contain("\u26A0").And.Not.Contain("\uFE0F"),
                "이모지·변형 선택자는 제거");
            Assert.That(t, Does.Not.Contain("<b> 시스템"), "이모지 뒤 공백이 앞에 남지 않는다");
        }

        [Test]
        public void MarkdownImage_BecomesImageBlock()
        {
            // GitHub 등 일반 호스팅에서 쓰는 표준 문법 — 깃북의 <figure>와 함께 지원해야
            // 문서를 옮겨도 그대로 동작한다.
            var blocks = GuideMarkdown.Parse("![메인 화면](images/main.png)");
            var img = blocks.SingleOrDefault(b => b.Kind == GuideBlockKind.Image);
            Assert.That(img, Is.Not.Null);
            Assert.That(img.ImageUrl, Is.EqualTo("images/main.png"));
            Assert.That(img.Text, Is.EqualTo("메인 화면"), "alt는 캡션으로 쓴다");
        }

        [Test]
        public void MarkdownImage_SplitsSurroundingText()
        {
            var blocks = GuideMarkdown.Parse("앞\n\n![](https://cdn/a.png)\n\n뒤");
            Assert.That(blocks.Select(b => b.Kind),
                Is.EqualTo(new[] { GuideBlockKind.Text, GuideBlockKind.Image, GuideBlockKind.Text }));
        }

        [Test]
        public void MarkdownImage_IsNotConfusedWithLink()
        {
            // [텍스트](url)은 링크, ![텍스트](url)은 이미지 — 앞의 느낌표가 유일한 차이다.
            var blocks = GuideMarkdown.Parse("[문서](https://x/doc)");
            Assert.That(blocks.Any(b => b.Kind == GuideBlockKind.Image), Is.False);
            Assert.That(TextOf("[문서](https://x/doc)"), Does.Contain("<link="));
        }

        [Test]
        public void RelativeImageUrl_IsResolvedAgainstDocument()
        {
            // 실측: 깃북 이미지는 "/files/VbBuR28..." 상대 경로로 온다.
            const string doc = "https://melissa-industry.gitbook.io/projectlucia_client/page.md";
            Assert.That(GuideMarkdown.ResolveUrl(doc, "/files/abc123"),
                Is.EqualTo("https://melissa-industry.gitbook.io/files/abc123"));
            Assert.That(GuideMarkdown.ResolveUrl(doc, "https://cdn/x.png"),
                Is.EqualTo("https://cdn/x.png"), "절대 URL은 그대로 둔다");
        }

        [Test]
        public void ExtractImageUrls_PicksOneVariantPerImage_InOrder()
        {
            // 실측: 깃북 HTML에는 같은 이미지가 width/dpr 조합별로 여러 벌 들어 있다.
            const string html =
                "<img src=\"https://s/~gitbook/image?url=A&amp;width=400&amp;dpr=1&amp;sign=1\">" +
                "<img src=\"https://s/~gitbook/image?url=A&amp;width=768&amp;dpr=1&amp;sign=1\">" +
                "<img src=\"https://s/~gitbook/image?url=A&amp;width=768&amp;dpr=2&amp;sign=1\">" +
                "<img src=\"https://s/~gitbook/image?url=B&amp;width=768&amp;dpr=1&amp;sign=2\">";
            var urls = GuideMarkdown.ExtractImageUrls(html);
            Assert.That(urls.Count, Is.EqualTo(2), "이미지 1장당 한 벌만 골라야 한다");
            Assert.That(urls[0], Does.Contain("url=A").And.Contain("width=768").And.Contain("dpr=1"));
            Assert.That(urls[1], Does.Contain("url=B"), "문서 순서가 유지돼야 한다");
            Assert.That(urls[0], Does.Not.Contain("&amp;"), "HTML 이스케이프가 풀려야 요청이 된다");
        }

        [Test]
        public void ExtractImageUrls_EmptyHtml_ReturnsNone()
        {
            Assert.That(GuideMarkdown.ExtractImageUrls(null), Is.Empty);
            Assert.That(GuideMarkdown.ExtractImageUrls("<html><body>없음</body></html>"), Is.Empty);
        }

        [Test]
        public void EmptyOrNull_ReturnsNoBlocks()
        {
            Assert.That(GuideMarkdown.Parse(null), Is.Empty);
            Assert.That(GuideMarkdown.Parse("   \n\n  "), Is.Empty);
        }

        [Test]
        public void RealisticDocument_ProducesTextAndImages()
        {
            const string md =
                "# Project Lucia 가이드북\n\n" +
                "## 소개\n\n" +
                "본문 **강조** 입니다.\n\n" +
                "### 시스템 요구 사양\n\n" +
                "| 구분 | 최소 |\n| --- | --- |\n| CPU | i5 |\n\n" +
                "<figure><img src=\"https://cdn/x.png\" alt=\"\"><figcaption><p>메인 화면</p></figcaption></figure>\n\n" +
                "- 항목 하나\n- 항목 둘\n";
            var blocks = GuideMarkdown.Parse(md);
            Assert.That(blocks.Count(b => b.Kind == GuideBlockKind.Image), Is.EqualTo(1));
            Assert.That(blocks.Count(b => b.Kind == GuideBlockKind.Text), Is.GreaterThanOrEqualTo(2));
            var all = TextOf(md);
            Assert.That(all, Does.Contain("Project Lucia 가이드북"));
            Assert.That(all, Does.Contain("· 항목 하나"));
            var table = blocks.Single(b => b.Kind == GuideBlockKind.Table);
            Assert.That(table.Rows[1][1], Is.EqualTo("i5"));
        }
    }
}
