using OpenMascotAI.Layout;
using UnityEngine;
using UnityEngine.EventSystems;

using OpenMascotAI.GUI.Window;
using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.Live2D
{
    /// <summary>
    /// 캐릭터 우클릭 → 컨텍스트 메뉴. <b>언제</b> 열지만 판단하고 <b>무엇을</b> 그릴지는
    /// 설치기가 주입한 <see cref="ShowMenu"/>가 정한다 — 메뉴 내용(트레이 항목)을 몰라야
    /// 항목이 바뀌어도 이 파일은 그대로다.
    /// 좌클릭(드래그·터치 모션)은 <see cref="CharacterDragController"/>가 맡는다.
    /// </summary>
    public class CharacterContextMenuController : MonoBehaviour
    {
        public CharacterHitService HitService;
        public GUI.Window.ClickThroughController ClickThrough;   // null 허용 — EventSystem 폴백으로 판정
        public CharacterDragController Drag;          // null 허용 — 누름 판정만 잃는다

        /// <summary>커서 스크린 좌표를 받아 메뉴를 띄운다. 설치기가 트레이 항목으로 채운다.</summary>
        public System.Action<Vector2> ShowMenu;

        void Start()
        {
            // 조용한 no-op은 "우클릭이 왜 안 되지"로 이어지고 원인 추적이 어렵다.
            if (HitService == null || ShowMenu == null)
            {
                Debug.LogError("[CharacterContextMenu] 필수 배선 누락"
                               + $" (HitService={HitService != null}, ShowMenu={ShowMenu != null})"
                               + " — 캐릭터 우클릭 메뉴 비활성");
                enabled = false;
            }
        }

        void Update()
        {
            // Legacy Input 사용 — 투명 윈도우 호환 (CharacterDragController와 동일)
            if (!Input.GetMouseButtonDown(1)) return;

            Vector2 mouse = Input.mousePosition;
            bool overUi = (ClickThrough != null && ClickThrough.IsPointerOverUi)
                || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
            bool onCharacter = HitService.IsPointOnCharacter(mouse);
            bool pressing = Drag != null && Drag.IsPressing;

            if (!CharacterMenuGate.ShouldOpen(
                    overUi: overUi, onCharacter: onCharacter,
                    pressing: pressing, menuOpen: GUI.Widgets.ContextMenu.IsOpen)) return;

            ShowMenu(mouse);
        }
    }
}
