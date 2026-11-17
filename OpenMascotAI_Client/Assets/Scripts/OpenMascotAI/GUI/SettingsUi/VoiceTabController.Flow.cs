// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/VoiceTabController.Flow.cs — VoiceTabController의 등록·보정·삭제 흐름 조각(partial)
// 버튼 클릭 → UtteranceSampler 녹음 → 서버 왕복(RequestSpeakerEnroll/Calibrate/Delete) → EndBusy. 흐름 세대 토큰(_flow)으로 늦은 콜백을 버린다.
// 등록 지우기는 확인 카드의 [등록 지우기]에서만 지우고, 지우지 못하면 실패 글과 마지막 판정을 남긴다(캐릭터 앱 C6 — C4b 검토 후속 M2).
// 결과 문구는 Settings/SoundMicText — 무슨 일인지 + 할 일, 서버가 준 실패 코드는 상태 줄 아래 '▸ 자세히'로, 엄격도 숫자는 고급 보기에서만(캐릭터 앱 C4b).
// EN: VoiceTabController partial for the enroll/calibrate/delete flows — records via UtteranceSampler, round-trips
//     the server, and discards stale callbacks using the _flow generation token. Result copy comes from SoundMicText.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Intro;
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
    // VoiceTabController — 등록·보정·삭제 흐름 + 공통 녹음 헬퍼 (VoiceTabController.cs 분할)
    public sealed partial class VoiceTabController
    {
        // ── 등록 흐름 ────────────────────────────────────────────────────────
        /// <summary>[등록]/[취소] — 진행 중이면 취소, 아니면 5문장 세션을 시작해 첫 문장을 녹음한다.</summary>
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

        /// <summary>현재 문장 안내 문구(진행도 포함) — prefix는 "조금 더 길게" 같은 앞말.</summary>
        void PromptSentence(string prefix = "")
            => SetStatus(prefix + Loc.F("녹음 중 {0} — 다음 문장을 읽어 주세요:\n“{1}”", _session.Progress, _session.CurrentSentence));

        /// <summary>문장 하나 녹음 완료 콜백 — 짧으면 재녹음, 다음 문장이 있으면 계속, 다 모이면 WAV로 인코딩해 서버에 등록 요청.</summary>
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
                    SetStatus(SoundMicText.Enrolling);
                    var wavs = _session.Samples.Select(a => WavEncoder.Encode(a, SampleRate)).ToList();
                    int flow = _flow;
                    _server.RequestSpeakerEnroll(wavs, r => { if (flow == _flow) OnEnrollResponse(r); });
                    break;
            }
        }

        /// <summary>등록 응답 — 성공이면 추천 엄격도 적용, inconsistent/too_short는 해당 문장만 재녹음(문장당 MaxRetriesPerSentence까지), 그 외는 실패 문구(+ 코드 '▸ 자세히')로 종료.</summary>
        void OnEnrollResponse(SpeakerEnrollResponse r)
        {
            if (_session == null || !_busy) return;
            if (r == null) { EndBusy(SoundMicText.EnrollNoResponse); return; }
            if (r.ok)
            {
                bool saved = ApplySuggested(r.suggested_threshold);
                ClearVerdict();   // 새 등록 기준 — 지난 판정 표시를 지운다
                EndBusy(SoundMicText.EnrollDone(r.suggested_threshold, SettingsViewFilter.Advanced) + (saved ? "" : SoundMicText.SaveFailedSuffix));
                return;
            }
            // bad_format은 다시 읽어도 같은 결과다(포맷·샘플레이트 문제) — 재녹음시키지 않는다.
            if (r.code == SoundMicText.CodeBadFormat) { EndBusy(SoundMicText.EnrollFailed(r.code, PanelScreens.SpeakerModel, PanelScreens.Downloads)); return; }
            if ((r.code == "inconsistent" || r.code == "too_short") && r.index >= 0 && r.index < _session.Count)
            {
                if (_retries != null && _retries[r.index] >= MaxRetriesPerSentence)
                {
                    EndBusy(SoundMicText.RetryLimit(r.index + 1));
                    return;
                }
                if (_retries != null) _retries[r.index]++;
                _session.Retry(r.index);
                PromptSentence(Loc.F("{0}번 문장이 잘 들리지 않았어요. ", r.index + 1));
                Record(OnEnrollSample);
                return;
            }
            EndBusy(SoundMicText.EnrollFailed(r.code, PanelScreens.SpeakerModel, PanelScreens.Downloads));   // speaker_error = 서버에 모델 없음 — 받을 곳
        }

        // ── 보정 흐름 ────────────────────────────────────────────────────────
        /// <summary>[보정]/[취소] — 진행 중이면 취소, 아니면 고정 문장 한 개 녹음을 시작한다.</summary>
        void OnCalibrateClicked()
        {
            if (_busy) { CancelFlow(); return; }
            _calibrating = true;
            BeginBusy();
            SetStatus(Loc.F("보정 녹음 중 — 다음 문장을 읽어 주세요:\n“{0}”", CalibrateSentence));
            Record(OnCalibrateSample);
        }

        /// <summary>보정 녹음 완료 콜백 — 길이 검사 후 서버에 유사도 측정을 요청하고 추천 엄격도를 적용한다.</summary>
        void OnCalibrateSample(float[] audio)
        {
            if (!_busy || !_calibrating) return;
            if (audio == null || audio.Length < MinSampleSeconds * SampleRate)
            {
                SetStatus(Loc.F("조금 더 길게 읽어 주세요:\n“{0}”", CalibrateSentence));
                Record(OnCalibrateSample);
                return;
            }
            SetStatus(SoundMicText.Calibrating);
            int flow = _flow;
            _server.RequestSpeakerCalibrate(WavEncoder.Encode(audio, SampleRate), r =>
            {
                if (flow != _flow || !_busy || !_calibrating) return;
                if (r == null) { EndBusy(SoundMicText.CalibrateNoResponse); return; }
                // 실패 코드마다 할 일(모델 없음이면 받을 곳·등록 없음이면 먼저 등록·너무 짧으면 길게 다시 — C4b 검토 후속), 코드는 '▸ 자세히'
                if (!r.ok) { EndBusy(SoundMicText.CalibrateFailed(r.code, PanelScreens.SpeakerModel, PanelScreens.Downloads)); return; }
                bool saved = ApplySuggested(r.suggested_threshold);
                EndBusy(SoundMicText.CalibrateDone(r.similarity, r.suggested_threshold, SettingsViewFilter.Advanced)
                        + (saved ? "" : SoundMicText.SaveFailedSuffix));
            });
        }

        // ── 등록 지우기 ──────────────────────────────────────────────────────
        /// <summary>[지우기] — 바로 지우지 않고 그 줄 아래 확인 카드를 펼친다(스펙 2026-10-16 character-app-ui §9-2, 캐릭터 앱 C6). 지우는 것은 카드의 [등록 지우기].</summary>
        void OnDeleteClicked()
        {
            if (_busy) return;
            ShowDeleteConfirm();
        }

        /// <summary>등록 지우기 확인 카드를 펼친다(보이게 스크롤) — [지우기]와 무인 미리보기(-confirmpreview voice)가 부른다. 펼친 카드(카드가 없으면 null).</summary>
        public GameObject ShowDeleteConfirm()
        {
            if (_deleteConfirm == null) return null;
            OpenMascotAI.GUI.Widgets.InlineConfirmCard.Show(_deleteConfirm);
            return _deleteConfirm;
        }

        /// <summary>
        /// 확인 카드 [등록 지우기] — 서버 등록을 지운다. 지웠으면 RuntimeState·판정 표시·상태 문구를 바로 갱신하고, 지우지 못했으면 실패 글을 남기고 마지막 판정도 그대로
        /// 둔다 — 지운 것이 없다(C4b 검토 후속 M2: 전에는 상태 재조회가 실패 글을 곧바로 '등록됨'으로 덮고 판정 줄까지 지웠다). 그때는 버튼만 서버 상태로 되돌린다.
        /// </summary>
        void DeleteEnrollmentNow()
        {
            if (_busy || _server == null) return;
            SetButtons(false, false, false);
            _server.RequestSpeakerDelete(ok =>
            {
                if (!ok)
                {
                    SetStatus(SoundMicText.DeleteFailed);
                    RefreshButtons();
                    return;
                }
                RS.SpeakerEnrolled = false;   // 마이크가 재시작되지 않아도 다음 발화부터 임계값을 싣지 않도록 즉시 반영
                ClearVerdict();
                RefreshStatus();
            });
        }

        // ── 공통 ─────────────────────────────────────────────────────────────
        /// <summary>발화 하나를 받는다. 콜백은 시작 시점의 흐름 토큰으로 걸러 — 취소·재시작 뒤 늦게 온 것은 버린다.</summary>
        void Record(Action<float[]> onSample)
        {
            if (_sampler == null) { EndBusy(SoundMicText.RecorderUnavailable); return; }
            // 설정 창에서 방금 고른(아직 [확인] 전인) 마이크로 녹음한다 — 마이크 드롭다운은 편집 사본(Draft)만 바꾸므로 저장값(Current)을 읽으면
            // 화면에 고른 장치가 아니라 저장돼 있던 장치로 등록·보정했다(점검 2026-11-17 K-9). A = Draft가 있으면 Draft, 없으면 Current.
            string device = A != null ? A.voice.micDevice : "default";
            int flow = _flow;
            _sampler.Begin(device,
                audio => { if (flow == _flow) onSample(audio); },
                // 샘플러 문구를 그대로 쓴다 — 무발화 타임아웃처럼 "시작 실패"가 아닌 사유도 이 콜백으로 온다.
                err => { if (flow == _flow) EndBusy(err); });
        }

        /// <summary>
        /// 흐름 시작 공통 — 세대 증가·파형 표시·버튼 잠금, 시작한 버튼만 "취소"로 남긴다. 그 버튼의 지금 이름('등록'·'재등록'·'보정')을 먼저 기억한다 — 멈추면
        /// 상태 줄이 그 이름을 부른다(SoundMicText.Canceled, 캐릭터 앱 C10 — C9 검토 후속).
        /// </summary>
        void BeginBusy()
        {
            _flow++;
            _busy = true;
            _flowLabel = SpeakerCardButtons.FlowLabel(_calibrating, _enrollLabel);
            ShowWave(true);
            SetButtons(false, false, false);
            var active = _calibrating ? _calibrateBtn : _enrollBtn;
            if (active != null) { active.interactable = true; SetButtonLabel(active, Loc.T("취소")); }
        }

        /// <summary>실패로 끝낸다 — 글과 '▸ 자세히'(서버가 준 코드)를 함께.</summary>
        void EndBusy(SpeakerFlowNotice notice) => EndBusy(notice.Text, notice.Detail);

        /// <summary>흐름 종료 공통 — 세대 증가·상태 초기화·녹음 취소·문구(와 '▸ 자세히') 표시 후 /asr/status를 다시 읽어 버튼을 정한다. 취소·실패·완료 모두 이 경로.</summary>
        void EndBusy(string statusText, string detail = "")
        {
            _flow++;
            _busy = false; _session = null; _retries = null; _calibrating = false;
            ShowWave(false);
            if (_sampler != null) _sampler.Cancel();
            // 버튼은 아래 재조회 응답이 정한다(등록 성공 직후엔 "등록 완료"로 잠긴다) — 응답 전까지 셋 다 닫아 "취소" 문구로 새 흐름이 시작되는 틈을 없앤다.
            SetButtons(false, false, false);
            SetButtonLabel(_enrollBtn, SpeakerCardButtons.LabelEnroll); SetButtonLabel(_calibrateBtn, SpeakerCardButtons.LabelCalibrate);
            SetStatus(statusText, detail);
            if (_server == null) return;
            _server.RequestAsrStatus(s =>
            {
                if (_busy) return;   // 그 사이 새 흐름이 시작됐다면 버튼은 그쪽 것이다
                SpeakerStatusCache.Apply(s);
                SetButtonsFrom(s);   // 완료 문구는 남기고 버튼 상태·문구만 갱신
            });
        }

        /// <summary>
        /// 진행 중인 등록·보정을 즉시 접는다(멱등). 설정창 닫기 직전·탭 전환에서 불린다. 상태 줄은 문장으로(SoundMicText.Canceled — 옛 "취소됨", 캐릭터 앱 C9) —
        /// 다시 누를 버튼은 그 흐름을 시작한 버튼의 이름(BeginBusy가 기억한 _flowLabel — 캐릭터 앱 C10).
        /// </summary>
        public void CancelFlow()
        {
            if (!_busy) return;
            EndBusy(SoundMicText.Canceled(_flowLabel));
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
}
