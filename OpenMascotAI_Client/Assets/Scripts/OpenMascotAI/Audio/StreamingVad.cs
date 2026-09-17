// ──────────────────────────────────────────────────────────────────────────────
// Audio/StreamingVad.cs
// 샘플 스트림을 모델 윈도우로 잘라 IVadModel을 부르고, 히스테리시스·최소 지속 시간으로 발화 시작/종료 이벤트를 내는 게이트.
// VoicePipeline이 소유하고 워커 스레드에서 Process를 부른다. 설정은 VadSettings, 모델은 SileroVadModelAdapter.
// EN: Streaming VAD gate — windows the sample stream, calls IVadModel, and emits SpeechStarted/SpeechEnded with
//     hysteresis and min-duration debouncing. Owned by VoicePipeline; single-threaded.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Audio
{
    /// <summary>
    /// 스트리밍 VAD 게이트. 샘플을 순서대로 공급받아 윈도우 단위로 모델을 호출하고,
    /// 히스테리시스 + 최소지속시간 기준으로 발화 시작/종료 이벤트를 낸다.
    /// 스레드 안전하지 않음 — 단일 스레드에서 호출할 것.
    /// </summary>
    public sealed class StreamingVad
    {
        private readonly IVadModel _model;
        private readonly VadSettings _settings;
        private readonly float[] _window;     // 모델 입력 윈도우(WindowSize) — 찰 때마다 Predict
        private int _windowFill;              // 윈도우에 채운 샘플 수

        private readonly int _minSpeechWindows;   // MinSpeechMs를 윈도우 수로 환산(올림, 최소 1)
        private readonly int _minSilenceWindows;  // MinSilenceMs를 윈도우 수로 환산(올림, 최소 1)
        private int _speechRun;   // 비발화 상태에서 연속 음성 윈도우 수
        private int _silenceRun;  // 발화 상태에서 연속 침묵 윈도우 수

        /// <summary>지금 발화 구간 안인가(SpeechStarted 뒤 ~ SpeechEnded 전).</summary>
        public bool IsSpeaking { get; private set; }

        /// <summary>발화 시작 — Process 안에서 인라인으로 발생(같은 스레드).</summary>
        public event Action SpeechStarted;
        /// <summary>발화 종료 — Process 안에서 인라인으로 발생(같은 스레드). Reset은 이 이벤트를 내지 않는다.</summary>
        public event Action SpeechEnded;

        /// <summary>윈도우 버퍼를 만들고 ms 단위 설정을 윈도우 수로 환산한다.</summary>
        public StreamingVad(IVadModel model, VadSettings settings)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _window = new float[model.WindowSize];

            float windowMs = 1000f * model.WindowSize / settings.SampleRate;
            _minSpeechWindows = Math.Max(1, (int)Math.Ceiling(settings.MinSpeechMs / windowMs));
            _minSilenceWindows = Math.Max(1, (int)Math.Ceiling(settings.MinSilenceMs / windowMs));
        }

        /// <summary>samples 앞 count개를 윈도우에 채우고, 윈도우가 찰 때마다 모델을 불러 상태를 한 단계 진행한다.</summary>
        public void Process(float[] samples, int count)
        {
            for (int i = 0; i < count; i++)
            {
                _window[_windowFill++] = samples[i];
                if (_windowFill < _window.Length) continue;
                _windowFill = 0;
                Step(_model.Predict(_window));
            }
        }

        /// <summary>윈도우 1개의 확률로 상태기계를 한 칸 진행한다 — 진입은 Threshold 이상이 _minSpeechWindows 연속,
        /// 이탈은 (Threshold − ThresholdGap) 미만이 _minSilenceWindows 연속일 때. 연속이 끊기면 카운터를 0으로.</summary>
        private void Step(float probability)
        {
            if (!IsSpeaking)
            {
                if (probability >= _settings.Threshold)
                {
                    _speechRun++;
                    if (_speechRun >= _minSpeechWindows)
                    {
                        IsSpeaking = true;
                        _speechRun = 0;
                        _silenceRun = 0;
                        SpeechStarted?.Invoke();
                    }
                }
                else
                {
                    _speechRun = 0;
                }
            }
            else
            {
                float exitThreshold = _settings.Threshold - _settings.ThresholdGap;
                if (probability < exitThreshold)
                {
                    _silenceRun++;
                    if (_silenceRun >= _minSilenceWindows)
                    {
                        IsSpeaking = false;
                        _speechRun = 0;
                        _silenceRun = 0;
                        SpeechEnded?.Invoke();
                    }
                }
                else
                {
                    _silenceRun = 0; // 히스테리시스: 이탈 임계값 이상이면 발화 유지
                }
            }
        }

        /// <summary>상태 초기화. SpeechEnded 이벤트는 발생시키지 않는다.</summary>
        public void Reset()
        {
            _model.Reset();
            _windowFill = 0;
            _speechRun = 0;
            _silenceRun = 0;
            IsSpeaking = false;
        }
    }
}
