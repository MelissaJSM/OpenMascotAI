using System;
using ProjectLucia.Audio;
using ProjectLucia.ThirdParty.VAD;

namespace ProjectLucia.AudioBridge
{
    /// <summary>SileroVadOnnxModel을 스트리밍 IVadModel로 감싸는 어댑터.</summary>
    public sealed class SileroVadModelAdapter : IVadModel, IDisposable
    {
        private readonly SileroVadOnnxModel _model;
        private readonly float[][] _batch = new float[1][];

        public SileroVadModelAdapter(string modelPath)
        {
            _model = new SileroVadOnnxModel(modelPath);
        }

        public int WindowSize => 512;   // 16kHz 고정

        public float Predict(float[] window)
        {
            _batch[0] = window;
            return _model.Call(_batch, 16000)[0];
        }

        public void Reset() => _model.ResetStates();

        public void Dispose() => _model.Dispose();
    }
}
