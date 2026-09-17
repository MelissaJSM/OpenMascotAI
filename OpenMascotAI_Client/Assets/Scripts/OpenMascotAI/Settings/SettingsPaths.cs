// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingsPaths.cs
// settings.json 저장 경로 결정 — 실행 파일 옆(포터블) 우선, 쓰기 불가면 persistentDataPath.
// SettingsService.EnsureInitialized가 부팅 시 1회 ResolveDefault를 부르고, JarvisHost도 같은 폴더를 기준 경로로 쓴다.
// EN: Picks where settings.json lives — next to the executable when writable (portable), else
//     persistentDataPath. Resolved once at boot by SettingsService.EnsureInitialized.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;
using UnityEngine;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// settings.json 위치 결정. 1순위: 실행 파일 옆(포터블 배포 —
    /// 플레이어에서 dataPath 부모 = exe 폴더, 에디터에서 = 프로젝트 루트).
    /// 쓰기 불가면 persistentDataPath 폴백. 부팅 시 1회 판정.
    /// </summary>
    public static class SettingsPaths
    {
        /// <summary>설정 파일 이름.</summary>
        public const string FileName = "settings.json";

        /// <summary>기본 경로 — dataPath의 부모(플레이어 exe 폴더·에디터 프로젝트 루트)에 쓸 수 있으면 그곳, 아니면 persistentDataPath.</summary>
        public static string ResolveDefault()
        {
            var portableDir = Directory.GetParent(Application.dataPath)?.FullName;
            if (portableDir != null && CanWrite(portableDir))
                return Path.Combine(portableDir, FileName);
            return Path.Combine(Application.persistentDataPath, FileName);
        }

        /// <summary>빈 프로브 파일을 만들었다 지워 쓰기 가능 여부를 실제로 확인한다. 예외는 전부 false.</summary>
        static bool CanWrite(string dir)
        {
            try
            {
                var probe = Path.Combine(dir, ".lucia-write-probe");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch (Exception) { return false; }
        }
    }
}
