// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/UpdateTabModel.cs
// 설정창 '업데이트' 탭의 표시 판정(순수) — 조회 결과를 '최신 버전' 라벨 문구와 [지금 업데이트] 활성 여부로 바꾼다.
// UpdateTabController가 UpdateChecker.FetchLatest 결과를 Evaluate에 넘긴다.
// EN: Pure view-state rules for the settings window's Update tab: turns a fetch result into the "latest version" label
//     and whether the Update Now button is enabled. Called by UpdateTabController.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Intro
{
    /// <summary>설정창 '업데이트' 탭의 표시 상태 — 순수 판정. 네트워크·UI는 UpdateTabController.</summary>
    public readonly struct UpdateTabView
    {
        /// <summary>'최신 버전' 라벨에 넣을 문구.</summary>
        public readonly string LatestText;
        /// <summary>[지금 업데이트] 버튼을 켤지 — 최신이 현재보다 새 버전일 때만.</summary>
        public readonly bool CanUpdate;
        /// <summary>두 값을 그대로 담는다.</summary>
        public UpdateTabView(string latestText, bool canUpdate) { LatestText = latestText; CanUpdate = canUpdate; }
    }

    /// <summary>업데이트 탭 문구·판정 함수 모음.</summary>
    public static class UpdateTabModel
    {
        /// <summary>아직 조회하지 않았을 때의 라벨.</summary>
        public const string IdleText = "—";
        /// <summary>조회 중 라벨.</summary>
        public static string CheckingText => Loc.T("확인 중…");

        /// <summary>조회 결과 → '최신 버전' 라벨 문구와 [지금 업데이트] 활성 여부.</summary>
        public static UpdateTabView Evaluate(string currentVersion, string latestTag, string error)
        {
            if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(latestTag))
                return new UpdateTabView(Loc.F("확인 실패 — {0}", Short(error ?? Loc.T("응답 없음"))), false);
            if (!SemVer.TryParse(latestTag, out var latest))
                return new UpdateTabView(Loc.F("알 수 없는 버전 형식: {0}", latestTag), false);
            if (!SemVer.TryParse(currentVersion, out var current) || !(latest > current))
                return new UpdateTabView(Loc.T("최신 버전입니다"), false);
            return new UpdateTabView(Loc.F("{0} 사용 가능", UpdateFlowModel.Display(latestTag)), true);
        }

        /// <summary>오류 사유를 라벨에 맞게 40자에서 "…"로 자른다.</summary>
        static string Short(string s) => s.Length <= 40 ? s : s.Substring(0, 40) + "…";
    }
}
