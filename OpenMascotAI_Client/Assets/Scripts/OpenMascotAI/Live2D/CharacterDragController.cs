// ──────────────────────────────────────────────────────────────────────────────
// Live2D/CharacterDragController.cs
// 캐릭터 좌클릭 입력 컨트롤러 — 실루엣 위 누름 → 4px 넘으면 드래그 이동(범위 무제한, 끝나면 위치 저장), 못 넘으면 CharacterClicked(파츠 ID) 발화.
// UiRuntimeBootstrap.Core가 AddComponent 후 HitService·Cam·Model·Save를 주입하고 CharacterClicked에 EmotialController.PlayTouch를 건다.
// 트레이 "가운데로 불러오기"는 ResetPlacement. 우클릭은 CharacterContextMenuController.
// EN: Left-button input for the character: press on silhouette → drag (unbounded, saved on release) or click → CharacterClicked(partId).
//     Wired by UiRuntimeBootstrap.Core (touch motions subscribe to the click event); ResetPlacement backs the tray "recenter" item.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEngine.EventSystems;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Window;
namespace OpenMascotAI.Live2D
{
    /// <summary>
    /// 캐릭터 드래그 이동 (구 CubismHitTest 드래그 대체).
    /// - 시작 판정: 실루엣 위(CharacterHitService) && UI 위 아님(ClickThroughController/EventSystem)
    /// - 임계값 4px 초과 이동 시 드래그 전환, 범위 무제한(화면 밖 허용 — 사용자 결정)
    /// - 드래그 중에도 SatelliteLayoutEngine이 따라오므로(바운즈 입력 변화 → 재배치; 불변이어도 ≤0.5s 강제) UI 동결 없음
    ///   (구 시스템의 "말풍선 표시 중 드래그 금지" 정책은 폐지)
    /// - 클릭(임계값 미만)이면 CharacterClicked 이벤트 발화 (Task 14가 파츠 매핑 구독)
    /// - 드래그 종료 시 SaveController.SaveLive2DLocation으로 위치 저장(Character 섹션)
    /// </summary>
    public class CharacterDragController : MonoBehaviour
    {
        /// <summary>누른 지점에서 이만큼(px) 넘게 움직여야 드래그로 본다. 그 미만은 클릭.</summary>
        public const float DragThresholdPx = 4f;

        /// <summary>실루엣 히트 판정·클릭 파츠 ID.</summary>
        public CharacterHitService HitService;
        /// <summary>UI 위 커서 판정. null이면 EventSystem만으로 판정.</summary>
        public GUI.Window.ClickThroughController ClickThrough;
        /// <summary>움직일 캐릭터 루트 Transform(캐릭터 교체 시 재주입).</summary>
        public Transform Model;
        /// <summary>스크린↔월드 변환 카메라.</summary>
        public Camera Cam;
        /// <summary>위치 저장 경로 — UiRuntimeBootstrap이 GameManager.SaveController를 주입.</summary>
        public SaveController Save;

        /// <summary>클릭(비드래그) 시 히트 파츠 ID와 함께 발화. 릴리스 지점이
        /// 실루엣을 살짝 벗어났으면 null일 수 있다. Task 14에서 파츠 매핑 구독.</summary>
        public event System.Action<string> CharacterClicked;   // 파츠 ID: 2D 드로어블 이름 / 3D 본 그룹 토큰

        Vector2 _downPos;   // 누른 스크린 좌표(드래그 임계값 기준)
        bool _pressing;     // 실루엣 위에서 누른 뒤 아직 떼지 않음
        bool _dragging;     // 임계값을 넘어 드래그로 전환됨
        Vector3 _offset; // 모델 위치 - 마우스 월드

        /// <summary>프레스(클릭/드래그) 진행 중 여부 — 클릭스루 전환 유지 게이트로 소비.</summary>
        public bool IsPressing => _pressing;

        /// <summary>프레스 상태기계: 놓친 ButtonUp 정리 → 누름 시작(실루엣 위·UI 아님) → 임계값 넘으면 드래그 → 뗄 때 저장 또는 클릭 이벤트.</summary>
        void Update()
        {
            if (Model == null || Cam == null) return;

            // 포커스 상실/창 밖 릴리스로 ButtonUp을 놓친 경우 상태 정리 (다음 클릭 텔레포트 방지)
            if (_pressing && !Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0))
            {
                if (_dragging) SavePosition();
                _pressing = false;
                _dragging = false;
            }

            // Legacy Input 사용 — 투명 윈도우 호환 (구 시스템과 동일)
            if (Input.GetMouseButtonDown(0))
            {
                Vector2 mouse = Input.mousePosition;
                bool overUi = (ClickThrough != null && ClickThrough.IsPointerOverUi)
                    || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
                if (!overUi && HitService != null && HitService.IsPointOnCharacter(mouse))
                {
                    _pressing = true;
                    _dragging = false;
                    _downPos = mouse;
                }
            }

            if (_pressing && Input.GetMouseButton(0))
            {
                Vector2 mouse = Input.mousePosition;
                if (!_dragging && (mouse - _downPos).magnitude > DragThresholdPx)
                {
                    _dragging = true;
                    _offset = Model.position - MouseWorld(mouse);
                }
                if (_dragging)
                    Model.position = MouseWorld(mouse) + _offset; // 범위 무제한
            }

            if (_pressing && Input.GetMouseButtonUp(0))
            {
                if (_dragging)
                {
                    SavePosition();
                }
                else
                {
                    string partId = null;
                    if (HitService != null) HitService.TryHitPart(Input.mousePosition, out partId);
                    CharacterClicked?.Invoke(partId);
                }
                _pressing = false;
                _dragging = false;
            }
        }

        /// <summary>마우스 스크린 좌표 → 모델의 현재 카메라 깊이 평면 위 월드 좌표.</summary>
        Vector3 MouseWorld(Vector2 mouse)
        {
            float depth = Cam.WorldToScreenPoint(Model.position).z;
            return Cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, depth));
        }

        /// <summary>현재 모델 위치를 캐릭터별 설정에 기록한다(드래그 종료·위치 초기화 뒤).</summary>
        void SavePosition()
        {
            // [설정 재구축 Stage 4] 위치 기록의 유일한 경로 — SaveController가 Character 섹션에 쓴다.
            // Save 미배선(UiRuntimeBootstrap 이전)이면 GameManager 싱글톤에서 늦게 해석한다.
            var save = Save != null ? Save : (GUI.GameManager.Instance != null
                ? GUI.GameManager.Instance.SaveController : null);
            if (save != null) save.SaveLive2DLocation(Model.position);
        }

        /// <summary>위치 기본값(화면 중앙) 복원 + 저장 — Task 14 우클릭 메뉴에서 호출 예정.
        /// 화면 중앙은 "루트"가 아니라 캐릭터 배치 기준점(RootPositionFor)이 오도록 보정한다.</summary>
        public void ResetPlacement() => PlaceAtScreenAnchor(0.5f, 0.5f);

        /// <summary>
        /// 자비스 move_to — 캐릭터를 현재 표시 모니터(앱 창이 덮은 화면) 기준 앵커(ax·ay, 0~1; x 왼→오, y 아래→위)로 옮기고 저장한다.
        /// "가운데로 불러오기"(ResetPlacement)와 같은 경로를 쓴다 — 화면 좌표를 월드로 바꿔 배치 기준점(RootPositionFor)이 그 점에 오게 한다.
        /// </summary>
        public void PlaceAtScreenAnchor(float ax, float ay)
        {
            if (Model == null || Cam == null) return;
            var target = Cam.ScreenToWorldPoint(
                new Vector3(Screen.width * Mathf.Clamp01(ax), Screen.height * Mathf.Clamp01(ay),
                    Cam.WorldToScreenPoint(Model.position).z));
            var current = GUI.GameManager.Instance != null && GUI.GameManager.Instance.CharacterHost != null ? GUI.GameManager.Instance.CharacterHost.Current : null;
            Model.position = current != null ? current.RootPositionFor(target) : target;
            if (current != null && current.Kind == Characters.CharacterKind.Vrm)
            {
                // 3D: 순간이동 뒤 스프링본 초기화 + 위성 UI 고정 바운즈 재캡처(긴 머리 튕김 캡처 방지, 2026-08-18)
                current.VrmDriver?.ResetSpringBones();
                var bp = GUI.GameManager.Instance.GetComponent<CharacterScreenBoundsProvider>();
                if (bp != null) bp.RecaptureStable();
            }
            SavePosition();
        }
    }
}
