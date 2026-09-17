// ──────────────────────────────────────────────────────────────────────────────
// AudioBridge/StreamingSampleMic.Capture.cs
// StreamingSampleMic의 시작/중지 조각 — 버튼 토글(OnButtonPressed)·재시작(OnRestart)·게이트 아래의 SafeStart/SafeStop·
// 파이프라인 폐기(DisposePipeline)·마이크 버튼 스프라이트. 시작 전 서버 ASR 준비·장치 점유(화자 등록 녹음)를 확인하고
// 실패 종류를 ErrorCharacterAction 코드(2001/2002/2005/2006)로 나눠 안내한다.
// EN: Start/stop partial of StreamingSampleMic — button toggle and restart entry points, gated SafeStart/SafeStop,
//     pipeline disposal and mic-button sprites, mapping failures to the character error codes.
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
    // StreamingSampleMic — 마이크 시작/중지·재시작·버튼 UI (StreamingSampleMic.cs 분할)
    public partial class StreamingSampleMic
    {
        /// <summary>마이크 버튼 클릭 시 호출. 스트리밍을 시작하거나 중지한다.</summary>
        public async void OnButtonPressed()
        {
            // 게이트 소유권 플래그 — 획득 전 조기 return 경로에서 남의 게이트를 풀지 않도록
            bool acquired = false;
            try
            {
                // 환경 검증 (VAD 모델 설치 여부)
                if (!RuntimeState.IsExistedVad)
                {
                    _actionManager.ErrorCharacterAction(2002, false);
                    return;
                }

                // 서버 ASR 준비 확인 — 꺼짐/미기동이면 시작하지 않는다
                // (중지 요청은 서버 상태와 무관하게 항상 허용해야 하므로 시작할 때만 조회)
                if (!_isRunning)
                {
                    bool? asrOk = null;
                    _serverClient.RequestAsrStatus(s =>
                    {
                        SpeakerStatusCache.Apply(s);   // 등록 여부를 세션에 캐시 — TranscribeAsync가 임계값 동봉 여부를 결정
                        asrOk = (s != null && s.enabled && s.ready);
                    });
                    while (asrOk == null)
                    {
                        if (_isDestroyed || _isAppQuitting) return;
                        await Task.Yield();
                    }
                    if (asrOk != true)
                    {
                        _actionManager.ErrorCharacterAction(2001, false);   // "인식 준비 안 됨" 안내
                        return;
                    }

                    // 화자 등록 녹음(UtteranceSampler)이 같은 장치를 쥐고 있으면 시작을 거부한다.
                    // 그냥 열면 Unity가 장치를 재개방해 샘플러 녹음이 죽고, 이후 샘플러의 Microphone.End가
                    // 메인 클립까지 끊어 "상태등은 On인데 무음"이 된다.
                    if (Microphone.IsRecording(microphoneRecord.SelectedMicDevice))
                    {
                        DebugLog.Verbose("[Mic] 장치가 다른 곳(화자 등록 녹음)에서 사용 중 — 시작 거부");
                        _actionManager.ErrorCharacterAction(2006, false);
                        return;   // 게이트 획득 전이라 finally가 남의 게이트를 풀 일은 없다
                    }
                }

                await _gate.WaitAsync();
                acquired = true;
                if (!_isRunning)
                    await SafeStartAsync();
                else
                    await SafeStopAsync();
            }
            catch (Exception e)
            {
                DebugLog.Verbose("마이크 스트림 토글 중 예외");
                DebugLog.Verbose(e.ToString());

                // onnx 실패만 VAD 모델 문제(2002)로 구분하고, 나머지는 일반 오류(2005)로 처리
                // (구 클라 전사 시절의 "null → 2001" 휴리스틱은 서버 ASR 전환으로 제거)
                var msg = e.ToString();
                if (msg.IndexOf("onnx", StringComparison.OrdinalIgnoreCase) >= 0)
                    _actionManager.ErrorCharacterAction(2002, false);
                else if (msg.Contains(MicBusyMessage))
                    // 장치 점유는 VAD/마이크 고장이 아니다 — 2005로 오분류해 IsExistedVad를 끄면 다음 시작까지 막힌다.
                    _actionManager.ErrorCharacterAction(2006, false);
                else
                {
                    _actionManager.ErrorCharacterAction(2005, false);
                    RuntimeState.IsExistedVad = false;
                }
            }
            finally
            {
                if (acquired) _gate.Release();
            }
        }

        /// <summary>설정 변경 등으로 스트리밍을 재시작할 때 호출.</summary>
        public async void OnRestart()
        {
            bool acquired = false;
            try
            {
                await _gate.WaitAsync();
                acquired = true;
                await SafeStopAsync();
                await SafeStartAsync();
            }
            catch (Exception e)
            {
                DebugLog.Verbose("OnRestart 중 예외");
                DebugLog.Verbose(e.ToString());
                if (e.ToString().Contains(MicBusyMessage))
                    _actionManager.ErrorCharacterAction(2006, false);   // 장치 점유 — IsExistedVad는 건드리지 않는다
                else
                {
                    _actionManager.ErrorCharacterAction(2005, false);
                    RuntimeState.IsExistedVad = false;
                }
            }
            finally
            {
                if (acquired) _gate.Release();
            }
        }

        #region Start / Stop

        /// <summary>
        /// 세션 부품(VAD 어댑터 → StreamingVad → VoicePipeline → 워커)을 만들고 마이크를 연다. 게이트(_gate)를 잡은 채로만 부른다.
        /// VAD 로드는 Task.Run — 그 사이 파괴됐으면 어댑터를 바로 버린다. 실패하면 부분 초기화를 DisposePipeline으로 되돌리고 재던진다
        /// (장치 점유는 MicBusyMessage 예외로 구분). 성공 시 _isRunning=true·버튼 스프라이트 갱신.
        /// </summary>
        private async Task SafeStartAsync()
        {
            if (_isStarting || _isRunning || _isDestroyed || _isAppQuitting) return;
            // OnButtonPressed 밖(OnRestart·게이트 대기 중 등록 시작)에서도 같은 장치를 두 번 열지 않게 막는 마지막 관문.
            if (Microphone.IsRecording(microphoneRecord.SelectedMicDevice))
                throw new InvalidOperationException(MicBusyMessage);
            _isStarting = true;

            try
            {
                // 1) 파이프라인 구성 (VAD ONNX 로드는 백그라운드) — 전사는 서버 /asr가 담당
                _vadModel = await Task.Run(() => new SileroVadModelAdapter(RuntimeState.VadModelPath));
                // await 중 컴포넌트가 파괴됐으면 ORT 세션을 고아로 남기지 않고 바로 해제한다
                // (UtteranceSampler.Begin과 같은 패턴, 누수 #7, 2026-09-17).
                if (_isDestroyed) { _vadModel?.Dispose(); _vadModel = null; return; }

                var vad = new StreamingVad(_vadModel, new VadSettings
                {
                    SampleRate   = microphoneRecord.Frequency,
                    Threshold    = microphoneRecord.vadThresold,
                    MinSpeechMs  = microphoneRecord.minSpeechDurationMs,
                    MinSilenceMs = microphoneRecord.minSilenceDurationMs,
                });
                _pipeline = new VoicePipeline(vad, new VoicePipelineSettings
                {
                    SampleRate = microphoneRecord.Frequency,
                });

                _pipeline.UtteranceReady += OnUtteranceReady;
                // 창을 닫으며 마이크가 되살아나는 순간 TTS가 재생 중이면(설정창 열린 사이 시작된 선톡 등) 새 파이프라인은
                // Listening 상태로 태어난다 — 자기 목소리를 듣지 않게 억제 상태로 시작한다(해제는 턴 종료의 ResponseTextEnd(true))
                var server = OpenMascotAI.GUI.GameManager.Instance != null ? OpenMascotAI.GUI.GameManager.Instance.ServerClient : null;
                if (server != null && server.HasActiveAnswer) _pipeline.Suppress();

                _worker = new VoicePipelineWorker(_pipeline);
                microphoneRecord.OnAudioChunk += OnAudioChunk;

                // 2) 마이크 시작
                await microphoneRecord.StartRecordAsync();

                _isRunning = true;
                DebugLog.Verbose("🎤 스트림 시작 완료");

                SetMicButtonUI(recording: true);
            }
            catch
            {
                // 부분 초기화 정리 후 재던짐 (OnButtonPressed에서 에러 코드 처리)
                if (microphoneRecord != null)
                    microphoneRecord.OnAudioChunk -= OnAudioChunk;
                DisposePipeline();
                throw;
            }
            finally
            {
                _isStarting = false;
            }
        }

        /// <summary>마이크를 끊고 파이프라인을 버린다(동기, Task는 호출 형태 통일용). 게이트를 잡은 채로만 부른다. 종료 중이면 아무것도 안 한다.</summary>
        private Task SafeStopAsync()
        {
            if (_isAppQuitting) return Task.CompletedTask;
            if (_isStopping || !_isRunning) return Task.CompletedTask;
            _isStopping = true;

            try
            {
                _isRunning = false;

                if (microphoneRecord != null)
                {
                    microphoneRecord.OnAudioChunk -= OnAudioChunk;
                    try
                    {
                        if (microphoneRecord.isRecording)
                            microphoneRecord.StopRecord();
                    }
                    catch (Exception e) { DebugLog.Verbose(e.ToString()); }
                }

                DisposePipeline();

                DebugLog.Verbose("🛑 스트림 중지 완료");

                SetMicButtonUI(recording: false);
            }
            finally
            {
                _isStopping = false;
            }

            return Task.CompletedTask;
        }

        /// <summary>OnDestroy 경로 — 게이트를 잡고 SafeStopAsync를 부른다(진행 중인 시작/중지가 끝난 뒤 정리).</summary>
        private async Task CleanupAsync()
        {
            bool acquired = false;
            try
            {
                await _gate.WaitAsync();
                acquired = true;
                await SafeStopAsync();
            }
            catch (Exception e)
            {
                DebugLog.Verbose(e.ToString());
            }
            finally
            {
                if (acquired) _gate.Release();
            }
        }

        /// <summary>파이프라인 구독 해제 → 워커 Dispose(스레드 합류) → VAD ONNX 세션 해제. 부분 초기화 상태(null 섞임)에서도 안전.</summary>
        private void DisposePipeline()
        {
            if (_pipeline != null)
            {
                _pipeline.UtteranceReady -= OnUtteranceReady;
                _pipeline = null;
            }

            _worker?.Dispose();
            _worker = null;
            _vadModel?.Dispose();
            _vadModel = null;
        }

        #endregion

        #region UI

        /// <summary>마이크 버튼의 기본/하이라이트/눌림 스프라이트를 켜짐(1)·꺼짐(0) 세트로 바꾼다. 색 상태등은 StatusLights 담당.</summary>
        private void SetMicButtonUI(bool recording)
        {
            if (_isDestroyed || microphoneRecord == null || microphoneRecord.vadButton == null) return;

            try
            {
                int idx = recording ? 1 : 0;
                microphoneRecord.vadButton.image.sprite = microphoneRecord.VadImages[idx];

                SpriteState spriteState = microphoneRecord.vadButton.spriteState;
                spriteState.highlightedSprite = microphoneRecord.VadFocusImages[idx];
                spriteState.pressedSprite = microphoneRecord.VadClickImages[idx];
                microphoneRecord.vadButton.spriteState = spriteState;

                // 상태등(vadIndicatorImage)은 StatusLights가 색으로 처리한다.
            }
            catch (Exception e)
            {
                DebugLog.Verbose($"마이크 버튼 UI 갱신 실패: {e.Message}");
            }
        }

        #endregion

    }
}
