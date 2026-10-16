// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/PanelScreens.cs
// 캐릭터 앱 문구가 부르는 관리 패널 화면 이름(스펙 2026-10-16 character-app-ui §5-1·§13) — 한 표에 모은다(관리 패널의 Ui/web/js/client_screens.js와 짝 — 그쪽은
// 관리 패널 문구가 부르는 캐릭터 앱 이름). 이름마다 문맥 "관리 패널 화면"으로 번역해 캐릭터 앱의 같은 낱말(자기 '업데이트' 탭·[다운로드] 버튼)과 번역이 섞이지 않게 하고,
// 영어는 관리 패널 번역 표(OpenMascotAI_Server/Ui/web/i18n/en.json)와 같은 말이어야 한다 — 문구 게이트 ④(scripts/ui/check_client_copy.py)가 대조한다(줄 끝
// "// 관리 패널 문맥: …"이 있으면 관리 패널 표의 그 문맥 줄과). 문장에 넣을 때는 '{0}'·[{0}] 자리표시자로. 관리 패널(덩어리 1)이 화면 이름을 바꾸면 여기와 그 번역을 함께.
// 쓰는 곳: Intro/Model/ServerCause(시작 화면·서버 연결 탭의 원인 문구) — 다른 단계의 문구(소리·마이크·자비스·대화 실패 등)도 관리 패널 화면을 부를 때 이 표를 쓴다.
// EN: Control-panel screen names the character app's copy refers to, translated with the "관리 패널 화면" context; the copy gate
//     checks their English against the control panel's own translation table.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Intro
{
    /// <summary>관리 패널 화면 이름(번역됨 — 부를 때마다 지금 언어로).</summary>
    public static class PanelScreens
    {
        /// <summary>홈 탭.</summary>
        public static string Home => Loc.T("홈", ctx: "관리 패널 화면");
        /// <summary>홈의 [시작] 버튼.</summary>
        public static string Start => Loc.T("시작", ctx: "관리 패널 화면");
        /// <summary>대화 모델 탭.</summary>
        public static string ChatModel => Loc.T("대화 모델", ctx: "관리 패널 화면");
        /// <summary>대화 모델 탭 고급의 '성능·메모리'.</summary>
        public static string PerformanceMemory => Loc.T("성능·메모리", ctx: "관리 패널 화면");
        /// <summary>목소리·듣기 탭.</summary>
        public static string VoiceListening => Loc.T("목소리·듣기", ctx: "관리 패널 화면");
        /// <summary>다운로드 탭.</summary>
        public static string Downloads => Loc.T("다운로드", ctx: "관리 패널 화면");   // 관리 패널 문맥: 사이드바 탭
        /// <summary>기기 연결 탭.</summary>
        public static string Devices => Loc.T("기기 연결", ctx: "관리 패널 화면");
        /// <summary>기기 연결 탭의 '다른 기기에서 접속 허용' 스위치.</summary>
        public static string AllowRemote => Loc.T("다른 기기에서 접속 허용", ctx: "관리 패널 화면");
        /// <summary>데이터 탭.</summary>
        public static string Data => Loc.T("데이터", ctx: "관리 패널 화면");
        /// <summary>업데이트 탭.</summary>
        public static string Updates => Loc.T("업데이트", ctx: "관리 패널 화면");
        /// <summary>다운로드 탭의 '내 목소리 인식 모델' 줄.</summary>
        public static string SpeakerModel => Loc.T("내 목소리 인식 모델", ctx: "관리 패널 화면");
        /// <summary>
        /// 홈의 '문제' 카드 머리글(관리 패널 Ui/web/js/tabs/monitoring/problem_card.js — 관리 패널 글 그대로라 합니다체다; 캐릭터 앱 문구는 따옴표로 부른다,
        /// C3 검토 후속 M8). 문구 게이트의 해요체 검사는 이 이름을 근거와 함께 예외로 둔다(scripts/ui/client_copy_gate.json).
        /// </summary>
        public static string ProblemCard => Loc.T("문제가 생겼습니다", ctx: "관리 패널 화면");
    }
}
