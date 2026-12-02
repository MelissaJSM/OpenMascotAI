// ──────────────────────────────────────────────────────────────────────────────
// AudioBridge/StreamingSampleMic.Pipeline.cs
// StreamingSampleMic의 파이프라인 조각 — 듣기 억제/재개(Suppress/Resume), 마이크 청크 → 워커 전달, 발화 완성 시
// WAV 인코딩 → 서버 /asr 전사 → 화자 판정·필터·호출명 처리(Audio/WakeNameMatcher — 공백 무시·이름 낱말 하나로도 호출, C11) → InputHandler.ProcessInput 전송.
// SuppressListening/ResumeListening은 ServerClient(응답 스트리밍·미디어 재생)·InputHandler·PanelManager·JarvisHost가 부른다.
// EN: Pipeline partial of StreamingSampleMic — suppress/resume listening, hand chunks to the worker, and on each
//     finished utterance run server ASR, speaker verdict, hallucination filter and wake-word before dispatching text.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Audio;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;
using OpenMascotAI.Live2D;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.AudioBridge
{
    // StreamingSampleMic — VAD 파이프라인 억제/재개·발화 전사·전송 (StreamingSampleMic.cs 분할)
    public partial class StreamingSampleMic
    {
        /// <summary>응답 대기/TTS 재생 동안 마이크 입력을 완전히 무시한다.</summary>
        public void SuppressListening() => _pipeline?.Suppress();

        /// <summary>응답이 끝나 다시 듣기 시작한다.</summary>
        public void ResumeListening() => _pipeline?.Resume();

        /// <summary>지금 듣기가 억제돼 있는가(파이프라인이 없으면 false) — 끊긴 턴 정리가 억제가 실제로 걸려 있을 때만 재개하려고 본다
        /// (안 걸려 있는데 재개하면 VoicePipeline.Resume의 쿨다운이 괜히 돈다, D26).</summary>
        public bool IsListeningSuppressed => _pipeline != null && _pipeline.State == PipelineState.Suppressed;

        #region Pipeline Event Handlers

        // 메인 스레드 (MicrophoneRecord.Update). chunk는 마이크 쪽 재사용 버퍼 — 워커가 Enqueue 안에서 복사한다.
        /// <summary>MicrophoneRecord.OnAudioChunk 구독자 — 블록을 워커 큐로 넘긴다(복사는 워커가).</summary>
        private void OnAudioChunk(float[] chunk, int count) => _worker?.Enqueue(chunk, count);

        // 워커 스레드 → 메인 스레드에서 전사 시작
        /// <summary>VoicePipeline.UtteranceReady 구독자(워커 스레드) — 디스패처로 메인 스레드에 넘겨 TranscribeAsync를 띄운다.</summary>
        private void OnUtteranceReady(float[] audio)
        {
            _dispatcher.Execute(() => { _ = TranscribeAsync(audio); });
        }

        /// <summary>
        /// 발화 하나를 서버 /asr로 보내 텍스트로 받고, 화자 판정(not_owner 거절·speaker_error 상태등)·TranscriptFilter·
        /// 호출명(voice.callNow) 규칙을 거쳐 InputHandler.ProcessInput에 넘긴다. 메인 스레드 전용(코루틴 콜백 대기는 Task.Yield 폴링).
        /// 어느 단계에서든 거절되면 이 발화만 버리고 계속 듣는다; 전송 직전에만 SuppressListening으로 자기 응답을 듣지 않게 한다.
        /// </summary>
        private async Task TranscribeAsync(float[] audio)
        {
            if (_isDestroyed || _isAppQuitting || !_isRunning) return;

            try
            {
                // 발화 WAV 인코딩 후 서버 /asr로 전사 요청 (콜백은 메인 스레드 코루틴)
                byte[] wav = WavEncoder.Encode(audio, microphoneRecord.Frequency);
                // 등록이 있을 때만 임계값을 실어 보낸다 — 없으면 서버는 판정 없이 기존과 같게 동작한다(스펙 §5)
                float? threshold = RuntimeState.SpeakerEnrolled
                    ? SpeakerThresholdModel.Clamp(S.Current.voice.speakerThreshold) : (float?)null;
                AsrResponse res = null;
                bool done = false;
                _serverClient.RequestAsr(wav, threshold, r => { res = r; done = true; });
                while (!done)
                {
                    if (_isDestroyed || _isAppQuitting) return;
                    await Task.Yield();
                }

                if (_isDestroyed || !_isRunning) return;
                if (res == null || res.code == "error" || res.code == "not_ready")
                {
                    DebugLog.Verbose($"[ASR] 인식 실패: {res?.code ?? "network"}");
                    // SpeakerError는 서버 장애 동안 유지 — 다음 판정 응답에서만 해제.
                    return;   // 이 발화만 버리고 계속 청취 (Suppress 안 함)
                }
                if (res.code == "speaker_error" || res.code == "bad_format")
                {
                    // 닫힘 실패 — 상태등 Error로 알린다(StatusLights.VadState). 다음 정상 응답에서 해제.
                    RuntimeState.SpeakerError = true;
                    DebugLog.Verbose($"[ASR] 화자 판정 오류({res.code}) — 서버 화자 모델(라이브러리 탭) 확인");
                    return;
                }
                RuntimeState.SpeakerError = false;
                if (SpeakerVerdict.IsJudged(res.similarity))
                {
                    RuntimeState.LastSpeakerSimilarity = res.similarity;
                    RuntimeState.LastSpeakerAccepted = res.code != "not_owner";
                    RuntimeState.SpeakerVerdictVersion++;
                }
                if (res.code == "not_owner")
                {
                    RuntimeState.SpeakerRejectUntil = RejectFlash.UntilFrom(Time.realtimeSinceStartup);
                    DebugLog.Verbose($"[ASR] 타인 음성 무시 sim={res.similarity:0.00}");
                    return;
                }
                if (res.code != "ok")
                {
                    DebugLog.Verbose($"[ASR] 무시({res.code}): lang={res.language}");
                    return;   // silent / non_korean / disabled — 잡음 취급
                }

                DebugLog.Verbose($"[ASR] 발화 전사: {res.text}");

                string clean = TranscriptFilter.Clean(res.text);
                if (clean == null)
                {
                    DebugLog.Verbose($"[ASR] 필터로 걸러짐: {res.text}");
                    return;
                }

                // 앞선 발화가 이미 응답을 시작했다면 이 발화는 버린다
                if (_pipeline == null || _pipeline.State == PipelineState.Suppressed) return;

                string textToSend = clean;

                // 호출 웨이크업 기능 (voice.callNow) — 판정은 WakeNameMatcher(순수, C11): 공백을 무시하고, 서버 캐릭터 이름 전체가 아니어도
                // 이름을 이루는 2자 이상 낱말 하나("모모세 히요리" → "히요리야")면 호출로 본다. 부르는 말(문장 앞·끝의 이름+호격 조사)만 떼고
                // 문장 속 이름은 그대로 보낸다. 전에는 이름 전체가 띄어쓰기까지 맞아야 해서 이름만 불러도 조용히 무시됐다.
                if (S.Current.voice.callNow)
                {
                    string callName = string.IsNullOrEmpty(S.Current.voice.callName) ? ChatSpeakerName.DefaultCharacterName : S.Current.voice.callName;   // loc-ignore 호출명 매칭 — ChatSpeakerName·AppSettings.voice.callName과 같은 기본 이름
                    var wake = WakeNameMatcher.Match(clean, callName);
                    if (!wake.Called)
                    {
                        DebugLog.Verbose($"[WakeUp] 호출명 '{callName}' 미포함, 무시: {clean}");
                        return;
                    }
                    if (!wake.HasMessage)
                    {
                        DebugLog.Verbose($"[WakeUp] 호출명 '{wake.MatchedName}'만 들려 무시(이름 뒤에 할 말이 없음): {clean}");
                        return;
                    }
                    DebugLog.Verbose($"[WakeUp] 호출명 '{wake.MatchedName}' 감지됨!");
                    textToSend = wake.Remainder;
                }

                // 응답 대기/재생 동안 완전 무시 — 전송 직전에 억제
                SuppressListening();
                // fromVoice=true — 자비스 고위험 확인은 화자 등록이 없으면 음성 답을 받지 않는다(부록 S6).
                _inputHandler?.ProcessInput(textToSend, true);
            }
            catch (Exception e)
            {
                DebugLog.Verbose(e.ToString());
            }
        }

        #endregion

    }
}
