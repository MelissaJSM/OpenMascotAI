// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/VoiceTabController.Flow.cs — VoiceTabController의 등록·보정·삭제 흐름 조각(partial)
// 버튼 클릭 → UtteranceSampler 녹음 → 서버 왕복(RequestSpeakerEnroll/Calibrate/Delete) → EndBusy. 흐름 세대 토큰(_flow)으로 늦은 콜백을 버린다.
// EN: VoiceTabController partial for the enroll/calibrate/delete flows — records via UtteranceSampler, round-trips
//     the server, and discards stale callbacks using the _flow generation token.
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
                    SetStatus(Loc.T("등록 중… 서버에 샘플을 보내고 있습니다"));
                    var wavs = _session.Samples.Select(a => WavEncoder.Encode(a, SampleRate)).ToList();
                    int flow = _flow;
                    _server.RequestSpeakerEnroll(wavs, r => { if (flow == _flow) OnEnrollResponse(r); });
                    break;
            }
        }

        /// <summary>등록 응답 — 성공이면 추천 엄격도 적용, inconsistent/too_short는 해당 문장만 재녹음(문장당 MaxRetriesPerSentence까지), 그 외는 실패 문구로 종료.</summary>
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
        /// <summary>[삭제] — 서버 등록을 지우고 RuntimeState·판정 표시·상태 문구를 즉시 갱신한다.</summary>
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

        /// <summary>흐름 시작 공통 — 세대 증가·파형 표시·버튼 잠금, 시작한 버튼만 "취소"로 남긴다.</summary>
        void BeginBusy()
        {
            _flow++;
            _busy = true;
            ShowWave(true);
            SetButtons(false, false, false);
            var active = _calibrating ? _calibrateBtn : _enrollBtn;
            if (active != null) { active.interactable = true; SetButtonLabel(active, Loc.T("취소")); }
        }

        /// <summary>흐름 종료 공통 — 세대 증가·상태 초기화·녹음 취소·문구 표시 후 /asr/status를 다시 읽어 버튼을 정한다. 취소·실패·완료 모두 이 경로.</summary>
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
}
