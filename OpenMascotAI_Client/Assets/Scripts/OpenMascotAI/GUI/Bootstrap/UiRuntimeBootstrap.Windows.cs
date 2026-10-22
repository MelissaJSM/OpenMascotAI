// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs
// UiRuntimeBootstrap의 창 조각 — 설정/로그/캐릭터 매핑 창의 비직렬화 배선(크롬 ✕ 닫기·저장 위치 복원·리사이즈 그립),
// 창 올리기 경계(Dimmers), 팝업 ✕ 재배선 + 클릭스루 등록, 로그창 툴바(대화만 보기·검색)/채팅 뷰, "위치·크기 초기화" 델리게이트,
// 설정창 닫기 확인·하단 줄(SettingsSaveStatusView, C3), Esc 닫기(EscapeKeyRouter, C13), 창 배율(WindowScaleApplier, C15), CanvasGroup 확보. Install()이 부른다.
// EN: Windows slice — wires the non-serialized parts of the settings/log/mapping windows (close action,
//     saved-position restore, resize grips), the popup close buttons (+ click-through registration),
//     the log window toolbar/chat view, and the "reset placement" delegate. Called from Install().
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
using OpenMascotAI.GUI.Window;
using OpenMascotAI.GUI.Lock;
namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 창(설정·로그·매핑) 배선 — 크롬 닫기·위치 복원(<c>InstallResetPlacementAction</c>)·리사이즈 그립·팝업 ✕·로그창 배선(<c>WireLogWindow</c>)·CanvasGroup 확보 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>5) "위치·크기 초기화" 델리게이트 — 로그창 말풍선 우클릭과 트레이·캐릭터 우클릭 메뉴(C12)가 같은 동작을 쓴다.</summary>
        static void InstallResetPlacementAction(GameManager gm, InstallContext ctx)
        {
            // ── 5) "위치·크기 초기화" 델리게이트 ────────────────────────────────
            ctx.LogCtrl = gm.LogController != null
                ? gm.LogController : Object.FindFirstObjectByType<LogController>();
            ctx.ResetPlacement = () =>
            {
                if (ctx.ScaleCtrl == null || ctx.Drag == null) return;
                // 스케일 먼저, 위치 나중 — ApplyFactor의 PreserveFoot가 발밑 오프셋
                // ×(old−new)만큼 피벗을 재이동시키므로, 역순이면 스케일≠1일 때
                // 중앙 복원이 어긋난다 (T14 주석 승계).
                ctx.ScaleCtrl.SetFromSlider(Layout.ScaleMath.FactorToSlider(1f));
                // SetFromSlider는 notify:false — 슬라이더/텍스트는 수동 동기화
                if (ctx.SideBar != null) ctx.SideBar.SyncSliderFromFactor(ctx.ScaleCtrl.Factor);
                ctx.Drag.ResetPlacement(); // 스케일 확정 후 중앙 복원
                RightClickVariable.Reset(); // Delete 경로와 동일 — 스테일 선택 해제
            };
            if (ctx.LogCtrl != null) ctx.LogCtrl.ResetPlacementAction = ctx.ResetPlacement;
            else Debug.LogWarning("[UiBootstrap] LogController 미발견 — 로그창 '위치·크기 초기화' 항목 주입 생략(트레이·캐릭터 메뉴는 그대로)");
        }

        /// <summary>6) 창 2종(설정·로그) + 캐릭터 매핑 창 — 크롬 닫기 델리게이트 + 위치 복원 + 창 올리기 경계.</summary>
        static void InstallWindowsAndBoundary(GameManager gm, InstallContext ctx)
        {
            ctx.SettingCtrl = gm.SettingController != null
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
            ctx.SettingRt = AttachWindow(ctx.PanelManager,
                (int)UISettingEnums.PanelsEnum.SettingPanel, "설정",   // loc-ignore — 로그용 창 이름
                ctx.SettingCtrl == null ? (System.Action)null : () =>
                {
                    if (ctx.SettingCtrl.SettingsOpen) ctx.SettingCtrl.OnSettingsCancel();
                });
            InstallSettingsSaveStatus(ctx);
            ctx.LogRt = AttachWindow(ctx.PanelManager,
                (int)UISettingEnums.PanelsEnum.LOGPanel, "로그",   // loc-ignore — 로그용 창 이름
                ctx.LogCtrl == null ? (System.Action)null : () =>
                {
                    if (ctx.LogCtrl.LogsOpen) ctx.LogCtrl.OnLogs();
                });
            // 캐릭터 매핑 창 — ✕는 패널 비활성화(전용 컨트롤러 없이 창 자체가 상태를 갖지 않는다).
            // 이미 꺼졌으면(퇴장 애니메이션이 끝낸 경우·잠금 등 외부 경로가 먼저 닫은 경우) 다시 부르지 않는다.
            ctx.MappingRt = AttachWindow(ctx.PanelManager, (int)UISettingEnums.PanelsEnum.CharacterMappingPanel, "캐릭터 매핑",   // loc-ignore — 로그용 창 이름
                () =>
                {
                    var mapping = PanelGo(ctx.PanelManager, (int)UISettingEnums.PanelsEnum.CharacterMappingPanel);
                    if (mapping != null && mapping.activeSelf) mapping.SetActive(false);
                });

            // 창 올리기 상한 경계 — static 필드라 직렬화 대상이 아니다(코드 배선 필수).
            // Dimmers는 T6에서 TotalCanvas 직계로 독립했고, LockPanel은 그보다 뒤(위)라
            // 경계 하나로 팝업·잠금 둘 다 보호된다.
            ctx.Dimmers = ctx.CanvasRect.Find("Dimmers");
            if (ctx.Dimmers != null) DraggableWindow.TopBoundary = ctx.Dimmers;
            else Debug.LogWarning("[UiBootstrap] Dimmers 미발견 — 창 올리기 경계 미설정");
        }

        /// <summary>
        /// 설정창 닫기 확인·하단 줄(C3·C16) — 크롬 ✕가 닫기 전에 미저장 변경을 묻게(WindowChrome.BeforeClose) 하고, 하단 줄 표시기
        /// (확인 강조·"저장하지 않은 변경이 있어요"·저장할 것 없는 탭과 인라인 확인 카드가 펼쳐진 동안의 버튼 숨김·언어 바꾸기 확인 — 캐릭터 앱 C5)를 SettingPanel에 붙인다.
        /// 표시기는 SettingPanel에 붙어 창이 닫혀 있는 동안은 돌지 않는다. 씬 요소는 SettingsSaveUiBaker가 굽는다.
        /// </summary>
        static void InstallSettingsSaveStatus(InstallContext ctx)
        {
            if (ctx.SettingRt == null || ctx.SettingCtrl == null) return;
            var settingCtrl = ctx.SettingCtrl;
            var chrome = ctx.SettingRt.GetComponent<WindowChrome>();
            if (chrome != null) chrome.BeforeClose = fromEscape => settingCtrl.ConfirmCloseAllowed(fromEscape);
            var view = ctx.SettingRt.GetComponent<SettingsSaveStatusView>();
            if (view == null) view = ctx.SettingRt.gameObject.AddComponent<SettingsSaveStatusView>();   // ?? 금지 — 에디터 GetComponent의 가짜 null
            view.Bind(settingCtrl, ctx.SettingRt);
            settingCtrl.AttachSaveStatus(view);
        }

        /// <summary>
        /// Esc로 맨 위 창(설정·로그·매핑)이나 말풍선 닫기(C13) — 라우터를 호스트에 붙이고 창·패널 참조를 넘긴다.
        /// 창은 ✕와 같은 경로(WindowChrome.RequestClose)로 닫으므로 설정창의 미저장 확인도 그대로 지난다.
        /// </summary>
        static void InstallEscapeRouter(GameManager gm, InstallContext ctx)
        {
            var router = ctx.Host.GetComponent<OpenMascotAI.GUI.Widgets.EscapeKeyRouter>();
            if (router == null) router = ctx.Host.AddComponent<OpenMascotAI.GUI.Widgets.EscapeKeyRouter>();   // ?? 금지 — 위와 같은 이유
            router.Bind(gm, ctx.SettingRt, ctx.LogRt, ctx.MappingRt, ctx.Bubble, ctx.Dimmers, ctx.LockPanelGo);
        }

        /// <summary>7) 리사이즈 그립 배선 — 설정·로그·캐릭터 매핑 창.</summary>
        static void InstallResizeGrips(InstallContext ctx)
        {
            // ── 7) 리사이즈 그립 ────────────────────────────────────────────────
            WireResizeGrip(ctx.SettingRt, ctx.ClickThrough, "설정");   // loc-ignore — 로그용 창 이름
            WireResizeGrip(ctx.LogRt, ctx.ClickThrough, "로그");   // loc-ignore — 로그용 창 이름
            WireResizeGrip(ctx.MappingRt, ctx.ClickThrough, "캐릭터 매핑");   // loc-ignore — 로그용 창 이름
        }

        /// <summary>
        /// 7-1) 창 배율(보고서 C15) — 설정·로그·매핑 창을 WindowScaleApplier에 등록하고 저장된 배율(misc.windowScalePercent)을 곧바로 적용한다.
        /// 컨텍스트 메뉴는 다음에 열 때부터 같은 배율. 설정창 확인(SettingsCommitted) 때 다시 적용해 열린 창은 그 자리에서 다시 배치된다
        /// (확인은 설정창을 닫으며 커밋한다 — 설정창 자신은 다음에 열 때 새 배율로 열린다). 캐릭터·말풍선·상태등·팝업 딤·캡처 오버레이는 대상이 아니다.
        /// </summary>
        static void InstallWindowScale(InstallContext ctx)
        {
            foreach (var rt in new[] { ctx.SettingRt, ctx.LogRt, ctx.MappingRt })
            {
                var win = rt != null ? rt.GetComponent<DraggableWindow>() : null;
                if (win != null) WindowScaleApplier.Register(win);
            }
            WindowScaleApplier.ApplyFromSettings();
            if (ctx.SettingCtrl != null) ctx.SettingCtrl.SettingsCommitted += WindowScaleApplier.ApplyFromSettings;
            else Debug.LogWarning("[UiBootstrap] SettingController 없음 — 창 배율은 다음 실행부터 바뀐다");
        }

        /// <summary>
        /// 외부 링크 최상위 가드(K3 후속) — 메인 창은 최상위 전체 화면이라 [변경 내용 보기]·웹 문서·TMP 링크·폴더 열기로 뜬 창이 그 아래 깔렸다.
        /// ExternalLinks가 열기 직전에 최상위를 내리고, 이 가드가 설정창이 닫히거나 포커스가 돌아오면 되돌린다(인트로 IntroTopmostRule과 같은 방식).
        /// </summary>
        static void InstallExternalLinkGuard(GameManager gm, InstallContext ctx)
        {
            var guard = ctx.Host.GetComponent<OpenMascotAI.GUI.Widgets.ExternalLinkTopmostGuard>();
            if (guard == null) guard = ctx.Host.AddComponent<OpenMascotAI.GUI.Widgets.ExternalLinkTopmostGuard>();   // ?? 금지 — 에디터 GetComponent의 가짜 null
            guard.Bind(gm.TransparentApp, ctx.SettingCtrl);
        }

        /// <summary>10) 팝업 ✕ 재배선 + 캐릭터 메시지 팝업 확인 버튼.</summary>
        static void InstallPopupCloses(GameManager gm, InstallContext ctx)
        {
            // ── 10) 팝업 ✕ 재배선 ──────────────────────────────────────────────
            ctx.LockCtrl = gm.LockController != null
                ? gm.LockController : Object.FindFirstObjectByType<LockController>();
            WirePopupCloses(ctx.Dimmers, ctx.LogRt, ctx.LockCtrl, ctx.ClickThrough);
            // 캐릭터 메시지 팝업(✕는 위 WirePopupCloses가, 확인 버튼은 여기서).
            CharacterUi.CharacterAlert.Wire(ctx.Dimmers);
            // 새 대화 시작 확인 카드(F3)는 쓰지 않는다 — 트레이 '새 대화 시작'은 확인 없이 바로(스펙 2026-10-16 character-app-ui §9-4, 캐릭터 앱 C6). 카드는 씬에 남는다.
            // 팝업 머리 제목이 오른쪽 위 ✕에 닿지 않게 좌우를 비우고 긴 제목은 한 줄 안에서 줄인다(영어 'Import character'가 ✕에 붙어 보였다 — 캐릭터 앱 C6). 설정 창
            // 닫기 확인 카드·대화 기록 창 삭제 확인 카드도 같은 꼴이라 함께 — 그 카드를 복제하는 언어 바꾸기 카드와 CharacterAlert를 복제하는 자비스 확인 패널은 이보다 뒤에
            // 만들어 손질을 물려받는다.
            int insets = OpenMascotAI.GUI.Widgets.DialogHeadInset.ApplyAll(ctx.CanvasRect);
            Debug.Log("[UiBootstrap] 팝업 머리 ✕ 여백 " + insets + "곳");
        }

        /// <summary>
        /// 로그창 배선. 씬 실측 경로:
        /// - LogPanel/ToolBar/AllDeleteButton (Button) → LogController.AlertDisplay
        ///   (무인자 — 확인/취소는 씬 배선 DeleteAllLogs(bool)가 처리)
        /// - LogPanel/ChatScroll (ScrollRect) + LogPanel/ChatScroll/Viewport/Content
        /// - LogPanel/SessionPane → LogController.BindSessionPane (대화 세션 목록, 2026-10-08 — 없으면 경고 한 줄)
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

            // 검색 칸(C12) — Enter로 서버 log_query에 q를 실어 결과만 보이고, 지우면 전체로(LogController.BindSearchField).
            var searchTr = logRt.Find("ToolBar/" + LogController.SearchFieldName);
            var search = searchTr != null ? searchTr.GetComponent<TMPro.TMP_InputField>() : null;
            if (search != null) logCtrl.BindSearchField(search);
            else Debug.LogWarning("[UiBootstrap] LogPanel/ToolBar/" + LogController.SearchFieldName + " 미발견 (LogToolbarBaker 재실행 필요) — 로그 검색 배선 생략");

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

            // 대화 세션 패널(2026-10-08) — LogSessionPaneBaker가 굽는다. 없으면(구 씬) 세션 기능 없이 예전 로그창으로 동작한다.
            var paneTr = logRt.Find(LogController.SessionPaneName) as RectTransform;
            if (paneTr != null) logCtrl.BindSessionPane(paneTr);
            else Debug.LogWarning("[UiBootstrap] LogPanel/" + LogController.SessionPaneName + " 미발견 (LogSessionPaneBaker 재실행 필요) — 대화 목록 배선 생략");

            // 대화 내용·대화 제목은 사용자 데이터 — 기본 화면 글 쏟기(-uitextdump)가 건너뛴다(스펙 2026-10-16 character-app-ui §10-1)
            if (content != null) Widgets.UiTextRole.Mark(content.gameObject, Widgets.UiTextRole.Kind.UserData);
            var sessionList = paneTr != null ? paneTr.Find("SessionScroll/Viewport") : null;
            if (sessionList != null) Widgets.UiTextRole.Mark(sessionList.gameObject, Widgets.UiTextRole.Kind.UserData);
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

        /// <summary>패널 슬롯에 CanvasGroup을 미리 확보한다 — ClickThroughController.Register가 등록 시점에 1회만 캐시하므로 Register보다 먼저 불러야 한다.</summary>
        static void PreAttachCanvasGroup(PanelManager pm, int panelIndex)
        {
            var panel = PanelGo(pm, panelIndex);
            if (panel != null) GetOrAddCanvasGroup(panel);
        }

        /// <summary>GO의 CanvasGroup을 돌려주되 없으면 붙인다(페이드 알파 판정용).</summary>
        static CanvasGroup GetOrAddCanvasGroup(GameObject go)
        {
            var cg = go.GetComponent<CanvasGroup>();
            return cg != null ? cg : go.AddComponent<CanvasGroup>();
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
        /// 팝업 ✕(DialogClose) 재배선. DarkDialog.CreateClose가 만든 버튼의 onClick은
        /// AddListener라 직렬화되지 않는다 — 씬 실측으로 m_PersistentCalls가 8건 전부
        /// 빈 배열임을 확인했다(= 이 배선이 유일한 동작 경로).
        ///
        /// 경로: &lt;팝업 루트&gt;/Alert/DialogClose (씬 YAML 실측 — Dimmers 하위 6종 +
        /// 로그창 팝업 1종 = 7건). 동작은 DarkDialog와 동일하게 "팝업 SetActive(false)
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
            ClickThroughController clickThrough)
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

            // 로그 팝업은 로그창 내부 모달로 남아 있다 (LogPanel 직계 — 씬 실측).
            if (logRt == null) return;
            WireDialogClose(logRt.Find("AllDeleteAlert"), "LogPanel/AllDeleteAlert", null);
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
    }
}
