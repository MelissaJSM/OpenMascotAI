// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/UpdateFlowModel.cs
// 업데이트 흐름의 순수 판정·문구·적용 모드 명령줄 규약 — 물어볼지(ShouldAsk)·자동 진행(ShouldAutoProceed)·프롬프트 문구·
// --apply-update 인자 조립/해석. IntroFlowController·UpdateChecker·UpdateApplyBootstrap이 쓴다. 네트워크·파일 없음. 문구는 해요체(스펙 2026-10-16
// character-app-ui §5-2 업데이트 창, 캐릭터 앱 C4d) — 버전 숫자 뒤에는 조사를 붙이지 않는다('{0} 버전을'처럼 낱말을 하나 둔다).
// EN: Pure update-flow rules: whether to prompt or auto-proceed, prompt/status copy, and building/parsing the
//     --apply-update command line. Used by the intro flow, UpdateChecker and UpdateApplyBootstrap; no I/O.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Globalization;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Intro
{
    /// <summary>내려받은 업데이트 zip을 무엇으로 검증하는가(D36) — sha256 사이드카 &gt; 자산 digest &gt; 크기만 &gt; 검증 불가.</summary>
    public enum UpdateVerification
    {
        /// <summary>릴리스의 *-win64.zip.sha256 사이드카.</summary>
        Sidecar,
        /// <summary>GitHub 릴리스 API 자산 digest("sha256:…").</summary>
        Digest,
        /// <summary>해시는 없고 자산 크기만 안다 — 잘린 다운로드만 잡는다.</summary>
        SizeOnly,
        /// <summary>아무것도 없다 — 사용자에게 진행 여부를 묻는다.</summary>
        None,
    }

    /// <summary>업데이트 확인 단계의 순수 판정·문구·적용 모드 인자 규약. 네트워크·파일은 UpdateChecker/UpdateApplier.</summary>
    public static class UpdateFlowModel
    {
        /// <summary>검증 불가 업데이트를 설치할지 묻는 문구(D36).</summary>
        public static string UnverifiedPromptText => Loc.T("이 업데이트 파일이 온전한지 확인할 방법이 없어요. 그래도 설치할까요?");
        /// <summary>검증 불가 질문의 왼쪽 버튼 라벨.</summary>
        public static string InstallAnywayLabel => Loc.T("그래도 설치");
        /// <summary>릴리스 페이지를 여는 링크·버튼 라벨(인트로 질문 화면 — 설정창 업데이트 탭의 같은 버튼은 씬 글자, A8 #14). 관리 패널과 같은 이름(옛 '변경 내용 보기').</summary>
        public static string NotesLabel => Loc.T("바뀐 점 보기 ↗");

        /// <summary>검증 방법 — 사이드카 주소가 있으면 Sidecar, 자산 digest가 있으면 Digest, 크기만 있으면 SizeOnly, 없으면 None(info가 null이어도).</summary>
        public static UpdateVerification VerificationFor(ReleaseInfo info)
        {
            if (info == null) return UpdateVerification.None;
            if (!string.IsNullOrEmpty(info.Sha256Url)) return UpdateVerification.Sidecar;
            if (!string.IsNullOrEmpty(info.ZipSha256)) return UpdateVerification.Digest;
            return info.ZipSize > 0 ? UpdateVerification.SizeOnly : UpdateVerification.None;
        }

        /// <summary>받은 파일 크기가 자산 크기와 같은가 — 자산 크기를 모르면(0 이하) 검사하지 않고 true.</summary>
        public static bool SizeMatches(long expectedSize, long actualSize) => expectedSize <= 0 || expectedSize == actualSize;

        /// <summary>"변경 내용 보기"로 열어도 되는 주소인가 — https만(릴리스 피드에서 온 값이라도 다른 스킴은 열지 않는다).</summary>
        public static bool IsOpenableNotesUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            var u = url.Trim();
            return u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(u, UriKind.Absolute, out _);
        }

        /// <summary>프롬프트 왼쪽 버튼 라벨.</summary>
        public static string UpdateNowLabel => Loc.T("지금 업데이트");
        /// <summary>질문 화면 오른쪽 버튼 라벨 — 업데이트 질문과 검증 불가 질문이 함께 쓴다. 업데이트 질문에서 누르면 그 태그를 skippedVersion으로
        /// 기억하고, 검증 불가 질문에서 누르면 설치만 하지 않는다(건너뛴 버전으로 기록하지 않는다 — 검증할 수 없었을 뿐 사용자가 버전을 거절한 것이 아니다).</summary>
        public static string LaterLabel => Loc.T("나중에");
        /// <summary>다운로드 중 진행 바 왼쪽 라벨.</summary>
        public static string DownloadLabel => Loc.T("업데이트 받는 중");
        /// <summary>sha256 검증 단계 상태 문구.</summary>
        public static string VerifyingStatus => Loc.T("받은 파일을 확인하는 중이에요…");
        /// <summary>압축 해제 단계 상태 문구.</summary>
        public static string ExtractingStatus => Loc.T("업데이트 파일을 준비하는 중이에요…");
        /// <summary>적용기 기동 뒤 종료 직전 상태 문구.</summary>
        public static string RestartingStatus => Loc.T("업데이트하려고 다시 시작할게요…");
        /// <summary>적용 모드 명령줄 플래그 — 뒤에 appDir·pid가 따른다.</summary>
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

        /// <summary>새 버전 프롬프트 문구 — 최신 태그와 현재 버전을 Display 형식으로.</summary>
        // 버전 숫자에 따라 "을/를" 조사가 갈리는 것을 피하기 위해 조사 없는 문구로 고정.
        public static string PromptText(string currentVersion, string latestTag) =>
            Loc.F("새 버전이 있어요: {0} (지금 {1})", Display(latestTag), Display(currentVersion));

        /// <summary>다운로드 중 상태 문구 — 어느 버전을 받는지(조사는 '버전' 뒤에 — 버전 숫자에 따라 갈리지 않게).</summary>
        public static string DownloadingStatus(string latestTag) => Loc.F("{0} 버전을 받는 중이에요…", Display(latestTag));

        /// <summary>표시용 — 파싱되면 항상 "v1.2.6" 꼴, 아니면 원문.</summary>
        public static string Display(string versionOrTag) =>
            SemVer.TryParse(versionOrTag, out var v) ? "v" + v : versionOrTag ?? "";

        /// <summary>적용 모드 기동 인자. -batchmode -nographics = 창·렌더 없이(스탠드얼론 플레이어 명령줄 옵션).
        /// appDir이 '\'로 끝나면 끝의 백슬래시를 전부 두 배로 써서 넘긴다 — Windows의 CommandLineToArgvW는 닫는 따옴표 앞의 '\'를
        /// "\""로 보아 이스케이프된 따옴표로 해석하므로, "D:\"처럼 그대로 넘기면 인자 파싱이 깨진다("\\"는 런타임이 다시 '\' 하나로 되돌린다).
        /// 끝 백슬래시가 둘 이상이면 하나만 더 붙여서는 부족하다(홀수 개가 남아 다시 깨짐) — 개수만큼 더 붙인다.</summary>
        public static string BuildApplyArguments(string appDir, int pid)
        {
            var quoted = appDir;
            if (appDir != null)
            {
                int n = 0;
                while (n < appDir.Length && appDir[appDir.Length - 1 - n] == '\\') n++;
                quoted = appDir + new string('\\', n);
            }
            return $"-batchmode -nographics {ApplyFlag} \"{quoted}\" {pid.ToString(CultureInfo.InvariantCulture)}";
        }

        /// <summary>"--apply-update"가 인자에 있기만 하면 절대 일반 부팅으로 흘러가면 안 된다 —
        /// 인자가 깨져 TryParseApplyArgs가 false를 반환해도 호출부(UpdateApplyBootstrap)가 이걸로 구분해서
        /// 로그를 남기고 Exit(1)하도록 한다.</summary>
        public static bool HasApplyFlag(string[] args) => args != null && Array.IndexOf(args, ApplyFlag) >= 0;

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
                if (string.IsNullOrEmpty(appDir) || appDir.StartsWith("-")) return false;
                return int.TryParse(args[i + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out pid);
            }
            return false;
        }

        /// <summary>설정창 [지금 업데이트]가 남긴 pendingTag — 재시작 뒤 인트로가 묻지 않고 바로 내려받을지.
        /// 최신이 그 사이 더 올라갔거나 현재와 같으면 false(일반 흐름으로).</summary>
        public static bool ShouldAutoProceed(string pendingTag, string latestTag, string currentVersion)
        {
            if (!SemVer.TryParse(pendingTag, out var pending) || !SemVer.TryParse(latestTag, out var latest) ||
                !SemVer.TryParse(currentVersion, out var current)) return false;
            return latest.Equals(pending) && latest > current;
        }
    }
}
