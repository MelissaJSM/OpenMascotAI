// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/DropdownManager.cs
// 설정창 드롭다운(TMP_Dropdown) 목록의 주인(씬 직렬화). 씬 onValueChanged 퍼시스턴트 콜이 부르는 진입점 메서드를
// 모아 두고, 그래픽 계열만 SettingController.GraphicsPanel로 넘긴다 — 나머지는 SettingsBindingInstaller가 실배선해
// 여기 메서드는 빈 스텁이다. 베이커(CaptureMonitorRowBaker·LanguageRowBaker)가 dropdowns 인덱스에 행을 등록한다.
// EN: Owner of the settings-window dropdown list (scene-serialized). Scene onValueChanged calls land here;
//     graphics entries forward to GraphicsPanelController, the rest are stubs because SettingsBindingInstaller
//     wires the real handlers.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Server;
using TMPro;
using UnityEngine;
using OpenMascotAI.GUI.SettingsUi;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// UI의 Dropdown 요소들을 관리하고, 선택된 값에 따라 설정을 변경하는 매니저 클래스입니다.
    /// 그래픽, 오디오, 언어 모델 등 다양한 설정을 처리합니다.
    /// </summary>
    public class DropdownManager : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>설정창의 드롭다운 전부. 인덱스는 UISettingEnums.DropDownEnum 순서와 같아야 한다(베이커가 등록).</summary>
        [Tooltip("관리할 TMP_Dropdown 리스트")]
        [SerializeField] private List<TMP_Dropdown> dropdowns;
        /// <summary>SettingsBindingInstaller·GraphicsPanelController 등 외부 배선이 인덱스로 위젯을 찾을 때 쓰는 읽기 전용 노출.</summary>
        public List<TMP_Dropdown> Dropdowns => dropdowns;

        /// <summary>AA 모드별로 켜고 끄는 하위 옵션 패널(FXAA/SMAA/MSAA). 전환 자체는 GraphicsPanelController가 한다.</summary>
        [Tooltip("안티앨리어싱 설정에 따라 활성화/비활성화할 UI 패널 리스트")]
        [SerializeField] private List<GameObject> antiList;
        /// <summary>설정 재구축(Stage 2): AA 패널 전환은 GraphicsPanelController가 담당 — 목록 공개.</summary>
        public List<GameObject> AntiPanels => antiList;

        #endregion

        #region Private Fields (비공개 필드)

        private SettingController _settingController;

        // 설정 재구축(Stage 2): 그래픽 적용이 GraphicsApplier로 일원화되어
        // _saveController/_toggleManager/_mainCam/_lastAntiIndex 캐시는 제거됨.
        // 설정 재구축(Stage 3): 값 표시 텍스트 책임이 GraphicsPanelController로 옮겨가
        // _sideBarManager 참조가, 설정 메서드 스텁화로 _notificationManager 참조가 사라졌다.

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager에서 SettingController 참조만 받아 둔다(그래픽 진입점이 GraphicsPanel에 위임할 때 쓴다).</summary>
        private void Awake()
        {
            // 매니저 참조 가져오기
            _settingController    = GameManager.Instance.SettingController;
        }

        #endregion

        #region Graphic Settings (그래픽 설정)

        /// <summary>
        /// 그래픽 품질 프리셋을 변경합니다.
        /// </summary>
        /// <param name="isClick">UI 클릭 여부 (true: UI 값 적용, false: 저장된 값 적용)</param>
        public void DropdownController(bool isClick)
        {
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();
            // 값 표시 텍스트 갱신은 GraphicsPanelController.ValueLabelsChanged 훅이 담당한다
            // (Stage 3 — 호출부마다 5줄씩 복사하던 코드 제거).
            if (isClick)
            {
                // 씬 onValueChanged(true) — 사용자 프리셋 변경
                _settingController.GraphicsPanel.OnPresetChanged(
                    Dropdowns[(int)UISettingEnums.DropDownEnum.PresetDropDown].value);
            }
            else
            {
                _settingController.GraphicsPanel.LoadFromActive();
            }
        }

        /// <summary>
        /// 안티앨리어싱 모드를 설정합니다.
        /// </summary>
        public void SetAntiUI(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 씬 이벤트 진입점만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
        }

        /// <summary>
        /// MSAA 품질을 설정합니다. (2x, 4x, 8x)
        /// </summary>
        public void SetMsaaQuality(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 씬 이벤트 진입점만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
        }

        /// <summary>
        /// SMAA 품질을 설정합니다.
        /// </summary>
        public void SetSMAAQuality(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 씬 이벤트 진입점만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
        }

        /// <summary>
        /// 이방성 필터링(Anisotropic Filtering)을 설정합니다.
        /// </summary>
        public void SetAnisotropicFlitering(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 씬 이벤트 진입점만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
        }

        /// <summary>
        /// 밉맵(MipMap) 제한을 설정합니다.
        /// </summary>
        public void SetMipMap(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 씬 이벤트 진입점만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
        }

        /// <summary>
        /// 렌더링 경로(Rendering Path)를 설정합니다.
        /// </summary>
        public void SetRenderingPath(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 씬 이벤트 진입점만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
        }

        /// <summary>
        /// 수직 동기화(VSync)를 설정합니다.
        /// </summary>
        public void SetVsync(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 씬 이벤트 진입점만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
        }

        // 구 SetIconFade(입력창 표시 정책 진입점)는 설정 재구축 17에서 삭제됐다 —
        // 코드·씬·프리팹 참조가 모두 0건. 실배선은 SettingsBindingInstaller이고,
        // 구 3옵션 저장값 2 → 1 흡수는 AppSettings.Normalize가 담당한다.

        #endregion

        #region Audio Settings (오디오 설정)

        /// <summary>
        /// 마이크 장치를 설정합니다.
        /// </summary>
        public void SetMicDevice(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        // 구 클라 전사 모델/양자화 드롭다운 처리(모델 선택·VRAM 체크·다운로드 연동)는
        // 서버 ASR 전환으로 삭제됨

        #endregion

        #region Other Settings (기타 설정)

        // 구 클라 전사 언어(기본 언어) 드롭다운 처리(SetDefaultLanguage)는
        // 서버 ASR 전환 + 씬 정리로 삭제됨 — 언어 판정은 서버가 담당한다.

        /// <summary>
        /// 말풍선 텍스트 표시 설정을 변경합니다.
        /// </summary>
        public void SetBubbleText(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        /// <summary>
        /// 리얼타임 픽셀 품질을 설정합니다.
        /// </summary>
        public void SetRealtimePixel(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
            // (DesktopObserver 즉시 갱신은 확인 커밋 후 RunCommitSideEffects가 수행)
        }

        // 구 SetUserGender(사용자 성별 진입점)는 설정 재구축 17에서 삭제됐다 —
        // 코드·씬·프리팹 참조가 모두 0건. 실배선은 SettingsBindingInstaller가 담당한다.

        /// <summary>
        /// 알림 시스템을 설정합니다.
        /// </summary>
        public void SetAlertNotification(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }
        
        
        #endregion

        // 구 보조 메서드(SetGpuStatus·SafeSetActive)는 전사 모델 드롭다운 삭제로 함께 제거됨
    }
}