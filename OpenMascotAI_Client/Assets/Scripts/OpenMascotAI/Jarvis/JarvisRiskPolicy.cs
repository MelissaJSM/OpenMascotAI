// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisRiskPolicy.cs
// 확인 정책(순수 로직) — 서버 risk·클라 RiskGroup·설정으로 "물어볼지"를 정하고(JarvisDispatcher),
// 입력창/음성 텍스트가 "응/아니"인지 판정한다(JarvisHost.TryAnswerPendingConfirm). EditMode 테스트가 어휘를 지킨다.
// EN: Pure confirm policy: decides whether a tool call needs a confirm panel (server risk vs. local risk group
//     vs. settings) and classifies short user texts as yes/no answers. Used by the dispatcher and JarvisHost.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>최종 확인 여부(클라 설정이 최종, 스펙 §5) + "응/아니" 텍스트 판정.</summary>
    public static class JarvisRiskPolicy
    {
        /// <summary>
        /// 이 호출에 확인 패널이 필요한가. 클라 위험 그룹이 있으면 그 그룹의 설정 토글이 결정하고(서버 판정 무시),
        /// 없으면 서버가 confirm이라 했을 때 마스터 토글을 따른다. 설정이 없으면 항상 확인(fail-closed).
        /// </summary>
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
        /// <summary>부정 어휘 — 한 글자 항목은 완전 일치, 두 글자 이상은 접두 일치까지 본다(MatchesList).</summary>
        static readonly string[] No = { "아니", "아뇨", "아니요", "아니오", "하지마", "하지 마", "취소", "no", "nope", "ㄴㄴ", "안돼", "안 돼", "됐어", "그만", "거부", "멈춰", "중단" };   // loc-ignore

        // 머뭇거림·보류 낱말 — "지금 바로 해도 된다"가 아니라 "잠깐/확인해 보겠다"는 뜻이라 거부 쪽으로 센다
        // (부록 S6: "어 잠깐만"·"어 안 할래"가 긍정으로 새던 것을 막는다). 두 글자 이상은 접두 일치("잠깐"→"잠깐만"),
        // 한 글자("안")는 토큰 완전 일치만(그래서 "안녕"·"안내"에는 걸리지 않는다). MatchesList로 No와 함께 본다.
        static readonly string[] Hesitation = { "잠깐", "기다려", "말고", "이따", "나중", "안", "좀" };   // loc-ignore

        /// <summary>긍정으로 인정하는 최대 토큰 수 — 긴 문장 속에 "ok"가 섞였다고 확인을 통과시키지 않는다.</summary>
        const int MaxAffirmativeTokens = 3;

        /// <summary>
        /// 고위험 그룹(임의 명령 실행·전원·강제 종료)의 확인은 음성 답을 그대로 믿지 않는다(부록 S6):
        /// 화자 등록(내 목소리만 인식)이 돼 있을 때만 음성 "응/아니"를 받고, 아니면 버튼·입력으로만 답한다.
        /// 등록이 없으면 스피커 소리·옆 사람 목소리로도 승인될 수 있기 때문이다. 입력창 타이핑은 이 제한을 받지 않는다.
        /// </summary>
        static bool IsHighRiskGroup(string group)
            => group == JarvisRiskGroups.Powershell || group == JarvisRiskGroups.Power || group == JarvisRiskGroups.ForceKill
               || group == RemoteConsentGroup;

        /// <summary>
        /// 다른 기기 서버 동의 확인(검토 3)이 ConfirmRequest.Group에 싣는 값 — 서버 RISK_GROUPS 파리티 목록에는 없는 클라 전용 표식이다.
        /// 고위험으로 다뤄 화자 등록이 없으면 음성 "응"으로 승인하지 않는다(스피커 소리로 승인되는 것을 막는다).
        /// </summary>
        public const string RemoteConsentGroup = "remote_consent";

        /// <summary>
        /// 여러 위험 그룹 중 가장 엄한 것 — 여러 단계를 한 번에 묻는 루틴 확인(RoutineTools)이 Group에 싣는다(검토 최종 4).
        /// PowerShell > 전원 > 강제 종료 순으로 고위험을 먼저 고르고, 없으면 처음 나온 그룹, 하나도 없으면 null.
        /// </summary>
        public static string MostSevereGroup(System.Collections.Generic.IEnumerable<string> groups)
        {
            if (groups == null) return null;
            string first = null;
            bool ps = false, power = false, kill = false;
            foreach (var g in groups)
            {
                if (string.IsNullOrEmpty(g)) continue;
                if (first == null) first = g;
                if (g == JarvisRiskGroups.Powershell) ps = true;
                else if (g == JarvisRiskGroups.Power) power = true;
                else if (g == JarvisRiskGroups.ForceKill) kill = true;
            }
            if (ps) return JarvisRiskGroups.Powershell;
            if (power) return JarvisRiskGroups.Power;
            if (kill) return JarvisRiskGroups.ForceKill;
            return first;
        }

        /// <summary>
        /// 음성으로 온 확인 답을 받아들여도 되는가 — 고위험 그룹이면서 화자 등록이 없으면 거부(버튼·입력으로만).
        /// 저위험 그룹·화자 등록이 있는 경우는 음성 답을 그대로 받는다. 타이핑 답에는 쓰지 않는다(호출부가 fromVoice로 가른다).
        /// </summary>
        public static bool VoiceAnswerAllowed(string group, bool speakerEnrolled)
            => !IsHighRiskGroup(group) || speakerEnrolled;

        /// <summary>짧은 문장(정규화 후 20자 이하)이 "아니오"이거나 머뭇거림(보류)인가. 긴 문장은 답으로 보지 않는다.</summary>
        public static bool IsNegative(string text)
        {
            var t = Norm(text);
            if (t.Length == 0 || t.Length > 20) return false;
            return MatchesList(No, t) || MatchesList(Hesitation, t);
        }

        /// <summary>짧은 문장이 "네"인가. 부정이 섞여 있으면("아니 해줘") 부정이 이긴다 — 실행 쪽으로 기울지 않는다.</summary>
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
        /// 긍정 전용 매칭(엄격) — 토큰 수가 3개 이하이고, **모든 토큰**이 긍정 목록 항목으로 설명될 때만 참(부록 S6).
        /// 전에는 긍정어 하나만 섞여도 통과해 "어 잠깐만"·"확인 좀 해볼게"가 '예'로 샜다. 이제는 토큰열 전체를
        /// 긍정 항목(여러 단어 항목은 연속 토큰을 덮는다)으로 빠짐없이 덮을 수 있어야 한다 — 한 토큰이라도 긍정이
        /// 아니면 거부. 접두 일치는 쓰지 않는다("진행상황"은 "진행"이 아니다).
        /// </summary>
        static bool MatchesAffirmative(string norm)
        {
            var tokens = Tokens(norm);
            if (tokens.Length == 0 || tokens.Length > MaxAffirmativeTokens) return false;
            // covered[i] = 토큰 0..i-1을 긍정 항목들로 빈틈없이 덮을 수 있는가(토큰열 분할 커버).
            var covered = new bool[tokens.Length + 1];
            covered[0] = true;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!covered[i]) continue;
                foreach (var entry in Yes)
                {
                    var et = Tokens(Norm(entry));
                    if (et.Length == 0 || i + et.Length > tokens.Length) continue;
                    bool all = true;
                    for (int j = 0; j < et.Length; j++)
                        if (!string.Equals(tokens[i + j], et[j], StringComparison.Ordinal)) { all = false; break; }
                    if (all) covered[i + et.Length] = true;
                }
            }
            return covered[tokens.Length];
        }

        /// <summary>공백 기준 토큰 분리(빈 토큰 제거).</summary>
        static string[] Tokens(string norm) => norm.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        /// <summary>비교용 정규화 — 트림·소문자, 쉼표는 공백으로, 마침표·느낌표·물결은 제거("응!!", "네~" 도 통과).</summary>
        static string Norm(string s) => (s ?? "").Trim().ToLowerInvariant().Replace(",", " ").Replace(".", "").Replace("!", "").Replace("~", "");
    }
}
