// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/TMPLinkManager.cs
// TMP 텍스트 안의 <link="url"> 태그 클릭을 브라우저 열기로 잇는 씬 컴포넌트(MainScene의 안내 텍스트에 부착). 열기는 ExternalLinks(최상위를 먼저 내림).
// EventSystem의 IPointerClickHandler로만 들어오며, 캔버스 렌더 모드에 맞는 카메라를 Awake에서 정한다.
// EN: Opens the URL of a clicked TMP <link> tag. Driven by IPointerClickHandler; resolves the UI camera
//     from the parent Canvas render mode once in Awake.
// ──────────────────────────────────────────────────────────────────────────────
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// TextMeshPro 텍스트 내의 하이퍼링크 클릭 이벤트를 처리하는 클래스입니다.
    /// 텍스트에 포함된 <link> 태그를 감지하고, 클릭 시 해당 URL을 엽니다.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class TMPLinkManager : MonoBehaviour, IPointerClickHandler
    {
        #region Private Fields (비공개 필드)

        private TMP_Text _textComponent;
        private Canvas _rootCanvas;
        private Camera _uiCamera; // Canvas 렌더 모드에 따라 설정됨

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>같은 오브젝트의 TMP_Text와 부모 Canvas를 잡고, 링크 히트 테스트에 쓸 카메라(Overlay면 null)를 정한다.</summary>
        void Awake()
        {
            _textComponent = GetComponent<TMP_Text>();
            _rootCanvas = GetComponentInParent<Canvas>();

            // Canvas 렌더 모드에 따라 적절한 카메라 설정
            if (_rootCanvas != null)
            {
                // ScreenSpaceOverlay 모드일 경우 카메라는 null이어야 함
                // ScreenSpaceCamera 또는 WorldSpace 모드일 경우 worldCamera 사용
                _uiCamera = _rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _rootCanvas.worldCamera;
            }
        }

        #endregion

        #region Event Handlers (이벤트 핸들러)

        /// <summary>
        /// 텍스트 컴포넌트 클릭 시 호출됩니다.
        /// 클릭된 위치에 링크가 있는지 확인하고, 있다면 해당 URL을 엽니다.
        /// </summary>
        /// <param name="eventData">클릭 이벤트 데이터</param>
        public void OnPointerClick(PointerEventData eventData)
        {
            DebugLog.Verbose("OnPointerClick: 링크 클릭 감지 시도");

            // 터치/마우스 좌표를 기반으로 클릭된 링크 인덱스 찾기
            // eventData.position을 사용하여 플랫폼 독립적으로 처리
            int linkIndex = TMP_TextUtilities.FindIntersectingLink(_textComponent, eventData.position, _uiCamera);
            
            // 링크가 클릭되지 않았으면 리턴
            if (linkIndex == -1) return;

            // 링크 정보 가져오기
            var linkInfo = _textComponent.textInfo.linkInfo[linkIndex];
            string linkId = linkInfo.GetLinkID();

            // URL 열기 — 메인 창 최상위를 먼저 내려 브라우저가 그 아래 깔리지 않게 한다(ExternalLinks, K3 후속)
            if (!string.IsNullOrEmpty(linkId))
            {
                DebugLog.Verbose($"Opening URL: {linkId}");
                ExternalLinks.OpenUrl(linkId);
            }
        }

        #endregion
    }
}
