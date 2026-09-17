// ──────────────────────────────────────────────────────────────────────────────
// Audio/VadSettings.cs
// StreamingVad의 판정 파라미터 묶음. MicrophoneRecord의 인스펙터 값(vadThresold·minSpeech/SilenceDurationMs)에서 채워진다.
// EN: Tunables for StreamingVad (thresholds, hysteresis gap, min speech/silence durations), filled from MicrophoneRecord.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Audio
{
    /// <summary>StreamingVad 설정. 값은 생성 시 한 번 읽히므로 이후 바꿔도 반영되지 않는다.</summary>
    public sealed class VadSettings
    {
        /// <summary>샘플레이트(Hz) — 윈도우 길이(ms) 환산에 쓴다. Silero는 16000.</summary>
        public int SampleRate = 16000;

        /// <summary>발화 진입 임계값.</summary>
        public float Threshold = 0.5f;

        /// <summary>이탈 임계값 = Threshold - ThresholdGap (히스테리시스).</summary>
        public float ThresholdGap = 0.15f;

        /// <summary>발화 시작으로 인정하는 최소 연속 음성(ms) — 짧은 잡음 무시.</summary>
        public int MinSpeechMs = 250;
        /// <summary>발화 종료로 보는 최소 연속 침묵(ms) — 문장 사이 숨 고르기에 끊기지 않게.</summary>
        public int MinSilenceMs = 500;
    }
}
