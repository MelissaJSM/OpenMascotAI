// ──────────────────────────────────────────────────────────────────────────────
// Windows/Process/ProgramRebooter.cs
// 설정 탭의 재시작·초기화·서버 재시작 동작(MonoBehaviour) — 프로세스를 다시 띄우는 게 아니라 설정 저장/초기화 뒤 IntroScene을
// 다시 로드해 재시작 효과를 낸다. GameManager가 들고 있고 UiRuntimeBootstrap.WireResetTab이 버튼에 배선한다.
// EN: Restart/reset actions for the settings tab: saves or resets settings, discards the draft and reloads
//     IntroScene (a soft restart), plus a server-restart request. Wired to buttons by UiRuntimeBootstrap.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI;
using OpenMascotAI.Server;
using OpenMascotAI.Live2D;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using OpenMascotAI.GUI.SettingsUi;

namespace OpenMascotAI.Windows.Process
{
    /// <summary>
    /// 프로그램의 재시작(Reboot) 및 초기화(Reset) 기능을 담당하는 클래스입니다.
    /// 관련 확인 팝업 UI를 제어하고, 실제 프로세스 재시작 로직을 수행합니다.
    /// </summary>
    public class ProgramRebooter : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>옛 재시작 확인 팝업 — 여는 길은 없앴다(캐릭터 앱 C9). 씬이 이 칸과 닫는 길(OffAlertDisplay)을 참조하므로 칸은 남긴다.</summary>
        [Tooltip("재시작 확인 팝업 오브젝트")]
        [SerializeField] private GameObject rebootAlert;

        /// <summary>
        /// 옛 초기화 확인 팝업(AlartDimmerReset) — 여는 길은 없앴다(C4cd 검토 후속 M3, 캐릭터 앱 C6: 설정 초기화는 설정 창 '일반' 탭의 인라인 확인 카드).
        /// 씬이 이 칸과 닫는 길(OffAlertDisplay — 씬 onClick)을 참조하므로 칸은 남긴다.
        /// </summary>
        [Tooltip("초기화 확인 팝업 오브젝트")]
        [SerializeField] private GameObject resetAlert;

        #endregion

        #region Private Fields (비공개 필드)

        private SaveController _saveController;   // 설정 저장/초기화
        private ServerClient _serverClient;       // 서버 재시작 요청
        private ActionManager _actionManager;     // 로딩 연출

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager에서 협력 컴포넌트 참조를 잡는다.</summary>
        private void Awake()
        {
            _saveController = GameManager.Instance.SaveController;
            _serverClient = GameManager.Instance.ServerClient;
            _actionManager = GameManager.Instance.ActionManager;
        }

        #endregion

        #region UI Control (UI 제어)

        /// <summary>
        /// 모든 알림 팝업을 닫습니다(씬 onClick이 부른다 — 옛 팝업을 여는 AlertDisplayReset(C4cd 검토 후속 M3)·AlertDisplayReboot(캐릭터 앱 C9 — 부르던 곳은 쓰지 않는
        /// PowerController.TurnRebooterMenu뿐이었다)는 지웠다).
        /// </summary>
        public void OffAlertDisplay()
        {
            if (rebootAlert != null) rebootAlert.SetActive(false);
            if (resetAlert != null) resetAlert.SetActive(false);
        }

        #endregion

        #region System Operations (시스템 조작)

        /// <summary>
        /// 설정을 저장하고 IntroScene으로 이동하여 재시작 효과를 냅니다.
        /// </summary>
        public void OnReboot()
        {
            // 재시작 전 흘려보내기 — 설정창 밖 기록은 이미 각자 저장했으므로 사용자의 '저장' 의도가 아니다. 자동 저장이라
            // settings.json을 못 읽은 세션이면 건너뛴다(재시작만 하려던 사용자의 실파일을 기본값으로 덮지 않게, D22).
            OpenMascotAI.Settings.SettingsService.SaveAuto();
            // 씬 전환 전 미확정 Draft 폐기 — static이라 리로드를 넘어 살아남는다 (Task 9 리뷰 Minor 1).
            // SaveSettings 뒤에 두는 이유: 먼저 폐기하면 열린 설정창 위젯 조작이 Draft 대신
            // Current를 직접 오염시킬 틈이 생긴다 (Task 10 리뷰 M3).
            OpenMascotAI.Settings.SettingsService.CancelDraft();
            ResetSessionStateForRestart();
            SceneManager.LoadScene("IntroScene");
        }

        /// <summary>
        /// 씬을 다시 올리기 전에 정적 세션 상태를 프로그램을 막 켰을 때의 값으로 되돌린다 — 정적 값은 씬 재로드를 넘어 살아남는다.
        /// 화자 세션 캐시(지난 세션의 등록·판정)에 더해 리얼톡·생각 모드·캡처 가능·마이크 문제 표식·서버 버전 정보도 비운다(점검 2026-11-17 K-14):
        /// 전에는 언어 변경·설정 초기화의 "다시 시작" 뒤에도 리얼톡·생각 모드가 켜진 채 넘어가, 새 화면이 서버에 붙기도 전에(모델이 이미지를 볼 수 있는지
        /// 확인하기 전에) 화면 관찰이 돌았고, 설정을 초기화했는데 모드는 그대로였다. 켜 두던 마이크·리얼톡은 "시작할 때 마지막 상태로 켜기"가
        /// 켜져 있으면 진짜 재시작과 같은 길(ServerClient.Restore — 저장된 마지막 상태를 첫 헬스 OK 뒤 복원)로 돌아온다. 사용자가 끈 것으로 기록하지는 않는다.
        /// 캡처 대상 화면(DesktopCapture의 정적 값)은 창이 실제로 놓인 모니터를 따라가는 값이고 새 씬의 TransparentApp이 다시 채우므로 그대로 둔다.
        /// </summary>
        private static void ResetSessionStateForRestart()
        {
            // 화자 세션 캐시도 static이라 리로드를 넘어간다 — 지난 세션의 등록/판정을 새 세션이 물려받지 않게 비운다.
            OpenMascotAI.Settings.RuntimeState.ResetSpeakerSession();
            OpenMascotAI.Settings.RuntimeState.IsRealTalk = false;
            OpenMascotAI.Settings.RuntimeState.IsThink = false;
            OpenMascotAI.Settings.RuntimeState.CanPressedPicture = false;
            OpenMascotAI.Settings.RuntimeState.MicFault = false;
            OpenMascotAI.Settings.RuntimeState.ServerVersion = "";
            OpenMascotAI.Settings.RuntimeState.ServerTtsEnabled = -1;
        }

        /// <summary>
        /// 설정을 초기화하고 IntroScene으로 이동하여 재시작 효과를 냅니다.
        /// </summary>
        public void OnReset()
        {
            // 씬 전환 전 미확정 Draft 폐기 — static이라 리로드를 넘어 살아남는다 (Task 9 리뷰 Minor 1).
            OpenMascotAI.Settings.SettingsService.CancelDraft();
            ResetSessionStateForRestart();
            _saveController.ResetSettings();
            // ResetSettings가 (설정창이 열려 있으면) 다시 Draft를 열므로 리로드 직전 한 번 더 폐기 —
            // 리로드 후 첫 설정창 열기 전까지 Active≠Current인 상태를 남기지 않는다.
            OpenMascotAI.Settings.SettingsService.CancelDraft();
            SceneManager.LoadScene("IntroScene");
        }

        /// <summary>
        /// 서버 재시작 요청을 보냅니다.
        /// </summary>
        public void OnServerRestart()
        {
            _actionManager.LoadingCharacterAction(0);
            _serverClient.SendRestartingToServer();
        }

        #endregion
    }
}
