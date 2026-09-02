using System;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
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
    /// </summary>
    public sealed class VoiceTabController : MonoBehaviour
    {
        static AppSettings A => S.Active;

        // 스펙 부록 A — 고정 문장. 각 4~6초.
        static readonly string[] EnrollSentences =
        {
            "오늘 하루도 수고 많았어. 잠깐 쉬면서 같이 이야기하자.",
            "내일 아침 일곱 시에 알람을 맞춰 주고, 날씨도 알려 줄래?",
            "점심으로 뭘 먹을지 고민되네. 근처에 괜찮은 식당 있으면 추천해 줘.",
            "이번 주말에는 집 정리를 하고 나서 영화 한 편 보려고 해.",
            "요즘 들어 밤에 잠이 잘 안 와서 조금 피곤한 것 같아.",
        };
        const string CalibrateSentence = "지금 이 방에서 내 목소리가 잘 들리는지 확인하는 중이야.";
        const float MinSampleSeconds = 2.0f;
        const int SampleRate = 16000;

        Transform _card;
        RectTransform _rowTemplate, _sliderTemplate;
        BindingSet _bindings;
        ServerClient _server;
        UtteranceSampler _sampler;
        PageVisibilityRelay _relay;

        TMP_Text _status, _verdict, _sliderValue;
        Button _enrollBtn, _deleteBtn, _calibrateBtn;
        Binding<float> _sliderBinding;
        SampleSession _session;
        bool _busy;          // 등록 또는 보정 진행 중
        bool _calibrating;
        int _paintedVerdictVersion = -1;

        /// <param name="page">SettingPanel/ContentArea/Voice</param>
        public void Bind(Transform page, BindingSet bindings, ServerClient server, UtteranceSampler sampler)
        {
            _bindings = bindings; _server = server; _sampler = sampler;
            _card = page != null ? page.Find("Viewport/Content/" + VoiceCardNames.Card) : null;
            _rowTemplate = _card != null ? _card.Find(VoiceCardNames.RowTemplate) as RectTransform : null;
            _sliderTemplate = _card != null ? _card.Find(VoiceCardNames.SliderTemplate) as RectTransform : null;
            if (_card == null || _rowTemplate == null || _sliderTemplate == null || _bindings == null || _server == null || _sampler == null)
            {
                Debug.LogError("[VoiceTab] 카드 구성 결손(VoiceTabBaker 재실행 필요) — 배선 생략 "
                               + $"(Card {_card != null}, Row {_rowTemplate != null}, Slider {_sliderTemplate != null}, Server {_server != null}, Sampler {_sampler != null})");
                return;
            }
            BuildRows();
            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            PaintVerdict();
            PaintStatus(null);
        }

        void OnDestroy()
        {
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            // 파괴 경로에선 EndBusy(서버 왕복 포함)를 태우지 않는다 — 마이크만 확실히 끊고 나간다.
            _busy = false; _session = null; _calibrating = false;
            if (_sampler != null) _sampler.Cancel();
        }

        void Update()
        {
            if (_relay == null || !_relay.IsVisible) return;
            if (_paintedVerdictVersion != RS.SpeakerVerdictVersion) PaintVerdict();
        }

        void OnVisibility(bool visible)
        {
            if (visible) RefreshStatus();
            else CancelFlow();
        }

        // ── 행 ───────────────────────────────────────────────────────────────
        void BuildRows()
        {
            TemplateRowFactory.Header(_rowTemplate, _card, "내 목소리만 듣기");
            _status = TemplateRowFactory.Note(_rowTemplate, _card, "서버 연결 필요");
            _enrollBtn = TemplateRowFactory.Row(_rowTemplate, _card, "내 목소리 등록 — 문장 5개 읽기", "등록", OnEnrollClicked);
            _deleteBtn = TemplateRowFactory.Row(_rowTemplate, _card, "등록 삭제 — 모든 목소리에 반응", "삭제", OnDeleteClicked);
            var (bar, value) = TemplateRowFactory.Slider(_sliderTemplate, _card, "엄격도");
            _sliderValue = value;
            if (bar != null)
                _sliderBinding = _bindings.Add(new ScrollbarWidget(bar),
                    () => SpeakerThresholdModel.ToSlider(A.voice.speakerThreshold),
                    v => A.voice.speakerThreshold = SpeakerThresholdModel.FromSlider(v),
                    v => { if (_sliderValue != null) _sliderValue.text = SpeakerThresholdModel.Display(SpeakerThresholdModel.FromSlider(v)); });
            _calibrateBtn = TemplateRowFactory.Row(_rowTemplate, _card, "자동 보정 — 지금 환경에서 한 문장 읽기", "보정", OnCalibrateClicked);
            _verdict = TemplateRowFactory.Note(_rowTemplate, _card, "최근 판정: —");
            TemplateRowFactory.Note(_rowTemplate, _card,
                "등록하면 등록한 목소리만 인식하고 다른 목소리는 상태등만 잠깐 주황색으로 켜진 뒤 무시됩니다. "
                + "엄격도가 높을수록 타인을 잘 거르지만 내 목소리도 가끔 놓칠 수 있어요. 마이크·방이 바뀌면 자동 보정을 눌러 주세요.");
        }

        // ── 상태 ─────────────────────────────────────────────────────────────
        void RefreshStatus()
        {
            if (_server == null) return;
            _server.RequestAsrStatus(s => { SpeakerStatusCache.Apply(s); PaintStatus(s); });
        }

        void PaintStatus(AsrStatusResponse s)
        {
            if (_busy) return;   // 진행 중 문구는 흐름이 관리한다
            string text;
            bool ready = s != null && s.speaker_ready;
            if (s == null) text = "서버 연결 필요";
            else if (!ready) text = "화자 모델 미설치 — 서버 관리 화면의 라이브러리 탭에서 '화자 인식 모델'을 받아 주세요";
            else if (s.speaker_stale) text = "재등록 필요 — 서버 화자 모델이 바뀌었습니다";
            else if (s.speaker_enrolled) text = "등록됨 — 등록한 목소리만 인식합니다";
            else text = "미등록 — 모든 목소리에 반응합니다";
            SetStatus(text);
            SetButtons(enroll: ready, delete: s != null && (s.speaker_enrolled || s.speaker_stale), calibrate: s != null && s.speaker_enrolled && ready);
        }

        void SetButtons(bool enroll, bool delete, bool calibrate)
        {
            if (_enrollBtn != null) _enrollBtn.interactable = enroll;
            if (_deleteBtn != null) _deleteBtn.interactable = delete;
            if (_calibrateBtn != null) _calibrateBtn.interactable = calibrate;
        }

        void SetStatus(string text) { if (_status != null) _status.text = text; }

        static void SetButtonLabel(Button b, string text)
        {
            var l = b != null ? b.GetComponentInChildren<TMP_Text>(true) : null;
            if (l != null) l.text = text;
        }

        void PaintVerdict()
        {
            _paintedVerdictVersion = RS.SpeakerVerdictVersion;
            if (_verdict == null) return;
            float sim = RS.LastSpeakerSimilarity;
            _verdict.text = !SpeakerVerdict.IsJudged(sim) ? "최근 판정: —"
                : $"최근 판정: 유사도 {sim:0.00} · {(RS.LastSpeakerAccepted ? "통과" : "무시됨")}";
        }

        // ── 등록 흐름 ────────────────────────────────────────────────────────
        void OnEnrollClicked()
        {
            if (_busy) { CancelFlow(); return; }
            _session = new SampleSession(EnrollSentences, MinSampleSeconds, SampleRate);
            _calibrating = false;
            BeginBusy();
            PromptSentence();
            Record(OnEnrollSample);
        }

        void PromptSentence(string prefix = "")
            => SetStatus($"{prefix}녹음 중 {_session.Progress} — 다음 문장을 읽어 주세요:\n“{_session.CurrentSentence}”");

        void OnEnrollSample(float[] audio)
        {
            if (_session == null || !_busy) return;
            switch (_session.Accept(audio))
            {
                case SampleAccept.TooShort:
                    PromptSentence("조금 더 길게 읽어 주세요. ");
                    Record(OnEnrollSample);
                    break;
                case SampleAccept.Next:
                    PromptSentence();
                    Record(OnEnrollSample);
                    break;
                case SampleAccept.Complete:
                    SetStatus("등록 중… 서버에 샘플을 보내고 있습니다");
                    var wavs = _session.Samples.Select(a => WavEncoder.Encode(a, SampleRate)).ToList();
                    _server.RequestSpeakerEnroll(wavs, OnEnrollResponse);
                    break;
            }
        }

        void OnEnrollResponse(SpeakerEnrollResponse r)
        {
            if (_session == null || !_busy) return;
            if (r == null) { EndBusy("등록 실패 — 서버 응답 없음"); return; }
            if (r.ok)
            {
                ApplySuggested(r.suggested_threshold);
                EndBusy($"등록 완료 — 추천 엄격도 {r.suggested_threshold:0.00} 적용");
                return;
            }
            if ((r.code == "inconsistent" || r.code == "too_short" || r.code == "bad_format") && r.index >= 0 && r.index < _session.Count)
            {
                _session.Retry(r.index);
                PromptSentence($"{r.index + 1}번 문장이 잘 들리지 않았어요. ");
                Record(OnEnrollSample);
                return;
            }
            EndBusy(r.code == "speaker_error"
                ? "등록 실패 — 서버 화자 모델 미설치(라이브러리 탭에서 다운로드)"
                : $"등록 실패 ({r.code})");
        }

        // ── 보정 흐름 ────────────────────────────────────────────────────────
        void OnCalibrateClicked()
        {
            if (_busy) { CancelFlow(); return; }
            _calibrating = true;
            BeginBusy();
            SetStatus($"보정 녹음 중 — 다음 문장을 읽어 주세요:\n“{CalibrateSentence}”");
            Record(OnCalibrateSample);
        }

        void OnCalibrateSample(float[] audio)
        {
            if (!_busy || !_calibrating) return;
            if (audio == null || audio.Length < MinSampleSeconds * SampleRate)
            {
                SetStatus($"조금 더 길게 읽어 주세요:\n“{CalibrateSentence}”");
                Record(OnCalibrateSample);
                return;
            }
            SetStatus("보정 중… 서버에서 유사도를 재고 있습니다");
            _server.RequestSpeakerCalibrate(WavEncoder.Encode(audio, SampleRate), r =>
            {
                if (!_busy || !_calibrating) return;
                if (r == null) { EndBusy("보정 실패 — 서버 응답 없음"); return; }
                if (!r.ok) { EndBusy($"보정 실패 ({r.code})"); return; }
                ApplySuggested(r.suggested_threshold);
                EndBusy($"보정 완료 — 유사도 {r.similarity:0.00} · 엄격도 {r.suggested_threshold:0.00} 적용");
            });
        }

        // ── 삭제 ─────────────────────────────────────────────────────────────
        void OnDeleteClicked()
        {
            if (_busy) return;
            SetButtons(false, false, false);
            _server.RequestSpeakerDelete(ok =>
            {
                if (!ok) SetStatus("삭제 실패 — 서버 연결을 확인해 주세요");
                else RS.SpeakerEnrolled = false;   // 마이크가 재시작되지 않아도 다음 발화부터 임계값을 싣지 않도록 즉시 반영
                RS.LastSpeakerSimilarity = SpeakerVerdict.NotJudged; RS.SpeakerVerdictVersion++;
                RefreshStatus();
            });
        }

        // ── 공통 ─────────────────────────────────────────────────────────────
        void Record(Action<float[]> onSample)
        {
            if (_sampler == null) { EndBusy("녹음 시작 실패 — 녹음기 없음"); return; }
            string device = S.Current != null ? S.Current.voice.micDevice : "default";
            _sampler.Begin(device, onSample, err => EndBusy("녹음 시작 실패 — " + err));
        }

        void BeginBusy()
        {
            _busy = true;
            SetButtons(false, false, false);
            var active = _calibrating ? _calibrateBtn : _enrollBtn;
            if (active != null) { active.interactable = true; SetButtonLabel(active, "취소"); }
        }

        void EndBusy(string statusText)
        {
            _busy = false; _session = null; _calibrating = false;
            if (_sampler != null) _sampler.Cancel();
            SetButtonLabel(_enrollBtn, "등록"); SetButtonLabel(_calibrateBtn, "보정");
            SetStatus(statusText);
            if (_server == null) return;
            _server.RequestAsrStatus(s =>
            {
                SpeakerStatusCache.Apply(s);
                // 완료 문구는 남기고 버튼 상태만 갱신
                bool ready = s != null && s.speaker_ready;
                SetButtons(enroll: ready, delete: s != null && (s.speaker_enrolled || s.speaker_stale), calibrate: s != null && s.speaker_enrolled && ready);
            });
        }

        void CancelFlow()
        {
            if (!_busy) return;
            EndBusy("취소됨");
        }

        /// <summary>서버 추천 엄격도 — 즉시 저장(확인/취소와 무관) + 슬라이더 되감기.</summary>
        void ApplySuggested(float t)
        {
            t = SpeakerThresholdModel.Clamp(t);
            S.EnsureInitialized();
            S.Current.voice.speakerThreshold = t;
            if (A != S.Current) A.voice.speakerThreshold = t;
            S.Save();
            _sliderBinding?.LoadFromSource();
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
