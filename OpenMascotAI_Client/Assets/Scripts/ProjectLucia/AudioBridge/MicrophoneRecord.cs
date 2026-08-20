using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using ProjectLucia.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;
using S = ProjectLucia.Settings.SettingsService;

namespace ProjectLucia.AudioBridge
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
        private bool _dropdownInitialized;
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

        private int ClipSamples => _clip.samples * _clip.channels;

        #endregion

        #region Events

        /// <summary>새 마이크 오디오 청크 (16kHz 모노). 메인 스레드에서 발생.</summary>
        public event Action<float[]> OnAudioChunk;

        #endregion

        #region Unity Lifecycle

        private void Update()
        {
            if (!isRecording || _clip == null) return;

            int micPos = Microphone.GetPosition(RecordStartMicDevice);
            if (micPos < 0) return;

            int newSamples = GetMicPosDist(_lastMicPos, micPos);
            if (newSamples <= 0) return;

            // 링버퍼 랩어라운드를 고려해 최대 2회로 나눠 읽는다
            var chunk = new float[newSamples];
            int firstLen = Math.Min(newSamples, ClipSamples - _lastMicPos);
            ReadClip(chunk, 0, _lastMicPos, firstLen);
            if (firstLen < newSamples)
                ReadClip(chunk, firstLen, 0, newSamples - firstLen);

            _lastMicPos = micPos;
            OnAudioChunk?.Invoke(chunk);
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
                if (S.Current.misc.debug) Debug.Log("Checking VAD model existence...");
            }

            if (!RuntimeState.IsExistedVad) return;

            if (microphoneDropdown != null && !_dropdownInitialized)
            {
                _dropdownInitialized = true;
                microphoneDropdown.options = AvailableMicDevices
                    .Prepend(microphoneDefaultLabel)
                    .Select(text => new TMP_Dropdown.OptionData(text))
                    .ToList();

                // 설정 재구축(Stage 3): .value 대입은 onValueChanged를 발화시킨다 —
                // VAD를 나중에 받아 이 초기화가 바인딩 설치 뒤에 돌면 마이크 설정이
                // "Default microphone"으로 덮어써진다. 아래 AddListener보다 앞선 대입이라
                // 원래도 통지받는 소비자가 없었으므로 무통지 대입이 동작 보존이다.
                microphoneDropdown.SetValueWithoutNotify(microphoneDropdown.options
                    .FindIndex(op => op.text == microphoneDefaultLabel));

                microphoneDropdown.onValueChanged.AddListener(OnMicrophoneChanged);
            }
        }

        public bool IsExistedVadFind()
        {
            // ASV 제거(서버 ASR 전환)로 voxceleb.onnx 검사도 함께 삭제 — silero만 확인한다
            string vadFolderPath = Path.Combine(Application.streamingAssetsPath, "Vad");
            RuntimeState.VadModelPath = Path.Combine(vadFolderPath, sileroModelFileName);

            if (!File.Exists(RuntimeState.VadModelPath))
            {
                if (S.Current.misc.debug) Debug.LogError($"[VAD Error] Model not found: {RuntimeState.VadModelPath}");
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
                throw new InvalidOperationException("마이크를 시작할 수 없습니다.");

            _lastMicPos = 0;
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

        private void OnMicrophoneChanged(int ind)
        {
            if (microphoneDropdown == null) return;
            var opt = microphoneDropdown.options[ind];
            SelectedMicDevice = opt.text == microphoneDefaultLabel ? null : opt.text;
        }

        #endregion

        #region Helpers

        private void ReadClip(float[] dst, int dstOffset, int clipOffset, int length)
        {
            if (length <= 0) return;
            var tmp = new float[length];
            _clip.GetData(tmp, clipOffset);
            Array.Copy(tmp, 0, dst, dstOffset, length);
        }

        private int GetMicPosDist(int prevPos, int newPos)
        {
            if (newPos >= prevPos) return newPos - prevPos;
            return ClipSamples - prevPos + newPos;   // 랩어라운드
        }

        #endregion
    }
}
