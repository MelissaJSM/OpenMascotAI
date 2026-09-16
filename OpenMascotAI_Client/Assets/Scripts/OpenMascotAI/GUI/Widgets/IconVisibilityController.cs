using OpenMascotAI.Layout;
using OpenMascotAI.Live2D;
using TMPro;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;

using OpenMascotAI.GUI.Window;
namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// 입력창(TextInput) 표시 정책 컨트롤러. chat.iconFade 모드:
    /// 0 = 항상 표시, 1·2 = 근접 시 표시 (기존 저장값 호환 — 1과 2는 동작 동일).
    /// 액션 아이콘은 트레이 메뉴로 이관·퇴역(P6), 상태등은 StatusDock 상시 도킹으로
    /// 분리되어 이 컨트롤러의 관할은 입력창 하나로 축소되었다.
    /// 근접 = 캐릭터 바운드+마진 또는 입력창 rect 위.
    /// </summary>
    public class IconVisibilityController : MonoBehaviour
    {
        public const float ProximityMarginPx = 80f;
        public const float HideDelaySeconds = 0.35f;

        public CharacterScreenBoundsProvider BoundsProvider;
        public FadeControllerUser Fade;

        public CanvasGroup InputGroup; // TextInput (포커스 시 유지 특례)

        readonly IconVisibilityJudge _judge = new(HideDelaySeconds);
        TMP_InputField _inputField;
        bool _inputFieldSearched;
        bool _lastInputTarget;
        int _lastMode;
        bool _initialized;

        void Update()
        {
            if (BoundsProvider == null || !BoundsProvider.HasBounds) return;

            int mode = S.Current.chat.iconFade;
            Vector2 mouse = Input.mousePosition; // Legacy Input — 투명 창 호환 필수

            var prox = BoundsProvider.ScreenRect;
            prox.xMin -= ProximityMarginPx; prox.yMin -= ProximityMarginPx;
            prox.xMax += ProximityMarginPx; prox.yMax += ProximityMarginPx;
            bool near = prox.Contains(mouse) || RectContains(InputGroup, mouse);
            bool visible = _judge.Update(near, Time.unscaledTime);

            bool inputTarget = mode == 0 || visible || HoldInput();

            // 상태 변화 시에만 페이드 트리거. 모드가 바뀐 프레임엔 강제 재적용.
            bool force = !_initialized || mode != _lastMode;

            if (force || inputTarget != _lastInputTarget)
                SetVisible(InputGroup, inputTarget);

            _lastInputTarget = inputTarget;
            _lastMode = mode;
            _initialized = true;
        }

        static bool RectContains(CanvasGroup cg, Vector2 mouse)
        {
            if (cg == null || !cg.gameObject.activeInHierarchy) return false;
            // 오버레이 캔버스 — camera는 null
            return RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)cg.transform, mouse, null);
        }

        bool HoldInput()
        {
            if (InputGroup == null) return false;
            // 포커스 중이거나 입력 텍스트가 있으면 숨기지 않음 (기존 특례 유지)
            if (!_inputFieldSearched)
            {
                _inputField = InputGroup.GetComponentInChildren<TMP_InputField>(true);
                _inputFieldSearched = true;
            }
            return _inputField != null
                && (_inputField.isFocused || !string.IsNullOrEmpty(_inputField.text));
        }

        void SetVisible(CanvasGroup cg, bool target)
        {
            if (cg == null) return;
            if (Fade != null)
            {
                // 상호작용 상태도 함께 전환 — 구 CanvasBoundsChecker의
                // StartFadeIn+SetInteract 조합과 동일한 효과.
                if (target) Fade.StartFadeInInteractable(cg.gameObject);
                else Fade.StartFadeOutNonInteractable(cg.gameObject);
            }
            else
            {
                cg.alpha = target ? 1f : 0f;
                cg.interactable = target;
                cg.blocksRaycasts = target;
            }
        }
    }
}
