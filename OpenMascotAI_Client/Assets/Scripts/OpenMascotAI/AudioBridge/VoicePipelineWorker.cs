// ──────────────────────────────────────────────────────────────────────────────
// AudioBridge/VoicePipelineWorker.cs
// 마이크 청크(메인 스레드, MicrophoneRecord.OnAudioChunk)를 전용 스레드로 넘겨 VoicePipeline.Feed를 돌리는 워커.
// VAD ONNX 추론이 프레임을 막지 않게 한다. StreamingSampleMic·UtteranceSampler가 파이프라인마다 하나씩 만들고 Dispose한다.
// EN: Background worker that feeds microphone chunks into VoicePipeline off the main thread, with a small
//     buffer pool so the caller's reused chunk buffer is never retained. One per pipeline; owner disposes it.
// ──────────────────────────────────────────────────────────────────────────────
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
        // (버퍼, 유효 샘플 수) — 버퍼는 풀에서 빌려 Enqueue에서 복사해 넣고, Feed 뒤 풀로 돌려준다.
        private readonly BlockingCollection<(float[] buf, int count)> _queue =
            new BlockingCollection<(float[] buf, int count)>(boundedCapacity: 256);
        // 재사용 버퍼 풀 — 마이크 쪽이 버퍼 1개를 재사용하므로(MicrophoneRecord.OnAudioChunk 계약) 여기서 복사해 보관한다.
        // 크기는 인플라이트 수(큐 용량+2)를 넘지 않는다.
        private readonly ConcurrentBag<float[]> _pool = new ConcurrentBag<float[]>();
        private const int MinPooledLength = 512;   // 새 풀 버퍼의 최소 길이(샘플) — 10ms 블록(160)보다 넉넉히 잡아 재할당을 줄인다
        // 총 할당 버퍼 수 상한(= 큐 용량 + 여유) — 작은 버퍼 반환으로 풀이 자라는 경우의 안전망. Enqueue(메인 스레드)에서만 갱신.
        private const int MaxPooledBuffers = 256 + 8;
        private int _allocated;               // 지금까지 만든 풀 버퍼 수(MaxPooledBuffers 상한 판정용)
        private readonly Thread _thread;      // Loop를 도는 전용 백그라운드 스레드("VoicePipelineWorker")
        private volatile bool _disposed;      // Dispose 뒤 Enqueue를 무시하게 하는 플래그(메인/워커 양쪽에서 읽음)

        // Feed 예외 스로틀(워커 스레드에서만 접근): 같은 예외가 청크마다(~60/s) 반복되면
        // 500건 링버퍼를 몇 초 만에 뒤덮으므로, 메시지가 바뀔 때와 100건마다만 기록한다.
        private string _lastFeedError;
        private int _suppressedFeedErrors;

        /// <summary>워커 스레드를 바로 띄운다. pipeline의 Feed는 이 스레드에서만 불린다(VoicePipeline의 단일 워커 계약).</summary>
        public VoicePipelineWorker(VoicePipeline pipeline)
        {
            _pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
            _thread = new Thread(Loop) { IsBackground = true, Name = "VoicePipelineWorker" };
            _thread.Start();
        }

        /// <summary>메인 스레드에서 호출. samples의 앞 count개를 풀 버퍼에 복사해 큐에 넣는다(호출자 버퍼는 보관하지 않음).
        /// 큐가 가득 차면 청크를 버린다 (추론 병목 백프레셔).</summary>
        public void Enqueue(float[] samples, int count)
        {
            if (_disposed || samples == null || count <= 0) return;
            if (_pool.TryTake(out var buf) && buf.Length < count)
            {
                // 작은 버퍼는 버리지 않고 풀에 되돌린 뒤 새로 할당한다. 단, 되돌린 작은 버퍼를 다음 Enqueue가 다시 꺼내는 순환(ConcurrentBag은
                // 같은 스레드가 넣은 것을 먼저 꺼낸다)으로 풀이 끝없이 자라지 않게 총 할당 수에 상한을 두고, 상한 뒤엔 폐기한다.
                if (_allocated < MaxPooledBuffers) _pool.Add(buf);
                buf = null;
            }
            if (buf == null) { buf = new float[Math.Max(count, MinPooledLength)]; _allocated++; }
            Array.Copy(samples, buf, count);
            if (!_queue.TryAdd((buf, count))) _pool.Add(buf);   // 폐기 — 버퍼는 회수
        }

        /// <summary>워커 스레드 본체 — 큐를 순서대로 소비해 Feed하고, 버퍼는 성공·실패와 무관하게 풀로 돌려준다. CompleteAdding이면 끝난다.</summary>
        private void Loop()
        {
            try
            {
                foreach (var (buf, count) in _queue.GetConsumingEnumerable())
                {
                    try
                    {
                        _pipeline.Feed(buf, count);
                    }
                    catch (Exception e)
                    {
                        // 청크 하나의 실패로 파이프라인 전체를 멈추지 않는다
                        var msg = e.ToString();
                        if (msg != _lastFeedError)
                        {
                            if (_suppressedFeedErrors > 0) DebugLog.Verbose($"[VoicePipeline] 같은 예외 {_suppressedFeedErrors}건 생략");
                            _lastFeedError = msg;
                            _suppressedFeedErrors = 0;
                            DebugLog.Verbose(msg);
                        }
                        else if (++_suppressedFeedErrors % 100 == 0) DebugLog.Verbose($"[VoicePipeline] 같은 예외 반복 중 ({_suppressedFeedErrors}건)");
                    }
                    finally
                    {
                        _pool.Add(buf);
                    }
                }
            }
            catch (ObjectDisposedException)
            {
                // Dispose 경합 — 종료 중이므로 무시
            }
        }

        /// <summary>큐를 닫고 워커가 남은 청크를 비울 때까지 최대 2초 기다린다. 메인 스레드에서 부른다. 재호출은 no-op.</summary>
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
