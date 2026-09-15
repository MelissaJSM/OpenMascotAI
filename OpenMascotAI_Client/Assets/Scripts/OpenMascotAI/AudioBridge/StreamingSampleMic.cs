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
    /// <summary>
    /// 음성 입력 오케스트레이터. 마이크 → VoicePipeline(VAD) → 발화 단위 서버 ASR 전사
    /// → 웨이크워드/필터 → InputHandler 전달까지의 생명주기와 UI를 관리한다.
    /// </summary>
    public class StreamingSampleMic : MonoBehaviour
    {
        #region Inspector Fields

        [Header("References (참조)")]
        [Tooltip("마이크 캡처")]
        public MicrophoneRecord microphoneRecord;

        // 구 전사 텍스트 표시용 text(TMP_InputField) 슬롯은 소비처 0건이라 삭제됨.

        #endregion

        #region Private Fields

        // 장치 이중 점유 거부 사유 — SafeStartAsync가 이 문구로 던지고, 두 catch가 이 문구로 2006을 가려낸다.
        private const string MicBusyMessage = "마이크 장치 사용 중";   // loc-ignore 예외 식별 문구(화면엔 2006 안내가 뜬다)

        private VoicePipeline _pipeline;
        private VoicePipelineWorker _worker;
        private SileroVadModelAdapter _vadModel;
        private readonly MainThreadDispatcher _dispatcher = new MainThreadDispatcher();
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        private volatile bool _isRunning;
        private bool _isStarting;
        private bool _isStopping;
        private bool _isDestroyed;
        private bool _isAppQuitting;

        private ActionManager _actionManager;
        private ServerClient _serverClient;
        private InputHandler _inputHandler;

        public bool IsRunning
        {
            get => _isRunning;
            set => _isRunning = value;
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _actionManager = GameManager.Instance.ActionManager;
            _serverClient  = GameManager.Instance.ServerClient;
            _inputHandler  = GameManager.Instance.InputHandler;
        }

        private void Update()
        {
            _dispatcher.Update();
        }

        private void OnApplicationQuit()
        {
            _isAppQuitting = true;

            if (microphoneRecord != null)
            {
                try { microphoneRecord.StopRecord(); }
                catch { /* ignored */ }
            }

            DisposePipeline();
        }

        private void OnDestroy()
        {
            _isDestroyed = true;
            if (_isAppQuitting) return;
            _ = CleanupAsync();
        }

        #endregion

        #region Public Methods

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

        /// <summary>응답 대기/TTS 재생 동안 마이크 입력을 완전히 무시한다.</summary>
        public void SuppressListening() => _pipeline?.Suppress();

        /// <summary>응답이 끝나 다시 듣기 시작한다.</summary>
        public void ResumeListening() => _pipeline?.Resume();

        #endregion

        #region Start / Stop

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

                _pipeline.SpeechActivityChanged += OnSpeechActivityChanged;
                _pipeline.UtteranceReady        += OnUtteranceReady;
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

        private void DisposePipeline()
        {
            if (_pipeline != null)
            {
                _pipeline.SpeechActivityChanged -= OnSpeechActivityChanged;
                _pipeline.UtteranceReady        -= OnUtteranceReady;
                _pipeline = null;
            }

            _worker?.Dispose();
            _worker = null;
            _vadModel?.Dispose();
            _vadModel = null;
        }

        #endregion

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

        #region UI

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
