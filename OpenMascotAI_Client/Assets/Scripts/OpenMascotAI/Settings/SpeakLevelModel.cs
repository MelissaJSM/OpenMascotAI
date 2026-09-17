// ──────────────────────────────────────────────────────────────────────────────
// Settings/SpeakLevelModel.cs
// 리얼톡 발화 적극성 값(드롭다운 인덱스)의 범위 정화와 서버 전송 문자열 변환 — 순수.
// SettingsBindingInstaller(드롭다운)·Server/ServerClient.Observe(observe 요청)·DesktopSettings(기본값·정화)가 쓴다.
// EN: Pure clamp and wire-string conversion for the RealTalk speak level (quiet/normal/active/silent).
//     Used by the settings dropdown and ServerClient.Observe.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Settings
{
    /// <summary>리얼톡 발화 적극성(스펙 2026-09-08 speak-level §4, 2026-09-08 quiet-observe §4).
    /// 저장값은 드롭다운 인덱스(0 조용히·1 보통·2 적극적·3 말 안 함(보기만)),
    /// 서버에는 문자열(quiet|normal|active|silent)로 보낸다. 범위 밖은 보통.</summary>
    public static class SpeakLevelModel
    {
        /// <summary>드롭다운 인덱스 — 조용히.</summary>
        public const int Quiet = 0;
        /// <summary>보통.</summary>
        public const int Normal = 1;
        /// <summary>적극적.</summary>
        public const int Active = 2;
        /// <summary>말 안 함(보기만).</summary>
        public const int Silent = 3;
        /// <summary>기본값(보통).</summary>
        public const int Default = Normal;

        /// <summary>범위 밖은 Default.</summary>
        public static int Clamp(int v) => v < Quiet || v > Silent ? Default : v;

        /// <summary>서버 observe 요청에 실을 문자열.</summary>
        public static string ToWire(int v)
        {
            switch (Clamp(v))
            {
                case Quiet: return "quiet";
                case Active: return "active";
                case Silent: return "silent";
                default: return "normal";
            }
        }
    }
}
