// ──────────────────────────────────────────────────────────────────────────────
// Audio/SampleSession.cs
// 화자 등록 문장 수집의 순수 상태 머신 — 문장을 차례로 내주고 받은 발화를 칸에 채우며, 서버가 되돌린 번호만 다시 받는다.
// VoiceTabController(.Flow)가 UtteranceSampler 결과를 여기에 넣고 완료되면 서버에 올린다. EditMode 테스트 대상.
// EN: Pure state for speaker-enrollment sentence collection (accept / retry / complete), driven by the Voice tab.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Audio
{
    /// <summary>Accept의 결과 — 너무 짧아 거절(TooShort) / 다음 문장으로(Next) / 전부 채워 완료(Complete).</summary>
    public enum SampleAccept { TooShort, Next, Complete }

    /// <summary>
    /// 화자 등록 문장 수집 상태(순수). 문장을 하나씩 내주고, 받은 발화가 최소 길이를 넘으면 그 칸을 채운다.
    /// 서버가 특정 번호를 되돌려 보내면(Retry) 그 칸만 비워 다시 받는다. UI·마이크는 UtteranceSampler/VoiceTabController.
    /// </summary>
    public sealed class SampleSession
    {
        readonly string[] _sentences;   // 읽어 줄 문장(순서 = 칸 번호)
        readonly int _minSamples;       // 발화 최소 길이(샘플) = minSeconds × sampleRate
        readonly float[][] _samples;    // 칸별 발화(null = 아직 없음/재시도 대기)

        /// <summary>지금 받을 문장의 칸 번호.</summary>
        public int Index { get; private set; }
        /// <summary>문장(칸) 수.</summary>
        public int Count => _sentences.Length;
        /// <summary>모든 칸이 찼는가. Retry로 다시 false가 될 수 있다.</summary>
        public bool IsComplete { get; private set; }
        /// <summary>지금 읽어 줄 문장(완료 뒤엔 빈 문자열).</summary>
        public string CurrentSentence => IsComplete ? "" : _sentences[Index];
        /// <summary>UI 표시용 "(n/N)" 진행 문자열.</summary>
        public string Progress => $"({Math.Min(Index + 1, Count)}/{Count})";
        /// <summary>칸별 발화 배열(미수집 칸은 null). 완료 뒤 서버 업로드에 쓴다.</summary>
        public IReadOnlyList<float[]> Samples => _samples;

        /// <summary>minSeconds 미만 발화는 TooShort로 거절하도록 최소 샘플 수를 정한다. 문장이 없으면 예외.</summary>
        public SampleSession(string[] sentences, float minSeconds, int sampleRate)
        {
            if (sentences == null || sentences.Length == 0) throw new ArgumentException("문장이 없다", nameof(sentences));
            _sentences = sentences;
            _minSamples = (int)(minSeconds * sampleRate);
            _samples = new float[sentences.Length][];
        }

        /// <summary>현재 칸에 발화를 넣는다. 짧으면 TooShort(칸 유지), 아니면 다음 빈 칸으로 이동(Next) 또는 완료(Complete). 완료 뒤 호출은 예외.</summary>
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

        /// <summary>가장 앞의 빈 칸 번호. 없으면 -1.</summary>
        int NextMissing()
        {
            for (int i = 0; i < _samples.Length; i++) if (_samples[i] == null) return i;
            return -1;
        }
    }
}
