// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/VersionCompat.cs
// 클라이언트↔서버 버전 호환 판정(순수) — ServerClient가 /health 응답의 서버 버전과 Application.version을 Judge에 넣고,
// 설정창 서버 상태 줄에 StatusSuffix를 덧붙이고, 불일치를 처음 알게 된 접속에서 MismatchNotice를 말풍선으로 한 번 띄운다.
// major.minor가 다를 때만 경고하며, 안내는 낮은 쪽(서버/클라)을 올리라고 한다(A8 #14).
// EN: Pure client/server version compatibility check: ServerClient feeds the health-reported server version to Judge,
//     appends StatusSuffix to the settings window's server status line and shows MismatchNotice once. Only a
//     major.minor difference warns, and the copy names whichever side is older.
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

        /// <summary>서버 버전이 클라보다 낮은가 — 둘 다 파싱될 때만 비교한다(모르면 false).</summary>
        public static bool ServerIsOlder(string clientVersion, string serverVersion)
            => SemVer.TryParse(serverVersion, out var s) && SemVer.TryParse(clientVersion, out var c) && c > s;

        /// <summary>
        /// 버전 불일치(major.minor)를 처음 알게 된 접속에서 한 번 띄우는 말풍선 문구(A8 #14) — 낮은 쪽을 올리라고 안내한다. 불일치가 아니면 "".
        /// 사람 이름은 넣지 않는다.
        /// </summary>
        public static string MismatchNotice(string clientVersion, string serverVersion)
        {
            if (Judge(clientVersion, serverVersion) != VersionCompatLevel.Mismatch) return "";
            string server = UpdateFlowModel.Display(serverVersion), client = UpdateFlowModel.Display(clientVersion);
            return ServerIsOlder(clientVersion, serverVersion)
                ? Loc.F("서버({0})가 이 앱({1})보다 오래된 버전이에요. 서버 PC에서 서버를 업데이트해 주세요.", server, client)
                : Loc.F("이 앱({0})이 서버({1})보다 오래된 버전이에요. 설정의 업데이트 탭에서 앱을 업데이트해 주세요.", client, server);
        }

        /// <summary>설정창 서버 연결 탭 상태 줄("연결됨")에 덧붙일 꼬리 — 경고가 필요할 때만 비어 있지 않다(스펙 2026-10-16 character-app-ui §3-5 — 해요체, '클라' 대신 '캐릭터 앱').</summary>
        public static string StatusSuffix(VersionCompatLevel level, string clientVersion, string serverVersion) => level switch
        {
            // 낮은 쪽을 올리라고 한다 — 클라가 낮은데도 서버를 올리라고 하던 문구(A8 #14).
            VersionCompatLevel.Mismatch => " · " + (ServerIsOlder(clientVersion, serverVersion)
                ? Loc.F("버전이 달라요(서버 {0} · 캐릭터 앱 {1}) — 서버 PC에서 서버를 업데이트해 주세요", UpdateFlowModel.Display(serverVersion), UpdateFlowModel.Display(clientVersion))
                : Loc.F("버전이 달라요(서버 {0} · 캐릭터 앱 {1}) — '업데이트' 탭에서 앱을 업데이트해 주세요", UpdateFlowModel.Display(serverVersion), UpdateFlowModel.Display(clientVersion))),
            VersionCompatLevel.Unknown  => " · " + Loc.T("서버 버전을 알 수 없어요(오래된 서버)"),
            _ => "",
        };
    }
}
