using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.Localize
{
    /// <summary>저장된 UI 언어로 Loc를 맞춘다(스펙 2026-09-15 ui-i18n §4-3). 멱등 — 인트로 시작·설정 로드마다 불린다.
    /// 첫 실행(미정)이면 OS 언어로 정해 저장한다. 영어 표를 못 읽으면 경고 후 한국어로 표시한다.</summary>
    public static class LocBootstrap
    {
        public const string TableResource = "Localization/en";

        public static void Sync()
        {
            SettingsService.EnsureInitialized();
            var cur = SettingsService.Current;
            if (cur == null) return;
            bool osKorean = Application.systemLanguage == SystemLanguage.Korean;
            string lang = UiLanguageModel.Resolve(cur.misc.uiLanguage, osKorean);
            if (UiLanguageModel.NeedsPersist(cur.misc.uiLanguage))
            {
                cur.misc.uiLanguage = lang;
                SettingsService.Save();
            }
            if (lang == Loc.Language) return;
            string json = null;
            if (lang == Loc.English)
            {
                var asset = Resources.Load<TextAsset>(TableResource);
                json = asset != null ? asset.text : null;
            }
            if (!Loc.Init(lang, json))
                Debug.LogWarning("[Loc] 영어 표(Resources/" + TableResource + ".json)를 읽지 못함 — 한국어로 표시");
        }
    }
}
