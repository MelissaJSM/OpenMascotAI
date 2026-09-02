using System;
using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    /// <summary>등록 문장 5개 수집 — 짧으면 같은 문장 재요청, 다 모이면 완료, 서버가 지목한 번호만 재녹음.</summary>
    public class SampleSessionTests
    {
        static readonly string[] Sentences = { "a", "b", "c" };
        static float[] Audio(float seconds) => new float[(int)(seconds * 16000)];

        [Test]
        public void StartsAtFirstSentence()
        {
            var s = new SampleSession(Sentences, minSeconds: 2f, sampleRate: 16000);
            Assert.That(s.Index, Is.EqualTo(0));
            Assert.That(s.CurrentSentence, Is.EqualTo("a"));
            Assert.That(s.Progress, Is.EqualTo("(1/3)"));
            Assert.That(s.IsComplete, Is.False);
        }

        [Test]
        public void TooShortKeepsIndex()
        {
            var s = new SampleSession(Sentences, 2f, 16000);
            Assert.That(s.Accept(Audio(1.9f)), Is.EqualTo(SampleAccept.TooShort));
            Assert.That(s.Index, Is.EqualTo(0));
            Assert.That(s.Accept(null), Is.EqualTo(SampleAccept.TooShort));
        }

        [Test]
        public void CollectsAllThenComplete()
        {
            var s = new SampleSession(Sentences, 2f, 16000);
            Assert.That(s.Accept(Audio(2f)), Is.EqualTo(SampleAccept.Next));
            Assert.That(s.CurrentSentence, Is.EqualTo("b"));
            Assert.That(s.Accept(Audio(3f)), Is.EqualTo(SampleAccept.Next));
            Assert.That(s.Accept(Audio(2.5f)), Is.EqualTo(SampleAccept.Complete));
            Assert.That(s.IsComplete, Is.True);
            Assert.That(s.Samples.Count, Is.EqualTo(3));
            Assert.That(s.Samples[1].Length, Is.EqualTo(48000));
            Assert.Throws<InvalidOperationException>(() => s.Accept(Audio(2f)));
        }

        [Test]
        public void RetryReopensOnlyThatIndex()
        {
            var s = new SampleSession(Sentences, 2f, 16000);
            s.Accept(Audio(2f)); s.Accept(Audio(2f)); s.Accept(Audio(2f));
            s.Retry(1);
            Assert.That(s.IsComplete, Is.False);
            Assert.That(s.Index, Is.EqualTo(1));
            Assert.That(s.CurrentSentence, Is.EqualTo("b"));
            Assert.That(s.Accept(Audio(4f)), Is.EqualTo(SampleAccept.Complete));
            Assert.That(s.Samples[1].Length, Is.EqualTo(64000));
            Assert.That(s.Samples[0].Length, Is.EqualTo(32000));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Retry(3));
        }
    }
}
