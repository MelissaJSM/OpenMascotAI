using System.Collections;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 설정창 사운드 탭(스펙 2026-09-14 sound-settings §4-5) — 출력 장치 드롭다운 · 볼륨 슬라이더 · 소리 테스트 · 안내.
    /// 두 값은 Draft(SettingsService.Active)+BindingSet이라 확인/취소를 따르고, onChanged가 SoundOutputApplier로 즉시 미리 들려준다
    /// (LoadFromSource도 onChanged를 부르므로 부팅·열기·취소 때 저장값이 다시 적용된다).
    /// 마이크 행은 씬 드롭다운(dropdowns[9])이라 SettingsBindingInstaller가 묶고, 여기서는 옵션만 새로 채운다.
    /// 소리 테스트는 GameManager.AudioSource와 분리된 전용 소스 — 캐릭터 입이 움직이지 않고 TTS와 섞이지 않는다.
    /// </summary>
    public sealed class SoundTabController : MonoBehaviour
    {
        static AppSettings A => S.Active;
        const float SessionLogDelaySec = 0.3f;

        Transform _card;
        RectTransform _rowTemplate, _sliderTemplate, _dropdownTemplate;
        SettingsBindingInstaller _installer;
        MicrophoneRecord _mic;
        PageVisibilityRelay _relay;

        TMP_Dropdown _deviceDropdown;
        TMP_Text _volumeValue, _error;
        AudioSource _testSource;
        AudioClip _testClip;
        OutputDeviceModel.Options _options = OutputDeviceModel.Build(null, "", "");
        System.Collections.Generic.List<OutputDeviceModel.Device> _devices;   // null이면 ApplyDevice가 직접 열거

        /// <param name="page">SettingPanel/ContentArea/Sound</param>
        /// <returns>배선 성공 여부. false면 호출자가 컴포넌트를 걷어 간다.</returns>
        public bool Bind(Transform page, SettingsBindingInstaller installer, MicrophoneRecord mic)
        {
            _installer = installer; _mic = mic;
            _card = page != null ? page.Find("Viewport/Content/" + SoundCardNames.OutputCard) : null;
            _rowTemplate = _card != null ? _card.Find(SoundCardNames.RowTemplate) as RectTransform : null;
            _sliderTemplate = _card != null ? _card.Find(SoundCardNames.SliderTemplate) as RectTransform : null;
            _dropdownTemplate = _card != null ? _card.Find(SoundCardNames.DropdownTemplate) as RectTransform : null;
            if (_card == null || _rowTemplate == null || _sliderTemplate == null || _dropdownTemplate == null || _installer == null)
            {
                Debug.LogError("[SoundTab] 카드 구성 결손(SoundTabBaker 재실행 필요) — 배선 생략 "
                               + $"(Card {_card != null}, Row {_rowTemplate != null}, Slider {_sliderTemplate != null}, Dropdown {_dropdownTemplate != null})");
                return false;
            }

            var sourceGo = new GameObject("SoundTestSource");
            sourceGo.transform.SetParent(transform, false);
            _testSource = sourceGo.AddComponent<AudioSource>();
            _testSource.playOnAwake = false;
            _testSource.spatialBlend = 0f;

            BuildRows();
            _installer.OptionsRefreshing += RefreshOptions;
            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            RefreshOptions();
            PaintError();
            return true;
        }

        void OnDestroy()
        {
            if (_installer != null) _installer.OptionsRefreshing -= RefreshOptions;
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            if (_testClip != null) { Destroy(_testClip); _testClip = null; }
        }

        void OnVisibility(bool visible)
        {
            if (visible) PaintError();
        }

        void BuildRows()
        {
            var bindings = _installer.Bindings;

            var ddRow = TemplateRowFactory.Clone(_dropdownTemplate, _card, "Row_OutputDevice");
            _deviceDropdown = ddRow.GetComponentInChildren<TMP_Dropdown>(true);
            if (_deviceDropdown != null)
                bindings.Add(new DropdownWidget(_deviceDropdown),
                    () => OutputDeviceModel.IndexOfId(_options, A.sound.outputDeviceId),
                    i =>
                    {
                        if (i < 0 || i >= _options.Ids.Count) return;
                        A.sound.outputDeviceId = _options.Ids[i];
                        A.sound.outputDeviceName = _options.Names[i];
                    },
                    _ =>
                    {
                        SoundOutputApplier.ApplyDevice(A.sound.outputDeviceId, _devices);   // RefreshOptions가 방금 열거한 목록 재사용
                        PaintError();
                    });

            var (bar, value) = TemplateRowFactory.Slider(_sliderTemplate, _card, "볼륨");
            _volumeValue = value;
            if (bar != null)
                bindings.Add(new ScrollbarWidget(bar),
                    () => A.sound.volume,
                    v => A.sound.volume = VolumeModel.Clamp(v),
                    v =>
                    {
                        SoundOutputApplier.ApplyVolume(v);
                        if (_volumeValue != null) _volumeValue.text = VolumeModel.Display(v);
                    });

            TemplateRowFactory.Row(_rowTemplate, _card, "소리 테스트 — 지금 고른 장치·볼륨으로 짧은 신호음", "재생", OnTestClicked);
            _error = TemplateRowFactory.Note(_rowTemplate, _card, SoundOutputApplier.UnsupportedMessage);
            TemplateRowFactory.Note(_rowTemplate, _card,
                "캐릭터 목소리가 나올 장치와 크기입니다. 장치는 고르는 즉시 바뀌고, 확인을 눌러야 저장됩니다. "
                + "연결되지 않은 장치는 '(연결 안 됨)'으로 표시되며 그동안 시스템 기본 장치로 재생합니다.");
        }

        /// <summary>재생 장치·마이크 목록 갱신 — 설정창을 열 때마다(LoadAll 직전) 불린다. 값은 뒤이은 바인딩 로드가 맞춘다.</summary>
        void RefreshOptions()
        {
            var sound = A.sound;
            _devices = SoundOutputApplier.ListDevices();
            _options = OutputDeviceModel.Build(_devices, sound.outputDeviceId, sound.outputDeviceName);
            if (_deviceDropdown != null)
                _deviceDropdown.options = _options.Labels.Select(t => new TMP_Dropdown.OptionData(t)).ToList();
            if (_mic != null) _mic.RefreshMicOptions();
        }

        void PaintError()
        {
            if (_error == null) return;
            _error.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(SoundOutputApplier.LastError));
        }

        void OnTestClicked()
        {
            if (_testSource == null) return;
            int rate = AudioSettings.outputSampleRate;   // Reset 뒤 바뀔 수 있어 누를 때마다 만든다
            var data = TestTone.Generate(rate);
            if (_testClip != null) Destroy(_testClip);
            _testClip = AudioClip.Create("SoundTestTone", data.Length, 1, rate, false);
            _testClip.SetData(data, 0);
            _testSource.Stop();
            _testSource.clip = _testClip;
            _testSource.Play();
            StartCoroutine(LogSessionDevice());
        }

        /// <summary>실측 진단 — 테스트음이 실제로 어느 장치 세션에서 나가는지 로그로 남긴다(에디터 제외).</summary>
        IEnumerator LogSessionDevice()
        {
            yield return new WaitForSecondsRealtime(SessionLogDelaySec);
#if !UNITY_EDITOR
            var sessions = OpenMascotAI.Jarvis.Tools.Native.CoreAudio.ListProcessSessions(OpenMascotAI.Windows.AppAudioEndpoint.CurrentProcessId);
            Debug.Log("[Sound] 테스트음 세션: " + (sessions.Count == 0 ? "(없음)"
                : string.Join(", ", sessions.Select(s => s.DeviceName + (s.Active ? "(재생 중)" : "")))));
#endif
        }
    }

    /// <summary>SoundTabBaker가 구운 오브젝트 이름 — 베이커(에디터 전용)와 런타임의 경로 계약.</summary>
    static class SoundCardNames
    {
        public const string OutputCard = "OutputCard";
        public const string RowTemplate = "RowTemplate";
        public const string SliderTemplate = "SliderTemplate";
        public const string DropdownTemplate = "DropdownTemplate";
    }
}
