using System;
using System.Collections.Generic;

namespace OpenMascotAI.Audio
{
    public enum SampleAccept { TooShort, Next, Complete }

    /// <summary>
    /// 화자 등록 문장 수집 상태(순수). 문장을 하나씩 내주고, 받은 발화가 최소 길이를 넘으면 그 칸을 채운다.
    /// 서버가 특정 번호를 되돌려 보내면(Retry) 그 칸만 비워 다시 받는다. UI·마이크는 UtteranceSampler/VoiceTabController.
    /// </summary>
    public sealed class SampleSession
    {
        readonly string[] _sentences;
        readonly int _minSamples;
        readonly float[][] _samples;

        public int Index { get; private set; }
        public int Count => _sentences.Length;
        public bool IsComplete { get; private set; }
        public string CurrentSentence => IsComplete ? "" : _sentences[Index];
        public string Progress => $"({Math.Min(Index + 1, Count)}/{Count})";
        public IReadOnlyList<float[]> Samples => _samples;

        public SampleSession(string[] sentences, float minSeconds, int sampleRate)
        {
            if (sentences == null || sentences.Length == 0) throw new ArgumentException("문장이 없다", nameof(sentences));
            _sentences = sentences;
            _minSamples = (int)(minSeconds * sampleRate);
            _samples = new float[sentences.Length][];
        }

        public SampleAccept Accept(float[] audio)
        {
            if (IsComplete) throw new InvalidOperationException("이미 완료된 세션");
            if (audio == null || audio.Length < _minSamples) return SampleAccept.TooShort;
            _samples[Index] = audio;
            int next = NextMissing();
            if (next < 0) { IsComplete = true; return SampleAccept.Complete; }
            Index = next;
            return SampleAccept.Next;
        }

        /// <summary>서버가 지목한 번호만 다시 받는다(나머지는 유지).</summary>
        public void Retry(int index)
        {
            if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            _samples[index] = null;
            Index = index;
            IsComplete = false;
        }

        int NextMissing()
        {
            for (int i = 0; i < _samples.Length; i++) if (_samples[i] == null) return i;
            return -1;
        }
    }
}
