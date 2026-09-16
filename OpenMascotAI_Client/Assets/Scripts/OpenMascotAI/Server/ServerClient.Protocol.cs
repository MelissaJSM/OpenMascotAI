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

                // 관찰 결과와 알림 결과는 동일한 포맷(ObserveResult)으로 처리합니다.
                case "observe_result":
                case "notification_result":
                    {
                        var res = JsonUtility.FromJson<ObserveResult>(json);
                        string source = op == "observe_result" ? ChatTurnLedger.ObserveSource : "notification";
                        _main.Enqueue(() => OnObserveResult(res, source));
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

                // 로그 RPC 응답 — request_id로 pending 콜백 매칭 (파싱·실행은 _main 큐에서)
                case "log_query_result":
                case "log_delete_result":
                case "log_delete_all_result":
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
                        if (st != null && st.stage == "tool_running") _main.Enqueue(OnToolRunning);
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
                        _main.Enqueue(() =>
                        {
                            // 무방출 오류 턴(chat_end 없이 error로 종료) — 해당 chat의 대기 자격만 소모 (C6)
                            if (_ledger.Resolve(reqId) && !_ledger.IsWaiting && !_hasActiveAnswer)
                            {
                                _panelManager.ResponseTextEnd(true);   // 세그먼트 없이 오류로 끝난 턴 — 남은 텍스트를 닫고 마이크를 돌려준다(전송 시 Suppress됨)
                                SetLive2DIdle();
                            }
                        });
                        break;
                    }
            }
        }

        /// <summary>관찰/알림 잠금 해제 — 결과 프레임(observe_result·notification_result) 또는
        /// 선톡 스트리밍 종결(chat_end source≠chat)이 도착했을 때(스펙 2026-09-10 §4-3).</summary>
        private void ReleaseObserveBusy()
        {
            if (_observeTimeoutCo != null)
            {
                StopCoroutine(_observeTimeoutCo);
                _observeTimeoutCo = null;
            }
            _isObservingBusy = false;
        }

        private void OnObserveResult(ObserveResult res, string source)
        {
            // 서버 응답 도달 시 타임아웃 코루틴 해제 및 락 동기화
            ReleaseObserveBusy();

            if (res.should_speak)
            {
                // [2순위 설움] 유저가 채팅 응답을 기다리는 중이거나 이미 대화 중이면 무시
                if (_isWaitingForChatResult || _hasActiveAnswer)
                {
                    DebugLog.Verbose("[관찰/알림 무시] 현재 유저 채팅 처리 중이거나 대화 중입니다.");
                    return;
                }
                // 리얼톡을 끈 뒤 도착한 관찰 발화 — 끄기 직전 올라간 틱의 늦은 결과라 말하지 않는다(2026-09-13)
                if (ChatTurnLedger.DropObserveSpeech(source, OpenMascotAI.Settings.RuntimeState.IsRealTalk))
                {
                    DebugLog.Verbose($"[관찰 무시] 리얼톡이 꺼진 뒤 도착한 발화입니다. ({res.llm_response})");
                    return;
                }

                DebugLog.Verbose($"<color=cyan>[System 선톡]: {res.llm_response}</color> (이유: {res.reason})");

                if (IsIntroScene()) return;

                _hasActiveAnswer = true;

                _emotialController.UpdateLive2DExpression(string.IsNullOrEmpty(res.emotion) ? "Neutral" : res.emotion);
                _panelManager.ResponseTextProcess(res.llm_response, true);

                // 로그 기록은 서버가 직접 수행 (2026-08-07 WS 로그 RPC 전환) — 답변 처리 완료 흐름(오디오 재생 등)만 실행
                HandleResponseCompletion(res.llm_response, res.audio_filename);
            }
            else
            {
                if (desktopObserver.showDebugLog) DebugLog.Verbose($"[관찰/알림]: 할 말 없음 ({res.reason})");
            }
        }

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

        private void OnMonitoring(MonitoringPacket res) {
            if (IsIntroScene()) return;
            SetLive2DIdle();
            SetConnectedStatus();
            if (res != null) _saveController.OnMonitoringGuiServer(res.gpus, res.auto_roles);   // 0개도 그린다("서버 연결 후 표시됩니다")
        }

        #endregion
    }
}
