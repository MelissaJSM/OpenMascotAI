// ──────────────────────────────────────────────────────────────────────────────
// Editor/PlayerBuild.cs
// Win64 플레이어 빌드 도구. 메뉴 Tools/OpenMascotAI/Build Player (Win64) 또는 배치
// -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 [-buildDir <dir>]로 실행한다.
// 빌드 전에 투명 창 전제(TransparentWindowRules: D3D11 단독·DXGI 플립 OFF)를 검사해 어긋나면 중단한다.
// 씬을 바꾸지 않으므로 몇 번을 돌려도 결과는 같다(출력 exe만 덮어쓴다).
// EN: Win64 player build entry (menu or -executeMethod). Verifies the transparent-window build
//     prerequisites via Settings/TransparentWindowRules before calling BuildPipeline.BuildPlayer;
//     exits 1 in batch mode on violation or build failure.
// ──────────────────────────────────────────────────────────────────────────────
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>배치 빌드 진입점: -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 [-buildDir &lt;dir&gt;]
    /// (기본 출력 Builds/OpenMascotAI.exe — 에디터 메뉴에서도 같은 동작).</summary>
    public static class PlayerBuild
    {
        /// <summary>
        /// 활성 씬 목록으로 StandaloneWindows64 플레이어를 빌드한다. 출력 폴더는 -buildDir 인자(기본 Builds).
        /// 투명 창 전제 검사에 실패하거나 빌드 결과가 Succeeded가 아니면 배치 모드에서는 종료 코드 1로 나간다.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Build Player (Win64)")]
        public static void Win64()
        {
            string dir = "Builds";
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-buildDir") dir = args[i + 1];
            if (!CheckTransparentWindowPrerequisites()) { if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(scenes, System.IO.Path.Combine(dir, "OpenMascotAI.exe"),
                                                   BuildTarget.StandaloneWindows64, BuildOptions.None);
            var s = report.summary;
            Debug.Log($"[PlayerBuild] {s.result} errors={s.totalErrors} warnings={s.totalWarnings} size={s.totalSize} time={s.totalTime}");
            if (s.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        /// <summary>
        /// 투명 창 전제(TransparentWindowRules) 빌드 가드 — Windows 그래픽 API가 D3D11 단독이고 DXGI 플립 모델이 꺼져 있어야 한다.
        /// 어긋나면 검은 전체화면 창이 뜨는 빌드가 조용히 나오므로 여기서 실패시킨다.
        /// </summary>
        static bool CheckTransparentWindowPrerequisites()
        {
            var target = BuildTarget.StandaloneWindows64;
            var apis = PlayerSettings.GetGraphicsAPIs(target).Select(a => (int)a).ToArray();
            var violations = OpenMascotAI.Settings.TransparentWindowRules.BuildViolations(
                apis, PlayerSettings.GetUseDefaultGraphicsAPIs(target), PlayerSettings.useFlipModelSwapchain);
            if (violations.Count == 0) return true;
            foreach (var v in violations) Debug.LogError("[PlayerBuild] 투명 창 전제 위반: " + v);
            Debug.LogError("[PlayerBuild] 빌드 중단 — Player Settings > Other Settings > Graphics APIs for Windows / Resolution and Presentation > Use DXGI flip model swapchain 확인");
            return false;
        }
    }
}
