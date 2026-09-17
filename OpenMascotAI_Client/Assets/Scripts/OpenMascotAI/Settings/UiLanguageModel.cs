// ──────────────────────────────────────────────────────────────────────────────
// Settings/UiLanguageModel.cs
// UI 언어 저장값("ko"/"en"/"")의 해석·첫 실행 저장 판정·드롭다운 인덱스 변환 — 순수.
// GUI/Localize/LocBootstrap.Sync(부팅 해석)·SettingsBindingInstaller(드롭다운)·AppSettings.UpgradeSchema(v5)가 쓴다.
// EN: Pure rules for the UI-language setting — resolve saved value vs OS language, first-run persistence,
//     dropdown index mapping. Used by LocBootstrap and the settings dropdown.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Settings
{
    /// <summary>UI 언어 저장값 규칙(스펙 2026-09-15 ui-i18n §4-3) — 순수 로직.
    /// 저장값은 "ko"·"en"·""(미정). 미정이면 OS 언어로 정해 저장한다(LocBootstrap.Sync). 알 수 없는 값(수동 편집)은 한국어.</summary>
    public static class UiLanguageModel
    {
        /// <summary>저장값 — 한국어.</summary>
        public const string Korean = "ko";
        /// <summary>저장값 — 영어.</summary>
        public const string English = "en";

        /// <summary>실제 쓸 언어 — 저장값이 유효하면 그대로, 미정("")이면 OS 언어, 그 밖의 값은 한국어.</summary>
        public static string Resolve(string saved, bool osIsKorean)
        {
            if (saved == Korean || saved == English) return saved;
            if (string.IsNullOrEmpty(saved)) return osIsKorean ? Korean : English;
            return Korean;
        }

        /// <summary>첫 실행(미정)이면 true — 정한 값을 저장해 이후 OS 언어가 바뀌어도 고정한다.</summary>
        public static bool NeedsPersist(string saved) => string.IsNullOrEmpty(saved);

        /// <summary>설정창 드롭다운 인덱스 — 0 한국어, 1 English(옵션 순서는 SettingsBindingInstaller).</summary>
        public static int IndexOf(string saved) => saved == English ? 1 : 0;

        /// <summary>드롭다운 인덱스 → 저장값.</summary>
        public static string FromIndex(int index) => index == 1 ? English : Korean;
    }
}
