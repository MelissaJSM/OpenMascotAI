// ──────────────────────────────────────────────────────────────────────────────
// Layout/NavRailMetrics.cs
// 설정 창 왼쪽 메뉴(NavRail) 세로 치수의 단일 출처(스펙 2026-10-16 character-app-ui §2-3) — 탭 버튼 높이·간격·구분선·위 여백과 메뉴 맨 아래
// '고급 설정 보기' 스위치 줄. 탭 순서 베이커(Editor/SettingTabOrderBaker — 버튼 높이·간격을 굽고 최소 창에서 세로 예산을 SelfCheck)와 런타임
// 스위치(GUI/SettingsUi/AdvancedViewSwitch — 레일 아래쪽에 붙인다)가 같은 상수를 본다. 14탭일 때는 메뉴만으로 최소 창 레일(520px)을 거의
// 채워(구분선 9px 때 필요 515) 스위치 자리가 없었다 — 11탭으로 줄인 것이 스위치 자리의 전제다(EditMode NavRailMetricsTests가 두 경우를 고정한다).
// 2026-11-18 구분선 9 → 17px(묶음 사이 여백) — 11탭 + 스위치 줄 필요 480 → 512px.
// EN: Single source of the settings nav rail's vertical metrics — tab button height, spacing, dividers, insets and the
//     "Show advanced" switch row at the bottom; shared by SettingTabOrderBaker (bake + budget check) and AdvancedViewSwitch.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Layout
{
    /// <summary>설정 창 왼쪽 메뉴의 세로 치수(px)와 세로 예산 계산(순수, EditMode NavRailMetricsTests).</summary>
    public static class NavRailMetrics
    {
        /// <summary>탭 버튼 높이 — 라벨(UiTheme.FontSmall)에 넉넉하다.</summary>
        public const float ButtonHeight = 30f;
        /// <summary>메뉴 세로 레이아웃 간격.</summary>
        public const float Spacing = 3f;
        /// <summary>
        /// 묶음 경계 구분선 항목 높이(가운데 1px 선 + 위아래 여백 8px). 9px(위아래 4px)일 때는 묶음 사이(3 + 9 + 3 = 15px)가 탭 사이(3px)보다
        /// 조금 넓을 뿐이라 묶음이 잘 안 보였다(2026-11-18 사용자 요청: 분류마다 빈 공간 — 관리 패널 사이드바와 함께). 17px면 11탭 + 스위치 줄이
        /// 최소 창 레일(520px)에 512px로 들어간다(19px가 상한 — NavRailMetricsTests).
        /// </summary>
        public const float DividerHeight = 17f;
        /// <summary>메뉴 위 여백 — 씬의 NavButtons anchoredPosition.y(-8)와 같아야 한다(베이커 SelfCheck).</summary>
        public const float TopInset = 8f;
        /// <summary>메뉴 좌우 여백 — 씬의 NavButtons sizeDelta.x(-16)의 절반과 같아야 한다(베이커 SelfCheck). 스위치 줄도 같은 여백을 쓴다.</summary>
        public const float SideInset = 8f;
        /// <summary>'고급 설정 보기' 스위치 줄 높이 — 레일 폭이 좁아 라벨이 두 줄까지 감길 수 있다.</summary>
        public const float SwitchHeight = 44f;
        /// <summary>스위치 줄 아래 여백(레일 맨 아래에서).</summary>
        public const float SwitchBottomInset = 12f;
        /// <summary>마지막 탭과 스위치 줄 사이에 남겨 둘 최소 간격.</summary>
        public const float SwitchGap = 8f;

        /// <summary>탭 tabs개·구분선 dividers개의 메뉴 높이 — 버튼 + 구분선 + 그 사이 간격(자식 수 − 1).</summary>
        public static float ButtonsHeight(int tabs, int dividers)
        {
            int children = Math.Max(0, tabs) + Math.Max(0, dividers);
            return Math.Max(0, tabs) * ButtonHeight + Math.Max(0, dividers) * DividerHeight + Math.Max(0, children - 1) * Spacing;
        }

        /// <summary>레일에 필요한 높이 — 위 여백 + 메뉴 + 간격 + 스위치 줄 + 아래 여백. 최소 창의 레일 높이 이하여야 한다.</summary>
        public static float RequiredRailHeight(int tabs, int dividers)
            => TopInset + ButtonsHeight(tabs, dividers) + SwitchGap + SwitchHeight + SwitchBottomInset;
    }
}
