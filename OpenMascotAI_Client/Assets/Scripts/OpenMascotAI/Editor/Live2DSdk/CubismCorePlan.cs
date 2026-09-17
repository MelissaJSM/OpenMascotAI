// ──────────────────────────────────────────────────────────────────────────────
// Editor/Live2DSdk/CubismCorePlan.cs
// unitypackage 엔트리 목록에서 "무엇을 어디에 쓸지"만 정하는 순수 계획 단계(파일 IO 없음).
// cubism-info.yml 버전 검사와 플랫폼 폴더 필터·경로 이탈 방지를 담당하며, CubismCoreInstaller가 결과를 받아 실제로 쓴다.
// EditMode 테스트가 직접 호출한다.
// EN: Pure planning step for the Core install: validates the SDK version from cubism-info.yml, keeps
//     only entries under the platform plugin folders and rejects path-traversal names. No IO; the
//     installer executes the resulting file list.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Text;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>계획 실패 사유 — None(정상) / NoInfo(cubism-info.yml 없음·파싱 실패) / WrongVersion(버전 불일치) / Empty(설치할 바이너리 없음).</summary>
    public enum CubismCorePlanError { None, NoInfo, WrongVersion, Empty }

    /// <summary>설치할 파일 하나(또는 폴더). Path는 프로젝트 루트 상대 경로.</summary>
    public sealed class CubismCoreFile
    {
        public string Path;     // 프로젝트 상대(패키지 pathname 그대로)
        public byte[] Bytes;    // null = 폴더
        /// <summary>같이 쓸 .meta 내용(없으면 null).</summary>
        public string Meta;
        /// <summary>Bytes가 null이면 폴더 엔트리.</summary>
        public bool IsFolder => Bytes == null;
    }

    /// <summary>Build 결과 — 오류 코드, 패키지에서 읽은 버전, 설치 파일 목록.</summary>
    public sealed class CubismCorePlanResult
    {
        /// <summary>실패 사유. None이면 Files를 그대로 쓰면 된다.</summary>
        public CubismCorePlanError Error;
        /// <summary>cubism-info.yml에서 읽은 버전 문자열(WrongVersion 안내에 쓴다).</summary>
        public string FoundVersion;
        /// <summary>설치할 파일·폴더 목록(패키지 pathname 순 정렬 — 부모 폴더가 자식보다 먼저).</summary>
        public readonly List<CubismCoreFile> Files = new List<CubismCoreFile>();
        /// <summary>Error == None.</summary>
        public bool Ok => Error == CubismCorePlanError.None;
    }

    /// <summary>
    /// 패키지 엔트리 → Core 설치 목록. 플랫폼 폴더 7개 아래만 채택하고(폴더 엔트리 포함) Framework·Plugins/Editor·
    /// LICENSE·Samples는 버린다. 먼저 cubism-info.yml의 version이 기대값과 같은지 본다(URP판·다른 버전 차단).
    /// 순수 함수 — 스펙 2026-09-16 live2d-sdk-in-repo §4.1·§4.3.
    /// </summary>
    public static class CubismCorePlan
    {
        /// <summary>
        /// 엔트리 목록에서 설치 계획을 만든다. cubism-info.yml이 없거나 version이 expectedVersion과 다르면 실패,
        /// pluginsRoot 아래 platformFolders에 속한 엔트리만 Files에 담는다(하나도 없으면 Empty).
        /// </summary>
        public static CubismCorePlanResult Build(IReadOnlyList<UnityPackageEntry> entries, string expectedVersion,
                                                 string pluginsRoot, IReadOnlyList<string> platformFolders)
        {
            var r = new CubismCorePlanResult();
            UnityPackageEntry info = null;
            foreach (var e in entries) if (e.Pathname == CubismSdkSpec.InfoPath) { info = e; break; }
            if (info == null || info.Asset == null) { r.Error = CubismCorePlanError.NoInfo; return r; }

            r.FoundVersion = ParseVersion(Encoding.UTF8.GetString(info.Asset));
            if (r.FoundVersion == null) { r.Error = CubismCorePlanError.NoInfo; return r; }
            if (r.FoundVersion != expectedVersion) { r.Error = CubismCorePlanError.WrongVersion; return r; }

            foreach (var e in entries)
            {
                if (!IsPlatformPath(e.Pathname, pluginsRoot, platformFolders)) continue;
                r.Files.Add(new CubismCoreFile { Path = e.Pathname, Bytes = e.Asset, Meta = e.Meta });
            }
            if (r.Files.Count == 0) r.Error = CubismCorePlanError.Empty;
            return r;
        }

        /// <summary>
        /// path가 pluginsRoot 바로 아래 플랫폼 폴더(또는 그 하위)인지. 역슬래시·드라이브 콜론·빈/./.. 세그먼트가 있으면
        /// 경로 이탈 시도로 보고 false.
        /// </summary>
        public static bool IsPlatformPath(string path, string pluginsRoot, IReadOnlyList<string> platformFolders)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith(pluginsRoot, StringComparison.Ordinal)) return false;
            // 경로 이탈 방지 — "받아둔 파일 선택" 경로는 신뢰할 수 없는 패키지를 받는다. 세그먼트 단위로 ..·.·빈 세그먼트·역슬래시·드라이브 콜론을 거부한다.
            if (path.IndexOf('\\') >= 0 || path.IndexOf(':') >= 0) return false;
            foreach (var seg in path.Split('/'))
                if (seg.Length == 0 || seg == "." || seg == "..") return false;
            var rest = path.Substring(pluginsRoot.Length);
            foreach (var f in platformFolders)
                if (rest == f || rest.StartsWith(f + "/", StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>cubism-info.yml에서 `version:` 줄의 값. 없으면 null.</summary>
        public static string ParseVersion(string yaml)
        {
            if (yaml == null) return null;
            yaml = yaml.TrimStart('﻿');   // UTF-8 BOM — 일부 배포 파이프라인이 붙인다
            foreach (var raw in yaml.Split('\n'))
            {
                var line = raw.Trim();
                if (!line.StartsWith("version:", StringComparison.Ordinal)) continue;
                return line.Substring("version:".Length).Trim();
            }
            return null;
        }
    }
}
