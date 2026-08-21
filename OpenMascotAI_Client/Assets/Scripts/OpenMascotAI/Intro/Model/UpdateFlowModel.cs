using System.Globalization;

namespace OpenMascotAI.Intro
{
    /// <summary>업데이트 확인 단계의 순수 판정·문구·적용 모드 인자 규약. 네트워크·파일은 UpdateChecker/UpdateApplier.</summary>
    public static class UpdateFlowModel
    {
        public const string UpdateNowLabel = "지금 업데이트";
        public const string LaterLabel = "나중에";
        public const string DownloadLabel = "업데이트 내려받는 중";
        public const string VerifyingStatus = "내려받은 파일을 검증하고 있습니다…";
        public const string ExtractingStatus = "업데이트 파일을 준비하고 있습니다…";
        public const string RestartingStatus = "업데이트를 적용하기 위해 다시 시작합니다…";
        public const string ApplyFlag = "--apply-update";

        /// <summary>물어볼지: 확인 켜짐 + 최신·현재 파싱 가능 + 최신 &gt; 현재 + 건너뛴 버전과 다름.</summary>
        public static bool ShouldAsk(bool checkOnStartup, string currentVersion, string latestTag, string skippedTag)
        {
            if (!checkOnStartup) return false;
            if (!SemVer.TryParse(latestTag, out var latest) || !SemVer.TryParse(currentVersion, out var current)) return false;
            if (!(latest > current)) return false;
            if (SemVer.TryParse(skippedTag, out var skipped) && skipped.Equals(latest)) return false;
            return true;
        }

        public static string PromptText(string currentVersion, string latestTag) =>
            $"새 버전 {Display(latestTag)}을 사용할 수 있습니다 (현재 {Display(currentVersion)})";

        public static string DownloadingStatus(string latestTag) => $"{Display(latestTag)} 빌드를 내려받고 있습니다…";

        /// <summary>표시용 — 파싱되면 항상 "v1.2.6" 꼴, 아니면 원문.</summary>
        public static string Display(string versionOrTag) =>
            SemVer.TryParse(versionOrTag, out var v) ? "v" + v : versionOrTag ?? "";

        /// <summary>적용 모드 기동 인자. -batchmode -nographics = 창·렌더 없이(스탠드얼론 플레이어 명령줄 옵션).</summary>
        public static string BuildApplyArguments(string appDir, int pid) =>
            $"-batchmode -nographics {ApplyFlag} \"{appDir}\" {pid.ToString(CultureInfo.InvariantCulture)}";

        /// <summary>GetCommandLineArgs()에서 적용 모드 인자 추출(런타임이 따옴표를 벗긴 상태).</summary>
        public static bool TryParseApplyArgs(string[] args, out string appDir, out int pid)
        {
            appDir = null; pid = 0;
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != ApplyFlag) continue;
                if (i + 2 >= args.Length) return false;
                appDir = args[i + 1];
                return !string.IsNullOrEmpty(appDir) &&
                       int.TryParse(args[i + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out pid);
            }
            return false;
        }
    }
}
