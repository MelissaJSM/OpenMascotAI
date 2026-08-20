using UnityEngine;

namespace ProjectLucia.Layout
{
    /// <summary>디자인 토큰 단일 출처 — 다크 커스텀(C안). 액센트 교체는 Accent 하나만 수정.</summary>
    public static class UiTheme
    {
        // 색상
        // 불투명 — 반투명(구 알파 0.96)이면 창 뒤 캐릭터·바탕화면이 비쳐 보인다는
        // 실빌드 피드백(6차 F5). 씬에 구워진 색도 같은 값으로 치환됨.
        public static readonly Color Background     = new(0.110f, 0.118f, 0.149f, 1f);    // #1C1E26
        public static readonly Color Surface        = new(0.149f, 0.161f, 0.224f, 1f);    // #262939
        public static readonly Color SurfaceBorder  = new(0.227f, 0.243f, 0.322f, 1f);    // #3A3E52
        public static readonly Color Accent         = new(0.486f, 0.361f, 1f, 1f);        // #7C5CFF
        public static readonly Color AccentPressed  = new(0.404f, 0.290f, 0.878f, 1f);
        public static readonly Color TextPrimary    = new(0.910f, 0.918f, 0.949f, 1f);    // #E8EAF2
        public static readonly Color TextSecondary  = new(0.545f, 0.565f, 0.659f, 1f);    // #8B90A8
        public static readonly Color Danger         = new(1f, 0.373f, 0.341f, 1f);        // #FF5F57
        public static readonly Color TrackOff       = new(0.290f, 0.302f, 0.369f, 1f);    // #4A4D5E
        // 구 값은 흰색 알파 0.04(배경 위 오버레이 틴트)였으나, 반투명이 겹쳐 뒤가 비쳤다.
        // Background 위에 흰 4%를 합성한 결과를 불투명 단색으로 굳힌 값 (6차 F5).
        public static readonly Color TitleBar       = new(0.146f, 0.153f, 0.183f, 1f);    // #252730

        // 형태
        public const float WindowCornerRadius  = 12f;
        public const float ControlCornerRadius = 6f;
        public const float TitleBarHeight      = 40f;
        public const float ShadowSize          = 24f;

        // 애니메이션
        public const float WindowShowDuration = 0.15f;
        public const float WindowHideDuration = 0.12f;
        public const float WindowPopScale     = 0.96f;

        /// <summary>잠금 화면 페이드 — 인트로 전환과 같은 느긋한 0.3s (일반 창 0.15s와 구분).</summary>
        public const float LockFadeDuration = 0.3f;

        // 상태등 도킹
        public const float DockMargin  = 12f;
        public const float DockSpacing = 6f;
    }
}
