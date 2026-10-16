// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Transport.cs
// ServerClient의 통신 조각 — ws://…/ws 연결(ConnectLoop → ConnectOnce, 지수 백오프 재접속), 수신(ReceiveLoop →
// HandleIncoming), server_ping 감시(WatchdogLoop), 종료(Close, owner 가드), GET /health 폴링(CheckHealthAndLog),
// JSON 송신 큐·단일 펌프(SendJson → SendPump). Start가 ConnectLoop를 띄우고, 설정 변경은 ApplyServerSettingsAndReconnect.
// 연결 상태(Link: 연결 중·준비 중·연결됨·끊김·토큰 거부)를 상태등·트레이 툴팁에 내준다(C6, 판정은 Layout/ServerLightRule).
// 접속 토큰(보안 S2 2단계)은 Access 조각 — 실패 뒤 /health로 거부를 가르고 재접속을 늦춘다. 헬스 OK 뒤 하루 첫 인사·외부 전송 정보는 Features 조각.
// 스레드: ConnectLoop·ReceiveLoop·WatchdogLoop·SendPump는 async Task — await 재개 지점을 메인 스레드로 가정하지 않고,
// UI·코루틴·대기 회계는 전부 _main 큐를 거친다. 각 루프는 시작 시점의 소켓(ws)·토큰(cts)을 붙잡아 재접속 뒤 옛 루프가
// 새 연결을 건드리지 않는다.
// EN: Transport partial of ServerClient: connect loop with exponential backoff, receive loop feeding HandleIncoming,
//     server_ping watchdog, owner-guarded Close, /health polling and a queued single-pump JSON sender.
//     Loops are async Tasks that never assume the main thread; everything UI-facing goes through the _main queue.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Net.WebSockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Localization;
using OpenMascotAI.GUI;
using OpenMascotAI.Settings;

using OpenMascotAI.GUI.Log;
namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 통신(WebSocket 연결·수신·감시·종료·재연결, 헬스체크, JSON 송신) 부분(partial).</summary>
    public partial class ServerClient
    {
        #region Transport (통신: 연결·수신·감시·종료)

        // 접속 성공마다 새로 시작되는 헬스체크 코루틴 핸들 — 재접속(서버 깜빡임 등)마다 중복 시작되지 않게 이전 것을 멈춘다(누수 #4).
        private Coroutine _healthCheckCo;

        // 지금 접속 대상에 대한 접속 시도가 한 번이라도 끝났는가(성공·실패 무관) — 상태등이 "연결 중"(첫 결과 전)과 "끊김"을 가른다(C6).
        // 메인 스레드에서만 쓴다(ConnectLoop는 _main 큐로 넘긴다). 서버 주소를 바꾸면 새 대상이라 false로 되돌린다.
        private bool _linkSettled;

        /// <summary>
        /// 서버 연결 상태(C6) — 첫 시도 결과 전 = 연결 중, 붙었고 헬스 확인 전 = 준비 중, 헬스 확인까지 = 연결됨, 서버가 접속 토큰을 거부했으면
        /// 토큰 거부(보안 S2 2단계, Access 조각 — 틀린 시도가 많아 잠시 막혔으면 잠시 막힘), 그 밖 = 끊김. 상태등(StatusLights)·트레이 툴팁이
        /// 매 프레임/주기로 읽는다. 메인 스레드.
        /// </summary>
        public OpenMascotAI.Layout.ServerLink Link => OpenMascotAI.Layout.ServerLightRule.Decide(IsOpen, _healthOk, _linkSettled, _accessDenied,
            throttled: _lastDeniedVerdict == OpenMascotAI.Server.Protocol.AccessVerdict.RateLimited);

        /// <summary>현재 소켓·토큰을 버리고 송신 큐를 비운다 — 연결 시작 전(ConnectOnce)·끊김 후(Close·연결 실패) 공통. 옛 루프는 취소된 토큰으로 스스로 끝난다.</summary>
        private void ResetTransport()
        {
            while (_sendQueue.TryDequeue(out _)) { }   // 끊긴 소켓용 프레임 폐기
            try { _ws?.Abort(); } catch { }
            try { _ws?.Dispose(); } catch { }
            _ws = null;
            try { _cts?.Cancel(); } catch { }
            try { _cts?.Dispose(); } catch { }
            _cts = null;
            _lastServerPingAt = -999f;
        }

        /// <summary>접속 성공마다 시작되는 GET /health 폴링 코루틴 — 성공할 때까지 1초 간격으로 돈다. 성공하면 캐릭터 호출명 저장(바뀌었을 때만·자동 저장),
        /// 서버 버전 호환 판정·상태 줄 꼬리, 로그창 재조회, 모델 크기에 따른 리얼톡/사고 버튼 활성화, 끊기기 전에 켜져 있던 기능 복원(D27)을 하고 끝난다(1회성).</summary>
        private IEnumerator CheckHealthAndLog()
        {
            // 실패 로그 스로틀: 1초 간격 재시도라 매번 기록하면 디버그 버퍼를 도배한다 —
            // 첫 실패·코드/오류가 바뀔 때, 그리고 30회마다 한 줄만 남긴다.
            long lastCode = -1; string lastErr = null; int attempts = 0;
            while (_run)
            {
                using (var req = UnityWebRequest.Get(healthUrl))
                {
                    Authorize(req);   // 접속 토큰(보안 S2 2단계) — 다른 기기 서버가 토큰을 켰으면 HTTP는 Bearer 머리글만 받는다
                    req.timeout = 3;
                    yield return req.SendWebRequest();

                    // 1. 통신 실패 (503 에러 등)
                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        // 토큰 거부(401·429) — 1초마다 다시 물으면 서버의 주소별 실패 한도(1분 10회)를 금방 채운다. 소켓을 닫고
                        // 재접속 루프(ConnectLoop — /health로 먼저 확인하고 길게 기다린다)에 맡긴다(S7 검토 (d)).
                        bool transportError = req.result == UnityWebRequest.Result.ConnectionError
                                              || req.result == UnityWebRequest.Result.DataProcessingError;
                        var verdict = OpenMascotAI.Server.Protocol.AccessProbe.Classify(req.responseCode, transportError);
                        if (OpenMascotAI.Server.Protocol.AccessProbe.IsDenied(verdict))
                        {
                            _probeBeforeConnect = true;
                            ApplyAccessVerdict(verdict);
                            _healthCheckCo = null;   // 자기 자신 — Close가 이 코루틴을 멈추려 들지 않게 먼저 비운다
                            _ = Close("access denied", hard: true);
                            yield break;
                        }
                        attempts++;
                        if (req.responseCode != lastCode || req.error != lastErr)
                        {
                            lastCode = req.responseCode; lastErr = req.error;
                            DebugLog.Verbose($"[WS] health check fail ({req.responseCode}): {req.error}. 서버 준비 대기중... (1초 후 재시도)");
                        }
                        else if (attempts % 30 == 0) DebugLog.Verbose($"[WS] health check 대기 중 ({attempts}회)");
                
                        yield return new WaitForSeconds(1f); // 1초 대기 후 다음 루프로
                        continue; 
                    }

                    // 2. 통신 성공 -> 파싱 시도
                    string jsonResponse = req.downloadHandler.text;
                    bool isSuccess = false; // 파싱 성공 여부를 저장할 변수

                    try
                    {
                        HealthResponse healthData = JsonUtility.FromJson<HealthResponse>(jsonResponse);

                        DebugLog.Verbose($"[WS] health ok. 연결된 모델: {healthData.model_name}");
                        DebugLog.Verbose($"[WS] health ok. 연결된 캐릭터 이름: {healthData.character_name}");
                        
                        // 설정창 밖 직접 기록.
                        // 설정창이 열려 있을 때의 커밋 안전성(Task 11 리뷰 I1): 확인 시
                        // SettingController.OnSettingsApply가 이 필드를 Draft로 이월한다
                        // (이월 목록에 필드를 추가할 때 그쪽도 함께 갱신할 것).
                        // 재접속마다 도는 자동 기록이라 바뀌었을 때만 SaveAuto — settings.json을 못 읽은 세션이면 실파일을 기본값으로
                        // 덮지 않고 건너뛴다(D22). 두 인스턴스가 재접속을 주고받으며 파일을 번갈아 쓰던 경쟁도 줄어든다(D23).
                        OpenMascotAI.Settings.SettingsService.EnsureInitialized();
                        var voiceSettings = OpenMascotAI.Settings.SettingsService.Current.voice;
                        if (voiceSettings.callName != healthData.character_name)
                        {
                            voiceSettings.callName = healthData.character_name;
                            OpenMascotAI.Settings.SettingsService.SaveAuto();
                        }

                        _panelManager.SetTalkCharacterName();

                        // 서버 버전 호환 안내(스펙 서버 업데이트 §4) — 부팅을 막지 않고 상태 줄·로그로만.
                        // 구버전 서버는 version 키가 없어 null → "" → Unknown("서버 버전 확인 불가").
                        RuntimeState.ServerVersion = healthData.version ?? "";
                        // /health.tts_enabled — 구버전 서버는 키가 없다(JsonUtility는 bool을 false로 채워 구분 불가) → 원문에 키가 있을 때만 믿고,
                        // 없으면 "알 수 없음"(-1)으로 둔다. mascot_status가 이 값을 사람 말로 싣는다(M13).
                        RuntimeState.ServerTtsEnabled = !string.IsNullOrEmpty(jsonResponse) && jsonResponse.Contains("\"tts_enabled\"")
                            ? (healthData.tts_enabled ? 1 : 0) : -1;
                        // 외부 전송 표시(F5) — llm_mode·api_preset·web_tools. 구 서버는 키가 없어 모름(표시 없음). 상태 줄 꼬리는 아래 SetConnectedStatus가 붙인다.
                        SetOutbound(OpenMascotAI.Server.Protocol.OutboundStatus.Parse(jsonResponse));
                        var compat = OpenMascotAI.Intro.VersionCompat.Judge(Application.version, RuntimeState.ServerVersion);
                        bool newlyMismatched = compat == OpenMascotAI.Intro.VersionCompatLevel.Mismatch && _serverCompat != compat;
                        _serverCompat = compat;
                        _healthChecked = true;
                        if (newlyMismatched)   // 재연결마다 헬스체크가 다시 돌아도 경고는 불일치로 바뀔 때 한 번만
                        {
                            Debug.LogWarning($"[Version] 서버 {RuntimeState.ServerVersion} ≠ 클라 {Application.version} — 낮은 쪽 업데이트 권장");
                            // 말풍선으로도 한 번(A8 #14) — 낮은 쪽(서버/클라)을 올리라고 안내한다. 대기열이 같은 문구를 실행 동안 한 번만 띄운다.
                            OpenMascotAI.GUI.Widgets.PendingNoticeRunner.Queue.Enqueue(
                                OpenMascotAI.Intro.VersionCompat.MismatchNotice(Application.version, RuntimeState.ServerVersion));
                        }
                        SetConnectedStatus();   // 이미 "정상"으로 칠해진 상태 줄에 꼬리를 반영
                        // 로그창을 열어 둔 채 서버가 (재)기동됐으면 목록을 다시 받는다 (2026-09-11 실시간 갱신)
                        GameManager.Instance?.LogController?.ReloadIfOpen();

                        // 1단계: 먼저 gemma3 (또는 gemma-3) 모델인지 확인합니다. 판정 규칙은 Protocol.ServerModelRules(테스트 대상) —
                        // 이름이 null이면 예전엔 정규식 예외로 헬스체크가 끝없이 재시도했다.
                        if (OpenMascotAI.Server.Protocol.ServerModelRules.IsGemma3(healthData.model_name))
                        {
                            // 2단계: gemma3 모델 중에서도 1b 또는 270m 사이즈인지 확인합니다.
                            if (!OpenMascotAI.Server.Protocol.ServerModelRules.SupportsImages(healthData.model_name))
                            {
                                DebugLog.Verbose($"경고! 작은 사이즈의 모델({healthData.model_name})이 감지되었습니다. 멀티모달을 비활성화합니다.");
            
                                if (RuntimeState.IsRealTalk)
                                {
                                    _settingController.OnClickRealTalk();
                                }

                                RuntimeState.CanPressedPicture = false;
                                // 액션 아이콘 퇴역(5차) — 이 파일의 메인 UI 버튼 제어는 전부
                                // SetMainUiInteractable 경유. 참조가 비어도 정상 동작한다.
                                _settingController.SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.RealTalkButton, false);
                            }
                            // 3단계: gemma3 모델이지만, 1b/270m이 아닌 경우 (예: 8b, 27b 등 일반/대형 모델)
                            else
                            {
                                DebugLog.Verbose($"Gemma 3 일반 모델({healthData.model_name})이 감지되었습니다. 정상 작동합니다.");
            
                                // 필요하다면 이곳에 일반 Gemma 3 전용 로직을 추가할 수 있습니다.
                                RuntimeState.CanPressedPicture = true;
                                _settingController.SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.RealTalkButton, true);
                            }

                            if (RuntimeState.IsThink)
                            {
                                _toggleManager.IsThink();
                            }
                            _settingController.SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.ThinkButton, false);
                        }
                        else
                        {
                            RuntimeState.CanPressedPicture = true;
                            _settingController.SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.RealTalkButton, true);
                            _settingController.SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.ThinkButton, true);
                        }
                        
                        _settingController.SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.MicsButton, true);

                        // 이번 연결 준비 끝 — 캡처 핫키가 "연결된 뒤에" 안내를 그만 띄운다(D28).
                        _healthOk = true;
                        // 재접속 실패로 끈 마이크·리얼톡·생각 모드(또는 "시작할 때 마지막 상태로 켜기"의 저장값)를 되살린다(D27).
                        // 버튼·모델 판정을 마친 뒤라야 소형 모델·잠금 판정이 맞다. 복원이 던져도 헬스 성공 판정은 바꾸지 않는다.
                        try { ApplyFeatureRestore(healthData.model_name); }
                        catch (Exception re) { DebugLog.Verbose("[Restore] 복원 실패: " + re.Message); }
                        // 하루 첫 인사(F22) — 그날 첫 연결 준비가 끝났으면 서버에 한 번 부탁한다(Features 조각). 던져도 헬스 성공 판정은 바꾸지 않는다.
                        try { MaybeBeginDailyGreeting(); }
                        catch (Exception ge) { DebugLog.Verbose("[Greeting] 요청 실패: " + ge.Message); }

                        isSuccess = true; // 에러 없이 여기까지 왔다면 성공!
                    }
                    catch (Exception e)
                    {
                        DebugLog.Verbose($"[WS] health JSON 파싱 실패: {e.Message}. 1초 후 재시도...");
                    }

                    // 3. try-catch 블록 밖에서 yield 처리
                    if (isSuccess)
                    {
                        yield break; // 완벽하게 성공했으므로 코루틴(반복) 종료
                    }
                    else
                    {
                        yield return new WaitForSeconds(1f); // 파싱 실패 시 1초 대기 후 다음 루프로
                    }
                }
            }
        }

        /// <summary>앱 수명 동안 도는 연결 유지 루프 — 끊겨 있으면 ConnectOnce로 붙고, 성공 시 수신·감시 루프와 헬스체크를 띄운다.
        /// 실패하면 백오프(초기값→2배→상한) 뒤 재시도하며 그동안 마이크·리얼톡·사고 버튼을 내린다 — 끄기 직전 켜져 있던 것은 기억했다가
        /// 다음 헬스 OK 뒤 되살린다(ServerClient.Restore, D27). autoReconnect=false면 첫 실패에서 끝.
        /// 접속 토큰(보안 S2 2단계, S7 검토 (d)): 실패하면 /health를 한 번 물어 토큰 거부(401·429)인지 가르고, 거부면 서버의 주소별 실패 창(60초)
        /// 이상 기다리며 그다음부터는 웹소켓을 열기 전에 /health로 먼저 확인한다(틀린 토큰으로 폭주하지 않게). 서버 설정을 바꾸면 대기를 깨운다.</summary>
        private async Task ConnectLoop()
        {
            float backoff = reconnectInitialDelay;
            while (_run)
            {
                if (_connecting || IsOpen) { await Task.Delay(200); continue; }
                _connecting = true;
                // 이 시도의 서버 설정 세대 — 시도 도중 설정을 다시 적용하면(주소·토큰) 이 시도의 실패·판정은 옛 설정의 것이라 버리고 바로 다시 붙는다(K8 검토 1).
                int gen = _accessGen;
                try
                {
                    // 토큰 거부 뒤(또는 서버가 정책 위반 1008로 닫은 뒤) — 웹소켓을 열기 전에 /health로 먼저 확인한다. 여전히 거부면 다시 길게 기다린다.
                    if (_probeBeforeConnect || _policyClosed)
                    {
                        _policyClosed = false;
                        var pre = await ProbeAccessAsync();
                        if (gen != _accessGen) continue;   // 확인하는 사이 서버 설정(토큰·주소)이 바뀌었다 — 옛 판정은 버리고 새 설정으로 다시
                        float wait = OpenMascotAI.Server.Protocol.AccessProbe.NextDelay(pre.Verdict, backoff, pre.RetryAfterSec);
                        _main.Enqueue(() => { _linkSettled = true; ApplyProbe(pre, wait); });   // 끊긴 원인도 남긴다(Cause 조각)
                        if (OpenMascotAI.Server.Protocol.AccessProbe.IsDenied(pre.Verdict))
                        {
                            _probeBeforeConnect = true;
                            if (!autoReconnect) break;
                            await DelayOrWake(wait);
                            continue;   // finally가 _connecting을 내린다
                        }
                        _probeBeforeConnect = false;
                    }

                    await ConnectOnce();
                    backoff = reconnectInitialDelay;
                    _probeBeforeConnect = false;
                    _ = ReceiveLoop();
                    _ = WatchdogLoop();

                    _main.Enqueue(() =>
                    {
                        _linkSettled = true;   // 첫 시도 결과가 나왔다 — 이후 끊기면 "연결 중"이 아니라 "끊김"(C6)
                        _accessDenied = false; // 붙었다 — 토큰이 받아들여졌다(또는 이 컴퓨터라 면제)
                        ForgetCause();         // 끊긴 원인·관리 패널 찾은 결과·재시작 실패 원문을 비운다 — 다음에 끊기면 새로 확인한다(Cause 조각)
                        // 상태등 색은 StatusLights가 Link(ServerLightRule)로 칠한다.
                        // 재접속마다 이전 헬스체크 코루틴을 먼저 멈춘다 — 안 그러면 서버가 깜빡일 때마다
                        // CheckHealthAndLog가 누적돼(각자 while(_run) 루프 + Save()·ReloadIfOpen()) 서버가 안정된 뒤에도 N개가 남는다(누수 #4).
                        if (_healthCheckCo != null) StopCoroutine(_healthCheckCo);
                        _healthCheckCo = StartCoroutine(CheckHealthAndLog());
                    });
                }
                catch
                {
                    // 상태등 색은 StatusLights가 Link(ServerLightRule)로 칠한다 — 첫 시도가 실패하면 그때부터 "끊김"(빨강, C6).
                    ResetTransport();
                    // 서버 설정을 다시 적용해 끊긴 시도(옛 주소·토큰)면 옛 대상의 실패다 — 새 대상은 "연결 중"으로 두고, 확인·대기 없이 새 설정으로
                    // 바로 다시 붙는다(K8 검토 1).
                    bool stale = gen != _accessGen;
                    if (!stale) _main.Enqueue(() => _linkSettled = true);
                    if (!autoReconnect) break;
                    if (stale) backoff = reconnectInitialDelay;
                    else
                    {
                        // 접속 토큰 거부인가 — 웹소켓 거부는 이유와 상관없이 핸드셰이크 403(서버가 수락 전에 닫는다)이라 토큰 거부(401)·실패 많음(429)을 /health로 가른다(Access 조각).
                        // 확인하는 사이 서버 설정이 바뀌었으면(세대) 옛 판정을 버리고 기다리지 않는다.
                        var probe = await ProbeAccessAsync();
                        if (gen == _accessGen)
                        {
                            float wait = OpenMascotAI.Server.Protocol.AccessProbe.NextDelay(probe.Verdict, backoff, probe.RetryAfterSec);
                            _main.Enqueue(() => ApplyProbe(probe, wait));   // 끊긴 원인 → 상태 줄 "연결 끊김 — {원인}"(Cause 조각, 캐릭터 앱 C3)
                            if (OpenMascotAI.Server.Protocol.AccessProbe.IsDenied(probe.Verdict)) _probeBeforeConnect = true;
                            await DelayOrWake(wait);
                        }
                        backoff = Mathf.Min(backoff * 2f, reconnectMaxDelay);
                    }

                    _healthOk = false;
                    // 끄기 직전 켜져 있던 마이크·리얼톡·생각 모드를 기억한다 — 다음 헬스 OK 뒤 되살린다(D27). 기억이 던져도 끄기는 계속한다.
                    try { RememberFeaturesBeforeOff(); }
                    catch (Exception re) { DebugLog.Verbose("[Restore] 기억 실패: " + re.Message); }

                    if (_streamingSampleMic.IsRunning)
                    {
                        _streamingSampleMic.OnButtonPressed();
                    }
                    _settingController.SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.MicsButton, false);
                    
                    if (RuntimeState.IsRealTalk)
                    {
                        _settingController.OnClickRealTalk();
                    }
                    _settingController.SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.RealTalkButton, false);
                    if (RuntimeState.IsThink)
                    {
                        _toggleManager.IsThink();
                    }
                    _settingController.SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.ThinkButton, false);
                    RuntimeState.CanPressedPicture = false;
                }
                finally { _connecting = false; }
            }
        }

        /// <summary>새 ClientWebSocket으로 wsUrl에 1회 접속(connectTimeout 상한). 실패는 예외로 호출자(ConnectLoop)에 넘긴다. 성공하면 상태 줄을 "연결됨"으로.</summary>
        private async Task ConnectOnce()
        {
            ResetTransport();
            _cts = new CancellationTokenSource();
            _ws = new ClientWebSocket();
            _ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(30);
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(connectTimeout));
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token, timeoutCts.Token);
            // 접속 토큰은 접속하는 순간에만 쿼리로 붙인다(wsUrl 필드·로그에는 토큰이 없다, 보안 S2 2단계).
            await _ws.ConnectAsync(new Uri(WsConnectUrl), linked.Token);
            _main.Enqueue(() =>
            {
                SetConnectedStatus();
                SetDbStatusText(Loc.T("서버 연결됨"), new Color32(50, 205, 50, 255));   // 씬의 칸이 비어 보이지 않는 줄 — 기술 이름(DB)을 뺐다(스펙 §5-4)
            });
        }

        // 수신·감시 루프는 시작 시점의 소켓을 붙잡고 그 소켓에 대해서만 돈다. 예전에는 루프 조건이 필드(_ws)를 읽어
        // 재접속 뒤 옛 루프가 새 소켓을 따라가거나(감시 루프 중복), 옛 소켓의 늦은 수신 예외가 이미 붙은 새 연결을
        // Close로 끊을 수 있었다(2026-09-14 조사 — SendPump의 ReferenceEquals 가드와 같은 이유).
        /// <summary>수신 루프 — 텍스트 프레임을 UTF-8로 풀어 HandleIncoming(op 분기)에 넘긴다. 서버 Close 프레임·예외·Open 이탈 모두
        /// owner 가드 Close로 끊김 처리한다. 메인 스레드를 가정하지 않으므로 HandleIncoming 안에서는 파싱·큐 적재만 한다.</summary>
        private async Task ReceiveLoop()
        {
            var ws = _ws;
            var cts = _cts;
            if (ws == null || cts == null) return;
            var buf = new byte[64 * 1024];
            // 멀티 프레임 메시지 전용 재사용 스트림(A6) — 단일 프레임(대부분)은 recv 버퍼에서 바로 디코드하고 이걸 쓰지 않는다.
            // 인스턴스 필드가 아니라 이 루프(=이 접속)의 지역 변수다 — 필드로 두면 재접속마다 공유·누적돼 영원히 남는다(리뷰 I1).
            System.IO.MemoryStream ms = null;
            try
            {
                var token = cts.Token;
                while (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    var res = await ws.ReceiveAsync(new ArraySegment<byte>(buf), token);
                    if (res.MessageType == WebSocketMessageType.Close) { NoteServerClose(ws); await Close("server close", hard: true, owner: ws); return; }

                    if (res.EndOfMessage)
                    {
                        // 단일 프레임(대부분) — MemoryStream 없이 recv 버퍼에서 바로 디코드한다(A6, 2026-09-17).
                        if (res.MessageType == WebSocketMessageType.Text) HandleIncoming(Encoding.UTF8.GetString(buf, 0, res.Count));
                    }
                    else
                    {
                        // 메시지가 여러 프레임에 걸치는 드문 경우만 재사용 스트림에 누적(용량은 유지, 길이만 리셋).
                        ms ??= new System.IO.MemoryStream();
                        ms.SetLength(0);
                        ms.Write(buf, 0, res.Count);
                        do
                        {
                            res = await ws.ReceiveAsync(new ArraySegment<byte>(buf), token);
                            if (res.MessageType == WebSocketMessageType.Close) { NoteServerClose(ws); await Close("server close", hard: true, owner: ws); return; }
                            ms.Write(buf, 0, res.Count);
                        } while (!res.EndOfMessage);

                        if (res.MessageType == WebSocketMessageType.Text) HandleIncoming(Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length));
                    }
                }
                // 예외 없이 소켓이 Open을 벗어난 경우(중단 상태 등)도 끊김 처리(상태 줄·카드·대기 회계)를 거친다 —
                // 이미 Close/재접속이 진행됐으면 owner 가드가 무시한다.
                await Close("recv loop ended", hard: true, owner: ws);
            }
            catch { await Close("recv exception", hard: true, owner: ws); }
            finally { ms?.Dispose(); }
        }

        /// <summary>server_ping 감시 — 마지막 핑이 heartbeatGrace(초)보다 오래되면 죽은 연결로 보고 끊는다(250ms 주기). 첫 핑 전에는 판정하지 않는다.</summary>
        private async Task WatchdogLoop()
        {
            var ws = _ws;
            var cts = _cts;
            if (ws == null || cts == null) return;
            CancellationToken token;
            try { token = cts.Token; } catch (ObjectDisposedException) { return; }
            while (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
            {
                if (_lastServerPingAt > 0 && (Time.realtimeSinceStartup - _lastServerPingAt) > heartbeatGrace)
                {
                    await Close("server_ping timeout", hard: true, owner: ws);
                    break;
                }
                await Task.Delay(250);
            }
        }

        /// <summary>현재 소켓이 Open 상태인가 — 송신·관찰·알림의 선행 조건. 외부에는 IsConnected로 노출.</summary>
        private bool IsOpen => _ws is { State: WebSocketState.Open };

        /// <summary>연결 종료 — hard=false면 2초 안에 정상 Close 핸드셰이크, 아니면 Abort. 끊김 뒤에는 로그 RPC 대기 실패 처리,
        /// 헬스체크 정지, 대기 회계·업로드·자비스 확인 패널 정리, GPU 카드 비움, 상태 줄 "연결 끊김"을 메인 스레드에서 수행한다.
        /// _closing으로 재진입을 막는다.</summary>
        /// <param name="owner">닫기를 요청한 루프의 소켓. 지정했는데 현재 소켓(_ws)이 아니면 이미 재접속이 진행된 뒤의
        /// 늦은 요청이라 아무것도 하지 않는다 — 새 연결·새 대기 회계·상태 줄을 건드리지 않는다. null이면 현재 연결을 닫는다.</param>
        private async Task Close(string reason, bool hard = false, ClientWebSocket owner = null)
        {
            if (owner != null && !ReferenceEquals(owner, _ws)) return;
            if (_closing) return;
            _closing = true;
            try
            {
                if (_ws is { State: WebSocketState.Open } && !hard)
                {
                    using var t = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, reason, t.Token);
                }
                else _ws?.Abort();
            }
            catch { }
            finally
            {
                ResetTransport();
                _closing = false;

                // 연결이 끊기면 대기 중인 로그 RPC는 전부 실패(빈 목록/false) 처리
                FlushPendingLogOps();

                _main.Enqueue(() =>
                {
                    // 접속이 끊기면 헬스체크 코루틴도 함께 멈춘다 — 다음 접속 성공이 새로 시작한다(누수 #4).
                    if (_healthCheckCo != null) { StopCoroutine(_healthCheckCo); _healthCheckCo = null; }
                    _healthOk = false;
                    // 서버 ASR 준비를 기다리던 마이크 복원은 다음 헬스 OK에서 이어 한다(D27).
                    if (_micRestoreCo != null) { StopMicRestore(); _restore.RememberBeforeOff(true, false, false); }

                    // 스펙 §10 충돌 — 끊김 시 대기 플래그/확인 패널 정리.
                    // 연결이 끊기면 chat_result는 영원히 오지 않는다. 대기 플래그를 그대로 두면 재연결 뒤에도
                    // 관찰·알림이 전부 "바쁨"으로 막히고, 떠 있던 자비스 확인 패널은 아무도 닫아 주지 않는다.
                    _ledger.HardReset();                 // 종결 프레임은 영원히 오지 않는다 — 대기 회계 전부 초기화
                    StopChatUpload();
                    GameManager.Instance?.JarvisHost?.CancelPending("disconnected");
                    // 관찰·알림 결과 프레임도 영원히 오지 않는다 — 잠금을 지금 푼다(안전 타이머 90초를 기다리지 않게, D26).
                    // 세대가 올라가 업로드 중이던 관찰 코루틴은 끊긴 소켓에 패킷을 보내지 않고 끝난다.
                    ReleaseObserveBusy();
                    // 답을 기다리던 턴이 끊겼다 — 재생 중이 아니면 마이크 억제만 푼다(아래 "연결 끊김" 안내 말풍선은 그대로, D26).
                    ReleaseMicSuppressionIfIdle("disconnect");
                    // 그 턴의 "생각 중…" 말풍선도 닫는다(C1) — 잠금 중이라 아래 끊김 안내가 생략되면 영영 남는다.
                    if (!IsIntroScene()) CloseThinkingBubbleIfShown();

                    // K8 — 외부 전송 정보는 모름으로, 하루 첫 인사는 다음 연결에서 다시, 미룬 선톡은 버리고, 기다리던 새 대화 요청은 미연결로 끝낸다.
                    ResetFeaturesOnDisconnect();

                    // 서버 그래픽카드 카드는 monitoring 응답으로만 채워져 끊긴 뒤에도 마지막 값이 남았다 —
                    // 0개로 되돌려 행을 숨기고 "서버 연결 후 표시됩니다"로 바꾼다. 재연결 뒤 첫 폴링이 다시 채운다(2026-09-14).
                    // 상태 줄과 달리 발화 재생 중이어도 비운다(로컬 재생 여부와 무관한 서버 정보라서).
                    if (!IsIntroScene() && _saveController != null) _saveController.OnMonitoringGuiServer(null, null);

                    if (!IsIntroScene() && !_hasActiveAnswer && _audioWaitCo == null)
                    {
                        // 접속 토큰 거부로 닫은 경우는 그 이유를 남긴다(보안 S2 2단계) — "연결 끊김"으로 덮으면 서버가 꺼진 것처럼 보인다.
                        SetServerStatusText(DisconnectedStatusText(), Color.red);
                        SetDbStatusText(Loc.T("서버 연결 안 됨"), Color.red);
                        _actionManager.ErrorCharacterAction(0, false);
                    }
                });
            }
        }
        
        
        /// <summary>
        /// 새로운 서버 설정을 적용하고 기존 연결을 강제로 끊어 재연결을 유도합니다.
        /// </summary>
        public void ApplyServerSettingsAndReconnect()
        {
            // 1. 새로운 IP와 포트(·접속 토큰)로 URL 문자열들을 갱신합니다.
            BuildUrlsFromSettings();
            // 새 접속 대상 — 그 대상의 첫 시도 결과가 나올 때까지 상태등은 "끊김"이 아니라 "연결 중"(C6).
            _linkSettled = false;
            // 토큰·주소가 바뀌었을 수 있다 — 앞의 토큰 거부 판정을 지우고 세대를 올려, 진행 중인 확인·시도의 판정을 버리게 한다.
            ForgetAccessVerdict();

            // 2. 기존에 연결되어 있던 웹소켓(또는 진행 중인 접속 시도)을 먼저 강제로 닫습니다.
            // 연결이 끊어지면 ConnectLoop()가 이를 감지하고 바뀐 URL로 다시 연결을 시도하게 됩니다.
            if (IsOpen || _connecting)
            {
                _ = Close("Settings changed", hard: true);
            }

            // 3. 그다음 길게(거부 뒤 60초 이상) 기다리던 재접속을 깨운다 — 깨우기가 닫기보다 먼저면 그 사이 시작된 새 시도를 위 닫기가 끊어
            //    /health 확인과 백오프 뒤에야 붙었다(K8 검토 1). 깨운 루프는 이 호출이 끝난 다음 차례에 새 설정으로 붙는다(ReconnectWaker).
            WakeReconnect();
        }

        /// <summary>패킷을 JSON으로 직렬화해 송신 큐에 넣고 펌프가 안 돌고 있으면 띄운다 — 모든 클라→서버 op의 단일 출구. 미연결이면 버린다.
        /// 어느 스레드에서든 부를 수 있다(큐 + Interlocked).</summary>
        private void SendJson<T>(Packet<T> pkt)
        {
            if (!IsOpen) { DebugLog.Verbose("WS not connected"); return; }
            byte[] bytes;
            try { bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(pkt)); }
            catch (Exception ex) { DebugLog.Verbose($"SendJson serialize failed: {ex.Message}"); return; }   // 직렬화 실패는 이 프레임만 버린다
            _sendQueue.Enqueue(bytes);
            if (Interlocked.CompareExchange(ref _sendPumpRunning, 1, 0) == 0) _ = SendPump();
        }

        /// <summary>큐의 프레임을 도착 순서대로 하나씩 보낸다 — 동시에 하나만 돈다(_sendPumpRunning).</summary>
        private async Task SendPump()
        {
            ClientWebSocket ws = null;
            try
            {
                while (_sendQueue.TryDequeue(out var bytes))
                {
                    ws = _ws; var cts = _cts;
                    if (ws == null || ws.State != WebSocketState.Open || cts == null) continue;   // 끊김 — 프레임 폐기
                    await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cts.Token);
                }
            }
            catch (OperationCanceledException)
            {
                // ResetTransport가 옛 소켓의 cts를 취소한 결과 — 재연결 절차가 이미 진행 중이므로 여기서 또 닫지 않는다
            }
            catch (Exception ex)
            {
                DebugLog.Verbose($"SendJson failed: {ex.Message}");
                // 실패한 소켓이 아직 현재 연결일 때만 닫는다 — 그 사이 재연결이 끝나 _ws가 새 소켓이면
                // 옛 펌프의 늦은 실패가 멀쩡한 새 연결을 죽이고 큐를 비우는 사고를 막는다(리뷰 2026-09-02)
                if (ws != null && ReferenceEquals(ws, _ws)) _ = Close("send failed", hard: true);
            }
            finally
            {
                Interlocked.Exchange(ref _sendPumpRunning, 0);
                // 루프 종료와 플래그 해제 사이에 들어온 프레임 — 다시 펌프를 띄운다
                if (!_sendQueue.IsEmpty && IsOpen && Interlocked.CompareExchange(ref _sendPumpRunning, 1, 0) == 0) _ = SendPump();
            }
        }

        #endregion
    }
}
