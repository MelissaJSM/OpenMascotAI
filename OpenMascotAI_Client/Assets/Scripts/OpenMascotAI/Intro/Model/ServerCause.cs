// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/ServerCause.cs
// 서버에 붙지 못한 원인 판정과 그 문구(스펙 2026-10-16 character-app-ui §8-1·§8-2 — 결정 4, 11칸·§8-6) — 서버 주소가 이 컴퓨터인가(부르는 쪽이
// Server.Protocol.ServerUrls.IsLoopbackHost로 넘긴다) × /health 한 번의 결과(IntroFlowModel.ClassifyHealth) × 이 컴퓨터면 관리 패널 찾기 결과(ControlPanelState)로
// 원인 하나를 고르고, 시작 화면(제목·본문·원인별 버튼·설명서 링크·맨 아래 안내)과 서버 연결 탭 상태 줄·상태등 풍선(짧은 한 줄)이 같은 말을 쓴다.
// 준비 대기 180초 넘김(L5 가)은 판정이 아니라 기다리는 흐름(Intro/IntroFlowController)이 정한다(NotReadyTooLong). 관리 패널 화면 이름은 PanelScreens.
// 문구: 해요체, 무슨 일인지 + 할 일, 대괄호는 화면의 버튼 이름에만, 원문(주소·오류 글·패널 찾은 결과)은 '▸ 자세히'(Detail)에만.
// C3 검토 후속(캐릭터 앱 C4a Task 0): 관리 패널을 찾지 않은 이 컴퓨터는 '꺼짐'이라 단정하지 않는다(LocalUnchecked — 메인 화면, M2), L5 나는 /health를 한 번 더
// 보고 정한다(ShouldRecheckHealth, M1), 0값 결과의 '▸ 자세히'(M6), 주소·포트·주소 형식·다른 PC의 준비 대기·'문제' 카드 이름 문구(M8).
// 부르는 곳: Intro/IntroFlowController·IntroView(시작 화면), Server/ServerClient(상태 줄·상태등 줄), GUI/SettingsUi/ServerStatusExtras(서버 연결 탭). EditMode ServerCauseTests.
// EN: Decides why the app could not reach the server (local/remote x /health result x control-panel finding) and holds the shared
//     copy for the start screen, the Server connection tab status line and the status light (spec section 8).
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Intro
{
    /// <summary>서버에 붙지 못한 원인(스펙 §8-2의 11칸 — L2·L5·R3은 두 갈래). 0값은 원인 없음(연결됨).</summary>
    public enum ServerCause
    {
        /// <summary>원인 없음 — /health 200.</summary>
        None,
        /// <summary>L1 — 이 컴퓨터 · 연결 안 됨 · 관리 패널 없음.</summary>
        LocalOff,
        /// <summary>L2 — 이 컴퓨터 · 관리 패널 있음 · 서버 멈춤.</summary>
        LocalStopped,
        /// <summary>L2 — 관리 패널은 있는데 서버 상태를 읽지 못함.</summary>
        LocalPanelUnknown,
        /// <summary>L3 — 서버를 켜는 중(503 준비 중, 또는 관리 패널이 '켜는 중').</summary>
        Starting,
        /// <summary>L4 — 관리 패널이 '켜지 못함'.</summary>
        LocalFailed,
        /// <summary>L5 가 — 준비 대기 180초를 넘김(기다리는 흐름이 정한다).</summary>
        NotReadyTooLong,
        /// <summary>L5 나 — 관리 패널은 '준비됨'인데 이 앱이 닿지 못함(포트).</summary>
        LocalReadyUnreachable,
        /// <summary>R1 — 다른 PC · 연결 거절.</summary>
        RemoteRefused,
        /// <summary>R2 — 다른 PC · 시간 초과(그 밖의 전송 오류 포함).</summary>
        RemoteUnreachable,
        /// <summary>R3 — 주소를 찾지 못함.</summary>
        AddressNotFound,
        /// <summary>R3 — 주소 형식 오류.</summary>
        AddressInvalid,
        /// <summary>A1 — 401(접속 코드가 맞지 않음).</summary>
        AccessRejected,
        /// <summary>A2 — 429(잠시 막힘).</summary>
        AccessThrottled,
        /// <summary>O1 — 그 밖의 응답(그 주소의 다른 프로그램).</summary>
        OtherProgram,
        /// <summary>
        /// 이 컴퓨터 · 응답 없음 · 관리 패널을 찾지 않았다(메인 화면 — 서버 연결 탭이 보일 때만 찾는다; 시작 화면은 늘 찾는다). 꺼짐이라고 단정하지 않고 할 일을 말한다
        /// (C3 검토 후속 M2).
        /// </summary>
        LocalUnchecked,
    }

    /// <summary>원인별 버튼(스펙 §8-2 맨 오른쪽 칸) — 하나만.</summary>
    public enum CauseAction
    {
        /// <summary>버튼 없음.</summary>
        None,
        /// <summary>[서버 주소 바꾸기] — 서버 없이 시작한 뒤 설정 창 '서버 연결' 탭의 서버 주소 칸으로(§8-5).</summary>
        ChangeAddress,
        /// <summary>[관리 패널 열기] — 이 컴퓨터일 때만(§8-4).</summary>
        OpenPanel,
        /// <summary>[접속 코드 넣기] — 서버 없이 시작한 뒤 설정 창 '서버 연결' 탭의 접속 코드 칸으로(§8-5).</summary>
        EnterAccessCode,
    }

    /// <summary>원인별 설명서 링크(스펙 §8-2).</summary>
    public enum CauseLink
    {
        /// <summary>링크 없음.</summary>
        None,
        /// <summary>켜는 방법 보기 ↗ — 설명서 getting-started/install-server('관리 패널 열기'·'서버 켜기').</summary>
        InstallServer,
        /// <summary>방화벽 여는 방법 ↗ — 설명서 firewall(관리 패널 '기기 연결'의 같은 링크).</summary>
        Firewall,
    }

    /// <summary>원인 판정과 문구(순수, EditMode ServerCauseTests).</summary>
    public static class ServerCauseModel
    {
        /// <summary>
        /// 원인 판정(스펙 §8-1·§8-2). health = /health 한 번의 결과, isLocal = 서버 주소가 이 컴퓨터, panel = 이 컴퓨터일 때 관리 패널 찾기 결과(찾지 않았으면 NotSearched).
        /// 200 → 없음, 503 준비 중 → 켜는 중, 401·429 → 접속 코드, 그 밖의 응답 → 다른 프로그램, 주소 형식·이름 → 주소, 그 밖(응답 없음)은 이 컴퓨터면 관리 패널 결과로
        /// (없음 → 꺼짐, 멈춤 → 시작 안 됨, 켜는 중 → 켜는 중, 켜지 못함 → 켜지 못함, 준비됨 → 주소·포트, 모름 → 홈에서 확인, 찾지 않음 → 아직 모름 — 단정하지 않는다),
        /// 다른 PC면 거절·닿지 않음.
        /// </summary>
        public static ServerCause Decide(bool isLocal, ServerHealthStatus health, PanelFinding panel)
        {
            switch (health)
            {
                case ServerHealthStatus.Ready: return ServerCause.None;
                case ServerHealthStatus.WarmingUp: return ServerCause.Starting;
                case ServerHealthStatus.AccessDenied: return ServerCause.AccessRejected;
                case ServerHealthStatus.RateLimited: return ServerCause.AccessThrottled;
                case ServerHealthStatus.OtherResponse: return ServerCause.OtherProgram;
                case ServerHealthStatus.BadAddress: return ServerCause.AddressInvalid;
                case ServerHealthStatus.NameNotResolved: return ServerCause.AddressNotFound;
            }
            if (!isLocal) return health == ServerHealthStatus.Refused ? ServerCause.RemoteRefused : ServerCause.RemoteUnreachable;
            switch (panel)
            {
                case PanelFinding.Stopped: return ServerCause.LocalStopped;
                case PanelFinding.Unknown: return ServerCause.LocalPanelUnknown;
                case PanelFinding.Starting: return ServerCause.Starting;
                case PanelFinding.Failed: return ServerCause.LocalFailed;
                case PanelFinding.Ready: return ServerCause.LocalReadyUnreachable;
                case PanelFinding.NotFound: return ServerCause.LocalOff;   // 관리 패널도 없다(가장 흔한 원인)
                default: return ServerCause.LocalUnchecked;                // 찾지 않았다 — 꺼짐이라 단정하지 않는다(C3 검토 후속 M2)
            }
        }

        /// <summary>
        /// 원인을 정하기 전에 /health를 한 번 더 볼까 — 관리 패널은 '준비됨'인데 닿지 못함(L5 나)일 때만. 관리 패널을 찾는 사이(포트마다 몇 초) 서버가 막 준비됐을 수
        /// 있다(C3 검토 후속 M1 — 낡은 결과로 틀린 원인을 보였다).
        /// </summary>
        public static bool ShouldRecheckHealth(ServerCause cause) => cause == ServerCause.LocalReadyUnreachable;

        /// <summary>기다리는 화면인가(L3 — [다시 시도] 없이 [서버 없이 시작]만, 실패로 세지 않는다).</summary>
        public static bool IsWaiting(ServerCause cause) => cause == ServerCause.Starting;

        /// <summary>원인별 버튼 — [관리 패널 열기]는 이 컴퓨터일 때만(다른 PC면 버튼 없음).</summary>
        public static CauseAction ActionOf(ServerCause cause, bool isLocal)
        {
            switch (cause)
            {
                case ServerCause.LocalOff:
                case ServerCause.LocalReadyUnreachable:
                case ServerCause.RemoteRefused:
                case ServerCause.RemoteUnreachable:
                case ServerCause.AddressNotFound:
                case ServerCause.AddressInvalid:
                case ServerCause.OtherProgram:
                    return CauseAction.ChangeAddress;
                case ServerCause.LocalStopped:
                case ServerCause.LocalPanelUnknown:
                case ServerCause.Starting:
                case ServerCause.LocalFailed:
                case ServerCause.NotReadyTooLong:
                case ServerCause.LocalUnchecked:
                    return isLocal ? CauseAction.OpenPanel : CauseAction.None;
                case ServerCause.AccessRejected:
                case ServerCause.AccessThrottled:
                    return CauseAction.EnterAccessCode;
                default:
                    return CauseAction.None;
            }
        }

        /// <summary>원인별 설명서 링크 — 꺼짐(L1)·아직 모름은 켜는 방법, 닿지 않음(R2)은 방화벽.</summary>
        public static CauseLink LinkOf(ServerCause cause)
            => cause == ServerCause.LocalOff || cause == ServerCause.LocalUnchecked ? CauseLink.InstallServer
             : cause == ServerCause.RemoteUnreachable ? CauseLink.Firewall
             : CauseLink.None;

        /// <summary>
        /// 제목(시작 화면 첫 줄 — 굵게). address = 화면에 보일 서버 주소(설정의 ip, 앞뒤 공백 없이), elapsedSec = 켜는 중일 때 지난 초(0 이상이면 "… N초"를 붙인다).
        /// 원인 없음은 "".
        /// </summary>
        public static string Title(ServerCause cause, string address, int elapsedSec = -1)
        {
            string a = (address ?? "").Trim();
            switch (cause)
            {
                case ServerCause.LocalOff: return Loc.T("서버가 꺼져 있어요");
                case ServerCause.LocalStopped:
                case ServerCause.LocalPanelUnknown: return Loc.T("서버가 아직 시작되지 않았어요");
                case ServerCause.Starting: return elapsedSec >= 0 ? Loc.F("서버를 켜는 중이에요… {0}초", elapsedSec) : Loc.T("서버를 켜는 중이에요");
                case ServerCause.LocalFailed: return Loc.T("서버를 켜지 못했어요");
                case ServerCause.NotReadyTooLong: return Loc.F("서버가 {0}분 넘게 준비 중이에요", (int)(IntroFlowModel.HealthWarmupMaxSec / 60f));
                case ServerCause.LocalReadyUnreachable: return Loc.T("서버는 켜져 있는데 연결하지 못했어요");
                case ServerCause.RemoteRefused: return Loc.F("서버 PC({0})가 연결을 받지 않아요", a);
                case ServerCause.RemoteUnreachable: return Loc.F("서버 PC({0})에 닿지 못했어요", a);
                case ServerCause.AddressNotFound: return Loc.F("'{0}'라는 주소를 찾지 못했어요", a);
                case ServerCause.AddressInvalid: return Loc.T("서버 주소의 형식이 맞지 않아요");
                case ServerCause.AccessRejected: return Loc.T("서버가 접속을 거절했어요");
                case ServerCause.AccessThrottled: return Loc.T("잠시 접속이 막혔어요");
                case ServerCause.OtherProgram: return Loc.T("이 주소에서 다른 프로그램이 대답했어요");
                case ServerCause.LocalUnchecked: return Loc.T("서버에 연결하지 못했어요");
                default: return "";
            }
        }

        /// <summary>
        /// 본문(시작 화면 둘째 줄부터 — 할 일 한두 문장). isLocal·address = 서버 주소가 이 컴퓨터인가와 화면에 보일 주소 — 다른 PC의 준비 대기 넘김(L5 가)은 그 PC를
        /// 말한다(C3 검토 후속 M8). 원인 없음은 "".
        /// </summary>
        public static string Body(ServerCause cause, bool isLocal = true, string address = "")
        {
            string a = (address ?? "").Trim();
            switch (cause)
            {
                case ServerCause.LocalOff:
                    return Loc.F("이 컴퓨터에서 서버가 실행되고 있지 않아요. 서버(관리 패널)를 켜고 {0}에서 [{1}]을 눌러 주세요. 서버를 다른 컴퓨터에 두셨다면 주소를 바꿔 주세요.",
                        PanelScreens.Home, PanelScreens.Start);
                case ServerCause.LocalStopped:
                    return Loc.F("관리 패널은 켜져 있어요. 관리 패널 {0}에서 [{1}]을 눌러 주세요.", PanelScreens.Home, PanelScreens.Start);
                case ServerCause.LocalPanelUnknown:
                    return Loc.F("관리 패널은 켜져 있어요. 관리 패널 {0}에서 서버 상태를 확인해 주세요.", PanelScreens.Home);
                case ServerCause.Starting:
                    return Loc.T("대화 모델을 불러오고 있어요. 모델 크기에 따라 30초에서 몇 분 걸려요.");
                case ServerCause.LocalFailed:   // 카드 이름은 관리 패널 홈의 그 카드 머리글 그대로(PanelScreens.ProblemCard — 게이트 ④가 대조, C3 검토 후속 M8)
                    return Loc.F("관리 패널 {0}의 '{1}' 카드에서 원인과 해결 방법을 확인해 주세요.", PanelScreens.Home, PanelScreens.ProblemCard);
                case ServerCause.NotReadyTooLong:
                    return isLocal ? Loc.T("관리 패널에서 진행 상황을 확인해 주세요.") : Loc.F("서버 PC({0})의 관리 패널에서 진행 상황을 확인해 주세요.", a);
                case ServerCause.LocalReadyUnreachable:   // '기기 연결'에서 다른 기기 접속을 켜면 서버가 이 컴퓨터의 네트워크 주소로 열릴 수 있다 — 주소와 포트를 함께(M8)
                    return Loc.F("서버 주소와 포트 번호가 관리 패널 '{0}'에 나오는 것과 같은지 확인해 주세요(기본 포트 {1}).", PanelScreens.Devices, IntroFlowModel.DefaultServerPort);
                case ServerCause.RemoteRefused:
                    return Loc.F("서버 PC 관리 패널에서 [{0}]을 눌렀는지, '{1}'에서 '{2}'을 켰는지, 포트 번호가 맞는지(기본 {3}) 확인해 주세요.",
                        PanelScreens.Start, PanelScreens.Devices, PanelScreens.AllowRemote, IntroFlowModel.DefaultServerPort);
                case ServerCause.RemoteUnreachable:
                    return Loc.T("주소가 맞는지, 두 컴퓨터가 같은 공유기(네트워크)에 있는지, 서버 PC의 Windows 방화벽이 막고 있지 않은지 확인해 주세요.");
                case ServerCause.AddressNotFound:
                    return Loc.F("서버 PC 관리 패널의 '{0}'에 나오는 주소를 넣어 주세요.", PanelScreens.Devices);
                case ServerCause.AddressInvalid:   // 형식 오류와 연결할 수 없는 '아무 주소'(0.0.0.0·:: — IntroFlowModel.IsUnspecifiedHost, M8)
                    return Loc.F("이 컴퓨터의 서버면 서버 주소 칸을 비워 두고, 다른 PC의 서버면 그 PC 관리 패널의 '{0}'에 나오는 주소를 넣어 주세요.", PanelScreens.Devices);
                case ServerCause.AccessRejected:
                    return Loc.F("접속 코드가 맞지 않아요. 서버 PC 관리 패널의 '{0}'에서 코드를 확인해 넣어 주세요.", PanelScreens.Devices);
                case ServerCause.AccessThrottled:
                    return Loc.T("접속 코드가 여러 번 틀렸어요. 1분쯤 뒤에 다시 시도해 주세요.");
                case ServerCause.OtherProgram:
                    return Loc.T("서버 주소와 포트 번호를 확인해 주세요.");
                case ServerCause.LocalUnchecked:
                    return Loc.F("서버(관리 패널)가 켜져 있는지 확인해 주세요. 관리 패널 {0}에서 서버 상태를 볼 수 있어요.", PanelScreens.Home);
                default:
                    return "";
            }
        }

        /// <summary>
        /// 서버 연결 탭 상태 줄·상태등 풍선에 붙이는 짧은 원인 한 줄(스펙 §8-6) — 제목에서 초를 뺀 것. 관리 패널을 찾지 않은 이 컴퓨터(LocalUnchecked)는 원인을
        /// 단정하지 않고 할 일을 말한다(C3 검토 후속 M2 — 찾지 않았는데 "서버가 꺼져 있어요"라고 했다). 원인 없음은 "".
        /// </summary>
        public static string ShortLine(ServerCause cause, string address)
            => cause == ServerCause.LocalUnchecked ? Loc.T("관리 패널에서 서버가 켜져 있는지 확인해 주세요") : Title(cause, address);

        /// <summary>서버 연결 탭 상태 줄 — "연결 끊김 — {원인}"(원인이 없으면 "연결 끊김").</summary>
        public static string DisconnectedLine(ServerCause cause, string address)
        {
            var line = ShortLine(cause, address);
            return line.Length == 0 ? Loc.T("연결 끊김") : Loc.F("연결 끊김 — {0}", line);
        }

        /// <summary>서버 연결 탭 상태 줄 — 처음 확인하는 동안(스펙 §3-5 — 옛 "확인중..").</summary>
        public static string CheckingLine => Loc.T("확인 중…");

        /// <summary>서버 연결 탭 상태 줄 — 연결됨(뒤에 버전·외부 서비스 꼬리가 붙는다, 옛 "정상").</summary>
        public static string ConnectedLine => Loc.T("연결됨");

        /// <summary>서버 연결 탭 상태 줄 — [서버 다시 시작] 요청이 받아들여졌다(옛 "재시작중..").</summary>
        public static string RestartingLine => Loc.T("다시 시작하는 중…");

        /// <summary>서버 연결 탭 상태 줄 — [서버 다시 시작] 요청이 실패했다(옛 "오류 발생", 응답 코드는 '▸ 자세히' — RestartDetail).</summary>
        public static string RestartFailedLine => Loc.T("서버를 다시 시작하지 못했어요");

        /// <summary>[서버 다시 시작] 실패의 '▸ 자세히' 원문 — 응답 코드(있으면)와 오류 글(있으면). 둘 다 없으면 "".</summary>
        public static string RestartDetail(long code, string error)
        {
            var lines = new List<string>();
            if (code > 0) lines.Add(Loc.F("결과: 응답 코드 {0}", code));
            if (!string.IsNullOrEmpty(error)) lines.Add(Loc.F("원문: {0}", error));
            return string.Join("\n", lines);
        }

        /// <summary>원인별 버튼 글. 없음은 "".</summary>
        public static string ActionLabel(CauseAction action)
        {
            switch (action)
            {
                case CauseAction.ChangeAddress: return Loc.T("서버 주소 바꾸기");
                case CauseAction.OpenPanel: return Loc.T("관리 패널 열기");
                case CauseAction.EnterAccessCode: return Loc.T("접속 코드 넣기");
                default: return "";
            }
        }

        /// <summary>설명서 링크 글(관리 패널과 같이 화살표는 번역 밖). 없음은 "".</summary>
        public static string LinkLabel(CauseLink link)
        {
            switch (link)
            {
                case CauseLink.InstallServer: return Loc.T("켜는 방법 보기") + " ↗";
                case CauseLink.Firewall: return Loc.T("방화벽 여는 방법") + " ↗";
                default: return "";
            }
        }

        /// <summary>설명서 페이지(파일 경로, 확장자 없음 — Layout/GuideSource.DocPageUrl에 넘긴다). 없음은 "".</summary>
        public static string LinkPage(CauseLink link)
            => link == CauseLink.InstallServer ? "getting-started/install-server" : link == CauseLink.Firewall ? "firewall" : "";

        /// <summary>실패 화면 맨 아래 안내(스펙 §8-2) — 메인 화면이 1~20초마다 다시 접속한다.</summary>
        public static string Footnote => Loc.T("서버 없이 시작해도 돼요. 서버가 켜지면 저절로 연결돼요.");

        /// <summary>[관리 패널 열기]가 창도 포트도 찾지 못했을 때 버튼 아래 한 줄(스펙 §8-4 — 아무것도 실행하지 않는다). 뒤에 [켜는 방법 보기 ↗].</summary>
        public static string PanelNotRunning => Loc.T("관리 패널이 꺼져 있어요. 서버를 켜는 방법은 설명서를 봐 주세요.");

        /// <summary>서버 연결 탭 — 서버가 이 컴퓨터일 때 [관리 패널 열기] 줄의 글.</summary>
        public static string LocalPanelHint => Loc.T("서버 켜기·끄기와 서버 설정은 관리 패널에서 해요.");

        /// <summary>서버 연결 탭 — 서버가 다른 PC일 때 버튼 대신(스펙 §8-4 1, 공통 §3).</summary>
        public static string RemotePanelHint(string address) => Loc.F("서버 PC({0})의 관리 패널에서 바꿀 수 있어요.", (address ?? "").Trim());

        /// <summary>
        /// 캐릭터 탭 맨 위 안내 줄(스펙 §3-1, 캐릭터 앱 C4a — 공통 §3 "캐릭터가 누구인지는 서버에") — 서버가 이 컴퓨터면 이 글 옆에 [관리 패널 열기].
        /// </summary>
        public static string CharacterTabHint => Loc.T("이름·성격·목소리는 서버에서 정해요.");

        /// <summary>
        /// 캐릭터 탭 안내 줄 — 서버가 다른 PC일 때(버튼 없이 두 문장: 안내 + 그 PC의 관리 패널). 두 문장을 한 번역 키로 둔다 — 서버 연결 탭의 같은 둘째 문장
        /// (RemotePanelHint)과 따로 번역해 영어가 앞 문장의 셋(이름·성격·목소리)을 "them"으로 받게(C4a 검토 후속 — 전에는 "…You can change it…"였다).
        /// </summary>
        public static string CharacterTabRemoteHint(string address)
            => Loc.F("이름·성격·목소리는 서버에서 정해요. 서버 PC({0})의 관리 패널에서 바꿀 수 있어요.", (address ?? "").Trim());

        /// <summary>
        /// '▸ 자세히'에 펼칠 원문 — 시도한 주소, 결과(응답 코드 또는 갈래 이름), 원문 오류 글, 관리 패널을 찾은 결과(찾았으면 주소와 판정). 화면 글 검사 밖(UiTextRole.Detail).
        /// 0값 결과(아직 확인 전)도 받는다 — HealthProbe의 주소·원문은 0값에서도 빈 글이다(C3 검토 후속 M6).
        /// </summary>
        public static string Detail(HealthProbe probe, PanelFinding panel, string panelUrl)
        {
            var lines = new List<string>();
            if (probe.Url.Length > 0) lines.Add(Loc.F("시도한 주소: {0}", probe.Url));
            lines.Add(probe.Code > 0 ? Loc.F("결과: 응답 코드 {0}", probe.Code) : Loc.F("결과: {0}", probe.Status));
            if (probe.Error.Length > 0) lines.Add(Loc.F("원문: {0}", probe.Error));
            if (panel == PanelFinding.NotFound) lines.Add(Loc.T("관리 패널: 찾지 못함"));
            else if (panel != PanelFinding.NotSearched) lines.Add(Loc.F("관리 패널: {0} — {1}", panelUrl ?? "", panel));
            return string.Join("\n", lines);
        }
    }
}
