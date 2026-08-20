using System;
using System.IO;
using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>Load 결과 분류 — 호출부(SettingsService.Init)가 재생성/마이그레이션/보류를 가른다.</summary>
    public enum LoadStatus
    {
        Loaded,       // 정상 로드
        Missing,      // 파일 없음 → 마이그레이션 or 기본값 생성
        Corrupt,      // 파싱 실패 → .bak 보존 후 재생성
        Unreadable,   // 일시적 IO 실패(공유 위반 등) → 파일을 건드리지 않고 메모리 기본값으로 기동
    }

    /// <summary>
    /// settings.json 파일 I/O. 저장은 임시 파일 경유(원자적) — 저장 중 크래시로
    /// 파일이 깨지지 않는다. 손상 파일은 .bak으로 보존하고 null을 돌려준다
    /// (호출부가 기본값/마이그레이션으로 재생성). 읽기 IO 실패는 손상과 구분한다 —
    /// 정상 파일을 .bak으로 치우거나 기본값으로 덮어쓰지 않도록 Unreadable로 알린다.
    /// </summary>
    public static class SettingsStore
    {
        const int ReadRetries = 3;
        const int ReadRetryDelayMs = 20;

        public static AppSettings Load(string path) => Load(path, out _);

        public static AppSettings Load(string path, out LoadStatus status)
        {
            if (!File.Exists(path)) { status = LoadStatus.Missing; return null; }

            string json;
            try
            {
                json = ReadAllTextWithRetry(path);
            }
            catch (IOException e)
            {
                // 공유 위반·일시적 잠금 등 — 파일 자체는 멀쩡할 수 있으므로 절대 치우지 않는다.
                Debug.LogWarning($"[SettingsStore] settings.json 읽기 실패(일시적 IO, 파일 보존): {e.Message}");
                status = LoadStatus.Unreadable;
                return null;
            }
            catch (UnauthorizedAccessException e)
            {
                Debug.LogWarning($"[SettingsStore] settings.json 접근 거부(파일 보존): {e.Message}");
                status = LoadStatus.Unreadable;
                return null;
            }

            try
            {
                if (string.IsNullOrWhiteSpace(json)) throw new Exception("빈 파일");
                var s = JsonUtility.FromJson<AppSettings>(json);
                if (s == null) throw new Exception("역직렬화 결과 null");
                status = LoadStatus.Loaded;
                return s;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SettingsStore] settings.json 손상 → .bak 보존 후 재생성: {e.Message}");
                try
                {
                    var bak = path + ".bak";
                    if (File.Exists(bak)) File.Delete(bak);
                    File.Move(path, bak);
                }
                catch (Exception moveEx)
                {
                    Debug.LogWarning($"[SettingsStore] .bak 이동 실패: {moveEx.Message}");
                }
                status = LoadStatus.Corrupt;
                return null;
            }
        }

        static string ReadAllTextWithRetry(string path)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { return File.ReadAllText(path); }
                catch (IOException) when (attempt < ReadRetries)
                {
                    System.Threading.Thread.Sleep(ReadRetryDelayMs);
                }
            }
        }

        /// <summary>원자적 저장. 성공 시 true — 호출부는 File.Exists 같은 약한 신호 대신 이 값을 쓴다.</summary>
        public static bool Save(string path, AppSettings settings)
        {
            var tmp = path + ".tmp";
            try
            {
                var json = JsonUtility.ToJson(settings, prettyPrint: true);
                File.WriteAllText(tmp, json);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
                return true;
            }
            catch (Exception e)
            {
                // 저장 실패는 치명적이지 않다 — 메모리 값은 살아 있고 다음 저장에서 재시도.
                Debug.LogWarning($"[SettingsStore] 저장 실패({path}): {e.Message}");
                // Replace/Move 실패로 임시 파일이 남으면 다음 저장 전까지 고아 상태가 되므로 즉시 정리한다.
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* 정리 실패 무시 */ }
                return false;
            }
        }
    }
}
