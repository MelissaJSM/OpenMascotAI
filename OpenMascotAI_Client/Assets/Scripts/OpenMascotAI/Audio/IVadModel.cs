// ──────────────────────────────────────────────────────────────────────────────
// Audio/IVadModel.cs
// 순수 Audio 어셈블리가 VAD 모델에 기대는 최소 계약(윈도우 크기·확률·상태 초기화). StreamingVad가 이 인터페이스로만 모델을 부른다.
// 실구현은 AudioBridge/SileroVadModelAdapter(ONNX), EditMode 테스트는 가짜 모델로 대체한다.
// EN: Minimal VAD model contract consumed by StreamingVad; implemented by SileroVadModelAdapter, faked in tests.
// ──────────────────────────────────────────────────────────────────────────────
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
