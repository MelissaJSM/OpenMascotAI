// ──────────────────────────────────────────────────────────────────────────────
// GUI/Localize/LocBootstrap.cs
// 저장된 UI 언어(settings.misc.uiLanguage)를 Loc 런타임에 맞추는 부트스트랩. GameManager.Awake·인트로 시작·설정 저장
// (SaveController)에서 Sync를 부른다. 영어면 Resources/Localization/en.json을 읽어 Loc.Init에 넘긴다.
// 명령행 -uilang ko|en이 있으면 그 실행에서만 그 언어로 보인다(저장 안 함 — 검사·촬영용, Settings/UiDebugArgs, 스펙 2026-10-16 character-app-ui §10-1).
// EN: Syncs the persisted UI language into the Loc runtime (idempotent); resolves the first-run language from the
//     OS, loads the English table from Resources, and falls back to Korean with a warning if it cannot be read.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.Localize
{
    /// <summary>저장된 UI 언어로 Loc를 맞춘다(스펙 2026-09-15 ui-i18n §4-3). 멱등 — 인트로 시작·설정 로드·GameManager.Awake마다 불린다.
    /// 첫 실행(미정)이면 OS 언어로 정해 저장한다. 영어 표를 못 읽으면 경고 후 한국어로 표시한다.</summary>
    public static class LocBootstrap
    {
        /// <summary>영어 번역표의 Resources 경로(확장자 없음) — Assets/Resources/Localization/en.json.</summary>
        public const string TableResource = "Localization/en";

        // 표 로드에 실패한 언어 — 같은 언어로 다시 불려도 재로드·재경고하지 않는다(저장 언어가 바뀌면 다시 시도).
        static string s_failedLanguage;

        /// <summary>설정 → Loc 동기화(멱등). 미정이면 OS 언어로 정해 저장(폴백 기동 세션은 저장 생략), 이미 같은 언어면 즉시 반환,
        /// 영어면 표를 읽어 Loc.Init — 실패 시 한국어 유지·1회 경고. 메인 스레드에서 부른다(Resources.Load).</summary>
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
                // 자동 저장 — settings.json을 못 읽어 메모리 기본값으로 기동한 세션이면 SaveAuto가 건너뛴다(실파일을 기본값으로 덮지 않게, D22).
                SettingsService.SaveAuto();
            }
            // 검사·촬영용 -uilang ko|en — 그 실행에서만(위의 첫 실행 저장은 OS 언어 그대로라 이 값이 저장되지 않는다)
            var forced = UiDebugArgs.Language(System.Environment.GetCommandLineArgs());
            if (forced != null) lang = forced;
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
