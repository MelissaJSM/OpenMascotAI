// ──────────────────────────────────────────────────────────────────────────────
// Settings/GeneralTabModel.cs
// 설정 창 '일반' 탭의 순수 쪽(스펙 2026-10-16 character-app-ui §3-6, 캐릭터 앱 C4c) — 런타임이 붙이는 안내 줄 둘(리얼톡 카드 첫 설명·'내 감정' 카드 안내),
// 리얼톡 '화면 읽는 해상도' 드롭다운의 자리 ↔ 저장값(선택지 글은 씬에 굽는 쉬운 말 낮음·보통·높음·최고 — 저장값은 옛 영어 이름 Low·Medium·High·Ultra 그대로,
// Windows/Watchers/DesktopObserver가 그 이름을 UISettingEnums.RealtimePixelEnums로 읽는다), '화면 보는 간격' 값 글("10초" — 옛 "10.0s").
// 쓰는 곳: GUI/SettingsUi/GeneralTabLines(안내 줄 둘)·GUI/SettingsUi/SettingsBindingInstaller(해상도 드롭다운·간격 값 글).
// EN: Pure side of the General tab — the two runtime hint lines, the RealTalk capture-resolution option index ↔ stored value mapping
//     (labels are baked in plain words, stored values keep the old English names) and the interval label.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>'일반' 탭 문구와 리얼톡 세부 칸의 값 규칙(순수 — EditMode GeneralTabModelTests).</summary>
    public static class GeneralTabModel
    {
        /// <summary>리얼톡 카드 머리 아래 첫 설명(공통 §5-2 — 처음 나오는 고유 기능 이름에 한 줄 설명, 켜고 끄는 곳은 트레이 메뉴).</summary>
        public const string RealTalkIntro = "화면을 보고 먼저 말을 걸어요. 켜고 끄기는 트레이 메뉴 '리얼톡'에서 해요.";   // loc-key
        /// <summary>'내 감정' 카드(고급)의 안내 — 실제 동작 그대로(서버는 감정을 읽지 않고 늘 '보통'으로 보낸다, 스펙 §15).</summary>
        public const string EmotionHint = "켜면 대화 모델에 내 감정 상태를 함께 보내요. 지금은 감정을 읽지 않고 늘 '보통'으로 보내요.";   // loc-key

        /// <summary>'화면 읽는 해상도' 저장값(desktop.realTalkPixel) — 드롭다운 자리 순서. UISettingEnums.RealtimePixelEnums 이름과 같다.</summary>
        public static readonly string[] PixelValues = { "Low", "Medium", "High", "Ultra" };
        /// <summary>모르는 저장값일 때의 자리 — "High"(AppSettings 기본값, 정규화가 Low·Medium을 High로 올린다).</summary>
        public const int DefaultPixelIndex = 2;

        /// <summary>저장값 → 드롭다운 자리(대소문자 무시). 모르는 값·null이면 DefaultPixelIndex.</summary>
        public static int PixelIndexOf(string value)
        {
            for (int i = 0; i < PixelValues.Length; i++)
                if (string.Equals(PixelValues[i], value, StringComparison.OrdinalIgnoreCase)) return i;
            return DefaultPixelIndex;
        }

        /// <summary>드롭다운 자리 → 저장값. 범위 밖이면 기본값("High").</summary>
        public static string PixelValueAt(int index)
            => index >= 0 && index < PixelValues.Length ? PixelValues[index] : PixelValues[DefaultPixelIndex];

        /// <summary>'화면 보는 간격' 값 글 — 초를 반올림한 정수 + 단위("10초", 영어 "10 sec"). 옛 "10.0s"(스펙 §5-1 — 숫자에는 단위).</summary>
        public static string IntervalLabel(float seconds)
            => Loc.F("{0}초", (int)Math.Round(seconds, MidpointRounding.AwayFromZero));
    }
}
