// ──────────────────────────────────────────────────────────────────────────────
// GUI/Lock/PowerController.cs
// 옛 시스템 메뉴(종료·재시작·초기화 버튼이 든 패널) 열고 닫기 — 씬 MonoBehaviour(Windows/PowerController GO). 지금은 씬의 어느 버튼도 이 컴포넌트를 부르지 않고
// 메뉴 칸(systemMenu)도 비어 있다: 종료·재시작은 트레이·우클릭 메뉴와 자비스가 ProgramShutdown·ProgramRebooter를 직접 부른다. 옛 팝업을 여는 길
// (TurnResetMenu — C4cd 검토 후속 M3, 캐릭터 앱 C6; TurnShutdownMenu·TurnRebooterMenu — 캐릭터 앱 C9, C5C6 계획이 찾은 죽은 길)은 지웠다. 씬이 이 컴포넌트와
// 칸을 참조하므로 클래스는 남긴다(지우면 씬에 빈 스크립트가 남는다).
// EN: Opens/closes the old system menu panel. No scene button calls it any more; the old popup openers were removed.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.GUI.Lock
{
    /// <summary>
    /// 옛 시스템 메뉴 패널 열고 닫기(씬 컴포넌트 — 지금은 부르는 곳이 없다).
    /// </summary>
    public class PowerController : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>종료/재시작/초기화 버튼이 든 옛 메뉴 패널(씬에서 비어 있다).</summary>
        [Tooltip("시스템 메뉴(종료, 재시작, 초기화 버튼이 있는) 패널")]
        [SerializeField] private GameObject systemMenu;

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

        // 옛 팝업을 여는 길 셋은 지웠다 — 설정 초기화 팝업(TurnResetMenu — C4cd 검토 후속 M3, 캐릭터 앱 C6: 설정 초기화는 설정 창 '일반' 탭 맨 아래 인라인 확인 카드)과
        // 종료·재시작 확인 팝업(TurnShutdownMenu·TurnRebooterMenu — 캐릭터 앱 C9: 씬·프리팹·코드 어디서도 부르지 않았다). 옛 팝업들은 씬에 남아 쓰지 않는다.

        #endregion
    }
}
