// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SaveController.cs
// settings.json 저장·로드 보증(+부팅 때 저장 프레임 제한 일회 이관, K11)과 "바인딩 밖" 적용 항목(캐릭터 스케일·서버 입력창·잠금 라벨·다운로드 동의)·서버 GPU 카드 갱신·
// 캐릭터 위치 저장/복원을 맡는 MonoBehaviour. SettingController(열기/취소/확인)·ServerClient(gpu 응답)·드래그/스케일 컨트롤러·
// IntroFlowController(EnsureSettingsLoaded)·ProgramRebooter(ResetSettings)가 부른다.
// EN: Save/load facade over settings.json plus the few settings applied outside the binding system, the server GPU
//     card, and character position persistence. Called by SettingController, ServerClient, drag/scale controllers and the intro flow.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using OpenMascotAI.Live2D;
using OpenMascotAI.Server;
using OpenMascotAI.Windows;
using Debug = UnityEngine.Debug;
using S = OpenMascotAI.Settings.SettingsService;

using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.GUI.Lock;
namespace OpenMascotAI.GUI.SettingsUi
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

        /// <summary>GameManager에서 협력 매니저 참조와 메인 카메라를 캐시한다.</summary>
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
            DebugLog.Verbose("설정이 저장되었습니다.");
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
            // (부팅 시 잠금 스위치는 설정창을 열 때마다 저장값으로 맞춘다 — UiRuntimeBootstrap.Tabs.WireBootLockSwitch, C16)

            // 다운로드 동의 상태 초기화
            _toggleManager.IsSetDownloadAgree((int)UISettingEnums.DownloadEnums.All);
        }

        /// <summary>
        /// 부팅 경로의 설정 초기화 지점 — settings.json 로드(+최초 1회 마이그레이션)를 보장한다(멱등).
        /// 인트로 씬(IntroFlowController의 LoadSettings 단계)과 LoadSettings가 이 이음매를 쓴다.
        /// 업데이트 전 저사양 프리셋의 저장 프레임 제한 일회 이관(K11)도 여기서 한다 — 인트로 프레임 상한(IntroFlowController.ApplyFrameCap)과
        /// 메인 씬 그래픽 탭 로드(GameManager.Start → UiRuntimeBootstrap.Install → GraphicsPanelController.LoadFromActive)가 프레임 제한을 읽기 전이다.
        /// (구 이름 GetPlayerPref — 2026-08-15 개명, 읽기 원본은 settings.json 하나뿐)
        /// </summary>
        public static void EnsureSettingsLoaded()
        {
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();
            // UI 언어를 설정과 같은 이음매에서 맞춘다 — 인트로·메인 씬(에디터 직접 실행 포함) 모두 이 경로를 탄다(스펙 2026-09-15 ui-i18n §4-3)
            OpenMascotAI.GUI.Localize.LocBootstrap.Sync();
            // 프리셋 권장 fps는 프리셋을 고를 때와 같은 출처(GraphicsPresetAsset.suggestedFps). 판정은 설정 로드 뒤 첫 호출 한 번뿐이고(설정창을 열 때 다시 지나도 무해),
            // 표식이 서 있으면 아무것도 바꾸지 않는다.
            var presets = OpenMascotAI.Settings.GraphicsPresetLibrary.LoadDefault();
            OpenMascotAI.Settings.SettingsService.MigrateLegacyFrameLimit(
                presets != null ? new System.Func<int, int>(presets.SuggestedFpsOf) : null);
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
            // 자비스 "다시 묻지 않기"로 기억한 허용(confirm_allow.json)도 함께 비운다(C14) — 별도 파일이라 초기화해도 남아,
            // 초기화한 뒤에도 그 동작들이 확인 없이 실행됐다. 메모·타이머·루틴·별칭은 사용자 데이터라 남긴다.
            var jarvis = _gameManager != null ? _gameManager.JarvisHost : null;
            if (jarvis != null) jarvis.ClearRememberedConfirmations();
            // 캐릭터 교체 시스템: 초기화가 currentId를 기본 캐릭터 id로 되돌리면 로드된 캐릭터와 어긋난다 — 현재 캐릭터를 보존
            var host = _gameManager != null ? _gameManager.CharacterHost : null;
            if (host != null && host.Current != null)
            {
                OpenMascotAI.Settings.SettingsService.Current.characters.currentId = host.Current.Id;
                OpenMascotAI.Settings.SettingsService.Save();
            }
            // 'Windows를 켜면 함께 켜기'도 처음 값(꺼짐)으로 돌아갔다 — 자동 시작 등록(HKCU Run)도 그 값에 맞춘다. 기동은 켜져 있을 때만 다시
            // 등록하므로(TransparentApp) 여기서 맞추지 않으면 화면은 꺼짐인데 Windows와 함께 켜졌다(캐릭터 앱 C12 — 덩어리 3 M3C 설명서 검토에서 찾음).
            OpenMascotAI.Windows.Process.StartupRegistrar.Sync(OpenMascotAI.Settings.SettingsService.Current.misc.launchOnStartup);
            // ResetToDefaults가 Draft를 폐기하므로, 설정창이 열린 채일 때만 편집 사본을 다시 연다
            // (이후 미리보기가 Current를 직접 건드리지 않게 — 취소 복원 규칙 유지). 창이 닫혀 있으면
            // Draft를 만들지 않는다 — 정적 Draft가 씬 리로드를 넘어 살아남아 Active≠Current가 되는 것을 막는다.
            if (_settingController != null && _settingController.SettingsOpen)
                OpenMascotAI.Settings.SettingsService.BeginDraft();
            LoadSettings();
            DebugLog.Verbose("설정이 초기화되었습니다.");
        }

        #endregion

        #region Monitoring & Location (모니터링 및 위치)

        // 구 OnGraphic(그래픽 재적용 호환 진입점)은 설정 재구축 17에서 삭제됐다 —
        // 코드·씬·프리팹 참조가 모두 0건이었고, 재적용은 GraphicsPanelController.LoadFromActive가 맡는다.

        /// <summary>서버 그래픽카드 카드 갱신(스펙 2026-09-09 §4-4). 행은 풀링(생성 순서 = 표시 순서, 부모는 카드 안 GpuList),
        /// 안내 줄은 자동 선택 역할이 있을 때·GPU가 0개일 때만 보인다. 서버 상태 라벨은 ServerClient.SetConnectedStatus가
        /// 단독 소유한다(2026-08-21 리뷰) — 여기서 건드리지 않는다.</summary>
        public void OnMonitoringGuiServer(GpuInfo[] gpus, string[] autoRoles)
        {
            gpus ??= System.Array.Empty<GpuInfo>();
            for (int i = _gpuPool.Count; i < gpus.Length; i++)
            {
                var go = Instantiate(_settingController.VramStatus, _settingController.GpuInfoParent);
                OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(go);   // Vram.prefab 에셋의 구운 한국어 — 씬 스윕 뒤에 생긴다
                if (!go.TryGetComponent(out GpuVramItemUI item)) item = go.AddComponent<GpuVramItemUI>();   // '??' 대신 — 에디터의 컴포넌트 가짜 null(캐릭터 앱 C9, C7·C8 검토 후속 I-2)
                _gpuPool.Add(item);
            }
            for (int i = 0; i < _gpuPool.Count; i++)
            {
                var item = _gpuPool[i]; if (item == null) continue;
                bool active = i < gpus.Length;
                if (item.gameObject.activeSelf != active) item.gameObject.SetActive(active);
                if (active) item.UpdateView(gpus[i]);
            }
            var note = _settingController.GpuAutoNote;
            if (note != null)
            {
                string text = gpus.Length == 0 ? OpenMascotAI.Localization.Loc.T(OpenMascotAI.Layout.GpuCardFormat.WaitingForServer)
                                               : OpenMascotAI.Layout.GpuCardFormat.AutoNote(autoRoles);
                note.text = text;
                note.gameObject.SetActive(text.Length > 0);
            }
        }

        /// <summary>구 SQL 모니터링 표시 — 지금은 no-op(호환용).</summary>
        public void OnMonitoringGuiSql(int memory, bool memoryTime)
        {
            // SQL 모니터링 UI 업데이트 (현재 미사용)
        }

        /// <summary>
        /// Live2D 모델의 현재 위치를 저장합니다.
        /// [설정 재구축 Stage 4] 위치 기록의 유일한 경로 — 드래그·스케일 컨트롤러도 여기로 들어온다.
        /// 저장할 뜻이 있는 조작이 아니라 자동 기록이다(SettingsService.RecordCharacterPosition → SaveAuto) — settings.json을 못 읽은
        /// 세션에서 캐릭터를 끌어도 실파일(서버 주소·잠금·배치)을 기본값으로 덮지 않는다(D22).
        /// </summary>
        public void SaveLive2DLocation(Vector3 live2dLimitBounds)
        {
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();   // 저장 경로 확보(멱등)
            OpenMascotAI.Settings.SettingsService.RecordCharacterPosition(live2dLimitBounds.x, live2dLimitBounds.y, live2dLimitBounds.z);
            DebugLog.Verbose($"위치 저장완료 {live2dLimitBounds.x} : {live2dLimitBounds.y} : {live2dLimitBounds.z} ");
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
                DebugLog.Verbose("Main Camera를 찾을 수 없습니다. 위치 로드를 건너뜁니다.");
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

            DebugLog.Verbose($"위치 불러오기 완료 : {worldCenter} / {x} : {y} : {z} ");

            // NaN 손상값 가드 (스펙 4절): NaN은 아래 화면 밖 비교가 전부 false로
            // 통과해 버리므로 transform 대입 전에 걸러 화면 밖과 동일하게 중앙 복구
            bool nanCorrupted = float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z);

            if (!nanCorrupted)
                _gameManager.Live2DGameObject.transform.position = new Vector3(x, y, z);

            var boundsCenter = CharacterBoundsUtil.CalculateBoundsCenter(_gameManager.Live2DGameObject);
            var screenResult = cam.WorldToScreenPoint(boundsCenter);

            bool outOfScreen = nanCorrupted ||
                               OpenMascotAI.Layout.PlacementRules.IsOffScreen(
                                   screenResult.x, screenResult.y, Screen.width, Screen.height);

            if (outOfScreen)
            {
                DebugLog.Verbose("화면 넘어감 → 중심으로 복구");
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
