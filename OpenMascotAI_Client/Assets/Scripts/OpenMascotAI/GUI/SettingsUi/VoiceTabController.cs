// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/VoiceTabController.cs — VoiceTabController 본체(필드·상수·Bind·Update·행 구성)
// 소리·마이크 탭 "내 목소리만 듣기" 카드: 등록·등록 지우기(누를 수 있을 때만 위험색 — 지우기 전 그 줄 아래 확인 카드, 캐릭터 앱 C6)·엄격도(기본 보기는 낱말,
// 고급 보기는 숫자도)·자동 보정·마지막 판정(고급)·실패 코드 '▸ 자세히'.
// 문구는 Settings/SoundMicText(캐릭터 앱 C4b — 스펙 2026-10-16 character-app-ui §3-4·§5-2). 흐름은 .Flow.cs, 상태·버튼은 .Status.cs, 파형은 .Waveform.cs.
// UiRuntimeBootstrap.Voice가 페이지에 AddComponent 후 Bind를 부르고 SettingController.SettingsClosing에 CancelFlow를 잇는다.
// EN: Main part of the my-voice card on the Sound & mic tab (fields, constants, Bind, Update, row layout); copy comes from
//     Settings/SoundMicText, the enroll/calibrate flow, status painting and waveform live in the sibling partial files.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>바인딩 대상 설정(Draft 편집 중엔 Draft).</summary>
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
        // 문장 하나로 인정하는 최소 길이(초) — 짧으면 다시 읽게 한다
        const float MinSampleSeconds = 2.0f;
        // 서버 화자 모델 입력 샘플레이트(Hz) — WAV 인코딩과 길이 판정에 공통
        const int SampleRate = 16000;
        /// <summary>같은 문장을 서버가 되돌려 보낼 때 다시 받아 주는 횟수 상한 — 무한 왕복 방지.</summary>
        const int MaxRetriesPerSentence = 2;
        /// <summary>상태 줄 아래 '▸ 자세히'(실패 코드) 줄 이름 — 런타임 예약 앞붙이(기동 자가 점검·표지 없는 줄 찾기 밖).</summary>
        const string StatusDetailName = SettingLevels.RuntimeRowPrefix + "SpeakerDetail";
        /// <summary>[지우기] 줄 아래 확인 카드 이름 — 하단 줄 규칙·기동 자가 점검이 아는 꼴("…ConfirmCard", 카드 통째 줄 'Voice/SpeakerCard' 안이라 표지 검사 밖).</summary>
        const string DeleteConfirmName = "SpeakerDeleteConfirmCard";

        // ── 파형 행 치수 ──────────────────────────────────────────────────────
        const int WaveWidth = 256;        // 텍스처 가로(열). 링 300칸을 여기에 리샘플한다
        const int WaveHeight = 40;        // 텍스처 세로. 중앙에서 위아래로 최대 20px씩 자란다
        const float LevelWidth = 90f;     // 레벨 텍스트("-18 dB") 열 폭
        const float RowInset = 16f;       // 행 좌우 여백 — 다른 행 라벨과 같은 시작점
        const float LevelGap = 8f;        // 파형과 레벨 텍스트 사이 간격
        // 파형 행 높이(px)
        const float WaveRowHeight = 56f;

        Transform _card;
        RectTransform _rowTemplate, _sliderTemplate;
        BindingSet _bindings;
        ServerClient _server;
        UtteranceSampler _sampler;
        SettingController _settings;
        PageVisibilityRelay _relay;

        // 상태 문구·마지막 판정·엄격도 값 라벨
        TMP_Text _status, _verdict, _sliderValue;
        // 상태 줄 아래 '▸ 자세히' — 서버가 준 실패 코드(스펙 §5-1, 캐릭터 앱 C4b). 글이 없으면 줄째 숨는다
        OpenMascotAI.GUI.Widgets.DetailToggle _statusDetail;
        // 엄격도 칸에 마지막으로 그린 값 — '고급 설정 보기'가 바뀌면 같은 값을 그 보기의 꼴로 다시 그린다
        float _shownThreshold = SpeakerThresholdModel.Default;
        // 등록/지우기/보정 버튼 — 활성 상태는 SetButtonsFrom이 서버 상태로 정한다
        Button _enrollBtn, _deleteBtn, _calibrateBtn;
        // [지우기] 줄 바로 아래 인라인 확인 카드(InlineConfirmCard — [등록 지우기]에서만 지운다). 만들지 못하면 null — [지우기]를 늘 끈다
        GameObject _deleteConfirm;

        // 파형 — 등록·보정 녹음 중에만 보인다. 마이크가 죽었으면 평평한 선 + −60 dB("무음")에 붙는다.
        readonly WaveformStrip _strip = new WaveformStrip();
        RectTransform _waveRow;
        TMP_Text _waveLevel;
        Texture2D _waveTex;
        Color32[] _wavePixels;   // 프레임마다 재사용 — SetPixels32 입력 버퍼(GC 0)

        // 엄격도 바인딩 — 서버 추천값 적용 뒤 LoadFromSource로 손잡이를 되감는다
        Binding<float> _sliderBinding;
        // 등록 진행 상태(문장 진행·샘플 모음) — 등록 중이 아니면 null
        SampleSession _session;
        int[] _retries;      // 문장별 재녹음 횟수
        bool _busy;          // 등록 또는 보정 진행 중
        // 보정 흐름 중(등록과 구분)
        bool _calibrating;
        // 등록 버튼에 지금 보이는 문구(SetButtonsFrom — '등록'·'재등록'·'등록 완료'), 진행 중인 흐름을 시작한 버튼의 이름(BeginBusy — 멈추면 상태 줄이 부른다, 캐릭터 앱 C10)
        string _enrollLabel, _flowLabel;
        // 마지막으로 그린 판정 버전 — RuntimeState.SpeakerVerdictVersion과 다르면 다시 칠한다
        int _paintedVerdictVersion = -1;
        /// <summary>흐름 세대 — 취소·재시작 뒤 도착한 지난 흐름의 녹음/응답 콜백을 버리는 토큰.</summary>
        int _flow;

        /// <summary>카드·템플릿을 찾아 행을 조립하고 레벨/가시성 이벤트를 구독한다(1회).</summary>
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
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11과 같은 규칙)
            if (!page.TryGetComponent(out _relay)) _relay = page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            SettingsViewFilter.ViewChanged += OnViewChanged;   // 엄격도 값 글의 꼴(낱말 / 숫자 · 낱말)이 보기를 따른다
            PaintVerdict();
            PaintStatus(null);
            // 배선이 페이지가 이미 켜진 뒤라면 OnEnable을 놓친다 — 첫 상태 조회를 여기서 건다(DebugTabController 전례).
            if (_relay.IsVisible) OnVisibility(true);
            return true;
        }

        /// <summary>구독 해제·녹음 취소·파형 텍스처 파기.</summary>
        void OnDestroy()
        {
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            SettingsViewFilter.ViewChanged -= OnViewChanged;
            if (_settings != null) _settings.SettingsClosing -= CancelFlow;
            // 파괴 경로에선 EndBusy(서버 왕복 포함)를 태우지 않는다 — 마이크만 확실히 끊고 나간다.
            _flow++; _busy = false; _session = null; _calibrating = false;
            if (_sampler != null) { _sampler.LevelSampled -= OnLevel; _sampler.Cancel(); }
            if (_waveTex != null) { Destroy(_waveTex); _waveTex = null; }
        }

        /// <summary>탭이 보일 때만 — 판정 버전 폴링과 녹음 중 파형 그리기.</summary>
        void Update()
        {
            if (_relay == null || !_relay.IsVisible) return;
            if (_paintedVerdictVersion != RS.SpeakerVerdictVersion) PaintVerdict();
            if (_busy && _waveRow != null && _waveRow.gameObject.activeSelf) DrawWave();
        }

        /// <summary>탭이 보이면 서버 상태 재조회, 숨으면 진행 중 흐름 취소.</summary>
        void OnVisibility(bool visible)
        {
            if (visible) RefreshStatus();
            else CancelFlow();   // 탭 전환용. 창 닫기는 SettingsClosing이 앞서 처리했으므로 여기선 대개 no-op.
        }

        // ── 행 ───────────────────────────────────────────────────────────────
        /// <summary>상태 → '▸ 자세히' → 파형 → 등록 → 등록 지우기 → 엄격도 슬라이더(BindingSet 등록) → 보정 → 안내 → "고급" 소제목 → 마지막 판정(고급) 순으로 행을 만든다.</summary>
        void BuildRows()
        {
            // 카드 제목은 CardHeader("내 목소리만 듣기")가 이미 달고 있다 — Header 행은 두지 않는다.
            _status = TemplateRowFactory.Note(_rowTemplate, _card, SoundMicText.NotConnected);
            // 실패 코드는 상태 줄 바로 아래 '▸ 자세히'에만(스펙 §5-1 — 원문은 여기에만, [복사]). 글꼴은 상태 줄에서 빌린다
            if (_status != null)
            {
                _statusDetail = OpenMascotAI.GUI.Widgets.DetailToggle.Create(_card, _status, StatusDetailName);
                if (_statusDetail != null) _statusDetail.transform.SetSiblingIndex(_status.transform.parent.GetSiblingIndex() + 1);
            }
            BuildWaveRow();   // 상태 문구 바로 아래
            _enrollBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("내 목소리 등록 — 문장 5개 읽기"), SpeakerCardButtons.LabelEnroll, OnEnrollClicked);
            _deleteBtn = TemplateRowFactory.Row(_rowTemplate, _card, SoundMicText.DeleteRowLabel, SoundMicText.DeleteButton, OnDeleteClicked);
            // 등록 지우기는 위험색(스펙 §3-4 — 캐릭터 카드 [삭제]와 같은 색)이되 누를 수 있을 때만(꺼지면 흐린 색 — SetButtons, C4b 검토 후속 M5).
            // 누르면 바로 지우지 않고 그 줄 바로 아래 확인 카드를 펼친다(스펙 §9-2, 캐릭터 앱 C6)
            BuildDeleteConfirm();
            var (bar, value) = TemplateRowFactory.Slider(_sliderTemplate, _card, Loc.T("엄격도"));
            _sliderValue = value;
            if (bar != null)
                _sliderBinding = _bindings.Add(new ScrollbarWidget(bar),
                    () => SpeakerThresholdModel.ToSlider(A.voice.speakerThreshold),
                    v => A.voice.speakerThreshold = SpeakerThresholdModel.FromSlider(v),
                    v => PaintThreshold(SpeakerThresholdModel.FromSlider(v)));
            _calibrateBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("자동 보정 — 지금 환경에서 한 문장 읽기"), SpeakerCardButtons.LabelCalibrate, OnCalibrateClicked);
            TemplateRowFactory.Note(_rowTemplate, _card, SoundMicText.Hint);
            // 판정 숫자 줄은 고급(스펙 2026-10-16 character-app-ui §3-4) — 카드 맨 아래 "고급" 소제목 밑(§4-3). 카드의 다른 줄은 카드 통째 줄(기본)을 따른다
            // (SettingLevels "Voice/SpeakerCard"); 소제목도 같은 Id 표지라 고급이 꺼지면 함께 숨는다
            _verdict = TemplateRowFactory.Note(_rowTemplate, _card, SoundMicText.VerdictNone);
            if (_verdict != null)
            {
                var verdictRow = _verdict.transform.parent.gameObject;
                SettingsViewFilter.TagCodeRow(verdictRow, SettingLevels.Ids.VoiceVerdict);
                SettingsViewFilter.InsertCodeAdvancedHeader(_card, verdictRow, SettingLevels.Ids.VoiceVerdict);
            }
        }

        /// <summary>
        /// [지우기] 줄 바로 아래 인라인 확인 카드 — 일반 탭 '설정 초기화' 확인 카드를 복제해 이 카드 안에 둔다(GUI/Widgets/InlineConfirmCard — 카드의 세로 레이아웃이
        /// 줄 높이를 정하지 않아 복제본이 제 높이를 맞춘다, 글은 Settings/ConfirmText). [등록 지우기](빨강)에서만 서버 등록을 지운다(DeleteEnrollmentNow). 만들지 못하면
        /// 확인 없이 지우는 배선은 만들지 않고 [지우기]를 늘 끈다(설정 초기화·서버 다시 시작과 같은 원칙).
        /// </summary>
        void BuildDeleteConfirm()
        {
            var row = _deleteBtn != null ? _deleteBtn.transform.parent : null;
            _deleteConfirm = row != null
                ? OpenMascotAI.GUI.Widgets.InlineConfirmCard.Create(OpenMascotAI.GUI.Widgets.InlineConfirmCard.FindSource(_card), _card, row.GetSiblingIndex() + 1,
                    DeleteConfirmName, ConfirmText.SpeakerDelete, ConfirmText.SpeakerDeleteOk, ConfirmText.Cancel, DeleteEnrollmentNow, null)
                : null;
            if (_deleteConfirm == null)
                Debug.LogError("[VoiceTab] 등록 지우기 확인 카드를 만들지 못함(일반 탭 ResetConfirmCard 결손 — SettingsLayoutBaker 재실행 필요) — [지우기]를 끈다");
        }

        /// <summary>엄격도 값 글 — 기본 보기면 낱말("보통"), 고급 보기면 숫자도("0.45 · 보통")(스펙 §3-4 — 숫자는 고급에서).</summary>
        void PaintThreshold(float threshold)
        {
            _shownThreshold = threshold;
            if (_sliderValue != null) _sliderValue.text = SpeakerThresholdModel.Display(threshold, SettingsViewFilter.Advanced);
        }

        /// <summary>'고급 설정 보기'가 바뀌었다 — 엄격도 값 글을 그 보기의 꼴로 다시 그린다.</summary>
        void OnViewChanged(bool advanced) => PaintThreshold(_shownThreshold);

    }

    /// <summary>VoiceTabBaker가 구운 오브젝트 이름 — 베이커(에디터 전용)와 런타임의 경로 계약.</summary>
    static class VoiceCardNames
    {
        /// <summary>카드 오브젝트 이름.</summary>
        public const string Card = "SpeakerCard";
        /// <summary>라벨+버튼 행 템플릿.</summary>
        public const string RowTemplate = "RowTemplate";
        /// <summary>라벨+스크롤바+값 행 템플릿.</summary>
        public const string SliderTemplate = "SliderTemplate";
    }
}
