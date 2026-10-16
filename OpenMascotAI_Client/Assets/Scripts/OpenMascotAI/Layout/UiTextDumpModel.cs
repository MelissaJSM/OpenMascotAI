// ──────────────────────────────────────────────────────────────────────────────
// Layout/UiTextDumpModel.cs
// 화면 글 모음(순수, 스펙 2026-10-16 character-app-ui §10-1) — 금지어 검사기 scripts/ui/check_simple_view.py의 입력 형식
// [{"lang", "where", "text"}]로 모은다(같은 언어·자리·글은 한 번만, 빈 글은 뺀다). 단계 표지가 없는 설정 줄은 text를 비우고
// "unclassified"에 "카드/행"을 적는다(검사기는 빈 글을 건너뛰고, 수집 실행은 그 칸으로 분류 누락을 센다). 서식 태그(<b>·<color>…)는 걷는다.
// 쓰는 곳: GUI/Localize/UiTextDump(실빌드 -uitextdump, 나)·Tests/EditMode/UiText(순수 모델 글 내보내기, 가).
// EN: Pure collector of on-screen text in the checker's [{lang, where, text}] format (deduplicated, blanks dropped, rich-text tags
//     stripped); unclassified settings rows go in as empty text with an "unclassified" field. Used by the -uitextdump runtime dump
//     and the pure-model EditMode dump.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenMascotAI.Layout
{
    /// <summary>화면 글 모음 — 검사기 입력 JSON을 만든다(순수, EditMode UiTextDumpModelTests).</summary>
    public sealed class UiTextDumpModel
    {
        /// <summary>항목 하나.</summary>
        public readonly struct Item
        {
            /// <summary>"ko"·"en".</summary>
            public readonly string Lang;
            /// <summary>어디서(예: "settings/Menu", "log", "tray").</summary>
            public readonly string Where;
            /// <summary>화면 글(분류 누락 항목은 "").</summary>
            public readonly string Text;
            /// <summary>단계 표지가 없는 설정 줄 "카드/행"(그 밖에는 null).</summary>
            public readonly string Unclassified;

            /// <summary>필드를 그대로 채운다.</summary>
            public Item(string lang, string where, string text, string unclassified)
            {
                Lang = lang; Where = where; Text = text; Unclassified = unclassified;
            }
        }

        static readonly Regex RichTextTag = new Regex("<[^>]+>");
        readonly List<Item> _items = new List<Item>();
        readonly HashSet<string> _seen = new HashSet<string>();

        /// <summary>모은 항목 수.</summary>
        public int Count => _items.Count;
        /// <summary>모은 항목(넣은 순서).</summary>
        public IReadOnlyList<Item> Items => _items;

        /// <summary>글 하나를 넣는다 — 서식 태그를 걷고 앞뒤 공백을 지운 뒤 비었으면 버리고, 같은 언어·자리·글이 이미 있으면 버린다. 넣었으면 true.</summary>
        public bool Add(string lang, string where, string text)
        {
            var clean = StripTags(text);
            if (clean.Length == 0) return false;
            if (!_seen.Add("t|" + lang + "|" + where + "|" + clean)) return false;
            _items.Add(new Item(lang ?? "", where ?? "", clean, null));
            return true;
        }

        /// <summary>단계 표지가 없는 설정 줄을 넣는다(text "", unclassified = row). 같은 줄은 한 번만. 넣었으면 true.</summary>
        public bool AddUnclassified(string lang, string where, string row)
        {
            if (string.IsNullOrEmpty(row)) return false;
            if (!_seen.Add("u|" + lang + "|" + where + "|" + row)) return false;
            _items.Add(new Item(lang ?? "", where ?? "", "", row));
            return true;
        }

        /// <summary>서식 태그(&lt;b&gt;·&lt;color=…&gt;·&lt;link&gt; 등)를 걷고 앞뒤 공백을 지운다. null이면 "".</summary>
        public static string StripTags(string text)
            => string.IsNullOrEmpty(text) ? "" : RichTextTag.Replace(text, "").Trim();

        /// <summary>검사기 입력 JSON(UTF-8로 쓴다) — 항목마다 한 줄, 넣은 순서.</summary>
        public string ToJson()
        {
            var sb = new StringBuilder();
            sb.Append("[\n");
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                sb.Append("  {\"lang\": ");
                AppendString(sb, it.Lang);
                sb.Append(", \"where\": ");
                AppendString(sb, it.Where);
                sb.Append(", \"text\": ");
                AppendString(sb, it.Text);
                if (it.Unclassified != null)
                {
                    sb.Append(", \"unclassified\": ");
                    AppendString(sb, it.Unclassified);
                }
                sb.Append(i + 1 < _items.Count ? "},\n" : "}\n");
            }
            sb.Append("]\n");
            return sb.ToString();
        }

        /// <summary>JSON 글자열 — 따옴표·역슬래시·줄바꿈·탭·제어 문자를 이스케이프한다(한국어 등은 그대로).</summary>
        static void AppendString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append('\\').Append('"'); break;
                    case '\\': sb.Append('\\').Append('\\'); break;
                    case '\n': sb.Append('\\').Append('n'); break;
                    case '\r': sb.Append('\\').Append('r'); break;
                    case '\t': sb.Append('\\').Append('t'); break;
                    default:
                        if (c < ' ') sb.Append('\\').Append('u').Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
