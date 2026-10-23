// ──────────────────────────────────────────────────────────────────────────────
// Windows/Process/ProgramShutdown.cs
// 실제 종료(MonoBehaviour) — 프리팹의 UnityEvent 영속 콜(QuitGame — 옛 종료 확인 팝업의 [예]·[아니오])과 트레이 종료 메뉴가 부른다. 그 팝업을 여는 AlertDisplay는
// 지웠다(캐릭터 앱 C9 — 부르던 곳은 쓰지 않는 PowerController.TurnShutdownMenu뿐이었다).
// 에디터에서는 플레이 모드 정지, 빌드에서는 Application.Quit.
// EN: The actual quit (EditorApplication stop in the editor, Application.Quit in builds) and closing the old quit popup.
//     Invoked from prefab UnityEvents and the tray menu.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Windows.Process
{
    /// <summary>
    /// 프로그램 종료 기능을 담당하는 클래스입니다 — 실제 애플리케이션 종료와 옛 종료 확인 팝업 닫기.
    /// </summary>
    public class ProgramShutdown : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>옛 종료 확인 팝업 — QuitGame(false)가 닫는다(여는 길은 없앴다 — 캐릭터 앱 C9).</summary>
        [Tooltip("종료 확인 팝업 오브젝트")]
        [SerializeField] private GameObject alertDisplay;

        #endregion

        #region Public Methods (공개 메서드)

        /// <summary>
        /// 게임을 종료하거나 팝업을 닫습니다.
        /// </summary>
        /// <param name="isTrue">true면 종료, false면 취소(팝업 닫기)</param>
        public void QuitGame(bool isTrue)
        {
            if (isTrue)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;  // 에디터 플레이 모드 종료
#else
                Application.Quit();  // 빌드된 게임 종료
#endif
            }
            else
            {
                if (alertDisplay != null)
                    alertDisplay.SetActive(false); 
            }
        }   

        #endregion
    }
}
