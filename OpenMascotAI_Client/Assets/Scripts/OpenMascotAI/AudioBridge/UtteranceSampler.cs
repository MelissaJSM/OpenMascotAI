using System;
using System.Linq;
using System.Threading.Tasks;
using OpenMascotAI.Audio;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.AudioBridge
{
    /// <summary>
    /// 화자 등록·보정용 일회성 녹음기 — 발화 하나가 VAD로 끝나면 float[](16kHz)를 주고 스스로 멈춘다.
    /// 메인 마이크(StreamingSampleMic)와 같은 부품(MicrophoneRecord·Silero VAD·VoicePipeline)을 그대로 조합해
    /// 실사용과 동일한 마이크·절단·샘플레이트로 샘플이 만들어지게 한다(이전 화자 검증 실패 원인 차단).
    /// 설정창이 열린 동안은 WindowVoiceGate가 메인 마이크를 끄므로 장치 충돌이 없다 — 켜져 있으면 시작을 거부한다.
    /// 자기 GameObject에 MicrophoneRecord를 하나 더 붙인다 — 부트스트랩이 전용 자식 GO에 붙여 다른 탐색과 섞이지 않게 한다.
    /// </summary>
    public sealed class UtteranceSampler : MonoBehaviour
    {
        public const float MaxSeconds = 12f;

        MicrophoneRecord _mic;
        VoicePipeline _pipeline;
        VoicePipelineWorker _worker;
        SileroVadModelAdapter _vad;
        readonly MainThreadDispatcher _dispatcher = new MainThreadDispatcher();
        Action<float[]> _onUtterance;

        // 시작 세대 카운터 — Begin이 await로 멈춘 사이에 Cancel/OnDestroy가 끼어들면 토큰이 바뀐다.
        // 바뀐 뒤의 나머지 초기화는 이미 폐기된 상태 위에서 도는 것이므로 즉시 접고 나간다.
        int _beginToken;
        bool _starting;      // Begin 재진입 금지(await 중에는 IsRecording이 아직 false라 이 플래그가 필요하다)
        bool _destroyed;

        public bool IsRecording { get; private set; }

        void Awake() => _mic = gameObject.AddComponent<MicrophoneRecord>();
        void Update() => _dispatcher.Update();

        void OnDestroy()
        {
            _destroyed = true;
            _beginToken++;
            Teardown();
        }

        /// <param name="micDevice">settings.voice.micDevice ("default"/빈 값/기본 라벨이면 시스템 기본 장치)</param>
        public async void Begin(string micDevice, Action<float[]> onUtterance, Action<string> onError)
        {
            if (IsRecording || _starting || _destroyed) return;
            _starting = true;
            int token = ++_beginToken;
            _onUtterance = onUtterance;
            try
            {
                if (!RuntimeState.IsExistedVad) throw new InvalidOperationException("VAD 모델이 없습니다");
                string device = ResolveDevice(micDevice);
                if (Microphone.IsRecording(device)) throw new InvalidOperationException("마이크가 아직 사용 중입니다 — 잠시 후 다시 시도");
                _mic.SelectedMicDevice = device;

                // ONNX 로드는 백그라운드 — 그 사이 취소되면 여기서 만든 어댑터만 내가 정리하고 빠진다(필드 오염 금지).
                var adapter = await Task.Run(() => new SileroVadModelAdapter(RuntimeState.VadModelPath));
                if (token != _beginToken)
                {
                    adapter.Dispose();
                    return;
                }
                _vad = adapter;

                var vad = new StreamingVad(_vad, new VadSettings
                {
                    SampleRate = _mic.Frequency, Threshold = _mic.vadThresold,
                    MinSpeechMs = _mic.minSpeechDurationMs, MinSilenceMs = _mic.minSilenceDurationMs,
                });
                _pipeline = new VoicePipeline(vad, new VoicePipelineSettings
                {
                    SampleRate = _mic.Frequency, MaxUtteranceSeconds = MaxSeconds,
                });
                _pipeline.UtteranceReady += OnUtteranceReady;
                _worker = new VoicePipelineWorker(_pipeline);
                _mic.OnAudioChunk += OnChunk;
                await _mic.StartRecordAsync();
                if (token != _beginToken)
                {
                    Teardown();   // 마이크까지 열린 뒤 취소된 경우 — 열린 것을 전부 되돌린다
                    return;
                }
                IsRecording = true;
            }
            catch (Exception e)
            {
                DebugLog.Verbose("[Sampler] 시작 실패: " + e);
                Teardown();
                onError?.Invoke(e.Message);
            }
            finally
            {
                _starting = false;
            }
        }

        public void Cancel()
        {
            _beginToken++;   // 진행 중인 Begin을 폐기 처리한다
            Teardown();
        }

        string ResolveDevice(string micDevice)
        {
            if (string.IsNullOrEmpty(micDevice) || micDevice == "default" || micDevice == _mic.microphoneDefaultLabel) return null;
            return _mic.AvailableMicDevices.Contains(micDevice) ? micDevice : null;
        }

        void OnChunk(float[] chunk, int count) => _worker?.Enqueue(chunk, count);

        // 워커 스레드 → 메인 스레드. 콜백 전에 정리해 콜백 안에서 곧바로 Begin을 다시 불러도 안전하다.
        void OnUtteranceReady(float[] audio) => _dispatcher.Execute(() =>
        {
            var cb = _onUtterance;
            Teardown();
            cb?.Invoke(audio);
        });

        void Teardown()
        {
            IsRecording = false;
            _onUtterance = null;
            if (_mic != null)
            {
                _mic.OnAudioChunk -= OnChunk;
                try { if (_mic.isRecording) _mic.StopRecord(); } catch (Exception e) { DebugLog.Verbose(e.ToString()); }
            }
            if (_pipeline != null) { _pipeline.UtteranceReady -= OnUtteranceReady; _pipeline = null; }
            _worker?.Dispose(); _worker = null;
            _vad?.Dispose(); _vad = null;
        }
    }
}
