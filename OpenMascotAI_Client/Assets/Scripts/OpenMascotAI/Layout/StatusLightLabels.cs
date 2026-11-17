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

        /// <summary>리얼톡 등 호버 라벨 — 상태 줄 아래에 방해 금지 줄(DndLine, 막혀 있을 때만)을 덧붙인다(보고서 F13: 왜 말을 안 거는지 보이게).</summary>
        public static string RealTalkDetail(bool on, string dndLine)
            => string.IsNullOrEmpty(dndLine) ? RealTalk(on) : RealTalk(on) + "\n" + dndLine;

        /// <summary>
        /// 방해 금지 줄(보고서 F13) — 리얼톡 캡처·알림 발화를 쉬는 까닭. snoozed면 트레이 '먼저 말 걸기 30분·1시간 쉬기'의 남은 분, quietHours면 정해 둔 시간대,
        /// busyApp이면 목록의 프로그램이 앞에 있다. 막히지 않았으면 "". 앞의 것이 먼저다(판정 순서와 같다).
        /// </summary>
        public static string DndLine(bool snoozed, int snoozeRemainingMinutes, bool quietHours, bool busyApp)
        {
            if (snoozed) return Loc.F("먼저 말 걸기: 쉬는 중 ({0}분 남음)", snoozeRemainingMinutes);
            if (quietHours) return Loc.T("먼저 말 걸기: 방해 금지 시간");
            if (busyApp) return Loc.T("먼저 말 걸기: 방해 금지 프로그램 사용 중");
            return "";
        }

        /// <summary>단축키 등록 실패 줄(보고서 F8/C9) — 등록하지 못한 전역 핫키 개수. 0이면 "". 바꾸는 곳은 설정 '일반' 탭(옛 기타 탭 — 캐릭터 앱 C4c).</summary>
        public static string HotkeyFailLine(int failedCount)
            => failedCount > 0 ? Loc.F("단축키 {0}개를 등록하지 못했어요(설정 '일반' 탭에서 바꿀 수 있어요)", failedCount) : "";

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
            ServerLink.AccessDenied => Loc.T("서버: 접속 코드가 맞지 않아요"),
            ServerLink.AccessThrottled => Loc.T("서버: 접속 시도가 너무 잦아요 · 잠시 뒤 다시 시도해요"),
            _ => Loc.T("서버: 연결 중"),
        };

        /// <summary>틀린 시도가 많아 서버가 잠시 막았을 때(429)의 서버 등 줄 — 다시 시도하기까지 남은 초(Retry-After 반영)를 알면 넣고,
        /// 모르면(0 이하) "잠시 뒤"(K8 검토 4).</summary>
        public static string Throttled(int retryInSec)
            => retryInSec > 0 ? Loc.F("서버: 접속 시도가 너무 잦아요 · {0}초 뒤 다시 시도해요", retryInSec) : Server(ServerLink.AccessThrottled);

        /// <summary>
        /// 트레이 '목소리 끄기'(보고서 F10 — 옛 이름 '조용한 모드')를 켰을 때 서버 등 라벨에 덧붙이는 줄 — 목소리가 꺼졌다는 사실만(스펙 2026-10-16 character-app-ui §5-2,
        /// 캐릭터 앱 C7 — 트레이 항목 이름이 끈 곳을 말한다).
        /// </summary>
        public static string QuietLine => Loc.T("목소리: 꺼짐");

        /// <summary>끊겼을 때의 서버 등 줄 — 짧은 원인 한 줄(서버 연결 탭 상태 줄과 같은 말, 스펙 2026-10-16 character-app-ui §8-6)이 있으면 "서버: 연결 끊김 — {원인}".</summary>
        public static string Disconnected(string causeLine)
            => string.IsNullOrEmpty(causeLine) ? Server(ServerLink.Disconnected) : Loc.F("서버: 연결 끊김 — {0}", causeLine);

        /// <summary>
        /// 서버 등 호버 라벨 — 연결 상태 줄 아래에 목소리 끄기 줄(켰을 때만)과 외부 전송 줄(연결됐고 서버가 알려 줬을 때만,
        /// Server.Protocol.OutboundStatus.LightLine), 단축키 등록 실패 줄(HotkeyFailLine, 실패가 있을 때만 — 앱 상태를 모아 보이는 곳이 이 라벨이다)을
        /// 덧붙인다. 줄마다 통째로 번역된 문장이다. retryInSec은 잠시 막힘(429)일 때 남은 초, causeLine은 끊겼을 때의 짧은 원인(ServerClient.CauseLine — 없으면 "").
        /// </summary>
        public static string ServerDetail(ServerLink link, bool quietMode, string outboundLine, int retryInSec = 0, string hotkeyLine = null, string causeLine = null)
        {
            var text = link == ServerLink.AccessThrottled ? Throttled(retryInSec)
                     : link == ServerLink.Disconnected ? Disconnected(causeLine)
                     : Server(link);
            if (quietMode) text += "\n" + QuietLine;
            if (link == ServerLink.Connected && !string.IsNullOrEmpty(outboundLine)) text += "\n" + outboundLine;
            if (!string.IsNullOrEmpty(hotkeyLine)) text += "\n" + hotkeyLine;
            return text;
        }

        /// <summary>
        /// 마이크 등 — 색이 같은 오류라도 이유를 나눠 보인다. 등 이름은 트레이·우클릭 메뉴 항목과 같은 '마이크'(옛 '음성 입력' — 같은 것을 곳마다 달리 불렀다),
        /// 파일 이름은 소리·마이크 탭 카드와 같은 '말 시작·끝 감지 파일'(옛 '말 감지 파일' — 점검 2026-11-17 CU-10, 용어 사전).
        /// </summary>
        public static string Vad(VadLightReason reason) => reason switch
        {
            VadLightReason.Listening => Loc.T("마이크: 듣는 중"),
            VadLightReason.Off => Loc.T("마이크: 꺼짐"),
            VadLightReason.NoModel => Loc.T("마이크: 말 시작·끝 감지 파일 없음"),
            VadLightReason.MicFault => Loc.T("마이크: 연결 문제"),
            VadLightReason.SpeakerError => Loc.T("마이크: 내 목소리 확인 오류"),
            _ => Loc.T("마이크: 등록되지 않은 목소리"),
        };

        /// <summary>
        /// 설정·대화 기록 창이 열려 있어 멈춰 둔 동안의 마이크 등 줄(점검 2026-11-17 K-11 — 창을 열면 마이크가 안내 없이 꺼진 것처럼 보였다). 창을 닫으면 다시 켜진다.
        /// </summary>
        public static string MicPausedForWindow => Loc.T("마이크: 창이 열려 있어 쉬는 중");

        /// <summary>창이 열려 있는 동안 리얼톡 등 라벨에 덧붙이는 줄(K-11) — 켜져 있어도 그동안은 화면을 보지 않는다.</summary>
        public static string RealTalkPausedForWindow => Loc.T("창이 열려 있는 동안은 쉬어요");

        /// <summary>
        /// 리얼톡 등 호버 라벨(창 쉼 포함) — RealTalkDetail에 더해, 켜져 있고 창 때문에 쉬는 중이면(pausedForWindow) 그 줄을 덧붙인다(K-11). 꺼져 있으면 덧붙이지 않는다.
        /// </summary>
        public static string RealTalkDetail(bool on, string dndLine, bool pausedForWindow)
            => on && pausedForWindow ? RealTalkDetail(on, dndLine) + "\n" + RealTalkPausedForWindow : RealTalkDetail(on, dndLine);

        /// <summary>
        /// 서버에 붙지 못한 동안(끊김·접속 코드 틀림·잠시 막힘) 서버 등 라벨에 덧붙이는 줄 — 고치는 곳으로 가는 길(점검 2026-11-17 CU-05: 그동안 트레이·우클릭
        /// '설정'은 서버 연결 탭을 바로 연다 — TrayMenuModel.SettingsOpensAtServerTab). 그 밖의 상태면 "".
        /// </summary>
        public static string ServerFixHint(ServerLink link)
            => TrayMenuModel.SettingsOpensAtServerTab(link) ? Loc.T("메뉴의 '설정'을 누르면 서버 연결 탭이 열려요") : "";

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
