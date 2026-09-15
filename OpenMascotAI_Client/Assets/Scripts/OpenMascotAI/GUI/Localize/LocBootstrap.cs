using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.Localize
{
    /// <summary>저장된 UI 언어로 Loc를 맞춘다(스펙 2026-09-15 ui-i18n §4-3). 멱등 — 인트로 시작·설정 로드·GameManager.Awake마다 불린다.
    /// 첫 실행(미정)이면 OS 언어로 정해 저장한다. 영어 표를 못 읽으면 경고 후 한국어로 표시한다.</summary>
    public static class LocBootstrap
    {
        public const string TableResource = "Localization/en";

        // 표 로드에 실패한 언어 — 같은 언어로 다시 불려도 재로드·재경고하지 않는다(저장 언어가 바뀌면 다시 시도).
        static string s_failedLanguage;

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
                // settings.json을 못 읽어 메모리 기본값으로 기동한 세션이면 저장하지 않는다 — 실파일을 기본값으로 덮어 설정을 잃는다.
                if (!SettingsService.LoadedFromFallback) SettingsService.Save();
            }
            if (lang != s_failedLanguage) s_failedLanguage = null;   // 저장 언어가 바뀌었으면 실패 기억을 버리고 다시 시도
            if (lang == Loc.Language || lang == s_failedLanguage) return;
            string json = null;
            if (lang == Loc.English)
            {
                var asset = Resources.Load<TextAsset>(TableResource);
                json = asset != null ? asset.text : null;
            }
            if (!Loc.Init(lang, json))
            {
                s_failedLanguage = lang;
                Debug.LogWarning("[Loc] 영어 표(Resources/" + TableResource + ".json)를 읽지 못함 — 한국어로 표시");
            }
        }
    }
}
