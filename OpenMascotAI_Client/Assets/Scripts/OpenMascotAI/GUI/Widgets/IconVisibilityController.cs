// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/IconVisibilityController.cs
// 입력창(TextInput) 근접 표시 컨트롤러. 매 프레임 마우스가 캐릭터 바운드+마진이나 입력창 위에 있는지 보고
// (판정은 Layout/IconVisibilityJudge, 순수) FadeControllerUser로 페이드 인/아웃한다.
// 설정 "입력창 표시"가 숨김(chat.iconFade=2, 옛 "키보드 입력" 끔)이면 입력창을 통째로 끈다(C4) — 부팅·설정 확인 직후 다음 프레임에 반영, 바꾸면 되살린다.
// 입력창 열기 핫키(F8/C9)는 ShowForInput으로 근접과 무관하게 잠깐 띄운다(포커스가 들어가면 입력 중 판정이 이어 받는다).
// UiRuntimeBootstrap.Tray(13)가 Host에 붙이고 BoundsProvider·Fade·InputGroup을 배선한다.
// EN: Proximity-based show/hide for the chat input field. Reads mouse vs. character bounds each frame,
//     delegates the hysteresis decision to IconVisibilityJudge and fades via FadeControllerUser. Turns the input off
//     entirely while the input-box mode is "hidden" (C4).
//     Installed and wired by UiRuntimeBootstrap.Tray.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using OpenMascotAI.Live2D;
using TMPro;
using UnityEngine;
using OpenMascotAI.Settings;
using S = OpenMascotAI.Settings.SettingsService;

using OpenMascotAI.GUI.Window;
namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// 입력창(TextInput) 표시 정책 컨트롤러. chat.iconFade 모드(ChatInputModeModel):
    /// 0 = 항상 표시, 1 = 근접 시 표시, 2 = 숨김(입력창 비활성 — 목소리로만).
    /// 액션 아이콘은 트레이 메뉴로 이관·퇴역(P6), 상태등은 StatusDock 상시 도킹으로
    /// 분리되어 이 컨트롤러의 관할은 입력창 하나로 축소되었다.
    /// 근접 = 캐릭터 바운드+마진 또는 입력창 rect 위.
    /// </summary>
    public class IconVisibilityController : MonoBehaviour
    {
        /// <summary>캐릭터 스크린 바운드 바깥으로 "근접"으로 치는 여유(px).</summary>
        public const float ProximityMarginPx = 80f;
        /// <summary>마우스가 벗어난 뒤 숨기기까지의 지연(초) — 경계에서 깜빡이지 않게 하는 히스테리시스.</summary>
        public const float HideDelaySeconds = 0.35f;

        /// <summary>캐릭터 스크린 사각형 출처(GameManager의 CharacterScreenBoundsProvider). 바운드가 없으면 아무것도 하지 않는다.</summary>
        public CharacterScreenBoundsProvider BoundsProvider;
        /// <summary>페이드 실행기. null이면 CanvasGroup 알파를 즉시 바꾼다(에디터·테스트 폴백).</summary>
        public FadeControllerUser Fade;

        /// <summary>표시/숨김 대상 입력창의 CanvasGroup. 포커스 중이거나 글자가 남아 있으면 숨기지 않는다.</summary>
        public CanvasGroup InputGroup; // TextInput (포커스 시 유지 특례)

        readonly IconVisibilityJudge _judge = new(HideDelaySeconds);
        TMP_InputField _inputField;
        bool _inputFieldSearched;     // GetComponentInChildren을 매 프레임 돌리지 않으려는 1회 탐색 플래그
        bool _lastInputTarget;        // 직전 프레임에 적용한 표시 목표 — 바뀐 프레임에만 페이드를 건다
        int _lastMode;
        bool _initialized;
        float _holdUntil = float.NegativeInfinity;   // 이 시각까지는 근접과 무관하게 띄운다(입력창 열기 핫키, F8/C9)

        /// <summary>
        /// 입력창 열기 핫키(보고서 F8/C9) — 마우스가 멀어 숨어 있던 입력창을 지금 띄우고 holdSec 동안 근접 판정과 무관하게 유지한다.
        /// 그사이 입력창에 포커스가 들어가면 그다음은 입력 중 판정(HoldInput)이 이어 받는다. 입력창을 숨겨 두었으면(입력창 꺼짐) 아무것도 하지 않는다.
        /// </summary>
        public void ShowForInput(float holdSec)
        {
            if (InputGroup == null || !InputGroup.gameObject.activeSelf) return;
            _holdUntil = Time.unscaledTime + Mathf.Max(0f, holdSec);
            if (_lastInputTarget) return;   // 이미 보이는 중 — 유지 시각만 늘린다
            SetVisible(InputGroup, true);
            _lastInputTarget = true;
        }

        /// <summary>매 프레임 근접 판정 → 표시 목표 계산 → 목표가 바뀐 프레임(또는 모드 변경·첫 프레임)에만 페이드를 건다.
        /// 그 전에 숨김 모드를 본다 — 숨김이면 입력창을 끄고 근접 판정을 하지 않는다.</summary>
        void Update()
        {
            if (!ApplyHiddenMode()) return;
            if (BoundsProvider == null || !BoundsProvider.HasBounds) return;

            int mode = S.Current.chat.iconFade;
            Vector2 mouse = Input.mousePosition; // Legacy Input — 투명 창 호환 필수

            var prox = BoundsProvider.ScreenRect;
            prox.xMin -= ProximityMarginPx; prox.yMin -= ProximityMarginPx;
            prox.xMax += ProximityMarginPx; prox.yMax += ProximityMarginPx;
            bool near = prox.Contains(mouse) || RectContains(InputGroup, mouse);
            bool visible = _judge.Update(near, Time.unscaledTime);

            bool inputTarget = mode == ChatInputModeModel.Always || visible || HoldInput() || Time.unscaledTime < _holdUntil;

            // 상태 변화 시에만 페이드 트리거. 모드가 바뀐 프레임엔 강제 재적용.
            bool force = !_initialized || mode != _lastMode;

            if (force || inputTarget != _lastInputTarget)
                SetVisible(InputGroup, inputTarget);

            _lastInputTarget = inputTarget;
            _lastMode = mode;
            _initialized = true;
        }

        /// <summary>
        /// 숨김 모드(chat.iconFade=2, 옛 "키보드 입력" 끔)를 입력창에 반영한다(C4). 숨김이면 입력창(TextInput)을 비활성으로(클릭 투과 등록·
        /// 위성 배치도 비활성을 건너뛴다), 다른 모드로 바꾸면 되살리고 다음 판정에서 표시 정책을 다시 적용한다. 설정창 편집(Draft)이 아니라
        /// 확정값(Current)을 보므로 [확인] 뒤에 바뀐다. Enter 전송 차단은 InputHandler(ChatSendRules.InputHidden)가 함께 맡는다(음성 입력은 그대로).
        /// 입력창을 보여야 하면 true.
        /// </summary>
        bool ApplyHiddenMode()
        {
            bool shown = S.Current == null || !ChatInputModeModel.IsHidden(S.Current.chat.iconFade);
            if (InputGroup == null) return shown;
            var go = InputGroup.gameObject;
            if (go.activeSelf != shown)
            {
                go.SetActive(shown);
                _initialized = false;   // 되살린 프레임에 표시 정책을 강제로 다시 적용한다
            }
            return shown;
        }

        /// <summary>마우스가 해당 CanvasGroup의 RectTransform 위에 있는가. 비활성이면 false.</summary>
        static bool RectContains(CanvasGroup cg, Vector2 mouse)
        {
            if (cg == null || !cg.gameObject.activeInHierarchy) return false;
            // 오버레이 캔버스 — camera는 null
            return RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)cg.transform, mouse, null);
        }

        /// <summary>
        /// 입력창을 강제로 유지해야 하는가 — 입력 텍스트가 남아 있거나, 포커스가 있고 마지막 입력 뒤 10초 안이면 true(C13).
        /// 판정은 InputHandler.IsInputText(Layout/ChatInputActivity) 하나를 쓴다 — 보낸 뒤에도 입력창에 포커스를 남기게 되면서 포커스만 보면
        /// 비어 있는 입력창이 마우스가 멀어져도 영영 숨지 않았다. InputHandler가 없으면(에디터 단독) 예전처럼 포커스·글자로 본다.
        /// TMP_InputField는 첫 호출에 1회만 찾는다.
        /// </summary>
        bool HoldInput()
        {
            if (InputGroup == null) return false;
            var handler = GameManager.Instance != null ? GameManager.Instance.InputHandler : null;
            if (handler != null) return handler.IsInputText;
            // 폴백 — 포커스 중이거나 입력 텍스트가 있으면 숨기지 않음
            if (!_inputFieldSearched)
            {
                _inputField = InputGroup.GetComponentInChildren<TMP_InputField>(true);
                _inputFieldSearched = true;
            }
            return _inputField != null
                && (_inputField.isFocused || !string.IsNullOrEmpty(_inputField.text));
        }

        /// <summary>표시 목표를 실제로 적용한다 — Fade가 있으면 상호작용 상태까지 함께 페이드, 없으면 알파·interactable·blocksRaycasts 즉시 대입.</summary>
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
