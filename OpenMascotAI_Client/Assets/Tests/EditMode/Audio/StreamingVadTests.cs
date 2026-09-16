using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    public class StreamingVadTests
    {
        // 16kHz / 512샘플 윈도우 = 32ms.
        // MinSpeechMs 250 → ceil(250/32) = 8윈도우, MinSilenceMs 500 → ceil(500/32) = 16윈도우.
        private FakeVadModel _model;
        private StreamingVad _vad;
        private int _started, _ended;

        [SetUp]
        public void SetUp()
        {
            _model = new FakeVadModel();
            _vad = new StreamingVad(_model, new VadSettings());
            _started = 0;
            _ended = 0;
            _vad.SpeechStarted += () => _started++;
            _vad.SpeechEnded += () => _ended++;
        }

        private void FeedWindows(int count)
        {
            var samples = new float[512];
            for (int i = 0; i < count; i++) _vad.Process(samples, samples.Length);
        }

        [Test]
        public void SpeechStarted_AfterMinSpeechDuration()
        {
            _model.EnqueueProbs(0.9f, 8);
            FeedWindows(7);
            Assert.That(_started, Is.EqualTo(0), "8윈도우 미만이면 시작 안 함");
            FeedWindows(1);
            Assert.That(_started, Is.EqualTo(1));
            Assert.That(_vad.IsSpeaking, Is.True);
        }

        [Test]
        public void ShortBlip_DoesNotTriggerSpeech()
        {
            _model.EnqueueProbs(0.9f, 7);
            _model.EnqueueProbs(0.1f, 1);   // 7윈도우 음성 후 침묵 → 카운터 리셋
            _model.EnqueueProbs(0.9f, 7);
            FeedWindows(15);
            Assert.That(_started, Is.EqualTo(0));
        }

        [Test]
        public void SpeechEnded_AfterMinSilenceDuration()
        {
            _model.EnqueueProbs(0.9f, 8);   // 발화 시작
            _model.EnqueueProbs(0.1f, 16);  // 침묵 16윈도우 → 종료
            FeedWindows(24);
            Assert.That(_started, Is.EqualTo(1));
            Assert.That(_ended, Is.EqualTo(1));
            Assert.That(_vad.IsSpeaking, Is.False);
        }

        [Test]
        public void Hysteresis_MidProbability_KeepsSpeaking()
        {
            _model.EnqueueProbs(0.9f, 8);   // 발화 시작
            _model.EnqueueProbs(0.4f, 30);  // 이탈 임계값(0.35) 이상 → 발화 유지
            FeedWindows(38);
            Assert.That(_started, Is.EqualTo(1));
            Assert.That(_ended, Is.EqualTo(0));
            Assert.That(_vad.IsSpeaking, Is.True);
        }

        [Test]
        public void SilenceRun_ResetByNewSpeech()
        {
            _model.EnqueueProbs(0.9f, 8);   // 발화 시작
            _model.EnqueueProbs(0.1f, 15);  // 침묵 15윈도우 (16 미만)
            _model.EnqueueProbs(0.9f, 1);   // 다시 음성 → 침묵 카운터 리셋
            _model.EnqueueProbs(0.1f, 15);  // 다시 침묵 15윈도우
            FeedWindows(39);
            Assert.That(_ended, Is.EqualTo(0), "연속 16윈도우 침묵이 아니면 종료 안 함");
        }

        [Test]
        public void Reset_ClearsStateAndResetsModel()
        {
            _model.EnqueueProbs(0.9f, 8);
            FeedWindows(8);
            Assert.That(_vad.IsSpeaking, Is.True);

            _vad.Reset();
            Assert.That(_vad.IsSpeaking, Is.False);
            Assert.That(_model.ResetCount, Is.EqualTo(1));
            Assert.That(_ended, Is.EqualTo(0), "Reset은 SpeechEnded를 발생시키지 않는다");
        }

        [Test]
        public void Process_PartialWindows_AccumulatesAcrossCalls()
        {
            // 256샘플씩 두 번 = 1윈도우
            _model.EnqueueProbs(0.9f, 8);
            var half = new float[256];
            for (int i = 0; i < 16; i++) _vad.Process(half, half.Length);
            Assert.That(_started, Is.EqualTo(1));
        }
    }
}
