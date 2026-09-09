using System;
using System.IO;
using UnityEngine;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 캐릭터 폴더 경로 규칙. 실행 폴더(플레이어: exe 옆, 에디터: 프로젝트 루트) 아래
    /// Characters/(런타임 작업)·CharacterPacks/(동봉 원본). SettingsPaths와 같은 포터블 규칙.
    /// </summary>
    public static class CharacterPaths
    {
        public const string RuntimeDirName = "Characters";
        public const string PackDirName = "CharacterPacks";
        public const string DefaultId = "Lucia";
        public const string DefaultVrmaDirName = "DefaultVrma";
        /// <summary>빌드에 동봉하는 CharacterPacks 하위 폴더 허용 목록 — 그 외(RadDoll 등 테스트 자산)는 포스트빌드가 복사하지 않는다.</summary>
        public static readonly string[] ShippedPackDirs = { DefaultId, DefaultVrmaDirName };
        public static bool ShouldShipPackDir(string dirName)
        {
            if (string.IsNullOrEmpty(dirName)) return false;
            foreach (var d in ShippedPackDirs) if (string.Equals(d, dirName, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        /// <summary>앱 동봉 기본 .vrma 세트(스펙 §4.6, 편차: exe 옆 Motions/Vrma 대신 CharacterPacks/DefaultVrma).</summary>
        public static string DefaultVrmaIdleDir(string packRoot) => Path.Combine(packRoot, DefaultVrmaDirName, "idle");
        public static string DefaultVrmaTouchDir(string packRoot) => Path.Combine(packRoot, DefaultVrmaDirName, "touch");
        public static string DefaultVrmaReactDir(string packRoot) => Path.Combine(packRoot, DefaultVrmaDirName, "react");
        /// <summary>위 세 폴더의 공통 부모 — 내장 클립 키(스펙 2026-09-09 모션 체크리스트 §3)의 기준 경로.</summary>
        public static string DefaultVrmaRoot(string packRoot) => Path.Combine(packRoot, DefaultVrmaDirName);

        static string s_portableRoot;

        /// <summary>부팅 시 1회 판정, 이후 캐시.</summary>
        public static string PortableRoot()
        {
            if (s_portableRoot != null) return s_portableRoot;
            var parent = Directory.GetParent(Application.dataPath)?.FullName;
            s_portableRoot = (parent != null && CanWrite(parent)) ? parent : Application.persistentDataPath;
            return s_portableRoot;
        }

        /// <summary>동봉 원본은 쓰기 권한과 무관하게 항상 실행 폴더 옆.</summary>
        public static string PackRootDefault()
            => PackRoot(Directory.GetParent(Application.dataPath)?.FullName ?? Application.persistentDataPath);

        public static string RuntimeRoot(string portableRoot) => Path.Combine(portableRoot, RuntimeDirName);
        public static string PackRoot(string portableRoot) => Path.Combine(portableRoot, PackDirName);

        /// <summary>candidate가 root 안(루트 자체 포함)인지 — 정규화된 전체 경로 + 구분자 경계 검사. 판정 불가(빈 값·예외)는 밖으로 취급.</summary>
        public static bool IsInside(string root, string candidate)
        {
            if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(candidate)) return false;
            try
            {
                var r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var c = Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.Equals(r, c, StringComparison.OrdinalIgnoreCase)) return true;
                return c.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        /// <summary>표기만 정규화(구분자·선행 ./). 탈출은 막지 않는다 — 결합 후 반드시 IsInside로 검사할 것.</summary>
        public static string NormalizeRelative(string rel)
        {
            if (string.IsNullOrEmpty(rel)) return "";
            var s = rel.Replace('\\', '/');
            while (s.StartsWith("./", StringComparison.Ordinal)) s = s.Substring(2);
            return s.TrimStart('/');
        }

        public static string SafeFolderName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Character";
            var invalid = Path.GetInvalidFileNameChars();
            var chars = name.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (Array.IndexOf(invalid, chars[i]) >= 0) chars[i] = '_';
            var s = new string(chars).Trim().TrimEnd(' ', '.');
            return s.Length == 0 ? "Character" : s;
        }

        static bool CanWrite(string dir)
        {
            try
            {
                var probe = Path.Combine(dir, ".lucia-characters-write-probe");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch (Exception) { return false; }
        }
    }
}
