// ──────────────────────────────────────────────────────────────────────────────
// Audio/WakeNameMatcher.cs
// 호출 활성화(voice.callNow)의 이름 판정(C11) — 전사한 말에 캐릭터 호출명이 들어 있는가, 들어 있으면 서버에 보낼 말은 무엇인가. 순수.
// ① 공백을 무시하고 비교한다(음성 인식이 이름 중간에 띄어쓰기를 넣거나 뺀다) ② 이름 전체가 아니어도 이름을 공백으로 나눈
// 2자 이상 낱말 하나만 있으면 호출로 본다("모모세 히요리" → "히요리야") ③ 부르는 말(문장 앞·끝의 이름 + 호격 조사)만 떼고,
// 문장 속 이름("오늘 히요리랑 놀았어")은 그대로 둔다 — 떼면 문장이 망가진다 ④ 이름만 부르고 할 말이 없으면 HasMessage=false.
// 단, 라틴 문자 이름(영문 등)은 ①을 이름의 낱말 사이에만 적용하고 낱말 경계를 지킨다 — 공백을 다 무시하면 "Sam"이
// "It is a map"의 "s a m"처럼 낱말을 넘나들어 맞았다(K6 검토). 앞뒤가 라틴 글자가 아닌 온전한 낱말만 친다(붙여 쓰는 한국어 조사는 경계).
// AudioBridge/StreamingSampleMic.Pipeline이 발화마다 부른다.
// EN: Pure wake-name check for "call activation" (C11): whitespace-insensitive, accepts any 2+ character word of the
//     character name, strips the name only when used vocatively (sentence start/end + vocative particle), and reports
//     whether anything is left to send. Latin-script names match whole words only (no Latin letter on either side).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Text;

namespace OpenMascotAI.Audio
{
    /// <summary>이름 판정 결과.</summary>
    public readonly struct WakeNameMatch
    {
        /// <summary>호출명(전체 또는 2자 이상 낱말)이 들어 있었다.</summary>
        public readonly bool Called;
        /// <summary>서버에 보낼 말 — 부르는 말이면 이름(과 호격 조사)을 뗀 나머지, 문장 속 이름이면 원문. 호출이 아니면 빈 문자열.</summary>
        public readonly string Remainder;
        /// <summary>맞은 이름(전체 이름 또는 낱말, 호출명 표기 그대로) — 로그용. 호출이 아니면 빈 문자열.</summary>
        public readonly string MatchedName;

        /// <summary>결과 하나를 만든다.</summary>
        public WakeNameMatch(bool called, string remainder, string matchedName)
        {
            Called = called;
            Remainder = remainder ?? "";
            MatchedName = matchedName ?? "";
        }

        /// <summary>보낼 말이 남았는가 — 이름만 불렀으면 false(기존처럼 무시하되 사유를 로그에 남긴다).</summary>
        public bool HasMessage => Called && !string.IsNullOrWhiteSpace(Remainder);
    }

    /// <summary>호출명 판정(순수).</summary>
    public static class WakeNameMatcher
    {
        /// <summary>호출로 인정하는 이름 낱말의 최소 글자 수 — 한 글자 낱말("김")은 흔한 말에 섞여 오호출을 부른다.</summary>
        public const int MinWordLength = 2;

        /// <summary>이름 바로 뒤에 붙는 부르는 말끝(호격 조사·호칭) — 뒤에 경계(끝·공백·문장부호)가 와야 떼어 낸다.</summary>
        static readonly string[] VocativeSuffixes = { "야", "아", "님", "씨", "짱", "쨩", "양", "군" };   // loc-ignore — 호격 조사 매칭

        /// <summary>utterance(전사·필터를 거친 말)에서 callName(서버 캐릭터 이름)을 찾는다. 둘 중 하나라도 비면 호출 아님.</summary>
        public static WakeNameMatch Match(string utterance, string callName)
        {
            if (string.IsNullOrWhiteSpace(utterance) || string.IsNullOrWhiteSpace(callName))
                return new WakeNameMatch(false, "", "");

            // 공백을 뺀 소문자 사본과 원문 위치 대응표(한글 등) — 찾은 자리를 원문 구간으로 되돌려 뗀다.
            var map = new List<int>(utterance.Length);
            var norm = new StringBuilder(utterance.Length);
            for (int i = 0; i < utterance.Length; i++)
            {
                if (char.IsWhiteSpace(utterance[i])) continue;
                norm.Append(char.ToLowerInvariant(utterance[i]));
                map.Add(i);
            }
            string n = norm.ToString();

            foreach (var name in Candidates(callName))
            {
                (int start, int end) first, last;
                bool found = IsLatinName(name)
                    ? FindLatinWords(utterance, name, out first, out last)        // 영문 등 — 낱말 경계(K6 검토)
                    : FindIgnoringSpaces(n, map, name, out first, out last);  // 한글 등 — 공백 무시(①)
                if (!found) continue;
                return new WakeNameMatch(true, Strip(utterance, first, last), name);
            }
            return new WakeNameMatch(false, "", "");
        }

        /// <summary>공백 뺀 사본 n에서 이름(공백 뺀)을 찾아 처음·마지막 자리를 원문 구간 [start, end)로 돌려준다(한글 등, ①).</summary>
        static bool FindIgnoringSpaces(string n, List<int> map, string name,
                                       out (int start, int end) first, out (int start, int end) last)
        {
            string key = Normalize(name);
            int f = n.IndexOf(key, StringComparison.Ordinal);
            if (f < 0) { first = last = (-1, -1); return false; }
            int l = n.LastIndexOf(key, StringComparison.Ordinal);
            first = (map[f], map[f + key.Length - 1] + 1);
            last = (map[l], map[l + key.Length - 1] + 1);
            return true;
        }

        /// <summary>
        /// 라틴 문자 이름을 원문에서 낱말 단위로 찾는다(대소문자 무시). 이름의 낱말 사이 공백은 있어도 없어도 되지만 낱말 안의 공백은
        /// 무시하지 않고, 맞은 구간의 앞뒤가 라틴 글자가 아니어야 한다("is a map"의 s a m, "Samantha"의 Sam은 아니다). 처음·마지막 자리를 돌려준다.
        /// </summary>
        static bool FindLatinWords(string text, string name,
                                   out (int start, int end) first, out (int start, int end) last)
        {
            var words = name.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            first = last = (-1, -1);
            for (int i = 0; i < text.Length; i++)
            {
                if (i > 0 && IsLatinLetter(text[i - 1])) continue;                            // 앞이 라틴 글자 — 낱말 중간
                int end = MatchWordsAt(text, i, words);
                if (end < 0 || (end < text.Length && IsLatinLetter(text[end]))) continue;   // 뒤가 라틴 글자 — 더 긴 낱말의 앞부분
                if (first.start < 0) first = (i, end);
                last = (i, end);
            }
            return first.start >= 0;
        }

        /// <summary>pos부터 이름 낱말들을 차례로 맞춘다(대소문자 무시, 낱말 사이 공백 0개 이상) — 맞으면 끝 위치(배타), 아니면 -1.</summary>
        static int MatchWordsAt(string text, int pos, string[] words)
        {
            int p = pos;
            for (int w = 0; w < words.Length; w++)
            {
                if (w > 0) while (p < text.Length && char.IsWhiteSpace(text[p])) p++;
                string word = words[w];
                if (p + word.Length > text.Length
                    || string.Compare(text, p, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) != 0) return -1;
                p += word.Length;
            }
            return p;
        }

        /// <summary>라틴 문자 이름인가 — 글자가 하나 이상이고 글자가 모두 라틴 문자다(한글·가나·한자가 섞이면 아니다).</summary>
        static bool IsLatinName(string name)
        {
            bool any = false;
            foreach (char c in name)
            {
                if (!char.IsLetter(c)) continue;
                if (!IsLatinLetter(c)) return false;
                any = true;
            }
            return any;
        }

        /// <summary>라틴 글자 — 기본 라틴, 라틴-1 보충, 라틴 확장 A/B, 라틴 확장 추가(악센트 붙은 글자 포함).</summary>
        static bool IsLatinLetter(char c)
            => char.IsLetter(c) && (c < 0x0250 || (c >= 0x1E00 && c <= 0x1EFF));

        /// <summary>비교 후보 — 이름 전체(공백 무시) 다음에 2자 이상 낱말을 긴 순서로. 같은 표기는 한 번만.</summary>
        static IEnumerable<string> Candidates(string callName)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string full = callName.Trim();
            if (Normalize(full).Length > 0 && seen.Add(Normalize(full))) yield return full;
            var words = new List<string>(callName.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            words.Sort((a, b) => b.Length.CompareTo(a.Length));
            foreach (var w in words)
                if (w.Length >= MinWordLength && seen.Add(Normalize(w))) yield return w;
        }

        /// <summary>공백을 빼고 소문자로.</summary>
        static string Normalize(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) if (!char.IsWhiteSpace(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        /// <summary>
        /// 부르는 말이면 이름을 뗀다 — 문장 앞(앞에 문장부호·공백뿐)에서 이름(+호격 조사) 뒤가 경계면 앞부분을 떼고,
        /// 아니면 문장 끝(뒤에 호격 조사·문장부호·공백뿐)에서 이름을 떼고 문장 끝 부호(?, ! 등)는 남긴다. 둘 다 아니면 원문.
        /// first/last = 이름이 처음·마지막으로 나온 원문 구간 [start, end).
        /// </summary>
        static string Strip(string text, (int start, int end) first, (int start, int end) last)
        {
            // ── 문장 앞에서 부름: "히요리야, 오늘 날씨 어때" → "오늘 날씨 어때"
            if (OnlyFiller(text, 0, first.start))
            {
                int after = SkipVocative(text, first.end);
                if (after >= 0) return TrimLead(text.Substring(after));
            }

            // ── 문장 끝에서 부름: "오늘 날씨 어때, 히요리야?" → "오늘 날씨 어때?"
            int lStart = last.start;
            int tail = SkipVocative(text, last.end);
            if (tail >= 0 && OnlyFiller(text, tail, text.Length))
            {
                string head = text.Substring(0, lStart).TrimEnd();
                head = head.TrimEnd(',', '，', '、', ';').TrimEnd();
                var punct = new StringBuilder();
                for (int i = tail; i < text.Length; i++)
                    if (!char.IsWhiteSpace(text[i]) && text[i] != ',' && text[i] != '，' && text[i] != '、') punct.Append(text[i]);
                return head.Length == 0 ? "" : head + punct;
            }

            // ── 문장 속 이름 — 부르는 말이 아니라 대화 내용이다. 그대로 보낸다.
            return text.Trim();
        }

        /// <summary>
        /// 이름 끝(pos)부터 부르는 말끝을 건너뛴다 — 바로 경계(끝·공백·문장부호)면 pos, 호격 조사 뒤가 경계면 조사 다음 위치,
        /// 둘 다 아니면(이름 뒤에 다른 말이 붙음: "히요리는", "히요리아니야") -1.
        /// </summary>
        static int SkipVocative(string text, int pos)
        {
            if (IsBoundary(text, pos)) return pos;
            foreach (var v in VocativeSuffixes)
                if (string.CompareOrdinal(text, pos, v, 0, v.Length) == 0 && IsBoundary(text, pos + v.Length))
                    return pos + v.Length;
            return -1;
        }

        /// <summary>경계 — 문자열 끝, 공백, 문장부호·기호.</summary>
        static bool IsBoundary(string text, int pos)
            => pos >= text.Length || IsFiller(text[pos]);

        /// <summary>[from, to) 구간이 공백·문장부호·기호뿐인가.</summary>
        static bool OnlyFiller(string text, int from, int to)
        {
            for (int i = from; i < to; i++)
                if (!IsFiller(text[i])) return false;
            return true;
        }

        /// <summary>공백·문장부호·기호(쉼표·물음표·물결 등).</summary>
        static bool IsFiller(char c) => char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c);

        /// <summary>앞의 공백·쉼표·문장부호를 걷어낸다("히요리야, 오늘…"에서 떼고 남은 ", 오늘…").</summary>
        static string TrimLead(string s)
        {
            int i = 0;
            while (i < s.Length && IsFiller(s[i])) i++;
            return s.Substring(i).TrimEnd();
        }
    }
}
