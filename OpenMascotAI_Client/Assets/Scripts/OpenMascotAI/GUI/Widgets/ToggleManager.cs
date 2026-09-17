// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/ToggleManager.cs
// 설정창 토글(Toggle) 목록의 주인(씬 직렬화). 씬 onValueChanged 퍼시스턴트 콜이 부르는 진입점 메서드를 모아 두며,
// 그래픽 계열은 GraphicsPanel로, 나머지는 SettingsBindingInstaller가 실배선해 빈 스텁이다. 살아 있는 동작은
// IsThink(생각 모드 토글 — 트레이·ServerClient·JarvisHost가 부른다)와 IsSetDownloadAgree(SaveController)뿐.
// EN: Owner of the settings-window toggle list. Scene onValueChanged calls land here; most methods are
//     stubs (real handlers in SettingsBindingInstaller). Live logic: IsThink (think-mode toggle used by the
//     tray, ServerClient and JarvisHost) and IsSetDownloadAgree.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using OpenMascotAI.Live2D;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI.SettingsUi;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// UI의 토글(Toggle) 요소들을 관리하고, 선택된 값에 따라 설정을 변경하는 매니저 클래스입니다.
    /// Live2D 동작, 그래픽 옵션, 디버그 모드, 다운로드 동의 등의 설정을 처리합니다.
    /// </summary>
    public class ToggleManager : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>설정창의 토글 전부. 인덱스는 UISettingEnums.TogglesEnum 순서(퇴역한 자리는 null 유지 — DebugTabBaker 참조).</summary>
        [Tooltip("관리할 Toggle 리스트 (UISettingEnums.TogglesEnum 순서와 일치해야 함)")]
        [SerializeField] private List<Toggle> toggles;
        /// <summary>SettingsBindingInstaller 등 외부 배선이 인덱스로 토글을 찾을 때 쓰는 읽기 전용 노출.</summary>
        public List<Toggle> Toggles => toggles;

        /// <summary>구 생각 모드 버튼용 스프라이트 6종(UISettingEnums.ThinkButtonEnums 순). 버튼이 남아 있을 때만 IsThink가 쓴다.</summary>
        [Tooltip("추론용 버튼과 이미지")]
        public List<Sprite> thinkTextures;
        /// <summary>구 생각 모드 표시 이미지 — 씬 참조 보존용. 상태등이 StatusLights로 옮겨가 현재 코드에서는 읽지 않는다.</summary>
        [SerializeField] private Image thinkDetector;

        /// <summary>다운로드 동의 행 컨테이너(토글+버튼). IsSetDownloadAgree가 인덱스로 찾아 버튼 활성을 맞춘다.</summary>
        [Tooltip("다운로드 동의 UI 오브젝트 리스트 (0: VAD, 1: 구 전사 모델 자리(결번), 2: Keyword 순 — 씬 배열 유지)")]
        [SerializeField] private List<GameObject> downLoadObjects;

        #endregion

        #region Private Fields (비공개 필드)

        private SettingController _settingController;

        // 설정 재구축(Stage 2): 카메라·PostProcessLayer·FXAA 캐시는 그래픽 스텁만 쓰던 것이라 제거됨
        // (적용은 GraphicsApplier 단일 경로).
        // 설정 재구축(Stage 3): PanelManager/ActionManager/InputHandler 참조는
        // 설정 메서드 스텁화로 소비자가 사라져 제거됨(미리보기 훅이 GameManager에서 직접 읽는다).

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager에서 SettingController 참조만 받아 둔다(그래픽 진입점·IsThink의 버튼 조회에 쓴다).</summary>
        private void Awake()
        {
            // 매니저 참조 가져오기
            _settingController = GameManager.Instance.SettingController;
        }

        #endregion

        #region Live2D & Input Settings (Live2D 및 입력 설정)

        /// <summary>
        /// 키보드 입력 활성화 여부를 설정합니다.
        /// </summary>
        public void IsKeyboardInputController(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        /// <summary>
        /// 마우스 추적(시선 처리) 활성화 여부를 설정합니다.
        /// </summary>
        public void IsMouseChaserController(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        /// <summary>
        /// 터치 반응 모션 활성화 여부를 설정합니다.
        /// </summary>
        public void IsTouchMotionController(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        /// <summary>
        /// 호출 웨이크업 활성화 여부를 설정합니다.
        /// </summary>
        public void IsWakeUpController(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        #endregion

        #region Idle Motion Settings (Idle 모션 설정)

        /// <summary>
        /// 대기 모션(Idle Motion) 활성화 여부를 설정합니다.
        /// </summary>
        public void IsIdleMotionController(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
            // (구 SetMotionCheck·IdleCharacterAction은 해당 토글 바인딩의 onChanged 훅으로 이관)
        }

        /// <summary>
        /// 대기 모션 랜덤 재생 활성화 여부를 설정합니다.
        /// </summary>
        public void IsIdleMotionRandomController(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        #endregion

        #region Debug Settings (디버그 설정)

        /// <summary>
        /// 디버그 모드 활성화 여부를 설정합니다.
        /// </summary>
        public void IsDebugController(bool isClick)
        {
            // 구 디버그 토글 — 디버그 탭으로 대체(행 제거됨). 씬 이벤트 진입점만 유지
        }

        #endregion

        #region Graphic Settings (그래픽 설정)

        /// <summary>
        /// 동적 해상도(Dynamic Resolution) 활성화 여부를 설정합니다.
        /// </summary>
        public void IsSetDynamicResolution(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 씬 이벤트 진입점만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
        }

        /// <summary>
        /// FXAA Fast Mode 활성화 여부를 설정합니다.
        /// </summary>
        public void IsSetFXAAFastMode(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 씬 이벤트 진입점만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
        }

        /// <summary>
        /// FXAA Keep Alpha 활성화 여부를 설정합니다.
        /// </summary>
        public void IsSetFXAAKeepAlpha(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 씬 이벤트 진입점만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
        }

        #endregion

        #region Download Settings (다운로드 설정)

        /// <summary>
        /// 다운로드 동의 토글 상태에 따라 다운로드 버튼을 활성화/비활성화합니다.
        /// </summary>
        /// <param name="setObject">대상 인덱스 (0: VAD, 1: 구 전사 모델 자리(결번), 2: Alert, 4: 전체 초기화)</param>
        public void IsSetDownloadAgree(int setObject)
        {
            int start = setObject;
            int end   = setObject + 1;

            // 전체 초기화 모드
            if (setObject == 4) { start = 0; end = 3; }

            // 인덱스 범위 안전장치
            start = Mathf.Clamp(start, 0, downLoadObjects.Count);
            end   = Mathf.Clamp(end,   0, downLoadObjects.Count);

            for (int i = start; i < end; i++)
            {
                var container = downLoadObjects[i];
                if (container == null) continue;

                var toggle = container.GetComponentInChildren<Toggle>(true);
                var button = container.GetComponentInChildren<Button>(true);

                if (setObject == 4)
                {
                    // 전체 초기화 시 토글 해제 및 버튼 비활성화
                    if (toggle != null) toggle.SetIsOnWithoutNotify(false);
                    if (button != null) button.interactable = false;
                }
                else
                {
                    // 개별 설정 시 토글 상태에 따라 버튼 활성화
                    if (button != null) button.interactable = (toggle != null && toggle.isOn);
                }
            }
        }

        #endregion

        #region Other Settings (기타 설정)

        /// <summary>
        /// 스크린샷·화면 녹화 포함 여부 (6차). 기본은 제외 — 지금까지의 동작이다.
        /// 켜면 창의 표시 어피니티를 WDA_NONE으로 되돌려 캡처에 함께 찍힌다.
        /// </summary>
        public void IsCaptureVisibleController(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
            // (부트스트랩 WireCaptureToggle의 런타임 리스너도 이 스텁을 부른다 — 이중 처리 방지)
        }

        /// <summary>
        /// 감정 분석 기능 활성화 여부를 설정합니다.
        /// 씬 이벤트 진입점(스텁) — 실배선은 SettingsBindingInstaller.
        /// </summary>
        public void IsEmotion(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        /// <summary>
        /// 추론 기능 활성화 여부를 설정합니다.
        /// 다만 gemma3 는 활성화 하던 말던 동작 안합니다.
        /// </summary>
        public void IsThink()
        {
            RuntimeState.IsThink = !RuntimeState.IsThink;
            DebugLog.Verbose($"추론모드 {(RuntimeState.IsThink ? "활성화" : "비활성화")}");

            // 액션 아이콘 퇴역(5차) — ThinkButton 참조가 비어도 정상 동작한다
            // (버튼이 있으면 기존과 동일하게 스프라이트/상태를 갱신하고, 없으면
            //  상태등 thinkDetector 갱신만 수행 — 진입점은 트레이 '생각 모드'가 대체).
            var thinkButton = _settingController.MainUiButton(
                UISettingEnums.MainUiButtonEnum.ThinkButton);
            if (RuntimeState.IsThink)
            {
                if (thinkButton != null)
                {
                    thinkButton.image.sprite = thinkTextures[(int)UISettingEnums.ThinkButtonEnums.yes_idle];
                    SpriteState newSpriteState = thinkButton.spriteState;
                    newSpriteState.highlightedSprite = thinkTextures[(int)UISettingEnums.ThinkButtonEnums.yes_focus];
                    newSpriteState.pressedSprite = thinkTextures[(int)UISettingEnums.ThinkButtonEnums.yes_click];

                    newSpriteState.selectedSprite = thinkTextures[(int)UISettingEnums.ThinkButtonEnums.yes_idle];
                    thinkButton.spriteState = newSpriteState;
                }

            }
            else
            {
                if (thinkButton != null)
                {
                    thinkButton.image.sprite = thinkTextures[(int)UISettingEnums.ThinkButtonEnums.no_idle];
                    SpriteState newSpriteState = thinkButton.spriteState;
                    newSpriteState.highlightedSprite = thinkTextures[(int)UISettingEnums.ThinkButtonEnums.no_focus];
                    newSpriteState.pressedSprite = thinkTextures[(int)UISettingEnums.ThinkButtonEnums.no_click];

                    newSpriteState.selectedSprite = thinkTextures[(int)UISettingEnums.ThinkButtonEnums.no_idle];
                    thinkButton.spriteState = newSpriteState;
                }

            }
        }
        
        /// <summary>
        /// 대화의 말풍선 기능을 제어합니다.
        /// </summary>
        public void IsThinkBalloon(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        #endregion
    }
}
