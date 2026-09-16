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

        /// <summary>창이 열릴 때 — 이미 다른 창 때문에 멈춰 있으면 아무것도 하지 않는다.</summary>
        public void PauseVoiceForWindow()
        {
            if (_voiceGate.OnWindowOpened()) VoiceRecordChecking(true);
        }

        /// <summary>창이 닫힐 때 — 남은 창이 없을 때만 재개한다. 호출부는 창 플래그를
        /// 내린 **뒤에** 부른다.</summary>
        public void ResumeVoiceIfNoWindowLeft()
        {
            if (_voiceGate.OnWindowClosed(AnyWindowOpen())) VoiceRecordChecking(false);
        }

        public void VoiceRecordChecking(bool isOpening)
        {
            if (isOpening)
            {
                if (_microphoneRecord.isRecording)
                {
                    _isRecordingMemory = true;
                    _streamingSampleMic.OnButtonPressed(); 
                }
                else
                {
                    _isRecordingMemory = false; 
                }
            }
            else
            {
                if (_isRecordingMemory)
                {
                    _streamingSampleMic.OnButtonPressed(); 
                    _isRecordingMemory = false; 
                }
            }
        }

        // 구 클라 전사 모델 조회(모델 파일 스캔)는 서버 ASR 전환으로 삭제됨

        #endregion

        #region RealTalk (리얼톡)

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
