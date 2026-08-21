using UnityEngine;
using OpenMascotAI.GUI;
using OpenMascotAI.Live2D;
using OpenMascotAI.Status;
using OpenMascotAI.Windows;
using OpenMascotAI.Layout;
using Debug = UnityEngine.Debug;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.Server
{
    /// <summary>
    /// 애플리케이션의 설정(Settings)을 저장하고 로드하는 컨트롤러입니다.
    /// 저장소는 settings.json(SettingsService/SettingsStore) 하나 — 이 클래스는 로드 보증·저장 호출·
    /// 바인딩 밖 적용 항목(캐릭터 스케일·서버 표시·잠금 라벨·생년월일)·캐릭터 위치 기록만 맡는다.
    /// </summary>
    public class SaveController : MonoBehaviour
    {
        #region Private Fields (비공개 필드)

        // 매니저 참조
        private SideBarManager _sideBarManager;
        private ToggleManager _toggleManager;
        private SettingController _settingController;
        private TextManager _textManager;
        private GameManager _gameManager;
        private LockController _lockController;
        private PanelManager _panelManager;
        // 설정 재구축(Stage 3): DropdownManager/InputHandler 참조는 구 OnLive2DGUI·OnVoice·OnEtc가
        // 사라지며 소비자가 0이 되어 제거됨(위젯 복원은 선언 바인딩이 담당).

        // 메인 카메라 캐시
        private Camera _mainCam;

        // GPU UI 오브젝트 풀링
        private readonly System.Collections.Generic.List<GpuVramItemUI> _gpuPool
            = new System.Collections.Generic.List<GpuVramItemUI>();

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        private void Awake()
        {
            // 매니저 참조 가져오기
            _sideBarManager       = GameManager.Instance.SideBarManager;
            _toggleManager        = GameManager.Instance.ToggleManager;
            _settingController    = GameManager.Instance.SettingController;
            _textManager          = GameManager.Instance.TextManager;
            _gameManager          = GameManager.Instance;
            _lockController       = GameManager.Instance.LockController;
            _panelManager         = GameManager.Instance.PanelManager;
            
            _mainCam = Camera.main; 
        }

        #endregion

        #region Save & Load Settings (설정 저장 및 로드)

        /// <summary>
        /// 현재 설정값(확정본 Current)을 settings.json에 저장합니다.
        /// [설정 재구축 Stage 3] PlayerPrefs 기록은 전면 제거 — 신 상태가 유일한 원본이다.
        /// Draft(설정창 미리보기)는 일부러 반영하지 않는다(구 동작도 확정본만 저장했다).
        /// </summary>
        public void SaveSettings()
        {
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();   // 저장 경로 확보(멱등)
            OpenMascotAI.Settings.SettingsService.Save();
            if (S.Current.misc.debug) Debug.Log("설정이 저장되었습니다.");
        }

        /// <summary>
        /// 저장된 설정을 시스템 전체(위젯·엔진·매니저)에 반영합니다.
        /// [설정 재구축 Stage 3] 위젯 값 복원은 선언 바인딩(LoadAll)이 일괄 처리하고,
        /// 여기에는 바인딩 밖 적용 항목만 남는다(구 OnLive2DGUI/OnVoice/OnServer/OnEtc 대체).
        /// </summary>
        public void LoadSettings()
        {
            EnsureSettingsLoaded();

            // 부팅 순서상 이 메서드는 UiRuntimeBootstrap.Install보다 먼저 한 번 돈다 —
            // 그때는 설치기가 없으므로 위젯 동기화를 건너뛰고, Install 끝의 LoadAll이 맡는다.
            var bindings = _gameManager != null ? _gameManager.SettingsBindings : null;
            if (bindings != null) bindings.LoadAll(_gameManager);

            // 바인딩 밖 적용 항목
            _sideBarManager.ScrollbarController(false);          // 캐릭터 스케일 복원
            _panelManager.SetTalkCharacterName();
            _settingController.ServerSettingApply(false);        // 서버 입력창 표시
            _lockController.LockBootController(false);           // 잠금 부팅 상태 라벨
            if (_settingController.BirthDateField != null)
                _settingController.BirthDateField.Value =
                    OpenMascotAI.Settings.SettingsService.Active.profile.birthDate;

            // 다운로드 동의 상태 초기화
            _toggleManager.IsSetDownloadAgree((int)UISettingEnums.DownloadEnums.All);
        }

        /// <summary>
        /// 부팅 경로의 설정 초기화 지점 — settings.json 로드(+최초 1회 마이그레이션)를 보장한다(멱등).
        /// 인트로 씬(IntroFlowController의 LoadSettings 단계)과 LoadSettings가 이 이음매를 쓴다.
        /// (구 이름 GetPlayerPref — 2026-08-15 개명, 읽기 원본은 settings.json 하나뿐)
        /// </summary>
        public static void EnsureSettingsLoaded()
        {
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();
        }

        /// <summary>
        /// 모든 설정을 초기화하고 기본값으로 로드합니다.
        /// </summary>
        public void ResetSettings()
        {
            // 설정 재구축 15(Stage 4 완료): 구 PlayerPrefs 전체 삭제 호출 제거.
            // 잠금 키까지 전부 마이그레이션된 지금은 1차 코드가 PlayerPrefs를 읽지 않으므로
            // 초기화에 필요하지 않다 — 오히려 ThirdParty(Reporter_*) 키까지 지우는 과잉 동작이었다.
            // (settings.json 초기화는 아래 ResetToDefaults가 전담)
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();   // 저장 경로(FilePath) 확보
            OpenMascotAI.Settings.SettingsService.ResetToDefaults();
            // 캐릭터 교체 시스템: 초기화가 currentId를 Lucia로 되돌리면 로드된 캐릭터와 어긋난다 — 현재 캐릭터를 보존
            var host = _gameManager != null ? _gameManager.CharacterHost : null;
            if (host != null && host.Current != null)
            {
                OpenMascotAI.Settings.SettingsService.Current.characters.currentId = host.Current.Id;
                OpenMascotAI.Settings.SettingsService.Save();
            }
            // ResetToDefaults가 Draft를 폐기하므로, 설정창이 열린 채일 때만 편집 사본을 다시 연다
            // (이후 미리보기가 Current를 직접 건드리지 않게 — 취소 복원 규칙 유지). 창이 닫혀 있으면
            // Draft를 만들지 않는다 — 정적 Draft가 씬 리로드를 넘어 살아남아 Active≠Current가 되는 것을 막는다.
            if (_settingController != null && _settingController.SettingsOpen)
                OpenMascotAI.Settings.SettingsService.BeginDraft();
            LoadSettings();
            if (S.Current.misc.debug) Debug.Log("설정이 초기화되었습니다.");
        }

        #endregion

        #region Monitoring & Location (모니터링 및 위치)

        // 구 OnGraphic(그래픽 재적용 호환 진입점)은 설정 재구축 17에서 삭제됐다 —
        // 코드·씬·프리팹 참조가 모두 0건이었고, 재적용은 GraphicsPanelController.LoadFromActive가 맡는다.

        /// <summary>
        /// 서버 모니터링 정보를 UI에 업데이트합니다. (GPU 정보 포함)
        /// </summary>
        public void OnMonitoringGuiServer(string status, GpuInfo[] gpus)
        {
            // 서버 상태 라벨(ServerStatusText)은 ServerClient.SetConnectedStatus가 단독 소유한다 —
            // 예전엔 여기서 status("success")로 덮어써 5초마다 "정상 · 서버 버전 …" 꼬리가 지워졌다(2026-08-21 리뷰).
            // status 인자는 호출부 호환을 위해 남겨 두고 쓰지 않는다.
            if (gpus == null) return;

            // GPU UI 풀링 처리
            for (int i = _gpuPool.Count; i < gpus.Length; i++)
            {
                var go = Instantiate(_settingController.VramStatus, _settingController.GpuInfoParent);
                var item = go.GetComponent<GpuVramItemUI>();
                if (item == null)
                {
                    item = go.AddComponent<GpuVramItemUI>();
                }
                // 다크 스킨 (P4 → 5차 T9): 프리팹 원본은 라이트 스킨이라, 씬 베이크가 닿지
                // 않는 런타임 생성 행만 여기서 개별 처리한다. 구 RuntimeReskinner 범용기는
                // T9에서 폐기됐고 이 프리팹에 유효하던 갈래만 컴포넌트로 이관했다.
                item.ApplyDarkSkin();
                _gpuPool.Add(item);
            }

            for (int i = 0; i < _gpuPool.Count; i++)
            {
                bool active = i < gpus.Length;
                var item = _gpuPool[i];
                if (item != null && item.gameObject.activeSelf != active)
                    item.gameObject.SetActive(active);
            }

            for (int i = gpus.Length - 1; i >= 0; i--)
            {
                int poolIndex = gpus.Length - 1 - i;
                var ui = _gpuPool[poolIndex];
                if (ui == null) continue;
                
                ui.transform.SetSiblingIndex(7);
                ui.UpdateView(gpus[i]);
            }
        }

        public void OnMonitoringGuiSql(int memory, bool memoryTime)
        {
            // SQL 모니터링 UI 업데이트 (현재 미사용)
        }

        /// <summary>
        /// Live2D 모델의 현재 위치를 저장합니다.
        /// [설정 재구축 Stage 4] 위치 기록의 유일한 경로 — 드래그·스케일 컨트롤러도 여기로 들어온다.
        /// </summary>
        public void SaveLive2DLocation(Vector3 live2dLimitBounds)
        {
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();   // 저장 경로 확보(멱등)
            var ch = OpenMascotAI.Settings.SettingsService.Current.CurrentCharacterState();
            ch.hasPosition = true;
            ch.posX = live2dLimitBounds.x;
            ch.posY = live2dLimitBounds.y;
            ch.posZ = live2dLimitBounds.z;
            if (S.Current.misc.debug)
                Debug.Log($"위치 저장완료 {live2dLimitBounds.x} : {live2dLimitBounds.y} : {live2dLimitBounds.z} ");
            OpenMascotAI.Settings.SettingsService.Save();
        }

        /// <summary>
        /// 저장된 Live2D 모델의 위치를 로드하고 적용합니다.
        /// 화면 밖으로 나갔을 경우 중앙으로 복구합니다.
        /// </summary>
        public void LoadLive2DLocation()
        {
            if (_gameManager.Live2DGameObject == null) return;   // 캐릭터 없이 기동(로드 실패)

            OpenMascotAI.Settings.SettingsService.EnsureInitialized();   // 아래 debug 읽기보다 앞서야 한다 (Task 16 리뷰 M1)

            var cam = _mainCam != null ? _mainCam : Camera.main;
            if (cam == null)
            {
                if (S.Current.misc.debug) Debug.LogWarning("Main Camera를 찾을 수 없습니다. 위치 로드를 건너뜁니다.");
                return;
            }

            // 캐릭터 평면(z=0)까지의 카메라 거리 — 씬 카메라와 같은 단일 출처(CameraRig, 스펙 2026-08-17 §2)
            Vector3 screenCenter = new Vector3(Screen.width / 2f, Screen.height / 2f, CameraRig.Distance);
            Vector3 worldCenter  = cam.ScreenToWorldPoint(screenCenter);

            // [캐릭터 교체] 위치 원본은 캐릭터별 상태(characters.states) — 미설정이면 화면 중앙
            // 저장 위치는 루트 위치(그대로 복원). 미설정 기본값은 "배치 기준점 = 화면 중앙"으로 루트를 역산(VRM은 발 피벗이라 반 키만큼 아래).
            var current = _gameManager.CharacterHost != null ? _gameManager.CharacterHost.Current : null;
            var defaultRoot = current != null ? current.RootPositionFor(worldCenter) : worldCenter;
            var ch = OpenMascotAI.Settings.SettingsService.Current.CurrentCharacterState();
            float x = ch.hasPosition ? ch.posX : defaultRoot.x;
            float y = ch.hasPosition ? ch.posY : defaultRoot.y;
            float z = ch.hasPosition ? ch.posZ : defaultRoot.z;

            if (S.Current.misc.debug)
                Debug.Log($"위치 불러오기 완료 : {worldCenter} / {x} : {y} : {z} ");

            // NaN 손상값 가드 (스펙 4절): NaN은 아래 화면 밖 비교가 전부 false로
            // 통과해 버리므로 transform 대입 전에 걸러 화면 밖과 동일하게 중앙 복구
            bool nanCorrupted = float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z);

            if (!nanCorrupted)
                _gameManager.Live2DGameObject.transform.position = new Vector3(x, y, z);

            var boundsCenter = CharacterBoundsUtil.CalculateBoundsCenter(_gameManager.Live2DGameObject);
            var screenResult = cam.WorldToScreenPoint(boundsCenter);

            bool outOfScreen = nanCorrupted ||
                               (screenResult.x < 0 || screenResult.x > Screen.width ||
                                screenResult.y < 0 || screenResult.y > Screen.height);

            if (outOfScreen)
            {
                if (S.Current.misc.debug) Debug.Log("화면 넘어감 → 중심으로 복구");
                _gameManager.Live2DGameObject.transform.position = defaultRoot;
            }

            // 3D: 순간이동 뒤 스프링본을 초기 자세로 되돌리고 위성 UI 고정 바운즈를 다시 잡는다(긴 머리가 튕기는 순간을 캡처하던 문제, 2026-08-18).
            if (current != null && current.Kind == OpenMascotAI.Characters.CharacterKind.Vrm)
            {
                current.VrmDriver?.ResetSpringBones();
                var bp = _gameManager.GetComponent<CharacterScreenBoundsProvider>();
                if (bp != null) bp.RecaptureStable();
            }
        }

        #endregion
    }
}
