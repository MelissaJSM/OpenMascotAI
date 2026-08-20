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
        public const string FileName = "settings.json";

        public static string ResolveDefault()
        {
            var portableDir = Directory.GetParent(Application.dataPath)?.FullName;
            if (portableDir != null && CanWrite(portableDir))
                return Path.Combine(portableDir, FileName);
            return Path.Combine(Application.persistentDataPath, FileName);
        }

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
