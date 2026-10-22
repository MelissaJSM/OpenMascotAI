// ──────────────────────────────────────────────────────────────────────────────
// AudioBridge/MicrophoneRecord.cs
// Unity Microphone 링버퍼(AudioClip)를 10ms 블록으로 읽어 OnAudioChunk로 내보내는 캡처 컴포넌트. VAD 모델 파일 확인·
// 마이크 드롭다운 옵션·저장 장치 적용도 맡는다. StreamingSampleMic(메인 마이크)과 UtteranceSampler(화자 등록 녹음)가
// 각자 하나씩 소유하며, GameManager/SettingController/SettingsBindingInstaller/AudioModelDownloader가 CheckVadModel 등을 부른다.
// 녹음 중에는 1초마다 장치 녹음 여부·녹음 위치 전진을 확인해(MicStallWatch) 끊김을 RecordingLost로 한 번 알린다(D30).
// VAD 모델은 앱 폴더(StreamingAssets/Vad)와 사용자 폴더(persistentDataPath/Vad) 두 곳을 본다(D36, VadModelLocation).
// EN: Microphone capture component — reads the Unity mic ring buffer in fixed 10 ms blocks (zero-GC) and raises
//     OnAudioChunk on the main thread; watches for an unplugged/silent device (RecordingLost); also checks the Silero
//     model file (app folder or user folder) and manages the mic dropdown/saved device.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using OpenMascotAI.Audio;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Localization;

namespace OpenMascotAI.AudioBridge
{
    /// <summary>
    /// 마이크를 열지 못했다(Microphone.Start가 클립을 주지 않음 — 장치 없음·Windows 마이크 권한 거부). VAD 모델 문제와 구분하려고 따로 둔다(D30).
    /// 메시지는 던질 때 번역해 둔다 — 등록 녹음기(UtteranceSampler)가 e.Message를 음성 탭에 그대로 띄운다.
    /// </summary>
    public sealed class MicStartException : InvalidOperationException
    {
        /// <summary>번역된 안내 문구로 만든다.</summary>
        public MicStartException(string message) : base(message) { }
    }

    /// <summary>
    /// 마이크 캡처 전용 컴포넌트. 16kHz 모노 오디오를 링버퍼에서 읽어
    /// OnAudioChunk 이벤트로 내보낸다. VAD는 VoicePipeline이 담당한다.
    /// </summary>
    public class MicrophoneRecord : MonoBehaviour
    {
        #region Inspector Settings

        /// <summary>Microphone.Start 루프 클립 길이(초). Frequency×이 값이 160의 배수여야 블록이 링 끝에 걸치지 않는다.</summary>
        [Header("Recording Settings")]
        [Tooltip("마이크 링버퍼 길이 (초)")]
        public int maxLengthSec = 60;

        /// <summary>StreamingAssets/Vad 아래 Silero 모델 파일명 — IsExistedVadFind가 RuntimeState.VadModelPath를 만든다.</summary>
        [Header("Voice Activity Detection (VAD)")]
        public string sileroModelFileName = "silero_vad.onnx";

        /// <summary>VAD 발화 진입 확률 임계값(VadSettings.Threshold로 전달). 소비자는 StreamingSampleMic·UtteranceSampler.</summary>
        [Tooltip("VAD 발화 진입 임계값")]
        public float vadThresold = 0.5f;

        /// <summary>발화로 인정하는 최소 연속 음성 길이(ms) — VadSettings.MinSpeechMs.</summary>
        [Tooltip("최소 발화 지속 시간 (ms)")]
        public int minSpeechDurationMs = 250;

        /// <summary>발화 종료로 보는 최소 연속 침묵(ms) — VadSettings.MinSilenceMs.</summary>
        [Tooltip("발화 종료로 판단하는 최소 침묵 시간 (ms)")]
        public int minSilenceDurationMs = 500;

        /// <summary>발화 상태등 이미지(선택). 색은 StatusLights가 칠한다 — 여기서는 참조만 보관.</summary>
        [Header("UI References")]
        [Tooltip("발화 감지 상태 인디케이터")] [CanBeNull]
        public Image vadIndicatorImage;

        /// <summary>마이크 토글 버튼 — StreamingSampleMic.SetMicButtonUI가 스프라이트를 켜짐/꺼짐으로 바꾼다.</summary>
        public Button vadButton;

        /// <summary>설정창 음성 탭의 마이크 선택 드롭다운(선택). 옵션은 RefreshMicOptions가 채운다.</summary>
        [Header("Microphone selection (optional)")]
        [CanBeNull] public TMP_Dropdown microphoneDropdown;
        /// <summary>드롭다운 0번 "시스템 기본" 라벨의 **원문** — 저장값·MicDeviceModel 매칭 키다(씬 직렬화 값이 이긴다). 화면에는
        /// MicDefaultDisplay(번역)가 보인다(C16) — 원문은 DropdownRawOptions로 같은 자리에 남겨 저장값이 그대로 맞는다.</summary>
        public string microphoneDefaultLabel = "Default microphone";

        /// <summary>드롭다운 0번에 보이는 라벨(C16) — 출력 장치의 "시스템 기본 장치"와 같은 말투.</summary>
        static string MicDefaultDisplay => Loc.T("시스템 기본 마이크");

        /// <summary>마이크 버튼 기본 스프라이트 [0]=꺼짐, [1]=켜짐.</summary>
        [SerializeField] private List<Sprite> vadImages;
        /// <summary>마이크 버튼 하이라이트 스프라이트 [0]=꺼짐, [1]=켜짐.</summary>
        [SerializeField] private List<Sprite> vadFocusImages;
        /// <summary>마이크 버튼 눌림 스프라이트 [0]=꺼짐, [1]=켜짐.</summary>
        [SerializeField] private List<Sprite> vadClickImages;

        #endregion

        #region Fields & Properties

        // Silero VAD는 16kHz를 요구한다
        /// <summary>캡처 샘플레이트(Hz). WavEncoder·VadSettings·VoicePipelineSettings가 모두 이 값을 쓴다.</summary>
        public int Frequency => 16000;

        private AudioClip _clip;              // Microphone.Start가 돌려준 루프 클립(링버퍼). StopRecord가 파괴
        private int _lastMicPos;              // 링에서 마지막으로 읽은 위치(샘플) — 다음 프레임 읽기 시작점
        private string _selectedMicDevice;    // 다음 StartRecordAsync가 열 장치(null = 시스템 기본)

        /// <summary>vadImages 접근자(StreamingSampleMic.SetMicButtonUI가 읽는다).</summary>
        public List<Sprite> VadImages
        {
            get => vadImages;
            set => vadImages = value;
        }

        /// <summary>vadFocusImages 접근자.</summary>
        public List<Sprite> VadFocusImages
        {
            get => vadFocusImages;
            set => vadFocusImages = value;
        }

        /// <summary>vadClickImages 접근자.</summary>
        public List<Sprite> VadClickImages
        {
            get => vadClickImages;
            set => vadClickImages = value;
        }

        /// <summary>다음 녹음에 쓸 장치 이름(null = 시스템 기본). 목록에 없는 이름을 넣으면 ArgumentException.</summary>
        public string SelectedMicDevice
        {
            get => _selectedMicDevice;
            set
            {
                if (value != null && !AvailableMicDevices.Contains(value))
                    throw new ArgumentException("Microphone device not found");
                _selectedMicDevice = value;
            }
        }

        /// <summary>실제로 녹음을 시작한 장치 — 도중에 SelectedMicDevice가 바뀌어도 GetPosition/End는 이 이름으로 한다.</summary>
        public string RecordStartMicDevice { get; private set; }
        /// <summary>녹음 중 플래그. Update 읽기 루프의 게이트이며 콜백 안에서 StopRecord가 내리면 루프가 즉시 멈춘다.</summary>
        public bool isRecording;
        /// <summary>현재 OS가 보는 마이크 장치 이름 목록(Microphone.devices).</summary>
        public IEnumerable<string> AvailableMicDevices => Microphone.devices;

        // 링 길이(샘플). 모노 전제(Microphone.Start 클립은 1채널) — channels == 1이라 샘플 인덱스 = 프레임 인덱스이며
        // MicRingBlocks 오프셋 산술도 이 전제를 쓴다.
        private int ClipSamples => _clip.samples * _clip.channels;

        /// <summary>
        /// 한 번에 읽어 내보내는 블록 크기(샘플) — 10ms@16kHz. AudioClip.GetData는 배열 길이만큼만 읽으므로
        /// 가변 길이(프레임당 도착 샘플 수) 읽기는 매 프레임 새 배열이 필요했다 — 고정 블록 + 재사용 버퍼 1개로
        /// GC 0. 링버퍼 길이(maxLengthSec×Frequency)가 160의 배수라 블록이 링 끝에 걸치지 않는다(걸치면 분할 읽기 폴백).
        /// </summary>
        public const int BlockSamples = 160;
        private float[] _block;   // 재사용 블록 버퍼 — 구독자는 콜백 동안만 유효(보관 금지: VoicePipelineWorker는 자체 풀로 복사)
        private int[] _blockOffsets; // 프레임당 읽을 블록 오프셋(MicRingBlocks.PlanBlocks 출력) — 링 전체 블록 수만큼 1회 할당(StartRecordAsync)
        private readonly MicStallWatch _stallWatch = new MicStallWatch();   // 녹음 중 장치 분리·무음 감시(D30) — StartRecordAsync가 시작한다

        #endregion

        #region Events

        /// <summary>새 마이크 오디오 블록 (16kHz 모노): (버퍼, 유효 샘플 수). 메인 스레드에서 발생.
        /// 버퍼는 프레임마다 재사용되므로 콜백 밖에서 보관하지 말 것(보관이 필요하면 복사).</summary>
        public event Action<float[], int> OnAudioChunk;

        /// <summary>
        /// 녹음 중 마이크가 멈췄다(D30) — 장치가 녹음을 끝냈거나(헤드셋 분리) 녹음 위치가 MicStallWatch.StallSec 넘게 나아가지 않았다.
        /// 인자 true = 소리가 한 번도 들어오지 않았다(시작 뒤 MicStallWatch.FirstSampleGraceSec 안에 첫 샘플이 없음 — 장치가 막혔거나 열리지 않음),
        /// false = 들어오다 끊겼다. 녹음 한 번에 한 번, 메인 스레드(Update).
        /// 녹음 자체는 멈추지 않는다 — 소유자(StreamingSampleMic·UtteranceSampler)가 자기 절차로 멈추고 안내한다.
        /// </summary>
        public event Action<bool> RecordingLost;

        #endregion

        #region Unity Lifecycle

        /// <summary>매 프레임 링버퍼에서 도착한 만큼을 160샘플 블록으로 읽어 OnAudioChunk를 블록마다 발화한다(메인 스레드).
        /// 1초마다 장치 상태를 확인해 멈췄으면 RecordingLost를 한 번 알린다(D30).</summary>
        private void Update()
        {
            if (!isRecording || _clip == null) return;

            int micPos = Microphone.GetPosition(RecordStartMicDevice);
            double now = Time.realtimeSinceStartupAsDouble;
            if (_stallWatch.DueForCheck(now))
            {
                // 헤드셋을 뽑아도 Unity는 예외 없이 위치만 멈추거나 녹음을 끝낸다 — 상태등은 "듣는 중"인데 무음이던 결함(D30)
                var health = _stallWatch.Observe(now, Microphone.IsRecording(RecordStartMicDevice), micPos);
                if (health != MicHealth.Ok)
                {
                    Debug.LogWarning($"[Mic] 녹음이 멈춤({health}) — 장치 '{RecordStartMicDevice ?? "기본"}'");   // loc-ignore 로그 전용
                    RecordingLost?.Invoke(health == MicHealth.NeverStarted);
                    if (!isRecording || _clip == null) return;   // 구독자가 곧바로 StopRecord를 불렀으면 중단
                }
            }
            if (micPos < 0) return;

            // 블록 계획은 순수 산술(MicRingBlocks, EditMode 테스트) — 블록 미만 잔여분은 링에 남겨 다음 프레임에 읽는다
            int clipSamples = ClipSamples;
            int n = MicRingBlocks.PlanBlocks(_lastMicPos, micPos, clipSamples, BlockSamples, _blockOffsets, out int newLastPos);
            if (n == 0) return;

            _block ??= new float[BlockSamples];
            for (int i = 0; i < n; i++)
            {
                ReadBlock(_block, _blockOffsets[i], clipSamples);
                _lastMicPos = i + 1 < n ? _blockOffsets[i + 1] : newLastPos;   // 블록마다 전진(콜백 예외 시에도 읽은 만큼만 소비)
                OnAudioChunk?.Invoke(_block, BlockSamples);
                if (!isRecording || _clip == null) return;   // 콜백이 StopRecord를 불렀으면 중단(클립 파괴됨)
            }
        }

        /// <summary>파괴 시 장치를 놓는다 — 열린 마이크를 남기면 다음 시작이 점유 오류를 본다.</summary>
        private void OnDestroy()
        {
            if (isRecording) StopRecord();
        }

        #endregion

        #region VAD Model Check (모델 존재 확인)

        /// <summary>VAD 모델 존재 여부를 RuntimeState.IsExistedVad에 반영하고(시작 모드 제외) 마이크 드롭다운 옵션을 새로 만든다.
        /// 부팅(GameManager)·설정창 열기·VAD 다운로드 완료(AudioModelDownloader)에 불린다.</summary>
        public void CheckVadModel()
        {
            if (!RuntimeState.IsStartMode)
            {
                RuntimeState.IsExistedVad = IsExistedVadFind();
                DebugLog.Verbose("Checking VAD model existence...");
            }

            // 목록은 VAD 유무와 무관하다(스펙 2026-09-14 sound-settings §4-7) — 전에는 VAD가 없으면 비어 있었다.
            RefreshMicOptions();
        }

        /// <summary>
        /// 마이크 드롭다운 옵션 = [기본 라벨, 장치…]. 설정창을 열 때마다 SettingsBindingInstaller.LoadAll이 다시 불러 새로 꽂은 장치를 반영한다.
        /// 옵션만 바꾸고 값은 바인딩 LoadAll이 저장값으로 맞춘다. 드롭다운 조작은 Draft만 바꾸며, 실제 녹음 장치는
        /// ApplySavedDevice(부팅·확인)가 정한다 — 전에는 조작 즉시 바뀌고 취소해도 되돌아가지 않았다.
        /// LoadAll 밖에서 불려도(설정창이 열린 채 VAD 다운로드 완료 등) 보이던 장치를 그대로 보이게 한다 — 옵션만 갈면
        /// 인덱스가 그대로라 다른 장치 이름이 보일 수 있다(코드 리뷰 2026-09-14). 사라진 장치면 기본 라벨(0).
        /// </summary>
        public void RefreshMicOptions()
        {
            if (microphoneDropdown == null) return;
            // 보이던 장치는 원문으로 기억한다 — 0번 라벨은 화면(번역)과 원문이 다르다(C16).
            int oldIndex = microphoneDropdown.value;
            string shown = null;
            if (OpenMascotAI.GUI.SettingsUi.DropdownRawOptions.TryGet(microphoneDropdown, out var oldRaw))
                shown = oldIndex >= 0 && oldIndex < oldRaw.Count ? oldRaw[oldIndex] : null;
            else if (microphoneDropdown.options != null && oldIndex >= 0 && oldIndex < microphoneDropdown.options.Count)
                shown = microphoneDropdown.options[oldIndex].text;

            var raw = MicDeviceModel.BuildOptions(microphoneDefaultLabel, AvailableMicDevices);
            OpenMascotAI.GUI.SettingsUi.DropdownRawOptions.Set(microphoneDropdown, raw,
                MicDeviceModel.DisplayOptions(raw, microphoneDefaultLabel, MicDefaultDisplay));
            int index = shown == null ? 0 : raw.IndexOf(shown);
            microphoneDropdown.SetValueWithoutNotify(index < 0 ? 0 : index);
        }

        /// <summary>저장된 마이크(voice.micDevice)를 다음 녹음 시작 장치로 정한다. 없는 장치면 시스템 기본.</summary>
        public void ApplySavedDevice(string saved)
        {
            _selectedMicDevice = MicDeviceModel.Resolve(saved, microphoneDefaultLabel, AvailableMicDevices, out bool missing);
            if (missing) DebugLog.Verbose($"[Mic] 저장된 마이크 '{saved}' 없음 — 기본 장치 사용");
        }

        /// <summary>
        /// VAD 모델 파일이 있는지 확인하고 쓸 경로를 RuntimeState.VadModelPath에 남긴다(없으면 앱 폴더 경로를 기록).
        /// 앱 폴더(StreamingAssets/Vad)와 사용자 폴더(persistentDataPath/Vad) 두 곳을 본다 — 앱 폴더에 쓸 수 없는 설치(Program Files 등)는
        /// 인트로·수동 받기가 사용자 폴더에 받는다(D36). 인트로가 해시까지 확인한 경로(이미 기록된 값)가 남아 있으면 그것을 우선한다.
        /// </summary>
        public bool IsExistedVadFind()
        {
            // ASV 제거(서버 ASR 전환)로 voxceleb.onnx 검사도 함께 삭제 — silero만 확인한다
            var candidates = OpenMascotAI.Intro.VadModelLocation.Candidates(Application.streamingAssetsPath, Application.persistentDataPath, sileroModelFileName);
            var found = OpenMascotAI.Intro.VadModelLocation.Resolve(candidates, RuntimeState.VadModelPath, File.Exists);
            RuntimeState.VadModelPath = found ?? (candidates.Count > 0 ? candidates[0] : null);

            if (found == null)
            {
                DebugLog.Verbose($"[VAD Error] Model not found: {string.Join(" | ", candidates)}");
                return false;
            }

            return true;
        }

        #endregion

        #region Recording

        /// <summary>SelectedMicDevice로 루프 녹음을 연다(동기 — Task는 호출 형태 통일용). 이미 녹음 중이면 no-op.
        /// 장치를 못 열면 MicStartException(번역된 메시지, 등록 카드가 그대로 띄운다 — 메인 마이크는 VAD 모델 문제와 다른 안내를 띄운다, D30).
        /// 블록 오프셋 배열은 여기서 1회 할당하고, 장치 멈춤 감시(RecordingLost)를 시작한다.</summary>
        public Task StartRecordAsync()
        {
            if (isRecording) return Task.CompletedTask;

            RecordStartMicDevice = SelectedMicDevice;
            _clip = Microphone.Start(RecordStartMicDevice, true, maxLengthSec, Frequency);
            if (_clip == null)
                throw new MicStartException(Loc.T("마이크를 열지 못했어요 — 장치 연결과 Windows 마이크 권한을 확인해 주세요"));   // 등록 녹음기(UtteranceSampler)가 e.Message를 소리·마이크 탭에 그대로 띄운다

            _lastMicPos = 0;
            int blockCount = Math.Max(1, ClipSamples / BlockSamples);
            if (_blockOffsets == null || _blockOffsets.Length != blockCount) _blockOffsets = new int[blockCount];
            isRecording = true;
            _stallWatch.Start(Time.realtimeSinceStartupAsDouble, Microphone.GetPosition(RecordStartMicDevice));
            return Task.CompletedTask;
        }

        /// <summary>녹음을 끝내고 클립을 파괴한다. OnAudioChunk 콜백 안에서 불러도 안전(Update 루프가 isRecording을 보고 멈춘다).</summary>
        public void StopRecord()
        {
            if (!isRecording) return;
            isRecording = false;

            Microphone.End(RecordStartMicDevice);
            if (_clip != null)
            {
                Destroy(_clip);
                _clip = null;
            }
            _lastMicPos = 0;
        }

        #endregion

        #region Helpers

        /// <summary>클립 링버퍼의 clipOffset부터 dst.Length 샘플을 dst에 읽는다. 일반 경로는 할당 없음.</summary>
        private void ReadBlock(float[] dst, int clipOffset, int clipSamples)
        {
            if (clipOffset + dst.Length <= clipSamples)
            {
                _clip.GetData(dst, clipOffset);
                return;
            }
            // 링 끝에 걸친 블록(ClipSamples가 BlockSamples의 배수가 아닐 때만) — 두 번 나눠 읽는 폴백(드묾)
            int first = clipSamples - clipOffset;
            var a = new float[first];
            _clip.GetData(a, clipOffset);
            Array.Copy(a, 0, dst, 0, first);
            var b = new float[dst.Length - first];
            _clip.GetData(b, 0);
            Array.Copy(b, 0, dst, first, b.Length);
        }

        #endregion
    }
}
