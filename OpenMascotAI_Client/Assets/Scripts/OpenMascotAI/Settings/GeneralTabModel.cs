// ──────────────────────────────────────────────────────────────────────────────
// Settings/GeneralTabModel.cs
// 설정 창 '일반' 탭의 순수 쪽(스펙 2026-10-16 character-app-ui §3-6, 캐릭터 앱 C4c) — 런타임이 붙이는 안내 줄 둘(리얼톡 카드 첫 설명·'내 감정' 카드 안내),
// 리얼톡 '화면 읽는 해상도' 드롭다운의 자리 ↔ 저장값(선택지 글은 씬에 굽는 쉬운 말 낮음·보통·높음·최고 — 저장값은 옛 영어 이름 Low·Medium·High·Ultra 그대로)과
// 저장값 → 캡처 축소 이미지의 세로 픽셀(PixelHeightOf — 드롭다운과 같은 해석 규칙 하나: 캐릭터 앱 C9, C4cd 검토 후속 M5 — 전에는 DesktopObserver가 따로
// Enum.TryParse로 읽어 대소문자·숫자 글을 다르게 받았다), '화면 보는 간격' 값 글("10초" — 옛 "10.0s").
// 쓰는 곳: GUI/SettingsUi/GeneralTabLines(안내 줄 둘)·GUI/SettingsUi/SettingsBindingInstaller(해상도 드롭다운·간격 값 글)·Windows/Watchers/DesktopObserver(세로 픽셀).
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

        /// <summary>
        /// '알림 읽어 주기' 카드 머리 아래 첫 설명(점검 2026-11-17 CU-16 — 기본 보기에는 고르기 한 줄뿐이라 무엇을 하는 카드인지 나오지 않았다. 카드의 옛 안내 줄
        /// NotiHint는 고급 칸(앱 목록 적는 법)의 설명이라 고급에 그대로 둔다).
        /// </summary>
        public const string NotificationIntro = "Windows나 카카오톡에 알림이 오면 캐릭터가 읽어 줘요. 앱을 골라 듣거나 빼는 칸은 '고급 설정 보기'를 켜면 나와요.";   // loc-key

        // 캐릭터 탭 '반응' 카드의 스위치 셋 아래 한 줄 설명(점검 2026-11-17 CU-06 — 스위치만 있고 무엇을 켜고 끄는지 나오지 않았다). 일반 탭 줄과 같은 런타임 안내 줄이라 여기 둔다.
        /// <summary>'대기 모션' 스위치 아래.</summary>
        public const string IdleMotionHint = "가만히 있을 때 가끔 스스로 움직여요.";   // loc-key
        /// <summary>'터치 모션' 스위치 아래.</summary>
        public const string TouchMotionHint = "캐릭터를 누르면 반응해요.";   // loc-key
        /// <summary>'감정 카드' 스위치 아래.</summary>
        public const string EmotionCardHint = "대답할 때 캐릭터 옆에 지금 감정을 그림으로 보여 줘요.";   // loc-key

        /// <summary>'화면 읽는 해상도' 저장값(desktop.realTalkPixel) — 드롭다운 자리 순서.</summary>
        public static readonly string[] PixelValues = { "Low", "Medium", "High", "Ultra" };
        /// <summary>그 자리의 캡처 축소 이미지 세로 픽셀(PixelValues와 같은 순서 — Low 180은 글자를 읽지 못하는 수준, 스펙 2026-09-08 §7).</summary>
        public static readonly int[] PixelHeights = { 180, 360, 720, 1080 };
        /// <summary>
        /// 모르는 저장값일 때의 자리 — "High"(AppSettings 기본값). 옛 저장 파일의 Low·Medium은 설정 파일 v4 올림 때 한 번 High로 올렸고(AppSettings.UpgradeSchema·
        /// 옛 레지스트리 이전 LegacyMigration) 그 뒤 사용자가 다시 고른 Low·Medium은 그대로 둔다(C4cd 검토 후속 M7 — 옛 주석은 '정규화가 늘 올린다'고 잘못 적었다).
        /// </summary>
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

        /// <summary>저장값 → 캡처 축소 이미지의 세로 픽셀 — 드롭다운과 같은 해석(PixelIndexOf: 대소문자 무시, 모르는 값·null이면 "High" 720). DesktopObserver가 쓴다.</summary>
        public static int PixelHeightOf(string value) => PixelHeights[PixelIndexOf(value)];

        /// <summary>'화면 보는 간격' 값 글 — 초를 반올림한 정수 + 단위("10초", 영어 "10 sec"). 옛 "10.0s"(스펙 §5-1 — 숫자에는 단위).</summary>
        public static string IntervalLabel(float seconds)
            => Loc.F("{0}초", (int)Math.Round(seconds, MidpointRounding.AwayFromZero));
    }
}
