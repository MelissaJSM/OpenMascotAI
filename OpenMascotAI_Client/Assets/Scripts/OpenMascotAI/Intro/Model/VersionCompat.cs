// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/VersionCompat.cs
// 클라이언트↔서버 버전 호환 판정(순수) — ServerClient가 /health 응답의 서버 버전과 Application.version을 Judge에 넣고,
// 설정창 서버 상태 줄에 StatusSuffix를 덧붙인다. major.minor가 다를 때만 경고.
// EN: Pure client/server version compatibility check: ServerClient feeds the health-reported server version to Judge and
//     appends StatusSuffix to the settings window's server status line. Only a major.minor difference warns.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Intro
{
    /// <summary>클라이언트↔서버 버전 호환 수준. Unknown = 서버가 버전을 안 주거나 파싱 불가(구버전 서버).</summary>
    public enum VersionCompatLevel { Unknown, Match, PatchDiff, Mismatch }

    /// <summary>클라이언트↔서버 버전 호환 판정(스펙 서버 업데이트 §4) — major.minor 불일치만 경고, patch 차이는 호환.</summary>
    public static class VersionCompat
    {
        /// <summary>두 버전 문자열을 비교한다 — 어느 쪽이든 파싱 불가면 Unknown, major/minor 다르면 Mismatch, patch만 다르면 PatchDiff, 같으면 Match.</summary>
        public static VersionCompatLevel Judge(string clientVersion, string serverVersion)
        {
            if (!SemVer.TryParse(serverVersion, out var s) || !SemVer.TryParse(clientVersion, out var c)) return VersionCompatLevel.Unknown;
            if (s.Major != c.Major || s.Minor != c.Minor) return VersionCompatLevel.Mismatch;
            return s.Patch == c.Patch ? VersionCompatLevel.Match : VersionCompatLevel.PatchDiff;
        }

        /// <summary>설정창 서버 상태 줄("정상")에 덧붙일 꼬리 — 경고가 필요할 때만 비어 있지 않다.</summary>
        public static string StatusSuffix(VersionCompatLevel level, string clientVersion, string serverVersion) => level switch
        {
            VersionCompatLevel.Mismatch => " · " + Loc.F("서버 {0} ≠ 클라 {1} — 서버 PC에서 업데이트하세요", UpdateFlowModel.Display(serverVersion), UpdateFlowModel.Display(clientVersion)),
            VersionCompatLevel.Unknown  => " · " + Loc.T("서버 버전 확인 불가(구버전 서버)"),
            _ => "",
        };
    }
}
