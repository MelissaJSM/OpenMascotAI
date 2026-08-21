namespace OpenMascotAI.Intro
{
    /// <summary>설정창 '업데이트' 탭의 표시 상태 — 순수 판정. 네트워크·UI는 UpdateTabController.</summary>
    public readonly struct UpdateTabView
    {
        public readonly string LatestText;
        public readonly bool CanUpdate;
        public UpdateTabView(string latestText, bool canUpdate) { LatestText = latestText; CanUpdate = canUpdate; }
    }

    public static class UpdateTabModel
    {
        public const string IdleText = "—";
        public const string CheckingText = "확인 중…";

        /// <summary>조회 결과 → '최신 버전' 라벨 문구와 [지금 업데이트] 활성 여부.</summary>
        public static UpdateTabView Evaluate(string currentVersion, string latestTag, string error)
        {
            if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(latestTag))
                return new UpdateTabView("확인 실패 — " + Short(error ?? "응답 없음"), false);
            if (!SemVer.TryParse(latestTag, out var latest))
                return new UpdateTabView($"알 수 없는 버전 형식: {latestTag}", false);
            if (!SemVer.TryParse(currentVersion, out var current) || !(latest > current))
                return new UpdateTabView("최신 버전입니다", false);
            return new UpdateTabView($"{UpdateFlowModel.Display(latestTag)} 사용 가능", true);
        }

        static string Short(string s) => s.Length <= 40 ? s : s.Substring(0, 40) + "…";
    }
}
