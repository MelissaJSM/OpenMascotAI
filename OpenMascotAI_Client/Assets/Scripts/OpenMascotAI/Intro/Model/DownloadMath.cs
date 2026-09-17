// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/DownloadMath.cs
// 다운로드 표시·재시도의 순수 계산 — 폴백 URL·5xx 재시도·백오프·SHA 비교·남은 시간·진행 메타 문구.
// FileDownloadService(재시도 규칙)와 IntroFlowController/UpdateChecker(진행 표시)가 부른다. 엔진 비의존 어셈블리(OpenMascotAI.Intro).
// EN: Pure download helpers (fallback URL, 5xx retry/backoff, hash comparison, ETA, progress caption) used by
//     FileDownloadService and the intro/update flows; engine-free.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Intro
{
    /// <summary>다운로드 표시·재시도의 순수 계산 — 구 AudioModelDownloader에 흩어져 있던 규칙을 추출.</summary>
    public static class DownloadMath
    {
        /// <summary>리다이렉트 미해석 시 최종 URL 폴백 (구 ResolveFinalUrl 규칙). http(s)가 아니면(file:// 등) 그대로.</summary>
        public static string FallbackUrl(string url)
        {
            if (url == null || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return url;
            return url.Contains("?") ? url + "&download=1" : url + "?download=1";
        }

        /// <summary>5xx만, 최대 2회 재시도 (구 DownloadRoutine 규칙).</summary>
        public static bool ShouldRetry(long responseCode, int attempt) =>
            attempt < 2 && responseCode >= 500 && responseCode < 600;

        /// <summary>재시도 대기: 1초, 2초 지수 백오프.</summary>
        public static float BackoffSeconds(int attempt) => (float)Math.Pow(2, attempt);

        /// <summary>SHA1 일치 판정 — 대소문자 무시, 실제값이 비면 불일치.</summary>
        public static bool Sha1Matches(string actual, string expected) =>
            !string.IsNullOrEmpty(actual) &&
            string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);

        /// <summary>남은 시간 추정 (초). 진행 0이면 0.</summary>
        public static float EstimateRemainingSeconds(float progress01, float elapsedSec)
        {
            if (progress01 <= 0f) return 0f;
            float total = elapsedSec / progress01;
            return Math.Max(0f, total - elapsedSec);
        }

        /// <summary>진행 메타 문자열 — 승인 목업 형식 "47% · 8초 남음".</summary>
        public static string ProgressMeta(float progress01, float remainingSec) =>
            Loc.F("{0}% · {1}초 남음", Math.Round(progress01 * 100), Math.Round(remainingSec));
    }
}
