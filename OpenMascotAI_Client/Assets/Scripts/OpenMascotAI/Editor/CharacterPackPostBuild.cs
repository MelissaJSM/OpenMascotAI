using System.IO;
using OpenMascotAI.Characters;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>빌드 후 <프로젝트>/CharacterPacks → <빌드 exe 폴더>/CharacterPacks 복사(스펙 §2) — 허용 목록(Lucia·DefaultVrma)만.
    /// 런타임 CharacterLibrary.EnsureDefault가 여기서 Characters/Lucia로 첫 복사한다.</summary>
    public sealed class CharacterPackPostBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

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
