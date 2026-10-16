// ──────────────────────────────────────────────────────────────────────────────
// GUI/UISettingEnums.cs
// 씬 위젯 배열(InputHandler.Inputs·DropdownManager.Dropdowns·SideBarManager.Scrollbars·TextManager.Texts·
// ToggleManager·PanelManager.Panels/Tabs)의 인덱스 계약 enum 모음 + 값 enum 몇 종. 값은 씬 리스트 순번과
// 결합돼 있어 명시적 숫자를 유지하며, 삭제된 항목은 결번으로 남긴다(뒤 인덱스가 밀리지 않게).
// EN: Index contracts for the scene-wired widget lists (inputs, dropdowns, scrollbars, texts, toggles,
//     panels, tabs) plus a few value enums. Numbers are explicit and retired slots stay as gaps
//     because they map 1:1 onto serialized scene arrays.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
// ReSharper disable InconsistentNaming

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// UI 요소 및 설정 관련 열거형(Enum)들을 관리하는 정적 클래스입니다.
    /// </summary>
    public static class UISettingEnums
    {
        #region UI Components (UI 컴포넌트 인덱스)

        /// <summary>
        /// InputField UI 요소들의 인덱스 정의
        /// </summary>
        public enum InputEnum
        {
            [Tooltip("기본 입력 필드")]
            InputField = 0,
            [Tooltip("서버 IP 입력 필드")]
            ServerIP = 1,
            [Tooltip("서버 포트 입력 필드")]
            ServerPort = 2,
            [Tooltip("MySQL IP 입력 필드")]
            SqlIP = 3,
            [Tooltip("데이터베이스 이름 입력 필드")]
            DatabaseName = 4,
            [Tooltip("MySQL 사용자 이름 입력 필드")]
            SqlUserName = 5,
            [Tooltip("MySQL 비밀번호 입력 필드")]
            SqlPassword = 6,
            [Tooltip("MySQL 포트 입력 필드")]
            SqlPort = 7,
            // 8번은 구 피드백 입력 필드 자리 — 피드백 기능 제거로 결번(inputs[8]은 null).
            // 모든 항목이 명시적 값을 갖고 있어 제거해도 뒤 항목 인덱스는 밀리지 않는다(씬 배열과 결합).
            [Tooltip("기존 비밀번호 입력 필드 (잠금 해제 등)")]
            OldPassword = 9,
            [Tooltip("새 비밀번호 입력 필드")]
            NewPassword = 10,
            [Tooltip("새 비밀번호 확인 입력 필드")]
            NewPasswordCheck = 11,
            [Tooltip("잠금 화면 비밀번호 입력 필드")]
            LockPasswordInput = 12,
            // 13번은 구 사용자 이름 입력 자리 — 유저 프로필 서버 이관으로 결번(inputs[13]은 null).
        }

        /// <summary>
        /// Dropdown UI 요소들의 인덱스 정의
        /// </summary>
        public enum DropDownEnum
        {
            // 그래픽 관련
            [Tooltip("그래픽 프리셋 선택")]
            PresetDropDown = 0,
            [Tooltip("안티앨리어싱 모드 선택")]
            AntiDropDown = 1,
            [Tooltip("MSAA 품질 선택")]
            MSAAQuality = 2,
            [Tooltip("SMAA 품질 선택")]
            SmaaQuality = 3,
            [Tooltip("이방성 필터링(Anisotropic Filtering) 수준 선택")]
            AnisotropicFiltering = 4,
            [Tooltip("밉맵(MipMap) 설정 선택")]
            MipMap = 5,
            [Tooltip("렌더링 경로(Rendering Path) 선택")]
            RenderingPath = 6,
            [Tooltip("수직 동기화(VSync) 설정 선택")]
            VSync = 7,
            
            // 음성 및 기타
            // 8번은 구 클라 전사 모델 드롭다운 자리 — 서버 ASR 전환으로 결번.
            // 모든 항목이 명시적 값을 갖고 있어 제거해도 뒤 항목 인덱스는 밀리지 않는다(씬 배열과 결합).
            [Tooltip("마이크 장치 선택")]
            MicDevice = 9,
            // 10번은 구 클라 전사 언어(기본 언어) 드롭다운 자리 — 서버 ASR 전환으로 결번.
            [Tooltip("리얼타임 픽셀 품질 선택")]
            RealtimePixel = 11,
            [Tooltip("아이콘 페이드 효과 설정")]
            IconFade = 12,
            [Tooltip("말풍선 텍스트 표시 설정")]
            BubbleText = 13,
            // 14번은 구 사용자 성별 드롭다운 자리 — 유저 프로필 서버 이관으로 결번(dropdowns[14]는 null).
            // 15번은 구 클라 전사 양자화 드롭다운 자리 — 서버 ASR 전환으로 결번.
            [Tooltip("알림 설정")]
            Notification = 16,
            [Tooltip("표시 모니터 선택")]
            TargetMonitor = 17,
            [Tooltip("리얼톡 발화 적극성(조용히/보통/적극적/말 안 함)")]
            SpeakLevel = 18,
            [Tooltip("리얼톡 캡처 디스플레이 선택")]
            CaptureMonitor = 19,
            [Tooltip("UI 언어(한국어/English)")]
            UiLanguage = 20,
            [Tooltip("창 배율(100/125/150%) — 설정·로그·매핑 창과 컨텍스트 메뉴(C15)")]
            WindowScale = 21,
        }

        /// <summary>
        /// Scrollbar UI 요소들의 인덱스 정의
        /// </summary>
        public enum ScrollbarEnum
        {
            [Tooltip("Live2D 모델 크기 조절")]
            Live2dSizeScrollbar = 0,
            
            // 그래픽 세부 설정
            [Tooltip("프레임 제한 설정")]
            FrameLimitScrollbar = 1,
            [Tooltip("Jitter Spread 설정")]
            JitterSpreadScrollbar = 2,
            [Tooltip("Stationary Blending 설정")]
            StaionaryBlendingScrollbar = 3,
            [Tooltip("Motion Blending 설정")]
            MotionBlendingScrollbar = 4,
            [Tooltip("선명도(Sharpness) 설정")]
            SharpnessScrollbar = 5,
            
            // UI 및 동작 설정
            [Tooltip("대화창 폰트 크기 조절")]
            TalkFontScrollbar = 6,
            [Tooltip("대기 모션 랜덤 최대 시간 간격")]
            IdleMotionRandomMax = 7,
            [Tooltip("대기 모션 랜덤 최소 시간 간격")]
            IdleMotionRandomMin = 8,
            [Tooltip("대기 모션 고정 시간 간격")]
            IdleMotionFixed = 9,
            
            // DesktopObserver (화면 캡처) 설정
            [Tooltip("최소 전송 간격 설정")]
            MinSendIntervalScrollbar = 10,

            // 11번은 구 화자 인식 유사도 임계값 슬라이더 자리 — 화자 등록 UI 제거로 결번.
        }

        /// <summary>
        /// Text UI 요소들의 인덱스 정의
        /// </summary>
        public enum TextsEnum
        {
            [Tooltip("응답 텍스트 표시")]
            ResponseText = 0,
            [Tooltip("서버 상태 표시")]
            ServerStatusText = 1,
            
            // 슬라이더 값 표시용 텍스트
            [Tooltip("프레임 제한 값 표시")]
            FrameLimitSidebarText = 2,
            [Tooltip("Jitter Spread 값 표시")]
            JitterSpreadSidebarText = 3,
            [Tooltip("Stationary Blending 값 표시")]
            StationaryBlendingSidebarText = 4,
            [Tooltip("Motion Blending 값 표시")]
            MotionBlendingSidebarText = 5,
            [Tooltip("선명도 값 표시")]
            SharpnessSidebarText = 6,
            
            [Tooltip("MySQL 상태 표시")]
            MySqlStatusText = 7,
            // 8~10번은 구 DebugCanvas 텍스트 자리 — 디버그 탭으로 대체되어 결번(texts[8..10]은 null).
            [Tooltip("(결번) 구 디버그 캔버스 마우스 좌표")]
            MouseCoordText = 8,
            [Tooltip("(결번) 구 디버그 캔버스 히트 결과")]
            HitText = 9,
            [Tooltip("(결번) 구 디버그 캔버스 상태 텍스트")]
            DebugText = 10,
            [Tooltip("Live2D 크기 값 표시")]
            L2dSizeText = 11,
            [Tooltip("폰트 크기 값 표시")]
            FontSizeText = 12,
            
            // 대기 모션 설정 값 표시
            [Tooltip("대기 모션 랜덤 최대 시간 값 표시")]
            IdleMotionRandomMax = 13,
            [Tooltip("대기 모션 랜덤 최소 시간 값 표시")]
            IdleMotionRandomMin = 14,
            [Tooltip("대기 모션 고정 시간 값 표시")]
            IdleMotionFixed = 15,
            
            // GPU 정보 표시
            // 16~18번은 구 GPU 매칭 화면(제목/안내/버튼) 자리 — 서버 ASR 전환으로 결번.
            // 모든 항목이 명시적 값이라 제거해도 뒤 인덱스는 밀리지 않는다(씬 배열과 결합).
            [Tooltip("감지된 GPU 이름")]
            GPUName = 19,
            [Tooltip("GPU 상태 정보")]
            GPUStatus = 20,
            [Tooltip("VRAM 정보")]
            GPUVram = 21,
            
            // DesktopObserver 설정 값 표시
            [Tooltip("최소 전송 간격 값 표시")]
            MinSendIntervalText = 22,

            // 23번은 구 화자 인식 유사도 임계값 표시 자리 — 화자 등록 UI 제거로 결번.
        }

        /// <summary>
        /// Toggle UI 요소들의 인덱스 정의
        /// </summary>
        public enum TogglesEnum
        {
            // 0번은 구 "키보드 입력" 토글 자리 — 입력창 표시 드롭다운의 "숨김"으로 합쳐 결번(씬 행은 SettingsLayoutBaker가 제거, toggles[0]은 null).
            [Tooltip("(결번) 구 키보드 입력 토글")]
            IsKeyboard = 0,
            // 1번은 구 디버그 모드 토글 자리 — 디버그 탭으로 대체되어 결번(씬 행은 DebugTabBaker가 제거, toggles[1]은 null).
            [Tooltip("(결번) 구 디버그 모드 토글")]
            IsDebug = 1,
            
            // 그래픽 옵션
            [Tooltip("FXAA Fast Mode 활성화")]
            IsFXAAFastMode = 2,
            [Tooltip("FXAA Alpha Keep 활성화")]
            IsFXAAAlphaKeep = 3,
            [Tooltip("동적 해상도(Dynamic Resolution) 활성화")]
            IsDynamicResolution = 4,
            
            // 동작 옵션
            [Tooltip("마우스 추적(시선 처리) 활성화")]
            IsMouseChaser = 5,
            [Tooltip("감정 표현 활성화")]
            IsEmotion = 6,
            [Tooltip("대기 모션 활성화")]
            IsIdleMotion = 7,
            [Tooltip("터치 반응 모션 활성화")]
            IsTouchMotion = 8,
            [Tooltip("대기 모션 랜덤 재생 활성화")]
            IsIdleMotionRandom = 9,
            
            //음성 인식 관련 옵션
            [Tooltip("음성인식 호출 모드 활성화")]
            IsCallNow = 10,
            
            [Tooltip("말풍선 기능 활성화")]
            IsThinkBalloon = 11,

            [Tooltip("스크린샷·화면 녹화에 캐릭터와 UI를 포함 (6차)")]
            IsCaptureVisible = 12,
            [Tooltip("시작할 때 업데이트 확인 (업데이트 탭)")]
            IsUpdateCheckOnStartup = 13,
            [Tooltip("윈도우 시작 시 자동 실행 (기타 탭)")]
            IsLaunchOnStartup = 14,
            [Tooltip("리얼톡에서 모르는 건 검색해서 알아보기")]
            IsRealTalkLookup = 15,
            [Tooltip("시작할 때 마이크·리얼톡을 마지막 상태로 켜기 (기타 탭, D27)")]
            IsRestoreLastState = 16,
            [Tooltip("하루 첫 인사 — 그날 처음 연결되면 캐릭터가 먼저 인사 (기타 탭, F22)")]
            IsDailyGreeting = 17,
        }

        /// <summary>
        /// 메인 UI 버튼들의 인덱스 정의
        /// </summary>
        public enum MainUiButtonEnum
        {
            [Tooltip("설정 버튼")]
            SettingButton = 0,
            [Tooltip("로그 버튼")]
            LogsButton = 1,
            [Tooltip("마이크 버튼")]
            MicsButton = 2,
            [Tooltip("실시간 채팅 버튼")]
            RealTalkButton = 3,
            [Tooltip("추론 모드 버튼")]
            ThinkButton = 4,
            // RAG 버튼 삭제됨
        }

        /// <summary>
        /// 패널(Panel)들의 인덱스 정의
        /// </summary>
        public enum PanelsEnum
        {
            [Tooltip("대화 패널")]
            TalikngPanel = 0,
            [Tooltip("설정 패널")]
            SettingPanel = 1,
            [Tooltip("로그 패널")]
            LOGPanel = 2,
            // 구 OptionPanel 슬롯 재사용 — 2026-08-15 캐릭터 매핑 창
            [Tooltip("캐릭터 매핑 패널")]
            CharacterMappingPanel = 3,
            [Tooltip("잠금 패널")]
            LockPanel = 4,
            [Tooltip("상태 패널")]
            StatusPanel = 5,
            [Tooltip("말풍선 패널")]
            ThinkPanel = 6,
        }

        /// <summary>
        /// 설정 탭(Tab)들의 인덱스 정의
        /// </summary>
        /// <remarks>
        /// 값 = NavRail에서의 자리다(SettingTabOrderBaker.Order가 정본, 그쪽 SelfCheck가 일치를 강제).
        /// 2026-08-26에 성격별로 재배치했다 — 그전까지는 탭을 만든 순서 그대로여서 자비스가
        /// 맨 아래(12번)에 있었고, 그 자리는 기본 창 크기에서 레일 밖으로 잘려 보이지 않았다.
        /// 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2)으로 14탭 → 11탭 — Sound(→ Voice)·Password(→ Lock)·Reset(→ Etc 맨 아래 카드)이
        /// 빠지고 값을 다시 매겼다. 옛 이름은 Settings/SettingsTabNames 별칭으로 열린다(자비스 open_tab·-settingstab). 값을 파일에 저장하는 곳은 없다.
        /// 이름(Live2D·Voice·Server·Etc·Guide·About·Debug)은 내부 이름이라 화면 이름(캐릭터·소리·마이크·서버 연결·일반·도움말·정보·개발자 도구)과 다르다.
        /// 순서를 바꿀 때는 이 enum이 아니라 SettingTabOrderBaker.Order를 고치고 베이크한다.
        /// </remarks>
        public enum TabsEnum
        {
            // ── 캐릭터 ──
            [Tooltip("캐릭터 탭")]
            Live2D = 0,
            [Tooltip("그래픽 탭")]
            Graphic = 1,

            // ── 기능 ──
            [Tooltip("자비스 탭 — 대화 + Windows 작업 제어 모드·안전 등급·도구 허용·한도·실행 기록")]
            Jarvis = 2,
            [Tooltip("소리·마이크 탭 — 스피커·마이크·이름 부르면 대답·내 목소리만 듣기·말 시작·끝 감지 파일(옛 음성 + 사운드)")]
            Voice = 3,
            [Tooltip("서버 연결 탭")]
            Server = 4,
            [Tooltip("일반 탭 — 맨 아래 '설정 초기화' 카드(옛 기타 + 초기화)")]
            Etc = 5,

            // ── 관리 ──
            // 6차: 트레이 전용이던 기능을 항목별 탭으로 편입. 팝업 내용을 탭으로 옮겼으므로
            // 트레이는 '설정창 열고 해당 탭 선택'으로 동작한다.
            [Tooltip("잠금 탭 — 화면 잠그기·켤 때 잠그기·비밀번호 바꾸기(옛 잠금 + 비밀번호)")]
            Lock = 6,
            [Tooltip("업데이트 탭 — 현재/최신 버전, 시작 시 확인 토글, 지금 업데이트")]
            Update = 7,

            // ── 도움말 ──
            [Tooltip("도움말 탭 — 사용 설명 본문(옛 가이드)")]
            Guide = 8,
            [Tooltip("정보 탭 — 프로젝트/라이선스 정보(옛 About me)")]
            About = 9,

            // ── 고급(맨 아래 묶음 — '고급 설정 보기'가 꺼져 있으면 탭 버튼과 그 앞 구분선을 숨긴다) ──
            [Tooltip("개발자 도구 탭 — 성능/캐릭터/윈도우·입력/로그 뷰어(옛 디버그)")]
            Debug = 10,
        }

        #endregion

        #region Graphic Settings Enums (그래픽 설정 열거형)

        // 설정 재구축 17(Stage 5): 그래픽 '값' enum 5종(PresetListEnum/RenderingPathEnum/
        // VsyncEnum/SMAAEnum/AntiListEnum)은 참조가 0건이 되어 삭제됐다. 같은 의미의 값은
        // 이제 순수 계층이 갖는다 — AppSettings.CustomPresetId(=6), GraphicsRules.AntiModeMsaa(=4),
        // 나머지 순서·범위는 GraphicsConfig 필드 주석과 프리셋 에셋(Resources/GraphicsPresets).
        // (위젯 인덱스 enum은 씬 배열과 결합돼 있어 그대로 유지한다.)

        /// <summary>
        /// 리얼타임 픽셀 품질 옵션 (해상도 등)
        /// </summary>
        // 값 = 리얼톡 캡처 축소 이미지의 세로 픽셀. DesktopObserver가 desktop.realTalkPixel 문자열을
        // Enum.TryParse해 쓰며, 실패 시 High(720)가 기본이다.
        public enum RealtimePixelEnums
        {
            /// <summary>세로 180px — 판독 불가 수준(호환용).</summary>
            Low = 180,
            /// <summary>세로 360px.</summary>
            Medium = 360,
            /// <summary>세로 720px — 기본값.</summary>
            High = 720,
            /// <summary>세로 1080px.</summary>
            Ultra = 1080,
        }

        #endregion

        #region Other Settings Enums (기타 설정 열거형)

        /// <summary>
        /// 다운로드 가능한 모델/리소스 종류
        /// </summary>
        public enum DownloadEnums
        {
            /// <summary>VAD 모델.</summary>
            Vad = 1,
            // 2번은 구 클라 전사 모델 자리 — 서버 ASR 전환으로 결번 (명시적 값이라 인덱스 안 밀림)
            /// <summary>키워드 모델.</summary>
            Keyword = 3,
            /// <summary>전부 — SaveController가 다운로드 동의 토글 초기화(IsSetDownloadAgree)에 넘긴다.</summary>
            All = 4,
        }

        /// <summary>
        /// 추론 버튼용 버튼 이미지들
        /// </summary>
        // ToggleManager.thinkTextures 배열의 인덱스 — 생각 모드 off(no_*)/on(yes_*) × 버튼 상태(idle/click/focus).
        public enum ThinkButtonEnums
        {
            /// <summary>생각 모드 꺼짐 · 기본.</summary>
            no_idle = 0,
            /// <summary>생각 모드 꺼짐 · 눌림.</summary>
            no_click = 1,
            /// <summary>생각 모드 꺼짐 · 호버/선택.</summary>
            no_focus = 2,
            /// <summary>생각 모드 켜짐 · 기본.</summary>
            yes_idle = 3,
            /// <summary>생각 모드 켜짐 · 눌림.</summary>
            yes_click = 4,
            /// <summary>생각 모드 켜짐 · 호버/선택.</summary>
            yes_focus = 5,
        }

        // 구 AlertNotificationEnums(not/windows/all)는 소비자 0으로 삭제(2026-08-15) —
        // 값 계약(0 없음 / 1 윈도우 / 2 전부)은 NotificationMode + misc.alertNotification이 보유.

        #endregion
    }
}
