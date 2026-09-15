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
    /// 마이크 캡처 전용 컴포넌트. 16kHz 모노 오디오를 링버퍼에서 읽어
    /// OnAudioChunk 이벤트로 내보낸다. VAD는 VoicePipeline이 담당한다.
    /// </summary>
    public class MicrophoneRecord : MonoBehaviour
    {
        #region Inspector Settings

        [Header("Recording Settings")]
        [Tooltip("마이크 링버퍼 길이 (초)")]
        public int maxLengthSec = 60;

        [Header("Voice Activity Detection (VAD)")]
        public string sileroModelFileName = "silero_vad.onnx";

        [Tooltip("VAD 발화 진입 임계값")]
        public float vadThresold = 0.5f;

        [Tooltip("최소 발화 지속 시간 (ms)")]
        public int minSpeechDurationMs = 250;

        [Tooltip("발화 종료로 판단하는 최소 침묵 시간 (ms)")]
        public int minSilenceDurationMs = 500;

        [Header("UI References")]
        [Tooltip("발화 감지 상태 인디케이터")] [CanBeNull]
        public Image vadIndicatorImage;

        public Button vadButton;

        [Header("Microphone selection (optional)")]
        [CanBeNull] public TMP_Dropdown microphoneDropdown;
        public string microphoneDefaultLabel = "Default microphone";

        [SerializeField] private List<Sprite> vadImages;
        [SerializeField] private List<Sprite> vadFocusImages;
        [SerializeField] private List<Sprite> vadClickImages;

        #endregion

        #region Fields & Properties

        // Silero VAD는 16kHz를 요구한다
        public int Frequency => 16000;

        private AudioClip _clip;
        private int _lastMicPos;
        private string _selectedMicDevice;

        public List<Sprite> VadImages
        {
            get => vadImages;
            set => vadImages = value;
        }

        public List<Sprite> VadFocusImages
        {
            get => vadFocusImages;
            set => vadFocusImages = value;
        }

        public List<Sprite> VadClickImages
        {
            get => vadClickImages;
            set => vadClickImages = value;
        }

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

        public string RecordStartMicDevice { get; private set; }
        public bool isRecording;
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

        #endregion

        #region Events

        /// <summary>새 마이크 오디오 블록 (16kHz 모노): (버퍼, 유효 샘플 수). 메인 스레드에서 발생.
        /// 버퍼는 프레임마다 재사용되므로 콜백 밖에서 보관하지 말 것(보관이 필요하면 복사).</summary>
        public event Action<float[], int> OnAudioChunk;

        #endregion

        #region Unity Lifecycle

        private void Update()
        {
            if (!isRecording || _clip == null) return;

            int micPos = Microphone.GetPosition(RecordStartMicDevice);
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

        private void OnDestroy()
        {
            if (isRecording) StopRecord();
        }

        #endregion

        #region VAD Model Check (모델 존재 확인)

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
            var old = microphoneDropdown.options;
            int oldIndex = microphoneDropdown.value;
            string shown = old != null && oldIndex >= 0 && oldIndex < old.Count ? old[oldIndex].text : null;

            var options = MicDeviceModel.BuildOptions(microphoneDefaultLabel, AvailableMicDevices)
                .Select(text => new TMP_Dropdown.OptionData(text))
                .ToList();
            microphoneDropdown.options = options;
            int index = shown == null ? 0 : options.FindIndex(o => o.text == shown);
            microphoneDropdown.SetValueWithoutNotify(index < 0 ? 0 : index);
        }

        /// <summary>저장된 마이크(voice.micDevice)를 다음 녹음 시작 장치로 정한다. 없는 장치면 시스템 기본.</summary>
        public void ApplySavedDevice(string saved)
        {
            _selectedMicDevice = MicDeviceModel.Resolve(saved, microphoneDefaultLabel, AvailableMicDevices, out bool missing);
            if (missing) DebugLog.Verbose($"[Mic] 저장된 마이크 '{saved}' 없음 — 기본 장치 사용");
        }

        public bool IsExistedVadFind()
        {
            // ASV 제거(서버 ASR 전환)로 voxceleb.onnx 검사도 함께 삭제 — silero만 확인한다
            string vadFolderPath = Path.Combine(Application.streamingAssetsPath, "Vad");
            RuntimeState.VadModelPath = Path.Combine(vadFolderPath, sileroModelFileName);

            if (!File.Exists(RuntimeState.VadModelPath))
            {
                DebugLog.Verbose($"[VAD Error] Model not found: {RuntimeState.VadModelPath}");
                return false;
            }

            return true;
        }

        #endregion

        #region Recording

        public Task StartRecordAsync()
        {
            if (isRecording) return Task.CompletedTask;

            RecordStartMicDevice = SelectedMicDevice;
            _clip = Microphone.Start(RecordStartMicDevice, true, maxLengthSec, Frequency);
            if (_clip == null)
                throw new InvalidOperationException(Loc.T("마이크를 시작할 수 없습니다."));   // 등록 녹음기(UtteranceSampler)가 e.Message를 음성 탭에 그대로 띄운다

            _lastMicPos = 0;
            int blockCount = Math.Max(1, ClipSamples / BlockSamples);
            if (_blockOffsets == null || _blockOffsets.Length != blockCount) _blockOffsets = new int[blockCount];
            isRecording = true;
            return Task.CompletedTask;
        }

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
