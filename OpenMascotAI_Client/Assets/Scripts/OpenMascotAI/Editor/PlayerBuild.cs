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
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(scenes, System.IO.Path.Combine(dir, "OpenMascotAI.exe"),
                                                   BuildTarget.StandaloneWindows64, BuildOptions.None);
            var s = report.summary;
            Debug.Log($"[PlayerBuild] {s.result} errors={s.totalErrors} warnings={s.totalWarnings} size={s.totalSize} time={s.totalTime}");
            if (s.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
