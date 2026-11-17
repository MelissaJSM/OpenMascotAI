// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Protocol.cs
// ServerClient의 수신 op 분기 조각 — ReceiveLoop가 프레임마다 HandleIncoming을 부른다. 다루는 op:
//   server_ping(→client_pong 즉답) · observe_result/notification_result · chat_result(레거시 단일 프레임) ·
//   chat_segment/chat_end(Streaming 조각으로) · log_query_result/log_delete_result/log_delete_all_result/session_*_result(LogRpc 조각으로 — 세션 RPC도 같은 pending 표) ·
//   log_added · tool_request/status(Jarvis 조각으로) · monitoring · error(사유를 5~8초 말풍선으로, C1) ·
//   greeting_result/new_conversation_result(Features 조각으로, K8). 단발 선톡 결과의 source(notify·greeting)는 잠금을 풀지 않고 미룰 수 있다.
// 스레드: HandleIncoming은 수신 루프에서 돈다 — WsOpParser로 op만 보고 JsonUtility로 파싱한 뒤 _main 큐에 넣는다.
// OnObserveResult·OnChatResult·OnMonitoring 등 핸들러는 메인 스레드(Update)에서 실행된다.
// EN: Incoming-op dispatch partial. HandleIncoming runs on the receive loop, parses the frame and enqueues the
//     handler onto the main-thread queue; the On* handlers below run in Update. Streaming/log/Jarvis ops are routed
//     to their sibling partials.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Server.Protocol;

using OpenMascotAI.GUI.Log;
namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 수신 프로토콜 처리(op 분기·결과 핸들러) 부분(partial).</summary>
    public partial class ServerClient
    {
        #region Incoming Handling (프로토콜 처리)

        /// <summary>수신 프레임 1건의 op 분기. 수신 루프에서 호출되므로 여기서는 파싱과 _main 큐 적재만 하고 상태를 만지지 않는다
        /// (예외: server_ping 시각 기록·client_pong 송신은 스레드 안전한 경로라 즉시 처리). 모르는 op는 조용히 버린다.</summary>
        private void HandleIncoming(string json)
        {
            var op = WsOpParser.QuickOp(json);
            switch (op)
            {
                case "server_ping":
                    _lastServerPingAt = Time.realtimeSinceStartup;
                    var pong = new Packet<ClientPongPayload> { op = "client_pong", data = new ClientPongPayload { ts = Time.time } };
                    SendJson(pong);
                    break;

                // 관찰 결과와 알림 결과는 동일한 포맷(ObserveResult)으로 처리합니다. 외부 트리거·하루 첫 인사의 단발 결과는
                // notification_result에 source(notify|greeting)가 실려 온다(S7) — 없으면 op로 정한다.
                case "observe_result":
                case "notification_result":
                    {
                        var res = JsonUtility.FromJson<ObserveResult>(json);
                        string source = op == "observe_result" ? ChatTurnLedger.ObserveSource
                            : (string.IsNullOrEmpty(res?.source) ? ChatTurnLedger.NotificationSource : res.source);
                        _main.Enqueue(() => OnObserveResult(res, source));
                        break;
                    }

                // 하루 첫 인사 결과(F22) — 그날 인사를 마쳤는지 기록한다(Features 조각)
                case "greeting_result":
                    {
                        var res = JsonUtility.FromJson<GreetingResult>(json);
                        _main.Enqueue(() => OnGreetingResult(res));
                        break;
                    }
                // 새 대화 시작 결과(F3·세션 2026-10-08) — 기다리는 요청의 request_id와 맞으면 안내·로그창 갱신(Features 조각).
                // created는 JsonUtility가 없음(구 서버)과 false를 가르지 못해 원문에서 읽는다.
                case "new_conversation_result":
                    {
                        var res = JsonUtility.FromJson<NewConversationResult>(json);
                        bool created = NewConversationRequest.ParseCreated(json);
                        _main.Enqueue(() => OnNewConversationResult(res, created));
                        break;
                    }

                case "chat_result":
                    {
                        var res = JsonUtility.FromJson<ChatResult>(json);
                        _main.Enqueue(() => OnChatResult(res));
                        break;
                    }
                case "chat_segment":
                    {
                        var seg = JsonUtility.FromJson<ChatSegment>(json);
                        _main.Enqueue(() => OnChatSegment(seg));
                        break;
                    }
                case "chat_end":
                    {
                        var end = JsonUtility.FromJson<ChatEnd>(json);
                        _main.Enqueue(() => OnChatEnd(end));
                        break;
                    }

                // 로그·세션 RPC 응답 — request_id로 pending 콜백 매칭 (파싱·실행은 _main 큐에서)
                case "log_query_result":
                case "log_delete_result":
                case "log_delete_all_result":
                case "session_list_result":
                case "session_switch_result":
                case "session_rename_result":
                case "session_delete_result":
                    ResolvePending(json);
                    break;

                // 로그 기록 푸시 — 열려 있는 로그창에 한 건 추가 (2026-09-11 실시간 갱신)
                case "log_added":
                    {
                        var msg = JsonUtility.FromJson<LogAddedMsg>(json);
                        _main.Enqueue(() => OpenMascotAI.GUI.GameManager.Instance?.LogController?.AppendLog(msg?.log));
                        break;
                    }

                case "tool_request":
                    {
                        var req = JsonUtility.FromJson<OpenMascotAI.Jarvis.ToolRequestMsg>(json);
                        _main.Enqueue(() => OnToolRequest(req));
                        break;
                    }
                case "status":
                    {
                        var st = JsonUtility.FromJson<OpenMascotAI.Jarvis.StatusMsg>(json);
                        if (st != null && st.stage == "tool_running") { var rid = st.req_id; _main.Enqueue(() => OnToolRunning(rid)); }
                        break;
                    }

                case "monitoring":
                    var monRes = JsonUtility.FromJson<MonitoringPacket>(json);
                    _main.Enqueue(() => OnMonitoring(monRes));
                    break;
                case "error":
                    {
                        DebugLog.Verbose(json);
                        var reqId = WsOpParser.QuickReqId(json);       // 서버가 에코한 chat 식별자(없으면 구 서버 — 가장 오래된 1건)
                        // 사유(message)는 이스케이프·유니코드가 섞인 서버 예외 문자열이라 IndexOf 추출 대신 JsonUtility로 읽는다.
                        string message = null;
                        try { message = JsonUtility.FromJson<ServerErrorFrame>(json)?.message; }
                        catch (System.Exception e) { DebugLog.Verbose("[WS] error 프레임 해석 실패: " + e.Message); }
                        _main.Enqueue(() => OnServerError(reqId, message));
                        break;
                    }
            }
        }

        /// <summary>
        /// error op(무방출 오류 종결) 처리 — 해당 chat의 대기 자격만 소모하고(C6), 남은 대기·재생이 없으면 "생각 중…"을 닫고 마이크를 돌려준 뒤
        /// 서버가 보낸 사유를 5~8초 말풍선으로 보인다(C1). 전에는 사유를 로그에만 남겨 "생각 중" 뒤 아무 말 없이 평상으로 돌아갔다.
        /// 말풍선 표시를 '제거'로 둔 사용자에게는 안내도 뜨지 않는다(시스템 안내와 같은 표시 규칙). 메인 스레드.
        /// </summary>
        private void OnServerError(string reqId, string message)
        {
            if (!_ledger.Resolve(reqId) || _ledger.IsWaiting || _hasActiveAnswer) return;
            if (IsIntroScene() || _panelManager == null) return;
            _panelManager.ResponseTextEnd(true);   // 세그먼트 없이 오류로 끝난 턴 — "생각 중…"을 닫고 마이크를 돌려준다(전송 시 Suppress됨)
            _thinkingBubbleGen = -1;
            SetLive2DIdle();
            // 말풍선 표시를 '제거'로 둔 사용자에게는 기존 동작 그대로(평상 표정으로만 돌아간다) — 말풍선 없이 슬픈 표정만 남지 않게.
            if (OpenMascotAI.Settings.SettingsService.Current != null && OpenMascotAI.Settings.SettingsService.Current.chat.bubbleText == 0)
            {
                DebugLog.Verbose("[WS] 서버 오류(말풍선 제거 설정이라 표시 안 함): " + message);
                return;
            }
            string text = ChatTurnNotices.ServerError(message, OpenMascotAI.Intro.PanelScreens.Home);   // 어디를 보면 되는지 — 관리 패널 홈의 서버 상태(캐릭터 앱 C9)
            if (_actionManager == null || !_actionManager.ErrorText(text, ChatTurnNotices.ErrorSeconds(text)))
                DebugLog.Verbose("[WS] 서버 오류 안내 생략(잠금·발화 중): " + text);
        }

        /// <summary>관찰/알림 잠금 해제 — 클라가 잠그고 보낸 관찰·알림의 결과 프레임(observe_result·notification_result) 또는
        /// 그 스트리밍 종결(chat_end source=observe|notification)이 도착했을 때(스펙 2026-09-10 §4-3 — 외부 트리거·하루 첫 인사의 종결은 아니다, S7 검토 (c)),
        /// 강제 중단·안전 타이머·보내지 못한 코루틴의 finally.
        /// 세대를 올려 업로드 중이던 옛 코루틴이 뒤늦게 패킷을 보내거나 남이 다시 건 잠금을 풀지 않게 한다(D26).</summary>
        private void ReleaseObserveBusy()
        {
            if (_observeTimeoutCo != null)
            {
                StopCoroutine(_observeTimeoutCo);
                _observeTimeoutCo = null;
            }
            _isObservingBusy = false;
            _observeLockGen++;
        }

        /// <summary>observe_result/notification_result(비스트리밍 선톡) 처리 — 클라가 잠그고 보낸 관찰·알림의 결과면 관찰 잠금을 풀고(외부 트리거·
        /// 하루 첫 인사의 결과는 잠금과 무관 — S7 검토 (c)), should_speak이면 말한다. 외부 트리거·하루 첫 인사는 답변 재생·채팅 대기 중이면
        /// 버리지 않고 미룬다(S7 검토 (a)). 관찰·알림은 기존 규칙(그때는 버림). 메인 스레드.</summary>
        private void OnObserveResult(ObserveResult res, string source)
        {
            if (res == null) return;
            // 서버 응답 도달 시 타임아웃 코루틴 해제 및 락 동기화 — 이 결과가 그 잠금의 짝일 때만
            if (ChatTurnLedger.HoldsObserveLock(source)) ReleaseObserveBusy();

            if (!res.should_speak)
            {
                if (desktopObserver != null && desktopObserver.showDebugLog) DebugLog.Verbose($"[관찰/알림]: 할 말 없음 ({res.reason})");
                return;
            }
            if (ChatTurnLedger.IsDeferrable(source) && ShouldDeferBackgroundSpeech)
            {
                int dropped = _deferredSpeech.AddComplete(new DeferredFrame { Result = res, Source = source }, Time.realtimeSinceStartup);
                DebugLog.Verbose($"[선톡 미룸] 답변 재생 중 도착 ({source}{(dropped > 0 ? $", 오래된 {dropped}건 버림" : "")})");
                return;
            }
            SpeakBackgroundResult(res, source);
        }

        /// <summary>
        /// 지금 도착한 관찰 발화를 버릴 것인가 — 리얼톡을 껐거나(2026-09-13) 방해 금지('먼저 말 걸기 쉬기'·방해 금지 시간·프로그램)가 시작됐다(K-18).
        /// 끄거나 쉬기를 켜는 순간 이미 서버로 올라간 틱의 한마디라 받는 쪽에서 시작을 막는다. 방해 금지 판정(앞 창 조회가 낄 수 있다)은 관찰 발화일 때만 한다.
        /// </summary>
        private static bool DropObserveSpeechNow(string source)
            => source == ChatTurnLedger.ObserveSource
               && ChatTurnLedger.DropObserveSpeech(source, OpenMascotAI.Settings.RuntimeState.IsRealTalk, DndBlocksBackground);

        /// <summary>단발 선톡 한 건을 말한다 — 채팅 대기·발화 중이면 버리고(미룬 것을 다시 흘릴 때는 한가하다), 리얼톡을 끈 뒤 도착한 관찰 발화도 버린다.
        /// 표정·말풍선·오디오(HandleResponseCompletion)를 시작한다. 메인 스레드.</summary>
        private void SpeakBackgroundResult(ObserveResult res, string source)
        {
            // [2순위 설움] 유저가 채팅 응답을 기다리는 중이거나 이미 대화 중이면 무시
            if (_isWaitingForChatResult || _hasActiveAnswer)
            {
                DebugLog.Verbose("[관찰/알림 무시] 현재 유저 채팅 처리 중이거나 대화 중입니다.");
                return;
            }
            // 리얼톡을 끈 뒤 도착한 관찰 발화 — 끄기 직전 올라간 틱의 늦은 결과라 말하지 않는다(2026-09-13).
            // '먼저 말 걸기 쉬기'(방해 금지)를 켠 뒤 도착한 것도 같다(점검 2026-11-17 K-18).
            if (DropObserveSpeechNow(source))
            {
                DebugLog.Verbose($"[관찰 무시] 리얼톡이 꺼졌거나 방해 금지가 시작된 뒤 도착한 발화입니다. ({res.llm_response})");
                return;
            }

            DebugLog.Verbose($"<color=cyan>[System 선톡]: {res.llm_response}</color> (이유: {res.reason}, {source})");

            if (IsIntroScene()) return;

            _hasActiveAnswer = true;

            _emotialController.UpdateLive2DExpression(string.IsNullOrEmpty(res.emotion) ? "Neutral" : res.emotion);
            _panelManager.ResponseTextProcess(res.llm_response, true);

            // 로그 기록은 서버가 직접 수행 (2026-08-07 WS 로그 RPC 전환) — 답변 처리 완료 흐름(오디오 재생 등)만 실행
            HandleResponseCompletion(res.llm_response, res.audio_filename);
        }

        /// <summary>chat_result(레거시 단일 프레임 답변, 서버 STREAM_CHAT=False) 처리 — 가장 오래된 대기 1건을 소모하고 전문을 한 번에 표시·재생한다. 메인 스레드.</summary>
        private void OnChatResult(ChatResult res)
        {
            if (IsIntroScene()) return;

            _ledger.Resolve(null);      // 레거시 단일 프레임 경로(STREAM_CHAT=False) — 식별자 없음
            if (_hasActiveAnswer) ForceStopResponse();

            _hasActiveAnswer = true;
            _emotialController.UpdateLive2DExpression(string.IsNullOrEmpty(res.emotion) ? "Neutral" : res.emotion);
            _panelManager.ResponseTextProcess(res.llm_response, true);

            // 로그 기록은 서버가 직접 수행 (2026-08-07 WS 로그 RPC 전환)
            HandleResponseCompletion(res.llm_response, res.audio_filename);
        }

        /// <summary>monitoring 응답 처리 — 상태 줄을 "정상"으로 다시 칠하고 GPU 카드(SaveController)를 갱신한다. SendMonitoringToServer 폴링의 짝. 메인 스레드.</summary>
        private void OnMonitoring(MonitoringPacket res) {
            if (IsIntroScene()) return;
            SetLive2DIdle();
            SetConnectedStatus();
            if (res != null) _saveController.OnMonitoringGuiServer(res.gpus, res.auto_roles);   // 0개도 그린다("서버 연결 후 표시됩니다")
        }

        #endregion
    }
}
