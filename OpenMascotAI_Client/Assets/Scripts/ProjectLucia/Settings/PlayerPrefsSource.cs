using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>ILegacySource의 실제 PlayerPrefs 구현 (마이그레이션 전용).</summary>
    public sealed class PlayerPrefsSource : ILegacySource
    {
        public bool HasKey(string key) => PlayerPrefs.HasKey(key);
        public int GetInt(string key, int def) => PlayerPrefs.GetInt(key, def);
        public float GetFloat(string key, float def) => PlayerPrefs.GetFloat(key, def);
        public string GetString(string key, string def) => PlayerPrefs.GetString(key, def);
        public void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
        public void Flush() => PlayerPrefs.Save();
    }
}
