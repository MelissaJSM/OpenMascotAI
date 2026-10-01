// ──────────────────────────────────────────────────────────────────────────────
// Editor/PlayerBuild.cs
// Win64 플레이어 빌드 도구. 메뉴 Tools/OpenMascotAI/Build Player (Win64) 또는 배치
// -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 [-buildDir <dir>]로 실행한다.
// 빌드 전에 투명 창 전제(TransparentWindowRules: D3D11 단독·DXGI 플립 OFF)를 검사해 어긋나면 중단한다.
// 빌드가 성공하면 exe 옆에 version.txt(bundleVersion)를 쓰고, 산출물에서 ARM64 플러그인·안 쓰는 키워드 모델 폴더와 빌드 PC 이름이 적힌
// build_info 파일을 지운다(Intro/Model/ReleaseLayout — 원본 에셋은 그대로, scripts/package-release.ps1이 version.txt로 빌드 신선도를 대조한다).
// 씬을 바꾸지 않으므로 몇 번을 돌려도 결과는 같다.
// EN: Win64 player build entry (menu or -executeMethod). Verifies the transparent-window build
//     prerequisites via Settings/TransparentWindowRules before calling BuildPipeline.BuildPlayer; on success
//     stamps version.txt next to the exe and prunes ReleaseLayout.PrunedBuildDirs from the output.
//     Exits 1 in batch mode on violation or build failure.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using System.Linq;
using System.Text;
using OpenMascotAI.Intro;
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
        /// 성공하면 산출물 후처리(<see cref="PostProcessOutput"/>)를 한다. 투명 창 전제 검사·빌드·후처리 중 하나라도 실패하면
        /// 배치 모드에서는 종료 코드 1로 나간다.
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
            if (s.result != BuildResult.Succeeded) { if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            if (!PostProcessOutput(dir) && Application.isBatchMode) EditorApplication.Exit(1);
        }

        /// <summary>
        /// 빌드 산출물 후처리(스펙 2026-09-29 R5·G13) — ① ReleaseLayout.PrunedBuildDirs(x64에 딸려 오는 ARM64 플러그인·코드가 쓰지 않는
        /// 키워드 모델)와 PrunedBuildFiles(빌드한 PC 이름이 적힌 build_info)를 **출력 폴더에서만** 지운다(원본 Assets/StreamingAssets는 그대로).
        /// ② exe 옆에 version.txt(bundleVersion 한 줄)를 쓴다 — exe에는 앱 버전이 실리지 않아 패키징 스크립트가 이 파일로 "새로 빌드했는가"를
        /// 대조한다. 실패하면 오류를 남기고 false.
        /// </summary>
        static bool PostProcessOutput(string dir)
        {
            try
            {
                foreach (var target in ReleaseLayout.PruneTargets(dir))
                {
                    if (!Directory.Exists(target)) continue;
                    Directory.Delete(target, true);
                    Debug.Log("[PlayerBuild] 산출물에서 제외: " + target);
                }
                // 파일 단위 가지치기 — 빌드한 PC 이름이 적힌 build_info 등(출력 폴더에서만, 원본 Assets/StreamingAssets는 그대로)
                foreach (var target in ReleaseLayout.PruneFileTargets(dir))
                {
                    if (!File.Exists(target)) continue;
                    File.Delete(target);
                    Debug.Log("[PlayerBuild] 산출물에서 제외(파일): " + target);
                }
                var versionPath = Path.Combine(dir, ReleaseLayout.VersionFileName);
                File.WriteAllText(versionPath, ReleaseLayout.FormatVersionFile(PlayerSettings.bundleVersion), new UTF8Encoding(false));
                Debug.Log($"[PlayerBuild] {ReleaseLayout.VersionFileName} = {PlayerSettings.bundleVersion} → {versionPath}");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError("[PlayerBuild] 산출물 후처리 실패(version.txt·가지치기): " + e.Message);
                return false;
            }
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
