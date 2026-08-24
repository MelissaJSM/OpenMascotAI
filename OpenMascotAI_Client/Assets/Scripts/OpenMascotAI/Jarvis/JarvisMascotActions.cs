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
        public const string SetCharacter = "set_character", ToggleThink = "toggle_think";

        /// <summary>action의 위험 그룹(null=안전).
        /// quit/restart는 되돌릴 수 없어 app_exit(마스터와 독립), 캐릭터 교체·생각 모드는 되돌릴 수 있어
        /// mascot_mode(마스터를 따름) — 그래도 말투·목소리·응답 속도가 통째로 바뀌므로 한 번은 묻는다.</summary>
        public static string RiskGroup(string action)
        {
            if (JarvisShutdownSchedule.Parse(action) != JarvisShutdownKind.None) return JarvisRiskGroups.AppExit;
            var a = Normalize(action);
            if (a == SetCharacter || a == ToggleThink) return JarvisRiskGroups.MascotMode;
            return null;
        }

        public static string Normalize(string action) => (action ?? "").Trim().ToLowerInvariant();

        /// <summary>토글 인자(value) 읽기 — 비었거나 모르는 값이면 false(호출부는 "무엇을 할지 모른다"로 처리한다).
        /// 빈 값은 "현재 상태의 반대"라 확인 문구에서 켠다/끈다를 단정할 수 없다(호스트의 WantOn과 같은 어휘).</summary>
        public static bool TryParseOnOff(string value, out bool on)
        {
            var v = Normalize(value);
            on = false;
            if (v.Length == 0) return false;
            if (v == "on" || v == "true" || v == "1" || v == "yes" || v.StartsWith("켜")) { on = true; return true; }
            if (v == "off" || v == "false" || v == "0" || v == "no" || v.StartsWith("끄") || v.StartsWith("꺼")) return true;
            return false;
        }
    }
}
