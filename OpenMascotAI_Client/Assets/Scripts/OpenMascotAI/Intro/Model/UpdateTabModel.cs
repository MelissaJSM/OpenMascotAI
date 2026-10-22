// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/UpdateTabModel.cs
// 설정창 '업데이트' 탭의 표시 판정(순수) — 조회 결과를 '최신 버전' 라벨 문구와 [지금 업데이트] 활성 여부로 바꾼다.
// UpdateTabController가 UpdateChecker.FetchLatest 결과를 Evaluate에 넘긴다. 확인 실패는 관리 패널 업데이트 탭과 같게 둘로(스펙 2026-10-16
// character-app-ui §3-8, 캐릭터 앱 C4d) — 아직 올라온 새 버전이 없음(응답 404, 또는 최신 릴리스에 이 앱의 zip이 없음 — 관리 패널 U11과 같은 규칙)과
// 그 밖(가져오지 못함 — 인터넷 연결 확인). 원문(응답 코드·오류 글·알 수 없는 태그)은 Detail로 돌려줘 '▸ 자세히'에만 둔다. 문장은 해요체이고, 버전
// 숫자에 따라 조사가 갈리지 않게 조사 없는 꼴("새 버전이 있어요: v1.2.6")로 쓴다(UpdateFlowModel.PromptText와 같은 규칙).
// EN: Pure view-state rules for the settings window's Update tab: turns a fetch result into the "latest version" label, the raw
//     detail for the Details fold and whether the Update Now button is enabled. Called by UpdateTabController.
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
        /// <summary>'▸ 자세히'에 펼칠 원문(확인 실패의 응답 코드·오류 글, 알 수 없는 태그) — 없으면 ""(그 줄째 숨는다).</summary>
        public readonly string Detail;
        /// <summary>세 값을 그대로 담는다(detail null은 "").</summary>
        public UpdateTabView(string latestText, bool canUpdate, string detail = "") { LatestText = latestText; CanUpdate = canUpdate; Detail = detail ?? ""; }
    }

    /// <summary>업데이트 탭 문구·판정 함수 모음.</summary>
    public static class UpdateTabModel
    {
        /// <summary>아직 조회하지 않았을 때의 라벨.</summary>
        public const string IdleText = "—";
        /// <summary>조회 중 라벨.</summary>
        public static string CheckingText => Loc.T("확인 중…");
        /// <summary>확인 실패 — 응답 404이거나 최신 릴리스에 이 앱의 zip이 없다(관리 패널 업데이트 탭과 같은 말).</summary>
        public static string NoReleaseText => Loc.T("아직 올라온 새 버전이 없어요");
        /// <summary>확인 실패 — 그 밖(연결·응답·버전 형식). 원문은 '▸ 자세히'.</summary>
        public static string FetchFailedText => Loc.T("새 버전 정보를 가져오지 못했어요. 인터넷 연결을 확인해 주세요.");
        /// <summary>지금 버전이 최신일 때.</summary>
        public static string UpToDateText => Loc.T("최신 버전이에요");
        /// <summary>새 버전이 있을 때 — 조사 없는 꼴(옛 "{0} 사용 가능").</summary>
        public static string NewVersionText(string latestTag) => Loc.F("새 버전이 있어요: {0}", UpdateFlowModel.Display(latestTag));
        /// <summary>업데이트 카드 맨 끝 안내(스펙 §3-8) — 서버는 서버 PC의 관리 패널 '업데이트' 탭에서 따로 맞춘다(관리 패널 화면 이름은 PanelScreens).</summary>
        public static string ServerNote => Loc.F("서버도 같은 버전으로 맞춰 주세요(서버 PC 관리 패널의 '{0}' 탭).", PanelScreens.Updates);

        /// <summary>
        /// 조회 결과 → '최신 버전' 라벨 문구·[지금 업데이트] 활성 여부·'▸ 자세히' 원문. noRelease = 확인기가 '아직 올라온 버전 없음'으로 가른 실패
        /// (응답 404 또는 최신 릴리스에 이 앱의 zip 없음 — UpdateChecker.FetchLatest의 셋째 값).
        /// </summary>
        public static UpdateTabView Evaluate(string currentVersion, string latestTag, string error, bool noRelease = false)
        {
            if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(latestTag))
                return new UpdateTabView(noRelease ? NoReleaseText : FetchFailedText, false, error ?? Loc.T("응답 없음"));
            if (!SemVer.TryParse(latestTag, out var latest))
                return new UpdateTabView(FetchFailedText, false, Loc.F("알 수 없는 버전 형식: {0}", latestTag));
            if (!SemVer.TryParse(currentVersion, out var current) || !(latest > current))
                return new UpdateTabView(UpToDateText, false);
            return new UpdateTabView(NewVersionText(latestTag), true);
        }
    }
}
