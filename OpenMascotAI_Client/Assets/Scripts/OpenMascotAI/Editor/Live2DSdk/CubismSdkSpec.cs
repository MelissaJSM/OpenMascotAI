// ──────────────────────────────────────────────────────────────────────────────
// Editor/Live2DSdk/CubismSdkSpec.cs
// Live2DSdk 설치기 전체가 공유하는 상수 — 요구 SDK 버전·다운로드 URL·라이선스 URL·패키지 안 경로·플랫폼 폴더·검증용 dll 해시.
// SDK 버전을 올릴 때는 이 파일(Version·WindowsX64DllSha256)만 바꾸면 된다.
// EN: Single source of the required Cubism SDK version (BiRP 5-r.4.2), official download and license
//     URLs, in-package paths, platform folder names and the known Windows x64 dll SHA-256.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>
    /// 이 프로젝트가 요구하는 Cubism SDK — BiRP 5-r.4.2 고정(스펙 2026-09-16 live2d-sdk-in-repo §1·§4.1).
    /// URP판(5-r.5)은 같은 폴더에 버전 이름만 다르게 놓여 있어 "최신"을 받으면 안 된다.
    /// </summary>
    public static class CubismSdkSpec
    {
        /// <summary>요구 SDK 버전(cubism-info.yml의 version과 정확히 일치해야 한다).</summary>
        public const string Version = "5-r.4.2";
        /// <summary>공식 배포 파일명.</summary>
        public const string FileName = "CubismSdkForUnity-" + Version + ".unitypackage";
        /// <summary>공식 직접 다운로드 URL(설치기가 받는 곳).</summary>
        public const string DownloadUrl = "https://cubism.live2d.com/sdk-unity/bin/" + FileName;
        /// <summary>사람이 직접 받을 때 여는 다운로드 페이지.</summary>
        public const string DownloadPageUrl = "https://www.live2d.com/en/sdk/download/unity/";
        /// <summary>Core(Proprietary)·Framework(Open)·Release 라이선스 안내 URL — 설치 창 버튼이 연다.</summary>
        public const string ProprietaryLicenseUrl = "https://www.live2d.com/eula/live2d-proprietary-software-license-agreement_en.html";
        public const string OpenLicenseUrl = "https://www.live2d.com/eula/live2d-open-software-license-agreement_en.html";
        public const string ReleaseLicenseUrl = "https://www.live2d.com/en/download/cubism-sdk/release-license/";

        /// <summary>패키지 안 버전 파일 경로(버전 판정 근거).</summary>
        public const string InfoPath = "Assets/Live2D/Cubism/cubism-info.yml";
        /// <summary>플랫폼 바이너리가 놓이는 루트(뒤에 슬래시 포함).</summary>
        public const string PluginsRoot = "Assets/Live2D/Cubism/Plugins/";
        /// <summary>Plugins/RedistributableFiles.txt의 19개 바이너리가 놓인 폴더 — 이것만 설치·무시한다.</summary>
        public static readonly string[] PlatformFolders = { "Android", "Experimental", "HarmonyOS", "iOS", "Linux", "macOS", "Windows" };

        /// <summary>설치 판정에 쓰는 대표 바이너리(Windows x64 Core dll)의 프로젝트 상대 경로.</summary>
        public const string WindowsX64Dll = PluginsRoot + "Windows/x86_64/Live2DCubismCore.dll";
        /// <summary>5-r.4.2 배포판의 Windows x64 Core dll SHA-256(240,656바이트). 불일치는 경고(재배포판일 수 있음).</summary>
        public const string WindowsX64DllSha256 = "c4599835b0349fcae774cedc6dbd0057743fa503d4cc0af8f9022ca3dd845634";
    }
}
