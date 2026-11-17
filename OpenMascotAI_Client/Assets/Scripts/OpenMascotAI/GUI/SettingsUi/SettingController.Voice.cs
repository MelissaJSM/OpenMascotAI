// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingController.Voice.cs — SettingController의 음성·리얼톡 조각(partial)
// 설정/로그/잠금 창 개폐에 따른 마이크 녹음 일시정지·재개(WindowVoiceGate로 판정)와 리얼톡 토글(OnClickRealTalk).
// 호출처: OnSettings/OnSettingsApply/OnSettingsCancel(본체)·LogController·LockController, 리얼톡은 트레이·자비스·서버 패킷.
// EN: SettingController partial for voice — pauses/resumes microphone recording while settings/log/lock windows are
//     open (arbitrated by WindowVoiceGate) and toggles RealTalk mode from tray, Jarvis and server packets.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine.UI;
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>SettingController의 음성(창 개폐에 따른 녹음 일시정지/재개)·리얼톡 토글 부분(partial).</summary>
    public partial class SettingController
    {
        #region Window & Voice Recording (창과 음성 녹음)

        // ── 창과 음성 녹음 ───────────────────────────────────────────────────────
        //
        // 설정·로그는 각자 독립된 창이라 동시에 열린다. 그래서 "열면 멈추고 닫으면 재개"를
        // 창마다 그대로 부르면 어긋난다 — 판정은 WindowVoiceGate에 맡기고 여기서는
        // 남은 창이 있는지만 알려준다.

        // 여러 창의 열림/닫힘을 세어 "처음 열릴 때 멈춤·마지막 닫힐 때 재개"만 통과시키는 순수 판정기
        readonly WindowVoiceGate _voiceGate = new WindowVoiceGate();

        /// <summary>
        /// 설정·로그 창이 하나라도 열려 있는지 — 잠금 화면도 '열린 창'으로 센다.
        /// activeSelf가 아니라 플래그로 본다 — 닫기 애니메이션이 도는 동안 오브젝트는
        /// 아직 켜져 있어서, activeSelf로 판단하면 마지막 창을 닫아도 재개되지 않는다.
        /// 잠금도 같은 이유로 패널이 아니라 locking.lockingOn 플래그를 본다 — LockController는
        /// 잠글 때 플래그를 먼저 올리고(설정창 닫기의 재개 판정이 잠금을 보도록), 풀 때
        /// 플래그를 내린 뒤 재개를 부른다.
        /// </summary>
        bool AnyWindowOpen() =>
            settingsOpen
            || (_logController != null && _logController.LogsOpen)
            || (S.Initialized && S.Current.locking.lockingOn);

        /// <summary>
        /// 창이 열릴 때 — 이미 다른 창 때문에 멈춰 있으면 아무것도 하지 않는다. 실제로 쉬게 되는 것이 있으면(마이크가 켜져 있었거나 리얼톡이 켜져 있다) 실행 동안 한 번
        /// 말풍선으로 알린다(점검 2026-11-17 K-11 — 창을 열어 둔 동안 마이크와 리얼톡이 안내 없이 멈췄다. 멈추는 것 자체는 그대로). 대기열(PendingNoticeRunner)에 넣어
        /// 창 열림 안내 말풍선 뒤에 뜨고, 잠금 화면은 따로 알리지 않는다(잠근 동안은 안내가 나오지 않는다). 그 뒤로는 상태등 라벨이 같은 말을 보인다(StatusLights).
        /// </summary>
        public void PauseVoiceForWindow()
        {
            if (!_voiceGate.OnWindowOpened()) return;
            bool micWasOn = _microphoneRecord != null && _microphoneRecord.isRecording;
            VoiceRecordChecking(true);
            bool locked = S.Initialized && S.Current.locking.lockingOn;
            if ((micWasOn || RuntimeState.IsRealTalk) && !locked)
                OpenMascotAI.GUI.Widgets.PendingNoticeRunner.Queue.Enqueue(OpenMascotAI.Localization.Loc.T(WindowVoiceGate.PausedNotice));
        }

        /// <summary>창(설정·대화 기록·잠금) 때문에 마이크·리얼톡을 쉬는 중인가 — 상태등 라벨이 까닭을 보인다(K-11).</summary>
        public bool VoicePausedForWindow => _voiceGate.Paused;

        /// <summary>창이 닫힐 때 — 남은 창이 없을 때만 재개한다. 호출부는 창 플래그를
        /// 내린 **뒤에** 부른다.</summary>
        public void ResumeVoiceIfNoWindowLeft()
        {
            if (_voiceGate.OnWindowClosed(AnyWindowOpen())) VoiceRecordChecking(false);
        }

        /// <summary>실제 정지/재개 — isOpening=true면 녹음 중일 때만 멈추고 기억, false면 기억해 둔 경우에만, 마이크가 꺼져 있을 때 재개한다(StreamingSampleMic 버튼 토글 경로 — 판정은 WindowVoiceGate.TakeResumeOnClose).
        /// 직접 부르지 말고 PauseVoiceForWindow/ResumeVoiceIfNoWindowLeft를 쓴다.</summary>
        public void VoiceRecordChecking(bool isOpening)
        {
            if (isOpening)
            {
                bool recording = _microphoneRecord.isRecording;
                _voiceGate.RememberResume(recording);
                if (recording) _streamingSampleMic.OnButtonPressed();
            }
            else
            {
                // 재개는 마이크가 꺼져 있을 때만 — 토글 API라 창이 열린 동안 트레이로 켠 마이크를 누르면 도로 꺼진다(K2 재검토 3).
                // 기억은 어느 쪽이든 비운다(재개했거나, 이미 켜져 있어 할 일이 없다).
                if (_voiceGate.TakeResumeOnClose(_streamingSampleMic.IsRunning))
                    _streamingSampleMic.OnButtonPressed();
            }
        }

        /// <summary>
        /// 사용자가 마이크를 직접 켜거나 껐다(트레이·캐릭터 메뉴) — 창이 열린 동안이면 재개 기억을 버린다(K2 검토 후속).
        /// 안 버리면 창이 열린 채 트레이로 켰다 끈 마이크가 창을 닫을 때 도로 켜진다. 사용자의 선택이 이긴다.
        /// </summary>
        public void ForgetMicResume() => _voiceGate.ForgetResume();

        /// <summary>창(설정·로그·잠금) 때문에 멈춰 둔 마이크가 마지막 창이 닫히면 다시 켜질 상태인가 — 재접속 복원이 "이미 켜진 것"으로 본다(D27).</summary>
        public bool MicHeldForWindow => _voiceGate.Paused && _voiceGate.ResumeRemembered;

        /// <summary>
        /// 재접속·시작 복원이 마이크를 다시 켤 때(D27) — 판정은 WindowVoiceGate.MicOnRequest. 이미 켜져 있으면 아무것도 하지 않는다(창이 열린 동안
        /// 트레이로 켠 마이크에 재개 기억을 세우면 창을 닫을 때 토글로 도로 꺼진다). 꺼져 있고 창 때문에 녹음을 멈춰 둔 동안이면 지금 켜지 않고
        /// 마지막 창이 닫힐 때 켜지게 기억만 한다(창이 열린 채 녹음이 도는 일을 만들지 않는다 — 잠금 중이면 잠금 해제 때 켜진다).
        /// </summary>
        public void RequestMicOn()
        {
            if (_streamingSampleMic == null) return;
            switch (WindowVoiceGate.MicOnRequest(_voiceGate.Paused, _streamingSampleMic.IsRunning))
            {
                case MicOnAction.ResumeOnClose: _voiceGate.RememberResume(true); break;
                case MicOnAction.StartNow: _streamingSampleMic.OnButtonPressed(); break;
            }
        }

        // 구 클라 전사 모델 조회(모델 파일 스캔)는 서버 ASR 전환으로 삭제됨

        #endregion

        #region RealTalk (리얼톡)

        /// <summary>리얼톡(화면 관찰 발화) 모드 토글 — RuntimeState.IsRealTalk을 뒤집고 구 버튼 스프라이트가 있으면 갈아 끼운다. 트레이·자비스·서버 패킷이 부른다.</summary>
        public void OnClickRealTalk()
        {
            RuntimeState.IsRealTalk = !RuntimeState.IsRealTalk;
            bool isReal = RuntimeState.IsRealTalk;

            DebugLog.Verbose($"리얼톡 모드 {(isReal ? "활성화" : "비활성화")}");

            int index = isReal ? 1 : 0;

            // 액션 아이콘 퇴역(5차) — realTalkButton은 OptionPanel의 RealTalkButton
            // (mainUiButtons[3]과 동일 오브젝트)이라 베이크 후 참조가 빈다. 참조가 비어도
            // 정상 동작해야 한다(진입점은 트레이 '리얼톡'이 대체).
            // MicrophoneRecord.vadButton을 다루는 StreamingSampleMic:419와 같은 패턴.
            // 상태등(StatusPanel/RealDetector)은 더 이상 여기서 갈아끼우지 않는다 —
            // 색 구동은 StatusLights 한 곳이 RuntimeState.IsRealTalk을 읽어 처리한다.

            if (realTalkButton != null)
            {
                realTalkButton.image.sprite = realTalkImageList[index];

                SpriteState newSpriteState = realTalkButton.spriteState;
                newSpriteState.highlightedSprite = realTalkImageFocusList[index];
                newSpriteState.pressedSprite = realTalkImageClickList[index];

                realTalkButton.spriteState = newSpriteState;
            }
        }

        #endregion
    }
}
