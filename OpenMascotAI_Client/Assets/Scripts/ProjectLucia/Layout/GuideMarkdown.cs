using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace ProjectLucia.Layout
{
    /// <summary>가이드 문서 블록 — 텍스트 한 덩어리 또는 이미지 하나.</summary>
    public enum GuideBlockKind { Text, Image }

    public sealed class GuideBlock
    {
        public GuideBlockKind Kind;
        /// <summary>Text 블록: TMP 리치 텍스트. Image 블록: 캡션(없으면 빈 문자열).</summary>
        public string Text = "";
        /// <summary>Image 블록의 원본 URL.</summary>
        public string ImageUrl = "";
    }

    /// <summary>
    /// 깃북 마크다운 → TMP 리치 텍스트 변환기 (6차 F15).
    ///
    /// 깃북은 문서 URL에 .md를 붙이면 마크다운 원문을 준다 — HTML을 파싱하지 않아도 되므로
    /// 서식이 깨질 여지가 적다. 여기서는 UI에 의존하지 않는 순수 변환만 담당한다(테스트 대상).
    /// 실제 표시(네트워크·이미지 다운로드·오브젝트 생성)는 GUI 쪽 GuideDocument가 맡는다.
    ///
    /// 이미지는 텍스트 흐름을 끊는 별도 블록으로 뽑는다 — TMP 인라인 스프라이트는 런타임
    /// 다운로드 이미지와 궁합이 나빠서, 텍스트/이미지를 번갈아 쌓는 편이 단순하고 안전하다.
    /// 표는 TMP에 기능이 없어 &lt;mspace&gt;로 열을 맞춘 고정폭 텍스트로 바꾼다.
    /// </summary>
    public static class GuideMarkdown
    {
        // 헤딩 크기 — 본문 12px 기준 위계
        static readonly int[] HeadingSizes = { 20, 17, 15, 13 };

        // 이미지 표기 두 가지를 한 번에 잡아 **문서 순서**를 지킨다.
        //  · <figure>…</figure> — 깃북이 내보내는 형태
        //  · ![alt](url)        — 표준 마크다운. GitHub 등 일반 호스팅으로 옮겨도 그대로 동작한다.
        static readonly Regex FigureRx = new Regex(
            @"<figure>(?<inner>.*?)</figure>|!\[(?<alt>[^\]]*)\]\((?<mdurl>[^)\s]+)[^)]*\)",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);
        static readonly Regex ImgSrcRx = new Regex(
            @"<img[^>]*?\ssrc\s*=\s*""(?<url>[^""]+)""", RegexOptions.IgnoreCase);
        static readonly Regex CaptionRx = new Regex(
            @"<figcaption>(?<cap>.*?)</figcaption>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        static readonly Regex LinkRx = new Regex(@"\[(?<t>[^\]]*)\]\((?<u>[^)\s]+)[^)]*\)");
        static readonly Regex BoldRx = new Regex(@"\*\*(?<t>[^*]+)\*\*");
        static readonly Regex ItalicRx = new Regex(@"(?<![*\w])\*(?<t>[^*\n]+)\*(?!\*)");
        static readonly Regex CodeRx = new Regex(@"`(?<t>[^`]+)`");
        static readonly Regex TagRx = new Regex(@"<[^>]+>");

        /// <summary>
        /// 문서 안의 상대 경로를 절대 URL로 바꾼다.
        /// 깃북 이미지는 "/files/xxxx" 형태로 오므로(실측) 그대로는 받을 수 없다.
        /// </summary>
        public static string ResolveUrl(string baseUrl, string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return url;
            if (url.StartsWith("http://") || url.StartsWith("https://")) return url;
            if (string.IsNullOrWhiteSpace(baseUrl)) return url;
            return System.Uri.TryCreate(new System.Uri(baseUrl), url, out var abs)
                ? abs.AbsoluteUri : url;
        }

        static readonly Regex GitbookImageRx = new Regex(
            @"https://[^\s""'\\]*~gitbook/image\?[^\s""'\\]*", RegexOptions.IgnoreCase);

        /// <summary>
        /// 렌더된 깃북 HTML에서 실제 이미지 주소를 문서 순서대로 뽑는다 (6차 F15).
        ///
        /// 왜 필요한가: 마크다운 원문의 &lt;img src&gt;는 "/files/&lt;id&gt;" 내부 참조라 그대로는
        /// 받을 수 없다(실측 — HTML 페이지가 돌아온다). 실제 이미지는 서명이 붙은
        /// "~gitbook/image?url=...&amp;sign=..." 엔드포인트로만 제공된다. 서명을 만들 수 없으니
        /// HTML에서 주소를 읽어 마크다운의 figure와 **순서로** 짝짓는다.
        ///
        /// 같은 이미지가 화면 폭·해상도별로 여러 벌 들어 있어 width=768·dpr=1 한 벌만 고른다.
        /// </summary>
        public static List<string> ExtractImageUrls(string html)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(html)) return result;
            foreach (Match m in GitbookImageRx.Matches(html))
            {
                var url = m.Value.Replace("&amp;", "&").Replace(@"\u0026", "&");
                if (url.IndexOf("width=768", System.StringComparison.Ordinal) < 0) continue;
                if (url.IndexOf("dpr=1", System.StringComparison.Ordinal) < 0) continue;
                if (!result.Contains(url)) result.Add(url);
            }
            return result;
        }

        public static List<GuideBlock> Parse(string markdown)
        {
            var blocks = new List<GuideBlock>();
            if (string.IsNullOrWhiteSpace(markdown)) return blocks;

            // 이미지를 기준으로 문서를 자르고, 사이사이 텍스트를 변환한다.
            int cursor = 0;
            foreach (Match fig in FigureRx.Matches(markdown))
            {
                AddText(blocks, markdown.Substring(cursor, fig.Index - cursor));
                cursor = fig.Index + fig.Length;

                if (fig.Groups["mdurl"].Success)     // ![alt](url) — alt를 캡션으로 쓴다
                {
                    blocks.Add(new GuideBlock
                    {
                        Kind = GuideBlockKind.Image,
                        ImageUrl = fig.Groups["mdurl"].Value.Trim(),
                        Text = Clean(StripTags(fig.Groups["alt"].Value)),
                    });
                    continue;
                }

                var inner = fig.Groups["inner"].Value;
                var src = ImgSrcRx.Match(inner);
                if (!src.Success) continue;
                var cap = CaptionRx.Match(inner);
                blocks.Add(new GuideBlock
                {
                    Kind = GuideBlockKind.Image,
                    ImageUrl = src.Groups["url"].Value.Trim(),
                    Text = cap.Success ? Clean(StripTags(cap.Groups["cap"].Value)) : "",
                });
            }
            AddText(blocks, markdown.Substring(cursor));
            return blocks;
        }

        static void AddText(List<GuideBlock> blocks, string chunk)
        {
            var rich = Convert(chunk);
            if (string.IsNullOrWhiteSpace(rich)) return;
            blocks.Add(new GuideBlock { Kind = GuideBlockKind.Text, Text = rich });
        }

        /// <summary>마크다운 덩어리 → TMP 리치 텍스트.</summary>
        static string Convert(string chunk)
        {
            if (string.IsNullOrWhiteSpace(chunk)) return "";
            var lines = chunk.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var sb = new StringBuilder();
            var table = new List<string[]>();
            bool seenHeading = false;

            for (int i = 0; i < lines.Length; i++)
            {
                var raw = lines[i];
                var line = raw.Trim();

                // 깃북이 문서 맨 앞에 끼우는 안내 인용문(llms.txt 링크)은 사용자에겐 소음 —
                // 첫 헤딩 이전의 인용문은 버린다. 본문 중간의 인용문은 그대로 살린다.
                if (line.StartsWith(">") && !seenHeading) continue;

                // 표 — 연속된 | 행을 모아 한 번에 그린다.
                if (line.StartsWith("|"))
                {
                    // 표 칸 안의 <br>은 공백으로 접는다 — 줄바꿈이 들어가면 고정폭 열이 어긋난다.
                    var cells = SplitRow(Regex.Replace(line, @"<br\s*/?>", " ", RegexOptions.IgnoreCase));
                    if (!IsDivider(cells)) table.Add(cells);
                    continue;
                }
                FlushTable(sb, table);

                if (line.Length == 0) { sb.Append('\n'); continue; }
                if (IsRule(line)) continue;               // --- 구분선은 여백으로 흡수

                int level = HeadingLevel(line);
                if (level > 0)
                {
                    seenHeading = true;
                    // 실측: "# # 📘 제목" 처럼 마커가 중복돼 온다 — 남은 마커도 걷어낸다.
                    var text = line.Substring(level).TrimStart();
                    while (text.StartsWith("#")) text = text.TrimStart('#').TrimStart();
                    var body = Inline(text);
                    int size = HeadingSizes[System.Math.Min(level, HeadingSizes.Length) - 1];
                    sb.Append("<size=").Append(size).Append("><b>").Append(body)
                      .Append("</b></size>\n");
                    continue;
                }

                if (line.StartsWith("- ") || line.StartsWith("* "))
                {
                    sb.Append("· ").Append(Inline(line.Substring(2).Trim())).Append('\n');
                    continue;
                }

                sb.Append(Inline(line)).Append('\n');
            }
            FlushTable(sb, table);
            return Clean(sb.ToString());
        }

        static int HeadingLevel(string line)
        {
            int n = 0;
            while (n < line.Length && line[n] == '#') n++;
            return n > 0 && n <= 6 && n < line.Length && line[n] == ' ' ? n : 0;
        }

        static bool IsRule(string line) =>
            line.Length >= 3 && (line.TrimEnd('-') == "" || line.TrimEnd('*') == "" || line.TrimEnd('_') == "");

        static string[] SplitRow(string line)
        {
            var body = line.Trim();
            if (body.StartsWith("|")) body = body.Substring(1);
            if (body.EndsWith("|")) body = body.Substring(0, body.Length - 1);
            var parts = body.Split('|');
            for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim();
            return parts;
        }

        /// <summary>| --- | --- | 같은 정렬 지정행인지.</summary>
        static bool IsDivider(string[] cells)
        {
            foreach (var c in cells)
            {
                var t = c.Replace(":", "").Trim();
                if (t.Length == 0 || t.TrimStart('-').Length != 0) return false;
            }
            return cells.Length > 0;
        }

        /// <summary>모아둔 표 행을 고정폭으로 열 맞춰 출력한다. TMP에는 표가 없어
        /// &lt;mspace&gt;로 글자 폭을 고정해야 열이 어긋나지 않는다.</summary>
        static void FlushTable(StringBuilder sb, List<string[]> rows)
        {
            if (rows.Count == 0) return;
            int cols = 0;
            foreach (var r in rows) cols = System.Math.Max(cols, r.Length);
            var width = new int[cols];
            foreach (var r in rows)
                for (int c = 0; c < r.Length; c++)
                    width[c] = System.Math.Max(width[c], VisualLength(Inline(r[c])));

            sb.Append("<mspace=0.6em>");
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                for (int c = 0; c < cols; c++)
                {
                    var cell = c < r.Length ? Inline(r[c]) : "";
                    sb.Append(cell);
                    int padding = width[c] - VisualLength(cell) + 2;
                    sb.Append(' ', System.Math.Max(padding, 1));
                }
                sb.Append('\n');
                if (i == 0) sb.Append('\n');   // 머리행과 본문 사이 한 줄
            }
            sb.Append("</mspace>");
            rows.Clear();
        }

        /// <summary>태그를 뺀 글자 수 — 열 맞춤용. 한글은 고정폭에서 두 칸을 차지한다.</summary>
        static int VisualLength(string s)
        {
            var plain = TagRx.Replace(s, "");
            int n = 0;
            foreach (var ch in plain) n += ch > 0x2000 ? 2 : 1;
            return n;
        }

        /// <summary>인라인 서식 — 링크·굵게·기울임·코드. 그 밖의 HTML 태그는 제거.</summary>
        static string Inline(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = StripTags(s);
            // 깃북은 별표·물결 등을 이스케이프해 보낸다(실측 "\*\*히요리 에디션\*\*").
            // 서식 변환 전에 풀어야 굵게/기울임이 제대로 잡히고 역슬래시도 안 남는다.
            s = Regex.Replace(s, @"\\([\\`*_{}\[\]()#+\-.!~|])", "$1");
            s = CodeRx.Replace(s, m => "<color=#" + Hex(UiTheme.TextSecondary) + ">"
                                       + m.Groups["t"].Value + "</color>");
            s = BoldRx.Replace(s, m => "<b>" + m.Groups["t"].Value + "</b>");
            s = ItalicRx.Replace(s, m => "<i>" + m.Groups["t"].Value + "</i>");
            s = LinkRx.Replace(s, m =>
                "<link=\"" + m.Groups["u"].Value + "\"><color=#" + Hex(UiTheme.Accent) + ">"
                + "<u>" + m.Groups["t"].Value + "</u></color></link>");
            return s;
        }

        /// <summary>TMP가 모르는 HTML 태그 제거 — 깃북 마크다운에는 &lt;mark&gt;·&lt;br&gt;
        /// 같은 인라인 HTML이 섞여 온다. &lt;br&gt;만 줄바꿈으로 살린다.</summary>
        static string StripTags(string s)
        {
            s = Regex.Replace(s, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
            return TagRx.Replace(s, "");
        }

        static string Hex(UnityEngine.Color c) => UnityEngine.ColorUtility.ToHtmlStringRGB(c);

        /// <summary>연속 빈 줄 정리 + 앞뒤 여백 제거.</summary>
        static string Clean(string s)
        {
            s = Regex.Replace(s, @"\n{3,}", "\n\n");
            return s.Trim();
        }
    }
}
