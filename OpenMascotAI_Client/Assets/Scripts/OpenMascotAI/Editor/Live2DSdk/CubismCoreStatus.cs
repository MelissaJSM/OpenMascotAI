using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    public enum CubismCoreState
    {
        Missing,     // dll 없음 — 설치 필요, 빌드 차단
        Installed,   // dll 있고 알려진 5-r.4.2 해시와 일치
        Unverified,  // dll 있으나 해시 불일치 — 경고만(Live2D가 같은 버전을 재배포했을 수 있다)
    }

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

        public static string ProjectRoot() => Path.GetDirectoryName(Application.dataPath);

        public static string Sha256Hex(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}
