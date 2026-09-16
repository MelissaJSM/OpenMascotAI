using System;
using System.Collections.Generic;
using System.Text;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    public enum CubismCorePlanError { None, NoInfo, WrongVersion, Empty }

    public sealed class CubismCoreFile
    {
        public string Path;     // 프로젝트 상대(패키지 pathname 그대로)
        public byte[] Bytes;    // null = 폴더
        public string Meta;
        public bool IsFolder => Bytes == null;
    }

    public sealed class CubismCorePlanResult
    {
        public CubismCorePlanError Error;
        public string FoundVersion;
        public readonly List<CubismCoreFile> Files = new List<CubismCoreFile>();
        public bool Ok => Error == CubismCorePlanError.None;
    }

    /// <summary>
    /// 패키지 엔트리 → Core 설치 목록. 플랫폼 폴더 7개 아래만 채택하고(폴더 엔트리 포함) Framework·Plugins/Editor·
    /// LICENSE·Samples는 버린다. 먼저 cubism-info.yml의 version이 기대값과 같은지 본다(URP판·다른 버전 차단).
    /// 순수 함수 — 스펙 2026-09-16 live2d-sdk-in-repo §4.1·§4.3.
    /// </summary>
    public static class CubismCorePlan
    {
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
