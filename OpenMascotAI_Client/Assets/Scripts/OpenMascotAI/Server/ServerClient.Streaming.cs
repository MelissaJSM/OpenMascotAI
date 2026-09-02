using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 스트리밍 채팅(chat_segment/chat_end 수신·prefetch·순차 재생) 부분(partial).
    /// 스펙: docs/superpowers/specs/2026-08-31-chat-streaming-pipeline-design.md §6.</summary>
    public partial class ServerClient
    {
        private class StreamSegment
        {
            public int seq;
            public string text;
            public string audioFilename;
            public bool ttsEnabled;     // 서버 TTS 활성 여부 (꺼짐이면 audioFilename 없이도 폴백 대기하지 않는다)
            public AudioClip clip;      // 다운로드 성공 시에만 채워짐
            public bool ready;          // 재생 가능(다운로드 완료 — 실패 포함, 실패면 읽기 시간 폴백)
        }

        private string _streamTurnId;                                   // 진행 중 턴 (null = 없음)
        private readonly Dictionary<int, StreamSegment> _streamSegments = new();
        private readonly List<Coroutine> _streamDownloadCos = new();
        private Coroutine _streamPlayCo;
        private bool _streamEndReceived;
        private int _streamTotal = -1;                                  // chat_end.segments (-1 = 미수신)
        private const float SegmentWaitTimeoutSec = 30f;                // 다음 세그먼트 대기 안전 상한

        // 도구 실행 신호(tool_running/tool_request)의 마지막 수신 시각 — 자비스 스트리밍 턴에서
        // 도구가 도는 동안(confirm 대기 최대 300초) 세그먼트 대기 30초 타임아웃이 턴을
        // 조기 종료하지 않도록, 대기 기준 시각을 이 값으로 미룬다 (게이트 스펙 §4).
        private float _streamWaitEpoch;

        // 보냈지만 아직 턴(세그먼트/결과/오류)으로 소모되지 않은 chat 수.
        // 미지 seq0 수락 자격을 이 카운터로 센다 — 불리언이면 연타·오류 인터리빙에서
        // 고스트 턴이 자격을 소모해 진짜 턴이 드랍된다 (2026-08-31 리뷰).
        private int _pendingChats;

        private void ConsumePendingChat()
        {
            if (_pendingChats > 0) _pendingChats--;
            _isWaitingForChatResult = _pendingChats > 0;
        }

        private void OnChatSegment(ChatSegment seg)
        {
            if (IsIntroScene()) return;

            if (_streamTurnId != seg.turn_id)
            {
                // 취소 직후 전송 중이던 낡은 턴의 프레임 방어 (스펙 §3-2).
                // seq 0이라도 우리가 응답을 기다리는 중이 아니면(대기 자격 0) stale — 중단 직후
                // 도착한 취소된 턴의 첫 프레임이 새 턴으로 승격되는 레이스를 막는다.
                if (seg.seq != 0 || _pendingChats == 0)
                {
                    DebugLog.Verbose($"[Stream] stale 세그먼트 무시 (turn={seg.turn_id}, seq={seg.seq})");
                    return;
                }
                BeginStreamTurn(seg);
            }

            var entry = new StreamSegment { seq = seg.seq, text = seg.text, audioFilename = seg.audio_filename, ttsEnabled = seg.tts_enabled };
            if (string.IsNullOrEmpty(seg.audio_filename))
                entry.ready = true;                                     // TTS 꺼짐/실패 — 읽기 시간 폴백
            else
                _streamDownloadCos.Add(StartCoroutine(DownloadSegmentAudio(entry)));   // prefetch
            _streamSegments[seg.seq] = entry;

            _streamPlayCo ??= StartCoroutine(StreamPlaybackLoop());
        }

        private void BeginStreamTurn(ChatSegment first)
        {
            ConsumePendingChat();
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
            ResetStreamingState(sendCancel: false);
            _hasActiveAnswer = true;
            _streamTurnId = first.turn_id;
            // 첫 문장 감정으로 표정 시작 + 로딩 표정 해제 (chat_end에서 전문 감정으로 갱신될 수 있다)
            _emotialController.UpdateLive2DExpression(string.IsNullOrEmpty(first.emotion) ? "Neutral" : first.emotion);
        }

        private void OnChatEnd(ChatEnd end)
        {
            if (IsIntroScene()) return;

            if (_streamTurnId == null || end.turn_id != _streamTurnId)
            {
                // 세그먼트가 하나도 없던 턴(빈 응답·전량 취소) — 해당 chat의 대기 자격만 소모
                if (end.segments == 0 && _pendingChats > 0)
                {
                    ConsumePendingChat();
                    if (_pendingChats == 0) SetLive2DIdle();
                    if (!string.IsNullOrEmpty(end.error))
                        DebugLog.Verbose($"[Stream] 턴이 세그먼트 없이 종료됨 (error={end.error})");
                }
                return;
            }

            _streamEndReceived = true;
            _streamTotal = end.segments;
            // 전문 재분석 감정 — 재생 중이라도 표정만 갱신 (목소리 톤은 이미 고정, 스펙 §5)
            if (!string.IsNullOrEmpty(end.emotion))
                _emotialController.UpdateLive2DExpression(end.emotion);
        }

        private IEnumerator DownloadSegmentAudio(StreamSegment seg)
        {
            var url = httpAudioBase + seg.audioFilename;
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

        private IEnumerator StreamPlaybackLoop()
        {
            int next = 0;
            bool finished = false;
            bool anyAudioPlayed = false;
            var shownText = new System.Text.StringBuilder();
            while (!finished)
            {
                // 다음 세그먼트의 다운로드 완료(또는 턴 종료·타임아웃)를 기다린다
                float waitStart = Time.realtimeSinceStartup;
                StreamSegment seg = null;
                while (true)
                {
                    if (_streamSegments.TryGetValue(next, out var s) && s.ready) { seg = s; break; }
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

                // 자막은 이 문장의 재생(또는 읽기) 시작 시점에 누적 (스펙 §6)
                _panelManager.ResponseTextAppend(seg.text, true);
                shownText.Append(seg.text).Append(' ');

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

            // 턴 종료 — 오디오가 하나도 없던 턴(TTS 꺼짐)은 전문 기준 읽기 시간으로 1회 대기,
            // 그 외는 기존과 같은 2초 여유 (기존 WaitForAudioEndRoutine 마무리 순서)
            if (!anyAudioPlayed && shownText.Length > 0)
                yield return new WaitForSeconds(CalculateReadingDuration(shownText.ToString()));
            else
                yield return _wait2Sec;
            _panelManager.ResponseTextEnd(true);
            SetLive2DIdle();
            _hasActiveAnswer = false;
            _streamPlayCo = null;                   // 자기 자신 — StopCoroutine 대신 참조만 끊는다
            ResetStreamingState(sendCancel: false);
        }

        /// <summary>스트리밍 상태 정리. sendCancel=true면 서버에 chat_cancel도 보낸다(사용자 중단·새 메시지).</summary>
        private void ResetStreamingState(bool sendCancel)
        {
            if (sendCancel && _streamTurnId != null && IsOpen)
            {
                var pkt = new Packet<ChatCancelPayload>
                {
                    op = "chat_cancel",
                    data = new ChatCancelPayload { turn_id = _streamTurnId }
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
            _streamTurnId = null;
            _streamEndReceived = false;
            _streamTotal = -1;
            _streamWaitEpoch = 0f;
        }
    }
}
