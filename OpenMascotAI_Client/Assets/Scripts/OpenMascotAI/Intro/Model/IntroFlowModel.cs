// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/IntroFlowModel.cs
// 인트로 흐름의 순수 로직 — 단계 열거(IntroStep)·실패 종류(IntroFailure)·전이·상태/실패 문구(사유별)·버튼 라벨·/health URL·
// 서버 준비 판정(503 warming_up)과 대기·자동 진행 시간·VAD 경로.
// IntroFlowController가 매 단계 부른다. 엔진 비의존 어셈블리라 EditMode 테스트가 문구·전이를 검사한다.
// EN: Pure intro-flow rules: step/failure enums, transitions, status and failure copy, button labels, health URL and
//     VAD path. Consumed by IntroFlowController; engine-free so EditMode tests cover it.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Intro
{
    /// <summary>인트로 체크 단계. 순서: LoadSettings → UpdateCheck → ServerHealth → VadEnsure → Done.
    /// UpdateCheck는 설정 뒤(토글·건너뛴 버전), 서버 앞(서버가 꺼져 있어도 업데이트는 돼야 한다).</summary>
    public enum IntroStep { LoadSettings, UpdateCheck, ServerHealth, VadEnsure, Done }

    /// <summary>멈춤을 유발하는 실패 종류. LoadSettings는 실패 경로가 없다(settings.json 동기 로드 — 손상·읽기 실패도 기본값으로 기동).
    /// Update는 '확인' 실패가 아니라 사용자가 [지금 업데이트]를 누른 뒤의 실패만이다(확인 실패는 조용히 통과).
    /// 서버 실패의 원인(꺼짐·준비 대기 시간 초과·접속 코드 거절 등 11칸)은 실패 종류가 아니라 ServerCause가 가른다(캐릭터 앱 C3 — 옛 ServerNotReady·AccessDenied).</summary>
    public enum IntroFailure
    {
        /// <summary>실패 아님.</summary>
        None,
        /// <summary>서버에 붙지 못했다 — 원인은 ServerCause.</summary>
        Server,
        /// <summary>VAD 모델을 확보하지 못했다.</summary>
        Download,
        /// <summary>[지금 업데이트] 뒤의 업데이트 실패.</summary>
        Update,
    }

    /// <summary>
    /// /health 한 번의 결과(D21, 스펙 2026-10-16 character-app-ui §8-1) — 응답 코드와 전송 오류를 시작 화면·서버 연결 탭의 원인 판정(ServerCause)이 쓰는 갈래로
    /// 나눈다. 0값은 실패 — 초기화 안 된 값이 준비됨으로 읽히지 않게(K3 검토). 앞 넷의 자리는 그대로 두고 갈래를 뒤에 더했다(캐릭터 앱 C3).
    /// </summary>
    public enum ServerHealthStatus
    {
        /// <summary>그 밖의 전송 오류 — 아래 연결 거절·시간 초과·주소 못 찾음으로 나누지 못한 것(응답 없음).</summary>
        Failed,
        /// <summary>200 — 준비됨.</summary>
        Ready,
        /// <summary>503 + {"status":"warming_up"} — 서버가 모델을 올리는 중.</summary>
        WarmingUp,
        /// <summary>401 — 접속 코드가 없거나 틀렸다(보안 S2 2단계).</summary>
        AccessDenied,
        /// <summary>429 — 틀린 시도가 많아 서버가 이 주소를 잠시 막았다.</summary>
        RateLimited,
        /// <summary>그 밖의 응답 코드(404·500·준비 표지 없는 503 등) — 그 주소에서 다른 프로그램이 대답했다.</summary>
        OtherResponse,
        /// <summary>연결 거절 — 그 주소·포트에서 아무것도 듣고 있지 않다.</summary>
        Refused,
        /// <summary>시간 초과 — 그 주소에 닿지 못했다.</summary>
        TimedOut,
        /// <summary>주소(이름)를 찾지 못했다.</summary>
        NameNotResolved,
        /// <summary>주소 형식이 맞지 않아 요청을 만들지 못했다(주소에서 예외).</summary>
        BadAddress,
    }

    /// <summary>
    /// /health 한 번의 결과와 '▸ 자세히'에 보일 원문 — 시도한 주소·응답 코드·전송 오류 글(스펙 §8-2). 0값은 실패이고, 0값에서도 주소·원문은 빈 글이다(C3 검토 후속 M6 —
    /// 확인 전의 0값을 읽으면 null이었다).
    /// </summary>
    public readonly struct HealthProbe
    {
        /// <summary>결과 갈래.</summary>
        public readonly ServerHealthStatus Status;
        /// <summary>응답 코드(응답이 없으면 0).</summary>
        public readonly long Code;
        readonly string _url, _error;

        /// <summary>시도한 주소(/health URL — 접속 코드는 머리글이라 들어 있지 않다). 없으면 "".</summary>
        public string Url => _url ?? "";
        /// <summary>전송 오류·응답 줄의 원문(UnityWebRequest.error 등). 없으면 "".</summary>
        public string Error => _error ?? "";

        /// <summary>필드를 그대로 채운다(null 글은 "").</summary>
        public HealthProbe(ServerHealthStatus status, string url, long code, string error)
        {
            Status = status;
            Code = code;
            _url = url ?? "";
            _error = error ?? "";
        }
    }

    /// <summary>인트로 흐름의 순수 로직 — 전이·문구·버튼 구성·경로/URL 조립.
    /// 문구는 캐릭터 앱 사용자 중심 UI 설계(스펙 2026-10-16 character-app-ui §5-2·§8 — 해요체, 무슨 일인지 + 할 일)가 단일 출처다. 2026-09-29 G14("인트로 기존 문구
    /// 유지")는 그 설계로 대체됐다(캐릭터 앱 C3). 서버 실패 화면의 원인별 문구는 ServerCauseModel.</summary>
    public static class IntroFlowModel
    {
        /// <summary>다음 단계 — 선형 순서. Done 이후는 Done.</summary>
        public static IntroStep Next(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => IntroStep.UpdateCheck,
            IntroStep.UpdateCheck  => IntroStep.ServerHealth,
            IntroStep.ServerHealth => IntroStep.VadEnsure,
            _                      => IntroStep.Done,
        };

        /// <summary>단계 진행 중 로딩 문구(스펙 §5-2). Done은 "시작할게요…".</summary>
        public static string StatusText(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => Loc.T("설정을 불러오는 중이에요…"),
            IntroStep.UpdateCheck  => Loc.T("새 버전을 확인하는 중이에요…"),
            IntroStep.ServerHealth => Loc.T("서버를 찾는 중이에요…"),
            IntroStep.VadEnsure    => Loc.T("음성 인식에 필요한 파일을 확인하는 중이에요…"),
            _                      => Loc.T("시작할게요…"),
        };

        /// <summary>단계가 실패했을 때의 실패 종류. LoadSettings·Done은 None.</summary>
        public static IntroFailure FailureFor(IntroStep step) => step switch
        {
            IntroStep.UpdateCheck  => IntroFailure.Update,
            IntroStep.ServerHealth => IntroFailure.Server,
            IntroStep.VadEnsure    => IntroFailure.Download,
            _                      => IntroFailure.None,
        };

        /// <summary>실패 화면의 안내 문구(받기·업데이트 실패). 서버 실패는 원인 화면(ServerCauseModel의 제목·본문)이 대신하므로 빈 문자열, None도 빈 문자열.</summary>
        public static string FailureText(IntroFailure failure) => failure switch
        {
            IntroFailure.Download => Loc.T("말 시작·끝 감지 파일을 받지 못했어요. 인터넷 연결을 확인해 주세요."),
            IntroFailure.Update   => Loc.T("업데이트하지 못했어요. 인터넷 연결을 확인해 주세요."),
            _                     => "",
        };

        /// <summary>
        /// 실패 화면 문구 — 사유별(A8 #17). 다운로드·업데이트의 네트워크 사유(또는 사유 없음)는 위 기본 문구이고, 쓰기 권한·디스크 공간·멈춤·무결성·그 밖의 사유에는
        /// 그 사유의 할 일을 쓴다(파일 이름 대신 '말 시작·끝 감지 파일' — 스펙 §5-2). 서버 실패는 사유와 무관하다.
        /// </summary>
        public static string FailureText(IntroFailure failure, DownloadFailureKind kind)
        {
            int stallSec = (int)DownloadStallWatch.StallSec;
            if (failure == IntroFailure.Download)
            {
                switch (kind)
                {
                    case DownloadFailureKind.WriteDenied: return Loc.T("말 시작·끝 감지 파일을 저장하지 못했어요. 앱 폴더와 사용자 폴더에 쓸 권한이 있는지 확인해 주세요.");
                    case DownloadFailureKind.DiskFull: return Loc.T("디스크 공간이 모자라 말 시작·끝 감지 파일을 저장하지 못했어요. 공간을 비워 주세요.");
                    case DownloadFailureKind.Stalled: return Loc.F("말 시작·끝 감지 파일 받기가 {0}초 넘게 멈췄어요. 인터넷 연결을 확인해 주세요.", stallSec);
                    case DownloadFailureKind.Integrity: return Loc.T("받은 말 시작·끝 감지 파일이 올바르지 않아요. 다시 시도해 주세요.");
                    case DownloadFailureKind.Other: return Loc.T("말 시작·끝 감지 파일을 준비하지 못했어요. 다시 시도해 주세요.");
                }
            }
            else if (failure == IntroFailure.Update)
            {
                switch (kind)
                {
                    case DownloadFailureKind.WriteDenied: return Loc.T("앱 폴더에 쓸 수 없어 업데이트하지 못했어요. 쓸 수 있는 폴더로 옮기거나 권한을 확인해 주세요.");
                    case DownloadFailureKind.DiskFull: return Loc.T("디스크 공간이 모자라 업데이트하지 못했어요. 공간을 비워 주세요.");
                    case DownloadFailureKind.Stalled: return Loc.F("업데이트 받기가 {0}초 넘게 멈췄어요. 인터넷 연결을 확인해 주세요.", stallSec);
                    case DownloadFailureKind.Integrity: return Loc.T("받은 업데이트 파일이 올바르지 않아요. 다시 시도해 주세요.");
                    case DownloadFailureKind.Other: return Loc.T("업데이트를 적용하지 못했어요. 다시 시도해 주세요.");
                }
            }
            return FailureText(failure);   // 네트워크·사유 없음은 기본 문구(서버 실패는 빈 문자열 — 원인 화면)
        }

        /// <summary>/health 재확인 간격(초) — 서버를 켜는 중(503 또는 관리 패널 '켜는 중')인 동안.</summary>
        public const float HealthRetryIntervalSec = 2f;
        /// <summary>서버를 켜는 동안 관리 패널 상태를 다시 읽는 간격(초, 스펙 §8-2 L3 — 이 컴퓨터일 때만).</summary>
        public const float PanelRecheckSec = 5f;
        /// <summary>켜는 중인 서버를 기다리는 최대 시간(초) — 넘기면 원인 화면 L5 가(ServerCause.NotReadyTooLong).</summary>
        public const float HealthWarmupMaxSec = 180f;
        /// <summary>서버 실패 화면에서 자동으로 [서버 없이 시작]하기까지(초) — 메인 씬이 어차피 다시 접속한다. 원인별 버튼·'▸ 자세히'를 누르면 멈춘다(스펙 §8-3).</summary>
        public const float AutoContinueSec = 30f;
        /// <summary>
        /// 먼저 띄워 둔 /health 결과를 그대로 쓸 수 있는 나이(초) — 요청 시간 제한(IntroFlowController.HealthTimeoutSec)과 같다. 업데이트 질문 화면에서 기다린 사이 서버가
        /// 켜졌을 수 있어 그보다 오래된 결과는 버리고 다시 묻는다(C3 검토 후속 M1).
        /// </summary>
        public const float HealthProbeFreshSec = 3f;

        /// <summary>takenAt(초)에 받은 /health 결과를 now(초)에 그대로 써도 되는가 — HealthProbeFreshSec 안이면(시계가 거꾸로 가도 쓴다).</summary>
        public static bool IsProbeFresh(double takenAt, double now) => now - takenAt <= HealthProbeFreshSec;

        /// <summary>서버가 준비 중일 때 주는 503 본문의 표지 — {"status":"warming_up"}(서버 /health). JSON 키 기준으로 본다(콜론 앞뒤 공백 허용).</summary>
        static readonly System.Text.RegularExpressions.Regex WarmingUpBody =
            new System.Text.RegularExpressions.Regex(@"""status""\s*:\s*""warming_up""", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>
        /// /health 결과 분류(스펙 §8-1). 전송 오류면 오류 글(error — UnityWebRequest.error)로 연결 거절·시간 초과·주소 못 찾음·그 밖(ClassifyTransport), 200이면 Ready,
        /// 401이면 AccessDenied, 429면 RateLimited, 503이고 본문에 "status":"warming_up"이 있으면 WarmingUp, 그 밖의 응답 코드(그 본문이 없는 503·404 등)는
        /// OtherResponse. 본문 판정은 503에만 적용한다 — 다른 응답 본문의 같은 글자나 프록시의 503을 준비 중으로 오인해 180초를 기다리지 않게(K3 검토).
        /// </summary>
        public static ServerHealthStatus ClassifyHealth(long responseCode, bool transportError, string body, string error = null)
        {
            if (transportError) return ClassifyTransport(error);
            if (responseCode == 200) return ServerHealthStatus.Ready;
            if (responseCode == 401) return ServerHealthStatus.AccessDenied;   // 접속 코드 거부(보안 S2 2단계)
            if (responseCode == 429) return ServerHealthStatus.RateLimited;    // 틀린 시도가 많아 잠시 막힘
            if (responseCode == 503 && body != null && WarmingUpBody.IsMatch(body)) return ServerHealthStatus.WarmingUp;
            return responseCode > 0 ? ServerHealthStatus.OtherResponse : ServerHealthStatus.Failed;
        }

        /// <summary>
        /// 전송 오류 글 → 갈래(스펙 §8-1): "Cannot resolve destination host" → 주소 못 찾음, "Request timeout" → 시간 초과, "Cannot connect to destination host" → 연결 거절,
        /// 그 밖·없음 → Failed. 대소문자는 보지 않는다. 실빌드(IL2CPP)에서 세 경우의 글이 이와 같은지 확인한다(스펙 §15 — 캐릭터 앱 C3 Task 8).
        /// </summary>
        public static ServerHealthStatus ClassifyTransport(string error)
        {
            var e = (error ?? "").ToLowerInvariant();
            if (e.Contains("resolve")) return ServerHealthStatus.NameNotResolved;
            if (e.Contains("timeout") || e.Contains("timed out")) return ServerHealthStatus.TimedOut;
            if (e.Contains("cannot connect") || e.Contains("refused")) return ServerHealthStatus.Refused;
            return ServerHealthStatus.Failed;
        }

        /// <summary>응답을 받지 못한 결과인가(연결 거절·시간 초과·주소 못 찾음·주소 형식·그 밖의 전송 오류) — 이 컴퓨터면 관리 패널을 찾아 원인을 가른다.</summary>
        public static bool IsTransportFailure(ServerHealthStatus status)
            => status == ServerHealthStatus.Failed || status == ServerHealthStatus.Refused || status == ServerHealthStatus.TimedOut
               || status == ServerHealthStatus.NameNotResolved || status == ServerHealthStatus.BadAddress;

        /// <summary>서버가 접속 코드 때문에 받아 주지 않은 결과인가(401·429) — 다시 물어도 실패만 쌓이니 기다리지 않는다.</summary>
        public static bool IsAccessProblem(ServerHealthStatus status)
            => status == ServerHealthStatus.AccessDenied || status == ServerHealthStatus.RateLimited;

        /// <summary>서버 준비 대기 중 상태 문구 — 경과 초를 붙여 멈춘 것이 아님을 보인다(원인 화면 L3의 제목과 같은 말 — ServerCauseModel.Title).</summary>
        public static string WarmingUpText(int elapsedSec) => ServerCauseModel.Title(ServerCause.Starting, "", elapsedSec);

        /// <summary>자동 진행 카운트다운 중인 [서버 없이 시작] 라벨 — "서버 없이 시작 (27초)".</summary>
        public static string CountdownLabel(string continueLabel, int remainingSec) => Loc.F("{0} ({1}초)", continueLabel, remainingSec);

        /// <summary>앱 폴더에 쓸 수 없을 때 기동 뒤 한 번 띄우는 말풍선(A8 #17) — 사람 이름 없이.</summary>
        public static string AppFolderNotWritableNotice => Loc.T("앱 폴더에 쓸 수 없어 자동 업데이트를 할 수 없어요. 쓰기 가능한 폴더(예: 문서)로 옮기면 업데이트할 수 있어요.");

        /// <summary>실패 화면의 계속 버튼 라벨 — 무엇 없이 시작하는지 말한다(스펙 §5-2·§5-3: 서버 없이 시작·음성 인식 없이 시작·업데이트 없이 시작).</summary>
        public static string ContinueLabel(IntroFailure failure) => failure switch
        {
            IntroFailure.Download => Loc.T("음성 인식 없이 시작"),
            IntroFailure.Update   => Loc.T("업데이트 없이 시작"),
            _                     => Loc.T("서버 없이 시작"),
        };

        /// <summary>서버를 켜는 중 화면(원인 화면 L3)의 건너뛰기 버튼 라벨(K3 후속) — 실패 화면과 같은 [서버 없이 시작].
        /// 최대 180초(+실패 화면 30초)를 기다리지 않고 메인 씬으로 — 메인 씬이 서버에 어차피 다시 접속한다.</summary>
        public static string WarmingUpSkipLabel => ContinueLabel(IntroFailure.Server);

        /// <summary>실패 화면의 다시 시도 버튼 라벨(스펙 §5-3 — 다시 시도 / Try again).</summary>
        public static string RetryLabel => Loc.T("다시 시도");

        /// <summary>말 시작·끝 감지 파일(VAD 모델)을 받는 동안 진행 바 위 왼쪽 글(스펙 §5-2 — 파일 이름 대신 '말 감지 파일').</summary>
        public static string VadDownloadLabel => Loc.T("말 감지 파일 받는 중");

        /// <summary>말 시작·끝 감지 파일을 받는 동안 상태 글.</summary>
        public static string VadDownloadStatus => Loc.T("음성 인식에 필요한 파일을 받는 중이에요…");

        /// <summary>설정에 ip가 비어 있을 때의 /health 대상 호스트.</summary>
        public const string DefaultServerIp = "localhost";
        /// <summary>설정에 port가 비어 있을 때의 /health 대상 포트(서버 기본 3545).</summary>
        public const string DefaultServerPort = "3545";

        /// <summary>구 IntroHealthCheck/MySQLManager.CheckServerHealth와 동일 규칙의 /health URL.
        /// ip/port가 비어 있으면(신규 설치·손상 설정) 기본 로컬 서버로 폴백해 유효한 URI를 보장한다.</summary>
        public static string HealthUrl(string ip, string port)
        {
            if (string.IsNullOrWhiteSpace(ip)) ip = DefaultServerIp;
            if (string.IsNullOrWhiteSpace(port)) port = DefaultServerPort;
            return $"http://{ip.Trim()}:{port.Trim()}/health";
        }

        /// <summary>
        /// /health 주소로 요청을 만들 수 있는가(스펙 §8-1 — 주소 형식 오류는 '주소 문제'). 공백·금지 문자가 든 주소("bad host")·빈 호스트·숫자가 아닌 포트는
        /// false — 그때는 요청을 보내지 않고 원인 '주소 형식'으로 간다(UnityWebRequest가 예외를 던지는지·오류 글이 무엇인지에 기대지 않는다, 캐릭터 앱 C3).
        /// 이름을 찾을 수 있는지는 요청이 가린다(주소 못 찾음). 연결할 수 없는 '아무 주소'(0.0.0.0·:: — 서버가 듣는 자리로는 쓰지만 연결 대상은 아니다)도 false
        /// (C3 검토 후속 M8 — Windows는 연결을 거절해 '서버가 꺼져 있어요'로 잘못 보였다).
        /// </summary>
        public static bool IsWellFormedHealthUrl(string url)
            => System.Uri.TryCreate(url, System.UriKind.Absolute, out var u) && u.Scheme == System.Uri.UriSchemeHttp && u.Host.Length > 0
               && !IsUnspecifiedHost(u.Host);

        /// <summary>'아무 주소'(0.0.0.0·::, 대괄호 IPv6 표기 포함)인가.</summary>
        public static bool IsUnspecifiedHost(string host)
        {
            var h = (host ?? "").Trim();
            if (h.Length >= 2 && h[0] == '[' && h[h.Length - 1] == ']') h = h.Substring(1, h.Length - 2);
            return System.Net.IPAddress.TryParse(h, out var a)
                   && (a.Equals(System.Net.IPAddress.Any) || a.Equals(System.Net.IPAddress.IPv6Any));
        }

        /// <summary>구 MicrophoneRecord.IsExistedVadFind와 동일 규칙의 VAD 모델 전체 경로(루트/Vad/파일). 앱 폴더·사용자 폴더 두 후보 모두 이 규칙(VadModelLocation).</summary>
        public static string VadModelPath(string streamingAssetsPath, string fileName) =>
            Path.Combine(streamingAssetsPath, "Vad", fileName);
    }
}
