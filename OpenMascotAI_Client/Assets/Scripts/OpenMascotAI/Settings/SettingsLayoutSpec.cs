// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingsLayoutSpec.cs
// 설정 창 카드 순서의 단일 진실(스펙 2026-10-07 settings-tab-reorder §2). 위→아래 = 처음에 꼭 만지는 것 → 자주 켜고 끄는 것 →
// 한 번 맞추면 안 보는 것. 씬이 굽는 네 탭(캐릭터 Menu·그래픽 Graphic·서버 Monitoring·기타 Etc)만 다룬다 — 자비스·사운드·음성은 코드가
// 행을 만들어 그 코드 순서가 진실이다(JarvisTabController.BuildRows).
// 보는 곳: Editor/SettingsLayoutBaker(씬을 이 순서로 다시 쌓음)·GUI/SettingsUi/SettingsLayoutCheck(기동 자가 점검)·EditMode 테스트.
// EN: Single source of truth for the settings-card order per tab (scene-baked tabs only); the baker, the startup self-check
//     and the tests all read these lists.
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

        /// <summary>씬이 굽는 페이지(ContentArea 아래 이름) 순서 — 캐릭터·그래픽·서버·기타.</summary>
        public static readonly IReadOnlyList<string> PageIds = new[] { "Menu", "Graphic", "Monitoring", "Etc" };

        /// <summary>합치거나 옮긴 뒤 사라지는 카드 머리글 — 씬에 남아 있으면 베이커가 안 돌았거나 옛 행 베이커가 되살린 것.</summary>
        public static readonly IReadOnlyList<string> RetiredHeaders = new[]
        {
            "아이콘 설정", "입력 설정", "폰트 사이즈 설정",                                    // loc-ignore — 없어진 카드 머리글(비교용 원문)
            "윈도우 시작", "마이크·리얼톡 복원", "하루 첫 인사",                             // loc-ignore
            "알림 감지 설정", "알림 필터", "발화 적극성", "리얼톡 검색", "화면 캡처 설정",   // loc-ignore
        };

        static readonly Dictionary<string, Card[]> Pages = new Dictionary<string, Card[]>
        {
            // 캐릭터: 캐릭터 파일(필수) → 크기(자주) → 말풍선·입력(자주) → 반응(가끔) → 감정 이미지(꾸미기, 드묾)
            ["Menu"] = new[]
            {
                new Card("CharacterCard"),
                new Card("SizeCard"),
                new Card("BubbleInputCard", BubbleInputHeader, new[] { "BubbleText", "IconFade", "FontSize" }),
                new Card("ReactionCard"),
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
            // 서버: 연결 설정(다른 PC 서버면 필수) → 상태 → 그래픽카드(정보) → 재부팅(되돌리기 어려운 버튼, 맨 아래)
            ["Monitoring"] = new[]
            {
                new Card("ConnectionCard"),
                new Card("StatusCard", null, new[] { "Status" }),
                new Card("GpuCard"),
                new Card("RebootCard", RebootHeader, new[] { "ForceReset" }),
            },
            // 기타: 언어·창 배율(첫 실행에 만짐) → 시작할 때 → 리얼톡 묶음 → 알림 묶음 → 방해 금지 → 감정 분석 → 단축키(한 번 맞추면 끝)
            ["Etc"] = new[]
            {
                new Card("LanguageCard"),
                new Card("WindowScaleCard"),
                new Card("StartupCard", StartupHeader, new[] { "IsLaunchOnStartup", "IsRestoreLastState", "IsDailyGreeting" }),
                new Card("RealTalkCard", RealTalkHeader,
                    new[] { "RealtimePixel", "minSendInterval", "CaptureMonitor", "SpeakLevel", "IsRealTalkLookup", "IsCaptureVisible" }),
                // 이름은 NotificationFilterCard 그대로 — QuietCardsBinder가 이 이름으로 카드를 찾아 입력칸을 묶는다.
                new Card("NotificationFilterCard", NotificationHeader,
                    new[] { "AlertNotification", "NotiAllowRow", "NotiBlockRow", "NotiIntervalRow", "NotiCollectToggle", "NotiHint" }),
                new Card("DoNotDisturbCard"),
                new Card("EmotionAnalysisCard"),
                new Card("HotkeyCard"),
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
