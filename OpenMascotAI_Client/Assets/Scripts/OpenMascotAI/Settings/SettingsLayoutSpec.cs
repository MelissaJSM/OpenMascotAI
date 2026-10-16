// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingsLayoutSpec.cs
// 설정 창 카드 순서의 단일 진실(스펙 2026-10-07 settings-tab-reorder §2, 2026-10 탭 재구성 — 스펙 2026-10-16 character-app-ui §2-5).
// 위→아래 = 처음에 꼭 만지는 것 → 자주 켜고 끄는 것 → 한 번 맞추면 안 보는 것. 씬이 굽는 여섯 탭(캐릭터 Menu·그래픽 Graphic·소리·마이크 Voice·
// 서버 연결 Monitoring·일반 Etc·잠금 Lock)의 카드 순서와, 탭을 합치며 옮기는 카드(CardMoves)·지우는 옛 페이지(RetiredPages)·탭 이름(Tab*)·
// 씬·프리팹 글자 바꾸기(SceneTexts·WindowTitles·PrefabTexts)·'설정 초기화' 빨간 카드 앞 간격을 갖는다. 자비스는 코드가 행을 만들어 그 코드 순서가 진실이다
// (JarvisTabController.BuildRows). 기본 카드 안의 고급 줄(Settings/SettingLevels)은 행 순서(Rows)에서 카드 맨 아래에 모은다 — 런타임이 그 앞에
// "고급" 소제목 줄을 끼운다(스펙 §4-3). 단계만 바꿀 때는 이 표가 아니라 SettingLevels를 고친다(베이크 없음).
// 보는 곳: Editor/SettingsLayoutBaker(씬을 이 순서로 다시 쌓음)·Editor/SettingTabOrderBaker(탭 이름)·GUI/SettingsUi/SettingsLayoutCheck(기동 자가
// 점검)·GUI/SettingsUi/SettingsViewFilter("고급" 소제목)·GUI/Bootstrap(옮긴 카드의 경로)·EditMode 테스트.
// EN: Single source of truth for the settings-card order per scene-baked tab plus the 2026-10 tab merge (card moves, retired pages,
//     tab labels, scene text replacements, the separated red reset card); the bakers, the startup self-check and the tests read it.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>설정 탭별 카드 아이디(GameObject 이름) 순서와, 합친 카드의 행 순서·머리글.</summary>
    public static class SettingsLayoutSpec
    {
        /// <summary>카드 한 장 — 아이디(GameObject 이름), 바뀐 머리글(null = 그대로), 행 이름 순서(null = 행 순서를 건드리지 않음).</summary>
        public sealed class Card
        {
            /// <summary>GameObject 이름.</summary>
            public readonly string Id;
            /// <summary>CardHeader 문구(바뀐 카드만, 번역 키 원문). null이면 머리글을 바꾸지 않는다.</summary>
            public readonly string Header;
            /// <summary>CardHeader 다음에 올 행 GameObject 이름 순서. null이면 행 순서는 그대로 둔다.</summary>
            public readonly string[] Rows;

            /// <summary>카드 정의.</summary>
            public Card(string id, string header = null, string[] rows = null) { Id = id; Header = header; Rows = rows; }
        }

        // 바뀐 머리글 — 씬 TMP 본문이 되므로 번역표(en.json)에도 같은 원문이 있어야 한다.
        /// <summary>캐릭터 탭 통합 카드 — 말풍선 표시·입력창 표시·폰트 크기.</summary>
        public const string BubbleInputHeader = "말풍선·입력";   // loc-key
        /// <summary>기타 탭 통합 카드 — 시작 시 자동 실행·마지막 상태 복원·하루 첫 인사.</summary>
        public const string StartupHeader = "시작할 때";   // loc-key
        /// <summary>기타 탭 통합 카드 — 리얼톡 화질·간격·캡처 디스플레이·말 거는 정도·검색·캡처 포함.</summary>
        public const string RealTalkHeader = "리얼톡";   // loc-key
        /// <summary>기타 탭 통합 카드 — 알림 감지·필터.</summary>
        public const string NotificationHeader = "알림 설정";   // loc-key — "알림"은 경고창 머리(Notice)와 번역 키를 공유해 피한다
        /// <summary>서버 탭 — 상태 카드에서 떼어 낸 재부팅 카드.</summary>
        public const string RebootHeader = "서버 재부팅";   // loc-key
        /// <summary>리얼톡 카드로 옮긴 캡처 포함 토글의 행 라벨 — "화면 캡처 설정" 머리글이 없어져 "캐릭터·UI 포함"만으로는 뜻이 모호하다.</summary>
        public const string CaptureVisibleLabel = "캡처에 캐릭터·UI 포함";   // loc-key

        // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 탭이 합친 탭의 카드가 된 이름 — 베이커가 옮기며 붙이고, 트레이·자비스가 그 카드로 스크롤한다.
        /// <summary>'비밀번호 바꾸기' 카드 — 옛 비밀번호 탭의 카드를 잠금 탭으로 옮긴 이름.</summary>
        public const string PasswordCardId = "PasswordCard";
        /// <summary>'설정 초기화' 빨간 카드 — 옛 초기화 탭의 카드를 일반 탭 맨 아래로 옮긴 이름.</summary>
        public const string ResetCardId = "ResetCard";
        /// <summary>'설정 초기화' 확인 카드 — 런타임 인라인 확인 카드(서버 다시 시작 등)의 복제 원본이기도 하다(ConfirmCardSourcePath).</summary>
        public const string ResetConfirmCardId = "ResetConfirmCard";
        /// <summary>'설정 초기화' 카드가 있는 페이지(일반 — 옛 기타).</summary>
        public const string ResetPage = "Etc";
        /// <summary>
        /// 인라인 확인 카드 복제 원본의 경로(SettingPanel 기준) — 서버 다시 시작 확인(UiRuntimeBootstrap.WireServerRebootButton)과 뒤 단계의 새 확인
        /// 카드(스펙 §9-2)가 함께 쓴다. 2026-10 탭 재구성 전에는 옛 초기화 탭(Reset 페이지)의 ConfirmCard였다.
        /// </summary>
        public const string ConfirmCardSourcePath = "ContentArea/" + ResetPage + "/Viewport/Content/" + ResetConfirmCardId;
        /// <summary>'설정 초기화' 카드 바로 위 간격 오브젝트(빈 줄 — 카드가 아니다) — 위 카드와 떨어진 빨간 카드(스펙 §2-5).</summary>
        public const string ResetGapName = "ResetGap";
        /// <summary>그 간격의 높이(px) — 카드 사이 간격에 더해진다.</summary>
        public const float ResetGapHeight = 16f;

        // 탭 이름(스펙 §2-1·§2-2) — Editor/SettingTabOrderBaker가 나브 라벨(Nav_…/Label)에 굽는다. 씬 TMP 본문이 되므로 번역 키다(영어는 스펙 §5-3).
        // 나브 오브젝트 이름(Nav_…)·페이지 이름·TabsEnum 이름은 내부 이름이라 그대로 둔다.
        /// <summary>캐릭터 탭(Menu).</summary>
        public const string TabCharacter = "캐릭터";   // loc-key
        /// <summary>그래픽 탭(Graphic).</summary>
        public const string TabGraphic = "그래픽";   // loc-key
        /// <summary>자비스 탭(Jarvis).</summary>
        public const string TabJarvis = "자비스";   // loc-key
        /// <summary>소리·마이크 탭(Voice — 옛 음성 + 사운드).</summary>
        public const string TabSoundMic = "소리·마이크";   // loc-key
        /// <summary>서버 연결 탭(Monitoring — 옛 서버. 서버 '설정'은 관리 패널, 이 탭에는 연결만 있다).</summary>
        public const string TabServer = "서버 연결";   // loc-key
        /// <summary>일반 탭(Etc — 옛 기타 + 맨 아래 '설정 초기화').</summary>
        public const string TabGeneral = "일반";   // loc-key
        /// <summary>잠금 탭(Lock — 옛 잠금 + 비밀번호).</summary>
        public const string TabLock = "잠금";   // loc-key
        /// <summary>업데이트 탭(Update).</summary>
        public const string TabUpdate = "업데이트";   // loc-key
        /// <summary>도움말 탭(Guide — 옛 가이드).</summary>
        public const string TabHelp = "도움말";   // loc-key
        /// <summary>정보 탭(About — 옛 About me).</summary>
        public const string TabAbout = "정보";   // loc-key
        /// <summary>개발자 도구 탭(Debug — 옛 디버그, 고급 전용).</summary>
        public const string TabDeveloper = "개발자 도구";   // loc-key

        // 씬 글자 바꾸기의 새 글자(스펙 §2-5·§9-1·§6) — 씬 TMP 본문이 되므로 번역 키다.
        /// <summary>'즉시 적용' 배지의 새 이름(관리 패널과 같은 '바로 저장').</summary>
        public const string SaveInstantlyBadge = "바로 저장";   // loc-key
        /// <summary>로그 창의 새 이름(용어 사전 — 대화 기록).</summary>
        public const string ChatHistoryTitle = "대화 기록";   // loc-key
        /// <summary>캐릭터 매핑 창의 새 이름(용어 사전 — 표정·모션 설정).</summary>
        public const string MappingWindowTitle = "표정·모션 설정";   // loc-key
        /// <summary>옛 배지 글(비교용 원문).</summary>
        const string OldBadge = "즉시 적용";   // loc-ignore — 옛 글자는 비교용 원문

        /// <summary>
        /// 탭을 합치며 옮기는 카드(스펙 §2-5) — (출발 페이지, 카드 이름, 도착 페이지, 새 이름). 베이커가 카드를 통째로 옮기고 이름을 바꾼다(이미 옮겼으면
        /// 건너뜀). 마이크 카드는 원래 음성 탭에서 SoundTabBaker가 옮겨 간 것을 되옮긴다(DropdownManager.dropdowns[9] 참조는 그대로). 카드 순서는 아래 Pages.
        /// </summary>
        public static readonly IReadOnlyList<(string FromPage, string Card, string ToPage, string NewId)> CardMoves = new[]
        {
            ("Sound", "OutputCard", "Voice", "OutputCard"),
            ("Sound", "MicCard", "Voice", "MicCard"),
            ("Password", "Card", "Lock", PasswordCardId),
            ("Reset", "Card", ResetPage, ResetCardId),
            ("Reset", "ConfirmCard", ResetPage, ResetConfirmCardId),
        };

        /// <summary>카드를 옮긴 뒤 비어서 지우는 옛 페이지(ContentArea 아래 이름). 나브 버튼은 Editor/SettingTabOrderBaker.RetiredNavs가 지운다.</summary>
        public static readonly IReadOnlyList<string> RetiredPages = new[] { "Sound", "Password", "Reset" };

        /// <summary>
        /// 씬 글자 바꾸기(스펙 §2-5 — RowLabels를 넓힌 것): (GUI/TotalCanvas 기준 경로, 옛 글자, 새 글자). 베이커는 지금 글이 옛 글자나 새 글자일 때만
        /// 바꾼다(그 밖이면 씬 드리프트로 멈춘다). 이 단계(C2)는 '즉시 적용' 배지 5개 — 카드 머리·행 라벨·빈칸 안내 글은 탭별 단계(C4)가 더한다.
        /// </summary>
        public static readonly IReadOnlyList<(string Path, string From, string To)> SceneTexts = new[]
        {
            (BadgePath("Menu", "CharacterCard"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Menu", "SizeCard"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Menu", "EmotionImageCard"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Lock", "Card"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Lock", PasswordCardId), OldBadge, SaveInstantlyBadge),
        };

        /// <summary>창 제목 바꾸기: (GUI/TotalCanvas 아래 창 이름, 옛 제목, 새 제목) — 제목 글자(ChromeTitleBar/Title)와 크롬의 Title 값을 함께 바꾼다.</summary>
        public static readonly IReadOnlyList<(string Window, string From, string To)> WindowTitles = new[]
        {
            ("LogPanel", "로그", ChatHistoryTitle),                              // loc-ignore — 옛 제목은 비교용 원문
            ("CharacterMappingPanel", "캐릭터 매핑", MappingWindowTitle),        // loc-ignore — 옛 제목은 비교용 원문
        };

        /// <summary>
        /// 프리팹 글자 바꾸기(캐릭터 앱 C3 — C1 검토 후속 I1): (프리팹 경로, 프리팹 안 경로, 옛 글자, 새 글자). 씬 글자(SceneTexts)와 같은 규칙 — 베이커는 지금 글이
        /// 옛 글자나 새 글자일 때만 바꾸고(그 밖이면 멈춘다) 프리팹을 다시 저장한다. 알림 팝업 프리팹의 본문 기본 글은 씬의 인스턴스가 모두 덮어쓰거나 지워 화면에
        /// 나오지 않지만 번역 표 키라 문구 게이트(scripts/ui/check_client_copy.py ③ 해요체)를 받는다.
        /// </summary>
        public static readonly IReadOnlyList<(string Prefab, string Path, string From, string To)> PrefabTexts = new[]
        {
            ("Assets/Prefabs/AlartDimmer Variant.prefab", "Alert/Main/Text (TMP)", "종료 하시겠습니까?", AlertDefaultBody),   // loc-ignore — 옛 글자는 비교용 원문
        };

        /// <summary>알림 팝업 프리팹(AlartDimmer Variant)의 본문 기본 글 — 씬의 인스턴스가 덮어써 화면에는 나오지 않는다.</summary>
        public const string AlertDefaultBody = "종료할까요?";   // loc-key

        /// <summary>카드 머리의 '즉시 적용' 배지 글자 경로(GUI/TotalCanvas 기준).</summary>
        static string BadgePath(string page, string card)
            => "SettingPanel/ContentArea/" + page + "/Viewport/Content/" + card + "/CardHeader/ImmediateBadge/Label";

        /// <summary>옮기면서 라벨을 바꾸는 행(행 이름 → (옛 라벨 원문, 새 라벨 원문)). 옛 문구는 템플릿 행에도 남아 있어 번역표에서 지우지 않는다.</summary>
        public static readonly IReadOnlyDictionary<string, (string From, string To)> RowLabels = new Dictionary<string, (string, string)>
        {
            ["IsCaptureVisible"] = ("캐릭터·UI 포함", CaptureVisibleLabel),   // loc-ignore — 옛 문구는 비교용 원문
        };

        /// <summary>
        /// 없앤 행(행 GameObject 이름) — 베이커가 씬에서 지우고 위젯 배열의 그 자리를 비운다(결번). 남아 있으면 베이커가 안 돈 것.
        /// IsKeyboard = "키보드 입력" 토글 — 입력창 표시 드롭다운의 "숨김"으로 합쳤다(2026-10-08, 스키마 v6).
        /// </summary>
        public static readonly IReadOnlyList<string> RetiredRows = new[] { "IsKeyboard" };

        /// <summary>
        /// 베이커가 씬 드롭다운에 굽는 옵션 문구(행 이름 → 인덱스 순 문구). 인덱스가 곧 저장값이다. 씬 TMP 본문이 되므로 번역표에도 같은 원문이 있어야 한다.
        /// IconFade = 입력창 표시(ChatInputModeModel 순서: 항상·근접·숨김).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string[]> DropdownOptions = new Dictionary<string, string[]>
        {
            ["IconFade"] = new[]
            {
                "입력창 항상 표시",            // loc-key
                "입력창 근접 시 표시",         // loc-key
                "입력창 숨김 (목소리로만)",    // loc-key
            },
        };

        /// <summary>씬이 굽는 페이지(ContentArea 아래 이름) 순서 — 캐릭터·그래픽·소리·마이크·서버 연결·일반·잠금.</summary>
        public static readonly IReadOnlyList<string> PageIds = new[] { "Menu", "Graphic", "Voice", "Monitoring", "Etc", "Lock" };

        /// <summary>합치거나 옮긴 뒤 사라지는 카드 머리글 — 씬에 남아 있으면 베이커가 안 돌았거나 옛 행 베이커가 되살린 것.</summary>
        public static readonly IReadOnlyList<string> RetiredHeaders = new[]
        {
            "아이콘 설정", "입력 설정", "폰트 사이즈 설정",                                    // loc-ignore — 없어진 카드 머리글(비교용 원문)
            "윈도우 시작", "마이크·리얼톡 복원", "하루 첫 인사",                             // loc-ignore
            "알림 감지 설정", "알림 필터", "발화 적극성", "리얼톡 검색", "화면 캡처 설정",   // loc-ignore
        };

        static readonly Dictionary<string, Card[]> Pages = new Dictionary<string, Card[]>
        {
            // 캐릭터: 캐릭터 파일(필수) → 크기(자주) → 말풍선·입력(자주) → 반응(가끔) → 감정 이미지(꾸미기, 드묾).
            // 기본 카드 안의 고급 줄은 맨 아래(그림 품질·대기 모션 간격 — 스펙 §2-5 행 순서, 런타임이 그 앞에 "고급" 소제목을 끼운다)
            ["Menu"] = new[]
            {
                new Card("CharacterCard", null, new[]
                {
                    "CharacterSelect", "CharacterButtons", "CharacterButtons2", "LightIntensity", "CameraPitch", "CameraYaw",
                    "CharacterConfirm", "CharacterStatus", "TextureQuality",
                }),
                new Card("SizeCard"),
                new Card("BubbleInputCard", BubbleInputHeader, new[] { "BubbleText", "IconFade", "FontSize" }),
                new Card("ReactionCard", null, new[]
                {
                    "IsMouseChaser", "IsIdleMotion", "IsTouchMotion", "IsThinkBalloon",
                    "IdleMotionRandom", "IdleMotionRandomMax", "IdleMotionRandomMin", "IdleMotionFixed",
                }),
                new Card("EmotionImageCard"),
            },
            // 그래픽: 표시 모니터(여러 모니터면 필수) → 프리셋(스위치) → 재생 빈도 → 안티앨리어싱 → 기타. 입력창 표시는 캐릭터 탭으로.
            ["Graphic"] = new[]
            {
                new Card("TargetMonitorCard"),
                new Card("PresetCard"),
                new Card("FrameRateCard"),
                new Card("AntiAliasingCard"),
                new Card("GraphicsEtcCard"),
            },
            // 소리·마이크(스펙 §2-2): 스피커 → 마이크 → 이름 부르면 대답 → 내 목소리만 듣기 → 말 시작·끝 감지 파일. 스피커·마이크 카드는 옛 사운드 탭에서,
            // 이름이 같던 두 "Card"는 서명 행으로 이름을 붙인다(SettingsLayoutBaker.CardSignatures — CallCard·VadCard). 행은 코드·런타임이 더해 순서를 두지 않는다.
            ["Voice"] = new[]
            {
                new Card("OutputCard"),
                new Card("MicCard"),
                new Card("CallCard"),
                new Card("SpeakerCard"),
                new Card("VadCard"),
            },
            // 서버 연결: 연결 설정(다른 PC 서버면 필수) → 상태 → 그래픽카드(정보) → 재부팅(되돌리기 어려운 버튼, 맨 아래).
            // 연결 카드의 포트(고급)는 [서버 설정 적용] 바로 위 — 저장 방식 단계(C5)에서 그 버튼이 숨김이 되면 고급 줄이 맨 아래가 된다.
            ["Monitoring"] = new[]
            {
                new Card("ConnectionCard", null, new[] { "IP", "AccessToken", "AccessTokenHint", "ServerPort", "ServerApply" }),
                new Card("StatusCard", null, new[] { "Status" }),
                new Card("GpuCard"),
                new Card("RebootCard", RebootHeader, new[] { "ForceReset" }),
            },
            // 일반: 언어·창 배율(첫 실행에 만짐) → 시작할 때 → 리얼톡 묶음 → 알림 묶음 → 방해 금지 → 감정 분석 → 단축키(한 번 맞추면 끝) →
            // 맨 아래 따로 떨어진 빨간 '설정 초기화' 카드(옛 초기화 탭)와 그 확인 카드. 리얼톡 세부(고급)는 리얼톡 카드 맨 아래.
            ["Etc"] = new[]
            {
                new Card("LanguageCard"),
                new Card("WindowScaleCard"),
                new Card("StartupCard", StartupHeader, new[] { "IsLaunchOnStartup", "IsRestoreLastState", "IsDailyGreeting" }),
                new Card("RealTalkCard", RealTalkHeader,
                    new[] { "SpeakLevel", "RealtimePixel", "minSendInterval", "CaptureMonitor", "IsRealTalkLookup", "IsCaptureVisible" }),
                // 이름은 NotificationFilterCard 그대로 — QuietCardsBinder가 이 이름으로 카드를 찾아 입력칸을 묶는다.
                new Card("NotificationFilterCard", NotificationHeader,
                    new[] { "AlertNotification", "NotiAllowRow", "NotiBlockRow", "NotiIntervalRow", "NotiCollectToggle", "NotiHint" }),
                new Card("DoNotDisturbCard"),
                new Card("EmotionAnalysisCard"),
                new Card("HotkeyCard"),
                new Card(ResetCardId),
                new Card(ResetConfirmCardId),
            },
            // 잠금(스펙 §2-2): 잠금 카드 → 그 확인 카드 → 비밀번호 바꾸기 카드(옛 비밀번호 탭)
            ["Lock"] = new[]
            {
                new Card("Card"),
                new Card("ConfirmCard"),
                new Card(PasswordCardId),
            },
        };

        /// <summary>페이지의 카드 순서(위→아래). 모르는 페이지면 빈 배열.</summary>
        public static IReadOnlyList<Card> CardsOf(string pageId)
            => Pages.TryGetValue(pageId ?? "", out var cards) ? cards : System.Array.Empty<Card>();

        /// <summary>카드 아이디의 바뀐 머리글. 머리글을 바꾸지 않는 카드·모르는 아이디면 null.</summary>
        public static string HeaderOf(string cardId)
        {
            foreach (var page in Pages.Values)
                foreach (var c in page)
                    if (c.Id == cardId) return c.Header;
            return null;
        }
    }
}
