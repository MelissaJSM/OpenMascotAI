// ──────────────────────────────────────────────────────────────────────────────
// Editor/CharacterPackPostBuild.cs
// 플레이어 빌드 후처리 — 프로젝트 루트의 CharacterPacks/ 중 허용 목록(CharacterPaths.ShouldShipPackDir)에 든 폴더만
// 빌드 exe 옆 CharacterPacks/로 복사한다. 메뉴가 아니라 Unity 빌드 파이프라인(IPostprocessBuildWithReport)이 자동으로 부른다
// (PlayerBuild.Win64 배치 빌드 포함). 대상 폴더를 지우고 다시 만들므로 재빌드해도 결과가 같다.
// EN: Build post-processor that ships the whitelisted CharacterPacks/ folders next to the built exe. Invoked automatically by
//     the Unity build pipeline (including PlayerBuild.Win64); rebuilds the destination folder from scratch each time.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using OpenMascotAI.Characters;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>빌드 후 <프로젝트>/CharacterPacks → <빌드 exe 폴더>/CharacterPacks 복사(스펙 §2) — 허용 목록(CharacterPaths.ShippedPackDirs — 기본 캐릭터·DefaultVrma)만.
    /// 런타임 CharacterLibrary.EnsureDefault가 여기서 Characters/&lt;DefaultId&gt;로 첫 복사한다.</summary>
    public sealed class CharacterPackPostBuild : IPostprocessBuildWithReport
    {
        /// <summary>빌드 후처리 순서 — 다른 후처리기보다 늦게(100) 돌아 출력 폴더가 확정된 뒤 복사한다.</summary>
        public int callbackOrder => 100;

        /// <summary>
        /// 빌드 완료 콜백. 출력 exe 폴더를 구해 CharacterPacks를 통째로 다시 만든다(기존 폴더 삭제 후 복사).
        /// 소스 폴더가 없으면 경고만 남기고 빌드는 계속한다. 허용 목록 밖 폴더는 건너뛰고 경고로 나열한다.
        /// </summary>
        public void OnPostprocessBuild(BuildReport report)
        {
            var exeDir = Path.GetDirectoryName(report.summary.outputPath);
            if (string.IsNullOrEmpty(exeDir)) return;
            var src = Path.Combine(Directory.GetParent(Application.dataPath).FullName, CharacterPaths.PackDirName);
            if (!Directory.Exists(src)) { Debug.LogWarning("[CharacterPackPostBuild] CharacterPacks 없음 — 기본 캐릭터가 동봉되지 않음: " + src); return; }
            var dst = Path.Combine(exeDir, CharacterPaths.PackDirName);
            if (Directory.Exists(dst)) Directory.Delete(dst, true);
            Directory.CreateDirectory(dst);
            var skipped = new System.Collections.Generic.List<string>();
            foreach (var dir in Directory.GetDirectories(src))
            {
                var name = Path.GetFileName(dir);
                if (!CharacterPaths.ShouldShipPackDir(name)) { skipped.Add(name); continue; }   // RadDoll 등 테스트/미허가 자산은 동봉 금지(스펙 §7)
                CharacterLibrary.CopyDirectory(dir, Path.Combine(dst, name));
            }
            if (skipped.Count > 0) Debug.LogWarning("[CharacterPackPostBuild] 동봉 제외(허용 목록 밖): " + string.Join(", ", skipped));
            Debug.Log("[CharacterPackPostBuild] CharacterPacks 복사 완료 → " + dst);
        }
    }
}
