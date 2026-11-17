// ──────────────────────────────────────────────────────────────────────────────
// Intro/UpdateChecker.cs
// 앱 자체 업데이트의 I/O 서비스(정적) — GitHub latest 릴리스 조회(FetchLatest), zip 다운로드·검증(sha256 사이드카 → 자산 digest → 크기)·
// stage 압축 해제(DownloadAndStage), 적용기 기동(LaunchApplier), 다음 부팅의 _update/ 잔재 정리(CleanupLeftovers).
// 실패에는 사유(쓰기 권한·디스크 공간·네트워크·멈춤·무결성)를 붙여 인트로가 사유별 문구를 띄운다(D36·A8 #17).
// IntroFlowController.RunUpdateCheck와 설정창 UpdateTabController가 부른다. 판정·문구는 UpdateFlowModel, 경로는 UpdatePlan.
// EN: Static I/O service for self-update: fetch the latest GitHub release, download + verify + extract the zip into
//     _update/stage, launch the applier process, and clean leftovers on the next boot. Rules live in UpdateFlowModel/UpdatePlan.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using OpenMascotAI.Localization;
using OpenMascotAI.Server;
using OpenMascotAI.Windows;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Native;
using OpenMascotAI.Server.Downloads;

using OpenMascotAI.Windows.Process;
namespace OpenMascotAI.Intro
{
    /// <summary>업데이트 확인·다운로드·스테이징·적용기 기동·잔재 정리 — 인트로 코루틴이 쓰는 정적 서비스(FileDownloadService와 같은 꼴).
    /// 판정·문구는 UpdateFlowModel, 경로 규약은 UpdatePlan, 실제 교체는 UpdateApplier(새 빌드의 별 프로세스).</summary>
    public static class UpdateChecker
    {
        /// <summary>릴리스를 조회할 GitHub 소유자·저장소(feedUrlOverride가 없을 때).</summary>
        public const string Owner = "MelissaJSM";
        /// <summary>릴리스를 조회할 GitHub 저장소 이름.</summary>
        public const string Repo = "OpenMascotAI";
        const int ApiTimeoutSec = 5;    // latest API 요청 타임아웃(초) — 오프라인이면 이만큼 뒤 조용히 통과
        const int ShaTimeoutSec = 15;   // sha256 사이드카 요청 타임아웃(초)

        /// <summary>exe가 있는 폴더(= 포터블 루트). Application.dataPath = &lt;앱&gt;/OpenMascotAI_Data.</summary>
        public static string AppDir => Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
        /// <summary>Win32 직접 조회 — IL2CPP의 System.Diagnostics.Process는 반쪽이라 기대지 않는다(Win32Process 주석 참조).</summary>
        public static int CurrentPid => Win32Process.CurrentPid;

        /// <summary>조회할 피드 URL — 설정의 feedUrlOverride(개발용)가 있으면 그것, 없으면 공식 GitHub latest API.</summary>
        public static string ApiUrl(string overrideUrl) =>
            string.IsNullOrWhiteSpace(overrideUrl) ? ReleaseFeed.LatestApiUrl(Owner, Repo) : overrideUrl.Trim();

        /// <summary>스펙 §6 "HTTPS만" — override(개발용)가 켜져 있으면 file:///·http 허용, 아니면 https만.</summary>
        public static bool IsAllowedUrl(string url, bool overrideActive) =>
            !string.IsNullOrEmpty(url) && (overrideActive || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

        /// <summary>latest 릴리스 1회 조회. 실패는 (null, 이유, 아직 올라온 버전 없음) — 시작 화면은 조용히 통과하고, 설정창 업데이트 탭만 둘째·셋째 값을 보인다
        /// (셋째 = 응답 404이거나 최신 릴리스에 이 앱의 zip이 없음 — '아직 올라온 새 버전이 없어요', 관리 패널 업데이트 탭과 같은 규칙, 캐릭터 앱 C4d).
        /// overrideActive: feedUrlOverride 사용 중(https 강제 해제).</summary>
        public static IEnumerator FetchLatest(string apiUrl, bool overrideActive, Action<ReleaseInfo, string, bool> done)
        {
            if (!IsAllowedUrl(apiUrl, overrideActive)) { done(null, Loc.F("허용되지 않는 URL 스킴: {0}", apiUrl), false); yield break; }
            using var req = UnityWebRequest.Get(apiUrl);
            req.timeout = ApiTimeoutSec;
            req.SetRequestHeader("Accept", "application/vnd.github+json");
            req.SetRequestHeader("User-Agent", "OpenMascotAI/" + Application.version);
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { done(null, Loc.F("API 실패: {0} {1}", req.responseCode, req.error), req.responseCode == 404); yield break; }
            if (!ReleaseFeed.TryParse(req.downloadHandler.text, out var info, out var err, out var noClientZip)) { done(null, Loc.F("응답 해석 실패: {0}", err), noClientZip); yield break; }
            done(info, null, false);
        }

        /// <summary>zip 내려받기 → 크기·해시 검증(sha256 사이드카, 없으면 자산 digest, 둘 다 없으면 크기만 — UpdateFlowModel.VerificationFor) →
        /// stage 압축 해제 → stage exe 확인. done(성공, 오류(로그용), 실패 사유). 검증할 것이 아무것도 없는(None) 릴리스는 호출부가 먼저 사용자에게 묻는다.
        /// onStatus: 다운로드 뒤 단계 문구(검증/준비). overrideActive: feedUrlOverride 사용 중(https 강제 해제).
        /// handle: 호출부가 넘기면 받는 도중 handle.Cancel()로 그만둘 수 있다(시작 화면의 [업데이트 없이 시작], 점검 2026-11-17 K-17) — 그때는
        /// done(false, "취소됨", …)으로 끝나고 받던 zip은 지워진다. 검증·압축 해제 단계에서는 끊지 않는다(호출부가 끝난 뒤 적용하지 않으면 된다).</summary>
        public static IEnumerator DownloadAndStage(ReleaseInfo info, string appDir, bool overrideActive,
            Action<float, float> onProgress, Action<string> onStatus, Action<bool, string, DownloadFailureKind> done,
            FileDownloadService.Handle handle = null)
        {
            if (!IsAllowedUrl(info.ZipUrl, overrideActive)) { done(false, "허용되지 않는 URL 스킴: " + info.ZipUrl, DownloadFailureKind.Other); yield break; }   // loc-ignore 업데이트 실패 사유(로그 전용)
            if (!string.IsNullOrEmpty(info.Sha256Url) && !IsAllowedUrl(info.Sha256Url, overrideActive))
            { done(false, "허용되지 않는 URL 스킴: " + info.Sha256Url, DownloadFailureKind.Other); yield break; }   // loc-ignore 업데이트 실패 사유(로그 전용)

            string updateDir = UpdatePlan.UpdateDir(appDir);
            string zipPath = UpdatePlan.ZipPath(appDir);
            string stageDir = UpdatePlan.StageDir(appDir);

            // 작업 폴더 준비 — 앱 폴더에 쓸 수 없으면(Program Files 등) 여기서 막힌다: 네트워크가 아니라 쓰기 권한 사유로 알린다(A8 #17).
            string prepErr = null;
            var prepKind = DownloadFailureKind.None;
            try
            {
                if (Directory.Exists(updateDir)) Directory.Delete(updateDir, true);
                Directory.CreateDirectory(updateDir);
            }
            catch (Exception e) { prepErr = "작업 폴더 준비 실패: " + e.Message; prepKind = DownloadFailures.Classify(e); }   // loc-ignore 업데이트 실패 사유(로그 전용)
            if (prepErr != null) { done(false, prepErr, prepKind == DownloadFailureKind.Other ? DownloadFailureKind.WriteDenied : prepKind); yield break; }

            // 디스크 여유 (확인 자체가 실패하면 경고만 하고 진행)
            string spaceErr = null;
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(appDir)));
                long need = UpdatePlan.RequiredFreeBytes(info.ZipSize);
                if (info.ZipSize > 0 && drive.AvailableFreeSpace < need)
                    spaceErr = $"디스크 여유 부족 (필요 {need / 1048576}MB, 남음 {drive.AvailableFreeSpace / 1048576}MB)";   // loc-ignore 업데이트 실패 사유(로그 전용)
            }
            catch (Exception e) { DebugLog.Verbose("[Update] 디스크 여유 확인 실패 — 계속: " + e.Message); }
            if (spaceErr != null) { done(false, spaceErr, DownloadFailureKind.DiskFull); yield break; }

            // zip — SHA1 검증 없음(null): 아래 크기·sha256(사이드카 또는 자산 digest)으로 대신한다
            handle ??= new FileDownloadService.Handle();
            yield return FileDownloadService.Download(info.ZipUrl, zipPath, null, null, onProgress, handle);
            if (!handle.Success) { done(false, handle.Error, handle.Kind == DownloadFailureKind.None ? DownloadFailureKind.Network : handle.Kind); yield break; }

            // 크기 — 자산 크기를 알면 항상 본다(잘린 다운로드는 해시를 계산할 것도 없이 걸러진다, D36)
            long actualSize = SafeLength(zipPath);
            if (!UpdateFlowModel.SizeMatches(info.ZipSize, actualSize))
            {
                FileDownloadService.SafeDeleteFile(zipPath);
                done(false, $"zip 크기 불일치 (예상 {info.ZipSize}, 실제 {actualSize})", DownloadFailureKind.Integrity); yield break;   // loc-ignore 업데이트 실패 사유(로그 전용)
            }

            // sha256 — 사이드카가 있으면 그것, 없으면 GitHub 자산 digest("sha256:…", D36). 둘 다 없으면 크기만(호출부가 None이면 미리 물었다).
            var verification = UpdateFlowModel.VerificationFor(info);
            string expected = null;
            if (verification == UpdateVerification.Sidecar)
            {
                onStatus?.Invoke(UpdateFlowModel.VerifyingStatus);
                bool fetched = false;
                using (var req = UnityWebRequest.Get(info.Sha256Url))
                {
                    req.timeout = ShaTimeoutSec;
                    req.redirectLimit = 16;
                    req.SetRequestHeader("User-Agent", "OpenMascotAI/" + Application.version);
                    yield return req.SendWebRequest();
                    fetched = req.result == UnityWebRequest.Result.Success;
                    if (fetched) expected = FirstToken(req.downloadHandler.text);
                }
                if (string.IsNullOrEmpty(expected))
                {
                    FileDownloadService.SafeDeleteFile(zipPath);   // 수백 MB zip이 실패 화면의 [업데이트 없이 시작] 뒤에 남지 않게
                    done(false, "sha256 파일 형식 오류(64자리 hex가 아님) 또는 내려받기 실패",   // loc-ignore 업데이트 실패 사유(로그 전용)
                        fetched ? DownloadFailureKind.Integrity : DownloadFailureKind.Network); yield break;
                }
            }
            else if (verification == UpdateVerification.Digest) expected = info.ZipSha256;
            else if (verification == UpdateVerification.SizeOnly) DebugLog.Verbose("[Update] sha256 사이드카·digest 없음 — 크기만 확인했다");

            if (expected != null)
            {
                onStatus?.Invoke(UpdateFlowModel.VerifyingStatus);
                yield return null;   // 문구가 그려진 뒤 동기 해시
                string actual = FileDownloadService.ComputeSha256(zipPath);
                if (!DownloadMath.Sha1Matches(actual, expected))   // 대소문자 무시 동등 비교 — 해시 종류와 무관
                {
                    FileDownloadService.SafeDeleteFile(zipPath);
                    done(false, $"SHA-256 불일치 (예상 {expected}, 실제 {actual})", DownloadFailureKind.Integrity); yield break;   // loc-ignore 업데이트 실패 사유(로그 전용)
                }
            }

            // 압축 해제(경로 탈출 방어) → stage 루트에 exe가 있어야 한다
            onStatus?.Invoke(UpdateFlowModel.ExtractingStatus);
            yield return null;
            string extractErr = null;
            var extractKind = DownloadFailureKind.None;
            try { ExtractSafely(zipPath, stageDir); }
            catch (Exception e)
            {
                extractErr = "압축 해제 실패: " + e.Message;   // loc-ignore 업데이트 실패 사유(로그 전용)
                // 깨진 zip·경로 탈출(InvalidDataException)은 파일 문제, 그 밖의 쓰기 예외는 권한·디스크 문제
                extractKind = e is InvalidDataException ? DownloadFailureKind.Integrity : DownloadFailures.Classify(e);
            }
            if (extractErr != null) { done(false, extractErr, extractKind); yield break; }
            if (!File.Exists(Path.Combine(stageDir, UpdatePlan.ExeName)))
            { done(false, "zip 루트에 " + UpdatePlan.ExeName + " 가 없음", DownloadFailureKind.Integrity); yield break; }   // loc-ignore 업데이트 실패 사유(로그 전용)

            FileDownloadService.SafeDeleteFile(zipPath);
            done(true, null, DownloadFailureKind.None);
        }

        /// <summary>파일 크기(바이트) — 없거나 읽지 못하면 -1.</summary>
        static long SafeLength(string path)
        {
            try { return new FileInfo(path).Length; }
            catch (Exception) { return -1; }
        }

        /// <summary>stage 안의 새 exe를 적용 모드로 기동. true면 호출부가 현 프로세스를 종료한다.</summary>
        public static bool LaunchApplier(string appDir, int pid)
        {
            string stageExe = Path.Combine(UpdatePlan.StageDir(appDir), UpdatePlan.ExeName);
            return AppRelauncher.Relaunch(stageExe, UpdateFlowModel.BuildApplyArguments(appDir, pid));
        }

        /// <summary>정상 부팅 시 `_update/` 잔재 정리 — apply.log 는 앱 폴더의 update-last.log 로 한 장 보존.
        /// stage exe가 아직 종료 중이라 잠겨 있으면 다음 부팅에 다시 시도한다.</summary>
        public static void CleanupLeftovers(string appDir)
        {
            string updateDir = UpdatePlan.UpdateDir(appDir);
            if (!Directory.Exists(updateDir)) return;
            // 적용기(stage exe)가 아직 살아 있으면 통째로 건너뛴다 — 부분 삭제(backup/만 지워짐)로 진행 중인 롤백을 망가뜨리지 않기 위해. 다음 부팅에 재시도.
            // 읽기 전용 open은 실행 중 이미지에도 성공할 수 있어(이미지 섹션은 공유 테이블에 안 잡힘) 쓰기 접근으로 프로브한다 — 직후 지울 파일이라 무해.
            string stageExe = Path.Combine(UpdatePlan.StageDir(appDir), UpdatePlan.ExeName);
            if (File.Exists(stageExe))
            {
                try { using (File.Open(stageExe, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } }
                catch { return; }
            }
            try
            {
                string log = UpdatePlan.ApplyLogPath(appDir);
                if (File.Exists(log)) File.Copy(log, Path.Combine(appDir, UpdatePlan.LastLogName), true);
                Directory.Delete(updateDir, true);
            }
            catch (Exception e)
            {
                DebugLog.Verbose("[Update] 잔재 정리 보류(다음 부팅에 재시도): " + e.Message);
            }
        }

        /// <summary>zip을 stageDir에 푼다 — 엔트리마다 UpdatePlan.IsSafeZipEntry와 실제 경로가 stage 안인지 이중 검사(zip slip 방어).
        /// 위반이면 InvalidDataException(깨진 zip과 같은 "파일 문제" 사유 — 쓰기 권한 문제와 구분한다). 동기 — 호출부가 문구를 그린 뒤 한 프레임 넘겨서 부른다.</summary>
        static void ExtractSafely(string zipPath, string stageDir)
        {
            Directory.CreateDirectory(stageDir);
            string root = Path.GetFullPath(stageDir + Path.DirectorySeparatorChar);
            using var zip = ZipFile.OpenRead(zipPath);
            foreach (var entry in zip.Entries)
            {
                var name = entry.FullName.Replace('\\', '/');   // 역슬래시 디렉터리 엔트리(윈도 압축기)도 같은 규칙으로
                if (!UpdatePlan.IsSafeZipEntry(name)) throw new InvalidDataException("안전하지 않은 zip 경로: " + entry.FullName);
                string dst = Path.GetFullPath(Path.Combine(stageDir, name.Replace('/', Path.DirectorySeparatorChar)));
                if (!dst.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("zip 경로 탈출: " + entry.FullName);
                if (name.EndsWith("/")) { Directory.CreateDirectory(dst); continue; }   // 디렉터리 엔트리
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                entry.ExtractToFile(dst, true);
            }
        }

        /// <summary>"&lt;hex&gt;  &lt;파일명&gt;"(sha256sum 형식) 또는 hex 한 줄 → 소문자 hex. 64자리 hex가 아니면 null(형식 오류).</summary>
        static string FirstToken(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            text = text.TrimStart((char)0xFEFF);   // PS 5.1 `>` 리다이렉트로 만든 사이드카는 UTF-8 BOM이 붙는 경우가 있다
            var parts = text.Trim().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return null;
            string token = parts[0].ToLowerInvariant();
            if (token.Length != 64) return null;
            foreach (char c in token)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return null;
            return token;
        }
    }
}
