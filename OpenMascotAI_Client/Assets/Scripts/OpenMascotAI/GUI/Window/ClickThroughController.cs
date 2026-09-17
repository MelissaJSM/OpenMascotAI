// ──────────────────────────────────────────────────────────────────────────────
// GUI/Window/ClickThroughController.cs
// 투명 창의 클릭스루 게이트 — 마우스가 "캐릭터 실루엣 ∪ 등록된 UI Rect ∪ EventSystem 히트" 위일 때만 창을 인터랙티브로
// 두고, 아니면 TransparentApp.Toggle을 내려 클릭이 바탕화면으로 통과하게 한다. UiRuntimeBootstrap.Core가 호스트에
// AddComponent 후 HitService/App/Drag를 배선하고 창·팝업 Rect를 Register한다. 판정은 마우스 이동·ForceInterval·
// RequestReevaluate 때만 돌린다(매 프레임 경량 플래그 게이트).
// EN: Click-through gate for the transparent window — interactive only while the pointer is over the character
//     silhouette or a registered/EventSystem-hit UI rect. Installed and wired by UiRuntimeBootstrap.Core.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Live2D;
using OpenMascotAI.Windows;
using UnityEngine;

using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.GUI.Window
{
    /// <summary>
    /// 창 클릭 가능 영역 = 캐릭터 실루엣 ∪ 표시 중인 UI Rect들.
    /// 기존 CanvasBoundsChecker의 "캔버스 사각형" 판정을 대체한다.
    /// </summary>
    public class ClickThroughController : MonoBehaviour
    {
        /// <summary>캐릭터 실루엣 히트 테스트(픽셀 알파 기반) — 설치기가 배선.</summary>
        public CharacterHitService HitService;
        /// <summary>투명 창 P/Invoke 래퍼 — Toggle을 바꾸고 SetWindows로 WS_EX_TRANSPARENT를 갱신한다. null이면 Update가 아무것도 안 한다.</summary>
        public TransparentApp App;
        /// <summary>화면 캡처 오버레이 루트 — 켜져 있는 동안은 전 화면 인터랙티브(히트 판정 무시).</summary>
        public GameObject SnippingOverlayRoot; // null 허용
        /// <summary>드래그 진행 중엔 실루엣 밖(빠른 마우스)에서도 인터랙티브 유지.</summary>
        public CharacterDragController Drag; // null 허용 (설치기가 배선)

        /// <summary>창 리사이즈 그립(설정/로그) — 리사이즈 드래그 중엔 그립 rect 밖(빠른
        /// 마우스)에서도 인터랙티브 유지 (Drag.IsPressing과 동일 원리, W1 리뷰 이월).</summary>
        public readonly List<WindowResizeGrip> ResizeGrips = new();

        /// <summary>등록된 UI 요소와 등록 시점에 1회 캐시한 CanvasGroup (병렬 리스트).</summary>
        readonly List<RectTransform> _rects = new();
        readonly List<CanvasGroup> _groups = new();

        /// <summary>마우스가 현재 UI 위인지 (드래그 게이트로 소비 — 구 IsMouseOverButton 대체).</summary>
        public bool IsPointerOverUi { get; private set; }

        /// <summary>마우스가 정지해 있어도 히트 테스트를 다시 도는 주기(초) — 커서 아래로 캐릭터가 움직이거나(드래그·모션)
        /// UI가 나타나는 경우의 안전망.</summary>
        public const float ForceInterval = 0.1f;

        Vector2 _lastMouse;
        bool _hasLast;
        float _nextForceAt;
        bool _lastHit;   // 직전 히트 테스트 결과: UI Rect ∪ EventSystem ∪ 캐릭터 실루엣
        bool _reevaluateRequested;

        /// <summary>다음 Update에서 마우스가 정지해 있어도 히트 테스트를 1회 강제한다 — 패널 표시/숨김 직후(설정창·로그창 열기/닫기)
        /// ForceInterval(0.1s)을 기다리지 않고 즉시 클릭 가능/클릭스루로 전환하기 위한 훅.</summary>
        public void RequestReevaluate() { _reevaluateRequested = true; }

        /// <summary>
        /// 클릭을 받아야 하는 UI 요소 등록 (설치기가 호출).
        /// CanvasGroup은 이 시점에 1회만 조회해 캐시한다 — 매 프레임 GetComponent 금지.
        /// </summary>
        public void Register(RectTransform rt)
        {
            if (rt == null) return;
            _rects.Add(rt);
            _groups.Add(rt.GetComponent<CanvasGroup>());
        }

        /// <summary>매 프레임: 필요할 때만 비싼 히트 판정을 갱신하고, 결과 ∪ 드래그/리사이즈/캡처 플래그로 창 인터랙티브 여부를 정해
        /// 바뀔 때만 TransparentApp에 반영한다.</summary>
        void Update()
        {
            if (App == null) return;
            Vector2 mouse = Input.mousePosition; // Legacy Input — 투명 창 호환 필수
            float now = Time.unscaledTime;

            // 비싼 판정(Rect 전수·EventSystem·캐릭터 실루엣 히트)은 마우스가 움직였거나 ForceInterval이 지났을 때만.
            if (!_hasLast || _reevaluateRequested || mouse != _lastMouse || now >= _nextForceAt)
            {
                _reevaluateRequested = false;
                bool overUi = AnyRectContains(mouse);
                IsPointerOverUi = overUi;

                // EventSystem 폴백: 등록 리스트에 없는 런타임 생성 UI(TMP 드롭다운 리스트 등) 커버.
                // 드롭다운은 창이 인터랙티브한 상태에서만 열리므로 패널 밖으로 넘친 리스트도 정확히 잡힌다.
                _lastHit = overUi
                    || (UnityEngine.EventSystems.EventSystem.current != null
                        && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
                    || (HitService != null && HitService.IsPointOnCharacter(mouse));

                _lastMouse = mouse;
                _hasLast = true;
                _nextForceAt = now + ForceInterval;
            }

            // 경량 게이트(플래그 읽기)는 매 프레임 그대로
            bool interactive =
                (SnippingOverlayRoot != null && SnippingOverlayRoot.activeSelf)
                || _lastHit
                || (Drag != null && Drag.IsPressing)
                || AnyGripResizing();

            if (App.Toggle != interactive)
            {
                App.Toggle = interactive;
                App.SetWindows();
            }
        }

        /// <summary>등록된 그립 중 리사이즈 드래그 진행 중인 것이 있는지 (매 프레임 경로 —
        /// LINQ 금지, for 루프).</summary>
        bool AnyGripResizing()
        {
            for (int i = 0; i < ResizeGrips.Count; i++)
            {
                var g = ResizeGrips[i];
                if (g != null && g.IsResizing) return true;
            }
            return false;
        }

        /// <summary>등록된 Rect 중 활성이고(페이드 아웃 제외) 화면 좌표를 포함하는 것이 있는지 — 오버레이 캔버스라 camera=null.</summary>
        bool AnyRectContains(Vector2 screenPos)
        {
            for (int i = 0; i < _rects.Count; i++)
            {
                var rt = _rects[i];
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                var cg = _groups[i];
                if (cg != null && cg.alpha < 0.5f) continue; // 페이드 아웃 상태는 통과
                // 오버레이 캔버스이므로 camera = null
                if (RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null))
                    return true;
            }
            return false;
        }
    }
}
