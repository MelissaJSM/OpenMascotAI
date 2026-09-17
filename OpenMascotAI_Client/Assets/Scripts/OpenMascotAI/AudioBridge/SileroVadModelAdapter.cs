// ──────────────────────────────────────────────────────────────────────────────
// AudioBridge/SileroVadModelAdapter.cs
// 서드파티 SileroVadOnnxModel(ONNX Runtime)을 순수 Audio 어셈블리의 IVadModel 계약에 맞추는 어댑터.
// StreamingSampleMic.SafeStartAsync·UtteranceSampler.Begin이 Task.Run으로 만들어 StreamingVad에 넘긴다.
// EN: Adapts the third-party Silero ONNX VAD to the pure IVadModel interface used by StreamingVad.
//     Constructed on a background thread by StreamingSampleMic / UtteranceSampler (ONNX session load is slow).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Audio;
using OpenMascotAI.ThirdParty.VAD;

namespace OpenMascotAI.AudioBridge
{
    /// <summary>SileroVadOnnxModel을 스트리밍 IVadModel로 감싸는 어댑터.</summary>
    public sealed class SileroVadModelAdapter : IVadModel, IDisposable
    {
        private readonly SileroVadOnnxModel _model;
        private readonly float[][] _batch = new float[1][];   // 배치 크기 1 고정 — 호출마다 배열을 새로 만들지 않으려고 재사용

        /// <summary>ONNX 세션을 연다(느림 — 호출자가 백그라운드 스레드에서 만든다). 파일이 없거나 깨졌으면 예외.</summary>
        public SileroVadModelAdapter(string modelPath)
        {
            _model = new SileroVadOnnxModel(modelPath);
        }

        /// <summary>Silero 16kHz 모델의 입력 윈도우(512샘플 = 32ms).</summary>
        public int WindowSize => 512;   // 16kHz 고정

        /// <summary>윈도우 하나의 음성 확률(0~1). StreamingVad가 워커 스레드에서 부른다 — 스레드 안전하지 않다.</summary>
        public float Predict(float[] window)
        {
            _batch[0] = window;
            return _model.Call(_batch, 16000)[0];
        }

        /// <summary>RNN 상태를 지운다 — 어댑터를 재사용해 새 녹음을 시작할 때(UtteranceSampler 캐시 경로).</summary>
        public void Reset() => _model.ResetStates();

        /// <summary>ONNX 세션 해제. 소유자(StreamingSampleMic.DisposePipeline / UtteranceSampler.OnDestroy)만 부른다.</summary>
        public void Dispose() => _model.Dispose();
    }
}
