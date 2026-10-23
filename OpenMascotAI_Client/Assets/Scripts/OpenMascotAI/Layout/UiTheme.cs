// ──────────────────────────────────────────────────────────────────────────────
// Layout/UiTheme.cs
// 크롬 UI 디자인 토큰(색·폰트 크기·모서리·애니메이션 시간·도킹 간격)의 단일 출처.
// Editor 베이커(CharacterUiBaker 등)가 씬/프리팹에 굽고, 런타임(StatusLightPalette·EmotionCardPalette·DebugTabModel 등)이 직접 읽는다.
// EN: Single source of design tokens for the chrome UI — colours, font scale, radii, animation timings and
//     dock spacing. Baked into scenes/prefabs by the editor bakers and read directly by runtime widgets.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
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
        /// <summary>액센트 버튼 눌림 색(Accent보다 어둡게).</summary>
        public static readonly Color AccentPressed  = new(0.404f, 0.290f, 0.878f, 1f);
        public static readonly Color TextPrimary    = new(0.910f, 0.918f, 0.949f, 1f);    // #E8EAF2
        public static readonly Color TextSecondary  = new(0.545f, 0.565f, 0.659f, 1f);    // #8B90A8
        public static readonly Color Danger         = new(1f, 0.373f, 0.341f, 1f);        // #FF5F57
        public static readonly Color Warning        = new(1f, 0.706f, 0.302f, 1f);        // #FFB44D — 주의(거부·보류)
        public static readonly Color TrackOff       = new(0.290f, 0.302f, 0.369f, 1f);    // #4A4D5E
        // 구 값은 흰색 알파 0.04(배경 위 오버레이 틴트)였으나, 반투명이 겹쳐 뒤가 비쳤다.
        // Background 위에 흰 4%를 합성한 결과를 불투명 단색으로 굳힌 값 (6차 F5).
        public static readonly Color TitleBar       = new(0.146f, 0.153f, 0.183f, 1f);    // #252730

        // 감정 카드 테두리 — 감정별 색 강조(스펙 2026-09-16 §4). Warning·Danger와 값이 겹쳐도
        // 별도 토큰으로 둔다: 의미(주의/오류)와 용도(감정)가 달라 한쪽만 바꾸는 일이 생긴다.
        public static readonly Color EmotionIdle    = SurfaceBorder;                     // #3A3E52 평상
        public static readonly Color EmotionHappy   = new(1f,     0.706f, 0.302f, 1f);   // #FFB44D 기쁨
        public static readonly Color EmotionSad     = new(0.353f, 0.663f, 0.902f, 1f);   // #5AA9E6 슬픔
        public static readonly Color EmotionAngry   = new(1f,     0.373f, 0.341f, 1f);   // #FF5F57 화남
        public static readonly Color EmotionLoading = Accent;                            // #7C5CFF 생각중

        /// <summary>
        /// 위험한 동작 버튼(지우기·삭제 — 공통 설계 §6-2 "그 버튼은 빨간색") 글자 색 — 누를 수 있을 때만 위험색, 꺼졌으면 흐린 색. 꺼진 빨간 버튼은
        /// 눌릴 것처럼 보였다(소리·마이크 탭 [지우기] — C4b 검토 후속 M5, 캐릭터 앱 C6).
        /// </summary>
        public static Color DangerLabel(bool interactable) => interactable ? Danger : TextSecondary;

        /// <summary>
        /// 스위치 트랙 색 — 누를 수 있으면 켜짐 Accent·꺼짐 TrackOff, 잠겼으면(위 스위치가 꺼져 하위 칸이 잠김 — 자비스 묻기 세부·파일 색인) 그 색을 판 색(Surface) 쪽으로
        /// SwitchDimMix만큼 섞어 흐리게 한다(불투명 그대로). 글만 회색이고 스위치는 진한 채라 눌릴 것처럼 보였다(C4cd 계획 확인 — 캐릭터 앱 C9). 그리는 쪽은 ToggleSwitchVisual.
        /// </summary>
        public static Color SwitchTrack(bool on, bool interactable)
        {
            var color = on ? Accent : TrackOff;
            return interactable ? color : Color.Lerp(color, Surface, SwitchDimMix);
        }

        /// <summary>스위치 노브 색 — 누를 수 있으면 흰색(씬에 구운 색), 잠겼으면 흐린 글 색.</summary>
        public static Color SwitchKnob(bool interactable) => interactable ? Color.white : TextSecondary;

        /// <summary>잠긴 스위치 트랙을 판 색 쪽으로 섞는 비율(0 = 그대로, 1 = 판 색).</summary>
        public const float SwitchDimMix = 0.6f;

        /// <summary>
        /// 창 안 가운데 확인 카드(설정 창 '저장하지 않고 닫을까요?'·'언어 바꾸기')가 떠 있는 동안 창 전체를 덮는 딤 — 뒤 글이 거의 보이지 않게 어둡게(캐릭터 앱 C9 —
        /// C5C6 캡처: 씬 값 0.55에서는 카드 가장자리 너머로 칸 이름 첫 글자·'설정 초기화' 머리가 비쳐 카드가 반투명처럼 보였다). 그리는 쪽은 SettingsSaveStatusView.
        /// </summary>
        public static readonly Color ModalDim = new(0f, 0f, 0f, 0.8f);

        // 타이포 — 크롬 UI 공통 스케일. 예외: 말풍선 응답 텍스트(talkingFontSize 사용자 설정
        // 8~72pt)·자막(SubTitle)·인트로 씬(전체 화면 자체 스케일)·TalkingPanel/TextInput 글리프.
        // 2차 조정(2026-08-31 실측 피드백): 팝업이 저밀도로 보여 다이얼로그 계열을 키우고
        // 타이틀바를 본문과 같은 18로 올려 돋보이게 했다. 드롭다운 캡션은 행 라벨과 같은 크기.
        // 3차 메뉴별 재조정(2026-09-04): FHD에서 13pt 묶음(카드 헤더·인라인 버튼·내비·컨텍스트 메뉴)이
        // 작다는 피드백 — FontSmall 13→15. 채팅 로그·가이드의 리터럴(10~13)도 토큰으로 편입
        // (본문 16 / 이름·시각·캡션 13 = FontCaption 신설). 역할: 16 "읽는 텍스트", 15 "조작 텍스트", 13 "메타".
        public const float FontHeading = 24f; // 다이얼로그·잠금 제목, 구역 제목, 대형 오버레이 글리프
        public const float FontDialog  = 20f; // 다이얼로그 본문·안내문
        public const float FontBody    = 18f; // 행 라벨·값·드롭다운 캡션/항목·본문 안내
        public const float FontTitle   = 18f; // 창 타이틀바·페이지 헤드
        public const float FontMedium  = 16f; // 입력칸·다이얼로그 버튼·채팅 말풍선 본문·밀집 리스트(MotionRow)·로그·보조 설명
        public const float FontSmall   = 15f; // 카드 헤더·인라인 버튼·힌트·내비 레일·닫기 X·컨텍스트 메뉴·툴바·가이드 본문/링크
        public const float FontCaption = 13f; // 보조 메타 — 채팅 이름·시각, 가이드 이미지 캡션

        // 형태
        /// <summary>창 모서리 반경(px).</summary>
        public const float WindowCornerRadius  = 12f;
        /// <summary>버튼·입력칸 등 컨트롤 모서리 반경(px).</summary>
        public const float ControlCornerRadius = 6f;
        /// <summary>창 타이틀바 높이(px).</summary>
        public const float TitleBarHeight      = 40f;
        /// <summary>창 그림자 번짐 크기(px).</summary>
        public const float ShadowSize          = 24f;

        // 애니메이션
        /// <summary>창 등장 애니메이션 길이(초) — WindowAnimator.</summary>
        public const float WindowShowDuration = 0.15f;
        /// <summary>창 퇴장 애니메이션 길이(초).</summary>
        public const float WindowHideDuration = 0.12f;
        /// <summary>등장 시작·퇴장 끝 배율 — 살짝 작은 상태에서 커지며 나타난다.</summary>
        public const float WindowPopScale     = 0.96f;

        /// <summary>잠금 화면 페이드 — 인트로 전환과 같은 느긋한 0.3s (일반 창 0.15s와 구분).</summary>
        public const float LockFadeDuration = 0.3f;

        // 상태등 도킹
        /// <summary>상태등 도킹 — 작업 영역 모서리 여백(px).</summary>
        public const float DockMargin  = 12f;
        /// <summary>상태등 사이 간격(px).</summary>
        public const float DockSpacing = 6f;
    }
}
