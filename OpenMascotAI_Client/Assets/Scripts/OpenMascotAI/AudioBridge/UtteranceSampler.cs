// ──────────────────────────────────────────────────────────────────────────────
// AudioBridge/UtteranceSampler.cs
// 화자 등록/보정용 일회성 녹음기 — 발화 하나가 VAD로 끝나면 float[](16kHz)를 콜백으로 주고 스스로 멈춘다.
// UiRuntimeBootstrap.Voice가 전용 자식 GO에 붙이고, 설정창 음성 탭(VoiceTabController)이 Begin/Cancel·LevelSampled를 쓴다.
// EN: One-shot utterance recorder for speaker enrollment — same mic/VAD/pipeline parts as the main mic, hands one
//     VAD-delimited utterance to a callback and tears itself down. Created by the boot wiring, driven by the Voice tab.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using System.Threading.Tasks;
using OpenMascotAI.Audio;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.AudioBridge
{
    /// <summary>
    /// 화자 등록·보정용 일회성 녹음기 — 발화 하나가 VAD로 끝나면 float[](16kHz)를 주고 스스로 멈춘다.
    /// 메인 마이크(StreamingSampleMic)와 같은 부품(MicrophoneRecord·Silero VAD·VoicePipeline)을 그대로 조합해
    /// 실사용과 동일한 마이크·절단·샘플레이트로 샘플이 만들어지게 한다(이전 화자 검증 실패 원인 차단).
    /// 설정창이 열린 동안은 WindowVoiceGate가 메인 마이크를 끄므로 장치 충돌이 없다 — 켜져 있으면 시작을 거부한다.
    /// 자기 GameObject에 MicrophoneRecord를 하나 더 붙인다 — 부트스트랩이 전용 자식 GO에 붙여 다른 탐색과 섞이지 않게 한다.
    /// </summary>
    public sealed class UtteranceSampler : MonoBehaviour
    {
        /// <summary>발화 하나의 길이 상한(초) — VoicePipelineSettings.MaxUtteranceSeconds로 전달. 등록 문장 하나면 충분한 길이.</summary>
        public const float MaxSeconds = 12f;

        /// <summary>녹음을 열어 둔 채 발화가 한 번도 감지되지 않으면 접는 시간 — 마이크를 무한정 쥐고 있지 않게 한다.</summary>
        public const float NoSpeechTimeoutSeconds = 30f;

        // 시작 거부 사유 문구 — 카드가 그대로 띄운다. 장치 점유는 시작 전/로드 후 두 번 보므로 상수로 묶는다.
        // 카드에 뜨는 문구라 쓰는 곳에서 Loc.T로 번역한다(예외 메시지도 던질 때 번역해 e.Message가 그대로 보이게).
        // 해요체 — 무슨 일인지 + 할 일(소리·마이크 탭 내 목소리 카드의 상태 줄, 캐릭터 앱 C4b — 스펙 2026-10-16 character-app-ui §5-1).
        const string MicBusyMessage = "마이크를 아직 다른 곳에서 쓰고 있어요 — 잠시 뒤 다시 해 주세요";   // loc-key
        const string BusyMessage = "준비하는 중이에요 — 잠시 뒤 다시 해 주세요";   // loc-key
        const string NoSpeechMessage = "30초 동안 말소리가 들리지 않았어요 — 다시 해 주세요";   // loc-key
        // 녹음 중 마이크가 멈췄을 때(D30) — 들어오다 끊김 / 한 번도 소리가 들어오지 않음
        const string MicLostMessage = "마이크 연결이 끊겼어요 — 다시 연결한 뒤 다시 해 주세요";   // loc-key
        const string MicSilentMessage = "마이크에서 소리가 들어오지 않아요 — 장치 연결과 Windows 마이크 권한을 확인해 주세요";   // loc-key
        // 말 시작·끝 감지 파일이 없어 등록 녹음을 시작할 수 없을 때 — 같은 탭 맨 아래 카드에서 받는다
        const string NoVadMessage = "말 시작·끝 감지 파일이 없어요 — 이 탭 맨 아래 카드에서 받아 주세요";   // loc-key

        /// <summary>
        /// 시작을 거부하는 까닭 — 번역한 안내 글을 싣고, Begin의 catch가 그 글을 그대로 카드에 띄운다(마이크를 열지 못한 MicrophoneRecord.MicStartException도 같다).
        /// 그 밖의 예외(ONNX 로드 실패 등 — 영어 원문)는 화면에 원문 대신 SoundMicText.RecorderUnavailable을 띄우고 원문은 로그에만 남긴다(캐릭터 앱 C9 — C4b 검토 후속 M4:
        /// 전에는 예기치 않은 예외의 영어 원문이 상태 줄에 그대로 나왔다).
        /// </summary>
        sealed class StartRefused : Exception
        {
            public StartRefused(string message) : base(message) { }
        }

        MicrophoneRecord _mic;        // Awake에서 자기 GO에 붙인 전용 마이크(메인 마이크와 별개 인스턴스)
        VoicePipeline _pipeline;      // Begin마다 새로 만들고 Teardown이 버린다
        VoicePipelineWorker _worker;  // 위 파이프라인의 워커 스레드
        SileroVadModelAdapter _vad;   // 샘플러 수명 동안 캐시 — ONNX 로드가 비싸 문장 5개마다 다시 읽지 않는다
        readonly MainThreadDispatcher _dispatcher = new MainThreadDispatcher();   // 워커 스레드 이벤트를 메인으로
        Action<float[]> _onUtterance; // Begin이 받은 완료 콜백(발화 1건 뒤 Teardown이 비운다)
        Action<string> _onError;      // 무발화 타임아웃이 뒤늦게 알릴 수 있게 보관한다
        float _startedAt;             // 녹음 시작 시각(realtimeSinceStartup) — 타임아웃 기준

        // 시작 세대 카운터 — Begin이 await로 멈춘 사이에 Cancel/OnDestroy가 끼어들면 토큰이 바뀐다.
        // 바뀐 뒤의 나머지 초기화는 이미 폐기된 상태 위에서 도는 것이므로 즉시 접고 나간다.
        int _beginToken;
        bool _starting;      // Begin 재진입 금지(await 중에는 IsRecording이 아직 false라 이 플래그가 필요하다)
        bool _destroyed;     // OnDestroy 뒤 늦게 깨어난 Begin이 파괴된 컴포넌트를 만지지 않게
        bool _speaking;      // 메인 스레드 전용 — VAD 발화 상태를 디스패처로 옮겨 받는다

        /// <summary>마이크가 실제로 열려 발화를 기다리는 중인가(로드 중에는 아직 false — _starting이 그 구간을 막는다).</summary>
        public bool IsRecording { get; private set; }

        /// <summary>
        /// 오디오 블록(10ms)마다 (RMS 0~1, VAD 발화 여부) — **메인 스레드**에서 발생한다
        /// (MicrophoneRecord.OnAudioChunk가 Update에서 발화하므로).
        /// 파형 UI 전용이라 구독자가 없어도 비용은 RMS 계산 한 번뿐이다.
        /// </summary>
        public event Action<float, bool> LevelSampled;

        /// <summary>지금 VAD가 발화로 보고 있는지(메인 스레드 기준 최신값).</summary>
        public bool IsSpeaking => _speaking;

        /// <summary>전용 MicrophoneRecord를 같은 GO에 붙인다(부트스트랩이 전용 자식 GO를 준다).</summary>
        void Awake() => _mic = gameObject.AddComponent<MicrophoneRecord>();
        /// <summary>워커 이벤트를 메인 스레드로 비우고, 무발화 타임아웃(NoSpeechTimeoutSeconds)을 감시한다.</summary>
        void Update()
        {
            _dispatcher.Update();
            // 발화가 없으면 마이크가 계속 열려 있어 메인 마이크 시작까지 막는다 — 스스로 접고 카드에 알린다.
            if (IsRecording && Time.realtimeSinceStartup - _startedAt > NoSpeechTimeoutSeconds)
            {
                var cb = _onError;
                _beginToken++;   // 늦게 도착할 발화 콜백을 폐기 처리한다(세대 토큰 규율)
                Teardown();
                DebugLog.Verbose("[Sampler] 무발화 타임아웃 — 녹음 종료");
                try { cb?.Invoke(Loc.T(NoSpeechMessage)); }
                catch (Exception e) { DebugLog.Verbose("[Sampler] 타임아웃 콜백 예외: " + e); }
            }
        }

        /// <summary>진행 중인 Begin을 폐기(토큰 증가)하고 마이크·파이프라인·캐시한 VAD 어댑터까지 모두 해제한다.</summary>
        void OnDestroy()
        {
            _destroyed = true;
            _beginToken++;
            Teardown();
            _vad?.Dispose();   // 캐시한 어댑터의 유일한 해제 지점(Teardown은 손대지 않는다)
            _vad = null;
        }

        /// <summary>
        /// 메인 마이크와 VAD 파라미터를 맞춘다 — 등록 샘플이 실사용과 같은 기준으로 잘리게 한다.
        /// AddComponent 직후(부트스트랩)에 부른다. source가 없으면 MicrophoneRecord 기본값을 쓴다.
        /// </summary>
        public void Configure(MicrophoneRecord source)
        {
            if (source == null || _mic == null) return;
            _mic.vadThresold = source.vadThresold;
            _mic.minSpeechDurationMs = source.minSpeechDurationMs;
            _mic.minSilenceDurationMs = source.minSilenceDurationMs;
        }

        /// <summary>
        /// 녹음을 연다: VAD 확인 → 장치 점유 확인 → (첫 회) ONNX 로드(백그라운드) → 파이프라인 구성 → 마이크 시작.
        /// 발화 1건이 끝나면 onUtterance(16kHz float[])를 부르고 스스로 멈춘다; 거부·실패·무발화 타임아웃은 onError(문구)로 알린다.
        /// 메인 스레드 전용, 재진입 불가(진행 중이면 onError). await 사이에 Cancel/OnDestroy가 끼면 세대 토큰으로 나머지를 접는다.
        /// </summary>
        /// <param name="micDevice">settings.voice.micDevice ("default"/빈 값/기본 라벨이면 시스템 기본 장치)</param>
        public async void Begin(string micDevice, Action<float[]> onUtterance, Action<string> onError)
        {
            // 조용한 return은 카드가 "눌렀는데 아무 일도 없음"으로 보인다 — 거부 사유를 항상 알린다.
            if (_destroyed) { onError?.Invoke(SoundMicText.RecorderUnavailable); return; }
            if (IsRecording || _starting) { onError?.Invoke(Loc.T(BusyMessage)); return; }
            _starting = true;
            int token = ++_beginToken;
            _onUtterance = onUtterance;
            _onError = onError;
            try
            {
                if (!RuntimeState.IsExistedVad) throw new StartRefused(Loc.T(NoVadMessage));
                string device = ResolveDevice(micDevice);
                if (Microphone.IsRecording(device)) throw new StartRefused(Loc.T(MicBusyMessage));
                _mic.SelectedMicDevice = device;

                if (_vad == null)
                {
                    // ONNX 로드는 백그라운드. 로드 중 취소돼도 어댑터는 버리지 않고 캐시에 남긴다 —
                    // 다음 Begin이 그대로 재사용해 두 번 읽지 않게 하는 것이 이 캐시의 목적이다.
                    var adapter = await Task.Run(() => new SileroVadModelAdapter(RuntimeState.VadModelPath));
                    if (_destroyed) { adapter.Dispose(); return; }   // 해제 담당자(OnDestroy)가 이미 지나갔다
                    _vad = adapter;
                }
                if (token != _beginToken) return;   // 로드 중 Cancel/OnDestroy — 어댑터는 캐시에 남기고 접는다
                _vad.Reset();                       // 재사용 경로: 이전 발화의 RNN 상태를 지운다

                // 로드가 오래 걸리는 사이 메인 마이크가 다시 켜졌을 수 있다 — 장치를 한 번 더 확인한다.
                if (Microphone.IsRecording(device)) throw new StartRefused(Loc.T(MicBusyMessage));

                var vad = new StreamingVad(_vad, new VadSettings
                {
                    SampleRate = _mic.Frequency, Threshold = _mic.vadThresold,
                    MinSpeechMs = _mic.minSpeechDurationMs, MinSilenceMs = _mic.minSilenceDurationMs,
                });
                _pipeline = new VoicePipeline(vad, new VoicePipelineSettings
                {
                    SampleRate = _mic.Frequency, MaxUtteranceSeconds = MaxSeconds,
                });
                _pipeline.UtteranceReady += OnUtteranceReady;
                _pipeline.SpeechActivityChanged += OnSpeechActivity;
                _worker = new VoicePipelineWorker(_pipeline);
                _mic.OnAudioChunk += OnChunk;
                _mic.RecordingLost += OnMicLost;
                await _mic.StartRecordAsync();
                // 마이크까지 열린 뒤 취소된 경우 — 여기서만 Teardown이 열린 장치를 되돌린다(어댑터 캐시는 유지).
                if (token != _beginToken) { Teardown(); return; }
                _startedAt = Time.realtimeSinceStartup;   // 장치가 실제로 열린 시점부터 재야 로드 시간이 타임아웃을 먹지 않는다
                IsRecording = true;
            }
            catch (Exception e)
            {
                DebugLog.Verbose("[Sampler] 시작 실패: " + e);
                Teardown();
                // 거부 까닭(번역한 안내 — StartRefused·MicStartException)은 그대로, 예기치 않은 예외는 원문 대신 할 일이 든 글(원문은 위 로그에만 — C4b 검토 후속 M4)
                onError?.Invoke(e is StartRefused || e is MicStartException ? e.Message : SoundMicText.RecorderUnavailable);
            }
            finally
            {
                _starting = false;
            }
        }

        /// <summary>녹음을 접는다(콜백 없음). 로드 중인 Begin도 토큰으로 폐기된다. 카드 닫기·취소 버튼이 부른다.</summary>
        public void Cancel()
        {
            _beginToken++;   // 진행 중인 Begin을 폐기 처리한다
            Teardown();
        }

        /// <summary>저장된 마이크 이름을 실제 장치(또는 null=기본)로 푼다. 사라진 장치면 기본으로 떨어지고 로그만 남긴다.</summary>
        string ResolveDevice(string micDevice)
        {
            string device = MicDeviceModel.Resolve(micDevice, _mic.microphoneDefaultLabel, _mic.AvailableMicDevices, out bool missing);
            if (missing) DebugLog.Verbose($"[Sampler] 저장된 마이크 '{micDevice}' 없음 — 기본 장치 사용");
            return device;
        }

        // MicrophoneRecord.OnAudioChunk(메인 스레드). chunk는 프레임마다 재사용되는 버퍼라 보관하지 않는다 —
        // 여기서 RMS만 뽑아 쓰고 원본은 워커가 자체 풀로 복사해 간다.
        /// <summary>마이크 블록 구독자 — 워커에 넘기고, 파형 UI가 듣고 있으면 (RMS, 발화 여부)를 LevelSampled로 알린다.</summary>
        void OnChunk(float[] chunk, int count)
        {
            float rms = LevelSampled != null ? WaveformStrip.Rms(chunk, count) : 0f;
            _worker?.Enqueue(chunk, count);
            if (LevelSampled == null) return;
            try { LevelSampled.Invoke(rms, _speaking); }
            catch (Exception e) { DebugLog.Verbose("[Sampler] 레벨 콜백 예외: " + e); }
        }

        /// <summary>MicrophoneRecord.RecordingLost 구독자(메인 스레드, D30) — 녹음을 접고 카드에 이유를 알린다(30초 무발화 타임아웃을 기다리지 않는다).</summary>
        void OnMicLost(bool neverStarted)
        {
            var cb = _onError;
            _beginToken++;   // 늦게 도착할 발화 콜백을 폐기 처리한다(세대 토큰 규율)
            Teardown();
            DebugLog.Verbose("[Sampler] 마이크가 멈춤 — 녹음 종료");
            try { cb?.Invoke(Loc.T(neverStarted ? MicSilentMessage : MicLostMessage)); }
            catch (Exception e) { DebugLog.Verbose("[Sampler] 끊김 콜백 예외: " + e); }
        }

        // 워커 스레드 → 메인 스레드. 세대 토큰이 바뀐 뒤 도착한 것은 이미 폐기된 흐름의 잔여물이라 버린다.
        /// <summary>VoicePipeline.SpeechActivityChanged 구독자 — 발화 상태를 메인 스레드의 _speaking으로 옮긴다.</summary>
        void OnSpeechActivity(bool active)
        {
            int token = _beginToken;
            _dispatcher.Execute(() => { if (token == _beginToken) _speaking = active; });
        }

        // 워커 스레드 → 메인 스레드. 콜백 전에 정리해 콜백 안에서 곧바로 Begin을 다시 불러도 안전하다.
        /// <summary>VoicePipeline.UtteranceReady 구독자 — 메인 스레드에서 Teardown 뒤 onUtterance를 한 번만 부른다.</summary>
        void OnUtteranceReady(float[] audio)
        {
            int token = _beginToken;
            _dispatcher.Execute(() =>
            {
                // MainThreadDispatcher.Update는 이제 못 잡은 예외를 Debug.LogException으로 남긴다(A5, 2026-09-17) —
                // 여기서는 그보다 앞서 잡아 "[Sampler]" 태그가 붙은 DebugLog.Verbose로 남긴다(리뷰 M6).
                try
                {
                    // 12초 상한으로 잘린 직후 워커가 남은 소리로 두 번째 발화를 또 방출할 수 있다.
                    // 첫 건이 아래에서 토큰을 올리므로 두 번째 건은 여기서 조용히 버려진다(재시작 뒤에도 안전).
                    if (token != _beginToken) return;
                    _beginToken++;
                    var cb = _onUtterance;
                    Teardown();
                    cb?.Invoke(audio);
                }
                catch (Exception e) { DebugLog.Verbose("[Sampler] 콜백 예외: " + e); }
            });
        }

        /// <summary>파이프라인·워커·마이크만 되돌린다 — VAD 어댑터는 캐시라 OnDestroy에서만 해제한다.</summary>
        void Teardown()
        {
            IsRecording = false;
            _onUtterance = null;
            _onError = null;
            _speaking = false;   // 파형이 마지막 발화 색에 붙어 있지 않게 한다
            if (_mic != null)
            {
                _mic.OnAudioChunk -= OnChunk;
                _mic.RecordingLost -= OnMicLost;
                try { if (_mic.isRecording) _mic.StopRecord(); } catch (Exception e) { DebugLog.Verbose(e.ToString()); }
            }
            if (_pipeline != null)
            {
                _pipeline.UtteranceReady -= OnUtteranceReady;
                _pipeline.SpeechActivityChanged -= OnSpeechActivity;
                _pipeline = null;
            }
            _worker?.Dispose(); _worker = null;
        }
    }
}
