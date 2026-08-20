namespace OpenMascotAI.Audio
{
    /// <summary>스트리밍 VAD 모델. 내부 상태를 유지하며 윈도우 단위로 음성 확률을 낸다.</summary>
    public interface IVadModel
    {
        /// <summary>모델이 요구하는 윈도우 크기(샘플 수). Silero 16kHz는 512.</summary>
        int WindowSize { get; }

        /// <summary>window.Length == WindowSize 가정. 0~1 음성 확률을 반환한다.</summary>
        float Predict(float[] window);

        /// <summary>내부 상태(RNN state 등)를 초기화한다.</summary>
        void Reset();
    }
}
