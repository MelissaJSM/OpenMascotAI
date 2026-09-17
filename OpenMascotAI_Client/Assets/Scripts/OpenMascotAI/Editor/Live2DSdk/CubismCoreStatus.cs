// ──────────────────────────────────────────────────────────────────────────────
// Editor/Live2DSdk/CubismCoreStatus.cs
// Cubism Core 설치 상태 판정 — Windows x64 dll 존재 여부와 SHA-256으로 Missing/Installed/Unverified를 정한다.
// AutoPrompt·BuildGuard·Installer·SetupWindow가 모두 Probe()를 부르고, Evaluate()는 순수 함수라 EditMode 테스트 대상.
// EN: Install-state probe for the Cubism Core dll: file presence plus SHA-256 comparison against the
//     known 5-r.4.2 hash. Evaluate() is pure; Probe() reads the project file.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>Core dll 설치 상태 — Missing(설치 필요·빌드 차단) / Installed(해시 일치) / Unverified(있지만 해시 불일치, 경고만).</summary>
    public enum CubismCoreState
    {
        Missing,     // dll 없음 — 설치 필요, 빌드 차단
        Installed,   // dll 있고 알려진 5-r.4.2 해시와 일치
        Unverified,  // dll 있으나 해시 불일치 — 경고만(Live2D가 같은 버전을 재배포했을 수 있다)
    }

    /// <summary>Core 설치 상태 판정 유틸(정적).</summary>
    public static class CubismCoreStatus
    {
        /// <summary>순수 판정 — 파일 존재 여부와 SHA-256(소문자 hex, 대소문자 무시)로 결정한다.</summary>
        public static CubismCoreState Evaluate(bool dllExists, string sha256Hex, string expectedSha256Hex)
        {
            if (!dllExists) return CubismCoreState.Missing;
            return string.Equals(sha256Hex, expectedSha256Hex, StringComparison.OrdinalIgnoreCase)
                ? CubismCoreState.Installed
                : CubismCoreState.Unverified;
        }

        /// <summary>프로젝트의 Windows x64 dll을 읽어 판정한다.</summary>
        public static CubismCoreState Probe()
        {
            var full = Path.Combine(ProjectRoot(), CubismSdkSpec.WindowsX64Dll);
            if (!File.Exists(full)) return CubismCoreState.Missing;
            return Evaluate(true, Sha256Hex(File.ReadAllBytes(full)), CubismSdkSpec.WindowsX64DllSha256);
        }

        /// <summary>Unity 프로젝트 루트(Assets의 부모) 절대 경로.</summary>
        public static string ProjectRoot() => Path.GetDirectoryName(Application.dataPath);

        /// <summary>SHA-256을 소문자 hex 문자열로.</summary>
        public static string Sha256Hex(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}
