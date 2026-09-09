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
