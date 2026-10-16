// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Access.cs
// ServerClient의 접속 토큰 조각(보안 S2 2단계) — 설정의 토큰을 HTTP 요청의 Authorization: Bearer 머리글(Authorize)과 음성 파일 주소의
// token= 쿼리(AudioUrl)에 싣고, 웹소켓 접속 주소에는 접속하는 순간에만 token=을 붙인다(직렬화 필드·로그에는 토큰 없는 주소만 남긴다).
// 접속이 실패하면 ClientWebSocket 예외에 응답 코드가 남지 않으므로 /health를 한 번 물어(ProbeAccessAsync) 토큰 거부(401)·실패 많음(429)을
// 가른다. 거부면 상태 줄·상태등·한 번 안내로 알리고, 웹소켓을 다시 열기 전에 /health로 먼저 확인하며 재접속을 길게 미룬다
// (Protocol.AccessProbe — 서버의 주소별 1분 10회 실패 한도를 넘지 않게, S7 검토 (d)). 같은 확인의 결과(갈래·주소·응답 코드·오류 글 — IntroFlowModel.ClassifyHealth)는
// 끊긴 원인으로 남긴다(Cause 조각 — 상태 줄 "연결 끊김 — {원인}", 스펙 2026-10-16 character-app-ui §8-6, 캐릭터 앱 C3). 서버 설정을 바꾸면 기존 연결을 닫은 뒤 기다리던
// 재접속을 깨운다(Protocol.ReconnectWaker — 깨운 루프는 그 호출이 끝난 다음 차례에 이어진다, K8 검토 1).
// Transport 조각(ConnectLoop·ConnectOnce·ReceiveLoop·CheckHealthAndLog·ApplyServerSettingsAndReconnect)이 부른다. 토큰 값은 어디에도 출력하지 않는다.
// EN: Access-token partial (security S2 step 2): adds the Bearer header to HTTP requests and token= to audio URLs, appends token= to
//     the WebSocket URL only at connect time, and after a failed connect probes /health to tell a rejected token (401) or a
//     rate-limited address (429) apart, then reports it and backs off (probing before reopening the socket). Never logs the token.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Intro;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 접속 토큰(머리글·쿼리·거부 판정·재접속 간격) 부분(partial).</summary>
    public partial class ServerClient
    {
        /// <summary>접속 실패 뒤 /health 확인 한 번의 결과.</summary>
        private readonly struct AccessProbeResult
        {
            /// <summary>판정.</summary>
            public readonly AccessVerdict Verdict;
            /// <summary>429의 Retry-After(초, 없으면 0).</summary>
            public readonly float RetryAfterSec;
            /// <summary>같은 /health 확인의 갈래와 원문 — 끊긴 원인(Cause 조각, 캐릭터 앱 C3).</summary>
            public readonly HealthProbe Health;

            /// <summary>필드를 그대로 채운다.</summary>
            public AccessProbeResult(AccessVerdict verdict, float retryAfterSec, HealthProbe health)
            {
                Verdict = verdict;
                RetryAfterSec = retryAfterSec;
                Health = health;
            }
        }

        /// <summary>/health 확인의 요청 시간 제한(초).</summary>
        private const int AccessProbeTimeoutSec = 3;

        /// <summary>정리된 접속 토큰 — BuildUrlsFromSettings가 설정(server.accessToken)에서 읽는다. 비면 아무것도 싣지 않는다. 로그·직렬화 필드에 쓰지 않는다.</summary>
        private string _accessToken = "";

        /// <summary>마지막 접속 확인에서 서버가 접속 토큰 문제로 거부했는가 — 상태등·트레이 툴팁(Link)이 본다. 메인 스레드에서만 쓴다.</summary>
        private bool _accessDenied;
        /// <summary>마지막 거부 판정(토큰 틀림·실패 많음) — 끊김 정리가 상태 줄에 이유를 남길 때 쓴다.</summary>
        private AccessVerdict _lastDeniedVerdict = AccessVerdict.TokenRejected;

        /// <summary>거부를 본 뒤에는 웹소켓을 열기 전에 /health로 먼저 확인한다 — 틀린 토큰으로 두 번씩 두드려 서버 실패 한도를 빨리 채우지 않게.
        /// ConnectLoop(비동기 루프)와 메인 스레드가 함께 만진다.</summary>
        private volatile bool _probeBeforeConnect;

        /// <summary>서버가 정책 위반(1008)으로 소켓을 닫았다 — 토큰 거부를 그렇게 알리는 서버도 있어 다음 접속 전에 /health로 확인한다.</summary>
        private volatile bool _policyClosed;

        /// <summary>재접속 대기 깨우개 — 서버 설정(주소·토큰)을 바꾸면 길게 기다리던 재접속이 바로 다시 시도한다. 깨운 루프는 깨운 호출이 끝난
        /// 다음 차례에 이어진다(같은 호출 안에서 새 시도를 시작했다가 뒤따르는 "기존 연결 닫기"에 끊기지 않게, K8 검토 1).</summary>
        private readonly ReconnectWaker _reconnectWaker = new ReconnectWaker();

        /// <summary>토큰 거부 뒤 다음 재시도 시각(realtimeSinceStartup, 모르면 0) — 잠시 막힘(429) 상태등 라벨이 남은 초를 보인다(K8 검토 4). 메인 스레드.</summary>
        private float _accessRetryAt;

        /// <summary>잠시 막힘(429) 뒤 다시 시도하기까지 남은 초(올림, 모르거나 지났으면 0) — 상태등 라벨용(Retry-After 반영, K8 검토 4). 메인 스레드.</summary>
        public int AccessRetryInSec => _accessRetryAt > 0f ? Mathf.Max(0, Mathf.CeilToInt(_accessRetryAt - Time.realtimeSinceStartup)) : 0;

        /// <summary>서버 설정 세대 — 설정을 다시 적용할 때마다 오른다(메인 스레드만 쓴다). /health 확인 도중에 바뀌었으면 그 판정은 옛 토큰의 것이라 버린다.</summary>
        private volatile int _accessGen;

        /// <summary>HTTP 요청에 접속 토큰 머리글(Authorization: Bearer)을 단다 — 토큰이 없으면 아무것도 하지 않는다(같은 컴퓨터 서버는 토큰 없이 통과).</summary>
        private void Authorize(UnityWebRequest req)
        {
            var header = ServerUrls.BearerHeader(_accessToken);
            if (header != null && req != null) req.SetRequestHeader("Authorization", header);
        }

        /// <summary>음성 파일 주소 — 기본 URL + 파일명 + token=(토큰이 있을 때). 토큰이 들어 있어 로그에 남기지 않는다.</summary>
        private string AudioUrl(string audioFilename) => ServerUrls.WithToken(httpAudioBase + audioFilename, _accessToken);

        /// <summary>웹소켓 접속 주소 — 토큰이 있으면 접속하는 순간에만 token=을 붙인다(wsUrl 필드에는 토큰이 없다).</summary>
        private string WsConnectUrl => ServerUrls.WithToken(wsUrl, _accessToken);

        /// <summary>
        /// 접속이 실패한 뒤 /health를 한 번 물어 토큰 거부인지 가른다(비동기 루프에서 부른다). UnityWebRequest는 메인 스레드에서만 쓸 수 있어
        /// 코루틴을 메인 큐로 넘기고 결과를 기다린다. 앱이 끝나는 중이거나 제때 답이 없으면 Unreachable(토큰과 무관)로 본다.
        /// </summary>
        private async Task<AccessProbeResult> ProbeAccessAsync()
        {
            var tcs = new TaskCompletionSource<AccessProbeResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            string url = healthUrl;
            _main.Enqueue(() =>
            {
                if (!_run || this == null) { tcs.TrySetResult(NoAnswer(url)); return; }
                StartCoroutine(ProbeAccessRoutine(tcs));
            });
            var done = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(AccessProbeTimeoutSec + 2)));
            return done == tcs.Task ? tcs.Task.Result : NoAnswer(url);
        }

        /// <summary>제때 답이 없거나 확인을 끝까지 하지 못했다 — 토큰과 무관(Unreachable), 원인은 '그 밖의 전송 오류'.</summary>
        private static AccessProbeResult NoAnswer(string url) => new AccessProbeResult(AccessVerdict.Unreachable, 0f, new HealthProbe(ServerHealthStatus.Failed, url, 0, ""));

        /// <summary>
        /// ProbeAccessAsync의 코루틴 본체 — GET /health(토큰 머리글 포함, 3초) → AccessProbe.Classify(토큰 거부)와 IntroFlowModel.ClassifyHealth(끊긴 원인 — 시작 화면과 같은 갈래).
        /// 주소로 요청을 만들지 못하면 '주소 형식'. 어느 경로로 끝나든 tcs를 한 번 채운다.
        /// </summary>
        private IEnumerator ProbeAccessRoutine(TaskCompletionSource<AccessProbeResult> tcs)
        {
            string url = healthUrl;
            if (!IntroFlowModel.IsWellFormedHealthUrl(url))   // 공백·금지 문자가 든 주소 — 요청을 만들지 않는다(시작 화면과 같은 규칙)
            {
                tcs.TrySetResult(new AccessProbeResult(AccessVerdict.Unreachable, 0f, new HealthProbe(ServerHealthStatus.BadAddress, url, 0, "")));
                yield break;
            }
            UnityWebRequest req;
            try { req = UnityWebRequest.Get(url); }
            catch (Exception e)
            {
                tcs.TrySetResult(new AccessProbeResult(AccessVerdict.Unreachable, 0f, new HealthProbe(ServerHealthStatus.BadAddress, url, 0, e.Message)));
                yield break;
            }
            try
            {
                Authorize(req);
                req.timeout = AccessProbeTimeoutSec;
                yield return req.SendWebRequest();
                bool transportError = req.result == UnityWebRequest.Result.ConnectionError
                                      || req.result == UnityWebRequest.Result.DataProcessingError;
                var verdict = AccessProbe.Classify(req.responseCode, transportError);
                float retry = verdict == AccessVerdict.RateLimited ? AccessProbe.ParseRetryAfter(req.GetResponseHeader("Retry-After")) : 0f;
                string body = null;
                try { body = req.downloadHandler != null ? req.downloadHandler.text : null; } catch (Exception) { body = null; }
                var health = new HealthProbe(IntroFlowModel.ClassifyHealth(req.responseCode, transportError, body, req.error), url,
                                             transportError ? 0 : req.responseCode, req.error);
                tcs.TrySetResult(new AccessProbeResult(verdict, retry, health));
            }
            finally
            {
                tcs.TrySetResult(NoAnswer(url));   // 코루틴이 중간에 멈춘 경우의 안전망(이미 채웠으면 무시)
                req.Dispose();
            }
        }

        /// <summary>접속 실패 뒤 확인 결과를 메인 스레드 상태에 반영한다 — 끊긴 원인을 남기고(Cause 조각) 토큰 거부를 판정한다(ApplyAccessVerdict).</summary>
        private void ApplyProbe(AccessProbeResult result, float retryInSec)
        {
            NoteProbe(result.Health);
            ApplyAccessVerdict(result.Verdict, retryInSec);
        }

        /// <summary>
        /// 판정을 메인 스레드 상태에 반영한다 — 거부면 상태 줄(서버 연결 탭)을 "접속 코드가 맞지 않아요"로, 상태등을 거부로 바꾸고 처음 한 번 말풍선으로 알린다.
        /// 거부가 아니면(서버가 꺼졌거나 토큰이 맞았다) 거부 표식을 지우고 상태 줄을 "연결 끊김 — {원인}"으로(Cause 조각 — 처음부터 붙지 못한 기동도 "확인 중…"에
        /// 머물지 않는다, 캐릭터 앱 C3). retryInSec = 다음 재시도까지 기다릴 초(AccessProbe.NextDelay, 429의 Retry-After 반영) — 잠시 막힘 라벨의 남은 초(모르면 0).
        /// </summary>
        private void ApplyAccessVerdict(AccessVerdict verdict, float retryInSec = 0f)
        {
            if (!AccessProbe.IsDenied(verdict))
            {
                _accessDenied = false;
                _accessRetryAt = 0f;
                if (!IsIntroScene()) RefreshCauseLine();
                return;
            }
            if (!_accessDenied) DebugLog.Verbose("[WS] 서버가 접속 토큰을 받지 않음(" + verdict + ") — 재접속을 늦추고 /health로 먼저 확인");
            _accessDenied = true;
            _lastDeniedVerdict = verdict;
            _accessRetryAt = retryInSec > 0f ? Time.realtimeSinceStartup + retryInSec : 0f;
            if (IsIntroScene()) return;
            SetServerStatusText(AccessProbe.StatusText(verdict), Color.red);
            // 한 번만(같은 실행 동안) — 상태등만으로는 이유를 알기 어렵다. 잠금·발화 중이면 대기열이 조금 뒤 다시 시도한다.
            OpenMascotAI.GUI.Widgets.PendingNoticeRunner.Queue.Enqueue(AccessProbe.Notice);
        }

        /// <summary>끊겼을 때의 서버 연결 탭 상태 줄 — 토큰 거부 중이면 그 이유, 아니면 "연결 끊김 — {원인}"(원인을 모르면 "연결 끊김", Cause 조각).</summary>
        private string DisconnectedStatusText()
            => _accessDenied ? AccessProbe.StatusText(_lastDeniedVerdict) : ServerCauseModel.DisconnectedLine(Cause, ConnectedHost);

        /// <summary>서버가 소켓을 닫았다 — 정책 위반(1008)이면 다음 접속 전에 /health로 토큰을 확인하게 표시한다(수신 루프에서 부른다).</summary>
        private void NoteServerClose(ClientWebSocket ws)
        {
            try { if (ws != null && ws.CloseStatus == WebSocketCloseStatus.PolicyViolation) _policyClosed = true; }
            catch (Exception) { /* 상태를 읽을 수 없으면 평소 재접속 */ }
        }

        /// <summary>재접속 대기 — seconds 동안 기다리되 WakeReconnect가 깨우면 일찍 돌아온다(깨운 호출이 끝난 다음 차례에, ReconnectWaker).</summary>
        private Task DelayOrWake(float seconds) => _reconnectWaker.DelayAsync(seconds);

        /// <summary>기다리던 재접속을 깨운다(서버 설정 적용·종료) — 그 뒤에 시작한 대기는 끝까지 기다린다.</summary>
        private void WakeReconnect() => _reconnectWaker.Wake();

        /// <summary>
        /// 서버 설정을 새로 적용했다 — 앞의 거부 판정은 낡았다(토큰·주소가 바뀌었을 수 있다). 세대를 올려 진행 중인 확인·시도의 판정을 버리게 하고
        /// 거부 표식을 지운다. 기다리던 재접속은 여기서 깨우지 않는다 — 호출자(ApplyServerSettingsAndReconnect)가 기존 연결을 닫은 뒤 깨운다(K8 검토 1).
        /// </summary>
        private void ForgetAccessVerdict()
        {
            _accessGen++;
            _probeBeforeConnect = false;
            _policyClosed = false;
            _accessDenied = false;
            _accessRetryAt = 0f;
            ForgetCause();   // 끊긴 원인·관리 패널 찾은 결과도 옛 대상의 것이다(Cause 조각)
        }
    }
}
