// ──────────────────────────────────────────────────────────────────────────────
// Settings/FrameLimitMigrationRules.cs
// 업데이트 전 저사양 프리셋 사용자의 저장 프레임 제한 일회 이관 판정(G18 사용자 확인, K11) — 순수 로직.
// K4가 VeryLow·Low·Medium의 수직 동기를 끄고 프레임 제한을 따르게 바꿔, 옛 기본값(0.3 = 111fps)이 저장된 기존 사용자는 업데이트 뒤
// 수직 동기 없이 111fps로 돌아 부하가 늘었다. 그 경우만 프리셋을 고를 때와 같은 값(30·45·60fps)으로 한 번 옮긴다.
// SettingsService.MigrateLegacyFrameLimit가 부팅 이음매(SaveController.EnsureSettingsLoaded)에서 부르고, 표식은 GraphicsSettings.frameLimitMigrated.
// EN: Pure one-time rule for the saved frame cap of users who were on VeryLow/Low/Medium before the update — K4 turned VSync off
//     for those presets, so the old 0.3 default (111fps) became the real cap. Only that case moves to the preset's suggested fps,
//     once; new installs, High and above, Custom and values the user changed stay as they are. A marker records that it ran.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEngine;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 저장 프레임 제한 일회 이관의 판정. 표식(GraphicsSettings.frameLimitMigrated)은 "이 설정 파일은 판정을 마쳤다"는 뜻이라
    /// 옮기지 않는 경우(새 설치·High 이상·Custom·직접 바꾼 값)에도 첫 판정 때 세운다 — 뒤에 사용자가 같은 값(111fps)을 골라도 다시 건드리지 않는다.
    /// 대상인데 프리셋 권장 fps를 모르면(라이브러리 없음) 표식 없이 미룬다(다음 기동에 다시 본다).
    /// </summary>
    public static class FrameLimitMigrationRules
    {
        /// <summary>K4 전 AppSettings.graphics.frameLimit 기본값 — 0.3 = 111fps(GraphicsRules.TargetFps). 업데이트 전 파일에 남아 있는 값.</summary>
        public const float LegacyDefaultFrameLimit01 = 0.3f;
        /// <summary>옛 기본값과 같다고 볼 오차 — JsonUtility 왕복(17자리)은 0.3f를 정확히 되돌리므로, 슬라이더를 움직인 값과 섞이지 않을 만큼 작게 둔다.</summary>
        public const float LegacyDefaultTolerance = 1e-5f;
        /// <summary>이관 대상 프리셋의 마지막 id — VeryLow 0·Low 1·Medium 2(K4가 수직 동기를 끈 프리셋). High 3 이상은 K4 전에도 수직 동기가 없어 111fps 그대로였다.</summary>
        public const int LastLowPresetId = 2;

        /// <summary>판정 결과.</summary>
        public enum Outcome
        {
            /// <summary>할 일 없음 — 이미 판정했거나, 대상인데 프리셋 fps를 몰라 미룬다.</summary>
            None,
            /// <summary>값은 두고 표식만 세운다.</summary>
            MarkOnly,
            /// <summary>프리셋 fps로 옮기고 표식을 세운다.</summary>
            Migrate,
        }

        /// <summary>presetId가 이관 대상(VeryLow·Low·Medium)인가.</summary>
        public static bool IsLowPreset(int presetId) => presetId >= 0 && presetId <= LastLowPresetId;

        /// <summary>저장값이 옛 기본값(0.3)인가. NaN은 아니다.</summary>
        public static bool IsLegacyDefault(float frameLimit01)
            => Mathf.Abs(frameLimit01 - LegacyDefaultFrameLimit01) <= LegacyDefaultTolerance;

        /// <summary>
        /// 판정 — 이미 판정함 → None. 새 설치·대상 아닌 프리셋(High 이상·Custom)·옛 기본값이 아닌 값(사용자가 바꿈) → MarkOnly.
        /// 대상인데 권장 fps가 0 이하(모름) → None(미룸). 나머지 → Migrate.
        /// </summary>
        public static Outcome Decide(bool alreadyMigrated, bool newInstall, int presetId, float frameLimit01, int suggestedFps)
        {
            if (alreadyMigrated) return Outcome.None;
            if (newInstall || !IsLowPreset(presetId) || !IsLegacyDefault(frameLimit01)) return Outcome.MarkOnly;
            return suggestedFps > 0 ? Outcome.Migrate : Outcome.None;
        }

        /// <summary>
        /// gfx에 판정을 적용한다 — Migrate면 frameLimit를 프리셋을 고를 때와 같은 값(GraphicsRules.FrameLimitOnPresetPick)으로 옮기고 표식,
        /// MarkOnly면 표식만. suggestedFpsOf = presetId → 권장 fps(GraphicsPresetLibrary.SuggestedFpsOf), null이면 모름. 바꾼 것이 있으면 true(저장할 것).
        /// </summary>
        public static bool Apply(GraphicsSettings gfx, bool newInstall, Func<int, int> suggestedFpsOf)
        {
            if (gfx == null) return false;
            int fps = suggestedFpsOf != null && IsLowPreset(gfx.presetId) ? suggestedFpsOf(gfx.presetId) : 0;
            switch (Decide(gfx.frameLimitMigrated, newInstall, gfx.presetId, gfx.frameLimit, fps))
            {
                case Outcome.Migrate:
                    gfx.frameLimit = GraphicsRules.FrameLimitOnPresetPick(fps, gfx.frameLimit);
                    gfx.frameLimitMigrated = true;
                    return true;
                case Outcome.MarkOnly:
                    gfx.frameLimitMigrated = true;
                    return true;
                default:
                    return false;
            }
        }
    }
}
