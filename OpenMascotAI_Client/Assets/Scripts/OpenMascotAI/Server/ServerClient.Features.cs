// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Features.cs
// ServerClient의 클라이언트 기능 1(K8) 조각 — ① 외부 전송 표시(F5: /health의 llm_mode·api_preset·web_tools → 서버 탭 상태 줄 꼬리·상태등 표시)
// ② 조용한 모드(F10: 요청 페이로드 tts:false, 받은 음성도 재생하지 않는다) ③ 하루 첫 인사(F22: 그날 첫 헬스 OK 뒤 greeting op 한 번,
// greeting_result가 spoken·already_greeted일 때만 날짜 기록) ④ 새 대화 시작(F3: new_conversation op → 서버가 새 세션을 열고(빈 세션이면 재사용)
// new_conversation_result로 답한다, 서버가 한가해진 뒤 15초 무응답이면 시간 초과) ⑤ 답변 재생 중 도착한 외부 트리거·하루 첫 인사 선톡을 버리지 않고
// 현재 답변 뒤로 미루기(S7 검토 (a)).
// 판정은 Server.Protocol(OutboundStatus·DailyGreetingSession·NewConversationRequest·DeferredSpeechQueue)이 하고 여기는 배선만 한다.
// Update(TickFeatures)·Transport(헬스 OK·끊김)·Protocol(수신 op)·Streaming(세그먼트 미루기) 조각이 부른다. 메인 스레드 전용.
// EN: K8 client-features partial: outbound indicator from /health (F5), quiet mode tts flag and local mute (F10), first greeting of
//     the day (F22), "start a new conversation" request/reply/timeout (F3), and deferring server-initiated speech that arrives
//     while an answer is playing (S7 review (a)). Decisions live in Server.Protocol; this partial only wires them. Main thread only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Server.Protocol;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 K8 기능(외부 전송 표시·조용한 모드·하루 첫 인사·새 대화 시작·선톡 미루기) 부분(partial).</summary>
    public partial class ServerClient
    {
        #region F5 — 외부 전송 표시

        /// <summary>서버가 알려 준 외부 전송 상태(헬스 OK 때 /health 원문에서 읽는다). 끊기면 모름으로 되돌린다.</summary>
        private OutboundStatus _outbound = OutboundStatus.Unknown;
        /// <summary>_outbound의 상태등 라벨 줄(바뀔 때만 만든다 — 상태등이 매 프레임 읽어도 문자열을 새로 만들지 않게).</summary>
        private string _outboundLine = "";

        /// <summary>외부 전송 상태 — 상태등 옆 "외부 전송" 표시가 읽는다(모름이면 아무것도 표시하지 않는다).</summary>
        public OutboundStatus Outbound => _outbound;

        /// <summary>서버 등 호버 라벨의 외부 전송 줄("외부 전송: …", 모름이면 빈 문자열).</summary>
        public string OutboundLightLine => _outboundLine;

        /// <summary>외부 전송 상태를 바꾼다(헬스 OK·끊김) — 라벨 줄도 함께 만든다.</summary>
        private void SetOutbound(OutboundStatus status)
        {
            _outbound = status;
            _outboundLine = status.LightLine();
        }

        #endregion

        #region F10 — 조용한 모드

        /// <summary>조용한 모드가 켜져 있는가(settings misc.quietMode).</summary>
        private static bool QuietNow => S.Current != null && S.Current.misc.quietMode;

        /// <summary>요청 페이로드의 tts 값 — 조용한 모드면 false(서버가 그 발화의 목소리를 만들지 않는다). 구 서버는 이 필드를 무시한다.</summary>
        private static bool TtsWanted => !QuietNow;

        /// <summary>직전 프레임의 조용한 모드 값 — 켜지는 순간을 잡아 나고 있던 목소리를 멈춘다(점검 2026-11-17 K-8).</summary>
        private bool _quietWas;

        /// <summary>매 프레임 — '목소리 끄기'가 막 켜졌으면(트레이·캐릭터 메뉴·설정 어디서 켰든 settings 값으로 본다) 재생 중·대기 중인 목소리를 멈춘다.</summary>
        private void TickQuietMode()
        {
            bool quiet = QuietNow;
            if (quiet && !_quietWas) SilenceVoiceNow();
            _quietWas = quiet;
        }

        /// <summary>
        /// '목소리 끄기'를 누른 즉시 소리를 멈춘다(K-8) — 전에는 새로 받는 문장만 소리 없이 보였고 이미 받아 둔 문장은 끝까지 소리가 났다.
        /// 글·표정은 그대로 둔다: 스트리밍 턴은 재생 중인 문장만 멈추고(재생 루프가 다음 문장으로 넘어가 남은 문장을 자막만으로 잇는다 —
        /// StreamPlaybackLoop이 차례가 온 문장의 목소리를 버린다), 단발 답(레거시)은 내려받기·재생을 거두고 읽기 시간 대기로 바꾼다.
        /// </summary>
        private void SilenceVoiceNow()
        {
            if (IsIntroScene() || _audioSource == null) return;
            if (_streamPlayCo != null)
            {
                _audioSource.Stop();
                return;
            }
            // 단발 답(레거시) — 내려받는 중(_activeAudioReq)이거나 재생·재생 뒤 여유 중(_legacyClip)일 때만
            if (!_hasActiveAnswer || (_activeAudioReq == null && _legacyClip == null)) return;
            if (_downloadAudioCo != null) { StopCoroutine(_downloadAudioCo); _downloadAudioCo = null; }
            if (_activeAudioReq != null) { _activeAudioReq.Abort(); _activeAudioReq = null; }
            if (_audioWaitCo != null) { StopCoroutine(_audioWaitCo); _audioWaitCo = null; }
            _audioSource.Stop();
            if (_legacyClip != null)
            {
                Destroy(_legacyClip);
                if (_audioSource.clip == _legacyClip) _audioSource.clip = null;
                _legacyClip = null;
            }
            _audioWaitCo = StartCoroutine(WaitForTextReadRoutine(CalculateReadingDuration(_legacyText)));
        }

        #endregion

        #region F22 — 하루 첫 인사

        /// <summary>연결 하나의 하루 첫 인사 상태(보낼지·결과 기록 날짜).</summary>
        private readonly DailyGreetingSession _greeting = new DailyGreetingSession();
        /// <summary>보낼 차례지만 잠금 화면이 떠 있어 미뤘다 — 잠금이 풀리면 TickFeatures가 보낸다(같은 연결 안에서만).</summary>
        private bool _greetingDue;
        /// <summary>greeting op를 보낸 시각(realtimeSinceStartup) — 새 대화 시간 초과 판정이 "서버가 인사를 만드는 중"으로 보는 창의 기준.</summary>
        private float _greetingSentAt = -999f;
        /// <summary>인사를 보낸 뒤 이만큼(초)은 서버가 인사를 만드는 중으로 본다 — 결과가 끝내 오지 않는 구 서버에서 새 대화 시간 초과가 묶이지 않게.</summary>
        private const float GreetingBusyWindowSec = 45f;

        /// <summary>잠금 화면이 떠 있는가 — 잠긴 동안에는 알림처럼 인사도 보내지 않는다.</summary>
        private bool LockScreenActive => _actionManager != null && _actionManager.IsLockedPanelActive();

        /// <summary>헬스 OK(연결 준비 끝) 뒤 — 오늘 아직 인사하지 않았으면 greeting op를 한 번 보낸다(설정 "하루 첫 인사"를 끄면 보내지 않는다).
        /// 날짜는 이 컴퓨터의 현지 날짜다. 잠금 중이면 풀린 뒤로 미룬다.</summary>
        private void MaybeBeginDailyGreeting()
        {
            if (IsIntroScene() || S.Current == null) return;
            var misc = S.Current.misc;
            if (!_greeting.TryBegin(misc.dailyGreeting, misc.lastGreetingDate, DailyGreetingSession.DateOf(DateTime.Now))) return;
            if (LockScreenActive) { _greetingDue = true; return; }
            SendGreetingNow();
        }

        /// <summary>greeting op 송신(조용한 모드 값 포함) — 서버가 알림과 같은 발화 경로로 한두 마디 하고 greeting_result 한 건으로 답한다.</summary>
        private void SendGreetingNow()
        {
            DebugLog.Verbose("[Greeting] 하루 첫 인사 요청");
            _greetingSentAt = Time.realtimeSinceStartup;
            SendJson(new Packet<GreetingPayload> { op = "greeting", data = new GreetingPayload { tts = TtsWanted } });
        }

        /// <summary>greeting_result — spoken·already_greeted일 때만 그날 인사를 마친 것으로 기록한다(자동 저장, S7 검토 (b)). 그 밖(양보·빈 응답·오류)은
        /// 기록하지 않아 다음 접속 때 다시 인사한다.</summary>
        private void OnGreetingResult(GreetingResult res)
        {
            if (res == null) return;
            var date = _greeting.OnResult(res.spoken, res.reason);
            DebugLog.Verbose("[Greeting] 결과 " + (res.reason ?? "") + " (spoken=" + res.spoken + ") — 기록 " + (date ?? "없음"));
            if (date == null || S.Current == null || S.Current.misc.lastGreetingDate == date) return;
            S.Current.misc.lastGreetingDate = date;   // 설정창 밖 기록 — 확인 때 CarryOverExternalFields가 이월한다
            S.SaveAuto();
        }

        #endregion

        #region F3 — 새 대화 시작

        /// <summary>보낸 new_conversation — 응답을 받을 때까지 둔다(시간 초과를 알린 뒤에도 늦은 응답을 실제 결과로 알리려고, K8 검토 2c). 없으면 null.</summary>
        private NewConversationRequest _newConv;
        /// <summary>그 요청의 결과 콜백 — 시간 초과 안내 한 번, 그 뒤 늦게 온 실제 결과 한 번까지 불릴 수 있다.</summary>
        private Action<NewConversationOutcome> _newConvDone;

        /// <summary>새 대화 시작 요청의 응답을 기다리는 중인가(시간 초과를 알리기 전까지) — 트레이가 겹쳐 누른 것을 알린다.</summary>
        public bool NewConversationPending => _newConv != null && !_newConv.TimeoutNotified;

        /// <summary>
        /// 새 대화 시작을 서버에 요청한다(new_conversation) — 서버는 진행 중인 턴이 끝난 뒤 새 세션을 열고(빈 세션이면 재사용) new_conversation_result로 답한다.
        /// 결과는 onDone으로(메인 스레드): 응답 ok → Started(created=false면 AlreadyNew), ok=false → Failed, 끊김 → NotConnected, 서버가 한가해진 뒤 무응답 → TimedOut(구 서버)
        /// 또는 Delayed(이 op를 아는 서버). 시간 초과를 알린 뒤 응답이 오면 그 실제 결과로 한 번 더 부른다(K8 검토 2c).
        /// 이미 기다리는 요청이 있으면 보내지 않고 false. 미연결이면 바로 NotConnected를 콜백하고 true. 시간 초과를 알린 앞 요청이 남아 있으면
        /// 새 요청으로 바꾼다(그 늦은 응답은 버리고 새 요청의 결과로 알린다).
        /// </summary>
        public bool RequestNewConversation(Action<NewConversationOutcome> onDone)
        {
            if (NewConversationPending) return false;
            if (!IsOpen) { onDone?.Invoke(NewConversationOutcome.NotConnected); return true; }
            var rid = Guid.NewGuid().ToString("N");
            _newConv = new NewConversationRequest(rid, Time.realtimeSinceStartup);
            _newConvDone = onDone;
            SendJson(new Packet<NewConversationPayload> { op = "new_conversation", data = new NewConversationPayload { request_id = rid } });
            DebugLog.Verbose("[NewConversation] 요청 " + rid);
            return true;
        }

        /// <summary>new_conversation_result — 보낸 요청의 응답이면 결과를 알린다(created=false면 AlreadyNew — 빈 세션 재사용). 시간 초과를 알린 뒤 온 늦은 응답도
        /// 실제 결과로 알린다(서버는 이미 새 세션을 열었을 수 있다 — 시작됐으면 로그창도 갱신된다, K8 검토 2c). 모르는 request_id·두 번째 응답은 버린다.</summary>
        private void OnNewConversationResult(NewConversationResult res, bool created)
        {
            if (res == null || _newConv == null || !_newConv.TryAccept(res.request_id, out bool late))
            {
                DebugLog.Verbose("[NewConversation] 기다리지 않는 응답 무시 (" + (res?.request_id ?? "") + ")");
                return;
            }
            if (late) DebugLog.Verbose("[NewConversation] 시간 초과를 알린 뒤 온 응답 — 실제 결과로 다시 알림");
            CompleteNewConversation(NewConversationRequest.OutcomeFor(res.ok, created));
        }

        /// <summary>요청을 끝내고 콜백한다(마지막 결과). 콜백이 던져도 삼킨다.</summary>
        private void CompleteNewConversation(NewConversationOutcome outcome)
        {
            var done = _newConvDone;
            _newConv = null;
            _newConvDone = null;
            InvokeNewConversationDone(done, outcome);
        }

        /// <summary>시간 초과를 알린다 — 서버가 이 op를 알면(/health에 llm_mode) "답이 늦다", 모르면 구 서버 안내(K8 검토 2b). 요청은 늦은 응답을
        /// 받으려고 남긴다(콜백도 그대로).</summary>
        private void NotifyNewConversationTimeout()
        {
            _newConv.MarkTimeoutNotified();
            InvokeNewConversationDone(_newConvDone, NewConversationRequest.TimeoutOutcome(_outbound.Known));
        }

        /// <summary>결과 콜백 호출 — 던져도 삼킨다.</summary>
        private static void InvokeNewConversationDone(Action<NewConversationOutcome> done, NewConversationOutcome outcome)
        {
            DebugLog.Verbose("[NewConversation] 결과 " + outcome);
            try { done?.Invoke(outcome); }
            catch (Exception e) { DebugLog.Verbose("[NewConversation] 결과 콜백 실패: " + e.Message); }
        }

        /// <summary>서버가 new_conversation보다 앞선 일을 하는 중인가 — 채팅 대기·관찰 대기·인사 대기(보낸 뒤 45초까지)·재생·미룬 선톡.
        /// 그동안은 시간 초과를 재지 않는다(서버는 연결별 큐에서 앞선 일을 끝낸 뒤 new_conversation을 처리한다).</summary>
        private bool ServerAheadOfNewConversation
            => _isWaitingForChatResult || _isObservingBusy || _hasActiveAnswer || _deferredSpeech.Count > 0
               || (_greeting.Pending && Time.realtimeSinceStartup - _greetingSentAt < GreetingBusyWindowSec);

        /// <summary>서버가 턴을 처리하는 중인가(채팅 대기·관찰 대기·인사 대기·재생·미룬 선톡) — 세션 op는 그동안 보내지 않는다(큐 뒤에 묶여 10초 타임아웃에 걸린다).</summary>
        public bool IsBusyForSessionOps => ServerAheadOfNewConversation;

        #endregion

        #region S7 검토 (a) — 답변 재생 중 도착한 선톡 미루기

        /// <summary>미뤄 둔 수신 프레임 하나 — 스트리밍 세그먼트·종결, 또는 단발 결과(출처와 함께).</summary>
        private sealed class DeferredFrame
        {
            /// <summary>스트리밍 세그먼트(chat_segment).</summary>
            public ChatSegment Segment;
            /// <summary>스트리밍 종결(chat_end).</summary>
            public ChatEnd End;
            /// <summary>단발 결과(notification_result source=notify|greeting).</summary>
            public ObserveResult Result;
            /// <summary>단발 결과의 출처.</summary>
            public string Source;
        }

        /// <summary>미룬 외부 트리거·하루 첫 인사(상한 2건·5분).</summary>
        private readonly DeferredSpeechQueue<DeferredFrame> _deferredSpeech = new DeferredSpeechQueue<DeferredFrame>();

        /// <summary>미뤄 둔 선톡이 남아 있는가 — 놓친 알림 요약(K9 F14, NotificationManager)은 이것이 다 재생된 뒤에 보낸다(같은 대기 모델의 순서: 이미 받은 말이 먼저).</summary>
        public bool HasDeferredSpeech => _deferredSpeech.Count > 0;
        /// <summary>미룬 프레임을 다시 흘리는 중 — 수신 처리기가 그 프레임을 또 미루지 않게 한다.</summary>
        private bool _replayingDeferred;

        /// <summary>미룰 상황인가 — 답변 재생·채팅 대기 중이거나, 앞서 미룬 말이 남아 있으면(순서를 지키려고) 미룬다. 다시 흘리는 중에는 미루지 않는다.</summary>
        private bool ShouldDeferBackgroundSpeech => !_replayingDeferred && (_hasActiveAnswer || _isWaitingForChatResult || _deferredSpeech.Count > 0);

        /// <summary>한가해진 뒤(재생·대기·입력 전송 없음) 여유 1초가 지나면 가장 오래된 미룬 말을 평소 수신 경로로 다시 흘린다.</summary>
        private void FlushDeferredSpeechIfIdle(float now)
        {
            // 목소리 없는 답의 말풍선이 읽을 시간 동안 남아 있으면(_bubbleLingerCo, K-3) 그 뒤에 흘린다 — 미뤄 둔 말이 읽던 답을 바로 덮지 않게(전과 같은 순서).
            bool idle = IsOpen && !_hasActiveAnswer && !_isWaitingForChatResult && !IsUserTyping && _bubbleLingerCo == null;
            if (!_deferredSpeech.ShouldFlush(idle, now) || !_deferredSpeech.TryTake(now, out var frames)) return;
            DebugLog.Verbose("[Deferred] 미뤄 둔 선톡 재생 (" + frames.Count + " 프레임)");
            ReplayDeferred(frames);
        }

        /// <summary>미룬 프레임을 도착 순서대로 평소 처리기에 넘긴다 — 첫 세그먼트가 새 턴으로 승격되고 나머지는 그 턴에 붙는다.</summary>
        private void ReplayDeferred(List<DeferredFrame> frames)
        {
            _replayingDeferred = true;
            try
            {
                foreach (var f in frames)
                {
                    if (f.Segment != null) OnChatSegment(f.Segment);
                    else if (f.End != null) OnChatEnd(f.End);
                    else if (f.Result != null) SpeakBackgroundResult(f.Result, f.Source);
                }
            }
            finally { _replayingDeferred = false; }
        }

        #endregion

        /// <summary>매 프레임(Update) — 새 대화 시간 초과, 잠금 때문에 미룬 인사, 미룬 선톡 재생.</summary>
        private void TickFeatures()
        {
            float now = Time.realtimeSinceStartup;
            TickQuietMode();   // '목소리 끄기'가 막 켜졌으면 나고 있던 목소리를 멈춘다(K-8)
            if (_newConv != null && !_newConv.TimeoutNotified && _newConv.TimedOut(now, ServerAheadOfNewConversation))
                NotifyNewConversationTimeout();
            if (_greetingDue && IsOpen && _healthOk && !LockScreenActive)
            {
                _greetingDue = false;
                // 잠긴 사이 기타 탭 "하루 첫 인사"를 껐으면 보내지 않는다(K8 검토 5).
                if (_greeting.ConfirmDeferred(S.Current != null && S.Current.misc.dailyGreeting)) SendGreetingNow();
            }
            if (_deferredSpeech.Count > 0) FlushDeferredSpeechIfIdle(now);
        }

        /// <summary>연결이 끊겼다(Close의 메인 스레드 정리) — 외부 전송 정보는 모름으로, 인사는 다음 연결에서 다시, 미룬 선톡은 버리고(되살린 뒤의 옛 말은
        /// 하지 않는다), 기다리던 새 대화 요청은 미연결로 끝낸다(경계가 옮겨졌는지 알 수 없다). 시간 초과를 이미 알린 요청은 조용히 거둔다
        /// (늦은 응답은 끊긴 연결로는 오지 않고, 끊김은 상태등·상태 줄이 알린다).</summary>
        private void ResetFeaturesOnDisconnect()
        {
            SetOutbound(OutboundStatus.Unknown);
            _greeting.OnDisconnected();
            _greetingDue = false;
            _deferredSpeech.Clear();
            if (_newConv == null) return;
            if (_newConv.TimeoutNotified) { _newConv = null; _newConvDone = null; }
            else CompleteNewConversation(NewConversationOutcome.NotConnected);
        }
    }
}
