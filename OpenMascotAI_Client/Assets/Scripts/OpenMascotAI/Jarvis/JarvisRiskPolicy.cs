using System;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>최종 확인 여부(클라 설정이 최종, 스펙 §5) + "응/아니" 텍스트 판정.</summary>
    public static class JarvisRiskPolicy
    {
        /// <param name="serverRisk">"safe"|"confirm"|null</param>
        /// <param name="localGroup">도구의 RiskGroup(args) — null이면 안전</param>
        public static bool ShouldConfirm(string serverRisk, string localGroup, JarvisSettings s)
        {
            if (s == null) return true;
            if (!string.IsNullOrEmpty(localGroup)) return s.ShouldConfirm(localGroup);
            if (serverRisk == "confirm") return s.confirmMaster;
            return false;
        }

        static readonly string[] Yes = { "응", "네", "예", "어", "해", "해줘", "해 줘", "해주세요", "그래", "좋아", "ㅇㅇ", "yes", "ok", "okay", "오케이", "진행", "ㄱㄱ", "고", "승인", "확인" };
        static readonly string[] No = { "아니", "아뇨", "아니요", "아니오", "하지마", "하지 마", "취소", "no", "nope", "ㄴㄴ", "안돼", "안 돼", "됐어", "그만", "거부", "멈춰", "중단" };

        public static bool IsNegative(string text)
        {
            var t = Norm(text);
            if (t.Length == 0 || t.Length > 20) return false;
            return MatchesList(No, t);
        }

        public static bool IsAffirmative(string text)
        {
            var t = Norm(text);
            if (t.Length == 0 || t.Length > 20) return false;
            if (IsNegative(text)) return false;
            return MatchesList(Yes, t);
        }

        /// <summary>
        /// 단어 경계 인식 매칭. 한 글자 항목("어" 등)은 토큰 완전 일치만 허용해 "어때" 같은 단어에
        /// 오탐하지 않는다. 두 글자 이상 붙어있는 항목("진행" 등)은 토큰 접두 일치까지 허용한다
        /// ("진행해" 매칭). 공백이 든 항목("하지 마" 등)은 정규화한 전체 문자열에 부분 문자열로 있는지 본다.
        /// </summary>
        static bool MatchesList(string[] list, string norm)
        {
            var tokens = norm.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var entry in list)
            {
                var en = Norm(entry);
                if (en.Length == 0) continue;
                if (en.IndexOf(' ') >= 0)
                {
                    if (norm.Contains(en)) return true;
                    continue;
                }
                foreach (var token in tokens)
                {
                    if (token == en) return true;
                    if (en.Length >= 2 && token.StartsWith(en, StringComparison.Ordinal)) return true;
                }
            }
            return false;
        }

        static string Norm(string s) => (s ?? "").Trim().ToLowerInvariant().Replace(",", " ").Replace(".", "").Replace("!", "").Replace("~", "");
    }
}
