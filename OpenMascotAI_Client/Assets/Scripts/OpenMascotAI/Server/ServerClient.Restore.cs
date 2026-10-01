// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Restore.cs
// ServerClient의 끊김 정리·복원 조각 — ① 끊긴 턴의 마이크 억제만 풀기(끊김·대기 회계 TTL 만료·미연결 전송, D26: 오류 말풍선은 닫지 않는다)
// ② 재접속 실패로 끈 마이크·리얼톡·생각 모드를 헬스 OK 뒤 되살리기(마이크는 서버 ASR 준비를 몇 번 기다린다) ③ "시작할 때 마지막 상태로 켜기"
// (D27/F6) — 사용자가 직접 켜고 끈 상태를 settings.misc에 기록해 두었다가 부팅 뒤 첫 헬스 OK 때 켠다. 판정은 Protocol.FeatureRestoreTracker.
// Transport 조각(ConnectLoop 실패 분기·CheckHealthAndLog·Close)과 트레이·자비스 토글(NoteUserToggle)이 부른다 — 메인 스레드.
// EN: Disconnect-cleanup and restore partial: releases only the mic suppression left by a dead turn (disconnect, ledger TTL,
//     send while offline) without closing the error bubble; restores mic / RealTalk / think mode after the next health OK
//     (mic waits for server ASR readiness); records user toggles for the "restore last state on startup" option.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 끊긴 턴 정리(D26)·재접속/시작 복원(D27) 부분(partial).</summary>
    public partial class ServerClient
    {
        // 재접속 실패로 끈 기능·시작 복원 대상(순수 판정)
        private readonly FeatureRestoreTracker _restore = new FeatureRestoreTracker();
        private Coroutine _micRestoreCo;     // 서버 ASR 준비를 기다리며 마이크를 켜는 코루틴(하나만)
        private int _micRestoreGen;          // 사용자가 마이크를 직접 만질 때마다 올린다 — 진행 중인 복원 재시도를 멈춘다
        private bool _healthOk;              // 이번 연결의 헬스체크가 끝났는가(끊기면 false) — 캡처 핫키 안내가 본다
        private bool _startupRestoreSeeded;  // "시작할 때 마지막 상태로 켜기" 시드는 이 ServerClient 수명에 한 번만

        /// <summary>연결돼 있고 이번 연결의 헬스체크까지 끝났는가 — 캡처 핫키가 "연결된 뒤에"와 "모델이 이미지를 못 본다"를 가른다(D28).</summary>
        public bool ServerReady => IsOpen && _healthOk;

        #region D26 — 끊긴 턴의 마이크 억제만 풀기

        /// <summary>
        /// 억제가 실제로 걸려 있고, 대기 중인 chat도, 재생 중인 턴·오디오도, 첨부 업로드도 없으면 마이크 억제만 푼다(ResumeListening) —
        /// 끊김·TTL 만료·미연결 전송이 부른다. 말풍선은 닫지 않는다: ResponseTextEnd(true)를 부르면 5초짜리 오류 안내("연결 끊김")가 바로 닫힌다.
        /// 억제가 안 걸려 있으면 부르지 않는다 — VoicePipeline.Resume의 쿨다운이 괜히 돌아 말 첫머리를 버린다.
        /// </summary>
        private void ReleaseMicSuppressionIfIdle(string why)
        {
            if (IsIntroScene()) return;
            var mic = GameManager.Instance != null ? GameManager.Instance.StreamingSampleMic : null;
            if (mic == null) return;
            if (!_ledger.ShouldReleaseMic(mic.IsListeningSuppressed, playing: _hasActiveAnswer || _audioWaitCo != null,
                                          uploading: _uploadChatCo != null)) return;
            try { mic.ResumeListening(); }
            catch (Exception e) { DebugLog.Verbose("[Mic] 억제 해제 실패: " + e.Message); return; }
            DebugLog.Verbose("[Mic] 끊긴 턴 정리 — 마이크 억제 해제 (" + why + ")");
        }

        /// <summary>
        /// 대기 회계 TTL 만료(서버가 종결 프레임을 끝내 안 보낸 chat) — 남은 대기·재생이 없으면 마이크 억제를 풀고 로딩 표정을 평상으로 되돌리고,
        /// 전송 때 띄운 "생각 중…" 말풍선이 그대로면 닫는다(C1).
        /// 전에는 조용히 지워 "상태등은 켜졌는데 말이 안 먹히고 로딩 표정이 남는" 상태가 다음 채팅까지 갔다.
        /// </summary>
        private void OnPendingTurnExpired()
        {
            if (IsIntroScene()) return;
            if (!_ledger.IdleForMic(playing: _hasActiveAnswer || _audioWaitCo != null, uploading: _uploadChatCo != null)) return;
            DebugLog.Verbose("[WS] chat 대기 회계 TTL 만료 — 종결 프레임 없이 끝난 턴 정리");
            SetLive2DIdle();
            CloseThinkingBubbleIfShown();
            ReleaseMicSuppressionIfIdle("ttl");
        }

        #endregion

        #region D27 — 재접속·시작 복원

        /// <summary>
        /// 사용자가 트레이·캐릭터 메뉴·자비스로 기능을 직접 켜거나 껐다(nowOn = 사용자가 원한 쪽) — 끊긴 동안 만진 것은 재접속 뒤 되살리지 않고
        /// (진행 중인 마이크 복원 재시도도 멈춘다), 마이크·리얼톡은 "시작할 때 마지막 상태로 켜기"용 마지막 상태로 기록한다.
        /// </summary>
        public void NoteUserToggle(RestorableFeature feature, bool nowOn)
        {
            _restore.UserToggled(feature);
            if (feature == RestorableFeature.Mic)
            {
                _micRestoreGen++;
                StopMicRestore();
            }
            RecordLastState(feature, nowOn);
        }

        /// <summary>
        /// 마지막 상태 기록 — 바뀌었을 때만 settings.misc에 쓰고 자동 저장(SaveAuto: 못 읽은 세션이면 건너뛴다). 옵션이 꺼져 있어도 기록해 둔다
        /// (나중에 켜도 그때의 실제 상태로 시작하게). 설정창 밖 기록이라 커밋 때 CarryOverExternalFields가 Draft로 이월한다.
        /// </summary>
        private void RecordLastState(RestorableFeature feature, bool on)
        {
            if (feature == RestorableFeature.Think) return;   // 생각 모드는 시작 복원 대상이 아니다
            S.EnsureInitialized();
            var misc = S.Current.misc;
            bool changed;
            if (feature == RestorableFeature.Mic) { changed = misc.lastMicOn != on; misc.lastMicOn = on; }
            else { changed = misc.lastRealTalkOn != on; misc.lastRealTalkOn = on; }
            if (changed) S.SaveAuto();
        }

        /// <summary>메인 씬 기동 — "시작할 때 마지막 상태로 켜기"가 켜져 있으면 저장된 마지막 마이크·리얼톡 상태를 복원 대상으로 채운다(첫 헬스 OK 때 켠다).</summary>
        private void SeedStartupRestore()
        {
            if (_startupRestoreSeeded) return;
            _startupRestoreSeeded = true;
            S.EnsureInitialized();
            var misc = S.Current.misc;
            if (!misc.restoreLastState) return;
            _restore.Seed(misc.lastMicOn, misc.lastRealTalkOn);
            if (misc.lastMicOn || misc.lastRealTalkOn)
                DebugLog.Verbose($"[Restore] 시작 복원 대기 — 마이크 {misc.lastMicOn}, 리얼톡 {misc.lastRealTalkOn} (헬스 OK 뒤 켠다)");
        }

        /// <summary>재접속 실패 분기가 기능을 끄기 직전 — 켜져 있던 것을 기억한다(여러 번 실패해도 앞서 기억한 것은 남는다).
        /// 창 때문에 멈춰 둔 마이크(MicHeldForWindow)도 켜진 것으로 센다 — 끊긴 동안 창을 닫으면 게이트의 재개가 서버 없이 실패해 지워진다.</summary>
        private void RememberFeaturesBeforeOff()
        {
            _restore.RememberBeforeOff(new FeatureState
            {
                MicRunning = _streamingSampleMic != null && _streamingSampleMic.IsRunning,
                MicHeldForWindow = _settingController != null && _settingController.MicHeldForWindow,
                RealTalkOn = RuntimeState.IsRealTalk,
                ThinkOn = RuntimeState.IsThink,
            });
        }

        /// <summary>
        /// 헬스 OK(모델 판정·버튼 활성화를 마친 뒤) — 기억해 둔 기능을 되살린다. 리얼톡은 소형 모델·잠금 중이면, 생각 모드는 모델에 없으면 건너뛴다.
        /// 마이크는 서버 ASR 준비를 확인하며 켠다(MicRestoreRoutine). 창(설정·로그·잠금) 때문에 멈춰 둔 마이크는 이미 켜진 것으로 본다.
        /// </summary>
        private void ApplyFeatureRestore(string modelName)
        {
            if (_settingController == null || _toggleManager == null || _streamingSampleMic == null) return;
            var now = new FeatureState
            {
                MicRunning = _streamingSampleMic.IsRunning,
                MicHeldForWindow = _settingController.MicHeldForWindow,
                RealTalkOn = RuntimeState.IsRealTalk,
                ThinkOn = RuntimeState.IsThink,
            };
            var ctx = new FeatureRestoreContext
            {
                ImagesSupported = ServerModelRules.SupportsImages(modelName),
                ThinkSupported = ServerModelRules.SupportsThink(modelName),
                Locked = S.Current != null && S.Current.locking.lockingOn,
                MicOn = now.MicOn,   // 창 때문에 멈춰 둔 마이크는 창이 닫히면 게이트가 다시 켠다 — 이미 켜진 것으로 본다
                RealTalkOn = now.RealTalkOn,
                ThinkOn = now.ThinkOn,
            };
            var plan = _restore.Consume(ctx);
            if (!plan.Any) return;
            DebugLog.Verbose($"[Restore] 헬스 OK 뒤 복원 — 마이크 {plan.Mic}, 리얼톡 {plan.RealTalk}, 생각 모드 {plan.Think}");
            if (plan.Think) _toggleManager.IsThink();
            if (plan.RealTalk) _settingController.OnClickRealTalk();
            if (plan.Mic)
            {
                StopMicRestore();
                _micRestoreCo = StartCoroutine(MicRestoreRoutine(_micRestoreGen));
            }
        }

        /// <summary>진행 중인 마이크 복원 재시도를 멈춘다.</summary>
        private void StopMicRestore()
        {
            if (_micRestoreCo == null) return;
            StopCoroutine(_micRestoreCo);
            _micRestoreCo = null;
        }

        /// <summary>
        /// 마이크 복원 — 서버 /asr/status를 조용히 확인해 준비됐으면 켜고(SettingController.RequestMicOn: 창이 열려 있으면 닫힐 때 켜지게 맡긴다),
        /// 준비 전이면 MicRetryIntervalSec 간격으로 MicRetryAttempts번까지 다시 본다. 끝내 준비되지 않으면 한 번 켜 보게 해 평소 안내(2001)가 뜨게 한다.
        /// 사용자가 그 사이 마이크를 만졌거나 이미 켜졌으면 그만두고, 다시 끊기면 다음 재접속에서 이어 하도록 기억으로 되돌린다.
        /// </summary>
        private IEnumerator MicRestoreRoutine(int gen)
        {
            int notReady = 0;
            while (true)
            {
                bool ready = false;
                yield return CoRequestAsrStatus(s => ready = s != null && s.enabled && s.ready);
                if (!IsOpen)
                {
                    // 확인하는 사이 다시 끊겼다 — 사용자가 만지지 않았으면 다음 헬스 OK에서 이어 한다.
                    if (gen == _micRestoreGen) _restore.RememberBeforeOff(true, false, false);
                    break;
                }
                bool stillWanted = gen == _micRestoreGen && _streamingSampleMic != null && !_streamingSampleMic.IsRunning
                                   && !_settingController.MicHeldForWindow;
                var step = FeatureRestoreTracker.NextMicStep(notReady, ready, stillWanted);
                if (step == MicRestoreStep.RetryLater)
                {
                    notReady++;
                    yield return new WaitForSeconds(FeatureRestoreTracker.MicRetryIntervalSec);
                    continue;
                }
                if (step == MicRestoreStep.StartNow || step == MicRestoreStep.GiveUpWithNotice)
                {
                    DebugLog.Verbose(step == MicRestoreStep.StartNow
                        ? "[Restore] 서버 음성 인식 준비 확인 — 마이크를 다시 켠다"
                        : "[Restore] 서버 음성 인식이 끝내 준비되지 않음 — 한 번 켜 보고 안내를 띄운다");
                    _settingController.RequestMicOn();
                }
                break;
            }
            _micRestoreCo = null;
        }

        #endregion
    }
}
