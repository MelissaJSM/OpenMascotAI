// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/FontSizeTrigger.cs
// 글자 크기 미리보기 트리거(씬 컴포넌트, MainScene). 누르고 있는 동안 PanelManager로 3개 언어 견본 말풍선을
// 띄우고 떼면 닫는다 — EventSystem의 IPointerDown/Up 콜백으로만 들어온다.
// EN: Press-and-hold font-size preview. Shows a sample bubble via PanelManager on pointer down and
//     closes it on pointer up; driven purely by EventSystem pointer callbacks.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEngine.EventSystems;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// 폰트 크기 조절 슬라이더 등을 조작할 때 텍스트 크기 미리보기를 제공하는 클래스입니다.
    /// 사용자가 UI를 누르고 있는 동안 예시 텍스트를 화면에 표시합니다.
    /// </summary>
    public class FontSizeTrigger : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        #region Private Fields (비공개 필드)

        private PanelManager _panelManager;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>견본 말풍선을 띄우는 PanelManager 참조를 GameManager에서 받아 둔다.</summary>
        private void Awake()
        {
            _panelManager = GameManager.Instance.PanelManager;
        }

        #endregion

        #region Event Handlers (이벤트 핸들러)

        /// <summary>
        /// UI 요소를 클릭(터치)하기 시작했을 때 호출됩니다.
        /// 폰트 크기를 확인할 수 있는 다국어 예시 텍스트를 출력합니다.
        /// </summary>
        /// <param name="eventData">입력 이벤트 데이터</param>
        public void OnPointerDown(PointerEventData eventData)
        {
            DebugLog.Verbose("포인터 다운 눌러짐");

            _panelManager.ResponseTextProcess("텍스트 사이즈를 확인 할 수 있습니다.\nYou can check the text size.\nテキストサイズを確認できます", false);   // loc-ignore — 다국어 글자 크기 견본(원래 3개 언어)
        }

        /// <summary>
        /// UI 요소에서 클릭(터치)을 뗐을 때 호출됩니다.
        /// 텍스트 출력을 종료하고 견본 말풍선만 닫습니다(감정 카드는 유지).
        /// </summary>
        /// <param name="eventData">입력 이벤트 데이터</param>
        public void OnPointerUp(PointerEventData eventData)
        {
            DebugLog.Verbose("포인터 업 눌러짐");
            _panelManager.CloseBubble();
        }

        #endregion
    }
}
