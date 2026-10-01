// ──────────────────────────────────────────────────────────────────────────────
// Server/Downloads/FileDownloadService.cs
// UI를 모르는 코루틴 파일 다운로드 코어 — Range 프로브로 리다이렉트를 1회 해석한 뒤 UnityWebRequest GET을 DownloadHandlerFile로
// 받고(5xx는 백오프 재시도), SHA1(또는 호출부 위임)을 검증한다. 호스트가 StartCoroutine으로 돌리고 진행은 콜백, 결과는 Handle로.
// 호출자: IntroFlowController(VAD 자동 다운로드)·AudioModelDownloader(수동)·UpdateChecker(릴리스 zip, SHA-256 사이드카는 호출부 검증).
// 계약: Handle.Done은 정상·취소·예외·StopCoroutine 어느 경로로든 반드시 true가 된다. 메인 스레드 코루틴.
// 받은 바이트가 30초 늘지 않으면 끊고(전체 시간 제한은 없다 — D36), 실패에는 사유(Handle.Kind: 네트워크·멈춤·쓰기 권한·디스크·무결성)를 붙인다(A8 #17).
// EN: UI-agnostic coroutine downloader: resolves one redirect via a Range probe, streams the GET to a file with
//     backoff retries on 5xx, then verifies SHA1 (or leaves it to the caller). Progress via callbacks, result via
//     Handle whose Done flag is guaranteed on every exit path. Used by the intro flow, the manual VAD downloader and
//     the release updater.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using OpenMascotAI.Intro;
using UnityEngine;
using UnityEngine.Networking;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.Server.Downloads
{
    /// <summary>코루틴 기반 파일 다운로드 코어 — 구 AudioModelDownloader에서 추출한 공용 서비스.
    /// UI를 모른다. 호스트 MonoBehaviour가 StartCoroutine으로 실행하고,
    /// 진행은 콜백으로, 결과는 Handle로 받는다. 인트로 자동 다운로드와
    /// 메인 씬 수동 다운로드(AudioModelDownloader)가 공유한다.</summary>
    public static class FileDownloadService
    {
        /// <summary>onPhase로 알리는 단계 — 준비(리다이렉트 해석) → 다운로드 → 검증(SHA1).</summary>
        public enum Phase { Preparing, Downloading, Verifying }

        /// <summary>진행 중 요청 노출(취소용)과 최종 결과를 담는 핸들.
        /// Done은 정상/취소/오류 어느 경로로든 코루틴 종료 시 반드시 세팅된다.</summary>
        public sealed class Handle
        {
            /// <summary>지금 진행 중인 GET(없으면 null). Cancel이 Abort하고, Dispose는 Download 코루틴만 한다.</summary>
            public UnityWebRequest ActiveRequest;
            /// <summary>코루틴이 끝났는가 — 호스트가 이 값으로 busy 판정(AudioModelDownloader.IsDownloadBusy).</summary>
            public bool Done;
            /// <summary>파일이 받아지고(검증까지) 성공했는가.</summary>
            public bool Success;
            /// <summary>실패 사유(로그·"SHA1" 포함 여부 매칭용, 화면 문구 아님). 성공이면 null.</summary>
            public string Error;
            /// <summary>실패 사유 분류 — 인트로 실패 화면이 사유별 문구를 고른다(A8 #17). 성공·취소면 None.</summary>
            public DownloadFailureKind Kind;
            /// <summary>Cancel이 불렸는가 — 코루틴이 다음 확인 지점에서 "취소됨"으로 끝낸다.</summary>
            public bool Cancelled { get; private set; }

            /// <summary>외부 취소 — Abort만 한다. Dispose는 소유자(Download 코루틴)의 몫.</summary>
            public void Cancel()
            {
                Cancelled = true;
                try { ActiveRequest?.Abort(); }
                catch { /* ignored */ }
            }
        }

        /// <summary>url을 fullPath로 내려받고 SHA1을 검증한다. 실패 시 파일은 삭제된다.
        /// expectedSha1이 null/빈 문자열이면 해시 검증을 생략한다 — 호출부가 다른 해시(예: 릴리스 zip의 SHA-256 사이드카)로 검증할 때.
        /// onProgress: (진행률 0~1, 경과 초). 5xx는 백오프로 최대 2회 재시도. 받은 바이트가 DownloadStallWatch.StallSec 동안 늘지 않으면 끊는다(D36).
        /// 받기 전에 저장 폴더에 실제로 써 보고, 못 쓰면 네트워크를 쓰지 않고 실패(사유 WriteDenied·DiskFull)로 끝낸다.</summary>
        public static IEnumerator Download(
            string url, string fullPath, string expectedSha1,
            Action<Phase> onPhase, Action<float, float> onProgress, Handle handle)
        {
            try
            {
                onPhase?.Invoke(Phase.Preparing);
                // 저장 폴더 확인 — 전에는 폴더를 못 만들면 예외로 코루틴이 죽어 사유 없이 "중단됨"이었다(Program Files 등, A8 #17).
                string dir = Path.GetDirectoryName(fullPath);
                if (!DirectoryProbe.CanWrite(dir, out var writeKind))
                {
                    Finish(handle, false, "저장 폴더에 쓸 수 없음: " + dir, writeKind == DownloadFailureKind.None ? DownloadFailureKind.WriteDenied : writeKind);   // loc-ignore 실패 사유(로그 전용)
                    yield break;
                }

                string finalUrl = null;
                yield return ResolveFinalUrl(url, u => finalUrl = u);

                if (handle.Cancelled)
                {
                    Finish(handle, false, "취소됨");   // loc-ignore 실패 사유(로그·"SHA1" 매칭 전용)
                    yield break;
                }

                float startTime = Time.time;
                for (int attempt = 0; ; attempt++)
                {
                    var request = UnityWebRequest.Get(finalUrl);
                    request.downloadHandler = new DownloadHandlerFile(fullPath) { removeFileOnAbort = true };
                    request.redirectLimit = 64;
                    request.timeout = 0;
#pragma warning disable CS0618
                    request.chunkedTransfer = false;
#pragma warning restore CS0618
                    request.SetRequestHeader("Accept", "application/octet-stream");
                    request.SetRequestHeader("Accept-Encoding", "identity");
                    request.SetRequestHeader("User-Agent", "OpenMascotAI/1.0");
                    handle.ActiveRequest = request;

                    onPhase?.Invoke(Phase.Downloading);
                    var op = request.SendWebRequest();
                    float lastUi = 0f;
                    // 받은 바이트가 늘지 않으면 끊는다 — timeout 0(무제한)이라 전송이 멎으면 인트로가 끝없이 기다렸다(D36).
                    // 전체 시간 제한은 두지 않는다(큰 업데이트 zip도 받아지고 있으면 정상). 시계는 timeScale과 무관한 실시간.
                    var stall = new DownloadStallWatch();
                    stall.Start(Time.realtimeSinceStartupAsDouble);
                    bool stalled = false;
                    while (!op.isDone)
                    {
                        if (stall.IsStalled(Time.realtimeSinceStartupAsDouble, request.downloadedBytes))
                        {
                            stalled = true;
                            try { request.Abort(); } catch { /* ignored */ }
                            break;
                        }
                        if (Time.time - lastUi >= 0.1f)
                        {
                            onProgress?.Invoke(Mathf.Clamp01(request.downloadProgress), Time.time - startTime);
                            lastUi = Time.time;
                        }
                        yield return null;
                    }

                    long code = request.responseCode;
                    var result = request.result;
                    bool netOk = !stalled && result == UnityWebRequest.Result.Success;
                    string netErr = request.error;
                    handle.ActiveRequest = null;
                    request.Dispose();

                    if (handle.Cancelled)
                    {
                        SafeDeleteFile(fullPath);
                        Finish(handle, false, "취소됨");   // loc-ignore 실패 사유(로그·"SHA1" 매칭 전용)
                        yield break;
                    }

                    if (stalled)
                    {
                        SafeDeleteFile(fullPath);
                        Finish(handle, false, $"전송이 {DownloadStallWatch.StallSec:0}초 넘게 멈춤", DownloadFailureKind.Stalled);   // loc-ignore 실패 사유(로그 전용)
                        yield break;
                    }

                    if (netOk) break;

                    if (DownloadMath.ShouldRetry(code, attempt))
                    {
                        DebugLog.Verbose($"[FileDownloadService] {code} 감지 → {DownloadMath.BackoffSeconds(attempt)}초 후 재시도");
                        yield return new WaitForSeconds(DownloadMath.BackoffSeconds(attempt));

                        if (handle.Cancelled)
                        {
                            SafeDeleteFile(fullPath);
                            Finish(handle, false, "취소됨");   // loc-ignore 실패 사유(로그·"SHA1" 매칭 전용)
                            yield break;
                        }
                        continue;
                    }

                    SafeDeleteFile(fullPath);
                    // 파일 쓰기 단계 실패(DownloadHandlerFile)는 네트워크가 아니라 디스크·권한 문제다.
                    var kind = result == UnityWebRequest.Result.DataProcessingError ? ClassifyWriteFailure(dir) : DownloadFailureKind.Network;
                    Finish(handle, false, $"다운로드 실패 (HTTP {code}, {netErr})", kind);   // loc-ignore 실패 사유(로그·"SHA1" 매칭 전용)
                    yield break;
                }

                if (!File.Exists(fullPath))
                {
                    Finish(handle, false, "다운로드된 파일이 존재하지 않음", ClassifyWriteFailure(dir));   // loc-ignore 실패 사유(로그·"SHA1" 매칭 전용)
                    yield break;
                }

                onPhase?.Invoke(Phase.Verifying);
                yield return null; // SHA1 계산 전 프레임 양보 (구 코드와 동일)

                if (string.IsNullOrEmpty(expectedSha1))
                {
                    onProgress?.Invoke(1f, Time.time - startTime);
                    Finish(handle, true, null);   // 검증 생략 — 호출부 책임
                    yield break;
                }

                string actual = ComputeSha1(fullPath);
                if (DownloadMath.Sha1Matches(actual, expectedSha1))
                {
                    onProgress?.Invoke(1f, Time.time - startTime);
                    Finish(handle, true, null);
                }
                else
                {
                    SafeDeleteFile(fullPath);
                    Finish(handle, false, $"SHA1 불일치 (예상 {expectedSha1}, 실제 {actual})", DownloadFailureKind.Integrity);   // loc-ignore 실패 사유(로그·"SHA1" 매칭 전용)
                }
            }
            finally
            {
                // 호스트가 Cancel() 없이 StopCoroutine해도 진행 중 요청이 방치되지 않도록 자기정리.
                // 정상 완료 경로에선 ActiveRequest가 이미 null이라 no-op.
                try { handle.ActiveRequest?.Abort(); } catch { /* ignored */ }
                handle.ActiveRequest = null;
                // StopCoroutine·예외·조기 중단 어느 경로든 Done 계약 보장
                if (!handle.Done)
                    Finish(handle, false, handle.Cancelled ? "취소됨" : "중단됨", handle.Cancelled ? DownloadFailureKind.None : DownloadFailureKind.Other);   // loc-ignore 실패 사유(로그·"SHA1" 매칭 전용)
            }
        }

        /// <summary>핸들에 최종 결과를 쓰고 Done을 올린다 — Download의 모든 종료 경로가 이걸 거친다. kind는 실패 사유(성공·취소면 None).</summary>
        static void Finish(Handle handle, bool success, string error, DownloadFailureKind kind = DownloadFailureKind.None)
        {
            handle.Success = success;
            handle.Error = error;
            handle.Kind = success ? DownloadFailureKind.None : kind;
            handle.Done = true;
            if (success) DebugLog.Verbose("✅ 다운로드 성공 (해시 검증 완료 또는 호출부 검증 위임)");
            else DebugLog.Verbose($"[FileDownloadService] {error} ({kind})");
        }

        /// <summary>디스크가 이보다 적게 남았으면 쓰기 실패를 디스크 부족으로 본다.</summary>
        const long LowDiskBytes = 64L * 1024 * 1024;

        /// <summary>
        /// 내려받던 파일을 못 쓴 이유 — 폴더에 다시 써 보고(권한·잠김이면 그 사유), 써지는데도 실패했으면 남은 공간으로 디스크 부족을 가른다.
        /// 공간을 못 읽으면 쓰기 실패(WriteDenied)로 본다.
        /// </summary>
        static DownloadFailureKind ClassifyWriteFailure(string dir)
        {
            if (!DirectoryProbe.CanWrite(dir, out var probeKind))
                return probeKind == DownloadFailureKind.None ? DownloadFailureKind.WriteDenied : probeKind;
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dir)));
                if (drive.AvailableFreeSpace < LowDiskBytes) return DownloadFailureKind.DiskFull;
            }
            catch (Exception e) { DebugLog.Verbose("[FileDownloadService] 남은 공간 확인 실패: " + e.Message); }
            return DownloadFailureKind.WriteDenied;
        }

        /// <summary>Range 프로브로 리다이렉트를 1회 해석, 실패 시 ?download=1 폴백 (구 ResolveFinalUrl 이관).</summary>
        static IEnumerator ResolveFinalUrl(string url, Action<string> onResolved)
        {
            string candidate = null;
            using (var req = UnityWebRequest.Get(url))
            {
                req.redirectLimit = 0;
                req.timeout = 30;
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Range", "bytes=0-0");
                req.SetRequestHeader("Accept", "application/octet-stream");
                req.SetRequestHeader("Accept-Encoding", "identity");
                req.SetRequestHeader("User-Agent", "OpenMascotAI/1.0");
                yield return req.SendWebRequest();

                var headers = req.GetResponseHeaders();
                string location = null;
                if (headers != null) headers.TryGetValue("Location", out location);
                if (req.responseCode is >= 300 and < 400 && !string.IsNullOrEmpty(location))
                    candidate = location;
            }
            if (string.IsNullOrEmpty(candidate)) candidate = DownloadMath.FallbackUrl(url);
            DebugLog.Verbose($"[FileDownloadService] finalUrl={candidate}");
            onResolved(candidate);
        }

        /// <summary>파일 SHA1 소문자 hex. 실패 시 null (구 SafeComputeSHA1 이관).</summary>
        public static string ComputeSha1(string path)
        {
            try
            {
                using var sha1 = SHA1.Create();
                using var stream = File.OpenRead(path);
                var hash = sha1.ComputeHash(stream);
                var sb = new StringBuilder();
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
            catch (Exception e)
            {
                DebugLog.Verbose($"SHA1 계산 실패: {path}\n{e}");
                return null;
            }
        }

        /// <summary>파일 SHA-256 소문자 hex. 실패 시 null. (릴리스 zip 사이드카 검증용)</summary>
        public static string ComputeSha256(string path)
        {
            try
            {
                using var sha = SHA256.Create();
                using var stream = File.OpenRead(path);
                var hash = sha.ComputeHash(stream);
                var sb = new StringBuilder();
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
            catch (Exception e)
            {
                DebugLog.Verbose($"SHA-256 계산 실패: {path}\n{e}");
                return null;
            }
        }

        /// <summary>예외 무시 파일 삭제 (구 SafeDeleteFile 이관).</summary>
        public static void SafeDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
            }
            catch (Exception e)
            {
                DebugLog.Verbose($"파일 삭제 실패: {path}\n{e}");
            }
        }

        /// <summary>없으면 디렉터리를 만든다(빈 경로는 무시).</summary>
        public static void EnsureDirectory(string path)
        {
            if (!string.IsNullOrEmpty(path) && !Directory.Exists(path)) Directory.CreateDirectory(path);
        }
    }
}
