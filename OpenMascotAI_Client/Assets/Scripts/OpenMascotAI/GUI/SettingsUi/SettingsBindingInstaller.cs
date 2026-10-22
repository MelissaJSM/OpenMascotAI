// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingsBindingInstaller.cs
// 씬 위젯(드롭다운·토글·스크롤바·입력창) ↔ settings.json 필드의 선언적 바인딩 등록부(순수 C# 클래스, 앱 수명당 1인스턴스).
// UiRuntimeBootstrap.Install 끝에서 Install(gm)을 1회 부르고, 설정창 열기/취소/커밋 후처리가 LoadAll(gm)으로 전체를 재동기화한다.
// 탭 컨트롤러(Jarvis/Sound/Voice)는 Bindings에 자기 행을 더 등록한다.
// EN: Declarative registry that binds scene widgets to settings fields (one line per setting) with preview hooks;
//     Install(gm) runs once from UiRuntimeBootstrap, LoadAll(gm) resyncs every widget from the active settings.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OpenMascotAI.Settings;
using OpenMascotAI.Windows;

using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Windows.Display;
using OpenMascotAI.Windows.Watchers;
namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 위젯 1개 = 설정 필드 1개 선언 등록(한 곳). 항목 추가 = 여기 한 줄.
    /// get/set은 SettingsService.Active(Draft 편집 중엔 Draft)를 대상으로 한다.
    /// onChanged 훅 = 구 isClick=true 본문의 미리보기 부수효과 이관.
    ///
    /// **수명**: Install은 앱 수명당 1회지만, 재부팅(ProgramRebooter)이 MainScene을
    /// 다시 로드하면 UiRuntimeBootstrap이 새 위젯 인스턴스 위에서 또 돈다. 그때는
    /// 반드시 **새 설치기 인스턴스**를 만들어 GameManager.SettingsBindings에 대입해야
    /// 한다(구 BindingSet은 파괴된 위젯을 붙들고 있는 쓰레기다) — 배선부 참고.
    /// </summary>
    public sealed class SettingsBindingInstaller
    {
        /// <summary>모든 바인딩 묶음 — 탭 컨트롤러도 여기에 Add한다. LoadAll 한 번으로 전체 동기화.</summary>
        public BindingSet Bindings { get; } = new BindingSet();
        /// <summary>대기 모션 랜덤 간격의 min&lt;max 제약·분 환산 모델(슬라이더 두 개가 공유). 단위는 분(C4).</summary>
        public IdleIntervalModel IdleModel { get; } = new IdleIntervalModel();

        /// <summary>바인딩 대상 설정 — Draft 편집 중엔 Draft, 아니면 Current.</summary>
        static AppSettings S => SettingsService.Active;

        // 미리보기 훅에서 매 프레임 탐색하지 않도록 1회 해석 후 캐시(파괴 시 재탐색).
        DesktopObserver _observer;
        /// <summary>DesktopObserver 지연 해석(파괴되면 재탐색).</summary>
        DesktopObserver Observer
            => _observer != null ? _observer : (_observer = UnityEngine.Object.FindFirstObjectByType<DesktopObserver>());

        // 표시 모니터 드롭다운 — 옵션은 설정을 열 때마다 현재 모니터 목록으로 갱신(LoadAll).
        TMP_Dropdown _monitorDropdown;

        // 리얼톡 캡처 디스플레이 드롭다운 — 옵션은 Win32 모니터 목록, 설정을 열 때마다 갱신(LoadAll).
        TMP_Dropdown _captureMonitorDropdown;

        /// <summary>LoadAll이 바인딩을 동기화하기 직전 — 옵션 목록이 바뀌는 탭(사운드: 재생 장치·마이크)이 목록을 새로 채운다.</summary>
        public event Action OptionsRefreshing;

        /// <summary>Install() 단계 사이에 넘기는 위젯 리스트 묶음 — 인자 5개를 한 값으로(2026-09-17 T8).</summary>
        struct BindingCtx
        {
            /// <summary>매니저 허브.</summary>
            public GameManager Gm;
            /// <summary>DropdownManager.Dropdowns(인덱스 = DropDownEnum).</summary>
            public List<TMP_Dropdown> Dd;
            /// <summary>ToggleManager.Toggles(인덱스 = TogglesEnum).</summary>
            public List<Toggle> Tg;
            /// <summary>SideBarManager.Scrollbars(인덱스 = ScrollbarEnum).</summary>
            public List<Scrollbar> Sb;
            /// <summary>InputHandler.Inputs(인덱스 = InputEnum).</summary>
            public List<TMP_InputField> Inputs;
            /// <summary>폰트 크기 행 표시 같은 미리보기 훅이 참조.</summary>
            public SettingController SettingController;
        }

        /// <summary>GameManager 배선 완료 후 1회 호출 (UiRuntimeBootstrap.Install 끝에서).</summary>
        public void Install(GameManager gm)
        {
            if (gm == null) { Debug.LogError("[SettingsBinding] GameManager 없음 — 바인딩 설치 중단"); return; }
            SettingsService.EnsureInitialized();   // Awake 순서와 무관하게 안전(멱등)

            var ctx = new BindingCtx
            {
                Gm = gm,
                Dd = gm.DropdownManager != null ? gm.DropdownManager.Dropdowns : null,
                Tg = gm.ToggleManager != null ? gm.ToggleManager.Toggles : null,
                Sb = gm.SideBarManager != null ? gm.SideBarManager.Scrollbars : null,
                Inputs = gm.InputHandler != null ? gm.InputHandler.Inputs : null,
                SettingController = gm.SettingController,
            };

            InstallCharacterBindings(ctx);
            InstallChatAndVoiceBindings(ctx);
            InstallDesktopBindings(ctx);
            InstallUpdateServerMiscBindings(ctx);
            InstallLanguageBinding(ctx);
            InstallWindowScaleBinding(ctx);
        }

        /// <summary>대기 모션·표정·시선 등 Character 탭(스크롤바 포함) 바인딩.</summary>
        void InstallCharacterBindings(BindingCtx ctx)
        {
            var gm = ctx.Gm; var tg = ctx.Tg; var sb = ctx.Sb;

            // ── Character ──────────────────────────────────────────────
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsTouchMotion, "IsTouchMotion"),
                () => S.character.touchMotion, v => S.character.touchMotion = v);
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsMouseChaser, "IsMouseChaser"),
                () => S.character.lookTarget, v => S.character.lookTarget = v);
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsThinkBalloon, "IsThinkBalloon"),
                () => S.character.thinkBalloon, v => S.character.thinkBalloon = v);
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsIdleMotion, "IsIdleMotion"),
                () => S.character.idleMotion, v => S.character.idleMotion = v,
                _ =>
                {
                    UpdateIdleWidgets(gm);
                    // 구 IsIdleMotionController의 즉시 반영 — 대기 모션 코루틴 재판정.
                    // (IdleCharacterAction의 판정 소스는 Current이고 설정창이 열린 동안은 조기 반환하므로
                    //  여기서는 사실상 no-op — 커밋 후 LoadAll의 재호출이 확정값으로 최종 판정한다.)
                    if (gm.ActionManager != null) gm.ActionManager.IdleCharacterAction();
                });
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsIdleMotionRandom, "IsIdleMotionRandom"),
                () => S.character.idleMotionRandom, v => S.character.idleMotionRandom = v,
                _ => UpdateIdleWidgets(gm));

            // 대기 모션 슬라이더 — min<max 제약은 IdleIntervalModel이 판정,
            // 제약 결과(클램프된 초)를 다시 0~1로 저장한다. 손잡이도 클램프 결과로 되감아
            // "손잡이는 60초인데 표시는 9초" 같은 어긋남을 없앤다 — 그래서 어댑터를
            // 지역 변수로 잡는다(Add에 넘기기 전에 참조가 필요하다).
            var maxBar = Pick(sb, (int)UISettingEnums.ScrollbarEnum.IdleMotionRandomMax, "IdleMotionRandomMax");
            if (maxBar != null)
            {
                var maxWidget = new ScrollbarWidget(maxBar);
                Bindings.Add(maxWidget, () => S.character.idleRandomMax,
                    v =>
                    {
                        IdleModel.SetMaxFrom01(v);
                        S.character.idleRandomMax = IdleModel.Max01;
                        // 클램프 결과 표시 동기화 — SetSilently라 재발화 없음
                        maxWidget.SetSilently(IdleModel.Max01);
                    },
                    _ => SetIdleLabel(gm, UISettingEnums.TextsEnum.IdleMotionRandomMax, IdleModel.MaxMinutes));
            }
            var minBar = Pick(sb, (int)UISettingEnums.ScrollbarEnum.IdleMotionRandomMin, "IdleMotionRandomMin");
            if (minBar != null)
            {
                var minWidget = new ScrollbarWidget(minBar);
                Bindings.Add(minWidget, () => S.character.idleRandomMin,
                    v =>
                    {
                        IdleModel.SetMinFrom01(v);
                        S.character.idleRandomMin = IdleModel.Min01;
                        // 클램프 결과 표시 동기화 — SetSilently라 재발화 없음
                        minWidget.SetSilently(IdleModel.Min01);
                    },
                    _ => SetIdleLabel(gm, UISettingEnums.TextsEnum.IdleMotionRandomMin, IdleModel.MinMinutes));
            }
            AddScrollbar(Pick(sb, (int)UISettingEnums.ScrollbarEnum.IdleMotionFixed, "IdleMotionFixed"),
                () => S.character.idleFixed, v => S.character.idleFixed = v,
                v => SetIdleLabel(gm, UISettingEnums.TextsEnum.IdleMotionFixed, IdleIntervalModel.FixedMinutesFrom01(v)));
        }

        /// <summary>말풍선·폰트 크기(Chat)·마이크·통화 즉시 시작(Voice) 바인딩.</summary>
        void InstallChatAndVoiceBindings(BindingCtx ctx)
        {
            var gm = ctx.Gm; var tg = ctx.Tg; var sb = ctx.Sb; var dd = ctx.Dd;
            var settingController = ctx.SettingController;

            // ── Chat ───────────────────────────────────────────────────
            AddScrollbar(Pick(sb, (int)UISettingEnums.ScrollbarEnum.TalkFontScrollbar, "TalkFontScrollbar"),
                () => S.chat.talkingFontSize, v => S.chat.talkingFontSize = v,
                t =>
                {
                    // 구 SetTalkFontSize 미리보기: 8~72pt 매핑 + % 표시
                    if (gm.TextManager != null && gm.TextManager.TalkText != null)
                        gm.TextManager.TalkText.fontSize = Mathf.Lerp(8f, 72f, t);
                    SetText(gm, UISettingEnums.TextsEnum.FontSizeText, $"{(int)(t * 100)}%");
                });
            AddDropdown(Pick(dd, (int)UISettingEnums.DropDownEnum.BubbleText, "BubbleText"),
                () => S.chat.bubbleText, v => S.chat.bubbleText = v,
                v =>
                {
                    // 구 SetBubbleText 미리보기: 폰트 크기 조절 UI 표시 여부
                    if (settingController != null && settingController.FontSizeObject != null)
                        SettingLevelTag.SetContext(settingController.FontSizeObject, v > 0);   // 상황 줄 — 단계 표지와 합친다(스펙 2026-10-16 §4-5)
                });
            // 입력창 표시 — 항상·근접·숨김(ChatInputModeModel). 숨김은 옛 "키보드 입력" 토글을 끈 것과 같다(스키마 v6에서 합침).
            AddDropdown(Pick(dd, (int)UISettingEnums.DropDownEnum.IconFade, "IconFade"),
                () => S.chat.iconFade, v => S.chat.iconFade = v);

            // ── Voice ──────────────────────────────────────────────────
            // 마이크 드롭다운(사운드 탭으로 이동) — Draft만 바꾼다. 실제 녹음 장치는 확인 시 MicrophoneRecord.ApplySavedDevice.
            // 옵션이 채워지기 전(부팅 첫 순간)에는 빈 문자열이 올 수 있으므로 저장하지 않는다.
            var micDropdown = Pick(dd, (int)UISettingEnums.DropDownEnum.MicDevice, "MicDevice");
            MarkUserData(micDropdown);   // 장치 이름은 사용자 데이터 — 글 쏟기(-uitextdump)가 건너뛴다(스펙 2026-10-16 §10-1)
            AddDropdownText(micDropdown,
                () => S.voice.micDevice, v => { if (!string.IsNullOrEmpty(v)) S.voice.micDevice = v; });
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsCallNow, "IsCallNow"),
                () => S.voice.callNow, v => S.voice.callNow = v);
        }

        /// <summary>화면 전송 간격·해상도·캡처 디스플레이·발화 적극성·창 표시 모니터(Desktop) 바인딩.</summary>
        void InstallDesktopBindings(BindingCtx ctx)
        {
            var gm = ctx.Gm; var tg = ctx.Tg; var sb = ctx.Sb; var dd = ctx.Dd;

            // ── Desktop ────────────────────────────────────────────────
            AddScrollbar(Pick(sb, (int)UISettingEnums.ScrollbarEnum.MinSendIntervalScrollbar, "MinSendInterval"),
                () => S.desktop.minSendInterval, v => S.desktop.minSendInterval = v,
                t =>
                {
                    // 구 SetMinSendInterval 미리보기: 1~60초 표시 + 옵저버 즉시 반영. 값 글은 단위를 붙인 정수("10초" — 옛 "10.0s", 캐릭터 앱 C4c)
                    float val = Mathf.Lerp(1f, 60f, t);
                    SetText(gm, UISettingEnums.TextsEnum.MinSendIntervalText, GeneralTabModel.IntervalLabel(val));
                    var observer = Observer;
                    if (observer != null) observer.minSendInterval = val;
                });
            // 화면 읽는 해상도 — 선택지 글은 쉬운 말(씬 — 낮음·보통·높음·최고, 영어 화면은 번역), 저장값은 옛 영어 이름 그대로(DesktopObserver가 읽는다).
            // 글이 아니라 자리로 묶는다(캐릭터 앱 C4c — 전에는 선택지 글이 곧 저장값이라 글을 바꿀 수 없었다)
            AddDropdown(Pick(dd, (int)UISettingEnums.DropDownEnum.RealtimePixel, "RealtimePixel"),
                () => GeneralTabModel.PixelIndexOf(S.desktop.realTalkPixel), v => S.desktop.realTalkPixel = GeneralTabModel.PixelValueAt(v));
            // 리얼톡 캡처 디스플레이 — 미리보기 없음(옵저버가 캡처마다 설정을 읽는다; 스펙 2026-09-13 realtalk-capture-monitor §4-5)
            _captureMonitorDropdown = Pick(dd, (int)UISettingEnums.DropDownEnum.CaptureMonitor, "CaptureMonitor");
            MarkUserData(_captureMonitorDropdown);   // 모니터 이름은 사용자 데이터(장치 이름) — 글 쏟기가 건너뛴다(C1 검토 후속 M3)
            RefreshCaptureMonitorOptions();
            AddDropdownText(_captureMonitorDropdown,
                () => OpenMascotAI.Layout.CaptureMonitorModel.OptionFromSetting(S.desktop.captureMonitor),
                v => S.desktop.captureMonitor = OpenMascotAI.Layout.CaptureMonitorModel.SettingFromOption(v));
            AddDropdown(Pick(dd, (int)UISettingEnums.DropDownEnum.SpeakLevel, "SpeakLevel"),
                () => S.desktop.speakLevel, v => S.desktop.speakLevel = SpeakLevelModel.Clamp(v));
            // 리얼톡 관찰 중 모르는 대상 웹 검색 — 패킷 lookup으로만 전달, 미리보기 없음(스펙 2026-09-08 observe-lookup §4)
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsRealTalkLookup, "IsRealTalkLookup"),
                () => S.desktop.realTalkLookup, v => S.desktop.realTalkLookup = v);
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsCaptureVisible, "IsCaptureVisible"),
                () => S.desktop.captureVisible, v => S.desktop.captureVisible = v,
                v =>
                {
                    // 구 IsCaptureVisibleController 미리보기: 창 표시 어피니티 즉시 반영
                    var app = gm.TransparentApp;
                    if (app != null) app.ApplyCaptureVisibility(v);
                });
            _monitorDropdown = Pick(dd, (int)UISettingEnums.DropDownEnum.TargetMonitor, "TargetMonitor");
            MarkUserData(_monitorDropdown);   // 모니터 이름은 사용자 데이터(장치 이름)
            RefreshMonitorOptions();
            AddDropdownText(_monitorDropdown,
                () => string.IsNullOrEmpty(S.desktop.targetMonitor)
                    ? OpenMascotAI.Layout.MonitorSelectionModel.DefaultLabel
                    : S.desktop.targetMonitor,
                v => S.desktop.targetMonitor = OpenMascotAI.Layout.MonitorSelectionModel.SettingFromOption(v));
        }

        /// <summary>업데이트 확인·서버 접속 정보·감정 표시·알림·시작 시 실행(Update/Server/Misc) 바인딩.</summary>
        void InstallUpdateServerMiscBindings(BindingCtx ctx)
        {
            var gm = ctx.Gm; var tg = ctx.Tg; var dd = ctx.Dd; var inputs = ctx.Inputs;

            // ── Update ─────────────────────────────────────────────────
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsUpdateCheckOnStartup, "IsUpdateCheckOnStartup"),
                () => S.update.checkOnStartup, v => S.update.checkOnStartup = v);

            // ── Server ─────────────────────────────────────────────────
            AddInput(Pick(inputs, (int)UISettingEnums.InputEnum.ServerIP, "ServerIP"),
                () => S.server.ip, v => S.server.ip = v);
            AddInput(Pick(inputs, (int)UISettingEnums.InputEnum.ServerPort, "ServerPort"),
                () => S.server.port, v => S.server.port = v);

            // ── Misc ───────────────────────────────────────────────────
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsEmotion, "IsEmotion"),
                () => S.misc.emotion, v => S.misc.emotion = v);
            AddDropdown(Pick(dd, (int)UISettingEnums.DropDownEnum.Notification, "Notification"),
                () => S.misc.alertNotification, v => S.misc.alertNotification = v,
                v => { if (gm.NotificationManager != null) gm.NotificationManager.SetMode(v); });
            // 레지스트리 반영은 커밋 부수효과(SettingController.RunCommitSideEffects) — 미리보기 없음
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsLaunchOnStartup, "IsLaunchOnStartup"),
                () => S.misc.launchOnStartup, v => S.misc.launchOnStartup = v);
            // 시작할 때 마이크·리얼톡을 마지막 상태로 켜기(D27) — 다음 기동의 첫 헬스 OK에서 ServerClient가 읽는다. 미리보기 없음
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsRestoreLastState, "IsRestoreLastState"),
                () => S.misc.restoreLastState, v => S.misc.restoreLastState = v);
            // 하루 첫 인사(F22) — 그날 첫 헬스 OK에서 ServerClient가 읽는다(기본 켬, 결정 G11). 미리보기 없음
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsDailyGreeting, "IsDailyGreeting"),
                () => S.misc.dailyGreeting, v => S.misc.dailyGreeting = v);
        }

        /// <summary>UI 언어 드롭다운 — 옵션은 번역하지 않는 고정 표기(모르는 언어로 바꿔도 되돌릴 수 있게). 적용은 확인 시 소프트 리부트
        /// (SettingController.OnSettingsApply). 스펙 2026-09-15 ui-i18n §4-4</summary>
        void InstallLanguageBinding(BindingCtx ctx)
        {
            var dd = ctx.Dd;

            var languageDropdown = Pick(dd, (int)UISettingEnums.DropDownEnum.UiLanguage, "UiLanguage");
            if (languageDropdown != null)
            {
                languageDropdown.options = new List<TMP_Dropdown.OptionData>
                {
                    new TMP_Dropdown.OptionData("한국어"),   // loc-ignore
                    new TMP_Dropdown.OptionData("English"),
                };
                AddDropdown(languageDropdown,
                    () => UiLanguageModel.IndexOf(S.misc.uiLanguage),
                    v => S.misc.uiLanguage = UiLanguageModel.FromIndex(v));
            }
        }

        /// <summary>
        /// 창 배율 드롭다운(보고서 C15, 기타 탭 '창 배율' 카드 — WindowScaleRowBaker) — 옵션은 번역하지 않는 숫자 표기(100%·125%·150%).
        /// Draft를 편집하고, 확인(커밋) 때 WindowScaleApplier.ApplyFromSettings(SettingsCommitted)가 열린 창에 바로 적용한다 — 미리보기는 없다
        /// (고르는 동안 설정 창이 커지면 펼친 목록이 손 밑에서 움직인다).
        /// </summary>
        void InstallWindowScaleBinding(BindingCtx ctx)
        {
            var dd = Pick(ctx.Dd, (int)UISettingEnums.DropDownEnum.WindowScale, "WindowScale");
            if (dd == null) return;
            var options = new List<TMP_Dropdown.OptionData>();
            foreach (var label in WindowScaleModel.Labels()) options.Add(new TMP_Dropdown.OptionData(label));
            dd.options = options;
            AddDropdown(dd,
                () => WindowScaleModel.IndexOf(S.misc.windowScalePercent),
                v => S.misc.windowScalePercent = WindowScaleModel.FromIndex(v));
        }

        /// <summary>구 SetMotionCheck: 대기 모션 토글 조합에 따른 슬라이더 표시.</summary>
        void UpdateIdleWidgets(GameManager gm)
        {
            var am = gm.ActionManager;
            if (am == null) return;
            bool isIdle = S.character.idleMotion;
            bool isRandom = S.character.idleMotionRandom;
            // 고급 줄이라 단계 표지가 숨길 수 있다 — SetActive 대신 SetContext(단계와 상황을 표지가 합친다, 스펙 2026-10-16 §4-5). 줄이 없으면 아무것도 안 한다
            SettingLevelTag.SetContext(am.IsIdleMotionRandom, isIdle);
            SettingLevelTag.SetContext(am.IdleMotionRandomMax, isIdle && isRandom);
            SettingLevelTag.SetContext(am.IdleMotionRandomMin, isIdle && isRandom);
            SettingLevelTag.SetContext(am.IdleMotionFixed, isIdle && !isRandom);
        }

        /// <summary>사용자 데이터(장치·모니터 이름) 드롭다운 표지 — 기본 화면 글 쏟기(-uitextdump)가 그 선택지를 모으지 않는다(스펙 2026-10-16 §10-1).</summary>
        static void MarkUserData(Component c)
        {
            if (c != null) UiTextRole.Mark(c.gameObject, UiTextRole.Kind.UserData);
        }

        /// <summary>설정창 열기/취소/부팅 공통: 저장 상태 → 위젯·미리보기 전체 동기화.</summary>
        public void LoadAll(GameManager gm)
        {
            if (gm == null) return;
            SettingsService.EnsureInitialized();
            IdleModel.LoadFrom01(S.character.idleRandomMin, S.character.idleRandomMax);
            RefreshMonitorOptions();   // 모니터 연결/해제 반영 — 저장값 매칭은 LoadAll의 SetSilently가 수행
            RefreshCaptureMonitorOptions();
            // 마이크를 새로 꽂았으면 반영 — 값은 아래 LoadAll이 저장값으로 맞춘다.
            if (gm.MicrophoneRecord != null) gm.MicrophoneRecord.RefreshMicOptions();
            OptionsRefreshing?.Invoke();
            Bindings.LoadAll();
            if (gm.SettingController != null) gm.SettingController.GraphicsPanel.LoadFromActive();
        }

        /// <summary>표시 모니터 드롭다운 옵션 재구성 — [기본, 1: …, 2: …]. 저장 라벨이 목록에
        /// 없으면 DropdownTextWidget.SetSilently가 0번(기본)을 표시한다(저장값은 보존).</summary>
        void RefreshMonitorOptions()
        {
            if (_monitorDropdown == null) return;
            var displays = new List<DisplayInfo>();
            Screen.GetDisplayLayout(displays);
            var descs = new List<OpenMascotAI.Layout.MonitorSelectionModel.MonitorDesc>(displays.Count);
            foreach (var d in displays)
                descs.Add(new OpenMascotAI.Layout.MonitorSelectionModel.MonitorDesc(d.name, d.width, d.height));
            // 저장·매칭은 한국어 원문 라벨, 화면에는 번역 라벨(스펙 2026-09-15 ui-i18n §4-7)
            DropdownRawOptions.Set(_monitorDropdown,
                OpenMascotAI.Layout.MonitorSelectionModel.BuildOptions(descs),
                OpenMascotAI.Layout.MonitorSelectionModel.BuildOptions(descs, display: true));
        }

        /// <summary>캡처 디스플레이 드롭다운 옵션 재구성 — [캐릭터가 있는 화면, 1: …, 2: …](Win32 목록).
        /// 저장 라벨이 목록에 없으면 DropdownTextWidget.SetSilently가 0번(기본)을 표시한다(저장값은 보존).</summary>
        void RefreshCaptureMonitorOptions()
        {
            if (_captureMonitorDropdown == null) return;
            var monitors = MonitorInterop.ListMonitors();
            DropdownRawOptions.Set(_captureMonitorDropdown,
                OpenMascotAI.Layout.CaptureMonitorModel.BuildOptions(monitors),
                OpenMascotAI.Layout.CaptureMonitorModel.BuildOptions(monitors, display: true));
        }

        // ── 등록 헬퍼 ──────────────────────────────────────────────────
        // 씬 리스트가 드리프트해 슬롯이 비어도 Install 전체가 예외로 죽지 않게 한다
        // (해당 항목만 경고 후 생략 — 나머지 설정은 정상 동작).

        /// <summary>씬 리스트에서 index의 위젯을 꺼낸다. 슬롯이 비었거나 범위 밖이면 경고 후 null(호출자는 그 항목만 생략).</summary>
        static T Pick<T>(IList<T> list, int index, string label) where T : Component
        {
            if (list == null || index < 0 || index >= list.Count || list[index] == null)
            {
                Debug.LogWarning($"[SettingsBinding] 위젯 결손({label}) — 해당 항목 바인딩 생략");
                return null;
            }
            return list[index];
        }

        /// <summary>위젯이 있으면 ToggleWidget으로 감싸 등록(없으면 생략).</summary>
        void AddToggle(Toggle w, Func<bool> get, Action<bool> set, Action<bool> onChanged = null)
        {
            if (w != null) Bindings.Add(new ToggleWidget(w), get, set, onChanged);
        }

        /// <summary>위젯이 있으면 ScrollbarWidget으로 감싸 등록(없으면 생략).</summary>
        void AddScrollbar(Scrollbar w, Func<float> get, Action<float> set, Action<float> onChanged = null)
        {
            if (w != null) Bindings.Add(new ScrollbarWidget(w), get, set, onChanged);
        }

        /// <summary>위젯이 있으면 인덱스 어댑터(DropdownWidget)로 등록(없으면 생략).</summary>
        void AddDropdown(TMP_Dropdown w, Func<int> get, Action<int> set, Action<int> onChanged = null)
        {
            if (w != null) Bindings.Add(new DropdownWidget(w), get, set, onChanged);
        }

        /// <summary>위젯이 있으면 문자열 어댑터(DropdownTextWidget)로 등록 — 저장값이 인덱스가 아니라 라벨/원문인 드롭다운용.</summary>
        void AddDropdownText(TMP_Dropdown w, Func<string> get, Action<string> set, Action<string> onChanged = null)
        {
            if (w != null) Bindings.Add(new DropdownTextWidget(w), get, set, onChanged);
        }

        /// <summary>위젯이 있으면 InputWidget(onEndEdit 확정)으로 등록(없으면 생략).</summary>
        void AddInput(TMP_InputField w, Func<string> get, Action<string> set, Action<string> onChanged = null)
        {
            if (w != null) Bindings.Add(new InputWidget(w), get, set, onChanged);
        }

        /// <summary>TextManager.Texts[which]에 값 표시 문자열을 쓴다(슬롯 결손이면 무시).</summary>
        static void SetText(GameManager gm, UISettingEnums.TextsEnum which, string value)
        {
            var list = gm.TextManager != null ? gm.TextManager.Texts : null;
            int i = (int)which;
            if (list == null || i < 0 || i >= list.Count || list[i] == null) return;
            list[i].text = value;
        }

        /// <summary>
        /// 대기 모션 간격 값 라벨 — 단위를 붙인다("10분", C4). 실제 타이머는 분인데 단위 없는 숫자라 초로 읽혔다.
        /// 값 칸은 영어 "60 min"까지 들어가게 넓혀 두었고(SettingsWordingBaker, C16) 줄바꿈도 베이크에서 끄지만, 구 씬을 대비해 여기서도 끈다
        /// (오른쪽 정렬이라 왼쪽으로만 자란다).
        /// </summary>
        static void SetIdleLabel(GameManager gm, UISettingEnums.TextsEnum which, int minutes)
        {
            var list = gm.TextManager != null ? gm.TextManager.Texts : null;
            int i = (int)which;
            if (list == null || i < 0 || i >= list.Count || list[i] == null) return;
            var label = list[i];
            if (label.textWrappingMode != TextWrappingModes.NoWrap) label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = IdleIntervalModel.Label(minutes);
        }
    }
}
