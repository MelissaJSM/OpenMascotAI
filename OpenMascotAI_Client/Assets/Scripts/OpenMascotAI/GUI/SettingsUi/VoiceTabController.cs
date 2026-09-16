using System;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using RS = OpenMascotAI.Settings.RuntimeState;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 음성 탭 "내 목소리만 듣기" 카드 — 상태 · 등록/삭제 · 엄격도 슬라이더 · 자동 보정 · 최근 판정. 스펙 §4-2~4-4.
    /// 등록·보정 녹음은 UtteranceSampler(실사용 VAD 파이프라인)로 받아 서버에 올린다.
    /// 슬라이더는 다른 설정처럼 Draft(SettingsService.Active)+BindingSet이라 확인/취소를 따르되,
    /// 서버가 준 추천값은 즉시 저장한다(자비스 마스터와 같은 예외) — 등록은 이미 서버에 커밋됐기 때문이다.
    /// 최근 판정은 RuntimeState.SpeakerVerdictVersion을 Update에서 폴링한다(정적 이벤트는 씬 재로드 누수 때문에 두지 않는다).
    /// 등록/삭제 직후에는 /asr/status를 다시 읽어 RuntimeState를 직접 갱신한다 — 창을 열 때 마이크가 꺼져 있었으면
    /// 닫아도 마이크 재시작(→ 상태 재조회)이 없기 때문(스펙 §4-4).
    ///
    /// **녹음 취소 시점**: 설정창 닫기는 SettingController.SettingsClosing(닫기 직전, 세 경로 공통)에서 받는다.
    /// 페이지 OnDisable은 창 페이드가 끝난 뒤라 이미 늦다 — 그때 부르는 Microphone.End(장치 전역)가
    /// 그 사이 재개된 메인 마이크 클립을 끊는다. 페이지 가시성 콜백의 취소는 탭 전환용으로 남겨 둔다(중복은 no-op).
    /// </summary>
    public sealed partial class VoiceTabController : MonoBehaviour
    {
        static AppSettings A => S.Active;

        // 스펙 부록 A — 고정 문장. 각 4~6초. 영어 UI에서도 한국어 그대로 읽는다(서버가 한국어가 아닌 발화를 non_korean으로 거부 — 스펙 2026-09-15 ui-i18n §9).
        static readonly string[] EnrollSentences =
        {
            "오늘 하루도 수고 많았어. 잠깐 쉬면서 같이 이야기하자.",   // loc-ignore
            "내일 아침 일곱 시에 알람을 맞춰 주고, 날씨도 알려 줄래?",   // loc-ignore
            "점심으로 뭘 먹을지 고민되네. 근처에 괜찮은 식당 있으면 추천해 줘.",   // loc-ignore
            "이번 주말에는 집 정리를 하고 나서 영화 한 편 보려고 해.",   // loc-ignore
            "요즘 들어 밤에 잠이 잘 안 와서 조금 피곤한 것 같아.",   // loc-ignore
        };
        const string CalibrateSentence = "지금 이 방에서 내 목소리가 잘 들리는지 확인하는 중이야.";   // loc-ignore
        const float MinSampleSeconds = 2.0f;
        const int SampleRate = 16000;
        /// <summary>같은 문장을 서버가 되돌려 보낼 때 다시 받아 주는 횟수 상한 — 무한 왕복 방지.</summary>
        const int MaxRetriesPerSentence = 2;
        const string SaveFailedSuffix = "(저장 실패 — 설정 파일 쓰기 확인)";   // loc-key

        // ── 파형 행 치수 ──────────────────────────────────────────────────────
        const int WaveWidth = 256;        // 텍스처 가로(열). 링 300칸을 여기에 리샘플한다
        const int WaveHeight = 40;        // 텍스처 세로. 중앙에서 위아래로 최대 20px씩 자란다
        const float LevelWidth = 90f;     // 레벨 텍스트("-18 dB") 열 폭
        const float RowInset = 16f;       // 행 좌우 여백 — 다른 행 라벨과 같은 시작점
        const float LevelGap = 8f;        // 파형과 레벨 텍스트 사이 간격
        const float WaveRowHeight = 56f;

        Transform _card;
        RectTransform _rowTemplate, _sliderTemplate;
        BindingSet _bindings;
        ServerClient _server;
        UtteranceSampler _sampler;
        SettingController _settings;
        PageVisibilityRelay _relay;

        TMP_Text _status, _verdict, _sliderValue;
        Button _enrollBtn, _deleteBtn, _calibrateBtn;

        // 파형 — 등록·보정 녹음 중에만 보인다. 마이크가 죽었으면 평평한 선 + −60 dB("무음")에 붙는다.
        readonly WaveformStrip _strip = new WaveformStrip();
        RectTransform _waveRow;
        TMP_Text _waveLevel;
        Texture2D _waveTex;
        Color32[] _wavePixels;   // 프레임마다 재사용 — SetPixels32 입력 버퍼(GC 0)

        Binding<float> _sliderBinding;
        SampleSession _session;
        int[] _retries;      // 문장별 재녹음 횟수
        bool _busy;          // 등록 또는 보정 진행 중
        bool _calibrating;
        int _paintedVerdictVersion = -1;
        /// <summary>흐름 세대 — 취소·재시작 뒤 도착한 지난 흐름의 녹음/응답 콜백을 버리는 토큰.</summary>
        int _flow;

        /// <param name="page">SettingPanel/ContentArea/Voice</param>
        /// <param name="settings">닫기 직전 알림(SettingsClosing) 구독 해제용 — 구독은 부트스트랩이 건다.</param>
        /// <returns>배선 성공 여부. false면 호출자가 이 컴포넌트와 녹음기를 도로 걷어 간다.</returns>
        public bool Bind(Transform page, BindingSet bindings, ServerClient server, UtteranceSampler sampler,
            SettingController settings)
        {
            _bindings = bindings; _server = server; _sampler = sampler; _settings = settings;
            _card = page != null ? page.Find("Viewport/Content/" + VoiceCardNames.Card) : null;
            _rowTemplate = _card != null ? _card.Find(VoiceCardNames.RowTemplate) as RectTransform : null;
            _sliderTemplate = _card != null ? _card.Find(VoiceCardNames.SliderTemplate) as RectTransform : null;
            if (_card == null || _rowTemplate == null || _sliderTemplate == null || _bindings == null || _server == null || _sampler == null)
            {
                Debug.LogError("[VoiceTab] 카드 구성 결손(VoiceTabBaker 재실행 필요) — 배선 생략 "
                               + $"(Card {_card != null}, Row {_rowTemplate != null}, Slider {_sliderTemplate != null}, Server {_server != null}, Sampler {_sampler != null})");
                return false;
            }
            BuildRows();
            _sampler.LevelSampled += OnLevel;
            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            PaintVerdict();
            PaintStatus(null);
            // 배선이 페이지가 이미 켜진 뒤라면 OnEnable을 놓친다 — 첫 상태 조회를 여기서 건다(DebugTabController 전례).
            if (_relay.IsVisible) OnVisibility(true);
            return true;
        }

        void OnDestroy()
        {
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            if (_settings != null) _settings.SettingsClosing -= CancelFlow;
            // 파괴 경로에선 EndBusy(서버 왕복 포함)를 태우지 않는다 — 마이크만 확실히 끊고 나간다.
            _flow++; _busy = false; _session = null; _calibrating = false;
            if (_sampler != null) { _sampler.LevelSampled -= OnLevel; _sampler.Cancel(); }
            if (_waveTex != null) { Destroy(_waveTex); _waveTex = null; }
        }

        void Update()
        {
            if (_relay == null || !_relay.IsVisible) return;
            if (_paintedVerdictVersion != RS.SpeakerVerdictVersion) PaintVerdict();
            if (_busy && _waveRow != null && _waveRow.gameObject.activeSelf) DrawWave();
        }

        void OnVisibility(bool visible)
        {
            if (visible) RefreshStatus();
            else CancelFlow();   // 탭 전환용. 창 닫기는 SettingsClosing이 앞서 처리했으므로 여기선 대개 no-op.
        }

        // ── 행 ───────────────────────────────────────────────────────────────
        void BuildRows()
        {
            // 카드 제목은 CardHeader("내 목소리만 듣기")가 이미 달고 있다 — Header 행은 두지 않는다.
            _status = TemplateRowFactory.Note(_rowTemplate, _card, Loc.T("서버 연결 필요"));
            BuildWaveRow();   // 상태 문구 바로 아래
            _enrollBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("내 목소리 등록 — 문장 5개 읽기"), SpeakerCardButtons.LabelEnroll, OnEnrollClicked);
            _deleteBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("등록 삭제 — 모든 목소리에 반응"), Loc.T("삭제"), OnDeleteClicked);
            var (bar, value) = TemplateRowFactory.Slider(_sliderTemplate, _card, Loc.T("엄격도"));
            _sliderValue = value;
            if (bar != null)
                _sliderBinding = _bindings.Add(new ScrollbarWidget(bar),
                    () => SpeakerThresholdModel.ToSlider(A.voice.speakerThreshold),
                    v => A.voice.speakerThreshold = SpeakerThresholdModel.FromSlider(v),
                    v => { if (_sliderValue != null) _sliderValue.text = SpeakerThresholdModel.Display(SpeakerThresholdModel.FromSlider(v)); });
            _calibrateBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("자동 보정 — 지금 환경에서 한 문장 읽기"), Loc.T("보정"), OnCalibrateClicked);
            _verdict = TemplateRowFactory.Note(_rowTemplate, _card, Loc.T("최근 판정: —"));
            TemplateRowFactory.Note(_rowTemplate, _card,
                Loc.T("등록하면 등록한 목소리만 인식하고 다른 목소리는 상태등만 잠깐 주황색으로 켜진 뒤 무시됩니다. 엄격도가 높을수록 타인을 잘 거르지만 내 목소리도 가끔 놓칠 수 있어요. 마이크·방이 바뀌면 자동 보정을 눌러 주세요."));
        }

    }

    /// <summary>VoiceTabBaker가 구운 오브젝트 이름 — 베이커(에디터 전용)와 런타임의 경로 계약.</summary>
    static class VoiceCardNames
    {
        public const string Card = "SpeakerCard";
        public const string RowTemplate = "RowTemplate";
        public const string SliderTemplate = "SliderTemplate";
    }
}
