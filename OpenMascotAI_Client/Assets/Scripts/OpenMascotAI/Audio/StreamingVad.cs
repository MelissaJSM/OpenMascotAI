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
        private readonly float[] _window;
        private int _windowFill;

        private readonly int _minSpeechWindows;
        private readonly int _minSilenceWindows;
        private int _speechRun;   // 비발화 상태에서 연속 음성 윈도우 수
        private int _silenceRun;  // 발화 상태에서 연속 침묵 윈도우 수

        public bool IsSpeaking { get; private set; }

        public event Action SpeechStarted;
        public event Action SpeechEnded;

        public StreamingVad(IVadModel model, VadSettings settings)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _window = new float[model.WindowSize];

            float windowMs = 1000f * model.WindowSize / settings.SampleRate;
            _minSpeechWindows = Math.Max(1, (int)Math.Ceiling(settings.MinSpeechMs / windowMs));
            _minSilenceWindows = Math.Max(1, (int)Math.Ceiling(settings.MinSilenceMs / windowMs));
        }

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
