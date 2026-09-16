namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>
    /// 이 프로젝트가 요구하는 Cubism SDK — BiRP 5-r.4.2 고정(스펙 2026-09-16 live2d-sdk-in-repo §1·§4.1).
    /// URP판(5-r.5)은 같은 폴더에 버전 이름만 다르게 놓여 있어 "최신"을 받으면 안 된다.
    /// </summary>
    public static class CubismSdkSpec
    {
        public const string Version = "5-r.4.2";
        public const string FileName = "CubismSdkForUnity-" + Version + ".unitypackage";
        public const string DownloadUrl = "https://cubism.live2d.com/sdk-unity/bin/" + FileName;
        public const string DownloadPageUrl = "https://www.live2d.com/en/sdk/download/unity/";
        public const string ProprietaryLicenseUrl = "https://www.live2d.com/eula/live2d-proprietary-software-license-agreement_en.html";
        public const string OpenLicenseUrl = "https://www.live2d.com/eula/live2d-open-software-license-agreement_en.html";
        public const string ReleaseLicenseUrl = "https://www.live2d.com/en/download/cubism-sdk/release-license/";

        public const string InfoPath = "Assets/Live2D/Cubism/cubism-info.yml";
        public const string PluginsRoot = "Assets/Live2D/Cubism/Plugins/";
        /// <summary>Plugins/RedistributableFiles.txt의 19개 바이너리가 놓인 폴더 — 이것만 설치·무시한다.</summary>
        public static readonly string[] PlatformFolders = { "Android", "Experimental", "HarmonyOS", "iOS", "Linux", "macOS", "Windows" };

        public const string WindowsX64Dll = PluginsRoot + "Windows/x86_64/Live2DCubismCore.dll";
        /// <summary>5-r.4.2 배포판의 Windows x64 Core dll SHA-256(240,656바이트). 불일치는 경고(재배포판일 수 있음).</summary>
        public const string WindowsX64DllSha256 = "c4599835b0349fcae774cedc6dbd0057743fa503d4cc0af8f9022ca3dd845634";
    }
}
