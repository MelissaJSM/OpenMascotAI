// ──────────────────────────────────────────────────────────────────────────────
// Audio/VoicePipeline.cs
// 마이크 청크 → StreamingVad → 발화 단위 float[] 방출의 상태 머신(프리롤·길이 상한·억제/재개 쿨다운 포함).
// VoicePipelineWorker 스레드가 Feed를 부르고, StreamingSampleMic/UtteranceSampler가 UtteranceReady를 받는다.
// Suppress/Resume은 응답·TTS 재생 동안 자기 목소리를 듣지 않게 메인 스레드에서 토글한다. EditMode 테스트 대상.
// EN: Utterance-segmentation state machine: feeds audio through StreamingVad, prepends pre-roll, caps length,
//     and emits UtteranceReady. Feed runs on the worker thread; Suppress/Resume are cross-thread volatile toggles.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Audio
{
    /// <summary>파이프라인 외부 상태 — 듣는 중(Listening) / 발화 모으는 중(Capturing) / 억제 중(Suppressed, 입력 무시).</summary>
    public enum PipelineState { Listening, Capturing, Suppressed }

    /// <summary>VoicePipeline 생성 파라미터. 초 단위 값은 생성자에서 샘플 수로 환산돼 이후 변경은 반영되지 않는다.</summary>
    public sealed class VoicePipelineSettings
    {
        /// <summary>샘플레이트(Hz) — 초 단위 설정을 샘플 수로 바꿀 때 쓴다.</summary>
        public int SampleRate = 16000;

        /// <summary>발화 시작 감지 지연(MinSpeechMs) 보상 + 패딩용 프리롤.</summary>
        public float PreRollSeconds = 0.6f;

        /// <summary>발화 길이 상한. 도달하면 그 지점까지 잘라서 방출한다.</summary>
        public float MaxUtteranceSeconds = 30f;

        /// <summary>Resume 직후 이 시간 동안 입력을 무시한다 — TTS 재생 꼬리/잔향 유입 방지.</summary>
        public float ResumeCooldownSeconds = 0.4f;
    }

    /// <summary>
    /// 마이크 오디오 → VAD → 발화 단위 방출을 담당하는 상태 머신.
    /// Feed와 이벤트는 단일 워커 스레드에서 실행된다.
    /// Suppress/Resume은 다른 스레드에서 호출 가능 (volatile 플래그만 토글).
    /// </summary>
    public sealed class VoicePipeline
    {
        private readonly StreamingVad _vad;
        private readonly RollingBuffer _preRoll;                 // 발화 시작 직전 오디오(PreRollSeconds)
        private readonly List<float> _utterance = new List<float>();   // 모으는 중인 발화(프리롤 + 이후 청크)
        private readonly int _maxUtteranceSamples;               // MaxUtteranceSeconds → 샘플
        private readonly int _cooldownSamplesTotal;              // ResumeCooldownSeconds → 샘플

        private volatile bool _suppressed;        // Suppress/Resume이 어느 스레드에서든 토글
        private volatile bool _resumeRequested;   // Resume이 세우고 Feed(워커)가 소비 — 쿨다운 예약
        private bool _suppressCleanupDone;   // 워커 스레드 전용
        private bool _capturing;             // 워커 스레드 전용
        private int _cooldownSamplesLeft;    // 워커 스레드 전용

        /// <summary>외부에서 본 상태(억제가 우선). StreamingSampleMic이 전송 직전 "이미 억제됐는가"를 확인하는 데 쓴다.</summary>
        public PipelineState State =>
            _suppressed ? PipelineState.Suppressed :
            _capturing ? PipelineState.Capturing : PipelineState.Listening;

        /// <summary>VAD 발화 감지 상태 변화 (UI 인디케이터용). 워커 스레드에서 발생.</summary>
        public event Action<bool> SpeechActivityChanged;

        /// <summary>발화 단위로 잘라낸 오디오. 워커 스레드에서 발생.</summary>
        public event Action<float[]> UtteranceReady;

        /// <summary>초 단위 설정을 샘플 수로 환산하고 VAD 이벤트를 구독한다. vad는 이 파이프라인이 독점한다.</summary>
        public VoicePipeline(StreamingVad vad, VoicePipelineSettings settings)
        {
            _vad = vad ?? throw new ArgumentNullException(nameof(vad));
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            _preRoll = new RollingBuffer((int)(settings.PreRollSeconds * settings.SampleRate));
            _maxUtteranceSamples = (int)(settings.MaxUtteranceSeconds * settings.SampleRate);
            _cooldownSamplesTotal = (int)(settings.ResumeCooldownSeconds * settings.SampleRate);

            _vad.SpeechStarted += OnSpeechStarted;
            _vad.SpeechEnded += OnSpeechEnded;
        }

        /// <summary>
        /// 청크 하나를 처리한다(워커 스레드 전용). 억제 중이면 첫 청크에서 상태를 비우고 이후는 무시; Resume 직후엔 쿨다운만큼 폐기;
        /// 그 다음 VAD → (발화 중이면) 누적 → 상한 도달 시 강제 방출 → 프리롤 갱신. samples는 호출 뒤 재사용돼도 된다(내부 복사).
        /// </summary>
        public void Feed(float[] samples, int count)
        {
            if (_suppressed)
            {
                if (!_suppressCleanupDone)
                {
                    bool wasCapturing = _capturing;
                    Reset();
                    _suppressCleanupDone = true;
                    if (wasCapturing) SpeechActivityChanged?.Invoke(false);
                }
                return;
            }
            _suppressCleanupDone = false;

            // Resume 직후 쿨다운: TTS 꼬리/잔향이 첫 청크로 들어오는 것을 막는다.
            // 플래그는 어느 스레드에서든 세워지고, 소비는 워커 스레드(Feed)에서만 한다.
            // 잔여분은 청크 단위로 올림 폐기 (마지막 청크에서 최대 1청크만큼 과소진).
            if (_resumeRequested)
            {
                _resumeRequested = false;
                _cooldownSamplesLeft = _cooldownSamplesTotal;
            }
            if (_cooldownSamplesLeft > 0)
            {
                _cooldownSamplesLeft -= count;
                return;
            }

            // 여기서 OnSpeechStarted/OnSpeechEnded가 인라인 호출될 수 있다.
            // 프리롤은 Feed 마지막에 추가되므로 OnSpeechStarted 시점의 프리롤에는
            // 현재 청크가 없다 → 현재 청크는 아래에서 한 번만 추가된다 (중복 없음).
            _vad.Process(samples, count);

            if (_capturing)
            {
                for (int i = 0; i < count; i++) _utterance.Add(samples[i]);

                if (_utterance.Count >= _maxUtteranceSamples)
                {
                    FinalizeUtterance();
                    _vad.Reset();
                    SpeechActivityChanged?.Invoke(false);
                }
            }

            _preRoll.Append(samples, 0, count);
        }

        /// <summary>응답 대기/재생 중 오디오 완전 무시. 어느 스레드에서든 호출 가능.</summary>
        public void Suppress() => _suppressed = true;

        /// <summary>다시 듣기 시작. 어느 스레드에서든 호출 가능. 쿨다운 동안 입력을 폐기한다.</summary>
        public void Resume()
        {
            // 순서 중요: 워커가 _suppressed=false를 관측했다면 쿨다운 예약도 반드시 보이도록
            // _resumeRequested를 먼저 쓴다 (둘 다 volatile). 순서를 바꾸면 억제 해제 직후
            // 쿨다운 없이 처리되는 무방비 창이 생긴다.
            _resumeRequested = true;
            _suppressed = false;
        }

        /// <summary>내부 상태 초기화 (녹음 중지 시). 워커 스레드에서 호출할 것.</summary>
        public void Reset()
        {
            _capturing = false;
            _utterance.Clear();
            _preRoll.Clear();
            _vad.Reset();
            _cooldownSamplesLeft = 0;
            // Suppress 정리(Feed 내 Reset)와 Resume이 정확히 동시면 쿨다운 예약이 1회 소실될
            // 수 있으나 이론상만 존재 (실사용에선 둘 사이 간격이 초 단위). 최악도 스퓨리어스 발화 1건.
            _resumeRequested = false;
        }

        /// <summary>VAD 발화 시작(Feed 안 인라인) — 프리롤을 발화 버퍼 앞에 붙이고 Capturing으로 들어간다.</summary>
        private void OnSpeechStarted()
        {
            _capturing = true;
            _utterance.Clear();
            // 프리롤 포함: 발화 시작 감지가 MinSpeechMs만큼 늦으므로 그 앞 오디오를 보상
            float[] preRoll = _preRoll.ToArray();
            for (int i = 0; i < preRoll.Length; i++) _utterance.Add(preRoll[i]);
            SpeechActivityChanged?.Invoke(true);
        }

        /// <summary>VAD 발화 종료(Feed 안 인라인) — 모은 발화를 방출한다. 상한 절단 뒤 늦게 온 종료는 무시.</summary>
        private void OnSpeechEnded()
        {
            if (!_capturing) return;
            FinalizeUtterance();
            SpeechActivityChanged?.Invoke(false);
        }

        /// <summary>발화 버퍼를 복사해 UtteranceReady로 넘기고 버퍼를 비운다(구독자가 배열을 소유).</summary>
        private void FinalizeUtterance()
        {
            _capturing = false;
            float[] audio = _utterance.ToArray();
            _utterance.Clear();
            UtteranceReady?.Invoke(audio);
        }
    }
}
