// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/AppNameMatch.cs
// 앱 이름 유사 매칭(순수 로직, EditMode 테스트 대상) — 한글 로마자화 + 발음 규칙 정규화 + 자음 뼈대 비교로
// "위드"→워드, "디스코드"→Discord, "hangul"→한글을 같은 앱으로 본다. AppAliases.ResolveTargetEx/FuzzyAliasName·AppTools.PickProcessName이 부른다.
// EN: Pure fuzzy matcher for app names: romanize Hangul, normalize English spelling rules, compare consonant
//     skeletons. Skeleton-equal = auto-pick, edit distance 1 = suggestion only. Used by AppAliases and AppTools.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 앱 이름 유사 매칭(순수, 4차 스펙 §3) — "위드"(ASR 오인식)·"디스코드"(영어 이름의 한글 발음)·"hangul"(한글 이름의 영어 인식)을
    /// 같은 앱으로 본다. 원리: 한글은 로마자화하고, 양쪽을 발음 규칙으로 정규화한 뒤 **자음 뼈대**만 비교한다.
    /// 뼈대가 같으면 강한 후보(자동 채택 가능), 편집 거리 1이면 제안만. 충실도보다 **양쪽에 같은 변환**을 거는 일관성이 핵심이다.
    /// </summary>
    public static class AppNameMatch
    {
        // 개정 로마자 표기(초성 19·중성 21·종성 28). 종성은 대표음.
        static readonly string[] Cho = { "g", "kk", "n", "d", "tt", "r", "m", "b", "pp", "s", "ss", "", "j", "jj", "ch", "k", "t", "p", "h" };
        static readonly string[] Jung = { "a", "ae", "ya", "yae", "eo", "e", "yeo", "ye", "o", "wa", "wae", "oe", "yo", "u", "wo", "we", "wi", "yu", "eu", "ui", "i" };
        static readonly string[] Jong = { "", "k", "k", "k", "n", "n", "n", "t", "l", "k", "m", "l", "l", "l", "p", "l", "m", "p", "p", "t", "t", "ng", "t", "t", "k", "t", "p", "t" };

        /// <summary>Score 결과 — 작을수록 좋다. Exact 정확 일치 / SkeletonEqual 뼈대 같음(자동 채택) / Near 편집 거리 1(제안만) / None 무관.</summary>
        public const int Exact = 0, SkeletonEqual = 1, Near = 2, None = -1;

        /// <summary>한글 음절을 개정 로마자로(그 밖 문자는 그대로).</summary>
        public static string Romanize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length * 3);
            foreach (var ch in s)
            {
                if (ch >= 0xAC00 && ch <= 0xD7A3)
                {
                    int code = ch - 0xAC00;
                    int jong = code % 28, jung = (code / 28) % 21, cho = code / (28 * 21);
                    sb.Append(Cho[cho]).Append(Jung[jung]).Append(Jong[jong]);
                }
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        /// <summary>
        /// 발음 자음 뼈대. 영어 철자 규칙(tch→ch, chr→kr, ph→f, tion→sn, ce/ci→s, dg→j, th→s, 모음 뒤 r 탈락, re+자음의 묵음 e, 어말 유성 s→z, lk→k …)을 적용하고
        /// 동치 묶음({f,v,p,b}→p, {c,k,q,g}→k, {z,j}→j, {d,t}→t, {r,l}→l, sh→s, ng→n)으로 접은 뒤 모음을 뺀다.
        /// </summary>
        public static string Skeleton(string s)
        {
            var t = Romanize((s ?? "").Trim().ToLowerInvariant());
            var latin = new StringBuilder(t.Length);
            foreach (var ch in t) if (ch >= 'a' && ch <= 'z') latin.Append(ch);   // 공백·숫자·기호 제거(“Word 2021”·“Notepad++”)
            var w = latin.ToString();
            if (w.Length == 0) return "";
            w = w.Replace("tch", "ch").Replace("chr", "kr").Replace("ch", "q").Replace("ph", "f")
                 .Replace("tion", "sn").Replace("sion", "sn").Replace("th", "s").Replace("qu", "k").Replace("x", "ks").Replace("ck", "k")
                 .Replace("ce", "se").Replace("ci", "si").Replace("cy", "sy").Replace("dg", "tj")
                 .Replace("wh", "w").Replace("sh", "s").Replace("lk", "k").Replace("lm", "m").Replace("ng", "n");
            w = DropSilentEAfterR(w);
            w = DropPostVocalicR(w);
            if (w.Length > 2 && w[w.Length - 1] == 'e' && !IsVowel(w[w.Length - 2])) w = w.Substring(0, w.Length - 1);   // 묵음 e(chrome·line)
            if (w.Length > 1 && w[w.Length - 1] == 's' && "mnlaeiouyrgbdv".IndexOf(w[w.Length - 2]) >= 0) w = w.Substring(0, w.Length - 1) + "z";   // 어말 유성 s(teams→팀즈)
            var sb = new StringBuilder(w.Length);
            char last = '\0';
            foreach (var ch in w)
            {
                if (IsVowel(ch)) continue;
                char m = Map(ch);
                if (m == last) continue;
                sb.Append(m); last = m;
            }
            return sb.ToString();
        }

        /// <summary>r 뒤·자음 앞의 e는 묵음(firefox → firfox) — 이어서 r 탈락 규칙이 먹는다.</summary>
        static string DropSilentEAfterR(string w)
        {
            var sb = new StringBuilder(w.Length);
            for (int i = 0; i < w.Length; i++)
            {
                if (w[i] == 'e' && i > 0 && w[i - 1] == 'r' && i + 1 < w.Length && !IsVowel(w[i + 1])) continue;
                sb.Append(w[i]);
            }
            return sb.ToString();
        }

        /// <summary>모음 뒤·자음 앞(또는 끝)의 r은 뺀다 — 한글 표기가 떨어뜨린다(워드/word, 디스코드/discord, 포트/port).</summary>
        static string DropPostVocalicR(string w)
        {
            var sb = new StringBuilder(w.Length);
            for (int i = 0; i < w.Length; i++)
            {
                if (w[i] == 'r' && i > 0 && IsVowel(w[i - 1]) && (i + 1 >= w.Length || !IsVowel(w[i + 1]))) continue;
                sb.Append(w[i]);
            }
            return sb.ToString();
        }

        /// <summary>모음 판정 — y도 모음으로 본다(spotify·teams 계열의 반모음).</summary>
        static bool IsVowel(char c) => c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u' || c == 'y';

        /// <summary>자음 동치 묶음으로 접기 — 한글 표기가 구분하지 않는 f/v/p/b, c/k/q/g, z/j, d/t, r/l을 한 글자로.</summary>
        static char Map(char c)
        {
            switch (c)
            {
                case 'f': case 'v': case 'p': case 'b': return 'p';
                case 'c': case 'k': case 'q': case 'g': return 'k';
                case 'z': case 'j': return 'j';
                case 'd': case 't': return 't';
                case 'r': case 'l': return 'l';
                default: return c;
            }
        }

        /// <summary>
        /// 질의와 후보의 점수 — 0 정확(대소문자·공백 무시) / 1 뼈대 같음 / 2 뼈대 편집 거리 1(첫 자음 같음, 길이 3 이상) / -1 무관.
        /// 후보에 버전·부제가 붙어 있으면("Word 2021", "한글 2022") 첫 단어도 본다 — 단 첫 단어 일치는 **제안까지만**(정확 일치는 1,
        /// 뼈대 일치는 2): "디스크"가 "task manager"의 task와 같다고 작업 관리자를 켜면 안 된다(리뷰 I2·I3).
        /// </summary>
        public static int Score(string query, string candidate)
        {
            var q = (query ?? "").Trim(); var c = (candidate ?? "").Trim();
            if (q.Length == 0 || c.Length == 0) return None;
            if (string.Equals(q, c, StringComparison.OrdinalIgnoreCase)) return Exact;
            int best = SkeletonScore(q, c);
            int sp = c.IndexOf(' ');
            if (sp > 0)
            {
                var head = c.Substring(0, sp);
                if (string.Equals(q, head, StringComparison.OrdinalIgnoreCase)) return Min(best, SkeletonEqual);
                int hs = SkeletonScore(q, head);
                if (hs != None) best = Min(best, Near);
            }
            return best;
        }

        /// <summary>뼈대만으로 낸 점수(정확 일치·첫 단어 규칙은 Score가 얹는다). 뼈대가 2자 미만이면 판정 불가(None).</summary>
        static int SkeletonScore(string q, string c)
        {
            var a = Skeleton(q); var b = Skeleton(c);
            if (a.Length < 2 || b.Length < 2) return None;
            if (a == b)
            {
                // 자음 2개짜리 뼈대는 너무 자주 겹친다(nt: 노트·유니티, tk: 도커·닥) — 모음열까지 가까울 때만 강한 일치(리뷰 M1).
                if (a.Length < 3 && Levenshtein(Vowels(q), Vowels(c)) > 1) return Near;
                return SkeletonEqual;
            }
            if (a.Length >= 3 && b.Length >= 3 && a[0] == b[0] && Levenshtein(a, b) == 1) return Near;
            return None;
        }

        /// <summary>로마자 모음열(짧은 뼈대의 보조 판정) — 위드 "ieu" vs 워드 "oeu"는 1, 노트 "oeu" vs 유니티 "yuii"는 멀다.</summary>
        static string Vowels(string s)
        {
            var t = Romanize((s ?? "").Trim().ToLowerInvariant());
            if (t.Length > 2 && t.EndsWith("eu", StringComparison.Ordinal)) t = t.Substring(0, t.Length - 2);   // 어말 삽입 모음(워드 wodeu → wod)
            var sb = new StringBuilder();
            foreach (var ch in t) if (IsVowel(ch)) sb.Append(ch);
            return sb.ToString();
        }

        /// <summary>점수 둘 중 더 좋은 쪽 — None(-1)은 "없음"이지 최솟값이 아니므로 따로 처리한다.</summary>
        static int Min(int a, int b) => a == None ? b : b == None ? a : Math.Min(a, b);

        /// <summary>점수 1(뼈대 일치) 이하만 자동 채택 — 2는 되묻는다.</summary>
        public static bool IsAutoPick(int score) => score == Exact || score == SkeletonEqual;

        /// <summary>
        /// 후보 중 최선 — 최소 점수가 유일하면 winner(점수 함께), 최소 점수 후보가 여럿이거나 점수 2뿐이면 winner 없이 suggestions(최대 5).
        /// 정확 일치가 있으면 항상 그것(여럿이면 첫 것).
        /// </summary>
        public static string Best(string query, IEnumerable<string> candidates, out int score, out List<string> suggestions)
        {
            var grouped = new List<KeyValuePair<string, string>>();
            if (candidates != null) foreach (var c in candidates) grouped.Add(new KeyValuePair<string, string>(c, c));
            return BestGrouped(query, grouped, out score, out suggestions);
        }

        /// <summary>
        /// (이름, 그룹) 후보판 — 같은 그룹(같은 앱: "노션"과 "notion"이 같은 exe)은 하나로 세어 동점으로 되묻지 않는다(리뷰 I1).
        /// 그룹 점수 = 이름들 중 최선, 돌려주는 이름 = 그 그룹에서 가장 좋은 이름. 정확 일치가 여럿이면 그것도 동점(되묻기).
        /// </summary>
        public static string BestGrouped(string query, IEnumerable<KeyValuePair<string, string>> candidates, out int score, out List<string> suggestions)
        {
            suggestions = new List<string>();
            score = None;
            if (candidates == null) return null;
            var byGroup = new Dictionary<string, KeyValuePair<string, int>>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (var kv in candidates)
            {
                var name = (kv.Key ?? "").Trim();
                if (name.Length == 0) continue;
                var group = string.IsNullOrWhiteSpace(kv.Value) ? name : kv.Value.Trim();
                int s = Score(query, name);
                if (s == None) continue;
                if (!byGroup.TryGetValue(group, out var cur)) { byGroup[group] = new KeyValuePair<string, int>(name, s); order.Add(group); }
                else if (s < cur.Value) byGroup[group] = new KeyValuePair<string, int>(name, s);
            }
            if (order.Count == 0) return null;
            int min = int.MaxValue;
            foreach (var g in order) if (byGroup[g].Value < min) min = byGroup[g].Value;
            var top = new List<string>();
            foreach (var g in order) if (byGroup[g].Value == min) top.Add(byGroup[g].Key);
            score = min;
            if (top.Count == 1 && IsAutoPick(min)) return top[0];
            foreach (var g in order) { if (suggestions.Count >= 5) break; suggestions.Add(byGroup[g].Key); }
            return null;
        }

        /// <summary>편집 거리(표준 DP). 뼈대·모음열은 짧아서 O(n·m) 표가 부담이 없다.</summary>
        static int Levenshtein(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                }
            return d[a.Length, b.Length];
        }
    }
}
