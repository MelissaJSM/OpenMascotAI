// ──────────────────────────────────────────────────────────────────────────────
// Layout/StatusLightLabels.cs
// 상태등 호버 라벨·트레이 아이콘 툴팁 문구(C6) — 색으로만 구분하던 아이콘 다섯에 "서버: 연결 끊김" 같은 사람 말을 붙인다. 순수.
// GUI/Widgets/StatusLights(호버 라벨)와 UiRuntimeBootstrap.Tray(트레이 툴팁)가 쓴다.
// EN: Human-readable labels for the five status lights' hover tooltip and the tray icon tooltip (C6). Pure.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>상태등 라벨 문구. 등마다 "이름: 상태" 한 줄 — 번역 표에는 문장 통째로 둔다(조각을 이어 붙이면 어순이 깨진다).</summary>
    public static class StatusLightLabels
    {
        /// <summary>트레이 툴팁 최대 길이 — NOTIFYICONDATA.szTip은 128자(널 포함)이고 넘기면 등록·갱신이 통째로 실패한다.</summary>
        public const int TrayTooltipMax = 127;

        /// <summary>리얼톡 등.</summary>
        public static string RealTalk(bool on) => on ? Loc.T("리얼톡: 켜짐") : Loc.T("리얼톡: 꺼짐");

        /// <summary>생각 모드 등.</summary>
        public static string Think(bool on) => on ? Loc.T("생각 모드: 켜짐") : Loc.T("생각 모드: 꺼짐");

        /// <summary>자비스 등.</summary>
        public static string Jarvis(bool on) => on ? Loc.T("자비스 모드: 켜짐") : Loc.T("자비스 모드: 꺼짐");

        /// <summary>서버 등.</summary>
        public static string Server(ServerLink link) => link switch
        {
            ServerLink.Connected => Loc.T("서버: 연결됨"),
            ServerLink.Preparing => Loc.T("서버: 준비 중"),
            ServerLink.Disconnected => Loc.T("서버: 연결 끊김"),
            _ => Loc.T("서버: 연결 중"),
        };

        /// <summary>음성 감지 등 — 색이 같은 오류라도 이유를 나눠 보인다.</summary>
        public static string Vad(VadLightReason reason) => reason switch
        {
            VadLightReason.Listening => Loc.T("음성 입력: 듣는 중"),
            VadLightReason.Off => Loc.T("음성 입력: 꺼짐"),
            VadLightReason.NoModel => Loc.T("음성 입력: 음성 감지 모델 없음"),
            VadLightReason.MicFault => Loc.T("음성 입력: 마이크 연결 문제"),
            VadLightReason.SpeakerError => Loc.T("음성 입력: 화자 확인 오류"),
            _ => Loc.T("음성 입력: 등록되지 않은 목소리"),
        };

        /// <summary>
        /// 트레이 아이콘 툴팁 — 앱 이름 다음 줄에 서버 연결 상태. 길이 상한(TrayTooltipMax)을 넘으면 앱 이름 쪽을 줄인다(상태는 남긴다).
        /// 앱 이름이 비면 상태만.
        /// </summary>
        public static string TrayTooltip(string appName, ServerLink link)
        {
            string state = Server(link);
            if (string.IsNullOrEmpty(appName)) return state.Length > TrayTooltipMax ? state.Substring(0, TrayTooltipMax) : state;
            int room = TrayTooltipMax - state.Length - 1;   // 줄바꿈 한 글자
            if (room <= 0) return state.Length > TrayTooltipMax ? state.Substring(0, TrayTooltipMax) : state;
            if (appName.Length > room) appName = appName.Substring(0, room);
            return appName + "\n" + state;
        }
    }
}
