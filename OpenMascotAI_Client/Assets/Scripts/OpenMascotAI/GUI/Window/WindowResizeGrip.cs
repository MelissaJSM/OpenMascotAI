// ──────────────────────────────────────────────────────────────────────────────
// GUI/Window/WindowResizeGrip.cs
// 창 우하단 리사이즈 그립(씬 베이크, 창 직계 "ResizeGrip"). 드래그로 Target.sizeDelta를 바꾸고 좌상단 모서리를 고정하며,
// 저장은 DraggableWindow.SaveSize, 재클램프는 OnResized 훅(설치기가 ClampNowToScreen으로 배선)에 맡긴다.
// ClickThroughController.ResizeGrips에 등록돼 드래그 중엔 그립 밖에서도 창이 인터랙티브로 유지된다.
// EN: Bottom-right resize grip for the draggable windows — drag changes sizeDelta with the top-left corner pinned;
//     persistence and re-clamping are delegated to DraggableWindow via SaveSize/OnResized.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OpenMascotAI.GUI.Window
{
    /// <summary>창 우하단 리사이즈 그립. 드래그로 sizeDelta 조절 + 저장은 DraggableWindow에 위임.
    /// 그립 GameObject("ResizeGrip")와 Target/Window/MinSize는 5차 T6에서 씬에 베이크됐고
    /// 생성 팩토리 Attach()는 T9에서 제거됐다 — 여기 남은 것은 드래그 동작뿐이다.</summary>
    public class WindowResizeGrip : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>크기를 바꿀 창 루트 RectTransform.</summary>
        public RectTransform Target;          // 창 루트
        /// <summary>드래그 클램프 하한(px).</summary>
        public Vector2 MinSize = new(720f, 450f);
        /// <summary>드래그 종료/중단 시 SaveSize를 부를 창(없으면 저장 생략).</summary>
        public DraggableWindow Window;        // 크기 저장 위임 (null 허용)
        /// <summary>매 OnDrag·OnEndDrag 뒤 호출되는 훅 — 설치기가 DraggableWindow.ClampNowToScreen으로 배선.</summary>
        public System.Action OnResized;       // 리사이즈 후 훅 (위치 재클램프 등)

        // 드래그 시작 시점의 스냅숏 — 매 OnDrag는 누적이 아니라 시작값 기준 절대 계산(드리프트 방지)
        Vector2 _startSize;
        Vector2 _startPointer;
        Vector3 _startPos;
        bool _resizing;

        /// <summary>드래그 중 여부 (클릭스루 게이트는 W2에서 이 프로퍼티로 소비 예정).</summary>
        public bool IsResizing => _resizing;

        /// <summary>왼쪽 버튼 드래그 시작 — 시작 크기·포인터·위치를 스냅숏.</summary>
        public void OnBeginDrag(PointerEventData e)
        {
            // 조기 return 전에 먼저 리셋 — 이전 드래그의 스테일 플래그가 남아있으면
            // 다음 OnDrag가 구식 _startSize/_startPointer로 점프하는 것을 방지.
            _resizing = false;
            if (Target == null || e.button != PointerEventData.InputButton.Left) return;
            _resizing = true;
            _startSize = Target.sizeDelta;
            _startPointer = e.position;
            _startPos = Target.position;
        }

        /// <summary>드래그 중 — 시작값 기준으로 크기를 계산·클램프하고 좌상단을 고정하도록 position을 보정한 뒤 OnResized.</summary>
        public void OnDrag(PointerEventData e)
        {
            if (!_resizing) return;
            var size = WindowResizeMath.SizeFromDrag(_startSize, e.position - _startPointer);
            Target.sizeDelta = WindowResizeMath.Clamp(size, MinSize,
                new Vector2(Screen.width, Screen.height), WindowResizeMath.ScreenEdgeMargin);
            // pivot(1,1)인 설정/로그 SidePanel은 sizeDelta만 바꾸면 우측 변이 고정된 채
            // 왼쪽으로 자라 그립이 포인터에서 이탈한다 — 시작 위치 기준 절대 계산으로
            // 좌상단 모서리를 고정(임의 pivot 대응, 드리프트 없음). 오버레이 캔버스
            // scaleFactor 1 전제(DraggableWindow와 동일 — position 단위=스크린 픽셀).
            var pivot = Target.pivot;
            var pos = WindowResizeMath.PositionForFixedTopLeft(
                (Vector2)_startPos, pivot, _startSize, Target.sizeDelta);
            Target.position = new Vector3(pos.x, pos.y, _startPos.z);
            // 화면 밖으로 밀려나는 것에 대한 재클램프는 OnResized 훅이 맡는다 —
            // 부트스트랩(UiRuntimeBootstrap.Windows)이 DraggableWindow.ClampNowToScreen을 배선한다.
            OnResized?.Invoke();
        }

        /// <summary>드래그 종료 — 크기 저장 후 OnResized.</summary>
        public void OnEndDrag(PointerEventData e)
        {
            if (!_resizing) return;
            _resizing = false;
            Window?.SaveSize();
            OnResized?.Invoke();
        }

        /// <summary>드래그 도중 창이 닫히는 경우의 정리(크기 저장·플래그 해제).</summary>
        void OnDisable()
        {
            // 드래그 도중 창이 닫히면 EndDrag가 안 온다 — DraggableWindow의 동일 패턴
            // 재사용(저장 유실+플래그 잔류 방지).
            if (!_resizing) return;
            _resizing = false;
            Window?.SaveSize();
        }
    }
}
