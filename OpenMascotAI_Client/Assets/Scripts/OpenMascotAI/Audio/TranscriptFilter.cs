using System.Collections.Generic;

namespace OpenMascotAI.Audio
{
    /// <summary>
    /// 전사 결과의 환각/노이즈 필터 (최후 방어선).
    /// 유효한 텍스트면 트리밍해서 반환하고, 환각으로 판단되면 null을 반환한다.
    /// </summary>
    public static class TranscriptFilter
    {
        public static string Clean(string raw)
        {
            if (raw == null) return null;
            string trim = raw.Trim();
            if (trim.Length == 0) return null;

            // [..] (..) 형태의 태그성 출력 ([음악], (박수), [BLANK_AUDIO] 등)
            if ((trim.StartsWith("[") && trim.EndsWith("]")) ||
                (trim.StartsWith("(") && trim.EndsWith(")")))
                return null;

            // 글자·숫자가 하나도 없는 경우 (".....", "---" 등)
            bool hasLetterOrDigit = false;
            foreach (char c in trim)
            {
                if (char.IsLetterOrDigit(c)) { hasLetterOrDigit = true; break; }
            }
            if (!hasLetterOrDigit) return null;

            // 동일 문자 반복 환각 ("아 아 아 아 아") — 공백 제외 5자 이상에서
            // 최빈 문자가 80% 초과면 환각으로 본다. O(n)
            var freq = new Dictionary<char, int>();
            int total = 0, max = 0;
            foreach (char c in trim)
            {
                if (char.IsWhiteSpace(c)) continue;
                total++;
                freq.TryGetValue(c, out int n);
                freq[c] = ++n;
                if (n > max) max = n;
            }
            if (total >= 5 && (float)max / total > 0.8f) return null;

            return trim;
        }
    }
}
