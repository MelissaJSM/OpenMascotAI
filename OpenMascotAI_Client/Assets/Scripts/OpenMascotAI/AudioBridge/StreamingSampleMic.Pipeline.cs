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
    public partial class StreamingSampleMic : MonoBehaviour
    {
        /// <summary>응답 대기/TTS 재생 동안 마이크 입력을 완전히 무시한다.</summary>
        public void SuppressListening() => _pipeline?.Suppress();

        /// <summary>응답이 끝나 다시 듣기 시작한다.</summary>
        public void ResumeListening() => _pipeline?.Resume();

        #region Pipeline Event Handlers

        // 메인 스레드 (MicrophoneRecord.Update). chunk는 마이크 쪽 재사용 버퍼 — 워커가 Enqueue 안에서 복사한다.
        private void OnAudioChunk(float[] chunk, int count) => _worker?.Enqueue(chunk, count);

        // 워커 스레드 → 메인 스레드 디스패치
        private void OnSpeechActivityChanged(bool active)
        {
            _dispatcher.Execute(() =>
            {
                if (_isDestroyed || microphoneRecord == null) return;
                // 상태등 색은 StatusLights가 마이크 동작 여부로 칠한다 —
                // 여기서 스프라이트를 갈아끼우면 새 아이콘이 옛 그림으로 되돌아간다.
            });
        }

        // 워커 스레드 → 메인 스레드에서 전사 시작
        private void OnUtteranceReady(float[] audio)
        {
            _dispatcher.Execute(() => { _ = TranscribeAsync(audio); });
        }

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

                // 호출 웨이크업 기능 (voice.callNow)
                if (S.Current.voice.callNow)
                {
                    string callName = string.IsNullOrEmpty(S.Current.voice.callName) ? "루시아" : S.Current.voice.callName;   // loc-ignore 호출명 매칭(캐릭터 이름)
                    if (!clean.Contains(callName))
                    {
                        DebugLog.Verbose($"[WakeUp] 호출명 '{callName}' 미포함, 무시: {clean}");
                        return;
                    }
                    DebugLog.Verbose($"[WakeUp] 호출명 '{callName}' 감지됨!");

                    textToSend = clean.Replace(callName, "").Trim();
                    if (textToSend.Length == 0) return;
                }

                // 응답 대기/재생 동안 완전 무시 — 전송 직전에 억제
                SuppressListening();
                _inputHandler?.ProcessInput(textToSend);
            }
            catch (Exception e)
            {
                DebugLog.Verbose(e.ToString());
            }
        }

        #endregion

    }
}
