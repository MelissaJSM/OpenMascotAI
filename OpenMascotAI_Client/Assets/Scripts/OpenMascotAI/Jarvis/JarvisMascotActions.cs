// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisMascotActions.cs
// `mascot` 도구 action 이름 표 — 위험 그룹 판정(Tools/SelfTools)과 확인 문구(JarvisDispatcher.BuildConfirmMessage)가 공유한다.
// EN: Single source of truth for `mascot` tool actions: risk group per action and on/off value parsing,
//     shared by SelfTools (risk) and JarvisDispatcher (confirm wording). Mirrors the server's _mascot_risk.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>
    /// `mascot` 도구 action 해석 — 위험 그룹 판정(도구)과 확인 문구(디스패처)가 같은 표를 본다.
    /// 두 곳이 갈라지면 "무엇에 동의하는지"와 "무엇을 확인받는지"가 어긋나므로 한곳에 모은다.
    /// 서버 jarvis_tools._mascot_risk와 1:1.
    /// </summary>
    public static class JarvisMascotActions
    {
        /// <summary>확인이 필요한 action 이름(서버 카탈로그와 동일 문자열). quit/restart는 JarvisShutdownSchedule.Parse가 맡는다.</summary>
        public const string SetCharacter = "set_character", ToggleThink = "toggle_think",
                            ToggleObserve = "toggle_observe";

        /// <summary>action의 위험 그룹(null=안전).
        /// quit/restart는 되돌릴 수 없어 app_exit(마스터와 독립), 캐릭터 교체·생각 모드·관찰 모드는 되돌릴 수 있어
        /// mascot_mode(마스터를 따름) — 그래도 말투·목소리·응답 속도·먼저 말 걸기가 통째로 바뀌므로 한 번은 묻는다.
        /// toggle_observe는 "DesktopObserver만 켜고 끄니 음성으로 되돌릴 수 있다"며 무확인이었으나,
        /// 실사용 로그에서 의도치 않은 모드 전환 확인(2026-09-01) — 사용자가 자기 행동을 서술한 문장을
        /// 모델이 명령으로 읽고 관찰 모드를 조용히 켰다. 판단을 뒤집어 mascot_mode로 옮겼다.</summary>
        public static string RiskGroup(string action)
        {
            if (JarvisShutdownSchedule.Parse(action) != JarvisShutdownKind.None) return JarvisRiskGroups.AppExit;
            var a = Normalize(action);
            if (a == SetCharacter || a == ToggleThink || a == ToggleObserve) return JarvisRiskGroups.MascotMode;
            return null;
        }

        /// <summary>
        /// 호스트(IJarvisHost.MascotCommand)가 그 동작을 하지 않고 까닭만 알릴 때 결과 글 앞에 붙이는 표지 — 예: '고급 설정 보기'가 꺼져 숨은 개발자 도구 탭(대신 켜지 않는다).
        /// 도구(Tools/SelfTools.OutcomeOf)가 떼어 내고 실패(not_done)로 보고한다 — 성공으로 적히면 모델과 실행 기록이 '열었다'로 읽는다(캐릭터 앱 C7 — C2 검토 후속).
        /// 서버는 모르는 오류 코드면 결과 글(까닭)의 첫 마디를 실패 사유로 쓴다(Core/jarvis/say.failure_reason) — 서버는 고치지 않는다.
        /// </summary>
        public const string NotDonePrefix = "[not_done] ";

        /// <summary>그 동작을 하지 않았다는 결과 글 — 까닭(모델이 읽는다) 앞에 NotDonePrefix를 붙인다.</summary>
        public static string NotDone(string why) => NotDonePrefix + (why ?? "");

        /// <summary>결과 글이 NotDone이면 표지를 뗀 까닭과 true, 아니면 false(null 포함).</summary>
        public static bool TryNotDone(string result, out string why)
        {
            why = null;
            if (result == null || !result.StartsWith(NotDonePrefix, System.StringComparison.Ordinal)) return false;
            why = result.Substring(NotDonePrefix.Length);
            return true;
        }

        /// <summary>action 비교용 정규화(null 방어·트림·소문자).</summary>
        public static string Normalize(string action) => (action ?? "").Trim().ToLowerInvariant();

        /// <summary>토글 인자(value) 읽기 — 비었거나 모르는 값이면 false(호출부는 "무엇을 할지 모른다"로 처리한다).
        /// 빈 값은 "현재 상태의 반대"라 확인 문구에서 켠다/끈다를 단정할 수 없다(호스트의 WantOn과 같은 어휘).</summary>
        public static bool TryParseOnOff(string value, out bool on)
        {
            var v = Normalize(value);
            on = false;
            if (v.Length == 0) return false;
            if (v == "on" || v == "true" || v == "1" || v == "yes" || v.StartsWith("켜")) { on = true; return true; }   // loc-ignore
            if (v == "off" || v == "false" || v == "0" || v == "no" || v.StartsWith("끄") || v.StartsWith("꺼")) return true;   // loc-ignore
            return false;
        }
    }
}
