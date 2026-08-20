using System.Collections.Generic;
using ProjectLucia.Audio;

namespace ProjectLucia.Audio.Tests
{
    /// <summary>큐에 넣어둔 확률을 순서대로 반환하는 가짜 VAD 모델. 큐가 비면 0을 반환.</summary>
    public class FakeVadModel : IVadModel
    {
        public readonly Queue<float> Probs = new Queue<float>();
        public int ResetCount;

        public int WindowSize => 512;

        public float Predict(float[] window) => Probs.Count > 0 ? Probs.Dequeue() : 0f;

        public void Reset() => ResetCount++;

        public void EnqueueProbs(float prob, int count)
        {
            for (int i = 0; i < count; i++) Probs.Enqueue(prob);
        }
    }
}
