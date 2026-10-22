// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SoundTabController.cs
// 설정창 '소리·마이크' 탭 스피커 카드(옛 사운드 탭) 컨트롤러 — 소리 나올 장치 드롭다운·볼륨 슬라이더·소리 테스트·오류 안내·카드 안내 행을 템플릿에서 조립하고
// BindingSet에 등록한다. 장치 줄 이름은 드롭다운 템플릿의 글(SettingsLayoutSpec 글자 표가 굽는다), 안내 줄은 Settings/SoundMicText(캐릭터 앱 C4b).
// UiRuntimeBootstrap.Tabs가 페이지에 AddComponent 후 Bind(page, installer)를 부른다(false면 걷어 간다). 적용은 SoundOutputApplier.
// EN: Speaker card of the 'Sound & mic' settings tab: builds output-device/volume/test/hint rows from baked templates, registers them
//     in the BindingSet and previews changes through SoundOutputApplier. Attached and bound by UiRuntimeBootstrap.Tabs.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Intro;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;

using OpenMascotAI.Native;
using OpenMascotAI.Windows.Audio;
namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 설정창 사운드 탭(스펙 2026-09-14 sound-settings §4-5) — 출력 장치 드롭다운 · 볼륨 슬라이더 · 소리 테스트 · 안내.
    /// 두 값은 Draft(SettingsService.Active)+BindingSet이라 확인/취소를 따르고, onChanged가 SoundOutputApplier로 즉시 미리 들려준다
    /// (LoadFromSource도 onChanged를 부르므로 부팅·열기·취소 때 저장값이 다시 적용된다).
    /// 마이크 행은 씬 드롭다운(dropdowns[9])이라 배선·옵션 갱신 모두 SettingsBindingInstaller가 직접 맡는다(이 컨트롤러는 재생 장치·볼륨만).
    /// 소리 테스트는 GameManager.AudioSource와 분리된 전용 소스 — 캐릭터 입이 움직이지 않고 TTS와 섞이지 않는다.
    /// </summary>
    public sealed class SoundTabController : MonoBehaviour
    {
        /// <summary>바인딩 대상 설정(Draft 편집 중엔 Draft).</summary>
        static AppSettings A => S.Active;
        // 테스트음 재생 뒤 세션 진단 로그까지 대기(초) — 세션이 잡히는 시간
        const float SessionLogDelaySec = 0.3f;

        Transform _card;
        RectTransform _rowTemplate, _sliderTemplate, _dropdownTemplate;
        SettingsBindingInstaller _installer;
        PageVisibilityRelay _relay;

        TMP_Dropdown _deviceDropdown;
        TMP_Text _volumeValue, _error;
        // 소리 테스트 전용 AudioSource/클립 — GameManager.AudioSource와 분리
        AudioSource _testSource;
        AudioClip _testClip;
        // 드롭다운 인덱스 ↔ 장치 id/이름 대응(RefreshOptions가 갱신)
        OutputDeviceModel.Options _options = OutputDeviceModel.Build(null, "", "");
        System.Collections.Generic.List<OutputDeviceModel.Device> _devices;   // null이면 ApplyDevice가 직접 열거
        bool _devicesFresh;   // true면 _devices가 방금 RefreshOptions가 열거한 최신 목록 — 사용자가 다시 고를 때는 재열거한다

        /// <summary>카드·템플릿을 찾아 행을 조립하고 옵션 갱신·가시성 이벤트를 구독한다(1회).</summary>
        /// <param name="page">SettingPanel/ContentArea/Voice — 소리·마이크 탭(2026-10 탭 재구성 전에는 Sound 페이지)</param>
        /// <returns>배선 성공 여부. false면 호출자가 컴포넌트를 걷어 간다.</returns>
        public bool Bind(Transform page, SettingsBindingInstaller installer)
        {
            _installer = installer;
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

            if (!BuildRows())
            {
                Debug.LogError("[SoundTab] 출력 장치 드롭다운 또는 볼륨 슬라이더 위젯 결손 — 배선 생략 (부팅 폴백이 저장값을 적용한다)");
                Destroy(sourceGo);   // 컴포넌트만 걷어가는 호출자 대신 여기서 직접 정리(안 그러면 고아 오브젝트로 샌다)
                return false;
            }
            _installer.OptionsRefreshing += RefreshOptions;
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11과 같은 규칙)
            if (!page.TryGetComponent(out _relay)) _relay = page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            // RefreshOptions는 여기서 부르지 않는다 — 설치기의 첫 LoadAll이 OptionsRefreshing으로 바로 부른다(중복 열거 방지).
            PaintError();
            return true;
        }

        /// <summary>구독 해제 + 테스트 클립 파기.</summary>
        void OnDestroy()
        {
            if (_installer != null) _installer.OptionsRefreshing -= RefreshOptions;
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            if (_testClip != null) { Destroy(_testClip); _testClip = null; }
        }

        /// <summary>탭이 보일 때 오류 안내를 다시 칠한다(다른 탭에서 적용 실패가 났을 수 있다).</summary>
        void OnVisibility(bool visible)
        {
            if (visible) PaintError();
        }

        /// <summary>출력 장치·볼륨·소리 테스트·안내 행을 만들고 앞 둘을 BindingSet에 등록한다.</summary>
        /// <returns>출력 장치 드롭다운과 볼륨 슬라이더 바를 둘 다 찾아 배선했는지 — 하나라도 없으면 Bind가 이 탭을 걷어간다
        /// (배선 실패 폴백, 코드 리뷰 2026-09-14).</returns>
        bool BuildRows()
        {
            var bindings = _installer.Bindings;

            var ddRow = TemplateRowFactory.Clone(_dropdownTemplate, _card, "Row_OutputDevice");
            _deviceDropdown = ddRow.GetComponentInChildren<TMP_Dropdown>(true);
            if (_deviceDropdown != null) Widgets.UiTextRole.Mark(_deviceDropdown.gameObject, Widgets.UiTextRole.Kind.UserData);   // 장치 이름 = 사용자 데이터(글 쏟기가 건너뛴다)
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
                        // LoadAll의 1회 onChanged만 RefreshOptions가 방금 열거한 목록을 재사용한다 — 그 뒤 사용자가
                        // 다시 고를 때는 그 목록이 낡았을 수 있어(꽂거나 뺀 장치) ApplyDevice가 새로 열거하게 한다.
                        var devices = _devicesFresh ? _devices : null;
                        _devicesFresh = false;
                        SoundOutputApplier.ApplyDevice(A.sound.outputDeviceId, devices);
                        PaintError();
                    });

            var (bar, value) = TemplateRowFactory.Slider(_sliderTemplate, _card, Loc.T("볼륨"));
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

            TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("소리 테스트 — 지금 고른 장치·볼륨으로 짧은 신호음"), Loc.T("재생"), OnTestClicked);
            _error = TemplateRowFactory.Note(_rowTemplate, _card, Loc.T(SoundOutputApplier.UnsupportedMessage));
            // 카드 안내 — 캐릭터 목소리를 켜는 곳(서버의 관리 패널 '목소리·듣기', 스펙 2026-10-16 character-app-ui §3-4). 장치는 고르면 바로 들리고 [확인]으로 저장되는
            // 설정 창 규칙 그대로라 따로 적지 않는다(연결되지 않은 장치는 드롭다운이 '(연결 안 됨)'으로 보인다).
            TemplateRowFactory.Note(_rowTemplate, _card, SoundMicText.OutputHint(PanelScreens.VoiceListening));

            return _deviceDropdown != null && bar != null;
        }

        /// <summary>재생 장치 목록 갱신 — 설정창을 열 때마다(LoadAll 직전) 불린다. 값은 뒤이은 바인딩 로드가 맞춘다.</summary>
        void RefreshOptions()
        {
            var sound = A.sound;
            _devices = SoundOutputApplier.ListDevices();
            _options = OutputDeviceModel.Build(_devices, sound.outputDeviceId, sound.outputDeviceName);
            if (_deviceDropdown != null)
                _deviceDropdown.options = _options.Labels.Select(t => new TMP_Dropdown.OptionData(t)).ToList();
            _devicesFresh = true;
        }

        /// <summary>SoundOutputApplier.LastError에 따라 오류 안내 행을 보이거나 숨긴다(미지원/적용 실패 문구 구분).</summary>
        void PaintError()
        {
            if (_error == null) return;
            _error.text = Loc.T(SoundOutputApplier.LastErrorUnsupported ? SoundOutputApplier.UnsupportedMessage : SoundOutputApplier.ApplyFailedMessage);
            _error.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(SoundOutputApplier.LastError));
        }

        /// <summary>[재생] — 현재 출력 샘플레이트로 짧은 신호음을 만들어 전용 소스로 재생하고 세션 진단을 건다.</summary>
        void OnTestClicked()
        {
            if (_testSource == null) return;
            int rate = AudioSettings.outputSampleRate;   // Reset 뒤 바뀔 수 있어 누를 때마다 만든다
            var data = TestTone.Generate(rate);
            // 먼저 멈추고 옛 클립을 지운 뒤에 새로 만들어 건다 — 재생 중인 클립을 먼저 Destroy하면 경고가 난다.
            _testSource.Stop();
            if (_testClip != null) Destroy(_testClip);
            _testClip = AudioClip.Create("SoundTestTone", data.Length, 1, rate, false);
            _testClip.SetData(data, 0);
            _testSource.clip = _testClip;
            _testSource.Play();
            StartCoroutine(LogSessionDevice());
        }

        /// <summary>실측 진단 — 테스트음이 실제로 어느 장치 세션에서 나가는지 로그로 남긴다(에디터 제외).</summary>
        IEnumerator LogSessionDevice()
        {
            yield return new WaitForSecondsRealtime(SessionLogDelaySec);
#if !UNITY_EDITOR
            try
            {
                var sessions = OpenMascotAI.Native.CoreAudio.ListProcessSessions(OpenMascotAI.Windows.Audio.AppAudioEndpoint.CurrentProcessId);
                OpenMascotAI.Diagnostics.DebugLog.Verbose("[Sound] 테스트음 세션: " + (sessions.Count == 0 ? "(없음)"
                    : string.Join(", ", sessions.Select(s => s.DeviceName + (s.Active ? "(재생 중)" : "")))));
            }
            catch (System.Exception e)
            {
                OpenMascotAI.Diagnostics.DebugLog.Verbose($"[Sound] 테스트음 세션 조회 실패: {e.GetType().Name}: {e.Message}");
            }
#endif
        }
    }

    /// <summary>SoundTabBaker가 구운 오브젝트 이름 — 베이커(에디터 전용)와 런타임의 경로 계약.</summary>
    static class SoundCardNames
    {
        /// <summary>출력 카드 오브젝트 이름.</summary>
        public const string OutputCard = "OutputCard";
        /// <summary>라벨+버튼 행 템플릿.</summary>
        public const string RowTemplate = "RowTemplate";
        /// <summary>라벨+스크롤바+값 행 템플릿.</summary>
        public const string SliderTemplate = "SliderTemplate";
        /// <summary>라벨+드롭다운 행 템플릿.</summary>
        public const string DropdownTemplate = "DropdownTemplate";
    }
}
