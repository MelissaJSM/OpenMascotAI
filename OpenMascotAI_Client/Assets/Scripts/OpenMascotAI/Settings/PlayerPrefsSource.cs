// ──────────────────────────────────────────────────────────────────────────────
// Settings/PlayerPrefsSource.cs
// ILegacySource의 실제 PlayerPrefs 구현 — SettingsService.EnsureInitialized가 마이그레이션 소스로 넘긴다.
// EN: Real PlayerPrefs-backed ILegacySource, passed in by SettingsService.EnsureInitialized for migration.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Settings
{
    /// <summary>ILegacySource의 실제 PlayerPrefs 구현 (마이그레이션 전용).</summary>
    public sealed class PlayerPrefsSource : ILegacySource
    {
        /// <summary>PlayerPrefs 위임.</summary>
        public bool HasKey(string key) => PlayerPrefs.HasKey(key);
        /// <summary>PlayerPrefs 위임.</summary>
        public int GetInt(string key, int def) => PlayerPrefs.GetInt(key, def);
        /// <summary>PlayerPrefs 위임.</summary>
        public float GetFloat(string key, float def) => PlayerPrefs.GetFloat(key, def);
        /// <summary>PlayerPrefs 위임.</summary>
        public string GetString(string key, string def) => PlayerPrefs.GetString(key, def);
        /// <summary>PlayerPrefs 위임.</summary>
        public void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
        /// <summary>PlayerPrefs.Save — 삭제를 즉시 디스크에 반영.</summary>
        public void Flush() => PlayerPrefs.Save();
    }
}
