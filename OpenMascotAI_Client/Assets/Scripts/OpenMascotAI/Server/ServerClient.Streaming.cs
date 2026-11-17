// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Streaming.cs
// ServerClient의 문장 단위 스트리밍 조각 — chat_segment(문장+TTS 파일명)·chat_end(종결·전문 감정) 수신, 세그먼트 오디오
// prefetch(GET {httpAudioBase}{audio_filename}), StreamPlaybackLoop의 seq 순 재생, chat_cancel 송신(ResetStreamingState).
// 턴 귀속·승격·stale 판정은 순수 ChatTurnLedger(_ledger)가 맡고 여기서는 MonoBehaviour 배선만 한다.
// 채팅 턴과 선톡(source=observe|notification|notify|greeting) 턴이 같은 경로를 탄다. 외부 트리거·하루 첫 인사가 답변 재생 중에 오면
// 버리지 않고 Features 조각의 대기열에 미뤄 두었다가 한가해진 뒤 이 경로로 다시 흘린다(S7 검토 (a)). 관찰 잠금은 클라가 잠그고 보낸
// 관찰·알림의 종결만 푼다(S7 검토 (c)). 조용한 모드면 받은 음성도 재생하지 않는다(F10). 모든 메서드는 메인 스레드(Update 큐·코루틴).
// EN: Sentence-streaming partial: receives chat_segment/chat_end, prefetches each segment's WAV, plays them in
//     seq order in StreamPlaybackLoop and sends chat_cancel on reset. Turn accounting lives in ChatTurnLedger;
//     everything here runs on the main thread.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 스트리밍 채팅(chat_segment/chat_end 수신·prefetch·순차 재생) 부분(partial).
    /// 스펙: docs/superpowers/specs/2026-08-31-chat-streaming-pipeline-design.md §6.</summary>
    public partial class ServerClient
    {
        /// <summary>수신한 문장 세그먼트 1건의 로컬 상태 — 다운로드 결과(clip)와 재생 가능 여부(ready)를 들고 있다.</summary>
        private class StreamSegment
        {
            /// <summary>턴 안 순번(0부터) — 재생 순서 키.</summary>
            public int seq;
            /// <summary>자막에 붙일 문장.</summary>
            public string text;
            /// <summary>서버 TTS 결과 파일명(빈 값 = 오디오 없음).</summary>
            public string audioFilename;
            public bool ttsEnabled;     // 서버 TTS 활성 여부 (꺼짐이면 audioFilename 없이도 폴백 대기하지 않는다)
            public AudioClip clip;      // 다운로드 성공 시에만 채워짐
            public bool ready;          // 재생 가능(다운로드 완료 — 실패 포함, 실패면 읽기 시간 폴백)
        }

        private readonly Dictionary<int, StreamSegment> _streamSegments = new();   // seq → 세그먼트 (현재 턴 것만; 턴 정리 때 클립 파괴)
        private readonly List<Coroutine> _streamDownloadCos = new();                // 진행 중 prefetch 코루틴 — 턴 정리 때 전부 중단
        private Coroutine _streamPlayCo;                                            // 현재 턴의 StreamPlaybackLoop (null = 재생 루프 없음)
        private bool _streamEndReceived;                                            // 현재 턴의 chat_end 도착 여부
        private int _streamTotal = -1;                                  // chat_end.segments (-1 = 미수신)
        private const float SegmentWaitTimeoutSec = 30f;                // 다음 세그먼트 대기 안전 상한

        // 도구 실행 신호(tool_running/tool_request)의 마지막 수신 시각 — 자비스 스트리밍 턴에서
        // 도구가 도는 동안(confirm 대기 최대 300초) 세그먼트 대기 30초 타임아웃이 턴을
        // 조기 종료하지 않도록, 대기 기준 시각을 이 값으로 미룬다 (게이트 스펙 §4).
        private float _streamWaitEpoch;

        // 채팅 대기 회계·턴 식별(스펙 2026-09-02 §5-1) — req_id 등록/해소, seg0 승격/stale 판정은 순수 로직(EditMode 테스트)에.
        private readonly ChatTurnLedger _ledger = new ChatTurnLedger();

        /// <summary>chat_segment 수신 — _ledger.Judge로 Accept/Promote/Stale을 가른 뒤(Promote면 BeginStreamTurn) 세그먼트를 등록하고
        /// 오디오가 있으면 prefetch를 시작한다. 재생 루프가 없으면 여기서 띄운다. 메인 스레드.</summary>
        private void OnChatSegment(ChatSegment seg)
        {
            if (IsIntroScene()) return;

            // 미루는 중인 외부 트리거·하루 첫 인사 턴의 후속 프레임 — 모아 두었다가 함께 재생한다(S7 검토 (a), Features 조각).
            if (_deferredSpeech.Owns(seg.turn_id)) { _deferredSpeech.Append(seg.turn_id, new DeferredFrame { Segment = seg }); return; }
            // 외부 트리거·하루 첫 인사의 첫 문장이 답변 재생·채팅 대기 중에(또는 앞서 미룬 말 뒤에) 왔다 — 서버는 이미 기록했으니 버리지 않고
            // 현재 답변 뒤로 미룬다(상한 2건·5분). 관찰·알림 선톡은 기존 규칙(버림)이다.
            if (seg.seq == 0 && seg.turn_id != _ledger.CurrentTurnId && ChatTurnLedger.IsDeferrable(seg.source) && ShouldDeferBackgroundSpeech)
            {
                int dropped = _deferredSpeech.BeginTurn(seg.turn_id, new DeferredFrame { Segment = seg }, Time.realtimeSinceStartup);
                DebugLog.Verbose($"[Stream] 답변 재생 중 도착한 선톡을 미룸 (turn={seg.turn_id}, source={seg.source}{(dropped > 0 ? $", 오래된 {dropped}건 버림" : "")})");
                return;
            }

            // busy = 기존 OnObserveResult 무시 조건과 동일(업로드 중 포함) — 캡처 첨부 업로드 중(Register 전) 도착한 선톡도 승격하지 않는다.
            // 리얼톡을 끈 뒤 도착한 관찰 발화도 승격하지 않는다(끄기 직전 올라간 틱의 늦은 결과, 2026-09-13).
            // '먼저 말 걸기 쉬기'(방해 금지)를 켠 뒤 도착한 것도 같다(점검 2026-11-17 K-18 — Protocol 조각의 DropObserveSpeechNow).
            // 이미 재생 중인 관찰 턴의 뒤 문장은 Judge가 Accept하므로 말하던 문장이 도중에 끊기지는 않는다.
            var verdict = _ledger.Judge(seg.turn_id, seg.seq, seg.req_id, Time.realtimeSinceStartup, seg.source,
                busy: _hasActiveAnswer || _isWaitingForChatResult || DropObserveSpeechNow(seg.source));
            if (verdict == SegmentVerdict.Stale)
            {
                // 취소·선점된 턴의 늦은 프레임(스펙 §3-2), 또는 채팅 대기·재생 중에 도착한 선톡(스펙 2026-09-10 §4-2)
                DebugLog.Verbose($"[Stream] stale 세그먼트 무시 (turn={seg.turn_id}, seq={seg.seq}, req={seg.req_id}, source={seg.source})");
                return;
            }
            if (verdict == SegmentVerdict.Promote) BeginStreamTurn(seg);

            var entry = new StreamSegment { seq = seg.seq, text = seg.text, audioFilename = seg.audio_filename, ttsEnabled = seg.tts_enabled };
            // 조용한 모드(F10)면 받은 음성도 재생하지 않는다 — 서버가 연결별 마지막 값을 따르는 외부 트리거나 tts 필드를 모르는 구 서버가 보낸
            // 목소리까지 막아 "목소리 끔"이 늘 지켜지게. 서버의 tts:false 턴(tts_enabled=false)과 같은 자막만 경로로 재생한다.
            if (QuietNow) { entry.audioFilename = null; entry.ttsEnabled = false; }
            if (string.IsNullOrEmpty(entry.audioFilename))
                entry.ready = true;                                     // TTS 꺼짐/실패 — 읽기 시간 폴백
            else
                _streamDownloadCos.Add(StartCoroutine(DownloadSegmentAudio(entry)));   // prefetch
            // 같은 seq가 중복 도착(재전송 등)하면 이전 클립을 파괴하고 덮어쓴다(누수 #9).
            // 혹시 그 클립이 지금 재생 중(_audioSource.clip과 동일)이면 먼저 멈춘 뒤 파괴한다.
            if (_streamSegments.TryGetValue(seg.seq, out var old) && old.clip != null)
            {
                if (_audioSource.clip == old.clip) _audioSource.Stop();
                Destroy(old.clip);
            }
            _streamSegments[seg.seq] = entry;

            _streamPlayCo ??= StartCoroutine(StreamPlaybackLoop());
        }

        /// <summary>새 턴 승격 직후의 시작 처리 — 이전 재생(선톡 등)을 서버에 chat_cancel 없이 로컬만 정리하고, 말풍선을 비운 뒤
        /// (일시 상태 "생각 중…"이면 비우지 않고 첫 문장이 덮어쓰게 둔다) 첫 문장 감정으로 표정을 잡고 _hasActiveAnswer를 올린다.</summary>
        private void BeginStreamTurn(ChatSegment first)
        {
            // 이전 재생(관찰 선톡 등) 로컬 정리 — ForceStopResponse는 쓰지 않는다:
            // 그 안의 chat_cancel 발신이 서버의 '현재 턴'(= 방금 시작된 이 턴)을 잘라먹는다.
            // 선톡 인수 시에만 필요 — 평상시 턴 시작에서 ResponseTextEnd(true)는 전송 시점에
            // 이미 걸린 마이크 Suppress를 풀어버리는 블립이 생긴다.
            if (_hasActiveAnswer)
            {
                if (_audioWaitCo != null) { StopCoroutine(_audioWaitCo); _audioSource.Stop(); _audioWaitCo = null; }
                if (_downloadAudioCo != null) { StopCoroutine(_downloadAudioCo); _downloadAudioCo = null; }
                if (_activeAudioReq != null) { _activeAudioReq.Abort(); _activeAudioReq = null; }
                _panelManager.ResponseTextEnd(true);        // 이전 말풍선 정리 (곧 첫 세그먼트가 다시 연다)
            }
            TakeOverLingeringBubble();   // 목소리 없는 앞 턴이 읽을 시간 동안 남겨 둔 말풍선(K-3) — 같은 뜻으로 정리한다(Media 조각)
            ResetStreamingState(sendCancel: false);
            // 남아 있던 시스템 안내 문구(오류·설정 안내)를 지우고 시작 — 첫 문장이 그 뒤에 이어 붙지 않게 (스펙 2026-09-02 §5-3).
            // 일시 상태("생각 중…" 등)는 남겨 둔다 — 첫 문장은 오디오를 받은 뒤에야 붙어서, 여기서 비우면 그 사이 빈 말풍선이
            // 보였다. 일시 상태는 첫 문장이 이어 붙지 않고 덮어쓴다(§5-4, K6 검토).
            if (!_panelManager.ShowingTransient) _panelManager.ResponseTextClear();
            _hasActiveAnswer = true;
            // 첫 문장 감정으로 표정 시작 + 로딩 표정 해제 (chat_end에서 전문 감정으로 갱신될 수 있다)
            _emotialController.UpdateLive2DExpression(string.IsNullOrEmpty(first.emotion) ? "Neutral" : first.emotion);
        }

        /// <summary>chat_end 수신 — 선톡 종결이면 관찰 잠금부터 풀고, 내 재생 턴이면 총 세그먼트 수·전문 감정을 반영해 재생 루프가 끝을 알게 한다.
        /// 다른 턴의 종결(선점·취소·세그먼트 0건)은 해당 req_id의 대기 자격만 지우고 필요하면 말풍선을 닫는다. 메인 스레드.</summary>
        private void OnChatEnd(ChatEnd end)
        {
            if (IsIntroScene()) return;

            // 미루는 중인 외부 트리거·하루 첫 인사 턴의 종결 — 함께 보관한다. 사용자가 말을 걸어 끊긴 턴(cancelled)은 버린다(S7 검토 (a)).
            if (_deferredSpeech.Owns(end.turn_id))
            {
                _deferredSpeech.Complete(end.turn_id, new DeferredFrame { End = end }, ChatTurnLedger.DropsDeferredTurn(end.error, end.segments));
                return;
            }

            // 선톡 종결 — 턴 여부와 무관하게 관찰 잠금부터 푼다(무시된 선톡도 이 프레임으로 다음 틱이 나간다). 단, 클라가 잠그고 보낸 관찰·알림의
            // 종결만 — 외부 트리거·하루 첫 인사의 종결로 풀면 업로드·응답을 기다리던 다른 관찰 요청의 잠금이 풀려 겹쳐 나간다(S7 검토 (c)).
            bool background = ChatTurnLedger.IsBackground(end.source);
            if (ChatTurnLedger.HoldsObserveLock(end.source)) ReleaseObserveBusy();

            var current = _ledger.CurrentTurnId;
            if (current == null || end.turn_id != current)
            {
                if (background)
                {
                    // 승격되지 않은(채팅 대기·재생 중이라 무시된) 선톡의 종결 — pending은 건드리지 않는다
                    DebugLog.Verbose($"[Stream] 선톡 종결 무시 (turn={end.turn_id}, source={end.source}, segments={end.segments}, error={end.error})");
                    return;
                }
                // 내 재생 턴이 아닌 종결 — 해당 chat의 대기 자격만 지운다.
                // req_id가 있으면 그 chat만(선점된 턴·취소된 턴 모두), 없으면(구 서버) 세그먼트 0건일 때 가장 오래된 1건.
                bool resolved = !string.IsNullOrEmpty(end.req_id)
                    ? _ledger.Resolve(end.req_id)
                    : (end.segments == 0 && _ledger.Resolve(null));
                if (resolved && !_ledger.IsWaiting && !_hasActiveAnswer)
                {
                    // 세그먼트 없이 끝난 턴(도구만 돌고 문장 0건·say/"…작업 중"/confirm 질문만 표시) — 남은 텍스트를 닫고 마이크를 돌려준다
                    _panelManager.ResponseTextEnd(true);
                    SetLive2DIdle();
                }
                if (!string.IsNullOrEmpty(end.error))
                    DebugLog.Verbose($"[Stream] 다른 턴의 종결 (segments={end.segments}, error={end.error}, req={end.req_id})");
                return;
            }

            _streamEndReceived = true;
            _streamTotal = end.segments;
            // 전문 재분석 감정 — 재생 중이라도 표정만 갱신 (목소리 톤은 이미 고정, 스펙 §5)
            if (!string.IsNullOrEmpty(end.emotion))
                _emotialController.UpdateLive2DExpression(end.emotion);
        }

        /// <summary>세그먼트 WAV prefetch(15초 타임아웃) — 성공하면 seg.clip, 실패해도 ready=true로 두어 재생 루프가 읽기 시간 폴백으로 넘어가게 한다.</summary>
        private IEnumerator DownloadSegmentAudio(StreamSegment seg)
        {
            var url = AudioUrl(seg.audioFilename);   // 접속 토큰이 있으면 token= 쿼리(음성 파일 서버, 보안 S2 2단계)
            using var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET);
            req.downloadHandler = new DownloadHandlerAudioClip(url, AudioType.WAV) { streamAudio = false };
            req.timeout = 15;
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
                seg.clip = DownloadHandlerAudioClip.GetContent(req);
            else
                DebugLog.Verbose($"[Stream] 세그먼트 오디오 다운로드 실패 (seq={seg.seq}): {req.error} — 읽기 시간 폴백");
            seg.ready = true;
        }

        /// <summary>턴 재생 루프 — seq 순으로 다음 세그먼트가 ready될 때까지 기다렸다가 자막을 붙이고 오디오를 재생(없으면 읽기 시간 대기)한다.
        /// chat_end로 총 개수를 알면 마지막 문장 뒤 여유(2초 또는 전문 읽기 시간)를 두고 턴을 닫는다. 세그먼트 대기가 30초(도구 실행 중엔 연장)를
        /// 넘기면 턴을 강제 종료한다. 첫 세그먼트 승격 직후 시작되어 턴당 하나만 돈다. 자막은 PanelManager가 맨 아래로 따라가게 붙이고(위로 올려 읽는 중이면 유지),
        /// 턴 끝에 마우스가 말풍선 위에 있으면 말풍선 닫기만 미룬다(C7).</summary>
        private IEnumerator StreamPlaybackLoop()
        {
            var myTurn = _ledger.CurrentTurnId;       // 이 루프가 재생하는 턴 (첫 세그먼트 승격 직후 시작된다)
            int next = 0;
            bool finished = false;
            bool anyAudioPlayed = false;
            bool lastShownSilently = false;           // 마지막 문장을 소리 없이 보였는가 — 도중에 '목소리 끄기'를 누른 턴도 끝에서 읽기 시간을 준다(K-8)
            var shownText = new System.Text.StringBuilder();
            while (!finished)
            {
                // 다음 세그먼트의 다운로드 완료(또는 턴 종료·타임아웃)를 기다린다
                float waitStart = Time.realtimeSinceStartup;
                StreamSegment seg = null;
                while (true)
                {
                    // '목소리 끄기'가 켜져 있으면 음성 내려받기를 기다리지 않는다 — 어차피 자막만 보인다(K-8, 늦게 온 클립은 턴 정리가 버린다)
                    if (_streamSegments.TryGetValue(next, out var s) && (s.ready || QuietNow)) { seg = s; break; }
                    if (_streamEndReceived && _streamTotal >= 0 && next >= _streamTotal) { finished = true; break; }
                    float baseTime = Mathf.Max(waitStart, _streamWaitEpoch);
                    if (Time.realtimeSinceStartup - baseTime > SegmentWaitTimeoutSec)
                    {
                        DebugLog.Verbose("[Stream] 세그먼트 대기 타임아웃 — 턴을 종료합니다.");
                        finished = true;
                        break;
                    }
                    yield return null;
                }
                if (finished) break;

                // '목소리 끄기'(F10)를 누른 뒤 차례가 온 문장 — 미리 받아 둔 목소리를 버리고 자막만 보인다(점검 2026-11-17 K-8:
                // 전에는 이미 받아 둔 문장이 끝까지 소리가 났다). 누른 뒤 도착한 문장은 OnChatSegment가 이미 소리 없이 등록한다.
                if (QuietNow && (seg.clip != null || seg.ttsEnabled))
                {
                    if (seg.clip != null) { Destroy(seg.clip); seg.clip = null; }
                    seg.ttsEnabled = false;
                }

                // 자막은 이 문장의 재생(또는 읽기) 시작 시점에 누적 (스펙 §6)
                _panelManager.ResponseTextAppend(seg.text, true);
                shownText.Append(seg.text).Append(' ');

                lastShownSilently = seg.clip == null && !seg.ttsEnabled;
                if (seg.clip != null)
                {
                    anyAudioPlayed = true;
                    // 에코 방어 — 첫 재생부터 Suppress, 해제는 턴 종료의 ResponseTextEnd(true)가 보장
                    GameManager.Instance.StreamingSampleMic?.SuppressListening();
                    _audioSource.clip = seg.clip;
                    _audioSource.Play();
                    float maxWait = seg.clip.length + 5.0f;
                    float t0 = Time.realtimeSinceStartup;
                    while (_audioSource.isPlaying)
                    {
                        if (Time.realtimeSinceStartup - t0 > maxWait)
                        {
                            DebugLog.Verbose("[Stream] 세그먼트 재생이 비정상적으로 길어짐. 다음으로 넘어갑니다.");
                            break;
                        }
                        yield return null;
                    }
                    // 재생 중에 '목소리 끄기'를 눌러 멈춘 문장(SilenceVoiceNow) — 소리 없이 보인 문장으로 친다(턴 끝에서 읽기 시간을 준다, K-8)
                    if (QuietNow) lastShownSilently = true;
                }
                else if (seg.ttsEnabled)
                {
                    // TTS 실패 문장 — 읽기 시간 폴백 (스펙 §7)
                    yield return new WaitForSeconds(CalculateReadingDuration(seg.text));
                }
                // tts_enabled=false(TTS 꺼짐) — 자막만 즉시 누적하고 바로 다음 문장 (스펙 §2)
                if (seg.clip != null) { Destroy(seg.clip); seg.clip = null; }
                next++;
            }

            // 턴 종료 — 오디오가 하나도 없던 턴(TTS 꺼짐)은 말풍선을 전문 기준 읽기 시간만큼 띄워 두되, 턴 자체(마이크·터치·리얼톡·알림을 막는
            // _hasActiveAnswer)는 짧은 여유 뒤에 끝낸다(점검 2026-11-17 K-3 — 전에는 읽기 시간 내내 막혔다: 200자면 약 62초).
            // 그 외는 기존과 같은 2초 여유 (기존 WaitForAudioEndRoutine 마무리 순서)
            // 도중에 '목소리 끄기'를 눌러 뒤 문장이 소리 없이 보인 턴(lastShownSilently)도 같은 길로 끝낸다 — 2초 뒤 닫으면 한꺼번에 뜬 글을 읽을 수 없다(K-8).
            float lingerSec = 0f;
            if ((!anyAudioPlayed || lastShownSilently) && shownText.Length > 0)
            {
                float reading = CalculateReadingDuration(shownText.ToString());
                yield return new WaitForSeconds(SilentTurnTiming.ReleaseAfterSec(reading));
                lingerSec = SilentTurnTiming.LingerSec(reading);
            }
            else
                yield return _wait2Sec;
            _ledger.EndTurn(myTurn);                 // 자기 턴일 때만 지운다 — 그 사이 승격된 새 턴 보호
            if (lingerSec > 0f)
                EndSilentTurnKeepBubble(lingerSec);  // 말풍선·감정 카드는 남은 읽기 시간 동안 남긴다(Media 조각 — 다음 말이 오면 그 글이 인수한다)
            else
            {
                // 마우스가 말풍선 위에 있으면(읽는 중) 말풍선만 남기고 떠난 뒤 2초에 닫는다(C7) — 턴 자체(마이크 재개·표정)는 여기서 끝낸다.
                _panelManager.ResponseTextEndUnlessHovered(true);
                SetLive2DIdle();
                _hasActiveAnswer = false;
            }
            _streamPlayCo = null;                   // 자기 자신 — StopCoroutine 대신 참조만 끊는다
            ResetStreamingState(sendCancel: false);
        }

        /// <summary>스트리밍 상태 정리. sendCancel=true면 서버에 chat_cancel도 보낸다(사용자 중단·새 메시지).</summary>
        private void ResetStreamingState(bool sendCancel)
        {
            // 첫 세그먼트 전(생성 중)에도 보낸다 — 서버는 turn_id를 검증하지 않고 '현재 턴'을 취소한다(스펙 2026-09-02 §5-2, C4).
            var current = _ledger.CurrentTurnId;
            if (sendCancel && (current != null || _ledger.IsWaiting) && IsOpen)
            {
                var pkt = new Packet<ChatCancelPayload>
                {
                    op = "chat_cancel",
                    data = new ChatCancelPayload { turn_id = current ?? "" }
                };
                SendJson(pkt);
            }
            if (_streamPlayCo != null)
            {
                StopCoroutine(_streamPlayCo);
                _streamPlayCo = null;
                _audioSource.Stop();    // 스트리밍 재생 중이던 오디오 즉시 정지 (스펙 §6)
            }
            foreach (var co in _streamDownloadCos)
                if (co != null) StopCoroutine(co);
            _streamDownloadCos.Clear();
            foreach (var s in _streamSegments.Values)
                if (s.clip != null) Destroy(s.clip);
            _streamSegments.Clear();
            _streamEndReceived = false;
            _streamTotal = -1;
            _streamWaitEpoch = 0f;
            // CurrentTurnId는 여기서 지우지 않는다 — Promote 직후 BeginStreamTurn이 이 함수를 부르기 때문.
            // 취소는 ForceStopResponse의 _ledger.CancelCurrentTurn(), 종료는 StreamPlaybackLoop의 EndTurn이 맡는다.
        }
    }
}
