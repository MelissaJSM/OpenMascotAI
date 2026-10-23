// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.cs
// UI 런타임 부트스트랩의 진입 조각 — GameManager.Start가 부르는 Install(gm)이 partial 조각들의 설치/배선 구간을
// 정해진 순서로 호출한다(뒤 구간이 앞 구간의 InstallContext 필드를 읽는다). 조각 파일:
// Core(준비·캐릭터 컨트롤러·클릭스루·드래그/스케일·설정 바인딩·카드) / Windows(창·팝업·그립) / Tabs(NavRail·탭별 위젯) /
// Tray(트레이·컨텍스트 메뉴) / Jarvis / Voice / QuietHotkeys(전역 핫키 라우터·기타 탭 방해 금지·알림 필터·단축키 카드, K9) / Utils(탐색 헬퍼).
// EN: Entry slice of the runtime UI bootstrap. GameManager.Start calls Install(gm), which runs the partial
//     install/wiring stages in a fixed order (later stages read InstallContext fields set by earlier ones).
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Windows.Process;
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
    /// 예외 2건(2026-09-29 점검 R6·R8): 서버 탭 '서버 재부팅' 확인 카드(일반 탭 '설정 초기화' 확인 카드 복제)와 잠금 화면의
    /// [비밀번호를 잊었나요?]·초기화 확인 보기(잠금 카드 요소 복제), 잠금 확인 카드의 기본 비밀번호 안내 줄은 런타임에 만든다 —
    /// 베이크된 요소를 복제해 외관을 공유하므로 새 베이커 없이 붙였다(WireServerRebootButton·LockController.InstallRecovery).
    ///
    /// 경로는 전부 씬 YAML 실측 확인분이다 (5차 T8):
    /// - SettingPanel/NavRail/NavButtons (탭 버튼 11 = TabsEnum + 묶음 구분선 — 순서는 SettingTabOrderBaker.Order, 2026-10 탭 재구성)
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

        /// <summary>
        /// 부트스트랩 진입점 — GameManager.Start가 SaveController.LoadSettings 뒤·잠금 판정 전에 1회 부른다(메인스레드).
        /// PrepareShell이 null(PanelManager/CanvasRect 결손)이면 아무것도 설치하지 않고 끝난다.
        /// 씬 재로드(ProgramRebooter) 뒤에는 새 GameManager가 다시 부르므로 컴포넌트는 매번 새로 AddComponent 한다.
        /// </summary>
        // 이 호출 목록의 순서 = InstallContext 필드 대입 순서(뒤 단계가 앞 단계의 ctx 필드를 읽는다). 재배치 금지.
        public static void Install(GameManager gm)
        {
            // 새 씬을 읽기 시작한다(재시작·설정 초기화로 다시 올린 씬 포함) — 설정 창 보기 거르기의 정적 상태(옛 씬의 루트·구독·"고급" 소제목 목록)를 맨 먼저 비운다.
            // 이 뒤에 만드는 코드 줄 표지·ViewChanged 구독은 새 씬 것이다(C1 검토 후속 M4·C2 검토 후속 M5 — 전에는 SettingsViewFilter.Install 안에서 비웠다).
            SettingsUi.SettingsViewFilter.ResetForScene();
            var ctx = PrepareShell(gm);
            if (ctx == null) return;

            InstallCharacterControllers(gm, ctx);
            InstallClickThrough(gm, ctx);
            InstallDragAndScale(gm, ctx);
            InstallResetPlacementAction(gm, ctx);
            InstallWindowsAndBoundary(gm, ctx);
            InstallResizeGrips(ctx);
            InstallWindowScale(ctx);   // 창 배율(C15) — 창 셋과 컨텍스트 메뉴, 설정 확인 때 다시 적용

            // ── 8) NavRail 탭 11개(= TabsEnum) ───────────────────────────────────────────────
            WireNavRail(ctx.SettingRt, ctx.SettingCtrl);

            // ── 9) 로그창 배선 (툴바 + 채팅 뷰) ─────────────────────────────────
            WireLogWindow(ctx.LogRt, ctx.LogCtrl);

            InstallPopupCloses(gm, ctx);

            // ── 11) 가이드 인앱 뷰어 ────────────────────────────────────────────
            WireGuideButton(ctx.Dimmers, ctx.CanvasRect);

            // ── 11-1) 가이드 탭 본문 (6차) — 정적 섹션을 런타임에 그린다 ────────
            BuildGuideTab(ctx.SettingRt);

            // ── 11-2) '설정 초기화' 카드 버튼(일반 탭 맨 아래 — 옛 초기화 탭) — 같은 탭 안의 확인 카드를 연다 ──
            WireResetTab(ctx.SettingRt, gm.ProgramRebooter != null
                ? gm.ProgramRebooter : Object.FindFirstObjectByType<ProgramRebooter>());

            // ── 11-3) 잠금 탭 배선 — 잠금 카드·비밀번호 바꾸기 카드(옛 비밀번호 탭) (6차 F10) ──
            WireLockTab(ctx.SettingRt, ctx.LockCtrl);
            WirePasswordTab(ctx.SettingRt, ctx.LockCtrl);

            // ── 11-3-1) 잠금 화면 복구 경로 (R8) — 부팅 잠금 판정(GameManager.Start 끝)보다 먼저 ──
            if (ctx.LockCtrl != null) ctx.LockCtrl.InstallRecovery();

            // ── 11-3-2) 서버 탭 '서버 재부팅' 확인 카드 (R6) ─────────────────────
            WireServerRebootButton(ctx.SettingRt, gm.ServerClient);

            // ── 11-4) 스크린샷 포함 토글 (6차 F16) ─────────────────────────────
            WireCaptureToggle(ctx.SettingRt, gm.ToggleManager != null
                ? gm.ToggleManager : Object.FindFirstObjectByType<ToggleManager>());

            // ── 11-6) 음성 탭 호출 활성화 — 어떤 이름에 반응하는지 안내 줄 (C11) ──
            AddCallNameHint(gm.ToggleManager != null
                ? gm.ToggleManager : Object.FindFirstObjectByType<ToggleManager>());
            // ── 11-7) 소리·마이크 탭 마이크 카드 안내 줄 — 말로 대화하려면 켤 곳 둘(캐릭터 앱 C4b) ──
            AddMicHint(ctx.SettingRt);

            // ── 12) 입력창 표시 정책 저장값 정규화 ──────────────────────────────
            // 드롭다운 옵션·행 라벨 재작성은 T6이 씬에 구웠다. 구 3옵션 시절 저장값(2)을
            // 2옵션 체계(0/1)로 접는 정규화는 AppSettings.Normalize가 로드 시 끝내므로,
            // 여기서는 확정값을 드롭다운에 표시만 한다.
            NormalizeIconFadeValue(gm);

            InstallIconVisibility(gm, ctx);
            InstallTrayIcon(gm, ctx);

            // ── 14-2) 업데이트 탭 — 재시작 액션을 트레이와 공유(이중 실행 가드 포함)
            WireUpdateTab(ctx.SettingRt, ctx.Host, ctx.TrayActions != null ? ctx.TrayActions.Restart : null);

            // ── 14-3) 디버그 탭 — 성능/캐릭터/윈도우·입력/로그(탭 활성 중에만 갱신)
            WireDebugTab(ctx.SettingRt, ctx.Host, ctx.CharHost, ctx.Bounds, ctx.Hit, ctx.ScaleCtrl, ctx.App);

            InstallCharacterContextMenu(ctx);
            // ── 14-4) 전역 핫키 라우터(K9 F8/C9) — 트레이 '마이크' 액션을 같은 경로로 쓰므로 트레이 설치 뒤 ──
            InstallHotkeyRouter(gm, ctx);

            InstallSettingsBindings(gm, ctx);
            SettingsUi.SettingsLayoutCheck.Run(ctx.SettingRt);   // 카드 순서가 SettingsLayoutSpec과 다르면 경고 1줄(스펙 2026-10-07)
            InstallCharacterCard(gm, ctx);
            InstallEmotionImageCard(gm, ctx);
            InstallCharacterMapping(gm, ctx);
            InstallBootLoadAlert(gm, ctx);
            InstallPendingNotices(ctx);
            InstallExternalLinkGuard(gm, ctx);
            InstallEscapeRouter(gm, ctx);
            InstallEditorHotkeys(ctx);
            // 설정 줄 단계 표지·'고급 설정 보기'(스펙 2026-10-16 character-app-ui §4) — 모든 설정 줄이 만들어진 뒤. 저장값(misc.showAdvanced, 처음엔 꺼짐)으로
            // 고급 줄과 고급 전용 탭(개발자 도구)을 거르고, 메뉴 맨 아래에 스위치를 붙인다(-uiview가 있으면 그 실행에서만 그 보기 — 저장 안 함)
            SettingsUi.SettingsViewFilter.Install(ctx.SettingRt, ctx.SettingCtrl);
            SettingsUi.AdvancedViewSwitch.Install(ctx.SettingRt);
            // '바로 저장' 표시의 풍선 도움말(스펙 §9-1·§5-1, 캐릭터 앱 C5) — 씬 배지 다섯과 자비스 켜기 줄 배지(JarvisTabController가 Bind 때 붙인다)에 "[취소]로 되돌릴 수 없어요"
            SettingsUi.SaveInstantlyBadges.InstallHints(ctx.SettingRt);
            // 표정·모션 창(스펙 §7·§9-1 ⑧·§4-7, 캐릭터 앱 C8) — 제목 옆 '바로 저장'(설정 창 씬 배지 복제 + 풍선)·맨 위 한 줄·상태 줄, 고급 카드 둘(부위별 터치 반응·진단)을
            // '고급 설정 보기'에 따라(창이 열린 채 바꿔도 바로) — 스위치 설치(SettingsViewFilter.Install) 다음이어야 한다
            if (ctx.MappingRt != null && ctx.MappingRt.TryGetComponent(out CharacterUi.CharacterMappingController mappingCtrl)) mappingCtrl.InstallViewExtras(ctx.SettingRt);
            // 숨긴 값 알림(스펙 §4-6) — 고급이 꺼져 있을 때 고급 칸 값이 기본값과 다르면 그 페이지 맨 아래에 한 줄 + [보기]
            SettingsUi.HiddenValuesNotice.InstallAll(ctx.SettingRt);
            // 서버 연결 탭 상태 카드(스펙 §3-5·§8-4·§8-6) — 관리 패널 줄([관리 패널 열기] 또는 그 PC 안내)·꺼져 있음 줄·'▸ 자세히', 끊겨 있으면 5초마다 관리 패널 찾기
            SettingsUi.ServerStatusExtras.Install(ctx.SettingRt, gm.ServerClient);
            // 캐릭터 탭 맨 위 안내 줄(스펙 §3-1, 캐릭터 앱 C4a) — "이름·성격·목소리는 서버에서 정해요." + [관리 패널 열기](이 컴퓨터) 또는 그 PC의 관리 패널 안내(다른 PC)
            SettingsUi.CharacterServerHint.Install(ctx.SettingRt, gm.ServerClient);
            // 그래픽 탭 '직접 설정' 안내 두 줄(스펙 §3-2, 캐릭터 앱 C4a) — 기본 보기 + 직접 설정이면 [보기], 고급 보기 + 직접 설정 아님이면 [직접 설정으로 바꾸기]
            SettingsUi.GraphicsCustomNotes.Install(ctx.SettingRt);
            // 소리·마이크 탭 '말 시작·끝 감지 파일' 카드(스펙 §3-4, 캐릭터 앱 C4b) — 파일이 없으면 받기 줄, 있으면 기본 보기에서 카드째 숨기고 고급 보기에서 '있음' 줄
            SettingsUi.VadCardView.Install(ctx.SettingRt, gm.AudioModelDownloader);
            // 일반 탭 안내 줄 둘(스펙 §3-6, 캐릭터 앱 C4c) — 리얼톡 카드 머리 아래 첫 설명(기본), '내 감정' 카드(고급)의 안내
            SettingsUi.GeneralTabLines.Install(ctx.SettingRt);
            // 정보 탭(스펙 §3-8·§14-16, 캐릭터 앱 C4d) — 관리 패널 정보 탭과 같은 차례: 배너·이름과 버전·소개·링크 넷·개발자 표기·라이선스·'▸ 사용한 라이브러리'
            SettingsUi.AboutTabView.Install(ctx.SettingRt);
            // 글 높이 맞춤(캐릭터 앱 C7·C8 — 한글 줄바꿈 현대 규칙) — 높이가 고정된 안내 칸(일반 탭 셋·감정 이미지·표정·모션 창 넷)이 글을 따라 커지게(처음 높이가 바닥)
            TextHeightFit.InstallAll(ctx.CanvasRect);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
            InstallDebugLogWindow(gm, ctx);   // -logwindow — 로그 창 스크린샷 무인 촬영용(인자 없으면 무동작)
            InstallDebugMappingWindow(gm, ctx);   // -mappingwindow — 매핑(표정·모션) 창 무인 촬영·글 쏟기용(인자 없으면 무동작)
            InstallDebugCharacterAlert(gm);   // -characteralert — 캐릭터 실패 알림('▸ 자세히' 포함) 무인 촬영·글 쏟기용(인자 없으면 무동작, 캐릭터 앱 C4a)
            InstallDebugConfirmPreview(gm, ctx);   // -confirmpreview — 확인 카드를 하나씩 펼쳐 무인 촬영·글 쏟기(아무것도 누르지 않는다, 인자 없으면 무동작, 캐릭터 앱 C5·C6)
            InstallDebugContextMenu(gm, ctx);   // -contextmenu — 캐릭터 우클릭 메뉴를 띄워 무인 촬영·글 쏟기(누르지 않는다, 인자 없으면 무동작, 캐릭터 앱 C7·C8)
            // 설명서 그림 무인 촬영용 검사 인자 셋(캐릭터 앱 C10) — 서버에 보내지도 저장하지도 누르지도 않는다, 인자 없으면 무동작
            InstallDebugLogSample(gm, ctx);   // -logsample <파일> — 대화 기록 창을 예시 대화로
            InstallDebugLockPreview(gm, ctx);   // -lockpreview — 잠그지 않고 잠금 화면만 보였다 숨긴다
            InstallDebugJarvisConfirmPreview(gm);   // -jarvisconfirmpreview — 자비스 확인 창 하나를 도구 없이 보였다 닫는다
            // 시작 화면 [서버 주소 바꾸기]·[접속 코드 넣기](스펙 2026-10-16 character-app-ui §8-5) — 넘겨받은 칸이 있으면 잠시 뒤 설정 창 '서버 연결' 탭의 그 칸을 연다
            InstallSettingsHandoff(gm, ctx);
        }
    }
}
