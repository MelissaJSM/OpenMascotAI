// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingLevels.cs
// 설정 화면 단계의 단일 출처(스펙 2026-10-16 character-app-ui §4-2) — 줄 하나 = (Id, 단계, 페이지, 대상, 설정 경로, 알림 이름).
// 단계: Basic(고급을 꺼도 보임)·Advanced('고급 설정 보기'를 켜야 보임)·Hidden(어느 보기에서도 숨김 — 값·코드·씬은 그대로)·Internal(설정 창에 줄이 없는 칸).
// 대상: 씬에 구운 줄은 "카드/행"(카드 통째는 "카드", 행 안의 버튼 하나만 다르면 "카드/행/버튼"), 코드로 만드는 줄은 대상 없이 Id만 —
// 그 줄을 만드는 코드가 Id를 GUI/SettingsUi/SettingsViewFilter.TagCodeRow에 넘긴다(Ids). 페이지 통째로 나누는 탭은 PageLevelOf.
// AppSettings의 공개 칸(Obsolete 제외)은 모두 어느 줄의 설정 경로에 있어야 한다 — EditMode SettingLevelsTests가 리플렉션으로 대조한다(새 설정에 분류를
// 빼먹으면 실패). 순서·구조는 SettingsLayoutSpec, 단계는 이 표다 — 단계만 바꿀 때는 베이커를 돌리지 않는다(런타임 SettingsViewFilter가 읽는다).
// 대상 이름은 2026-10 탭 재구성(C2 — 11탭) 뒤의 씬 기준이다 — 카드를 옮기면(Settings/SettingsLayoutSpec.CardMoves) 이 표도 함께 고친다. 알림 이름
// (Notice*)은 숨긴 값 알림(같은 스펙 §4-6, Settings/HiddenValues)이 쓰는 쉬운 말이라 번역 키다(// loc-key).
// EN: Single source of truth for the display level of every settings row (Id, level, page, scene target, settings paths, notice
//     name). Scene rows are addressed as "Card/Row" (whole card "Card", one child "Card/Row/Child"); code-built rows pass an Id.
//     Every public AppSettings field must appear in some row's paths (reflection test). Read at runtime by SettingsViewFilter.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>설정 줄의 화면 단계(스펙 2026-10-16 character-app-ui §4-2).</summary>
    public enum SettingLevel
    {
        /// <summary>고급을 꺼도 보인다.</summary>
        Basic = 0,
        /// <summary>'고급 설정 보기'를 켜야 보인다.</summary>
        Advanced = 1,
        /// <summary>어느 보기에서도 숨긴다 — 값·코드·씬은 그대로(효과 없는 칸·틀린 값을 넣는 버튼).</summary>
        Hidden = 2,
        /// <summary>설정 창에 줄이 없는 칸 — 상태 기록과 창 밖 토글.</summary>
        Internal = 3,
    }

    /// <summary>단계 표 한 줄. 씬 줄(Target 있음)·코드 줄(Page만)·내부 칸(Page·Target 없음) 셋 중 하나다.</summary>
    public sealed class SettingLevelEntry
    {
        /// <summary>줄 Id — 씬 줄은 "페이지/대상", 코드 줄은 그 코드가 넘기는 Id(SettingLevels.Ids), 내부 칸은 "internal.…".</summary>
        public readonly string Id;
        /// <summary>단계.</summary>
        public readonly SettingLevel Level;
        /// <summary>ContentArea 아래 페이지 오브젝트 이름(Menu·Graphic·Jarvis…). 내부 칸은 "".</summary>
        public readonly string Page;
        /// <summary>씬 대상 "카드"·"카드/행"·"카드/행/자식". 코드 줄·내부 칸은 "".</summary>
        public readonly string Target;
        /// <summary>이 줄이 고치는 AppSettings 경로("section.field", 목록 원소는 "characters.states[].field", 통째로는 "windows").</summary>
        public readonly IReadOnlyList<string> Paths;
        /// <summary>숨긴 값 알림의 쉬운 이름(번역 전 원문) — 설정 경로가 있는 Advanced 줄에만. 없으면 null.</summary>
        public readonly string NoticeName;

        /// <summary>필드를 그대로 채운다(표는 SettingLevels의 도우미로 만든다).</summary>
        public SettingLevelEntry(string id, SettingLevel level, string page, string target, string[] paths, string noticeName)
        {
            Id = id;
            Level = level;
            Page = page ?? "";
            Target = target ?? "";
            Paths = paths ?? Array.Empty<string>();
            NoticeName = noticeName;
        }

        /// <summary>씬에 구운 줄인가(대상 이름이 있다).</summary>
        public bool IsScene => Target.Length > 0;
        /// <summary>코드로 만드는 줄인가(페이지는 있고 대상이 없다).</summary>
        public bool IsCode => Target.Length == 0 && Page.Length > 0;
        /// <summary>대상 이름 조각(카드 / 행 / 자식). 대상이 없으면 빈 배열.</summary>
        public string[] TargetParts => Target.Length == 0 ? Array.Empty<string>() : Target.Split('/');
    }

    /// <summary>설정 화면 단계 표와 조회·판정(순수 — EditMode SettingLevelsTests).</summary>
    public static class SettingLevels
    {
        /// <summary>
        /// 런타임이 카드 안에 끼우는 줄(다음 단계의 "고급" 소제목·숨긴 값 알림·안내 줄)의 예약 이름 앞붙이(스펙 §4-3) — 기동 자가 점검
        /// (SettingsLayoutCheck)의 행 순서 비교와 표지 없는 줄 찾기가 건너뛴다.
        /// </summary>
        public const string RuntimeRowPrefix = "ViewRow_";

        // ── 숨긴 값 알림 이름(스펙 §4-6) — 화면에 나오는 쉬운 말, 같은 이름은 한 번만 센다 ──
        /// <summary>대기 모션 간격(무작위·가장 길게·가장 짧게·간격).</summary>
        public const string NoticeIdleInterval = "대기 모션 간격";   // loc-key
        /// <summary>최대 프레임.</summary>
        public const string NoticeMaxFrame = "최대 프레임";   // loc-key
        /// <summary>화면 품질 세부(직접 설정 값).</summary>
        public const string NoticeGraphicsDetail = "화면 품질 세부";   // loc-key
        /// <summary>자비스 — 한 번 더 묻기 세부.</summary>
        public const string NoticeConfirmDetail = "한 번 더 묻기 세부";   // loc-key
        /// <summary>자비스 — 도구 허용.</summary>
        public const string NoticeTools = "도구 허용";   // loc-key
        /// <summary>자비스 — 실행 기록 남기기.</summary>
        public const string NoticeRunLog = "실행 기록 남기기";   // loc-key
        /// <summary>자비스 — 한도.</summary>
        public const string NoticeLimits = "한도";   // loc-key
        /// <summary>자비스 — 파일 색인.</summary>
        public const string NoticeFileIndex = "파일 색인";   // loc-key
        /// <summary>자비스 — 캐릭터 말투(LoRA).</summary>
        public const string NoticeStyle = "캐릭터 말투(LoRA)";   // loc-key
        /// <summary>서버 연결 — 포트 번호. 포트 칸이 기본 보기로 올라가(점검 2026-11-17 K-12) 숨긴 값 알림에는 더 쓰이지 않는다 — 칸 이름과 같은 말이라 남긴다(SettingsLayoutSpec.PortLabel).</summary>
        public const string NoticePort = "포트 번호";   // loc-key
        /// <summary>리얼톡 세부.</summary>
        public const string NoticeRealTalk = "리얼톡 세부";   // loc-key
        /// <summary>알림 거르기.</summary>
        public const string NoticeNotificationFilter = "알림 거르기";   // loc-key
        /// <summary>감정 상태 함께 보내기.</summary>
        public const string NoticeEmotion = "감정 상태 함께 보내기";   // loc-key

        /// <summary>코드로 만드는 줄의 Id — 그 줄을 만드는 코드가 SettingsViewFilter.TagCodeRow에 넘긴다(표에 같은 Id의 코드 줄이 있어야 한다).</summary>
        public static class Ids
        {
            /// <summary>자비스 — 모드(켜기·안내·다른 기기 경고).</summary>
            public const string JarvisMode = "jarvis.mode";
            /// <summary>자비스 — 이런 말을 할 수 있어요.</summary>
            public const string JarvisExamples = "jarvis.examples";
            /// <summary>자비스 — 한 번 더 묻기(머리·켜기).</summary>
            public const string JarvisConfirm = "jarvis.confirm";
            /// <summary>자비스 — 한 번 더 묻기 세부(그룹별·따로 켜고 끄기·확인 방식).</summary>
            public const string JarvisConfirmDetail = "jarvis.confirmDetail";
            /// <summary>자비스 — 도구 허용.</summary>
            public const string JarvisTools = "jarvis.tools";
            /// <summary>자비스 — 예약·메모 목록.</summary>
            public const string JarvisLists = "jarvis.lists";
            /// <summary>자비스 — 기록(실행 기록·기억한 허용).</summary>
            public const string JarvisHistory = "jarvis.history";
            /// <summary>자비스 — 사용자 별칭.</summary>
            public const string JarvisAlias = "jarvis.alias";
            /// <summary>자비스 — 한도.</summary>
            public const string JarvisLimits = "jarvis.limits";
            /// <summary>자비스 — 파일 색인.</summary>
            public const string JarvisFileIndex = "jarvis.fileIndex";
            /// <summary>자비스 — 캐릭터 말투(지금 머리 '고급').</summary>
            public const string JarvisStyle = "jarvis.style";
            /// <summary>음성 — 내 목소리만 듣기 카드의 최근 판정 줄(숫자).</summary>
            public const string VoiceVerdict = "voice.speakerVerdict";
            /// <summary>소리·마이크 — 말 시작·끝 감지 파일 카드의 '있음' 줄(캐릭터 앱 C4b — GUI/SettingsUi/VadCardView가 만든다, 파일이 있을 때만).</summary>
            public const string VoiceVadPresent = "voice.vadPresent";
        }

        // 페이지 통째 단계 — 줄 단위로 나누지 않는 탭(개발자 도구 = 고급 전용, 도움말·정보 = 설정 줄 없음). 고급 전용 탭은 '고급 설정 보기'가 꺼져 있으면
        // 탭 버튼과 그 앞 구분선을 런타임이 숨긴다(GUI/SettingsUi/SettingsViewFilter).
        static readonly Dictionary<string, SettingLevel> PageLevels = new Dictionary<string, SettingLevel>
        {
            ["Debug"] = SettingLevel.Advanced,
            ["Guide"] = SettingLevel.Basic,
            ["About"] = SettingLevel.Basic,
        };

        static readonly SettingLevelEntry[] Table =
        {
            // ── 캐릭터(Menu) ──
            Row("Menu", "CharacterCard/CharacterSelect", SettingLevel.Basic, "characters.currentId"),
            Row("Menu", "CharacterCard/CharacterButtons", SettingLevel.Basic),                  // [캐릭터 가져오기]·[삭제]·[표정·모션 설정](결정 3 — 기본, C4a에서 이 줄로 옮김)
            Row("Menu", "CharacterCard/CharacterButtons2", SettingLevel.Advanced),              // 남은 [캐릭터 폴더 열기] 줄 — 통째로 고급(스펙 §2-5)
            Row("Menu", "CharacterCard/TextureQuality", SettingLevel.Advanced),                // 캐릭터 파일 값(AppSettings 아님)
            Row("Menu", "CharacterCard/CharacterConfirm", SettingLevel.Basic),
            Row("Menu", "CharacterCard/CharacterStatus", SettingLevel.Basic),
            // 3D 캐릭터 보기 카드(C4a — 캐릭터 카드에서 떼어 냄) — 3D일 때만(상황 — CharacterCardController가 카드째 SetContext), [확인]·[취소]를 따른다
            Row("Menu", SettingsLayoutSpec.CharacterViewCardId + "/LightIntensity", SettingLevel.Basic, "characters.states[].lightIntensity"),
            Row("Menu", SettingsLayoutSpec.CharacterViewCardId + "/CameraPitch", SettingLevel.Basic, "characters.states[].cameraPitch"),
            Row("Menu", SettingsLayoutSpec.CharacterViewCardId + "/CameraYaw", SettingLevel.Basic, "characters.states[].cameraYaw"),
            Row("Menu", "SizeCard/L2dSize", SettingLevel.Basic, "characters.states[].scaleFactor"),
            Row("Menu", "BubbleInputCard/BubbleText", SettingLevel.Basic, "chat.bubbleText"),
            Row("Menu", "BubbleInputCard/IconFade", SettingLevel.Basic, "chat.iconFade"),
            Row("Menu", "BubbleInputCard/FontSize", SettingLevel.Basic, "chat.talkingFontSize"),
            Row("Menu", "ReactionCard/IsMouseChaser", SettingLevel.Basic, "character.lookTarget"),
            Row("Menu", "ReactionCard/IsIdleMotion", SettingLevel.Basic, "character.idleMotion"),
            AdvRow("Menu", "ReactionCard/IdleMotionRandom", NoticeIdleInterval, "character.idleMotionRandom"),
            AdvRow("Menu", "ReactionCard/IdleMotionRandomMax", NoticeIdleInterval, "character.idleRandomMax"),
            AdvRow("Menu", "ReactionCard/IdleMotionRandomMin", NoticeIdleInterval, "character.idleRandomMin"),
            AdvRow("Menu", "ReactionCard/IdleMotionFixed", NoticeIdleInterval, "character.idleFixed"),
            Row("Menu", "ReactionCard/IsTouchMotion", SettingLevel.Basic, "character.touchMotion"),
            Row("Menu", "ReactionCard/IsThinkBalloon", SettingLevel.Basic, "character.thinkBalloon"),
            Row("Menu", "EmotionImageCard", SettingLevel.Advanced),                            // 감정 이미지(결정 3 — 캐릭터 파일 값)

            // ── 그래픽(Graphic) ──
            Row("Graphic", "TargetMonitorCard/TargetMonitor", SettingLevel.Basic, "desktop.targetMonitor"),
            Row("Graphic", "PresetCard/Preset", SettingLevel.Basic, "graphics.presetId"),
            AdvRow("Graphic", "FrameRateCard/Vsync", NoticeGraphicsDetail, "graphics.custom.vsync"),
            AdvRow("Graphic", "FrameRateCard/FrameLimit", NoticeMaxFrame, "graphics.frameLimit"),
            AdvRow("Graphic", "AntiAliasingCard/Anti", NoticeGraphicsDetail, "graphics.custom.antiMode"),
            AdvRow("Graphic", "AntiAliasingCard/MSAA", NoticeGraphicsDetail, "graphics.custom.msaaQuality"),
            AdvRow("Graphic", "AntiAliasingCard/FXAA", NoticeGraphicsDetail, "graphics.custom.fxaaFastMode", "graphics.custom.fxaaKeepAlpha"),
            AdvRow("Graphic", "AntiAliasingCard/SMAA", NoticeGraphicsDetail, "graphics.custom.smaaQuality"),
            AdvRow("Graphic", "AntiAliasingCard/TAA", NoticeGraphicsDetail, "graphics.custom.taaJitterSpread", "graphics.custom.taaStationaryBlending",
                "graphics.custom.taaMotionBlending", "graphics.custom.taaSharpness"),
            AdvRow("Graphic", "GraphicsEtcCard/AnisotropicFiltering", NoticeGraphicsDetail, "graphics.custom.anisotropic"),
            AdvRow("Graphic", "GraphicsEtcCard/MipMap", NoticeGraphicsDetail, "graphics.custom.mipmapLimit"),
            Row("Graphic", "GraphicsEtcCard/DynamicResolution", SettingLevel.Hidden, "graphics.custom.dynamicResolution"),   // 효과 없는 칸(결정 3)
            AdvRow("Graphic", "GraphicsEtcCard/RenderingPath", NoticeGraphicsDetail, "graphics.custom.renderingPath"),

            // ── 자비스(Jarvis) — 코드가 구역마다 Id를 넘긴다(JarvisTabController.BeginSection) ──
            CodeRow(Ids.JarvisMode, "Jarvis", SettingLevel.Basic, "jarvis.enabled"),
            CodeRow(Ids.JarvisExamples, "Jarvis", SettingLevel.Basic),
            CodeRow(Ids.JarvisConfirm, "Jarvis", SettingLevel.Basic, "jarvis.confirmMaster"),
            AdvCodeRow(Ids.JarvisConfirmDetail, "Jarvis", NoticeConfirmDetail, "jarvis.confirmPower", "jarvis.confirmRecycle", "jarvis.confirmForceKill",
                "jarvis.confirmFileOverwrite", "jarvis.confirmInput", "jarvis.confirmMascotMode", "jarvis.confirmPowershell", "jarvis.confirmAppExit",
                "jarvis.confirmWaitSec", "jarvis.textConfirm", "jarvis.confirmRemember"),
            AdvCodeRow(Ids.JarvisTools, "Jarvis", NoticeTools, "jarvis.allowApp", "jarvis.allowWindow", "jarvis.allowSystem", "jarvis.allowDisplay",
                "jarvis.allowFile", "jarvis.allowWeb", "jarvis.allowShell", "jarvis.allowMedia", "jarvis.allowInput", "jarvis.allowTimer",
                "jarvis.allowClipboard", "jarvis.allowNotes", "jarvis.allowScreen", "jarvis.allowSelf", "jarvis.allowNetwork", "jarvis.allowMemory"),
            CodeRow(Ids.JarvisLists, "Jarvis", SettingLevel.Basic),
            AdvCodeRow(Ids.JarvisHistory, "Jarvis", NoticeRunLog, "jarvis.showInLog"),
            CodeRow(Ids.JarvisAlias, "Jarvis", SettingLevel.Advanced),
            AdvCodeRow(Ids.JarvisLimits, "Jarvis", NoticeLimits, "jarvis.maxCalls", "jarvis.toolTimeoutSec"),
            AdvCodeRow(Ids.JarvisFileIndex, "Jarvis", NoticeFileIndex, "jarvis.fileIndexOn", "jarvis.fileIndexAllDrives", "jarvis.fileIndexWatch"),
            AdvCodeRow(Ids.JarvisStyle, "Jarvis", NoticeStyle, "jarvis.useLora"),

            // ── 소리·마이크(Voice — 음성 + 사운드, 스펙 §2-2): 스피커 → 마이크 → 이름 부르면 대답 → 내 목소리만 듣기 → 말 시작·끝 감지 파일 ──
            Row("Voice", "OutputCard", SettingLevel.Basic, "sound.outputDeviceId", "sound.volume"),   // 줄은 코드가 만든다(SoundTabController)
            Row("Voice", "MicCard/Mic", SettingLevel.Basic, "voice.micDevice"),
            Row("Voice", "MicCard/MicHint", SettingLevel.Basic),                                // 런타임 안내 줄(UiRuntimeBootstrap.AddMicHint — 서버의 음성 인식·트레이 '마이크', C4b)
            Row("Voice", "CallCard/CallNow", SettingLevel.Basic, "voice.callNow"),
            Row("Voice", "CallCard/CallNameHint", SettingLevel.Basic),                          // 런타임 안내 줄(CallNameHintLine)
            Row("Voice", "SpeakerCard", SettingLevel.Basic, "voice.speakerThreshold"),          // 줄은 코드가 만든다(VoiceTabController)
            CodeRow(Ids.VoiceVerdict, "Voice", SettingLevel.Advanced),                          // 마지막 판정(숫자)
            Row("Voice", "VadCard/VadDownLoad", SettingLevel.Basic),                            // 말 시작·끝 감지 파일 받기 줄(없을 때만 — 상황, VadCardView)
            CodeRow(Ids.VoiceVadPresent, "Voice", SettingLevel.Advanced),                       // 그 카드의 '있음' 줄(있을 때만 — 상황, VadCardView)

            // ── 서버(Monitoring) ──
            Row("Monitoring", "ConnectionCard/IP", SettingLevel.Basic, "server.ip"),
            Row("Monitoring", "ConnectionCard/IP/MyIPViewButton", SettingLevel.Hidden),          // 공인 IP를 넣어 같은 네트워크에선 틀린 주소(결정 3)
            // 포트는 기본 보기(점검 2026-11-17 K-12 — 옛 고급): 시작 화면과 끊김 안내가 "포트 번호를 확인"하라고 하는데 넘겨받은 이 탭에 그 칸이 보이지 않았다
            Row("Monitoring", "ConnectionCard/ServerPort", SettingLevel.Basic, "server.port"),
            Row("Monitoring", "ConnectionCard/AccessToken", SettingLevel.Basic, "server.accessToken"),
            Row("Monitoring", "ConnectionCard/AccessTokenHint", SettingLevel.Basic),
            Row("Monitoring", "ConnectionCard/ServerApply", SettingLevel.Hidden),               // [서버 설정 적용] — 숨김(스펙 §9-1 ⑤, 캐릭터 앱 C5): 서버 연결 탭도 [확인]으로 저장·다시 연결. 줄은 SettingsLayoutBaker의 카드 서명 행이라 지우지 않는다
            Row("Monitoring", "StatusCard/Status", SettingLevel.Basic),
            Row("Monitoring", "GpuCard", SettingLevel.Advanced),
            Row("Monitoring", "RebootCard", SettingLevel.Advanced),
            Row("Monitoring", "RebootConfirmCard", SettingLevel.Advanced),                     // 런타임 확인 카드(WireServerRebootButton)

            // ── 기타(Etc) ──
            Row("Etc", "LanguageCard/UiLanguage", SettingLevel.Basic, "misc.uiLanguage"),
            Row("Etc", "WindowScaleCard/WindowScale", SettingLevel.Basic, "misc.windowScalePercent"),
            Row("Etc", "StartupCard/IsLaunchOnStartup", SettingLevel.Basic, "misc.launchOnStartup"),
            Row("Etc", "StartupCard/IsRestoreLastState", SettingLevel.Basic, "misc.restoreLastState"),
            Row("Etc", "StartupCard/IsDailyGreeting", SettingLevel.Basic, "misc.dailyGreeting"),
            AdvRow("Etc", "RealTalkCard/RealtimePixel", NoticeRealTalk, "desktop.realTalkPixel"),
            AdvRow("Etc", "RealTalkCard/minSendInterval", NoticeRealTalk, "desktop.minSendInterval"),
            AdvRow("Etc", "RealTalkCard/CaptureMonitor", NoticeRealTalk, "desktop.captureMonitor"),
            Row("Etc", "RealTalkCard/SpeakLevel", SettingLevel.Basic, "desktop.speakLevel"),
            AdvRow("Etc", "RealTalkCard/IsRealTalkLookup", NoticeRealTalk, "desktop.realTalkLookup"),
            AdvRow("Etc", "RealTalkCard/IsCaptureVisible", NoticeRealTalk, "desktop.captureVisible"),
            Row("Etc", "NotificationFilterCard/AlertNotification", SettingLevel.Basic, "misc.alertNotification"),
            AdvRow("Etc", "NotificationFilterCard/NotiAllowRow", NoticeNotificationFilter, "notificationFilter.allowApps"),
            AdvRow("Etc", "NotificationFilterCard/NotiBlockRow", NoticeNotificationFilter, "notificationFilter.blockApps"),
            AdvRow("Etc", "NotificationFilterCard/NotiIntervalRow", NoticeNotificationFilter, "notificationFilter.minIntervalSec"),
            AdvRow("Etc", "NotificationFilterCard/NotiCollectToggle", NoticeNotificationFilter, "notificationFilter.collectWhenBusy"),
            Row("Etc", "NotificationFilterCard/NotiHint", SettingLevel.Advanced),
            Row("Etc", "DoNotDisturbCard/DndScheduleToggle", SettingLevel.Basic, "doNotDisturb.scheduleOn"),
            Row("Etc", "DoNotDisturbCard/DndTimeRow", SettingLevel.Basic, "doNotDisturb.startMinute", "doNotDisturb.endMinute"),
            Row("Etc", "DoNotDisturbCard/DndAppsRow", SettingLevel.Basic, "doNotDisturb.apps"),
            Row("Etc", "DoNotDisturbCard/DndHint", SettingLevel.Basic),
            AdvRow("Etc", "EmotionAnalysisCard/Emotion", NoticeEmotion, "misc.emotion"),
            Row("Etc", "HotkeyCard", SettingLevel.Basic, "hotkeys.screenCapture", "hotkeys.regionCapture", "hotkeys.micToggle",   // 단축키(결정 3 — 기본),
                "hotkeys.stopSpeaking", "hotkeys.openInput"),                                                                     // 줄은 코드(HotkeyRowsController)
            Row("Etc", SettingsLayoutSpec.ResetCardId + "/ResetRow", SettingLevel.Basic),                // 맨 아래 빨간 '설정 초기화'(옛 초기화 탭)
            Row("Etc", SettingsLayoutSpec.ResetConfirmCardId, SettingLevel.Basic),

            // ── 잠금(Lock — 잠금 + 비밀번호, 스펙 §2-2)·업데이트 ──
            Row("Lock", "Card/LockOnRow", SettingLevel.Basic),
            Row("Lock", "Card/BootingLockSwitch", SettingLevel.Basic, "locking.bootingLocked"),
            Row("Lock", "ConfirmCard", SettingLevel.Basic),
            Row("Lock", SettingsLayoutSpec.PasswordCardId + "/NowPasswordPanel", SettingLevel.Basic),     // 옛 비밀번호 탭의 카드
            Row("Lock", SettingsLayoutSpec.PasswordCardId + "/NewPasswordPanel", SettingLevel.Basic),
            Row("Lock", SettingsLayoutSpec.PasswordCardId + "/RePasswordPanel", SettingLevel.Basic),
            Row("Lock", SettingsLayoutSpec.PasswordCardId + "/PasswordAnnounce", SettingLevel.Basic),
            Row("Lock", SettingsLayoutSpec.PasswordCardId + "/PasswordApplyRow", SettingLevel.Basic),
            Row("Update", "Card/CurrentVersionRow", SettingLevel.Basic),
            Row("Update", "Card/LatestVersionRow", SettingLevel.Basic),
            Row("Update", "Card/CheckRow", SettingLevel.Basic),
            Row("Update", "Card/ReleaseNotesRow", SettingLevel.Basic),
            Row("Update", "Card/IsUpdateCheckOnStartup", SettingLevel.Basic, "update.checkOnStartup"),
            Row("Update", "Card/UpdateNowRow", SettingLevel.Basic),

            // ── 설정 창에 줄이 없는 칸(스펙 §4-2) — 상태 기록·창 밖 토글·서버가 주는 값 ──
            NoRow("internal.version", "version"),
            NoRow("internal.graphics", "graphics.custom.qualityLevel", "graphics.frameLimitMigrated"),
            NoRow("internal.voice", "voice.callName"),
            NoRow("internal.sound", "sound.outputDeviceName", "sound.routeAdopted"),
            NoRow("internal.locking", "locking.lockingOn", "locking.pwHash", "locking.pwSalt"),
            NoRow("internal.windows", "windows"),
            NoRow("internal.misc", "misc.statusDockLeft", "misc.logConversationOnly", "misc.lastMicOn", "misc.lastRealTalkOn",
                "misc.firstRunHintShown", "misc.quietMode", "misc.lastGreetingDate", "misc.showAdvanced"),
            NoRow("internal.characters", "characters.states[].id", "characters.states[].hasPosition", "characters.states[].posX",
                "characters.states[].posY", "characters.states[].posZ"),
            NoRow("internal.update", "update.skippedVersion", "update.feedUrlOverride", "update.pendingTag"),
            NoRow("internal.doNotDisturb", "doNotDisturb.snoozeUntilUtcTicks", "doNotDisturb.snoozeMinutes"),
        };

        static Dictionary<string, SettingLevelEntry> s_byId;      // Id → 줄(처음 찾을 때 만든다)
        static Dictionary<string, SettingLevelEntry> s_byPath;    // 설정 경로 → 줄
        static List<string> s_rowPages;                          // 줄 단위로 나누는 페이지(표 순서)

        /// <summary>표 전체(표 순서).</summary>
        public static IReadOnlyList<SettingLevelEntry> All => Table;

        /// <summary>Id의 줄. 없으면 null.</summary>
        public static SettingLevelEntry Find(string id)
        {
            if (s_byId == null)
            {
                var map = new Dictionary<string, SettingLevelEntry>(StringComparer.Ordinal);
                foreach (var e in Table) map[e.Id] = e;
                s_byId = map;
            }
            return id != null && s_byId.TryGetValue(id, out var found) ? found : null;
        }

        /// <summary>설정 경로가 든 줄의 단계. 표에 없는 경로면 null.</summary>
        public static SettingLevel? LevelOfPath(string path)
        {
            if (s_byPath == null)
            {
                var map = new Dictionary<string, SettingLevelEntry>(StringComparer.Ordinal);
                foreach (var e in Table)
                    foreach (var p in e.Paths) map[p] = e;
                s_byPath = map;
            }
            return path != null && s_byPath.TryGetValue(path, out var found) ? found.Level : (SettingLevel?)null;
        }

        /// <summary>줄 단위로 나누는 페이지(씬 줄이나 코드 줄이 있는 페이지, 표 순서).</summary>
        public static IReadOnlyList<string> RowPages
        {
            get
            {
                if (s_rowPages == null)
                {
                    var list = new List<string>();
                    foreach (var e in Table)
                        if (e.Page.Length > 0 && !list.Contains(e.Page)) list.Add(e.Page);
                    s_rowPages = list;
                }
                return s_rowPages;
            }
        }

        /// <summary>그 페이지의 씬 줄(표 순서).</summary>
        public static IEnumerable<SettingLevelEntry> SceneEntries(string page)
        {
            foreach (var e in Table)
                if (e.IsScene && e.Page == page) yield return e;
        }

        /// <summary>페이지 통째 단계가 있으면 true(개발자 도구·도움말·정보) — 그 페이지는 줄 단위로 나누지 않는다.</summary>
        public static bool TryGetPageLevel(string page, out SettingLevel level)
            => PageLevels.TryGetValue(page ?? "", out level);

        /// <summary>페이지 통째 단계를 둔 페이지 이름(ContentArea 아래 — Debug·Guide·About). 기동 자가 점검이 씬에 그 페이지가 있는지 본다(C1 검토 후속 M7).</summary>
        public static IEnumerable<string> PageLevelPages => PageLevels.Keys;

        /// <summary>그 단계의 줄이 지금 보기에서 보이는가 — Basic은 늘, Advanced는 고급을 켰을 때만, Hidden·Internal은 늘 숨김.</summary>
        public static bool IsShown(SettingLevel level, bool advanced)
            => level == SettingLevel.Basic || (level == SettingLevel.Advanced && advanced);

        /// <summary>
        /// 카드의 단계(스펙 §4-3 — 카드 단계는 안의 줄들에서 나온다, C1 검토 후속 I2: GUI/SettingsUi/SettingsViewFilter에서 옮긴 판정). 카드 통째 줄("카드")이 있으면
        /// 그 단계, 아니면 그 카드에서 씬에 실제로 있는 행 줄("카드/행" — hasRow(행 이름)가 참인 것만) 가운데 가장 잘 보이는 단계(Basic &lt; Advanced &lt; Hidden).
        /// 그런 줄이 하나도 없으면 false(표에 행이 없는 카드 — 자비스처럼 코드 줄만 있는 카드는 카드 표지를 달지 않는다).
        /// </summary>
        public static bool CardLevel(string page, string card, Func<string, bool> hasRow, out SettingLevel level)
        {
            var whole = Find(page + "/" + card);
            if (whole != null && whole.IsScene && whole.TargetParts.Length == 1) { level = whole.Level; return true; }
            level = SettingLevel.Hidden;
            bool any = false;
            foreach (var e in SceneEntries(page))
            {
                var parts = e.TargetParts;
                if (parts.Length != 2 || parts[0] != card || hasRow == null || !hasRow(parts[1])) continue;
                if (!any || e.Level < level) level = e.Level;
                any = true;
            }
            return any;
        }

        /// <summary>
        /// 카드 표지와 따로 이 줄에도 표지를 달아야 하는가(C1 검토 후속 I2 — SettingsViewFilter에서 옮긴 판정). 행("카드/행")은 카드보다 덜 보일 때만(카드와 같으면
        /// 그 행의 켜고 끄기는 원래 코드 몫 — 안티앨리어싱 모드별 세부·최대 프레임 줄), 자식("카드/행/자식")은 단계가 Basic이 아닐 때만. 카드 통째 줄·코드 줄·내부 칸은 false.
        /// </summary>
        public static bool NeedsOwnTag(SettingLevelEntry entry, SettingLevel cardLevel)
        {
            if (entry == null || !entry.IsScene) return false;
            var parts = entry.TargetParts;
            if (parts.Length < 2) return false;
            return parts.Length == 2 ? entry.Level > cardLevel : entry.Level != SettingLevel.Basic;
        }

        /// <summary>
        /// 기본 카드 안 고급 줄의 시작 자리(스펙 2026-10-16 character-app-ui §4-3 — 런타임이 그 앞에 "고급" 소제목 줄을 끼운다). rowLevels = 카드 행의 단계
        /// (형제 순서). 고급 줄이 있고, 첫 고급 줄부터 끝까지가 모두 고급·숨김이며, 그 앞에 기본 줄이 하나 이상 있을 때 첫 고급 줄의 자리.
        /// 아니면 -1 — 고급 줄이 없거나, 카드가 통째로 고급이거나(카드가 숨으니 소제목이 필요 없다), 고급 줄이 맨 아래에 모여 있지 않다.
        /// </summary>
        public static int AdvancedTailStart(IReadOnlyList<SettingLevel> rowLevels)
        {
            if (rowLevels == null) return -1;
            int first = -1;
            for (int i = 0; i < rowLevels.Count && first < 0; i++)
                if (rowLevels[i] == SettingLevel.Advanced) first = i;
            if (first <= 0) return -1;
            bool basicBefore = false;
            for (int i = 0; i < first; i++)
                if (rowLevels[i] == SettingLevel.Basic) basicBefore = true;
            if (!basicBefore) return -1;
            for (int i = first; i < rowLevels.Count; i++)
                if (rowLevels[i] == SettingLevel.Basic) return -1;
            return first;
        }

        /// <summary>
        /// SettingsLayoutSpec이 행 순서를 정한 카드의 행 단계(그 순서대로) — 표에 그 행 줄이 있으면 그 단계, 없으면 카드 통째 줄의 단계, 그것도 없으면
        /// 기본. 행 순서가 없는 카드(Rows null)면 빈 목록. 런타임 "고급" 소제목(SettingsViewFilter)과 EditMode 순서 검사가 함께 쓴다.
        /// </summary>
        public static List<SettingLevel> SpecRowLevels(string page, SettingsLayoutSpec.Card card)
        {
            var levels = new List<SettingLevel>();
            if (card == null || card.Rows == null) return levels;
            var whole = Find(page + "/" + card.Id);
            var cardLevel = whole != null && whole.IsScene && whole.TargetParts.Length == 1 ? whole.Level : SettingLevel.Basic;
            foreach (var row in card.Rows)
                levels.Add(Find(page + "/" + card.Id + "/" + row)?.Level ?? cardLevel);
            return levels;
        }

        // ── 표 도우미 ──
        /// <summary>씬 줄(알림 이름 없음) — Id는 "페이지/대상".</summary>
        static SettingLevelEntry Row(string page, string target, SettingLevel level, params string[] paths)
            => new SettingLevelEntry(page + "/" + target, level, page, target, paths, null);

        /// <summary>설정 경로가 있는 고급 씬 줄 — 숨긴 값 알림 이름을 함께 단다.</summary>
        static SettingLevelEntry AdvRow(string page, string target, string notice, params string[] paths)
            => new SettingLevelEntry(page + "/" + target, SettingLevel.Advanced, page, target, paths, notice);

        /// <summary>코드 줄(알림 이름 없음).</summary>
        static SettingLevelEntry CodeRow(string id, string page, SettingLevel level, params string[] paths)
            => new SettingLevelEntry(id, level, page, "", paths, null);

        /// <summary>설정 경로가 있는 고급 코드 줄.</summary>
        static SettingLevelEntry AdvCodeRow(string id, string page, string notice, params string[] paths)
            => new SettingLevelEntry(id, SettingLevel.Advanced, page, "", paths, notice);

        /// <summary>설정 창에 줄이 없는 칸(Internal).</summary>
        static SettingLevelEntry NoRow(string id, params string[] paths)
            => new SettingLevelEntry(id, SettingLevel.Internal, "", "", paths, null);
    }
}
