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

        // 긍정 목록은 "토큰 완전 일치"만 본다(접두 일치 없음) — 접두 매칭은 "진행상황 알려줘"·"그래프 보여줘"
        // 같은 평범한 문장을 '예'로 삼켜 버린다. 그래서 실제로 쓰는 어미들("해줘"·"진행해" 등)을 목록에 직접 넣는다.
        static readonly string[] Yes =
        {
            "응", "네", "예", "어", "해", "해줘", "해 줘", "해주세요", "해 주세요", "그래", "좋아", "좋아요",   // loc-ignore
            "ㅇㅇ", "ㅇㅋ", "넵", "넹", "웅", "yes", "ok", "okay", "오케이",   // loc-ignore
            "진행", "진행해", "진행해줘", "ㄱㄱ", "고", "승인", "확인"   // loc-ignore
        };
        static readonly string[] No = { "아니", "아뇨", "아니요", "아니오", "하지마", "하지 마", "취소", "no", "nope", "ㄴㄴ", "안돼", "안 돼", "됐어", "그만", "거부", "멈춰", "중단" };   // loc-ignore

        /// <summary>긍정으로 인정하는 최대 토큰 수 — 긴 문장 속에 "ok"가 섞였다고 확인을 통과시키지 않는다.</summary>
        const int MaxAffirmativeTokens = 3;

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
            return MatchesAffirmative(t);
        }

        /// <summary>
        /// 부정 전용 매칭 — 단어 경계 인식 + 접두 일치까지 허용한다(오탐해도 "아니오"로 기울어 안전, fail toward no).
        /// 한 글자 항목은 토큰 완전 일치만 허용해 "어때" 같은 단어에 오탐하지 않는다.
        /// 공백이 든 항목("하지 마" 등)은 정규화한 전체 문자열에 부분 문자열로 있는지 본다.
        /// </summary>
        static bool MatchesList(string[] list, string norm)
        {
            var tokens = Tokens(norm);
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

        /// <summary>
        /// 긍정 전용 매칭(엄격) — 토큰 수가 3개 이하이고, 목록의 항목이 토큰 **완전 일치**(여러 단어 항목은
        /// 연속 토큰열 일치)로 들어 있을 때만 참. 접두 일치를 쓰지 않으므로 "진행상황 알려줘"·"확인해 주세요"·
        /// "그래프 보여줘"는 긍정이 아니다. 여러 단어 항목도 부분 문자열이 아니라 토큰열로 본다
        /// ("해 주세요"가 "확인해 주세요" 안에 부분 문자열로 걸리는 것을 막는다).
        /// </summary>
        static bool MatchesAffirmative(string norm)
        {
            var tokens = Tokens(norm);
            if (tokens.Length == 0 || tokens.Length > MaxAffirmativeTokens) return false;
            foreach (var entry in Yes)
            {
                var et = Tokens(Norm(entry));
                if (et.Length == 0 || et.Length > tokens.Length) continue;
                for (int i = 0; i + et.Length <= tokens.Length; i++)
                {
                    bool all = true;
                    for (int j = 0; j < et.Length; j++)
                        if (!string.Equals(tokens[i + j], et[j], StringComparison.Ordinal)) { all = false; break; }
                    if (all) return true;
                }
            }
            return false;
        }

        static string[] Tokens(string norm) => norm.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        static string Norm(string s) => (s ?? "").Trim().ToLowerInvariant().Replace(",", " ").Replace(".", "").Replace("!", "").Replace("~", "");
    }
}
