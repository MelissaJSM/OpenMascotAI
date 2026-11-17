// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs
// UiRuntimeBootstrap의 트레이 조각 — TrayMenuActions 델리게이트 묶음(잠금 가드·토글 상태 소스·종료/앱 다시 시작·캐릭터 보이기 토글·
// 새 대화 시작(확인 없이)·목소리 끄기, K8 · 화면 캡처(전역 핫키와 같은 경로)·먼저 말 걸기 30분/1시간 쉬기(일시 방해 금지), K9 — 이름은 캐릭터 앱 C7)을
// 만들어 TrayIconService를 설치하고(아이콘 툴팁 = 앱 이름 + 서버 연결 상태, C6), 같은 액션을 캐릭터 우클릭 메뉴·자비스 mascot quit/restart와 공유한다.
// 입력창 표시 정책 정규화·IconVisibilityController 설치도 여기. Install()이 부른다.
// EN: Tray slice — builds the TrayMenuActions delegate set (lock guard, toggle state sources, quit/restart, the
//     "Show mascot" toggle), installs TrayIconService (tooltip = app name + server link state, C6), and shares the same
//     actions with the character context menu and Jarvis.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Layout;
using OpenMascotAI.Live2D;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using OpenMascotAI.Windows;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Native;
using OpenMascotAI.Localization;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Log;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.GUI.Window;
using OpenMascotAI.GUI.Lock;
using OpenMascotAI.Windows.Tray;
using OpenMascotAI.Windows.Process;
using OpenMascotAI.Windows.Display;
using OpenMascotAI.Notifications;
namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 시스템 트레이 배선 — 메뉴 액션 묶음(TrayMenuActions)·종료/재시작·입력창 표시 정책 정규화·아이콘 표시 정책(<c>InstallIconVisibility</c>)·캐릭터 컨텍스트 메뉴(<c>InstallCharacterContextMenu</c>) 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>
        /// 트레이 메뉴 델리게이트를 기존 기능 경로로 배선하고 TrayIconService를 설치한다.
        /// 경로 근거 (실코드/씬 실측):
        /// - 설정: SettingController.OpenOrFocus(열려 있으면 앞으로 가져오기만 — 토글로 닫으며 편집을 버리던 동작 제거, C3) / 대화 기록: LogController.OpenOrFocus(같은 꼴 —
        ///   토글 OnLogs였을 때는 다른 창 뒤에 열려 있던 대화 기록 창이 누르면 닫히기만 했다, 캐릭터 앱 C9 — C7·C8 검토 후속 M-3; 스펙 §6 묶음 '창 열기')
        /// - 마이크: StreamingSampleMic.OnButtonPressed, 상태 = IsRunning
        /// - 리얼톡: SettingController.OnClickRealTalk, 상태 = RuntimeState.IsRealTalk
        /// - 생각 모드: ToggleManager.IsThink, 상태 = RuntimeState.IsThink
        /// - 잠금·비밀번호·도움말·정보·업데이트: 설정 창의 그 탭을 연다(OpenTab → SettingController.OpenAtTabRevealing — 열려 있으면 맨 앞으로 가져와 탭을 바꾼다, 잠겨 있으면 무동작).
        ///   '잠금·비밀번호'는 합친 잠금 탭(잠그기·앱을 켤 때 잠그기·비밀번호 바꾸기) 맨 위 — 옛 '잠금'·'비밀번호 관리' 두 항목을 하나로(스펙 2026-10-16 character-app-ui §6, 캐릭터 앱 C7)
        /// - 설정 초기화…: 일반 탭을 열고 맨 아래 '설정 초기화' 카드가 보이게 스크롤한다(OpenAtTabRevealing → Widgets.InlineConfirmCard.Reveal).
        ///   트레이는 옛 팝업(잠금 메뉴·가이드·About me·비밀번호 변경·초기화 확인)을 열지 않는다
        ///   (2026-10 탭 재구성 — 초기화·잠금 알림 팝업을 여는 죽은 길은 캐릭터 앱 C6에서 지웠다, C4cd 검토 후속 M3)
        /// - 가운데로 불러오기: CharacterDragController.ResetPlacement (스케일 유지)
        /// - 위치·크기 초기화: 대화 기록 창 말풍선 우클릭과 같은 델리게이트(배율 1 + 중앙, C12)
        /// - 새 대화 시작: 확인 없이 BeginNewConversation — 대화 기록 창 "+ 새 대화"와 같은 NewConversationRequest.Preflight·Send(F3 — 캐릭터 앱 C6, 스펙 2026-10-16
        ///   character-app-ui §9-4, C5·C6 검토 후속 M8)
        /// - 목소리 끄기(옛 '조용한 모드'): settings misc.quietMode 직접 기록 + 저장, 상태 = 같은 값(F10)
        /// - 화면 캡처: Capture.GlobalHotkey.RequestAfter(ScreenCapture) — 전역 핫키 '화면 캡처'와 같은 경로(F8/C9)
        /// - 먼저 말 걸기 30분·1시간 쉬기(옛 '30분·1시간 조용히'): settings doNotDisturb.snoozeUntilUtcTicks·snoozeMinutes 직접 기록 + 저장, 체크·남은 시간 = 같은 값(F13)
        /// - 종료: ProgramShutdown.QuitGame(true) 즉시 종료 — 트레이 관례 유지
        /// - 앱 다시 시작: 새 프로세스 기동(Process.Start) 성공 시에만 기존 종료 경로 호출
        /// </summary>
        /// <returns>설치를 시도한 TrayIconService (호출부가 Installed로 판단).</returns>
        static TrayIconService InstallTray(GameManager gm, GameObject host,
            SettingController settingCtrl, LogController logCtrl, GameObject lockPanelGo,
            OpenMascotAI.Live2D.CharacterDragController drag, System.Action resetPlacement,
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
            // 사용자가 직접 켜고 끈 기능을 알린다 — 끊긴 동안 만진 것은 재접속 뒤 되살리지 않고, 마지막 상태로 기록한다(D27).
            var server = gm.ServerClient;

            // 잠금 화면 중에는 종료/재시작 외 전부 차단 — 트레이·캐릭터 우클릭 메뉴가
            // 잠금(LockPanel) 우회 통로가 되면 안 된다. 메뉴 항목은 Locked로 회색 처리되고
            // (TrayMenuModel), 액션의 unlocked() 가드는 심층 방어로 남긴다.
            System.Func<bool> unlocked = () => lockPanelGo == null || !lockPanelGo.activeSelf;
            // 아래에서 만드는 트레이 — '캐릭터 보이기'가 숨기기 전에 트레이가 실제로 설치됐는지 본다(람다가 나중 대입을 잡는다).
            TrayIconService trayRef = null;
            // 캐릭터를 숨긴 채(창이 통째로 숨는다) 창을 여는 항목(설정·대화 기록·탭 지름길)을 누르면 보이지 않는 창이 열리고, 열린 창 때문에 마이크·리얼톡까지
            // 멈췄다(점검 2026-11-17 K-6). 창을 여는 항목은 캐릭터 창부터 다시 보인다 — 잠금 규칙은 그대로다(부르는 쪽이 unlocked()를 먼저 본다).
            System.Action revealWindow = () => { if (app != null && !app.MascotVisible) app.SetMascotVisible(true); };

            var actions = new TrayMenuActions
            {
                Locked = () => !unlocked(),
                // 열려 있으면 앞으로 가져오기만(C3) — 토글이면 창을 찾으려고 다시 누른 사람의 편집이 사라졌다.
                // 서버에 붙지 못한 동안 새로 여는 창은 서버 연결 탭부터 보인다 — 원인과 [관리 패널 열기]가 그 탭에 있다(CU-05, TrayMenuModel.SettingsOpensAtServerTab).
                // 이미 열려 있으면 탭을 바꾸지 않는다(편집 중인 탭을 빼앗지 않게).
                OpenSettings = () =>
                {
                    if (!unlocked() || settingCtrl == null) return;
                    revealWindow();
                    if (!settingCtrl.SettingsOpen && server != null && TrayMenuModel.SettingsOpensAtServerTab(server.Link))
                        settingCtrl.OpenAtTab((int)UISettingEnums.TabsEnum.Server);
                    else
                        settingCtrl.OpenOrFocus();
                },
                // 대화 기록도 같은 꼴(C9 — C7·C8 검토 후속 M-3): 토글이면 다른 창 뒤에 열려 있던 창이 닫히기만 했다
                OpenLogs = () => { if (unlocked() && logCtrl != null) { revealWindow(); logCtrl.OpenOrFocus(); } },
                // '캐릭터 보이기' 토글(C10 — 옛 '마스코트 표시') — 숨김 ↔ 표시. 창이 숨으면 화면에 누를 것이 없어 트레이가 확실한 복구 경로다.
                // 잠금 중에도 막지 않는다 — 창을 되살려 봐야 보이는 건 잠금 패널이라 우회가 아니고,
                // 여기서 막으면 '숨긴 채 잠긴' 상태에서 빠져나올 길이 사라진다.
                // 상태는 창의 실제 표시 여부(TransparentApp.MascotVisible)라 자비스 'mascot hide/show'와 체크가 어긋나지 않는다.
                ToggleMascot = () =>
                {
                    if (app == null) return;
                    bool hide = app.MascotVisible;
                    // 트레이 아이콘이 없으면(등록 실패) 숨긴 창을 되살릴 메뉴가 없다 — 캐릭터 우클릭 메뉴로 숨기는 것을 막고 알린다.
                    if (hide && (trayRef == null || !trayRef.Installed))
                    {
                        gm.ActionManager?.AnnounceText(Loc.T("트레이 아이콘이 없어 숨기면 다시 불러올 수 없어요. 프로그램을 다시 시작해 보세요"), 5f);
                        return;
                    }
                    app.SetMascotVisible(!hide);
                },
                MascotVisible = () => app == null || app.MascotVisible,
                // 표시 모니터 전환 등으로 캐릭터가 화면 밖에 남았을 때의 복구 — 크기는 그대로 두고 위치만 중앙
                // (아래 '위치·크기 초기화'는 스케일 1 복원까지 한다 — 용도가 다르다). drag.ResetPlacement가 위치를 저장한다.
                CenterMascot = () => { if (unlocked() && drag != null) drag.ResetPlacement(); },
                // 크기까지 처음으로(배율 1 + 중앙) — 대화 기록 창 말풍선 우클릭과 같은 델리게이트(C12). 위치·배율을 저장하므로 잠금 중엔 막는다.
                ResetPlacement = () => { if (unlocked()) resetPlacement?.Invoke(); },
                // 새 대화 시작(F3) — 확인 없이 new_conversation(캐릭터 앱 C6). 새 세션을 여는 동작(이전 대화는 대화 기록 창 왼쪽 목록에 남는다)이라 잠금 중엔 막는다(위치·크기 초기화와 같은 규칙).
                StartNewConversation = () => { if (unlocked()) BeginNewConversation(gm, server); },
                // 목소리 끄기(F10 — 옛 '조용한 모드') — 목소리만 끈다. 설정창 밖 기록이라 Current에 쓰고 바로 저장한다(SettingsService.CarryOverExternalFields가 이월).
                // 설정창이 열려 편집 중이면 Draft에도 같이 반영해야 확인 때 되돌아가지 않는다(자비스 토글과 같은 규칙).
                ToggleQuiet = () =>
                {
                    if (!unlocked()) return;   // 잠금 중 설정 파일 기록 금지 (메뉴는 회색이지만 심층 방어)
                    S.EnsureInitialized();
                    var misc = S.Current.misc;
                    misc.quietMode = !misc.quietMode;
                    if (S.Draft != null) S.Draft.misc.quietMode = misc.quietMode;
                    S.Save();
                },
                QuietOn = () => S.Current != null && S.Current.misc.quietMode,
                // 화면 캡처(F8/C9) — 전역 핫키 '화면 캡처'와 같은 경로(GlobalHotkey 눌림 → HotkeyActionRouter → SnippingOverlay 판정·캡처).
                // 메뉴(트레이·캐릭터 우클릭)가 화면에서 사라진 뒤에 찍도록 잠깐 늦춘다. 잠긴 채 찍는 우회 통로가 되면 안 되므로 잠금 중엔 막는다.
                CaptureScreen = () =>
                {
                    if (!unlocked()) return;
                    OpenMascotAI.Capture.GlobalHotkey.RequestAfter(HotkeyAction.ScreenCapture, TrayCaptureDelaySec);
                },
                // 먼저 말 걸기 30분·1시간 쉬기(F13) — 같은 길이로 켜 둔 상태면 풀고, 아니면 지금부터 그 길이만큼 리얼톡·알림 선톡을 쉰다. 설정창 밖 기록이라 Current에 쓰고
                // 바로 저장한다(SettingsService.CarryOverExternalFields가 이월). 편집 중인 Draft에도 같이 반영해야 확인 때 되돌아가지 않는다(목소리 끄기와 같은 규칙).
                ToggleSnooze = minutes =>
                {
                    if (!unlocked()) return;   // 잠금 중 설정 파일 기록 금지 (메뉴는 회색이지만 심층 방어)
                    S.EnsureInitialized();
                    var d = S.Current.doNotDisturb;
                    bool on = DoNotDisturbRules.ToggleSnooze(ref d.snoozeUntilUtcTicks, ref d.snoozeMinutes, minutes, System.DateTime.UtcNow.Ticks);
                    if (S.Draft != null)
                    {
                        S.Draft.doNotDisturb.snoozeUntilUtcTicks = d.snoozeUntilUtcTicks;
                        S.Draft.doNotDisturb.snoozeMinutes = d.snoozeMinutes;
                    }
                    S.Save();
                    OpenMascotAI.Windows.Watchers.DoNotDisturbGate.Invalidate();
                    gm.ActionManager?.AnnounceText(TrayMenuModel.SnoozeNotice(minutes, on));
                },
                // 그 길이로 켜 둔 일시 방해 금지의 남은 분 — 트레이 WndProc 문맥에서도 불리므로 Unity API를 쓰지 않는다(UTC 시계·설정 값만).
                SnoozeRemaining = minutes =>
                {
                    var d = S.Current != null ? S.Current.doNotDisturb : null;
                    return d == null ? 0 : DoNotDisturbRules.SnoozeRemainingFor(d.snoozeUntilUtcTicks, d.snoozeMinutes, minutes, System.DateTime.UtcNow.Ticks);
                },
                ToggleMic = () =>
                {
                    if (!unlocked() || mic == null) return;
                    bool wantOn = !mic.IsRunning;   // 시작은 비동기라 결과가 아니라 사용자가 원한 쪽을 기록한다
                    // 창이 열린 동안 직접 켜고 끈 마이크는 사용자의 선택 — 창을 닫을 때 "열 때 녹음 중이었다"는 기억으로 도로 켜지 않게(K2 검토 후속)
                    if (settingCtrl != null) settingCtrl.ForgetMicResume();
                    mic.OnButtonPressed();
                    if (server != null) server.NoteUserToggle(OpenMascotAI.Server.Protocol.RestorableFeature.Mic, wantOn);
                },
                MicOn = () => mic != null && mic.IsRunning,
                ToggleRealTalk = () =>
                {
                    if (!unlocked() || settingCtrl == null) return;
                    // 서버가 끊긴 동안에는 켜지 않고 알린다(점검 2026-11-17 K-25) — 재접속 시도가 실패할 때마다 리얼톡·생각 모드를 끄므로(ServerClient.Transport)
                    // 체크가 들어갔다가 말없이 풀렸다. 옛 화면 버튼은 끊긴 동안 눌리지 않았는데(SetMainUiInteractable) 그 버튼들이 트레이로 옮겨 오며 막는 곳이 없어졌다.
                    if (!TrayMenuModel.CanToggleServerMode(RuntimeState.IsRealTalk, server != null && server.IsConnected))
                    {
                        gm.ActionManager?.AnnounceText(TrayMenuModel.NeedsServerNotice);
                        return;
                    }
                    settingCtrl.OnClickRealTalk();
                    if (server != null) server.NoteUserToggle(OpenMascotAI.Server.Protocol.RestorableFeature.RealTalk, RuntimeState.IsRealTalk);
                    // 켜고 끈 뒤 그 모드가 무엇을 하는지 한 줄(CU-01 — '먼저 말 걸기 쉬기'와 같은 길)
                    gm.ActionManager?.AnnounceText(TrayMenuModel.ModeNotice(TrayMode.RealTalk, RuntimeState.IsRealTalk));
                },
                RealTalkOn = () => RuntimeState.IsRealTalk,
                ToggleThink = () =>
                {
                    if (!unlocked() || toggleManager == null) return;
                    // 리얼톡과 같은 규칙(K-25) — 끊긴 동안에는 켜지 않고 알린다
                    if (!TrayMenuModel.CanToggleServerMode(RuntimeState.IsThink, server != null && server.IsConnected))
                    {
                        gm.ActionManager?.AnnounceText(TrayMenuModel.NeedsServerNotice);
                        return;
                    }
                    toggleManager.IsThink();
                    if (server != null) server.NoteUserToggle(OpenMascotAI.Server.Protocol.RestorableFeature.Think, RuntimeState.IsThink);
                    gm.ActionManager?.AnnounceText(TrayMenuModel.ModeNotice(TrayMode.Think, RuntimeState.IsThink));
                },
                ThinkOn = () => RuntimeState.IsThink,
                // 자비스 모드 마스터 — 설정 탭 토글과 같은 필드(jarvis.enabled). 설정창 밖 기록이라
                // Current에 직접 쓰고 즉시 저장한다(SettingsService.CarryOverExternalFields가 커밋 시 이월).
                // 설정창이 열려 편집 중이면 Draft에도 같이 반영해야 확인(Apply) 때 되돌아가지 않는다.
                ToggleJarvis = () =>
                {
                    if (!unlocked()) return;   // 잠금 중 설정 파일 기록 금지 (메뉴는 회색이지만 심층 방어)
                    S.EnsureInitialized();
                    var j = S.Current.jarvis;
                    j.enabled = !j.enabled;
                    if (S.Draft != null) S.Draft.jarvis.enabled = j.enabled;
                    S.Save();
                    // 파일 색인도 마스터를 따라간다(P25: 꺼지면 정지, 켜면 설정대로 기동) — 즉시 저장 경로라 커밋 이벤트가 오지 않는다.
                    if (gm.JarvisHost != null) gm.JarvisHost.ApplyFileIndexSettings();
                    // 자비스 마스터 한 줄만 다시 읽는다 — LoadAll(gm)은 설정창 전체 위젯을 저장값으로 되돌려
                    // 사용자가 편집 중이던 다른 탭의 미확정 값을 날려 버린다(트레이 토글의 관할 밖).
                    gm.JarvisTab?.RefreshMaster();
                    gm.ActionManager?.AnnounceText(TrayMenuModel.ModeNotice(TrayMode.Jarvis, j.enabled));   // 그 모드가 무엇을 하는지 한 줄(CU-01)
                },
                JarvisOn = () => S.Current != null && S.Current.jarvis.enabled,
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
                // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-4): '잠금·비밀번호'는 합친 잠금 탭(맨 위 — 잠그기 카드 아래 '비밀번호 바꾸기' 카드),
                // '설정 초기화…'는 일반 탭 맨 아래 빨간 카드 — 탭을 연 뒤 그 카드가 보이게 스크롤한다(이름·묶음은 캐릭터 앱 C7 — 스펙 §6).
                // 탭 지름길도 창을 여는 항목이라 숨겨 둔 캐릭터 창부터 보인다(K-6 — 잠금 중이면 보이지 않고, OpenTab도 아무것도 하지 않는다)
                OpenLock = () => { if (unlocked()) revealWindow(); OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Lock); },
                OpenGuide = () => { if (unlocked()) revealWindow(); OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Guide); },
                OpenAbout = () => { if (unlocked()) revealWindow(); OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.About); },
                ResetSettings = () => { if (unlocked()) revealWindow(); OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Etc, OpenMascotAI.Settings.SettingsLayoutSpec.ResetCardId); },
                OpenUpdate = () => { if (unlocked()) revealWindow(); OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Update); },
                Restart = () =>
                {
                    if (s_restarting) return; // 이중 실행 가드 — 새 프로세스 2개 기동 방지
                    s_restarting = true;
#if !UNITY_EDITOR
                    // 새 프로세스는 이 프로세스가 아직 단일 인스턴스 뮤텍스를 쥔 채 뜬다 — 옛 pid를 넘겨 종료를 기다린 뒤 잡게 한다(D23).
                    if (!AppRelauncher.Relaunch(TrayIconService.ExecutablePath(),
                            OpenMascotAI.Intro.SingleInstanceModel.BuildRelaunchArguments(OpenMascotAI.Native.Win32Process.CurrentPid)))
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

            // 자비스 `mascot quit`/`restart`도 같은 액션을 쓴다 — 종료 절차(재시작 시 기동 성공 확인 →
            // ProgramShutdown.QuitGame(true))를 호스트에서 다시 구현하면 두 경로가 갈라진다.
            OpenMascotAI.JarvisHost.JarvisHost.SetShutdownHooks(actions.Restart, actions.Quit);

            var tray = host.AddComponent<TrayIconService>();
            trayRef = tray;
            tray.Install(TrayMenuModel.Build(actions), OpenMascotAI.Settings.AppInfo.DisplayName,
                app != null ? app.HWnd : System.IntPtr.Zero);
            // 아이콘 툴팁에 서버 연결 상태(C6) — 앱 이름 다음 줄에 "서버: 연결 끊김". 트레이가 1초마다 묻고 바뀌었을 때만 셸에 알린다.
            tray.TooltipSource = () => StatusLightLabels.TrayTooltip(OpenMascotAI.Settings.AppInfo.DisplayName,
                server != null ? server.Link : ServerLink.Connecting);
            return tray;
        }

        /// <summary>트레이 '화면 캡처'가 찍기까지 기다리는 시간(초) — 윈도우 메뉴의 사라지는 효과(선택 항목 페이드)가 캡처에 남지 않게.</summary>
        const float TrayCaptureDelaySec = 0.4f;

        /// <summary>
        /// 새 대화 시작(F3) — 미연결이면 바로 안내하고, 응답을 기다리는 요청이 있으면 그렇다고 알린 뒤, 확인 없이 new_conversation을 보내 새 세션을 연다(이전 대화는
        /// 대화 기록 창 왼쪽 목록에 남아 지워지는 것이 없다 — 대화 기록 창 "+ 새 대화"와 같은 동작, 스펙 2026-10-16 character-app-ui §9-4·2026-10-13 사용자 결정, 캐릭터 앱 C6).
        /// 결과(시작됨 — 이전 대화가 어디 있는지까지·이미 새 대화·실패·시간 초과·늦음·미연결 — 늦음·시간 초과 뒤 실제 결과가 오면 그것도)는 말풍선 안내로(말하는 중이면
        /// 끝난 뒤), 시작됐으면 열린 대화 기록 창(오른쪽 대화·왼쪽 대화 목록)을 다시 읽는다. 옛 확인 카드(Dimmers/NewConversationAlert)는 씬에 남아 쓰지 않는다.
        /// 흐름(연결·기다리는 요청 확인 → 보내기 → 결과마다 안내)은 대화 기록 창 "+ 새 대화"와 같은 NewConversationRequest.Preflight·Send 하나다(C5·C6 검토 후속 M8 —
        /// 서버 클라이언트가 없으면 이제 조용히 끝내지 않고 '연결되어 있지 않아…' 안내를 낸다).
        /// </summary>
        static void BeginNewConversation(GameManager gm, ServerClient server)
        {
            var queue = PendingNoticeRunner.Queue;
            if (!OpenMascotAI.Server.Protocol.NewConversationRequest.Preflight(server != null && server.IsConnected, server != null && server.NewConversationPending,
                    text => queue.EnqueueRepeatable(text)))
                return;
            OpenMascotAI.Server.Protocol.NewConversationRequest.Send(server.RequestNewConversation, text => queue.EnqueueRepeatable(text), outcome =>
            {
                if (outcome == OpenMascotAI.Server.Protocol.NewConversationOutcome.Started && gm != null && gm.LogController != null)
                    gm.LogController.ReloadIfOpen();
            });
        }

        /// <summary>즉시 종료 — ProgramShutdown.QuitGame(true)를 우선하고, 없으면 Application.Quit 폴백.</summary>
        static void QuitNow(ProgramShutdown shutdown)
        {
            // 기존 종료 경로(ProgramShutdown.QuitGame(true) → Application.Quit) 사용 —
            // TransparentApp.OnApplicationQuit의 창 스타일 복원 등 정리 경로가 함께 돈다.
            if (shutdown != null) shutdown.QuitGame(true);
            else Application.Quit();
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

        /// <summary>13) 근접 기반 입력창 표시 — IconVisibilityController 배선.</summary>
        static void InstallIconVisibility(GameManager gm, InstallContext ctx)
        {
            // ── 13) 근접 기반 입력창 표시 ───────────────────────────────────────
            var iconVis = ctx.Host.AddComponent<IconVisibilityController>();
            iconVis.BoundsProvider = ctx.Bounds;
            iconVis.Fade = gm.FadeControllerUser != null
                ? gm.FadeControllerUser : Object.FindFirstObjectByType<FadeControllerUser>();
            if (ctx.Input != null)
                iconVis.InputGroup = GetOrAddCanvasGroup(ctx.Input.gameObject);
        }

        /// <summary>14) 시스템 트레이 설치 + 작업표시줄 숨김 — 5차에서 캐릭터 곁 액션 아이콘이 삭제돼 트레이가 유일한 진입점이다.</summary>
        static void InstallTrayIcon(GameManager gm, InstallContext ctx)
        {
            // ── 14) 시스템 트레이 + 작업표시줄 숨김 ─────────────────────────────
            // (폴백 복원 경로도 함께 제거 — 아이콘 오브젝트 자체가 씬에 없다).
            var tray = InstallTray(gm, ctx.Host, ctx.SettingCtrl, ctx.LogCtrl, ctx.LockPanelGo, ctx.Drag, ctx.ResetPlacement, out ctx.TrayActions);
            ctx.App = gm.TransparentApp;
            // 실행 중 모니터 연결·분리·해상도 변경(WM_DISPLAYCHANGE) → 표시 모니터 선택 다시 적용·캡처 영역 갱신(D37).
            // 트레이가 메인 창 WndProc을 이미 서브클래싱하고 있어 메시지를 거기서 받는다(설치가 늦어져도 설치된 뒤부터 받는다).
            if (tray != null && ctx.App != null)
            {
                var displayApp = ctx.App;
                tray.DisplayChanged += () => { if (displayApp != null) displayApp.OnDisplayConfigurationChanged(); };
            }
            // 진입점 상실 방지 — 트레이 설치 성공 시에만 작업표시줄에서 숨긴다.
            if (tray != null && tray.Installed && ctx.App != null) ctx.App.EnableToolWindow();
            else if (tray != null && ctx.App != null)
            {
                // 창 핸들을 아직 못 찾아 설치가 미뤄졌다(D20) — 재시도로 설치되면 그때 숨긴다.
                var app = ctx.App;
                tray.InstalledLate += () => { if (app != null) app.EnableToolWindow(); };
            }
        }

        /// <summary>14-1) 캐릭터 우클릭 메뉴 (트레이 액션 공유) — 항목은 열 때마다 새로 만들어야 토글 체크 표시가 현재 상태를 따른다.</summary>
        static void InstallCharacterContextMenu(InstallContext ctx)
        {
            // ── 14-1) 캐릭터 우클릭 메뉴 (트레이 액션 공유) ─────────────────────
            var charMenuFont = FindFontIn(ctx.CanvasRect);
            var charMenu = ctx.Host.AddComponent<CharacterContextMenuController>();
            charMenu.HitService = ctx.Hit;
            charMenu.ClickThrough = ctx.ClickThrough;
            charMenu.Drag = ctx.Drag;
            charMenu.ShowMenu = screenPos => OpenMascotAI.GUI.Widgets.ContextMenu.Show(
                ctx.CanvasRect, screenPos,
                ContextMenuModel.FromTray(TrayMenuModel.Build(ctx.TrayActions)),
                charMenuFont);
        }
    }
}
