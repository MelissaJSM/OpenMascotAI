using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    public class VoicePipelineTests
    {
        // 512샘플 = 32ms 윈도우. 발화 시작 = 음성 8윈도우, 종료 = 침묵 16윈도우.
        private FakeVadModel _model;
        private VoicePipeline _pipeline;
        private readonly List<float[]> _ready = new List<float[]>();
        private readonly List<bool> _activity = new List<bool>();

        [SetUp]
        public void SetUp()
        {
            _model = new FakeVadModel();
            _ready.Clear(); _activity.Clear();
            // 쿨다운 테스트의 13윈도우 산식이 이 값에서 파생되므로 명시한다 (6400샘플 = 512×12.5)
            Build(new VoicePipelineSettings { ResumeCooldownSeconds = 0.4f });
        }

        private void Build(VoicePipelineSettings settings)
        {
            var vad = new StreamingVad(_model, new VadSettings());
            _pipeline = new VoicePipeline(vad, settings);
            _pipeline.UtteranceReady += a => _ready.Add(a);
            _pipeline.SpeechActivityChanged += b => _activity.Add(b);
        }

        /// <summary>일정한 값으로 채운 512샘플 윈도우 count개를 확률 prob로 공급.</summary>
        private void FeedWindows(float prob, int count, float sampleValue = 0f)
        {
            var samples = new float[512];
            for (int i = 0; i < samples.Length; i++) samples[i] = sampleValue;
            for (int w = 0; w < count; w++)
            {
                _model.Probs.Enqueue(prob);
                _pipeline.Feed(samples, samples.Length);
            }
        }

        [Test]
        public void FullUtterance_EmitsUtteranceReady()
        {
            FeedWindows(0.1f, 5);            // 침묵
            FeedWindows(0.9f, 20);           // 음성 (8윈도우째에 발화 시작)
            FeedWindows(0.1f, 16);           // 침묵 → 발화 종료
            Assert.That(_ready.Count, Is.EqualTo(1));
            // 발화 시작 감지 지연(8윈도우) + 프리롤 포함이므로 음성 20윈도우보다 길어야 한다
            Assert.That(_ready[0].Length, Is.GreaterThanOrEqualTo(20 * 512));
        }

        [Test]
        public void Utterance_IncludesPreRollAudio()
        {
            // 프리롤 구간은 0.7f, 발화 구간은 0.5f 값으로 채워 구분한다
            FeedWindows(0.1f, 10, sampleValue: 0.7f);   // 발화 직전 오디오
            FeedWindows(0.9f, 20, sampleValue: 0.5f);
            FeedWindows(0.1f, 16, sampleValue: 0f);
            Assert.That(_ready.Count, Is.EqualTo(1));
            Assert.That(_ready[0][0], Is.EqualTo(0.7f), "발화 앞에 프리롤 오디오가 포함되어야 한다");
        }

        [Test]
        public void SpeechActivity_TrueThenFalse()
        {
            FeedWindows(0.9f, 8);
            FeedWindows(0.1f, 16);
            Assert.That(_activity, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void Suppressed_DropsAllAudio()
        {
            _pipeline.Suppress();
            FeedWindows(0.9f, 40);
            FeedWindows(0.1f, 16);
            Assert.That(_ready, Is.Empty);
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Suppressed));
        }

        [Test]
        public void SuppressDuringCapture_DiscardsUtteranceAndSignalsInactive()
        {
            FeedWindows(0.9f, 10);           // 발화 중
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Capturing));
            _pipeline.Suppress();
            FeedWindows(0.9f, 5);            // 억제 중 Feed → 정리 수행
            Assert.That(_ready, Is.Empty);
            Assert.That(_activity[_activity.Count - 1], Is.False);
        }

        [Test]
        public void Resume_AllowsNewUtterance()
        {
            _pipeline.Suppress();
            FeedWindows(0.9f, 5);            // 억제 중 (정리 수행)
            _model.Probs.Clear();            // 억제 중엔 모델이 호출되지 않으므로 미소비 큐 정리
            _pipeline.Resume();
            FeedWindows(0.9f, 13);           // 쿨다운 0.4초(6400샘플 = 512×12.5 → 13윈도우) 소진
            _model.Probs.Clear();            // 쿨다운 중에도 모델이 호출되지 않으므로 큐 정리
            FeedWindows(0.9f, 20);
            FeedWindows(0.1f, 16);
            Assert.That(_ready.Count, Is.EqualTo(1));
        }

        [Test]
        public void ResumeCooldown_DropsAudioWithoutReachingVad()
        {
            _pipeline.Suppress();
            FeedWindows(0.9f, 1);            // 억제 중 정리 수행
            _model.Probs.Clear();
            _pipeline.Resume();

            // 쿨다운 6400샘플: 12윈도우(6144) 소비 후에도 256샘플 남음 → 13윈도우째까지 폐기
            FeedWindows(0.9f, 13);
            Assert.That(_model.Probs.Count, Is.EqualTo(13), "쿨다운 중 오디오는 VAD에 전달되지 않는다");
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Listening));

            // 쿨다운 소진 후부터는 정상 전달
            _model.Probs.Clear();
            FeedWindows(0.9f, 8);
            Assert.That(_model.Probs.Count, Is.EqualTo(0), "쿨다운 소진 후엔 VAD가 소비한다");
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Capturing));
        }

        [Test]
        public void ResumeCooldown_AudioNotLeakedIntoPreRoll()
        {
            _pipeline.Suppress();
            FeedWindows(0.9f, 1);
            _model.Probs.Clear();
            _pipeline.Resume();

            FeedWindows(0.9f, 13, sampleValue: 0.7f);   // 쿨다운 구간 (TTS 꼬리 가정)
            _model.Probs.Clear();
            FeedWindows(0.9f, 20, sampleValue: 0.5f);   // 정상 발화
            FeedWindows(0.1f, 16, sampleValue: 0f);
            Assert.That(_ready.Count, Is.EqualTo(1));
            Assert.That(_ready[0][0], Is.EqualTo(0.5f), "프리롤에 쿨다운 구간 오디오가 남으면 안 된다");
        }

        [Test]
        public void Reset_ClearsPendingCooldown()
        {
            _pipeline.Resume();              // 쿨다운 예약
            _pipeline.Reset();               // 리셋으로 예약 해제
            FeedWindows(0.9f, 8);            // 쿨다운 없이 곧장 발화 시작
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Capturing));
        }

        [Test]
        public void MaxUtterance_ForcesEmissionAndKeepsRunning()
        {
            Build(new VoicePipelineSettings { MaxUtteranceSeconds = 1f });   // 상한 1초
            FeedWindows(0.9f, 60);           // 60윈도우 ≈ 1.9초 연속 음성
            // 상한 도달 시 잘라서 방출하고 계속 듣는다 (연속 발화면 재차 방출될 수 있음)
            Assert.That(_ready.Count, Is.GreaterThanOrEqualTo(1), "상한 도달 시 즉시 방출");
            Assert.That(_ready[0].Length, Is.LessThanOrEqualTo(16000 + 512), "방출 길이는 상한 근처로 잘림");
            Assert.That(_model.ResetCount, Is.GreaterThanOrEqualTo(1), "VAD 상태도 리셋");
        }

        [Test]
        public void State_TransitionsCorrectly()
        {
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Listening));
            FeedWindows(0.9f, 8);
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Capturing));
            FeedWindows(0.1f, 16);
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Listening));
        }
    }
}
