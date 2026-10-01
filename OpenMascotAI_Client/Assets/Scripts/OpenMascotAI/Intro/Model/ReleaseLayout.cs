// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/ReleaseLayout.cs
// 릴리스 빌드 산출물의 순수 규칙 — exe 옆 버전 표식 파일(version.txt) 쓰기/읽기 형식과, 빌드 뒤 산출물에서 지우는 폴더
// (x64 빌드에 딸려 오는 ARM64 플러그인·코드가 쓰지 않는 키워드 모델)·파일(빌드한 PC 이름이 적힌 build_info). Editor/PlayerBuild가 빌드 뒤
// 적용하고, scripts/package-release.ps1이 같은 파일 이름·목록으로 신선도를 대조하고 zip에서 뺀다(스펙 2026-09-29 R5·G13).
// EN: Pure rules for the release build output — the version stamp next to the exe and the folders/files pruned from the
//     output after a build (ARM64 plugins, the unused keyword model, the build_info file naming the build PC). Applied by
//     Editor/PlayerBuild and mirrored by scripts/package-release.ps1.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenMascotAI.Intro
{
    /// <summary>
    /// 빌드 산출물 규칙. 원본 에셋(`Assets/StreamingAssets/Keyword` 등)은 건드리지 않고 **빌드 출력 폴더에서만** 뺀다(G13).
    /// 패키징 스크립트는 <see cref="VersionFileName"/>이 없거나 내용이 릴리스 버전과 다르면 "다시 빌드하라"며 멈춘다 —
    /// exe 자체에는 앱 버전이 없어(Unity 버전만 실린다) 오래된 빌드를 새 버전 이름으로 묶는 사고를 막을 방법이 이것뿐이다.
    /// </summary>
    public static class ReleaseLayout
    {
        /// <summary>exe 옆에 쓰는 버전 표식 파일 이름 — 내용은 ProjectSettings bundleVersion 한 줄.</summary>
        public const string VersionFileName = "version.txt";

        /// <summary>빌드 뒤 산출물에서 지우는 폴더(빌드 폴더 기준 '/' 구분 상대경로). Vad(음성 감지 모델)·x86_64 플러그인은 대상이 아니다.</summary>
        public static readonly string[] PrunedBuildDirs =
        {
            UpdatePlan.DataDirName + "/Plugins/ARM64",             // x64 빌드에 딸려 오는 ARM64용 onnxruntime·ortextensions(약 21MB)
            UpdatePlan.DataDirName + "/StreamingAssets/Keyword",   // 코드가 쓰지 않는 keyword_model.onnx(약 129MB)
        };

        /// <summary>빌드 뒤 산출물에서 지우는 파일(빌드 폴더 기준 '/' 구분 상대경로). 원본 Assets/StreamingAssets 쪽은 그대로 둔다.</summary>
        public static readonly string[] PrunedBuildFiles =
        {
            UpdatePlan.DataDirName + "/StreamingAssets/build_info",   // "Build from <PC 이름> at …" — 코드 참조 0건, 빌드한 PC 이름이 릴리스 zip에 새어 나갔다
        };

        /// <summary>version.txt 내용 — 버전 한 줄(앞뒤 공백 제거) + 줄바꿈.</summary>
        public static string FormatVersionFile(string bundleVersion) => (bundleVersion ?? "").Trim() + "\n";

        /// <summary>version.txt 내용 → 버전(첫 비어 있지 않은 줄, 앞뒤 공백·BOM 제거). 비었거나 null이면 "".</summary>
        public static string ParseVersionFile(string content)
        {
            if (string.IsNullOrEmpty(content)) return "";
            foreach (var raw in content.Split('\n'))
            {
                var line = raw.Trim().Trim('\uFEFF').Trim();
                if (line.Length > 0) return line;
            }
            return "";
        }

        /// <summary>빌드 폴더 기준으로 지울 폴더의 전체 경로(OS 구분자). 존재 여부는 보지 않는다.</summary>
        public static IEnumerable<string> PruneTargets(string buildDir)
            => PrunedBuildDirs.Select(rel => Path.Combine(buildDir ?? "", rel.Replace('/', Path.DirectorySeparatorChar)));

        /// <summary>빌드 폴더 기준으로 지울 파일의 전체 경로(OS 구분자). 존재 여부는 보지 않는다.</summary>
        public static IEnumerable<string> PruneFileTargets(string buildDir)
            => PrunedBuildFiles.Select(rel => Path.Combine(buildDir ?? "", rel.Replace('/', Path.DirectorySeparatorChar)));
    }
}
