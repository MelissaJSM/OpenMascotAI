namespace OpenMascotAI.Audio
{
    public sealed class VadSettings
    {
        public int SampleRate = 16000;

        /// <summary>발화 진입 임계값.</summary>
        public float Threshold = 0.5f;

        /// <summary>이탈 임계값 = Threshold - ThresholdGap (히스테리시스).</summary>
        public float ThresholdGap = 0.15f;

        public int MinSpeechMs = 250;
        public int MinSilenceMs = 500;
    }
}
