// ──────────────────────────────────────────────────────────────────────────────
// GUI/Lock/PowerController.cs
// 시스템 메뉴(종료·재시작)의 버튼 → 확인 팝업 배선. 씬 MonoBehaviour(Windows/PowerController GO)로 코드 참조 없이
// 씬 UnityEvent가 Turn*Menu를 직접 부르며, 실제 동작은 ProgramShutdown/ProgramRebooter의 Alert 팝업이 맡는다. 초기화 팝업을 여는 TurnResetMenu는
// 지웠다(C4cd 검토 후속 M3, 캐릭터 앱 C6 — 설정 초기화는 설정 창 '일반' 탭의 인라인 확인 카드).
// EN: Wires the system menu buttons (shutdown / restart) to their confirmation popups on ProgramShutdown and ProgramRebooter;
//     invoked directly by scene UnityEvents. The reset popup opener was removed (settings reset is an inline card now).
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Windows;
using UnityEngine;

using OpenMascotAI.Windows.Process;
namespace OpenMascotAI.GUI.Lock
{
    /// <summary>
    /// 시스템 종료, 재시작 등 전원 관련 메뉴를 제어하는 컨트롤러입니다.
    /// 각 기능에 대한 확인 팝업을 띄우는 역할을 합니다.
    /// </summary>
    public class PowerController : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>종료/재시작/초기화 버튼이 든 메뉴 패널 — 확인 팝업을 띄우면 닫는다.</summary>
        [Tooltip("시스템 메뉴(종료, 재시작, 초기화 버튼이 있는) 패널")]
        [SerializeField] private GameObject systemMenu;

        #endregion

        #region Private Fields (비공개 필드)

        private ProgramShutdown _programShutdown;
        private ProgramRebooter _programRebooter;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager에서 종료/재시작 컴포넌트 참조를 받는다(GameManager가 먼저 초기화돼 있어야 한다).</summary>
        private void Awake()
        {
            // GameManager를 통해 필요한 컴포넌트 참조 가져오기
            _programShutdown = GameManager.Instance.ProgramShutdown;
            _programRebooter = GameManager.Instance.ProgramRebooter;
        }

        #endregion

        #region Menu Control (메뉴 제어)

        /// <summary>
        /// 시스템 메뉴를 활성화합니다.
        /// </summary>
        public void OnSystemMenu()
        {
            if (systemMenu != null)
                systemMenu.SetActive(true);
        }

        /// <summary>
        /// 시스템 메뉴를 비활성화합니다.
        /// </summary>
        public void OffSystemMenu()
        {
            if (systemMenu != null)
                systemMenu.SetActive(false);
        }

        /// <summary>
        /// 프로그램 종료 확인 팝업을 띄웁니다.
        /// </summary>
        public void TurnShutdownMenu()
        {
            _programShutdown.AlertDisplay();
            OffSystemMenu();
        }

        /// <summary>
        /// 프로그램 재시작 확인 팝업을 띄웁니다.
        /// </summary>
        public void TurnRebooterMenu()
        {
            _programRebooter.AlertDisplayReboot();
            OffSystemMenu();
        }

        // 설정 초기화 확인 팝업을 띄우던 TurnResetMenu는 지웠다(C4cd 검토 후속 M3, 캐릭터 앱 C6) — 씬·프리팹·코드 어디서도 부르지 않았고, 설정 초기화는 설정 창
        // '일반' 탭 맨 아래 인라인 확인 카드(트레이 '설정 초기화'는 그 카드로 연다)가 맡는다. 옛 팝업(AlartDimmerReset)은 씬에 남아 쓰지 않는다.

        #endregion
    }
}
