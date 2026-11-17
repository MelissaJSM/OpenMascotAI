// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.Core.cs
// UiRuntimeBootstrap의 핵심 조립 조각 — InstallContext 정의, PrepareShell(준비), 캐릭터/레이아웃 컨트롤러,
// 클릭스루, 드래그/스케일(+캐릭터 교체 재바인드), 설정 위젯 바인딩(+자비스/음성/사운드 탭·1회 LoadAll),
// 캐릭터 카드·감정 이미지 카드·매핑 창, 부팅 로드 실패 알림, 에디터 단축키. 전부 Install()이 순서대로 부른다.
// EN: Core assembly slice of UiRuntimeBootstrap — defines InstallContext and the stages for character/layout
//     controllers, click-through, drag/scale, settings bindings (+ one LoadAll), character cards and the
//     boot-load-failure alert. All entered from Install().
// ──────────────────────────────────────────────────────────────────────────────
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
    /// UiRuntimeBootstrap의 핵심 조립 부분(partial, 2026-09-17 T6) — 준비 단계(PanelManager/캔버스
    /// 취득·현지화)·캐릭터/레이아웃 컨트롤러·클릭스루·드래그/스케일·설정 위젯 바인딩·캐릭터 카드/
    /// 감정 이미지 카드/매핑 컨트롤러·부팅 실패 알림을 담당한다.
    ///
    /// <see cref="InstallContext"/>는 Install()이 원래 하나의 메서드였을 때 쓰던 지역 변수를
    /// 구간(partial 메서드) 사이에 넘기기 위한 컨테이너다 — 대부분의 변수(호스트·컨트롤러 참조·
    /// 창 RectTransform 등)가 준비 단계부터 마지막 단계까지 폭넓게 쓰여 매개변수 3개로는 못 좁혀서
    /// (스펙 2026-09-17 client-topic-folders §Task 6) 필드로 묶었다.
    /// </summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>Install() 각 구간이 공유하는 생성물 — 구간(부트스트랩 partial 메서드) 간 인자 전달용.</summary>
        sealed class InstallContext
        {
            // ── PrepareShell이 채움 ──
            /// <summary>씬 패널 매니저(gm.PanelManager 또는 Find).</summary>
            public PanelManager PanelManager;
            /// <summary>TotalCanvas — 모든 UI 탐색의 루트.</summary>
            public RectTransform CanvasRect;
            /// <summary>Camera.main(에디터 결손 시 null — 위성 레이아웃 비활성).</summary>
            public Camera Cam;
            /// <summary>말풍선(TalkingPanel).</summary>
            public RectTransform Bubble;
            /// <summary>채팅 입력창(TextInput).</summary>
            public RectTransform Input;
            /// <summary>감정 카드 루트(ThinkPanel).</summary>
            public RectTransform Emotion;
            /// <summary>상태등 패널(StatusPanel) — 자식 단위로 도킹/클릭스루 등록.</summary>
            public RectTransform Status;
            // ── InstallCharacterControllers ──
            /// <summary>런타임 컨트롤러를 AddComponent 하는 GO(= GameManager GO).</summary>
            public GameObject Host;
            /// <summary>캐릭터 화면 바운즈 제공자.</summary>
            public CharacterScreenBoundsProvider Bounds;
            /// <summary>위성 UI(말풍선·입력창·감정 카드) 배치 엔진.</summary>
            public SatelliteLayoutEngine Engine;
            /// <summary>캐릭터 히트 판정 서비스.</summary>
            public CharacterHitService Hit;
            // ── InstallClickThrough / InstallDragAndScale ──
            /// <summary>클릭스루 판정기(gm.ClickThrough에도 대입).</summary>
            public ClickThroughController ClickThrough;
            /// <summary>잠금 패널 GO — 트레이/메뉴의 unlocked() 가드 기준.</summary>
            public GameObject LockPanelGo;
            /// <summary>캐릭터 드래그 컨트롤러.</summary>
            public CharacterDragController Drag;
            /// <summary>캐릭터 스케일 컨트롤러.</summary>
            public CharacterScaleController ScaleCtrl;
            /// <summary>사이드바(크기 슬라이더 동기화 대상).</summary>
            public SideBarManager SideBar;
            /// <summary>캐릭터 호스트(gm.CharacterHost).</summary>
            public CharacterHost CharHost;
            // ── InstallResetPlacementAction / InstallWindowsAndBoundary ──
            /// <summary>로그창 컨트롤러.</summary>
            public LogController LogCtrl;
            /// <summary>"위치·크기 초기화"(배율 1 + 화면 중앙) — 로그창 말풍선 우클릭과 트레이·캐릭터 우클릭 메뉴가 같이 쓴다(C12).</summary>
            public System.Action ResetPlacement;
            /// <summary>설정창 컨트롤러.</summary>
            public SettingController SettingCtrl;
            /// <summary>설정창 패널 rect(AttachWindow 결과, 결손 시 null).</summary>
            public RectTransform SettingRt;
            /// <summary>로그창 패널 rect.</summary>
            public RectTransform LogRt;
            /// <summary>캐릭터 매핑 창 패널 rect.</summary>
            public RectTransform MappingRt;
            /// <summary>팝업 컨테이너(TotalCanvas/Dimmers) — 창 올리기 상한 경계이자 확인 패널 부모.</summary>
            public Transform Dimmers;
            // ── InstallPopupCloses / InstallTrayIcon ──
            /// <summary>잠금 컨트롤러.</summary>
            public LockController LockCtrl;
            /// <summary>투명 창 래퍼(gm.TransparentApp).</summary>
            public TransparentApp App;
            /// <summary>트레이 메뉴 액션 묶음 — 캐릭터 우클릭 메뉴가 공유.</summary>
            public TrayMenuActions TrayActions;
        }

        /// <summary>
        /// 준비 단계 — PanelManager/CanvasRect 취득(결손 시 null 반환으로 Install() 중단 신호),
        /// UI 현지화 적용, Camera.main 취득, 위성 UI 참조(TalkingPanel/TextInput/ThinkPanel/StatusPanel) 취득.
        /// </summary>
        static InstallContext PrepareShell(GameManager gm)
        {
            var ctx = new InstallContext();
            ctx.PanelManager = gm.PanelManager != null
                ? gm.PanelManager : Object.FindFirstObjectByType<PanelManager>();
            if (ctx.PanelManager == null)
            {
                Debug.LogError("[UiBootstrap] PanelManager 없음 — 부트스트랩 중단");
                return null;
            }
            ctx.CanvasRect = ctx.PanelManager.CanvasRect;
            if (ctx.CanvasRect == null)
            {
                Debug.LogError("[UiBootstrap] PanelManager.CanvasRect 미배선 — 부트스트랩 중단");
                return null;
            }
            // 씬에 구운 텍스트를 UI 언어로 — 컨트롤러가 템플릿을 복제하기 전에 한다(복제본도 번역된 채로 나온다).
            // 캔버스의 씬 = MainScene(GameManager가 DontDestroyOnLoad여도 영향 없음). 스펙 2026-09-15 ui-i18n §4-5
            OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(ctx.CanvasRect.gameObject.scene);
            OpenMascotAI.GUI.Localize.LocDebugProbe.EnsureInstalled();
            ctx.Cam = Camera.main;
            if (ctx.Cam == null)
                Debug.LogError("[UiBootstrap] Camera.main 없음 — 위성 레이아웃 비활성 상태");

            // ── 1) 위성 UI 참조 취득 ────────────────────────────────────────────
            // 정규화(pivot/anchor (0,0))·이모티콘 배경 처리는 T6이 씬에 구웠다 — 참조만.
            ctx.Bubble = FindRect(ctx.CanvasRect, "TalkingPanel");
            ctx.Input = FindRect(ctx.CanvasRect, "TextInput");
            ctx.Emotion = FindRect(ctx.CanvasRect, "ThinkPanel");
            ctx.Status = FindRect(ctx.CanvasRect, "StatusPanel");
            return ctx;
        }

        /// <summary>2) 캐릭터/레이아웃 컨트롤러 — 바운즈/위성 레이아웃 엔진/감정 카드/상태등 도킹/히트 서비스.</summary>
        static void InstallCharacterControllers(GameManager gm, InstallContext ctx)
        {
            // ── 2) 캐릭터/레이아웃 컨트롤러 ─────────────────────────────────────
            ctx.Host = gm.gameObject;
            ctx.Bounds = ctx.Host.AddComponent<CharacterScreenBoundsProvider>();
            // 3D(VRM)는 포즈 종속 SkinnedMesh 바운즈 대신 안정 포즈 고정 박스 — 위성 UI 흔들림 방지
            ctx.Bounds.StablePose = gm.CharacterHost != null && gm.CharacterHost.Current != null && gm.CharacterHost.Current.Kind == CharacterKind.Vrm;
            ctx.Bounds.Bind(gm.Live2DGameObject, ctx.Cam, gm.CharacterHost != null ? gm.CharacterHost.Current : null);

            ctx.Engine = ctx.Host.AddComponent<SatelliteLayoutEngine>();
            ctx.Engine.BoundsProvider = ctx.Bounds;
            ctx.Engine.Emotion = ctx.Emotion;
            ctx.Engine.Bubble = ctx.Bubble;
            ctx.Engine.InputField = ctx.Input;
            ctx.Engine.Status = null;                 // 상태등은 StatusDock이 상시 도킹 (P6)
            ctx.Engine.Icons = new RectTransform[0];  // 액션 아이콘은 5차에서 삭제 — 트레이가 대체

            // 감정 카드(스펙 2026-09-16) — ThinkPanel 아래에 배경 카드를 런타임 구성.
            // ThinkPanel은 씬에서 비활성이라 AddComponent만으로는 Awake가 돌지 않는다 → EnsureBuilt를 직접 부른다.
            if (ctx.Emotion != null)
            {
                var balloon = ctx.Emotion.GetComponent<ThinkBalloonView>();
                if (balloon == null) balloon = ctx.Emotion.gameObject.AddComponent<ThinkBalloonView>();
                balloon.Engine = ctx.Engine;
                balloon.EnsureBuilt();
            }
            else Debug.LogWarning("[UiBootstrap] ThinkPanel 없음 — 감정 카드 미구성");   // loc-ignore

            // 상태등 도킹 (P6) — StatusPanel 자식 4개를 화면 좌/우 하단 코너에 상시 도킹.
            // HorizontalLayoutGroup 제거·자식 정규화는 T6이 씬에 구웠다(참조 수집만).
            if (ctx.Status != null)
            {
                var lights = new RectTransform[ctx.Status.childCount];
                for (int i = 0; i < ctx.Status.childCount; i++)
                    lights[i] = (RectTransform)ctx.Status.GetChild(i);
                var dock = ctx.Host.AddComponent<StatusDock>();
                dock.Lights = lights;
                dock.Apply(S.Current.misc.statusDockLeft); // 첫 LateUpdate 전 즉시 1회 배치
            }

            ctx.Hit = ctx.Host.AddComponent<CharacterHitService>();
            ctx.Hit.Bind(gm.CharacterHost != null ? gm.CharacterHost.Current : null, ctx.Cam);
        }

        /// <summary>3) 클릭스루 — CanvasGroup 확보·등록(위성 UI·패널 전체·CapturePanel).</summary>
        static void InstallClickThrough(GameManager gm, InstallContext ctx)
        {
            // ── 3) 클릭스루 ─────────────────────────────────────────────────────
            ctx.ClickThrough = ctx.Host.AddComponent<ClickThroughController>();
            gm.ClickThrough = ctx.ClickThrough; // 창 열기/닫기 경로(SettingController·LogController)의 RequestReevaluate 접근 경로
            ctx.ClickThrough.HitService = ctx.Hit;
            ctx.ClickThrough.App = gm.TransparentApp;
            if (ctx.ClickThrough.App == null)
                Debug.LogError("[UiBootstrap] TransparentApp 없음 — 클릭스루 비활성 (에디터에선 정상)");
            var snipping = gm.SnippingOverlay;
            ctx.ClickThrough.SnippingOverlayRoot = snipping != null ? snipping.overlayRoot : null;

            // CanvasGroup은 T6이 구웠지만(입력창·상태등·창 2종), Register가 등록 시점에
            // 1회만 캐시하므로 결손 시 페이드 아웃 판정(alpha<0.5)이 영구히 죽는다.
            // 방어적 GetOrAdd를 Register보다 앞에 유지한다.
            if (ctx.Input != null) GetOrAddCanvasGroup(ctx.Input.gameObject);
            if (ctx.Status != null)
                for (int i = 0; i < ctx.Status.childCount; i++)
                    GetOrAddCanvasGroup(ctx.Status.GetChild(i).gameObject);
            PreAttachCanvasGroup(ctx.PanelManager, (int)UISettingEnums.PanelsEnum.SettingPanel);
            PreAttachCanvasGroup(ctx.PanelManager, (int)UISettingEnums.PanelsEnum.LOGPanel);
            PreAttachCanvasGroup(ctx.PanelManager, (int)UISettingEnums.PanelsEnum.CharacterMappingPanel);

            ctx.ClickThrough.Register(ctx.Bubble);
            ctx.ClickThrough.Register(ctx.Input);
            // emotion(ThinkPanel)은 루트 Image가 꺼져 있고(T6 베이크) 감정 카드(ThinkBalloonView)가
            // 만드는 그래픽도 전부 raycastTarget=false다 — 등록 불요. 이모지 위 클릭은 캐릭터 히트
            // 판정/데스크톱 통과로 처리. 카드에 레이캐스트 대상이 하나라도 생기면 EventSystem 폴백에
            // 걸려 카드가 바탕화면 클릭을 삼킨다.
            // StatusPanel은 자식(상태등) 단위로 등록 — 패널 rect를 통째로 등록하면
            // 상태등 사이 빈 영역이 클릭을 삼키는 유령 영역이 된다 (T12 리뷰).
            if (ctx.Status != null)
                for (int i = 0; i < ctx.Status.childCount; i++)
                    ctx.ClickThrough.Register((RectTransform)ctx.Status.GetChild(i));
            foreach (var panel in ctx.PanelManager.Panels)
            {
                if (panel == null) continue; // OptionPanel 슬롯 등 5차 삭제분/미사용 슬롯
                if (ctx.Bubble != null && panel == ctx.Bubble.gameObject) continue;
                if (ctx.Emotion != null && panel == ctx.Emotion.gameObject) continue;
                if (ctx.Status != null && panel == ctx.Status.gameObject) continue;
                ctx.ClickThrough.Register((RectTransform)panel.transform);
            }
            // CapturePanel은 Panels 목록에 없어 위 루프가 놓친다 — 캡처 갤러리 클릭이
            // 데스크톱으로 통과하지 않도록 별도 등록.
            var capture = ctx.CanvasRect.Find("CapturePanel") as RectTransform;
            if (capture != null) ctx.ClickThrough.Register(capture);
            else Debug.LogWarning("[UiBootstrap] CapturePanel 미발견 — 클릭스루 등록 생략");
        }

        /// <summary>4) 드래그/스케일 컨트롤러 + 캐릭터 교체 재바인드 + 표시 모니터 이동 뒤 위치 재검사.</summary>
        static void InstallDragAndScale(GameManager gm, InstallContext ctx)
        {
            // ── 4) 드래그 / 스케일 ──────────────────────────────────────────────
            ctx.LockPanelGo = PanelGo(ctx.PanelManager, (int)UISettingEnums.PanelsEnum.LockPanel);

            // 잠금 화면 페이드 (사용자 승인: 인트로 스타일 0.3s) — 전체 화면이라 팝 스케일은 끔.
            // SetActive(true) 열기 경로는 OnEnable→Show 자동 재생, 닫기는 LockController가 Hide 호출.
            if (ctx.LockPanelGo != null && ctx.LockPanelGo.GetComponent<WindowAnimator>() == null)
            {
                var lockAnim = ctx.LockPanelGo.AddComponent<WindowAnimator>();
                lockAnim.ShowDuration = UiTheme.LockFadeDuration;
                lockAnim.HideDuration = UiTheme.LockFadeDuration;
                lockAnim.UsePopScale = false;
            }

            ctx.Drag = ctx.Host.AddComponent<CharacterDragController>();
            ctx.Drag.HitService = ctx.Hit;
            ctx.Drag.ClickThrough = ctx.ClickThrough;
            ctx.Drag.Model = gm.Live2DGameObject != null ? gm.Live2DGameObject.transform : null;
            ctx.Drag.Cam = ctx.Cam;
            ctx.Drag.Save = gm.SaveController;
            ctx.ClickThrough.Drag = ctx.Drag; // 드래그 중 클릭스루 전환 방지

            // 파츠 매핑 터치 — 히트 파츠 ID(2D 드로어블 이름/3D 본 그룹)를 현재 캐릭터 매니페스트 파츠 그룹에 매칭(EmotialController.PlayTouch).
            // (게이트: 터치 모션 설정 토글 + 잠금 화면.)
            // 순서 주의: 이 구독은 InstallCharacterMapping의 mapCtrl.Bind보다 먼저 붙어야 한다.
            // 매핑 컨트롤러도 같은 CharacterClicked에 자기 핸들러를 달아 pick 모드 종료 시 SuppressTouch를 끄는데,
            // Action의 멀티캐스트는 구독 순서대로 호출되므로 순서가 뒤바뀌면 SuppressTouch가 아직 켜진 상태에서
            // 이 핸들러가 먼저 불려 pick 모드 중에도 터치 모션이 재생돼 버린다.
            ctx.Drag.CharacterClicked += partId =>
            {
                if (!S.Current.character.touchMotion) return;
                if (ctx.LockPanelGo != null && ctx.LockPanelGo.activeSelf) return;
                var emotial = gm.EmotialController != null
                    ? gm.EmotialController : Object.FindFirstObjectByType<EmotialController>();
                if (emotial == null) return;
                emotial.PlayTouch(partId);
            };

            ctx.ScaleCtrl = ctx.Host.AddComponent<CharacterScaleController>();
            ctx.ScaleCtrl.HitService = ctx.Hit;
            ctx.ScaleCtrl.BoundsProvider = ctx.Bounds;
            ctx.ScaleCtrl.Engine = ctx.Engine;
            ctx.ScaleCtrl.ClickThrough = ctx.ClickThrough; // UI 위 휠 줌 금지 게이트
            ctx.ScaleCtrl.Save = gm.SaveController;
            ctx.SideBar = gm.SideBarManager != null
                ? gm.SideBarManager : Object.FindFirstObjectByType<SideBarManager>();
            // 설정 재구축 Stage 4: 구 슬라이더 환산 범위 주입은 삭제 — 구 키 마이그레이션은
            // Stage 1(LegacyMigration)이 끝냈고 CharacterScaleController에 환산 경로가 없다.
            // baseScale은 factor 1 기준 원본 — 캐릭터 교체 시스템에서는 로더가 화면 높이에
            // 맞춰 정규화하며 계산한 LoadedCharacter.BaseScale이 그 원본이다.
            // (ctx.Host는 GameManager GO를 가리키므로 ctx.CharHost로 구분한다.)
            ctx.CharHost = gm.CharacterHost;
            var baseScale = ctx.CharHost != null && ctx.CharHost.Current != null
                ? Vector3.one * ctx.CharHost.Current.BaseScale : Vector3.one;
            ctx.Bounds.Recalculate(); // Bounds는 엔진 LateUpdate 구동 — Bind 전 명시 갱신 필수
            if (gm.Live2DGameObject != null)
                ctx.ScaleCtrl.Bind(gm.Live2DGameObject.transform, baseScale, ctx.Bounds.WorldBounds);
            if (ctx.SideBar != null)
            {
                ctx.SideBar.ScaleController = ctx.ScaleCtrl; // ScrollbarController 위임 분기 활성화
                ctx.ScaleCtrl.FactorChanged += ctx.SideBar.SyncSliderFromFactor;
                // Bind 내부의 초기 FactorChanged는 구독 전에 발화했으므로 1회 수동 동기화
                ctx.SideBar.SyncSliderFromFactor(ctx.ScaleCtrl.Factor);
            }
            else
            {
                Debug.LogWarning(
                    "[UiBootstrap] SideBarManager 미발견 — 구 가산식 경로가 살아있어 이중 적용 위험");
            }

            // ── 캐릭터 교체 재바인드 ─────────────────────────────────────────
            // 초기 바인드는 위에서 끝났다. 교체 시 새 루트로 바운드·히트·드래그·스케일을 다시 묶고
            // 캐릭터별 위치·배율을 복원한다(스펙 §6.3).
            if (ctx.CharHost != null)
                ctx.CharHost.CharacterChanged += next =>
                {
                    var root = next != null ? next.Root : null;
                    ctx.Bounds.StablePose = next != null && next.Kind == CharacterKind.Vrm;
                    ctx.Bounds.Bind(root, ctx.Cam, next);
                    ctx.Hit.Bind(next, ctx.Cam);
                    ctx.Drag.Model = root != null ? root.transform : null;
                    ctx.Bounds.Recalculate();   // ScaleCtrl.Bind가 쓸 WorldBounds(발밑) — 아직 로더 기본 자리·배율 1
                    if (root != null)
                    {
                        ctx.ScaleCtrl.Bind(root.transform, Vector3.one * next.BaseScale, ctx.Bounds.WorldBounds);
                        if (ctx.SideBar != null) ctx.SideBar.SyncSliderFromFactor(ctx.ScaleCtrl.Factor);
                        gm.SaveController.LoadLive2DLocation();
                    }
                    // 저장 위치·배율 복원이 끝난 지금이 새 캐릭터의 자리다 — 위 Recalculate들이 남긴 평활 이력(로더 기본 자리 기준)과
                    // 직전 캐릭터의 좌/우 이력을 버려, 위성 UI가 미끄러져 오지 않고 새 자리에서 곧바로 새로 정해지게 한다.
                    ctx.Bounds.SnapToCurrent();
                    ctx.Engine.ResetForCharacterChange();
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
        }

        /// <summary>15) 설정 위젯 선언 바인딩 + 자비스/음성/사운드 탭 조립 + 1회 LoadAll.</summary>
        static void InstallSettingsBindings(GameManager gm, InstallContext ctx)
        {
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
            WireJarvis(gm, ctx.Host, ctx.SettingRt, ctx.Dimmers, settingsBindings);
            // ── 15-2) 내 목소리만 듣기 — 음성 탭 카드 + 일회성 녹음기 (WireVoiceSpeaker) ────
            WireVoiceSpeaker(gm, ctx.Host, ctx.SettingRt, settingsBindings);
            // ── 15-3) 사운드 탭 — 출력 장치·볼륨·소리 테스트 (WireSoundTab) ────
            WireSoundTab(gm, ctx.Host, ctx.SettingRt, settingsBindings);
            // ── 15-4) 서버 탭 접속 토큰 행 — Draft 바인딩·가림/보기·형식 안내 (보안 S2 2단계, WireServerAccessToken) ────
            WireServerAccessToken(ctx.SettingRt, settingsBindings);
            // ── 15-5) 기타 탭 방해 금지·알림 필터·단축키 카드(K9 F13·F14·F8/C9, WireQuietHotkeyCards) ────
            WireQuietHotkeyCards(ctx.SettingRt, settingsBindings);
            gm.SettingsBindings = settingsBindings;
            // 부팅 순서상 SaveController.LoadSettings는 여기보다 앞서 끝났다(그때는
            // SettingsBindings가 null이라 위젯 동기화를 건너뛴다) — 저장값 → 위젯·엔진
            // 반영은 이 1회 LoadAll이 담당한다(그래픽 적용 포함).
            settingsBindings.LoadAll(gm);
        }

        /// <summary>16) 캐릭터 카드 (캐릭터 탭 최상단 블록) — 즉시 반영·즉시 저장.</summary>
        static void InstallCharacterCard(GameManager gm, InstallContext ctx)
        {
            // ── 16) 캐릭터 카드 (캐릭터 탭 최상단 블록) ─────────────────────────
            // 설정창 Draft/Apply/Cancel 대상이 아니라 즉시 반영·즉시 저장이므로
            // SettingsBindings가 아니라 전용 컨트롤러가 직접 배선한다(스펙 예외).
            var charCardTr = ctx.SettingRt != null ? ctx.SettingRt.Find("ContentArea/Menu/Viewport/Content/CharacterCard") : null;
            if (charCardTr != null && ctx.CharHost != null)
            {
                var cardCtrl = ctx.Host.AddComponent<CharacterUi.CharacterCardController>();
                // settingRt를 넘기는 이유: 매핑 창 첫 열기 위치를 설정창 오른쪽으로 잡기 위해(씬 기본 위치는 정확히 겹친다).
                cardCtrl.Bind(ctx.CharHost, ctx.ScaleCtrl, charCardTr, ctx.MappingRt != null ? ctx.MappingRt.gameObject : null, ctx.SettingRt);
                gm.CharacterCard = cardCtrl;

                // 3D 뷰(회전·조명)는 설정창 안의 컨트롤이지만 Draft가 아니라 Current에 직접 쓴다 —
                // `characters` 섹션이 통째로 Draft 계약 밖이기 때문이다(CarryOverExternalFields).
                // 그래서 확인/취소를 스스로 따라가도록 설정창 수명에 묶어 준다(2026-08-19).
                if (ctx.SettingCtrl != null)
                {
                    ctx.SettingCtrl.SettingsOpened += cardCtrl.BeginSettingsSession;
                    ctx.SettingCtrl.SettingsCommitted += cardCtrl.CommitSettingsSession;
                    ctx.SettingCtrl.SettingsReverted += cardCtrl.RevertSettingsSession;
                }
                else Debug.LogWarning("[UiBootstrap] SettingController 없음 — 3D 뷰 취소 원복 미배선");
            }
            else Debug.LogWarning("[UiBootstrap] CharacterCard 미발견 — 캐릭터 블록 배선 생략(베이커 미실행?)");
        }

        /// <summary>16-1) 감정 이미지 카드 (캐릭터 카드 바로 아래) + 채팅 프로필 즉시 갱신 — 즉시 반영·즉시 저장(스펙 2026-08-16 §5).</summary>
        static void InstallEmotionImageCard(GameManager gm, InstallContext ctx)
        {
            // ── 16-1) 감정 이미지 카드 (캐릭터 카드 바로 아래) — 즉시 반영·즉시 저장(스펙 2026-08-16 §5) ──
            var emoCardTr = ctx.SettingRt != null ? ctx.SettingRt.Find("ContentArea/Menu/Viewport/Content/EmotionImageCard") : null;
            if (emoCardTr != null && ctx.CharHost != null)
            {
                var emoCtrl = ctx.Host.AddComponent<CharacterUi.EmotionImageCardController>();
                emoCtrl.Bind(ctx.CharHost, ctx.LogCtrl, emoCardTr);
            }
            else Debug.LogWarning("[UiBootstrap] EmotionImageCard 미발견 — 감정 이미지 블록 배선 생략(베이커 미실행?)");
            // 채팅 프로필 즉시 갱신 — 로그 창을 열어 둔 채 캐릭터/슬롯 이미지가 바뀌는 경우.
            if (ctx.LogCtrl != null && ctx.CharHost != null) ctx.LogCtrl.AttachCharacterHost(ctx.CharHost);
        }

        /// <summary>매핑 창 컨트롤러 배선 — 컴포넌트·행 프리팹 참조는 CharacterUiBaker가 씬에 구워 둔다.</summary>
        static void InstallCharacterMapping(GameManager gm, InstallContext ctx)
        {
            // 매핑 창 컨트롤러 — 컴포넌트와 행 프리팹 참조는 CharacterUiBaker가 씬에 구워 둔다.
            // (프리팹이 Resources 밖이라 런타임 생성으로는 참조를 얻을 수 없다.)
            if (ctx.MappingRt != null && ctx.CharHost != null)
            {
                var mapCtrl = ctx.MappingRt.GetComponent<CharacterUi.CharacterMappingController>();
                var emotial = gm.EmotialController != null
                    ? gm.EmotialController : Object.FindFirstObjectByType<EmotialController>();
                if (mapCtrl != null)
                {
                    mapCtrl.Bind(ctx.CharHost, emotial, ctx.Drag);
                    // Esc는 펼친 확인 카드를 먼저 접는다 — 설정 창과 같은 규칙(C5·C6 검토 후속 I2; 캐릭터 앱 C9, C7·C8 검토 후속 M-5: 전에는 Esc 한 번에 카드째 닫혔다)
                    if (ctx.MappingRt.TryGetComponent(out WindowChrome mapChrome)) mapChrome.BeforeClose = fromEscape => mapCtrl.AllowClose(fromEscape);
                }
                else Debug.LogWarning("[UiBootstrap] CharacterMappingController 미부착 — 베이커 재실행 필요");
            }
        }

        /// <summary>17) 부팅 시 캐릭터 로드 실패 알림 — VRM은 비동기 로드라 지금 Current==null일 수 있다(IsLoading). 로드가 끝난 뒤에도 없을 때만 알린다.</summary>
        static void InstallBootLoadAlert(GameManager gm, InstallContext ctx)
        {
            if (ctx.CharHost != null && ctx.CharHost.Current == null)
            {
                if (!ctx.CharHost.IsLoading) ShowBootLoadFailedAlert();
                else gm.StartCoroutine(AlertIfBootLoadFails(ctx.CharHost));
            }
        }

        /// <summary>
        /// 15) 한 번만 띄우는 안내 말풍선 러너(PendingNoticeRunner) — 첫 실행 안내·앱 폴더 쓰기 불가·서버/클라 버전 불일치처럼 기동 뒤 한 번 알릴 문구를 띄운다.
        /// 인트로가 앱 폴더에 쓸 수 없음을 확인했으면(Program Files 등, A8 #17) 여기서 대기열에 넣는다 — 같은 실행 동안은 소프트 재시작에도 다시 띄우지 않는다.
        /// 첫 실행 안내(C14)가 맨 앞이다 — 처음 보는 사람에게 메뉴가 어디 있는지부터 알려 준다(같은 대기열이라 다른 안내와 겹치지 않는다).
        /// </summary>
        static void InstallPendingNotices(InstallContext ctx)
        {
            ctx.Host.AddComponent<OpenMascotAI.GUI.Widgets.PendingNoticeRunner>();
            EnqueueFirstRunHint();
            if (OpenMascotAI.Settings.RuntimeState.AppDirReadOnly)
                OpenMascotAI.GUI.Widgets.PendingNoticeRunner.Queue.Enqueue(OpenMascotAI.Intro.IntroFlowModel.AppFolderNotWritableNotice);
        }

        // 첫 실행 안내를 이번 실행에 이미 대기열에 넣었는가 — 대기열은 정적이라 소프트 재시작(언어 변경)을 넘어 산다. 번역이 바뀐 문구로 또 넣지 않게.
        static bool s_firstRunHintQueued;

        /// <summary>첫 실행 안내 문구(C14) — 사람 이름 없이, 메뉴를 여는 두 길(캐릭터 우클릭·트레이)을 알려 준다.</summary>
        const string FirstRunHint = "캐릭터를 우클릭하면 메뉴가 열려요. 설정은 트레이 아이콘에서도 열 수 있어요";   // loc-key
        /// <summary>
        /// 첫 실행 안내의 첫 말풍선 — 말 거는 법(점검 2026-11-17 CU-14: 메뉴 여는 길만 알려 주고 말 거는 법은 없었다). 첫 실행의 입력창은 '캐릭터 가까이 가면'
        /// 나오는 기본값이라(Settings/ChatInputModeModel.Default) 이 말이 맞다. 메뉴 안내(FirstRunHint)보다 먼저 띄운다.
        /// </summary>
        const string FirstRunTalkHint = "마우스를 캐릭터 가까이 대면 입력창이 나와요. 글을 쓰고 Enter를 누르면 말을 걸 수 있어요";   // loc-key

        /// <summary>
        /// 처음 실행(설정 파일을 이번 실행이 막 만든 세션)이면 메인 씬 진입 뒤 한 번 안내 말풍선을 띄운다(C14). 실제로 띄운 순간
        /// misc.firstRunHintShown을 남기고 자동 저장한다 — 사용자가 설정을 바꾼 것이 아니라 상태 기록이라 SaveAuto(K2 규칙).
        /// 말하는 중·잠금이면 대기열이 조금 뒤 다시 시도한다. 기존 설치(파일이 이미 있던 실행)는 보지 않는다.
        /// </summary>
        static void EnqueueFirstRunHint()
        {
            if (s_firstRunHintQueued) return;
            if (!S.CreatedThisSession || S.Current == null || S.Current.misc.firstRunHintShown) return;
            s_firstRunHintQueued = true;
            // 말 거는 법 먼저, 그다음 메뉴 여는 길(CU-14) — 한 말풍선에 다 넣으면 6초에 읽기에 길다. 띄운 기록은 지금처럼 메뉴 안내가 뜬 순간 남긴다.
            OpenMascotAI.GUI.Widgets.PendingNoticeRunner.Queue.Enqueue(OpenMascotAI.Localization.Loc.T(FirstRunTalkHint));
            OpenMascotAI.GUI.Widgets.PendingNoticeRunner.Queue.Enqueue(OpenMascotAI.Localization.Loc.T(FirstRunHint), () =>
            {
                if (S.Current == null) return;
                S.Current.misc.firstRunHintShown = true;
                if (S.Draft != null) S.Draft.misc.firstRunHintShown = true;   // 설정창 편집 중이어도 확인이 되돌리지 않게(이월 목록에도 있다)
                S.SaveAuto();
            });
        }

        /// <summary>캐릭터 로드 실패 안내 팝업(CharacterAlert)을 띄운다 — 복구 경로([처음 상태로 되돌리기], 문구는 CharacterUiModel — 캐릭터 앱 C4a)를 알려 준다.</summary>
        static void ShowBootLoadFailedAlert()
            => CharacterUi.CharacterAlert.Show(OpenMascotAI.Localization.Loc.T("캐릭터"), OpenMascotAI.Characters.Ui.CharacterUiModel.BootLoadFailedBody);

        /// <summary>비동기(VRM) 부팅 로드가 끝날 때까지 기다렸다가, 폴백까지 실패해 캐릭터가 없을 때만 알린다.</summary>
        static System.Collections.IEnumerator AlertIfBootLoadFails(OpenMascotAI.Characters.CharacterHost host)
        {
            while (host != null && host.IsLoading) yield return null;
            if (host != null && host.Current == null) ShowBootLoadFailedAlert();
        }

        /// <summary>
        /// 에디터 전용 진입점 — TrayIconService는 #if !UNITY_EDITOR 게이트라 플레이 모드에서
        /// Installed가 항상 false다. 구 아이콘 폴백이 사라진 5차 이후로는 진입 수단이 0이 되므로
        /// 단축키로 대체한다 (F9 설정 / F10 로그).
        /// </summary>
        static void InstallEditorHotkeys(InstallContext ctx)
        {
#if UNITY_EDITOR
            var hotkeys = ctx.Host.AddComponent<EditorPlayHotkeys>();
            hotkeys.OpenSettings = () => { if (ctx.SettingCtrl != null) ctx.SettingCtrl.OnSettings(); };
            hotkeys.OpenLogs = () => { if (ctx.LogCtrl != null) ctx.LogCtrl.OnLogs(); };
#endif
        }
    }
}
