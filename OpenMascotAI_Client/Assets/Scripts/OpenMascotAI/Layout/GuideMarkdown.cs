// ──────────────────────────────────────────────────────────────────────────────
// Layout/GuideMarkdown.cs
// 가이드 문서(깃북/저장소 마크다운) → TMP 리치 텍스트·이미지·표 블록 변환기와 표 열 폭 가중치 계산 — 순수 로직.
// GUI/Guide/GuideDocument가 내려받은 본문을 Parse로 블록화하고 ResolveUrl로 이미지 주소를 푼다. 문서 위치는 GuideSource가 정한다.
// EN: Pure Markdown → TextMeshPro rich-text converter for the in-app guide (text/image/table blocks,
//     column-weight math, URL resolution). Driven by GuideDocument; document location comes from GuideSource.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenMascotAI.Layout
{
    /// <summary>가이드 문서 블록 — 텍스트 한 덩어리, 이미지 하나, 또는 표 하나.</summary>
    public enum GuideBlockKind { Text, Image, Table }

    /// <summary>변환 결과 한 조각 — Kind에 따라 Text/ImageUrl/Rows 중 해당 필드만 의미가 있다.</summary>
    public sealed class GuideBlock
    {
        /// <summary>블록 종류 — 어떤 필드를 읽을지 정한다.</summary>
        public GuideBlockKind Kind;
        /// <summary>Text 블록: TMP 리치 텍스트. Image 블록: 캡션(없으면 빈 문자열).</summary>
        public string Text = "";
        /// <summary>Image 블록의 원본 URL.</summary>
        public string ImageUrl = "";
        /// <summary>Table 블록: 행 목록(0행 = 머리행). 셀은 TMP 리치 텍스트, 모든 행의 길이가 같다(빈 셀로 채움).</summary>
        public List<string[]> Rows;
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
    /// 표는 셀 단위 Table 블록으로 넘긴다 — GUI가 가로 레이아웃으로 진짜 표를 그린다
    /// (2026-09-04 이전엔 &lt;mspace&gt; 고정폭 텍스트였는데, 본문 18pt에서 내용 폭을 넘겨 열이 겹쳤다).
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
        // <figure> 안의 <img src="…">
        static readonly Regex ImgSrcRx = new Regex(
            @"<img[^>]*?\ssrc\s*=\s*""(?<url>[^""]+)""", RegexOptions.IgnoreCase);
        // <figcaption> 캡션
        static readonly Regex CaptionRx = new Regex(
            @"<figcaption>(?<cap>.*?)</figcaption>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        // [텍스트](url)
        static readonly Regex LinkRx = new Regex(@"\[(?<t>[^\]]*)\]\((?<u>[^)\s]+)[^)]*\)");
        // **굵게**
        static readonly Regex BoldRx = new Regex(@"\*\*(?<t>[^*]+)\*\*");
        // *기울임* — 굵게 마커(**)·단어 안 별표는 제외
        static readonly Regex ItalicRx = new Regex(@"(?<![*\w])\*(?<t>[^*\n]+)\*(?!\*)");
        // `코드`
        static readonly Regex CodeRx = new Regex(@"`(?<t>[^`]+)`");
        // 임의의 HTML 태그(제거 대상)
        static readonly Regex TagRx = new Regex(@"<[^>]+>");
        // 이모지 — UI 폰트(비트맵 계열)에 글리프가 없어 두부 상자로 찍힌다(2026-09-04 실측 "🖥️ 시스템 요구 사양").
        // 서로게이트 쌍(U+1F000대 이상)·기호 블록(U+2600~27BF, 2B00~2BFF)·변형 선택자·ZWJ·키캡을 걷어내고
        // 뒤따르는 공백 하나까지 같이 지워 "  시스템"처럼 앞이 비지 않게 한다.
        static readonly Regex EmojiRx = new Regex(
            @"(?:[\uD800-\uDBFF][\uDC00-\uDFFF]|[\u2600-\u27BF\u2B00-\u2BFF\u2300-\u23FF]|[\uFE0F\u200D\u20E3])+\s?");

        /// <summary>표 열 폭 하한(전체 대비 비율) — 짧은 "항목" 열도 이보다 좁아지지 않는다.</summary>
        public const float MinColumnShare = 0.16f;

        /// <summary>
        /// 열별 내용 길이(태그 제외, 한글 2칸)로 폭 가중치를 만든다. 합 1. 어떤 열도 <see cref="MinColumnShare"/>
        /// 아래로 내려가지 않게 바닥을 깐 뒤 다시 정규화한다. 행이 없으면 빈 배열.
        /// </summary>
        public static float[] ColumnWeights(List<string[]> rows)
        {
            if (rows == null || rows.Count == 0) return new float[0];
            int cols = 0;
            foreach (var r in rows) cols = System.Math.Max(cols, r?.Length ?? 0);
            if (cols == 0) return new float[0];
            var len = new float[cols];
            foreach (var r in rows)
                for (int c = 0; c < (r?.Length ?? 0); c++)
                {
                    // 셀 안 줄바꿈은 가장 긴 줄만 센다 — <br>로 나뉜 셀이 폭을 과점하지 않게.
                    int longest = 0;
                    foreach (var line in (r[c] ?? "").Split('\n'))
                        longest = System.Math.Max(longest, VisualLength(line));
                    len[c] = System.Math.Max(len[c], System.Math.Max(longest, 4));
                }
            float total = 0f;
            foreach (var l in len) total += l;
            var w = new float[cols];
            for (int c = 0; c < cols; c++) w[c] = len[c] / total;
            // 바닥 깔기 — 하한에 걸린 열은 MinColumnShare로 고정하고, 나머지 열이 남은 몫을 비율대로 나눈다.
            // 한 열을 올리면 다른 열이 새로 하한에 걸릴 수 있어 열 수만큼 반복한다.
            var floored = new bool[cols];
            for (int pass = 0; pass < cols; pass++)
            {
                bool changed = false;
                for (int c = 0; c < cols; c++)
                    if (!floored[c] && w[c] < MinColumnShare) { floored[c] = true; changed = true; }
                if (!changed) break;
                int nFloor = 0; float free = 0f;
                for (int c = 0; c < cols; c++) { if (floored[c]) nFloor++; else free += w[c]; }
                float rest = 1f - nFloor * MinColumnShare;
                if (nFloor == cols || free <= 0f) { for (int c = 0; c < cols; c++) w[c] = 1f / cols; return w; }
                for (int c = 0; c < cols; c++) w[c] = floored[c] ? MinColumnShare : w[c] / free * rest;
            }
            return w;
        }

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

        // 깃북 서명 이미지 주소를 렌더된 HTML에서 뽑던 ExtractImageUrls는 2026-09-16에 삭제했다.
        // 문서를 저장소 raw 경로로 옮기면서 본문의 상대 경로가 ResolveUrl로 그대로 풀리게 되어
        // 우회로 자체가 필요 없어졌다(GuideSource 주석 참고).

        /// <summary>마크다운 전체 → 블록 목록(문서 순서). 이미지 표기를 경계로 잘라 사이 텍스트를 AddText로 변환한다. 빈 입력은 빈 목록.</summary>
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

        /// <summary>이미지 사이의 마크다운 덩어리를 Text/Table 블록으로 바꿔 순서대로 덧붙인다.</summary>
        static void AddText(List<GuideBlock> blocks, string chunk)
        {
            if (string.IsNullOrWhiteSpace(chunk)) return;
            var lines = chunk.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var sb = new StringBuilder();
            var table = new List<string[]>();
            bool seenHeading = false;

            for (int i = 0; i < lines.Length; i++)
            {
                var raw = lines[i];
                var line = raw.Trim();

                // 깃북이 문서 맨 앞에 끼우는 안내 인용문(llms.txt 링크)은 사용자에겐 소음 —
                // 첫 헤딩 이전의 인용문은 버린다. 본문 중간의 인용문은 마커('>')만 떼고 내용을 살린다
                // (실측 2026-09-04: "> ⚠️ **주의사항**" 의 '>'가 그대로 찍혔다). 인용문 안 목록·본문은
                // 아래 일반 규칙을 그대로 탄다.
                if (line.StartsWith(">"))
                {
                    if (!seenHeading) continue;
                    line = line.TrimStart('>').Trim();
                }

                // 표 — 연속된 | 행을 모아 Table 블록 하나로 넘긴다. 셀 안 <br>은 StripTags가 줄바꿈으로 살린다
                // (셀이 스스로 접히는 진짜 표라 줄바꿈이 열을 어긋내지 않는다).
                if (line.StartsWith("|"))
                {
                    var cells = SplitRow(line);
                    if (!IsDivider(cells)) table.Add(cells);
                    continue;
                }
                FlushTable(blocks, sb, table);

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
            FlushTable(blocks, sb, table);
            FlushText(blocks, sb);
        }

        /// <summary>모아둔 리치 텍스트를 Text 블록으로 내보낸다(비어 있으면 생략).</summary>
        static void FlushText(List<GuideBlock> blocks, StringBuilder sb)
        {
            var rich = Clean(sb.ToString());
            sb.Clear();
            if (string.IsNullOrWhiteSpace(rich)) return;
            blocks.Add(new GuideBlock { Kind = GuideBlockKind.Text, Text = rich });
        }

        /// <summary>"# " 접두의 개수(1~6) — 헤딩이 아니면 0. '#' 뒤에 공백이 있어야 헤딩으로 본다.</summary>
        static int HeadingLevel(string line)
        {
            int n = 0;
            while (n < line.Length && line[n] == '#') n++;
            return n > 0 && n <= 6 && n < line.Length && line[n] == ' ' ? n : 0;
        }

        /// <summary>---·***·___ 수평선인가(3자 이상).</summary>
        static bool IsRule(string line) =>
            line.Length >= 3 && (line.TrimEnd('-') == "" || line.TrimEnd('*') == "" || line.TrimEnd('_') == "");

        /// <summary>"| a | b |" 한 행을 셀 배열로 — 양끝 파이프를 떼고 셀마다 Trim.</summary>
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

        /// <summary>모아둔 표 행을 Table 블록으로 내보낸다. 앞서 쌓인 텍스트는 먼저 Text 블록으로 끊어
        /// 문서 순서(텍스트 → 표 → 텍스트)를 지킨다. 짧은 행은 빈 셀로 채워 열 수를 맞춘다.</summary>
        static void FlushTable(List<GuideBlock> blocks, StringBuilder sb, List<string[]> rows)
        {
            if (rows.Count == 0) return;
            FlushText(blocks, sb);
            int cols = 0;
            foreach (var r in rows) cols = System.Math.Max(cols, r.Length);
            var table = new List<string[]>(rows.Count);
            foreach (var r in rows)
            {
                var cells = new string[cols];
                for (int c = 0; c < cols; c++) cells[c] = c < r.Length ? Inline(r[c]).Trim() : "";
                table.Add(cells);
            }
            blocks.Add(new GuideBlock { Kind = GuideBlockKind.Table, Rows = table });
            rows.Clear();
        }

        /// <summary>태그를 뺀 글자 수 — 열 폭 가중치용. 한글은 두 칸으로 센다.</summary>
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
            s = EmojiRx.Replace(s, "");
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

        /// <summary>Color → "RRGGBB"(TMP color 태그용).</summary>
        static string Hex(UnityEngine.Color c) => UnityEngine.ColorUtility.ToHtmlStringRGB(c);

        /// <summary>연속 빈 줄 정리 + 앞뒤 여백 제거.</summary>
        static string Clean(string s)
        {
            s = Regex.Replace(s, @"\n{3,}", "\n\n");
            return s.Trim();
        }
    }
}
