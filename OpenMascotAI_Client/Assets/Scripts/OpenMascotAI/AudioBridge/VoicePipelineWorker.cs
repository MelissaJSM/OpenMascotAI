using System;
using System.Collections.Concurrent;
using System.Threading;
using OpenMascotAI.Audio;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.AudioBridge
{
    /// <summary>
    /// 메인 스레드의 오디오 청크를 전용 워커 스레드에서 VoicePipeline에 순서대로 공급한다.
    /// VAD ONNX 추론이 메인 스레드를 막지 않게 한다.
    /// </summary>
    public sealed class VoicePipelineWorker : IDisposable
    {
        private readonly VoicePipeline _pipeline;
        private readonly BlockingCollection<float[]> _queue =
            new BlockingCollection<float[]>(boundedCapacity: 256);
        private readonly Thread _thread;
        private volatile bool _disposed;

        public VoicePipelineWorker(VoicePipeline pipeline)
        {
            _pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
            _thread = new Thread(Loop) { IsBackground = true, Name = "VoicePipelineWorker" };
            _thread.Start();
        }

        /// <summary>메인 스레드에서 호출. 큐가 가득 차면 청크를 버린다 (추론 병목 백프레셔).</summary>
        public void Enqueue(float[] samples)
        {
            if (_disposed || samples == null || samples.Length == 0) return;
            _queue.TryAdd(samples);
        }

        private void Loop()
        {
            try
            {
                foreach (var samples in _queue.GetConsumingEnumerable())
                {
                    try
                    {
                        _pipeline.Feed(samples, samples.Length);
                    }
                    catch (Exception e)
                    {
                        // 청크 하나의 실패로 파이프라인 전체를 멈추지 않는다
                        DebugLog.Verbose(e.ToString());
                    }
                }
            }
            catch (ObjectDisposedException)
            {
                // Dispose 경합 — 종료 중이므로 무시
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _queue.CompleteAdding();
            _thread.Join(2000);   // 백그라운드 스레드라 미종료 시에도 프로세스 종료에 지장 없음
            _queue.Dispose();
        }
    }
}
