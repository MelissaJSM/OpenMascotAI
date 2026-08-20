using System;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Audio;
using OpenMascotAI.GUI;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using OpenMascotAI.Status;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;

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
                        asrOk = (s != null && s.enabled && s.ready));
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
                if (S.Current.misc.debug) Debug.LogError("마이크 스트림 토글 중 예외");
                if (S.Current.misc.debug) Debug.LogException(e);

                // onnx 실패만 VAD 모델 문제(2002)로 구분하고, 나머지는 일반 오류(2005)로 처리
                // (구 클라 전사 시절의 "null → 2001" 휴리스틱은 서버 ASR 전환으로 제거)
                var msg = e.ToString();
                if (msg.IndexOf("onnx", StringComparison.OrdinalIgnoreCase) >= 0)
                    _actionManager.ErrorCharacterAction(2002, false);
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
                if (S.Current.misc.debug) Debug.LogError("OnRestart 중 예외");
                if (S.Current.misc.debug) Debug.LogException(e);
                _actionManager.ErrorCharacterAction(2005, false);
                RuntimeState.IsExistedVad = false;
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

                _worker = new VoicePipelineWorker(_pipeline);
                microphoneRecord.OnAudioChunk += OnAudioChunk;

                // 2) 마이크 시작
                await microphoneRecord.StartRecordAsync();

                _isRunning = true;
                if (S.Current.misc.debug) Debug.Log("🎤 스트림 시작 완료");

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
                    catch (Exception e) { if (S.Current.misc.debug) Debug.LogException(e); }
                }

                DisposePipeline();

                if (S.Current.misc.debug) Debug.Log("🛑 스트림 중지 완료");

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
                if (S.Current.misc.debug) Debug.LogException(e);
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

        // 메인 스레드 (MicrophoneRecord.Update)
        private void OnAudioChunk(float[] chunk) => _worker?.Enqueue(chunk);

        // 워커 스레드 → 메인 스레드 디스패치
        private void OnSpeechActivityChanged(bool active)
        {
            _dispatcher.Execute(() =>
            {
                if (_isDestroyed || microphoneRecord == null) return;
                if (microphoneRecord.vadIndicatorImage != null && microphoneRecord.VadImages.Count >= 2)
                    microphoneRecord.vadIndicatorImage.sprite =
                        active ? microphoneRecord.VadImages[1] : microphoneRecord.VadImages[0];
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
                AsrResponse res = null;
                bool done = false;
                _serverClient.RequestAsr(wav, r => { res = r; done = true; });
                while (!done)
                {
                    if (_isDestroyed || _isAppQuitting) return;
                    await Task.Yield();
                }

                if (_isDestroyed || !_isRunning) return;
                if (res == null || res.code == "error" || res.code == "not_ready")
                {
                    if (S.Current.misc.debug) Debug.LogWarning($"[ASR] 인식 실패: {res?.code ?? "network"}");
                    return;   // 이 발화만 버리고 계속 청취 (Suppress 안 함)
                }
                if (res.code != "ok")
                {
                    if (S.Current.misc.debug) Debug.Log($"[ASR] 무시({res.code}): lang={res.language}");
                    return;   // silent / non_korean / disabled — 잡음 취급
                }

                if (S.Current.misc.debug) Debug.Log($"[ASR] 발화 전사: {res.text}");

                string clean = TranscriptFilter.Clean(res.text);
                if (clean == null)
                {
                    if (S.Current.misc.debug) Debug.LogWarning($"[ASR] 필터로 걸러짐: {res.text}");
                    return;
                }

                // 앞선 발화가 이미 응답을 시작했다면 이 발화는 버린다
                if (_pipeline == null || _pipeline.State == PipelineState.Suppressed) return;

                string textToSend = clean;

                // 호출 웨이크업 기능 (voice.callNow)
                if (S.Current.voice.callNow)
                {
                    string callName = string.IsNullOrEmpty(S.Current.voice.callName) ? "루시아" : S.Current.voice.callName;
                    if (!clean.Contains(callName))
                    {
                        if (S.Current.misc.debug) Debug.Log($"[WakeUp] 호출명 '{callName}' 미포함, 무시: {clean}");
                        return;
                    }
                    if (S.Current.misc.debug) Debug.Log($"[WakeUp] 호출명 '{callName}' 감지됨!");

                    textToSend = clean.Replace(callName, "").Trim();
                    if (textToSend.Length == 0) return;
                }

                // 응답 대기/재생 동안 완전 무시 — 전송 직전에 억제
                SuppressListening();
                _inputHandler?.ProcessInput(textToSend);
            }
            catch (Exception e)
            {
                if (S.Current.misc.debug) Debug.LogException(e);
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

                if (!recording && microphoneRecord.vadIndicatorImage != null &&
                    microphoneRecord.VadImages.Count >= 3)
                    microphoneRecord.vadIndicatorImage.sprite = microphoneRecord.VadImages[2];
            }
            catch (Exception e)
            {
                if (S.Current.misc.debug) Debug.LogWarning($"마이크 버튼 UI 갱신 실패: {e.Message}");
            }
        }

        #endregion
    }
}
