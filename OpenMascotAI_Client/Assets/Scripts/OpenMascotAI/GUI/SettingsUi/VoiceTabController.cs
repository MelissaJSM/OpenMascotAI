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
    public sealed class VoiceTabController : MonoBehaviour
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

        // ── 파형 ─────────────────────────────────────────────────────────────
        /// <summary>
        /// 파형 행 — 템플릿 행을 복제해 버튼을 떼고, 남은 라벨은 레벨 텍스트로 재활용,
        /// 그 왼쪽에 RawImage 하나를 얹는다(씬 재베이크 없이 런타임 조립).
        /// 녹음 중에만 보이며, 마이크가 죽었으면 막대가 평평해지고 레벨은 −60 dB("무음")에 붙는다.
        /// </summary>
        void BuildWaveRow()
        {
            _waveRow = TemplateRowFactory.Blank(_rowTemplate, _card, "Waveform", WaveRowHeight);
            if (_waveRow == null) return;

            _waveLevel = TemplateRowFactory.LabelOf(_waveRow);
            if (_waveLevel != null)
            {
                _waveLevel.text = ""; _waveLevel.color = UiTheme.TextSecondary; _waveLevel.fontSize = UiTheme.FontMedium;
                _waveLevel.fontStyle = FontStyles.Normal;
                _waveLevel.alignment = TextAlignmentOptions.MidlineRight;
                _waveLevel.textWrappingMode = TextWrappingModes.NoWrap;
                _waveLevel.overflowMode = TextOverflowModes.Overflow;
                _waveLevel.raycastTarget = false;
                var lrt = (RectTransform)_waveLevel.transform;
                lrt.anchorMin = new Vector2(1f, 0.5f); lrt.anchorMax = new Vector2(1f, 0.5f); lrt.pivot = new Vector2(1f, 0.5f);
                lrt.sizeDelta = new Vector2(LevelWidth, 34f);
                lrt.anchoredPosition = new Vector2(-RowInset, 0f);
            }

            var go = new GameObject("Wave", typeof(RectTransform), typeof(RawImage));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_waveRow, false);
            rt.anchorMin = new Vector2(0f, 0.5f); rt.anchorMax = new Vector2(1f, 0.5f); rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(RowInset, -WaveHeight / 2f);
            rt.offsetMax = new Vector2(-(RowInset + LevelWidth + LevelGap), WaveHeight / 2f);

            _waveTex = new Texture2D(WaveWidth, WaveHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            };
            _wavePixels = new Color32[WaveWidth * WaveHeight];
            var img = go.GetComponent<RawImage>();
            img.texture = _waveTex; img.color = Color.white; img.raycastTarget = false;
            ClearWave();
            _waveRow.gameObject.SetActive(false);
        }

        /// <summary>파형 행 표시/숨김 — 켤 때는 링과 픽셀을 비워 지난 녹음이 남지 않게 한다.</summary>
        void ShowWave(bool on)
        {
            if (_waveRow == null) return;
            if (on) { _strip.Clear(); ClearWave(); if (_waveLevel != null) _waveLevel.text = Loc.T("무음"); }
            _waveRow.gameObject.SetActive(on);
        }

        /// <summary>샘플러가 오디오 블록마다 부른다(메인 스레드).</summary>
        void OnLevel(float rms, bool speaking) => _strip.Push(rms, speaking);

        void ClearWave()
        {
            if (_wavePixels == null || _waveTex == null) return;
            Color32 bg = UiTheme.Background;
            for (int i = 0; i < _wavePixels.Length; i++) _wavePixels[i] = bg;
            _waveTex.SetPixels32(_wavePixels);
            _waveTex.Apply(false);
        }

        /// <summary>링 최근 구간을 256열로 리샘플해 중앙 기준 막대로 칠한다. 프레임당 1회(256×40).</summary>
        void DrawWave()
        {
            if (_wavePixels == null || _waveTex == null) return;
            Color32 bg = UiTheme.Background, accent = UiTheme.Accent, idle = UiTheme.TextSecondary;
            for (int i = 0; i < _wavePixels.Length; i++) _wavePixels[i] = bg;

            int count = _strip.Count;
            const int mid = WaveHeight / 2;
            for (int x = 0; x < WaveWidth && count > 0; x++)
            {
                // 왼쪽이 오래된 칸, 오른쪽이 최신 — 새 블록이 쌓일수록 그림이 오른쪽으로 흘러간다
                int idx = (int)((long)x * count / WaveWidth);
                if (idx >= count) idx = count - 1;
                int half = Mathf.Max(1, Mathf.RoundToInt(_strip.Amplitude(idx) * mid));
                Color32 c = _strip.Speaking(idx) ? accent : idle;
                int y0 = Mathf.Max(0, mid - half), y1 = Mathf.Min(WaveHeight - 1, mid + half - 1);
                for (int y = y0; y <= y1; y++) _wavePixels[y * WaveWidth + x] = c;
            }
            _waveTex.SetPixels32(_wavePixels);
            _waveTex.Apply(false);

            if (_waveLevel == null) return;
            float db = _strip.LatestDb;
            _waveLevel.text = db <= WaveformStrip.MinDb ? Loc.T("무음") : $"{db:0} dB";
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
            if (s == null) text = Loc.T("서버 연결 필요");
            else if (!s.speaker_ready) text = Loc.T("화자 모델 미설치 — 서버 관리 화면의 라이브러리 탭에서 '화자 인식 모델'을 받아 주세요");
            else if (s.speaker_stale) text = Loc.T("재등록 필요 — 서버 화자 모델이 바뀌었습니다");
            else if (s.speaker_enrolled) text = Loc.T("등록됨 — 등록한 목소리만 인식합니다");
            else text = Loc.T("미등록 — 모든 목소리에 반응합니다");
            SetStatus(text);
            SetButtonsFrom(s);
        }

        /// <summary>
        /// 서버 상태 하나로 세 버튼의 조작 가능 여부와 등록 버튼 문구를 정한다 — 상태 갱신과 흐름 종료가 같은 규칙(SpeakerCardButtons)을 쓴다.
        /// 등록됨이면 등록 버튼은 "등록 완료"로 잠긴다(스펙 §4-2) — 다시 등록하려면 삭제부터.
        /// </summary>
        void SetButtonsFrom(AsrStatusResponse s)
        {
            var b = SpeakerCardButtons.Derive(s == null ? (SpeakerCardButtons.Status?)null
                : new SpeakerCardButtons.Status(s.speaker_ready, s.speaker_enrolled, s.speaker_stale));
            SetButtons(b.Enroll, b.Delete, b.Calibrate);
            SetButtonLabel(_enrollBtn, b.EnrollLabel);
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
            _verdict.text = !SpeakerVerdict.IsJudged(sim) ? Loc.T("최근 판정: —")
                : Loc.F("최근 판정: 유사도 {0:0.00} · {1}", sim, RS.LastSpeakerAccepted ? Loc.T("통과") : Loc.T("무시됨"));
        }

        /// <summary>등록·삭제로 서버 기준이 바뀌면 지난 판정은 의미가 없다 — 표시를 "판정 없음"으로 되돌린다.</summary>
        static void ClearVerdict()
        {
            RS.LastSpeakerSimilarity = SpeakerVerdict.NotJudged;
            RS.SpeakerVerdictVersion++;
        }

        // ── 등록 흐름 ────────────────────────────────────────────────────────
        void OnEnrollClicked()
        {
            if (_busy) { CancelFlow(); return; }
            _session = new SampleSession(EnrollSentences, MinSampleSeconds, SampleRate);
            _retries = new int[EnrollSentences.Length];
            _calibrating = false;
            BeginBusy();
            PromptSentence();
            Record(OnEnrollSample);
        }

        void PromptSentence(string prefix = "")
            => SetStatus(prefix + Loc.F("녹음 중 {0} — 다음 문장을 읽어 주세요:\n“{1}”", _session.Progress, _session.CurrentSentence));

        void OnEnrollSample(float[] audio)
        {
            if (_session == null || !_busy) return;
            switch (_session.Accept(audio))
            {
                case SampleAccept.TooShort:
                    PromptSentence(Loc.T("조금 더 길게 읽어 주세요. "));
                    Record(OnEnrollSample);
                    break;
                case SampleAccept.Next:
                    PromptSentence();
                    Record(OnEnrollSample);
                    break;
                case SampleAccept.Complete:
                    SetStatus(Loc.T("등록 중… 서버에 샘플을 보내고 있습니다"));
                    var wavs = _session.Samples.Select(a => WavEncoder.Encode(a, SampleRate)).ToList();
                    int flow = _flow;
                    _server.RequestSpeakerEnroll(wavs, r => { if (flow == _flow) OnEnrollResponse(r); });
                    break;
            }
        }

        void OnEnrollResponse(SpeakerEnrollResponse r)
        {
            if (_session == null || !_busy) return;
            if (r == null) { EndBusy(Loc.T("등록 실패 — 서버 응답 없음")); return; }
            if (r.ok)
            {
                bool saved = ApplySuggested(r.suggested_threshold);
                ClearVerdict();   // 새 등록 기준 — 지난 판정 표시를 지운다
                EndBusy(Loc.F("등록 완료 — 추천 엄격도 {0:0.00} 적용", r.suggested_threshold) + (saved ? "" : Loc.T(SaveFailedSuffix)));
                return;
            }
            // bad_format은 다시 읽어도 같은 결과다(포맷·샘플레이트 문제) — 재녹음시키지 않는다.
            if (r.code == "bad_format") { EndBusy(Loc.T("등록 실패 (bad_format) — 사운드 탭의 마이크 확인")); return; }
            if ((r.code == "inconsistent" || r.code == "too_short") && r.index >= 0 && r.index < _session.Count)
            {
                if (_retries != null && _retries[r.index] >= MaxRetriesPerSentence)
                {
                    EndBusy(Loc.F("{0}번 문장을 두 번 다시 받았지만 실패 — 조용한 곳에서 다시 등록해 주세요", r.index + 1));
                    return;
                }
                if (_retries != null) _retries[r.index]++;
                _session.Retry(r.index);
                PromptSentence(Loc.F("{0}번 문장이 잘 들리지 않았어요. ", r.index + 1));
                Record(OnEnrollSample);
                return;
            }
            EndBusy(r.code == "speaker_error"
                ? Loc.T("등록 실패 — 서버 화자 모델 미설치(라이브러리 탭에서 다운로드)")
                : Loc.F("등록 실패 ({0})", r.code));
        }

        // ── 보정 흐름 ────────────────────────────────────────────────────────
        void OnCalibrateClicked()
        {
            if (_busy) { CancelFlow(); return; }
            _calibrating = true;
            BeginBusy();
            SetStatus(Loc.F("보정 녹음 중 — 다음 문장을 읽어 주세요:\n“{0}”", CalibrateSentence));
            Record(OnCalibrateSample);
        }

        void OnCalibrateSample(float[] audio)
        {
            if (!_busy || !_calibrating) return;
            if (audio == null || audio.Length < MinSampleSeconds * SampleRate)
            {
                SetStatus(Loc.F("조금 더 길게 읽어 주세요:\n“{0}”", CalibrateSentence));
                Record(OnCalibrateSample);
                return;
            }
            SetStatus(Loc.T("보정 중… 서버에서 유사도를 재고 있습니다"));
            int flow = _flow;
            _server.RequestSpeakerCalibrate(WavEncoder.Encode(audio, SampleRate), r =>
            {
                if (flow != _flow || !_busy || !_calibrating) return;
                if (r == null) { EndBusy(Loc.T("보정 실패 — 서버 응답 없음")); return; }
                if (!r.ok) { EndBusy(Loc.F("보정 실패 ({0})", r.code)); return; }
                bool saved = ApplySuggested(r.suggested_threshold);
                EndBusy(Loc.F("보정 완료 — 유사도 {0:0.00} · 엄격도 {1:0.00} 적용", r.similarity, r.suggested_threshold)
                        + (saved ? "" : Loc.T(SaveFailedSuffix)));
            });
        }

        // ── 삭제 ─────────────────────────────────────────────────────────────
        void OnDeleteClicked()
        {
            if (_busy) return;
            SetButtons(false, false, false);
            _server.RequestSpeakerDelete(ok =>
            {
                if (!ok) SetStatus(Loc.T("삭제 실패 — 서버 연결을 확인해 주세요"));
                else RS.SpeakerEnrolled = false;   // 마이크가 재시작되지 않아도 다음 발화부터 임계값을 싣지 않도록 즉시 반영
                ClearVerdict();
                RefreshStatus();
            });
        }

        // ── 공통 ─────────────────────────────────────────────────────────────
        /// <summary>발화 하나를 받는다. 콜백은 시작 시점의 흐름 토큰으로 걸러 — 취소·재시작 뒤 늦게 온 것은 버린다.</summary>
        void Record(Action<float[]> onSample)
        {
            if (_sampler == null) { EndBusy(Loc.T("녹음 시작 실패 — 녹음기 없음")); return; }
            string device = S.Current != null ? S.Current.voice.micDevice : "default";
            int flow = _flow;
            _sampler.Begin(device,
                audio => { if (flow == _flow) onSample(audio); },
                // 샘플러 문구를 그대로 쓴다 — 무발화 타임아웃처럼 "시작 실패"가 아닌 사유도 이 콜백으로 온다.
                err => { if (flow == _flow) EndBusy(err); });
        }

        void BeginBusy()
        {
            _flow++;
            _busy = true;
            ShowWave(true);
            SetButtons(false, false, false);
            var active = _calibrating ? _calibrateBtn : _enrollBtn;
            if (active != null) { active.interactable = true; SetButtonLabel(active, Loc.T("취소")); }
        }

        void EndBusy(string statusText)
        {
            _flow++;
            _busy = false; _session = null; _retries = null; _calibrating = false;
            ShowWave(false);
            if (_sampler != null) _sampler.Cancel();
            // 버튼은 아래 재조회 응답이 정한다(등록 성공 직후엔 "등록 완료"로 잠긴다) — 응답 전까지 셋 다 닫아 "취소" 문구로 새 흐름이 시작되는 틈을 없앤다.
            SetButtons(false, false, false);
            SetButtonLabel(_enrollBtn, SpeakerCardButtons.LabelEnroll); SetButtonLabel(_calibrateBtn, Loc.T("보정"));
            SetStatus(statusText);
            if (_server == null) return;
            _server.RequestAsrStatus(s =>
            {
                if (_busy) return;   // 그 사이 새 흐름이 시작됐다면 버튼은 그쪽 것이다
                SpeakerStatusCache.Apply(s);
                SetButtonsFrom(s);   // 완료 문구는 남기고 버튼 상태·문구만 갱신
            });
        }

        /// <summary>진행 중인 등록·보정을 즉시 접는다(멱등). 설정창 닫기 직전·탭 전환에서 불린다.</summary>
        public void CancelFlow()
        {
            if (!_busy) return;
            EndBusy(Loc.T("취소됨"));
        }

        /// <summary>서버 추천 엄격도 — 즉시 저장(확인/취소와 무관) + 슬라이더 되감기. 저장 성공 여부를 돌려준다.</summary>
        bool ApplySuggested(float t)
        {
            t = SpeakerThresholdModel.Clamp(t);
            S.EnsureInitialized();
            S.Current.voice.speakerThreshold = t;
            if (A != S.Current) A.voice.speakerThreshold = t;
            bool saved = S.Save();
            _sliderBinding?.LoadFromSource();
            return saved;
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
