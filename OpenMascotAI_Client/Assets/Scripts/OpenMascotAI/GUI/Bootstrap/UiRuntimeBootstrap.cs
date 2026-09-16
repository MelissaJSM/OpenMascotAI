using OpenMascotAI.Characters;
using OpenMascotAI.Layout;
using OpenMascotAI.Live2D;
using OpenMascotAI.Server;
using OpenMascotAI.Windows;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Log;
using OpenMascotAI.GUI.Guide;
using OpenMascotAI.GUI.Window;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.GUI.Satellite;
using OpenMascotAI.GUI.Lock;
using OpenMascotAI.Windows.Process;
using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>
    /// UI 런타임 부트스트랩 (5차 T8 — 구 UiRebuildInstaller의 슬림화 후신).
    ///
    /// **역할 변화**: 1~4차 공사에서는 "씬 무수정" 원칙 때문에 설치기가 런타임에 씬을
    /// 통째로 변형했다(캔버스 전환·rect 정규화·신 셸 생성·다크 스킨·재부모화·구식 숨김).
    /// 5차 T6(커밋 2aad426b)이 그 변형을 에디터에서 1회 수행해 MainScene에 직렬화했으므로
    /// (= "에디터 씬 = 실제 앱"), **구조를 만드는 코드는 전부 사라지고 동작을 배선하는
    /// 코드만 남는다.**
    ///
    /// 그래서 이 클래스는 딱 두 가지만 한다:
    /// 1) **컨트롤러 설치** — MonoBehaviour 컴포넌트라 씬에 굽지 않고 GameManager GO에
    ///    AddComponent 하는 쪽이 참조 배선(Camera.main·GameManager 필드)과 함께 한 곳에
    ///    모여 추적이 쉽다.
    /// 2) **비직렬화 배선 복구** — UnityEvent 런타임 리스너(AddListener)와 System.Action
    ///    델리게이트는 직렬화되지 않으므로 베이크된 UI는 "보이지만 동작하지 않는" 상태로
    ///    저장돼 있다. 여기서 다시 붙인다.
    ///
    /// **금지 사항**: 이 클래스는 씬 구조를 바꾸지 않는다. rect 정규화·재부모화·오브젝트
    /// 생성/삭제·스킨 적용은 전부 T6이 구웠다 — 여기에 다시 넣으면 씬과 코드가 이중
    /// 출처가 되어 T6 이전의 혼란으로 되돌아간다. (베이크 도구 UiBake/UiSceneAudit는
    /// 졸업하여 삭제됨 — 5차 리뷰 시점 커밋 기록 참고.)
    /// 예외 1건: 감정 카드(ThinkBalloonView)는 UiSprites의 절차 생성 스프라이트를 쓰므로 씬에 구울 수 없다 —
    /// 여기서 붙이고 EnsureBuilt가 ThinkCharacterImage 재부모화 + 자식 생성을 한다(스펙 2026-09-16).
    ///
    /// 경로는 전부 씬 YAML 실측 확인분이다 (5차 T8):
    /// - SettingPanel/NavRail/NavButtons (자식 14 = TabsEnum — 순서는 SettingTabOrderBaker.Order)
    /// - LogPanel/ToolBar/AllDeleteButton, LogPanel/ChatScroll/Viewport/Content
    /// - {SettingPanel,LogPanel}/ResizeGrip (Target/Window/MinSize 직렬화 완료)
    /// - TotalCanvas/Dimmers (직계) + 팝업 6종, 각 팝업의 ✕는 &lt;팝업&gt;/Alert/DialogClose
    /// - LogPanel/AllDeleteAlert/Alert/DialogClose
    /// </summary>
    public static partial class UiRuntimeBootstrap
    {
        // 재시작 이중 실행 가드 — 트레이 메뉴 연타/큐 중복 소비로 새 프로세스가
        // 2개 기동되는 사고 방지. 새 프로세스 기동 실패 시에만 해제(재시도 허용).
        static bool s_restarting;

        public static void Install(GameManager gm)
        {
            var panelManager = gm.PanelManager != null
                ? gm.PanelManager : Object.FindFirstObjectByType<PanelManager>();
            if (panelManager == null)
            {
                Debug.LogError("[UiBootstrap] PanelManager 없음 — 부트스트랩 중단");
                return;
            }
            var canvasRect = panelManager.CanvasRect;
            if (canvasRect == null)
            {
                Debug.LogError("[UiBootstrap] PanelManager.CanvasRect 미배선 — 부트스트랩 중단");
                return;
            }
            // 씬에 구운 텍스트를 UI 언어로 — 컨트롤러가 템플릿을 복제하기 전에 한다(복제본도 번역된 채로 나온다).
            // 캔버스의 씬 = MainScene(GameManager가 DontDestroyOnLoad여도 영향 없음). 스펙 2026-09-15 ui-i18n §4-5
            OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(canvasRect.gameObject.scene);
            OpenMascotAI.GUI.Localize.LocDebugProbe.EnsureInstalled();
            var cam = Camera.main;
            if (cam == null)
                Debug.LogError("[UiBootstrap] Camera.main 없음 — 위성 레이아웃 비활성 상태");

            // ── 1) 위성 UI 참조 취득 ────────────────────────────────────────────
            // 정규화(pivot/anchor (0,0))·이모티콘 배경 처리는 T6이 씬에 구웠다 — 참조만.
            var bubble = FindRect(canvasRect, "TalkingPanel");
            var input = FindRect(canvasRect, "TextInput");
            var emotion = FindRect(canvasRect, "ThinkPanel");
            var status = FindRect(canvasRect, "StatusPanel");

            // ── 2) 캐릭터/레이아웃 컨트롤러 ─────────────────────────────────────
            var host = gm.gameObject;
            var bounds = host.AddComponent<CharacterScreenBoundsProvider>();
            // 3D(VRM)는 포즈 종속 SkinnedMesh 바운즈 대신 안정 포즈 고정 박스 — 위성 UI 흔들림 방지
            bounds.StablePose = gm.CharacterHost != null && gm.CharacterHost.Current != null && gm.CharacterHost.Current.Kind == CharacterKind.Vrm;
            bounds.Bind(gm.Live2DGameObject, cam);

            var engine = host.AddComponent<SatelliteLayoutEngine>();
            engine.BoundsProvider = bounds;
            engine.Emotion = emotion;
            engine.Bubble = bubble;
            engine.InputField = input;
            engine.Status = null;                 // 상태등은 StatusDock이 상시 도킹 (P6)
            engine.Icons = new RectTransform[0];  // 액션 아이콘은 5차에서 삭제 — 트레이가 대체

            // 감정 카드(스펙 2026-09-16) — ThinkPanel 아래에 배경 카드를 런타임 구성.
            // ThinkPanel은 씬에서 비활성이라 AddComponent만으로는 Awake가 돌지 않는다 → EnsureBuilt를 직접 부른다.
            if (emotion != null)
            {
                var balloon = emotion.GetComponent<ThinkBalloonView>();
                if (balloon == null) balloon = emotion.gameObject.AddComponent<ThinkBalloonView>();
                balloon.Engine = engine;
                balloon.EnsureBuilt();
            }
            else Debug.LogWarning("[UiBootstrap] ThinkPanel 없음 — 감정 카드 미구성");   // loc-ignore

            // 상태등 도킹 (P6) — StatusPanel 자식 4개를 화면 좌/우 하단 코너에 상시 도킹.
            // HorizontalLayoutGroup 제거·자식 정규화는 T6이 씬에 구웠다(참조 수집만).
            if (status != null)
            {
                var lights = new RectTransform[status.childCount];
                for (int i = 0; i < status.childCount; i++)
                    lights[i] = (RectTransform)status.GetChild(i);
                var dock = host.AddComponent<StatusDock>();
                dock.Lights = lights;
                dock.Apply(S.Current.misc.statusDockLeft); // 첫 LateUpdate 전 즉시 1회 배치
            }

            var hit = host.AddComponent<CharacterHitService>();
            hit.Bind(gm.CharacterHost != null ? gm.CharacterHost.Current : null, cam);

            // ── 3) 클릭스루 ─────────────────────────────────────────────────────
            var clickThrough = host.AddComponent<ClickThroughController>();
            gm.ClickThrough = clickThrough; // 창 열기/닫기 경로(SettingController·LogController)의 RequestReevaluate 접근 경로
            clickThrough.HitService = hit;
            clickThrough.App = gm.TransparentApp;
            if (clickThrough.App == null)
                Debug.LogError("[UiBootstrap] TransparentApp 없음 — 클릭스루 비활성 (에디터에선 정상)");
            var snipping = gm.SnippingOverlay;
            clickThrough.SnippingOverlayRoot = snipping != null ? snipping.overlayRoot : null;

            // CanvasGroup은 T6이 구웠지만(입력창·상태등·창 2종), Register가 등록 시점에
            // 1회만 캐시하므로 결손 시 페이드 아웃 판정(alpha<0.5)이 영구히 죽는다.
            // 방어적 GetOrAdd를 Register보다 앞에 유지한다.
            if (input != null) GetOrAddCanvasGroup(input.gameObject);
            if (status != null)
                for (int i = 0; i < status.childCount; i++)
                    GetOrAddCanvasGroup(status.GetChild(i).gameObject);
            PreAttachCanvasGroup(panelManager, (int)UISettingEnums.PanelsEnum.SettingPanel);
            PreAttachCanvasGroup(panelManager, (int)UISettingEnums.PanelsEnum.LOGPanel);
            PreAttachCanvasGroup(panelManager, (int)UISettingEnums.PanelsEnum.CharacterMappingPanel);

            clickThrough.Register(bubble);
            clickThrough.Register(input);
            // emotion(ThinkPanel)은 루트 Image가 꺼져 있고(T6 베이크) 감정 카드(ThinkBalloonView)가
            // 만드는 그래픽도 전부 raycastTarget=false다 — 등록 불요. 이모지 위 클릭은 캐릭터 히트
            // 판정/데스크톱 통과로 처리. 카드에 레이캐스트 대상이 하나라도 생기면 EventSystem 폴백에
            // 걸려 카드가 바탕화면 클릭을 삼킨다.
            // StatusPanel은 자식(상태등) 단위로 등록 — 패널 rect를 통째로 등록하면
            // 상태등 사이 빈 영역이 클릭을 삼키는 유령 영역이 된다 (T12 리뷰).
            if (status != null)
                for (int i = 0; i < status.childCount; i++)
                    clickThrough.Register((RectTransform)status.GetChild(i));
            foreach (var panel in panelManager.Panels)
            {
                if (panel == null) continue; // OptionPanel 슬롯 등 5차 삭제분/미사용 슬롯
                if (bubble != null && panel == bubble.gameObject) continue;
                if (emotion != null && panel == emotion.gameObject) continue;
                if (status != null && panel == status.gameObject) continue;
                clickThrough.Register((RectTransform)panel.transform);
            }
            // CapturePanel은 Panels 목록에 없어 위 루프가 놓친다 — 캡처 갤러리 클릭이
            // 데스크톱으로 통과하지 않도록 별도 등록.
            var capture = canvasRect.Find("CapturePanel") as RectTransform;
            if (capture != null) clickThrough.Register(capture);
            else Debug.LogWarning("[UiBootstrap] CapturePanel 미발견 — 클릭스루 등록 생략");

            // ── 4) 드래그 / 스케일 ──────────────────────────────────────────────
            var lockPanelGo = PanelGo(panelManager, (int)UISettingEnums.PanelsEnum.LockPanel);

            // 잠금 화면 페이드 (사용자 승인: 인트로 스타일 0.3s) — 전체 화면이라 팝 스케일은 끔.
            // SetActive(true) 열기 경로는 OnEnable→Show 자동 재생, 닫기는 LockController가 Hide 호출.
            if (lockPanelGo != null && lockPanelGo.GetComponent<WindowAnimator>() == null)
            {
                var lockAnim = lockPanelGo.AddComponent<WindowAnimator>();
                lockAnim.ShowDuration = UiTheme.LockFadeDuration;
                lockAnim.HideDuration = UiTheme.LockFadeDuration;
                lockAnim.UsePopScale = false;
            }

            var drag = host.AddComponent<CharacterDragController>();
            drag.HitService = hit;
            drag.ClickThrough = clickThrough;
            drag.Model = gm.Live2DGameObject != null ? gm.Live2DGameObject.transform : null;
            drag.Cam = cam;
            drag.Save = gm.SaveController;
            clickThrough.Drag = drag; // 드래그 중 클릭스루 전환 방지

            // 파츠 매핑 터치 — 히트 파츠 ID(2D 드로어블 이름/3D 본 그룹)를 현재 캐릭터 매니페스트 파츠 그룹에 매칭(EmotialController.PlayTouch).
            // (게이트: 터치 모션 설정 토글 + 잠금 화면.)
            // 순서 주의: 이 구독은 CharacterMappingController.Bind(아래 17번, ~L382)보다 반드시 먼저 붙어야 한다.
            // 매핑 컨트롤러도 같은 CharacterClicked에 자기 핸들러를 달아 pick 모드 종료 시 SuppressTouch를 끄는데,
            // Action의 멀티캐스트는 구독 순서대로 호출되므로 순서가 뒤바뀌면 SuppressTouch가 아직 켜진 상태에서
            // 이 핸들러가 먼저 불려 pick 모드 중에도 터치 모션이 재생돼 버린다.
            drag.CharacterClicked += partId =>
            {
                if (!S.Current.character.touchMotion) return;
                if (lockPanelGo != null && lockPanelGo.activeSelf) return;
                var emotial = gm.EmotialController != null
                    ? gm.EmotialController : Object.FindFirstObjectByType<EmotialController>();
                if (emotial == null) return;
                emotial.PlayTouch(partId);
            };

            var scaleCtrl = host.AddComponent<CharacterScaleController>();
            scaleCtrl.HitService = hit;
            scaleCtrl.BoundsProvider = bounds;
            scaleCtrl.Engine = engine;
            scaleCtrl.ClickThrough = clickThrough; // UI 위 휠 줌 금지 게이트
            scaleCtrl.Save = gm.SaveController;
            var sideBar = gm.SideBarManager != null
                ? gm.SideBarManager : Object.FindFirstObjectByType<SideBarManager>();
            // 설정 재구축 Stage 4: 구 슬라이더 환산 범위 주입은 삭제 — 구 키 마이그레이션은
            // Stage 1(LegacyMigration)이 끝냈고 CharacterScaleController에 환산 경로가 없다.
            // baseScale은 factor 1 기준 원본 — 캐릭터 교체 시스템에서는 로더가 화면 높이에
            // 맞춰 정규화하며 계산한 LoadedCharacter.BaseScale이 그 원본이다.
            // (지역 변수 host는 위에서 GameManager GO를 가리키므로 charHost로 구분한다.)
            var charHost = gm.CharacterHost;
            var baseScale = charHost != null && charHost.Current != null
                ? Vector3.one * charHost.Current.BaseScale : Vector3.one;
            bounds.Recalculate(); // Bounds는 엔진 LateUpdate 구동 — Bind 전 명시 갱신 필수
            if (gm.Live2DGameObject != null)
                scaleCtrl.Bind(gm.Live2DGameObject.transform, baseScale, bounds.WorldBounds);
            if (sideBar != null)
            {
                sideBar.ScaleController = scaleCtrl; // ScrollbarController 위임 분기 활성화
                scaleCtrl.FactorChanged += sideBar.SyncSliderFromFactor;
                // Bind 내부의 초기 FactorChanged는 구독 전에 발화했으므로 1회 수동 동기화
                sideBar.SyncSliderFromFactor(scaleCtrl.Factor);
            }
            else
            {
                Debug.LogWarning(
                    "[UiBootstrap] SideBarManager 미발견 — 구 가산식 경로가 살아있어 이중 적용 위험");
            }

            // ── 캐릭터 교체 재바인드 ─────────────────────────────────────────
            // 초기 바인드는 위에서 끝났다. 교체 시 새 루트로 바운드·히트·드래그·스케일을 다시 묶고
            // 캐릭터별 위치·배율을 복원한다(스펙 §6.3).
            if (charHost != null)
                charHost.CharacterChanged += next =>
                {
                    var root = next != null ? next.Root : null;
                    bounds.StablePose = next != null && next.Kind == CharacterKind.Vrm;
                    bounds.Bind(root, cam);
                    hit.Bind(next, cam);
                    drag.Model = root != null ? root.transform : null;
                    bounds.Recalculate();
                    engine.MarkDirty(); // 새 바운즈로 위성 UI 즉시 재배치
                    if (root != null)
                    {
                        scaleCtrl.Bind(root.transform, Vector3.one * next.BaseScale, bounds.WorldBounds);
                        if (sideBar != null) sideBar.SyncSliderFromFactor(scaleCtrl.Factor);
                        gm.SaveController.LoadLive2DLocation();
                    }
                };

            // ── 표시 모니터 이동 뒤 위치 재검사 ─────────────────────────────────
            // 가로 모니터에서 둔 월드 좌표가 세로 모니터에선 화면 밖일 수 있다. 기동 시 LoadLive2DLocation은
            // 모니터 이동(코루틴)이 끝나기 전에 돌아 이전 해상도로 판정하므로, 이동 완료 뒤 한 번 더 돌린다.
            // 자동 복구 위치는 저장하지 않는다 — 원래 모니터로 돌아가면 저장 위치가 복원된다(스펙 2026-09-14 §3).
            if (gm.TransparentApp != null)
                gm.TransparentApp.DisplayMoved += () =>
                {
                    if (gm != null && gm.SaveController != null) gm.SaveController.LoadLive2DLocation();
                };

            // ── 5) 컨텍스트 메뉴 "위치 초기화" 델리게이트 ───────────────────────
            var logCtrl = gm.LogController != null
                ? gm.LogController : Object.FindFirstObjectByType<LogController>();
            if (logCtrl != null)
            {
                logCtrl.ResetPlacementAction = () =>
                {
                    // 스케일 먼저, 위치 나중 — ApplyFactor의 PreserveFoot가 발밑 오프셋
                    // ×(old−new)만큼 피벗을 재이동시키므로, 역순이면 스케일≠1일 때
                    // 중앙 복원이 어긋난다 (T14 주석 승계).
                    scaleCtrl.SetFromSlider(Layout.ScaleMath.FactorToSlider(1f));
                    // SetFromSlider는 notify:false — 슬라이더/텍스트는 수동 동기화
                    if (sideBar != null) sideBar.SyncSliderFromFactor(scaleCtrl.Factor);
                    drag.ResetPlacement(); // 스케일 확정 후 중앙 복원
                    RightClickVariable.Reset(); // Delete 경로와 동일 — 스테일 선택 해제
                };
            }
            else
            {
                Debug.LogWarning("[UiBootstrap] LogController 미발견 — 위치 초기화 항목 주입 생략");
            }

            var settingCtrl = gm.SettingController != null
                ? gm.SettingController : Object.FindFirstObjectByType<SettingController>();

            // ── 6) 창 2종 — 크롬 닫기 델리게이트 + 위치 복원 ────────────────────
            // 컴포넌트(DraggableWindow/WindowAnimator/WindowChrome)와 크롬 구조·CloseButton
            // 참조는 T6이 씬에 구웠다 — 여기서는 GetComponent + 비직렬화분만 배선한다.
            // ✕ 닫기 경로:
            // - 설정: OnSettings()는 토글식이라 부적합 — OnSettingsCancel()이 비토글
            //   닫기(저장 안 함·음성 재개·모션) 경로. SettingsOpen 가드는 Hide 애니메이션
            //   중 다른 경로로 이미 닫힌 경우 부작용 중복 재생 방지.
            // - 로그: 비토글 닫기 메서드가 없고 OnLogs()가 토글 유일 경로 — LogsOpen==true
            //   일 때만 호출해 사실상 "닫기"로만 동작시킨다.
            var settingRt = AttachWindow(panelManager,
                (int)UISettingEnums.PanelsEnum.SettingPanel, "설정",   // loc-ignore — 로그용 창 이름
                settingCtrl == null ? (System.Action)null : () =>
                {
                    if (settingCtrl.SettingsOpen) settingCtrl.OnSettingsCancel();
                });
            var logRt = AttachWindow(panelManager,
                (int)UISettingEnums.PanelsEnum.LOGPanel, "로그",   // loc-ignore — 로그용 창 이름
                logCtrl == null ? (System.Action)null : () =>
                {
                    if (logCtrl.LogsOpen) logCtrl.OnLogs();
                });
            // 캐릭터 매핑 창 — ✕는 패널 비활성화(전용 컨트롤러 없이 창 자체가 상태를 갖지 않는다).
            var mappingRt = AttachWindow(panelManager, (int)UISettingEnums.PanelsEnum.CharacterMappingPanel, "캐릭터 매핑",   // loc-ignore — 로그용 창 이름
                () => PanelGo(panelManager, (int)UISettingEnums.PanelsEnum.CharacterMappingPanel)?.SetActive(false));

            // 창 올리기 상한 경계 — static 필드라 직렬화 대상이 아니다(코드 배선 필수).
            // Dimmers는 T6에서 TotalCanvas 직계로 독립했고, LockPanel은 그보다 뒤(위)라
            // 경계 하나로 팝업·잠금 둘 다 보호된다.
            var dimmers = canvasRect.Find("Dimmers");
            if (dimmers != null) DraggableWindow.TopBoundary = dimmers;
            else Debug.LogWarning("[UiBootstrap] Dimmers 미발견 — 창 올리기 경계 미설정");

            // ── 7) 리사이즈 그립 ────────────────────────────────────────────────
            WireResizeGrip(settingRt, clickThrough, "설정");   // loc-ignore — 로그용 창 이름
            WireResizeGrip(logRt, clickThrough, "로그");   // loc-ignore — 로그용 창 이름
            WireResizeGrip(mappingRt, clickThrough, "캐릭터 매핑");   // loc-ignore — 로그용 창 이름

            // ── 8) NavRail 탭 14개(= TabsEnum) ───────────────────────────────────────────────
            WireNavRail(settingRt, settingCtrl);

            // ── 9) 로그창 배선 (툴바 + 채팅 뷰) ─────────────────────────────────
            WireLogWindow(logRt, logCtrl);

            // ── 10) 팝업 ✕ 재배선 ──────────────────────────────────────────────
            var lockCtrl = gm.LockController != null
                ? gm.LockController : Object.FindFirstObjectByType<LockController>();
            WirePopupCloses(dimmers, logRt, lockCtrl, clickThrough);
            // 캐릭터 메시지 팝업(✕는 위 WirePopupCloses가, 확인 버튼은 여기서).
            CharacterUi.CharacterAlert.Wire(dimmers);

            // ── 11) 가이드 인앱 뷰어 ────────────────────────────────────────────
            WireGuideButton(dimmers, canvasRect);

            // ── 11-1) 가이드 탭 본문 (6차) — 정적 섹션을 런타임에 그린다 ────────
            BuildGuideTab(settingRt);

            // ── 11-2) 초기화 탭 버튼 (6차) — 기존 확인 팝업을 띄운다 ───────────
            WireResetTab(settingRt, gm.ProgramRebooter != null
                ? gm.ProgramRebooter : Object.FindFirstObjectByType<ProgramRebooter>());

            // ── 11-3) 잠금·비밀번호 탭 배선 (6차 F10) ──────────────────────────
            WireLockTab(settingRt, lockCtrl);
            WirePasswordTab(settingRt, lockCtrl);

            // ── 11-4) 스크린샷 포함 토글 (6차 F16) ─────────────────────────────
            WireCaptureToggle(settingRt, gm.ToggleManager != null
                ? gm.ToggleManager : Object.FindFirstObjectByType<ToggleManager>());

            // ── 12) 입력창 표시 정책 저장값 정규화 ──────────────────────────────
            // 드롭다운 옵션·행 라벨 재작성은 T6이 씬에 구웠다. 구 3옵션 시절 저장값(2)을
            // 2옵션 체계(0/1)로 접는 정규화는 AppSettings.Normalize가 로드 시 끝내므로,
            // 여기서는 확정값을 드롭다운에 표시만 한다.
            NormalizeIconFadeValue(gm);

            // ── 13) 근접 기반 입력창 표시 ───────────────────────────────────────
            var iconVis = host.AddComponent<IconVisibilityController>();
            iconVis.BoundsProvider = bounds;
            iconVis.Fade = gm.FadeControllerUser != null
                ? gm.FadeControllerUser : Object.FindFirstObjectByType<FadeControllerUser>();
            if (input != null)
                iconVis.InputGroup = GetOrAddCanvasGroup(input.gameObject);

            // ── 14) 시스템 트레이 + 작업표시줄 숨김 ─────────────────────────────
            // 5차에서 캐릭터 곁 액션 아이콘이 삭제돼 트레이가 유일한 진입점이다
            // (폴백 복원 경로도 함께 제거 — 아이콘 오브젝트 자체가 씬에 없다).
            var tray = InstallTray(gm, host, settingCtrl, logCtrl, lockPanelGo, drag, out var trayActions);
            var app = gm.TransparentApp;
            // 진입점 상실 방지 — 트레이 설치 성공 시에만 작업표시줄에서 숨긴다.
            if (tray != null && tray.Installed && app != null) app.EnableToolWindow();

            // ── 14-2) 업데이트 탭 — 재시작 액션을 트레이와 공유(이중 실행 가드 포함)
            WireUpdateTab(settingRt, host, trayActions != null ? trayActions.Restart : null);

            // ── 14-3) 디버그 탭 — 성능/캐릭터/윈도우·입력/로그(탭 활성 중에만 갱신)
            WireDebugTab(settingRt, host, charHost, bounds, hit, scaleCtrl, app);

            // ── 14-1) 캐릭터 우클릭 메뉴 (트레이 액션 공유) ─────────────────────
            // 캐릭터 우클릭 → 트레이와 동일한 메뉴. 항목은 열 때마다 새로 만들어야
            // 토글 체크 표시가 현재 상태를 따른다(캐시하면 첫 값으로 굳는다).
            var charMenuFont = FindFontIn(canvasRect);
            var charMenu = host.AddComponent<CharacterContextMenuController>();
            charMenu.HitService = hit;
            charMenu.ClickThrough = clickThrough;
            charMenu.Drag = drag;
            charMenu.ShowMenu = screenPos => OpenMascotAI.GUI.Widgets.ContextMenu.Show(
                canvasRect, screenPos,
                ContextMenuModel.FromTray(TrayMenuModel.Build(trayActions)),
                charMenuFont);

            // ── 15) 설정 위젯 선언 바인딩 (설정 재구축 Stage 3) ─────────────────
            // 모든 위젯 배선이 끝난 뒤에 1회. 설치기는 매번 새로 만든다 —
            // 재부팅으로 씬이 다시 로드되면 위젯이 전부 새 인스턴스라, 구 설치기를
            // 재사용하면 파괴된 위젯에 리스너를 단 껍데기가 남는다.
            var settingsBindings = new SettingsUi.SettingsBindingInstaller();
            settingsBindings.Install(gm);
            // ── 15-1) 자비스 모드 — 호스트 설치 + 설정 탭 조립 ─────────────────
            // 설치 직후·LoadAll 직전에 끼운다: 탭이 등록하는 바인딩도 아래 1회 LoadAll을 함께 타야
            // 저장값이 토글/순환 버튼에 반영된다. 확인 패널은 Dimmers 아래에 만들어지므로
            // 팝업 ✕ 재배선(WirePopupCloses)·ClickThrough 등록이 끝난 뒤여야 한다.
            WireJarvis(gm, host, settingRt, dimmers, settingsBindings);
            // ── 15-2) 내 목소리만 듣기 — 음성 탭 카드 + 일회성 녹음기 (WireVoiceSpeaker) ────
            WireVoiceSpeaker(gm, host, settingRt, settingsBindings);
            // ── 15-3) 사운드 탭 — 출력 장치·볼륨·소리 테스트 (WireSoundTab) ────
            WireSoundTab(gm, host, settingRt, settingsBindings);
            gm.SettingsBindings = settingsBindings;
            // 부팅 순서상 SaveController.LoadSettings는 여기보다 앞서 끝났다(그때는
            // SettingsBindings가 null이라 위젯 동기화를 건너뛴다) — 저장값 → 위젯·엔진
            // 반영은 이 1회 LoadAll이 담당한다(그래픽 적용 포함).
            settingsBindings.LoadAll(gm);

            // ── 16) 캐릭터 카드 (캐릭터 탭 최상단 블록) ─────────────────────────
            // 설정창 Draft/Apply/Cancel 대상이 아니라 즉시 반영·즉시 저장이므로
            // SettingsBindings가 아니라 전용 컨트롤러가 직접 배선한다(스펙 예외).
            var charCardTr = settingRt != null ? settingRt.Find("ContentArea/Menu/Viewport/Content/CharacterCard") : null;
            if (charCardTr != null && charHost != null)
            {
                var cardCtrl = host.AddComponent<CharacterUi.CharacterCardController>();
                // settingRt를 넘기는 이유: 매핑 창 첫 열기 위치를 설정창 오른쪽으로 잡기 위해(씬 기본 위치는 정확히 겹친다).
                cardCtrl.Bind(charHost, scaleCtrl, charCardTr, mappingRt != null ? mappingRt.gameObject : null, settingRt);
                gm.CharacterCard = cardCtrl;

                // 3D 뷰(회전·조명)는 설정창 안의 컨트롤이지만 Draft가 아니라 Current에 직접 쓴다 —
                // `characters` 섹션이 통째로 Draft 계약 밖이기 때문이다(CarryOverExternalFields).
                // 그래서 확인/취소를 스스로 따라가도록 설정창 수명에 묶어 준다(2026-08-19).
                if (settingCtrl != null)
                {
                    settingCtrl.SettingsOpened += cardCtrl.BeginSettingsSession;
                    settingCtrl.SettingsCommitted += cardCtrl.CommitSettingsSession;
                    settingCtrl.SettingsReverted += cardCtrl.RevertSettingsSession;
                }
                else Debug.LogWarning("[UiBootstrap] SettingController 없음 — 3D 뷰 취소 원복 미배선");
            }
            else Debug.LogWarning("[UiBootstrap] CharacterCard 미발견 — 캐릭터 블록 배선 생략(베이커 미실행?)");

            // ── 16-1) 감정 이미지 카드 (캐릭터 카드 바로 아래) — 즉시 반영·즉시 저장(스펙 2026-08-16 §5) ──
            var emoCardTr = settingRt != null ? settingRt.Find("ContentArea/Menu/Viewport/Content/EmotionImageCard") : null;
            if (emoCardTr != null && charHost != null)
            {
                var emoCtrl = host.AddComponent<CharacterUi.EmotionImageCardController>();
                emoCtrl.Bind(charHost, logCtrl, emoCardTr);
            }
            else Debug.LogWarning("[UiBootstrap] EmotionImageCard 미발견 — 감정 이미지 블록 배선 생략(베이커 미실행?)");
            // 채팅 프로필 즉시 갱신 — 로그 창을 열어 둔 채 캐릭터/슬롯 이미지가 바뀌는 경우.
            if (logCtrl != null && charHost != null) logCtrl.AttachCharacterHost(charHost);

            // 매핑 창 컨트롤러 — 컴포넌트와 행 프리팹 참조는 CharacterUiBaker가 씬에 구워 둔다.
            // (프리팹이 Resources 밖이라 런타임 생성으로는 참조를 얻을 수 없다.)
            if (mappingRt != null && charHost != null)
            {
                var mapCtrl = mappingRt.GetComponent<CharacterUi.CharacterMappingController>();
                var emotial = gm.EmotialController != null
                    ? gm.EmotialController : Object.FindFirstObjectByType<EmotialController>();
                if (mapCtrl != null) mapCtrl.Bind(charHost, emotial, drag);
                else Debug.LogWarning("[UiBootstrap] CharacterMappingController 미부착 — 베이커 재실행 필요");
            }

            // ── 17) 부팅 시 캐릭터 로드 실패 알림 — VRM은 비동기 로드라 지금 Current==null일 수 있다(IsLoading). 로드가 끝난 뒤에도 없을 때만 알린다.
            if (charHost != null && charHost.Current == null)
            {
                if (!charHost.IsLoading) ShowBootLoadFailedAlert();
                else gm.StartCoroutine(AlertIfBootLoadFails(charHost));
            }

#if UNITY_EDITOR
            // 에디터 전용 진입점 — TrayIconService는 #if !UNITY_EDITOR 게이트라 플레이
            // 모드에서 Installed가 항상 false다. 구 아이콘 폴백이 사라진 5차 이후로는
            // 진입 수단이 0이 되므로 단축키로 대체한다 (F9 설정 / F10 로그).
            var hotkeys = host.AddComponent<EditorPlayHotkeys>();
            hotkeys.OpenSettings = () => { if (settingCtrl != null) settingCtrl.OnSettings(); };
            hotkeys.OpenLogs = () => { if (logCtrl != null) logCtrl.OnLogs(); };
#endif
        }

        static void ShowBootLoadFailedAlert()
            => CharacterUi.CharacterAlert.Show(OpenMascotAI.Localization.Loc.T("캐릭터"), OpenMascotAI.Localization.Loc.T("캐릭터를 불러오지 못했습니다. 설정 > 캐릭터 탭에서 '기본 캐릭터 복원'을 눌러 주세요."));

        /// <summary>비동기(VRM) 부팅 로드가 끝날 때까지 기다렸다가, 폴백까지 실패해 캐릭터가 없을 때만 알린다.</summary>
        static System.Collections.IEnumerator AlertIfBootLoadFails(OpenMascotAI.Characters.CharacterHost host)
        {
            while (host != null && host.IsLoading) yield return null;
            if (host != null && host.Current == null) ShowBootLoadFailedAlert();
        }

        // ─────────────────────────────────────────────────────────────────────
        // 배선 — 창/탭/트레이/유틸 파트로 이관되지 않은 잔여분(로그창·가이드 버튼)
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// 로그창 배선. 씬 실측 경로:
        /// - LogPanel/ToolBar/AllDeleteButton (Button) → LogController.AlertDisplay
        ///   (무인자 — 확인/취소는 씬 배선 DeleteAllLogs(bool)가 처리)
        /// - LogPanel/ChatScroll (ScrollRect) + LogPanel/ChatScroll/Viewport/Content
        /// RebindChatView는 T6이 구운 값과 동일 참조라 실질 no-op이지만(기존 자식 이송
        /// 분기도 chatContainer == newChatContainer라 건너뛴다), 씬 참조가 드리프트했을
        /// 때 런타임에 바로잡는 안전망으로 유지한다.
        /// </summary>
        static void WireLogWindow(RectTransform logRt, LogController logCtrl)
        {
            if (logRt == null) return;
            if (logCtrl == null)
            {
                Debug.LogError("[UiBootstrap] LogController 미발견 — 로그창 배선 생략");
                return;
            }

            var allDeleteTr = logRt.Find("ToolBar/AllDeleteButton");
            var allDelete = allDeleteTr != null ? allDeleteTr.GetComponent<Button>() : null;
            if (allDelete != null) allDelete.onClick.AddListener(logCtrl.AlertDisplay);
            else Debug.LogError("[UiBootstrap] LogPanel/ToolBar/AllDeleteButton 미발견 — "
                                + "전체 삭제 배선 생략");

            // '대화만 보기' — 시스템이 먼저 말을 건 턴(알림 감지·화면 관찰)을 숨긴다.
            // 저장값을 먼저 넣고 리스너를 건다: SetIsOnWithoutNotify라 초기 주입이
            // SetConversationOnly를 발화시키지 않는다(창을 열 때마다 저장이 도는 것 방지).
            var filterTr = logRt.Find("ToolBar/ConversationOnly");
            var filter = filterTr != null ? filterTr.GetComponent<Toggle>() : null;
            if (filter != null)
            {
                filter.SetIsOnWithoutNotify(S.Current.misc.logConversationOnly);
                filter.onValueChanged.AddListener(logCtrl.SetConversationOnly);
            }
            else Debug.LogWarning("[UiBootstrap] LogPanel/ToolBar/ConversationOnly 미발견 "
                                  + "(LogToolbarBaker 재실행 필요) — '대화만 보기' 배선 생략");

            var chatScroll = logRt.Find("ChatScroll");
            var content = chatScroll != null ? chatScroll.Find("Viewport/Content") : null;
            var scrollRect = chatScroll != null ? chatScroll.GetComponent<ScrollRect>() : null;
            if (content != null && scrollRect != null) logCtrl.RebindChatView(content, scrollRect);
            else Debug.LogError("[UiBootstrap] LogPanel/ChatScroll 구조 결손 — 채팅 뷰 재배선 생략 "
                                + $"(ChatScroll={chatScroll != null}, Content={content != null}, "
                                + $"ScrollRect={scrollRect != null})");
        }

        /// <summary>
        /// 가이드 팝업의 '설명서' 버튼을 인앱 뷰어(GuideViewer)로 배선 (4차 F5, R2).
        /// 구 씬 배선(OnInstructionWebSite)은 T6 베이크에서 이미 제거됐지만(씬 실측:
        /// m_PersistentCalls 빈 배열), 미래에 퍼시스턴트 리스너가 되살아나도 웹 이동이
        /// 중복 실행되지 않도록 onClick 이벤트 인스턴스째 교체하는 기존 패턴을 유지한다.
        /// 기존 URL 경로는 뷰어 하단 '웹 문서 열기' 보조 버튼으로 살린다.
        /// </summary>
        static void WireGuideButton(Transform dimmers, RectTransform canvasRect)
        {
            var guideTr = dimmers != null ? dimmers.Find("InstructionDimmer/Alert/Guide") : null;
            var guideBtn = guideTr != null ? guideTr.GetComponent<Button>() : null;
            if (guideBtn == null)
            {
                Debug.LogWarning("[UiBootstrap] 설명서 버튼(InstructionDimmer/Alert/Guide) 미발견 "
                                 + "— 인앱 뷰어 배선 생략");
                return;
            }
            var instructionCtrl = Object.FindFirstObjectByType<InstructionController>();
            System.Action openWeb = instructionCtrl != null
                ? instructionCtrl.OnInstructionWebSite : (System.Action)null;
            // 폰트는 버튼 라벨("설명서")에서 차용 — 런타임 TMP 기본 폰트에는 한글이 없다.
            var guideLabel = guideTr.GetComponentInChildren<TMPro.TMP_Text>(true);
            var guideFont = guideLabel != null ? guideLabel.font : null;
            guideBtn.onClick = new Button.ButtonClickedEvent();
            guideBtn.onClick.AddListener(() => GuideViewer.Show(canvasRect, guideFont, openWeb));
        }
    }
}
