using System.Collections.Generic;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Characters;
using OpenMascotAI.Layout;
using OpenMascotAI.Live2D;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using OpenMascotAI.Status;
using OpenMascotAI.Windows;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI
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
    ///
    /// 경로는 전부 씬 YAML 실측 확인분이다 (5차 T8):
    /// - SettingPanel/NavRail/NavButtons (자식 12 = TabsEnum: Nav_Live2D/그래픽/서버/음성/기타/잠금/비밀번호/가이드/About/초기화/업데이트/디버그)
    /// - LogPanel/ToolBar/AllDeleteButton, LogPanel/ChatScroll/Viewport/Content
    /// - {SettingPanel,LogPanel}/ResizeGrip (Target/Window/MinSize 직렬화 완료)
    /// - TotalCanvas/Dimmers (직계) + 팝업 6종, 각 팝업의 ✕는 &lt;팝업&gt;/Alert/DialogClose
    /// - LogPanel/{AllDeleteAlert,FeedbackAlert}/Alert/DialogClose
    /// </summary>
    public static class UiRuntimeBootstrap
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
            // emotion(ThinkPanel)은 루트 Image가 꺼져 있어(T6 베이크) 레이캐스트 타겟이
            // 아니다 — 등록 불요. 이모지 위 클릭은 캐릭터 히트 판정/데스크톱 통과로 처리.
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
                    if (root != null)
                    {
                        scaleCtrl.Bind(root.transform, Vector3.one * next.BaseScale, bounds.WorldBounds);
                        if (sideBar != null) sideBar.SyncSliderFromFactor(scaleCtrl.Factor);
                        gm.SaveController.LoadLive2DLocation();
                    }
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
                (int)UISettingEnums.PanelsEnum.SettingPanel, "설정",
                settingCtrl == null ? (System.Action)null : () =>
                {
                    if (settingCtrl.SettingsOpen) settingCtrl.OnSettingsCancel();
                });
            var logRt = AttachWindow(panelManager,
                (int)UISettingEnums.PanelsEnum.LOGPanel, "로그",
                logCtrl == null ? (System.Action)null : () =>
                {
                    if (logCtrl.LogsOpen) logCtrl.OnLogs();
                });
            // 캐릭터 매핑 창 — ✕는 패널 비활성화(전용 컨트롤러 없이 창 자체가 상태를 갖지 않는다).
            var mappingRt = AttachWindow(panelManager, (int)UISettingEnums.PanelsEnum.CharacterMappingPanel, "캐릭터 매핑",
                () => PanelGo(panelManager, (int)UISettingEnums.PanelsEnum.CharacterMappingPanel)?.SetActive(false));

            // 창 올리기 상한 경계 — static 필드라 직렬화 대상이 아니다(코드 배선 필수).
            // Dimmers는 T6에서 TotalCanvas 직계로 독립했고, LockPanel은 그보다 뒤(위)라
            // 경계 하나로 팝업·잠금 둘 다 보호된다.
            var dimmers = canvasRect.Find("Dimmers");
            if (dimmers != null) DraggableWindow.TopBoundary = dimmers;
            else Debug.LogWarning("[UiBootstrap] Dimmers 미발견 — 창 올리기 경계 미설정");

            // ── 7) 리사이즈 그립 ────────────────────────────────────────────────
            WireResizeGrip(settingRt, clickThrough, "설정");
            WireResizeGrip(logRt, clickThrough, "로그");
            WireResizeGrip(mappingRt, clickThrough, "캐릭터 매핑");

            // ── 8) NavRail 탭 12개(= TabsEnum) ───────────────────────────────────────────────
            WireNavRail(settingRt, settingCtrl);

            // ── 9) 로그창 배선 (툴바 + 채팅 뷰) ─────────────────────────────────
            WireLogWindow(logRt, logCtrl);

            // ── 10) 팝업 ✕ 재배선 ──────────────────────────────────────────────
            var lockCtrl = gm.LockController != null
                ? gm.LockController : Object.FindFirstObjectByType<LockController>();
            WirePopupCloses(dimmers, logRt, lockCtrl, logCtrl, clickThrough);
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

            // ── 11-5) 생년월일 입력 (6차 F19) ──────────────────────────────────
            WireBirthDate(settingRt, gm.SettingController != null
                ? gm.SettingController : Object.FindFirstObjectByType<SettingController>());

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
            var tray = InstallTray(gm, host, settingCtrl, logCtrl, lockPanelGo, out var trayActions);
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
            charMenu.ShowMenu = screenPos => ContextMenu.Show(
                canvasRect, screenPos,
                ContextMenuModel.FromTray(TrayMenuModel.Build(trayActions)),
                charMenuFont);

            // ── 15) 설정 위젯 선언 바인딩 (설정 재구축 Stage 3) ─────────────────
            // 모든 위젯 배선(생년월일 포함)이 끝난 뒤에 1회. 설치기는 매번 새로 만든다 —
            // 재부팅으로 씬이 다시 로드되면 위젯이 전부 새 인스턴스라, 구 설치기를
            // 재사용하면 파괴된 위젯에 리스너를 단 껍데기가 남는다.
            var settingsBindings = new SettingsUi.SettingsBindingInstaller();
            settingsBindings.Install(gm);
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
            => CharacterUi.CharacterAlert.Show("캐릭터", "캐릭터를 불러오지 못했습니다. 설정 > 캐릭터 탭에서 '기본 캐릭터 복원'을 눌러 주세요.");

        /// <summary>비동기(VRM) 부팅 로드가 끝날 때까지 기다렸다가, 폴백까지 실패해 캐릭터가 없을 때만 알린다.</summary>
        static System.Collections.IEnumerator AlertIfBootLoadFails(OpenMascotAI.Characters.CharacterHost host)
        {
            while (host != null && host.IsLoading) yield return null;
            if (host != null && host.Current == null) ShowBootLoadFailedAlert();
        }

        // ─────────────────────────────────────────────────────────────────────
        // 신규 배선 (T8) — 베이크된 UI에 런타임 리스너/델리게이트 부착
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// NavRail 탭 버튼 12개(= TabsEnum) 배선. 씬 실측 경로 SettingPanel/NavRail/NavButtons —
        /// 자식은 생성 순서(= TabsEnum 순서) 그대로 Nav_Live2D / Nav_그래픽 / Nav_서버 /
        /// Nav_음성 / Nav_기타 / … / Nav_초기화 / Nav_업데이트 / Nav_디버그이며 각각 Button을 보유한다.
        ///
        /// tabButtons 리스트 자체는 T6이 이미 직렬화했지만(씬 YAML 실측 5건),
        /// 재대입해도 동일 참조라 무해하고 "탭 버튼의 권위 있는 출처는 NavRail"이라는
        /// 계약을 코드에 남긴다 — 씬 리스트가 드리프트해도 여기서 복구된다.
        /// onClick 리스너는 직렬화되지 않으므로(씬 실측: m_PersistentCalls 전부 빈 배열)
        /// 여기서 새로 붙이는 것이 유일한 배선이다.
        ///
        /// 선택 마커 동기화는 SettingController.TabSelected 단일 경로 — 발화점이
        /// TabInteractable(OnTab* 5종 + OnSettings 초기화의 공통 경유점)이라 프로그램적
        /// 탭 전환에도 마커가 따라온다. 초기 선택(Live2D)은 NavRailSelection.OnEnable이
        /// Select(0)으로 수행하므로 여기서 별도 호출하지 않는다.
        /// </summary>
        static void WireNavRail(RectTransform settingRt, SettingController settingCtrl)
        {
            if (settingRt == null) return;
            if (settingCtrl == null)
            {
                Debug.LogError("[UiBootstrap] SettingController 미발견 — NavRail 탭 배선 생략 "
                               + "(설정창 탭 전환 불능)");
                return;
            }

            var navRail = settingRt.Find("NavRail");
            var navButtonsRoot = navRail != null ? navRail.Find("NavButtons") : null;
            if (navButtonsRoot == null)
            {
                Debug.LogError("[UiBootstrap] SettingPanel/NavRail/NavButtons 미발견 — "
                               + "탭 배선 생략 (설정창 탭 전환 불능)");
                return;
            }

            var buttons = new List<Button>(navButtonsRoot.childCount);
            for (int i = 0; i < navButtonsRoot.childCount; i++)
            {
                var btn = navButtonsRoot.GetChild(i).GetComponent<Button>();
                if (btn != null) buttons.Add(btn);
            }
            if (buttons.Count != TabCount)
            {
                Debug.LogError($"[UiBootstrap] NavRail 탭 버튼 {buttons.Count}개 (기대 {TabCount}) — "
                               + "탭 배선 생략 (인덱스 어긋남이 엉뚱한 탭을 여는 것보다 안전)");
                return;
            }

            settingCtrl.ReplaceTabButtons(buttons);
            for (int i = 0; i < buttons.Count; i++)
            {
                int idx = i; // 클로저 캡처 고정
                buttons[i].onClick.AddListener(() => InvokeTab(settingCtrl, idx));
            }

            var selection = navRail.GetComponent<NavRailSelection>();
            if (selection != null) settingCtrl.TabSelected += selection.Select;
            else Debug.LogWarning("[UiBootstrap] NavRail에 NavRailSelection 없음 — 선택 마커 동기화 생략");
        }

        /// <summary>탭 인덱스 → SettingController.OnTab* (UISettingEnums.TabsEnum 순서).</summary>
        static void InvokeTab(SettingController sc, int index)
        {
            switch (index)
            {
                case 0: sc.OnTabLive2D(); break;
                case 1: sc.OnTabGrapic(); break;
                case 2: sc.OnTabServer(); break;
                case 3: sc.OnTabVoice(); break;
                case 4: sc.OnTabEtc(); break;
                // 5~9(잠금/비밀번호/가이드/About/초기화)는 탭 고유 부수효과가 없어
                // 인덱스 하나로 처리 (6차).
                default: sc.OnTabSimple(index); break;
            }
        }

        /// <summary>NavRail 탭 개수 — UISettingEnums.TabsEnum과 같아야 한다.</summary>
        static readonly int TabCount = System.Enum.GetValues(typeof(UISettingEnums.TabsEnum)).Length;

        /// <summary>
        /// 가이드 탭 본문 생성 (6차). 본문은 GuideViewer가 코드로 들고 있는 정적 섹션이라
        /// 씬에 굽지 않고 런타임에 그린다(채팅 행·컨텍스트 메뉴와 같은 성격).
        /// </summary>
        static void BuildGuideTab(RectTransform settingRt)
        {
            var content = settingRt.Find("ContentArea/Guide/Viewport/Content");
            if (content == null)
            {
                Debug.LogWarning("[UiBootstrap] 가이드 탭 Content 미발견 — 본문 생성 생략");
                return;
            }
            if (content.childCount > 0) return; // 이미 생성됨(중복 기동 방어)
            var font = FindFontIn(settingRt);
            // 6차 F15: 본문을 깃북에서 받아 그린다 — 문서를 고치면 재빌드 없이 반영된다.
            // 네트워크 실패 시 캐시 → 내장 요약본으로 스스로 폴백하므로 탭이 비지 않는다.
            GuideDocument.Load((RectTransform)content, font);
            Debug.Log("[UiBootstrap] 가이드 탭 — 깃북 문서 로드 시작");
        }

        /// <summary>
        /// 초기화 탭 버튼 배선 (6차). 팝업의 문구·확인 버튼은 AlartDimmer 프리팹 내부
        /// 오브젝트라 탭으로 옮길 수 없어(실측), 탭에는 안내 문구 + 버튼만 두고 버튼이
        /// 기존 확인 팝업을 띄운다. 되돌릴 수 없는 동작이라 확인 단계를 없애지 않는 편이 맞다.
        /// </summary>
        static void WireResetTab(RectTransform settingRt, ProgramRebooter rebooter)
        {
            var page = settingRt.Find("ContentArea/Reset");
            if (page == null)
            { Debug.LogWarning("[UiBootstrap] 초기화 탭 미발견 — 버튼 배선 생략"); return; }
            Transform row = null;
            foreach (var t in page.GetComponentsInChildren<Transform>(true))
                if (t.name == "ResetRow") { row = t; break; }
            var btn = row != null ? row.GetComponentInChildren<Button>(true) : null;
            if (btn == null)
            { Debug.LogError("[UiBootstrap] 초기화 탭 ResetRow/버튼 미발견 — 초기화 불능"); return; }
            if (rebooter == null)
            { Debug.LogError("[UiBootstrap] ProgramRebooter 미발견 — 초기화 버튼 죽음"); return; }
            btn.onClick.AddListener(rebooter.AlertDisplayReset);
            Debug.Log("[UiBootstrap] 초기화 탭 버튼 배선 완료 (확인 팝업 경유)");
        }

        /// <summary>설정창 '업데이트' 탭(베이크: UpdateTabBaker) 배선 — 버전 표시·최신 확인·지금 업데이트(재시작). 토글은 SettingsBindingInstaller.</summary>
        static void WireUpdateTab(RectTransform settingRt, GameObject host, System.Action restart)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Update") : null;
            if (page == null) { Debug.LogWarning("[UiBootstrap] 업데이트 탭 미발견 — 배선 생략"); return; }
            var ctrl = host.AddComponent<SettingsUi.UpdateTabController>();
            ctrl.Bind(page, restart);
        }

        /// <summary>설정창 '디버그' 탭(베이크: DebugTabBaker) 배선 — 성능/캐릭터/윈도우·입력 값과 로그 버퍼(필터·복사·지우기). 탭 활성 중에만 갱신.</summary>
        static void WireDebugTab(RectTransform settingRt, GameObject host, CharacterHost charHost,
            CharacterScreenBoundsProvider bounds, CharacterHitService hit, CharacterScaleController scaleCtrl, TransparentApp app)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Debug") : null;
            if (page == null) { Debug.LogWarning("[UiBootstrap] 디버그 탭 미발견 — 배선 생략"); return; }
            var ctrl = host.AddComponent<SettingsUi.DebugTabController>();
            ctrl.Bind(page, charHost, bounds, hit, scaleCtrl, app);
        }

        /// <summary>
        /// 잠금 탭 배선 (6차 F10). '잠금 활성화'는 팝업 대신 **같은 탭 안의 확인 카드**를
        /// 연다(사용자 요청: 버튼 아래 빈 영역을 쓰자). 팝업(AlartDimmerLock)의 문구·버튼은
        /// 프리팹 내부라 옮길 수 없어 확인 카드는 새로 만든 것이고, 씬의 팝업 열기 배선은
        /// 에디터에서 제거했다.
        /// </summary>
        static void WireLockTab(RectTransform settingRt, LockController lockCtrl)
        {
            var page = settingRt.Find("ContentArea/Lock");
            if (page == null) { Debug.LogWarning("[UiBootstrap] 잠금 탭 미발견 — 배선 생략"); return; }
            var confirm = FindByName(page, "ConfirmCard");
            var lockOn = FindByName(page, "LockOn");
            var ok = FindByName(page, "ConfirmOk");
            var cancel = FindByName(page, "ConfirmCancel");
            if (confirm == null || lockOn == null || ok == null || cancel == null)
            {
                Debug.LogError($"[UiBootstrap] 잠금 탭 구성 결손 — 확인카드 {confirm != null}, " +
                               $"잠금버튼 {lockOn != null}, 확인 {ok != null}, 취소 {cancel != null}");
                return;
            }
            var confirmGo = confirm.gameObject;
            confirmGo.SetActive(false);
            var lockBtn = lockOn.GetComponent<Button>();
            var okBtn = ok.GetComponent<Button>();
            var cancelBtn = cancel.GetComponent<Button>();
            if (lockBtn == null || okBtn == null || cancelBtn == null)
            { Debug.LogError("[UiBootstrap] 잠금 탭 버튼 컴포넌트 결손"); return; }

            lockBtn.onClick.AddListener(() => confirmGo.SetActive(true));
            cancelBtn.onClick.AddListener(() => confirmGo.SetActive(false));
            okBtn.onClick.AddListener(() =>
            {
                confirmGo.SetActive(false);
                // LockManagement(true)가 잠금 패널 표시·설정창 닫기·상태 저장을 모두 한다.
                if (lockCtrl != null) lockCtrl.LockManagement(true);
            });
            Debug.Log("[UiBootstrap] 잠금 탭 — 인라인 확인 배선 완료");
        }

        /// <summary>
        /// 비밀번호 탭 배선 (6차 F10). 팝업의 확인 버튼(Bottom)은 프리팹 내부라 못 옮겨
        /// 탭에 '변경' 버튼을 새로 만들었다 — 그게 없어서 비밀번호를 바꿀 수 없었다.
        /// </summary>
        static void WirePasswordTab(RectTransform settingRt, LockController lockCtrl)
        {
            var page = settingRt.Find("ContentArea/Password");
            if (page == null) { Debug.LogWarning("[UiBootstrap] 비밀번호 탭 미발견 — 배선 생략"); return; }
            var apply = FindByName(page, "PasswordApplyButton");
            var btn = apply != null ? apply.GetComponent<Button>() : null;
            if (btn == null)
            { Debug.LogError("[UiBootstrap] 비밀번호 '변경' 버튼 미발견 — 변경 불능"); return; }
            if (lockCtrl == null)
            { Debug.LogError("[UiBootstrap] LockController 미발견 — 비밀번호 변경 배선 실패"); return; }
            btn.onClick.AddListener(lockCtrl.LockPasswordChanger);
            Debug.Log("[UiBootstrap] 비밀번호 탭 — '변경' 버튼 배선 완료");
        }

        /// <summary>
        /// 스크린샷 포함 토글 배선 (6차 F16). 씬 UnityEvent 대신 런타임 배선을 쓰는 이유는
        /// 이 토글이 6차에 코드로 만들어진 것이라 씬 저작 배선이 없기 때문이다.
        /// </summary>
        static void WireCaptureToggle(RectTransform settingRt, ToggleManager toggleManager)
        {
            var row = FindByName(settingRt, "IsCaptureVisible");
            var toggle = row != null ? row.GetComponent<Toggle>() : null;
            if (toggle == null)
            { Debug.LogWarning("[UiBootstrap] 캡처 토글(IsCaptureVisible) 미발견 — 배선 생략"); return; }
            if (toggleManager == null)
            { Debug.LogError("[UiBootstrap] ToggleManager 미발견 — 캡처 토글이 죽는다"); return; }
            toggle.onValueChanged.AddListener(_ => toggleManager.IsCaptureVisibleController(true));
            Debug.Log("[UiBootstrap] 스크린샷 포함 토글 배선 완료");
        }

        /// <summary>비활성 자식까지 이름으로 찾는다 — 직계 Find는 카드 안쪽을 못 본다.</summary>
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>트레이 → 설정창 해당 탭 (6차). 잠금 중에는 차단(기존 가드 유지).</summary>
        static void OpenTab(SettingController sc, System.Func<bool> unlocked, UISettingEnums.TabsEnum tab)
        {
            if (!unlocked() || sc == null) return;
            sc.OpenAtTab((int)tab);
        }

        /// <summary>런타임 TMP 기본 폰트엔 한글이 없다 — 창 안의 기존 라벨에서 차용.</summary>
        static TMPro.TMP_FontAsset FindFontIn(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (t.font != null) return t.font;
            return null;
        }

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

            var chatScroll = logRt.Find("ChatScroll");
            var content = chatScroll != null ? chatScroll.Find("Viewport/Content") : null;
            var scrollRect = chatScroll != null ? chatScroll.GetComponent<ScrollRect>() : null;
            if (content != null && scrollRect != null) logCtrl.RebindChatView(content, scrollRect);
            else Debug.LogError("[UiBootstrap] LogPanel/ChatScroll 구조 결손 — 채팅 뷰 재배선 생략 "
                                + $"(ChatScroll={chatScroll != null}, Content={content != null}, "
                                + $"ScrollRect={scrollRect != null})");
        }

        /// <summary>
        /// 팝업 ✕(DialogClose) 재배선. DarkDialog.CreateClose가 만든 버튼의 onClick은
        /// AddListener라 직렬화되지 않는다 — 씬 실측으로 m_PersistentCalls가 8건 전부
        /// 빈 배열임을 확인했다(= 이 배선이 유일한 동작 경로).
        ///
        /// 경로: &lt;팝업 루트&gt;/Alert/DialogClose (씬 YAML 실측 — Dimmers 하위 6종 +
        /// 로그창 팝업 2종 = 8건). 동작은 DarkDialog와 동일하게 "팝업 SetActive(false)
        /// → onClose" 순서.
        ///
        /// LockPasswordChange만 onClose를 갖는다: 잠금 메뉴 재표시 없이 입력 3종 클리어
        /// + 오류 문구 숨김 + IME 해제만 수행(4차 리뷰 반영).
        ///
        /// **클릭스루 등록도 여기서 함께 한다** — 4차 F3에서 Dimmers가 SettingPanel을 떠나
        /// TotalCanvas 직계로 독립하면서, 트레이로 팝업만 띄웠을 때 설정 창 rect가 덮어주던
        /// 인터랙티브 판정이 사라졌다. 팝업은 풀스트레치라 활성 시 화면 전체를 덮으므로
        /// 개별 Register가 모달 정합(뒤 클릭 차단)을 만든다. 비활성 팝업은
        /// activeInHierarchy 가드로 판정에서 자연 제외된다.
        /// (Dimmers 루트 자체는 등록하지 않는다 — 항상 활성이라 화면이 영구
        /// 인터랙티브해져 데스크톱 클릭 통과가 죽는다.)
        /// </summary>
        static void WirePopupCloses(Transform dimmers, RectTransform logRt, LockController lockCtrl,
            LogController logCtrl, ClickThroughController clickThrough)
        {
            if (dimmers != null)
            {
                for (int i = 0; i < dimmers.childCount; i++)
                {
                    var popup = dimmers.GetChild(i);
                    if (clickThrough != null) clickThrough.Register(popup as RectTransform);
                    System.Action onClose = popup.name == "LockPasswordChange" && lockCtrl != null
                        ? lockCtrl.ClearPasswordChangeInputs : null;
                    WireDialogClose(popup, "Dimmers/" + popup.name, onClose);
                }
            }
            else Debug.LogError("[UiBootstrap] Dimmers 미발견 — 팝업 ✕ 재배선·클릭스루 등록 전부 생략");

            // 로그 팝업 2종은 로그창 내부 모달로 남아 있다 (LogPanel 직계 — 씬 실측).
            if (logRt == null) return;
            WireDialogClose(logRt.Find("AllDeleteAlert"), "LogPanel/AllDeleteAlert", null);
            // 피드백 팝업은 닫을 때 입력칸을 비워야 한다. 구 스킨 ✕(Head/Exit)가 씬 배선으로
            // EndRightAlertPanel을 부르던 몫인데, 그 ✕가 DialogClose와 중복이라 제거되면서
            // 여기로 옮겨왔다. 없으면 다음에 열 때 이전 입력이 남는다.
            WireDialogClose(logRt.Find("FeedbackAlert"), "LogPanel/FeedbackAlert",
                logCtrl != null ? (System.Action)logCtrl.EndRightAlertPanel : null);
        }

        /// <summary>팝업 1개의 ✕ 배선. <paramref name="path"/>는 진단 전용 경로 문자열 —
        /// 5차 T6에서 이름 오인(Shutdown vs Subject)으로 직계 Find가 조용히 null을 반환해
        /// 삭제가 no-op이 된 사고가 있었다. **미발견은 절대 무성으로 넘기지 않는다** —
        /// 팝업 루트 자체가 없는 경우와 ✕만 없는 경우를 구분해 각각 남긴다.</summary>
        static void WireDialogClose(Transform popup, string path, System.Action onClose)
        {
            if (popup == null)
            {
                Debug.LogWarning($"[UiBootstrap] 팝업 루트 미발견 — {path} (✕ 배선 생략)");
                return;
            }
            var closeTr = popup.Find("Alert/DialogClose");
            var btn = closeTr != null ? closeTr.GetComponent<Button>() : null;
            if (btn == null)
            {
                Debug.LogError($"[UiBootstrap] '{path}/Alert/DialogClose' 미발견 — "
                               + "팝업 ✕ 배선 생략 (해당 팝업은 ✕로 닫히지 않는다)");
                return;
            }
            var popupGo = popup.gameObject;
            btn.onClick.AddListener(() =>
            {
                popupGo.SetActive(false);
                onClose?.Invoke();
            });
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

        /// <summary>
        /// 리사이즈 그립 배선. 씬 실측: 창 직계 "ResizeGrip"에 WindowResizeGrip이 있고
        /// Target/Window/MinSize는 전부 직렬화 완료(설정 720×450 / 로그 560×400).
        /// 비직렬화분은 두 가지뿐 — System.Action인 OnResized(리사이즈 후 화면 재클램프)와
        /// ClickThroughController.ResizeGrips 등록(드래그가 그립 rect를 벗어나도 창을
        /// 인터랙티브 유지). 직렬화분은 결손 시에만 보정한다.
        /// </summary>
        static void WireResizeGrip(RectTransform windowRt, ClickThroughController clickThrough,
            string label)
        {
            if (windowRt == null) return;
            var gripTr = windowRt.Find("ResizeGrip");
            var grip = gripTr != null ? gripTr.GetComponent<WindowResizeGrip>() : null;
            if (grip == null)
            {
                Debug.LogError($"[UiBootstrap] {label} 창 ResizeGrip 미발견 — 크기 조절 불능");
                return;
            }
            var win = windowRt.GetComponent<DraggableWindow>();
            if (grip.Target == null) grip.Target = windowRt;       // 직렬화 결손 보정
            if (grip.Window == null) grip.Window = win;            // 직렬화 결손 보정
            if (win != null) grip.OnResized = win.ClampNowToScreen;
            if (clickThrough != null) clickThrough.ResizeGrips.Add(grip);
        }

        /// <summary>
        /// 입력창 표시 정책 저장값 정규화. 관할이 "아이콘/상태등 페이드"에서 "입력창 표시
        /// 정책"으로 축소되며(P6) 옵션이 3개(없음/일부만/전체) → 2개(항상/근접)로 줄었다.
        /// 드롭다운 옵션·라벨 텍스트는 T6이 씬에 구웠고, 구 저장값 매핑(0→0, 1·2→1)만
        /// 런타임 상태라 매 기동 접어 준다 — IconVisibilityController의 "1·2 동작 동일"
        /// 규칙 및 AppSettings.Normalize의 저장값 정규화와 동일하다.
        /// </summary>
        static void NormalizeIconFadeValue(GameManager gm)
        {
            var dm = gm.DropdownManager != null
                ? gm.DropdownManager : Object.FindFirstObjectByType<DropdownManager>();
            int idx = (int)UISettingEnums.DropDownEnum.IconFade;
            if (dm == null || dm.Dropdowns == null
                || idx >= dm.Dropdowns.Count || dm.Dropdowns[idx] == null)
            {
                Debug.LogWarning("[UiBootstrap] IconFade 드롭다운 미발견 — 저장값 정규화 생략");
                return;
            }
            dm.Dropdowns[idx].SetValueWithoutNotify(S.Current.chat.iconFade);
        }

        // ─────────────────────────────────────────────────────────────────────
        // 트레이
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// 트레이 메뉴 델리게이트를 기존 기능 경로로 배선하고 TrayIconService를 설치한다.
        /// 경로 근거 (실코드/씬 실측):
        /// - 설정/로그: SettingController.OnSettings / LogController.OnLogs
        /// - 마이크: StreamingSampleMic.OnButtonPressed, 상태 = IsRunning
        /// - 리얼톡: SettingController.OnClickRealTalk, 상태 = RuntimeState.IsRealTalk
        /// - 생각 모드: ToggleManager.IsThink, 상태 = RuntimeState.IsThink
        /// - 잠금: LockController.OnLockDimmer (잠금 실행/부팅 잠금 메뉴 팝업)
        /// - 가이드/About: InstructionController.OnInstruction / OnInstructionAboutMe
        /// - 비밀번호: LockController.OnLockPasswordChange
        ///   (팝업 3종은 Dimmers째 TotalCanvas 직계라 설정 창 선행 없이 단독 표시된다)
        /// - 설정 초기화: ProgramRebooter.AlertDisplayReset (AlartDimmerReset 확인 팝업)
        /// - 종료: ProgramShutdown.QuitGame(true) 즉시 종료 — 트레이 관례 유지
        /// - 재시작: 새 프로세스 기동(Process.Start) 성공 시에만 기존 종료 경로 호출
        /// </summary>
        /// <returns>설치를 시도한 TrayIconService (호출부가 Installed로 판단).</returns>
        static TrayIconService InstallTray(GameManager gm, GameObject host,
            SettingController settingCtrl, LogController logCtrl, GameObject lockPanelGo,
            out TrayMenuActions actionsOut)
        {
            var mic = gm.StreamingSampleMic != null
                ? gm.StreamingSampleMic : Object.FindFirstObjectByType<StreamingSampleMic>();
            var toggleManager = gm.ToggleManager != null
                ? gm.ToggleManager : Object.FindFirstObjectByType<ToggleManager>();
            var instruction = Object.FindFirstObjectByType<InstructionController>();
            var lockCtrl = gm.LockController != null
                ? gm.LockController : Object.FindFirstObjectByType<LockController>();
            var shutdown = gm.ProgramShutdown != null
                ? gm.ProgramShutdown : Object.FindFirstObjectByType<ProgramShutdown>();
            var rebooter = gm.ProgramRebooter != null
                ? gm.ProgramRebooter : Object.FindFirstObjectByType<ProgramRebooter>();
            var app = gm.TransparentApp;

            // 잠금 화면 중에는 종료/재시작 외 전부 차단 — 트레이·캐릭터 우클릭 메뉴가
            // 잠금(LockPanel) 우회 통로가 되면 안 된다. 메뉴 항목은 Locked로 회색 처리되고
            // (TrayMenuModel), 액션의 unlocked() 가드는 심층 방어로 남긴다.
            System.Func<bool> unlocked = () => lockPanelGo == null || !lockPanelGo.activeSelf;

            var actions = new TrayMenuActions
            {
                Locked = () => !unlocked(),
                OpenSettings = () => { if (unlocked() && settingCtrl != null) settingCtrl.OnSettings(); },
                OpenLogs = () => { if (unlocked() && logCtrl != null) logCtrl.OnLogs(); },
                ToggleMic = () => { if (unlocked() && mic != null) mic.OnButtonPressed(); },
                MicOn = () => mic != null && mic.IsRunning,
                ToggleRealTalk = () => { if (unlocked() && settingCtrl != null) settingCtrl.OnClickRealTalk(); },
                RealTalkOn = () => RuntimeState.IsRealTalk,
                ToggleThink = () => { if (unlocked() && toggleManager != null) toggleManager.IsThink(); },
                ThinkOn = () => RuntimeState.IsThink,
                ToggleDockLeft = () =>
                {
                    if (!unlocked()) return; // 잠금 중 설정 파일 기록 금지 (메뉴는 회색이지만 심층 방어)
                    // 도킹 실반영·부팅 로드는 StatusDock — 설정창 밖 직접 기록이라 즉시 저장한다.
                    // 설정창이 열려 있을 때의 커밋 안전성(Task 11 리뷰 I1): 확인 시
                    // SettingController.OnSettingsApply가 이 필드를 Draft로 이월한다
                    // (이월 목록에 필드를 추가할 때 그쪽도 함께 갱신할 것).
                    S.EnsureInitialized();
                    var misc = S.Current.misc;
                    misc.statusDockLeft = !misc.statusDockLeft;
                    S.Save();
                },
                DockLeft = () => S.Current.misc.statusDockLeft,
                // 6차: 팝업 내용이 항목별 탭으로 옮겨가 팝업은 더 이상 진입점이 아니다.
                // 트레이는 '설정창을 열고 해당 탭 선택'으로 동작한다 — 도착지만 바뀌고
                // 메뉴 구성은 그대로라 익숙함이 유지된다.
                OpenLock = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Lock),
                OpenGuide = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Guide),
                OpenAbout = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.About),
                OpenPassword = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Password),
                ResetSettings = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Reset),
                OpenUpdate = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Update),
                Restart = () =>
                {
                    if (s_restarting) return; // 이중 실행 가드 — 새 프로세스 2개 기동 방지
                    s_restarting = true;
#if !UNITY_EDITOR
                    if (!AppRelauncher.Relaunch(TrayIconService.ExecutablePath()))
                    {
                        s_restarting = false; // 기동 실패 — 현 프로세스 유지, 재시도 허용
                        return; // 새 프로세스가 못 떴으면 현 프로세스를 죽이지 않는다
                    }
#endif
                    QuitNow(shutdown);
                },
                Quit = () => QuitNow(shutdown),
            };

            // 캐릭터 우클릭 메뉴가 같은 액션 묶음을 쓴다 — 잠금 가드와 토글 상태 소스를 공유한다.
            actionsOut = actions;

            var tray = host.AddComponent<TrayIconService>();
            tray.Install(TrayMenuModel.Build(actions), "Lucia",
                app != null ? app.HWnd : System.IntPtr.Zero);
            return tray;
        }

        /// <summary>
        /// 생년월일 입력 배선 (6차 F19). 씬에는 년·월·일 드롭다운 세 개만 구워져 있고
        /// 옵션(연도 120개 등)은 여기서 채운다 — 목록을 씬에 굽으면 해가 바뀔 때마다
        /// 다시 구워야 한다.
        /// </summary>
        static void WireBirthDate(RectTransform settingRt, SettingController settingCtrl)
        {
            var year = FindByName(settingRt, "BirthYear");
            var month = FindByName(settingRt, "BirthMonth");
            var day = FindByName(settingRt, "BirthDay");
            if (year == null || month == null || day == null)
            {
                Debug.LogError($"[UiBootstrap] 생년월일 드롭다운 결손 — 년 {year != null}, " +
                               $"월 {month != null}, 일 {day != null}");
                return;
            }
            if (settingCtrl == null)
            { Debug.LogError("[UiBootstrap] SettingController 미발견 — 생년월일 값 연결 실패"); return; }

            var field = year.gameObject.AddComponent<BirthDateField>();
            field.Bind(year.GetComponent<TMPro.TMP_Dropdown>(),
                       month.GetComponent<TMPro.TMP_Dropdown>(),
                       day.GetComponent<TMPro.TMP_Dropdown>(),
                       System.DateTime.Now.Year);
            settingCtrl.BirthDateField = field;
            field.Value = S.Current.profile.birthDate;   // 저장값 반영 (첫 열기 전에도 맞게)
        }

        static void QuitNow(ProgramShutdown shutdown)
        {
            // 기존 종료 경로(ProgramShutdown.QuitGame(true) → Application.Quit) 사용 —
            // TransparentApp.OnApplicationQuit의 창 스타일 복원 등 정리 경로가 함께 돈다.
            if (shutdown != null) shutdown.QuitGame(true);
            else Application.Quit();
        }

        // ─────────────────────────────────────────────────────────────────────
        // 헬퍼
        // ─────────────────────────────────────────────────────────────────────

        static RectTransform FindRect(RectTransform root, string childName)
        {
            var t = root.Find(childName);
            if (t == null)
            {
                Debug.LogError($"[UiBootstrap] '{childName}'를 TotalCanvas에서 찾지 못함");
                return null;
            }
            return (RectTransform)t;
        }

        static GameObject PanelGo(PanelManager pm, int panelIndex)
        {
            if (pm.Panels == null || panelIndex < 0 || panelIndex >= pm.Panels.Count) return null;
            return pm.Panels[panelIndex];
        }

        /// <summary>
        /// 창 델리게이트 배선. 컴포넌트·크롬 구조·CloseButton 참조는 T6이 구웠으므로
        /// GetComponent로 취득만 한다(AddComponent·chrome.Build() 없음 — 구조는 씬이 출처).
        /// 배선하는 것은 비직렬화 2종뿐: WindowChrome.CloseAction(System.Action)과
        /// 저장 위치 복원(settings.json의 Windows 섹션 조회 — 런타임 상태).
        /// </summary>
        /// <returns>창 패널 RectTransform (결손 시 null).</returns>
        static RectTransform AttachWindow(PanelManager pm, int panelIndex, string label,
            System.Action close)
        {
            var panel = PanelGo(pm, panelIndex);
            if (panel == null)
            {
                Debug.LogError($"[UiBootstrap] {label} 창 패널 미배선 (Panels[{panelIndex}]) — 배선 생략");
                return null;
            }

            var chrome = panel.GetComponent<WindowChrome>();
            if (chrome != null) chrome.CloseAction = close;
            else Debug.LogError($"[UiBootstrap] {label} 창 WindowChrome 없음 — ✕ 닫기 배선 생략");

            var win = panel.GetComponent<DraggableWindow>();
            if (win != null)
            {
                // 저장 위치/크기 복원 — 저장값(settings.json)은 씬에 구울 수 없다(런타임 필수).
                // 패널이 비활성이라 OnEnable이 아직 안 돌았어도 안전(내부 rect 지연 획득).
                win.RestoreSavedPosition();
            }
            else Debug.LogError($"[UiBootstrap] {label} 창 DraggableWindow 없음 — 드래그/위치 복원 생략");

            if (panel.GetComponent<WindowAnimator>() == null)
                Debug.LogWarning($"[UiBootstrap] {label} 창 WindowAnimator 없음 — 등장/퇴장 애니메이션 생략");

            return (RectTransform)panel.transform;
        }

        static void PreAttachCanvasGroup(PanelManager pm, int panelIndex)
        {
            var panel = PanelGo(pm, panelIndex);
            if (panel != null) GetOrAddCanvasGroup(panel);
        }

        static CanvasGroup GetOrAddCanvasGroup(GameObject go)
        {
            var cg = go.GetComponent<CanvasGroup>();
            return cg != null ? cg : go.AddComponent<CanvasGroup>();
        }
    }
}
