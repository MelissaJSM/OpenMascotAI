// ──────────────────────────────────────────────────────────────────────────────
// Settings/AppSettings.cs
// settings.json의 유일한 원본 스키마 — 섹션 클래스(character·chat·graphics·server·voice·sound·desktop·locking·windows·misc·characters·update·jarvis·
// hotkeys·doNotDisturb·notificationFilter)와
// 스키마 승격(UpgradeSchema)·손상값 정화(Normalize). JsonUtility 직렬화라 public 필드만 쓴다.
// SettingsStore가 읽고 쓰며 SettingsService가 Current/Draft로 들고 있다. 기본값은 구 SaveController.GetPlayerPref와 1:1.
// EN: Schema of settings.json — one class per section plus schema upgrade and post-load normalisation.
//     Serialised by JsonUtility (public fields only); persisted through SettingsStore, held by SettingsService.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenMascotAI.Settings
{
    // 설정의 유일한 원본. JsonUtility 직렬화 대상 — public 필드만, 딕셔너리 금지.
    // 기본값은 구 SaveController.GetPlayerPref의 기본값과 1:1(동작 보존 기준).

    /// <summary>캐릭터 동작 설정 — 터치/대기 모션·시선 추적·감정 말풍선. 설정창 캐릭터 탭이 Draft를 편집한다.</summary>
    [Serializable]
    public class CharacterSettings
    {
        public bool touchMotion = true;        // 구 IsTouchMotion
        public bool idleMotion = true;         // 구 IsIdleMotion
        public bool idleMotionRandom = true;   // 구 IsIdleMotionRandom
        public float idleRandomMax = 0f;       // 구 IdleMotionRandomMax (0~1)
        public float idleRandomMin = 0f;       // 구 IdleMotionRandomMin (0~1)
        public float idleFixed = 0f;           // 구 IdleMotionFixed (0~1)
        public bool lookTarget = true;         // 구 IsMouseChaser
        public bool thinkBalloon = true;       // 구 IsThinkBalloon
        // ── v1 이관용(읽기 전용) ── v2부터 캐릭터별 상태(AppSettings.characters.states)가 원본.
        // 필드는 JsonUtility가 구 파일을 읽어 UpgradeSchema로 옮기기 위해서만 남긴다. 런타임 코드는 쓰지 않는다.
        [Obsolete(V1Only)] public float scaleFactor = 0f;         // 구 Live2DScaleFactor. 0 = 미설정 센티널
        [Obsolete(V1Only)] public bool hasPosition = false;       // 구 Live2D_X/Y/Z 키 존재 여부
        [Obsolete(V1Only)] public float posX, posY, posZ;

        const string V1Only = "v1 이관 전용 — characters.states를 사용";   // loc-ignore — [Obsolete] 메시지(개발자용)
    }

    /// <summary>캐릭터별 상태(id마다 1행) — 배율·위치(설정창 밖에서 조작, Current 직접 기록)와 3D 뷰(회전·조명).
    /// AppSettings.CharacterState(id)로 얻는다.</summary>
    [Serializable]
    public class CharacterState
    {
        /// <summary>캐릭터 id(CharacterManifest의 id — 기본 캐릭터는 CharactersSettings.DefaultId "hiyori").</summary>
        public string id = "";
        public float scaleFactor = 0f;      // 0 = 미설정 센티널(구 규약 유지), 무단위 배수
        /// <summary>posX/Y/Z가 유효한가 — false면 중앙 배치.</summary>
        public bool hasPosition = false;
        public float posX, posY, posZ;      // v3부터 미터(카메라 z=-2 세계). v2 이하는 구 세계(z=-2000) 단위 → UpgradeSchema가 ÷1000
        // ── 3D(VRM) 캐릭터 전용 뷰 설정(스펙 2026-08-17 §3.2). 2D 캐릭터는 읽지 않는다 ──
        // 회전 한계는 여기가 단일 출처다 — 슬라이더 환산(CharacterUiModel)·드라이버 클램프(VrmDriver)·
        // 아래 로드 정화가 모두 이 값을 본다. 예전엔 세 곳에 리터럴이 흩어져 있어,
        // 한 곳만 넓히면 드라이버가 조용히 다시 잘라 슬라이더만 움직이는 상태가 됐다.
        public const float CameraPitchLimit = 90f;   // 상하 회전 ±도
        public const float CameraYawLimit = 180f;    // 좌우 회전 ±도 (전체 회전 — 뒷모습까지)

        public float lightIntensity = 1f;   // Directional Light 강도 0.2~2.0
        public float cameraPitch = 0f;      // 시야각(루트 X축 기울기, 도) ±CameraPitchLimit
        public float cameraYaw = 0f;      // 좌우 회전(도) ±CameraYawLimit — 3D 전용, 2D는 읽지 않음
    }

    /// <summary>캐릭터 선택·캐릭터별 상태 목록(v2에서 신설). 통째로 Draft 계약 밖 — CarryOverExternalFields가 참조 이월.</summary>
    [Serializable]
    public class CharactersSettings
    {
        /// <summary>기본 캐릭터 id — 새 설정의 currentId·빈 id 폴백에 쓴다. 배포판 기본 캐릭터 히요리(소문자 — 스펙 2026-12-02 release-1.0.0 §3-0).
        /// Characters/CharacterPaths.DefaultId와 같아야 한다.</summary>
        public const string DefaultId = "hiyori";
        /// <summary>옛 기본 캐릭터 id — v1 설정 승격·옛 PlayerPrefs 이관이 옮기는 위치·크기는 루시아 시절 값이라 새 기본값을 따르지 않고 이 행으로 간다.</summary>
        public const string LegacyDefaultId = "Lucia";
        /// <summary>현재 선택된 캐릭터 id.</summary>
        public string currentId = DefaultId;
        /// <summary>캐릭터별 상태 행(없는 캐릭터는 쓰기 시 생성).</summary>
        public List<CharacterState> states = new List<CharacterState>();
    }

    /// <summary>대화 UI 설정 — 말풍선 글자 크기·말풍선 텍스트 모드·입력창 표시 방식.</summary>
    [Serializable]
    public class ChatSettings
    {
        // ── v5 이관용(읽기 전용) ── "키보드 입력" 토글은 v6에서 입력창 표시의 "숨김"(iconFade=2)으로 합쳤다.
        // 필드는 JsonUtility가 구 파일을 읽어 UpgradeSchema로 옮기기 위해서만 남긴다. 런타임 코드는 쓰지 않는다.
        [Obsolete(V5Only)] public bool keyboardInput = true;      // 구 IsInputKeyboard
        public float talkingFontSize = 0.3f;   // 구 talkingFontSize (0~1)
        public int bubbleText = 2;             // 구 BubbleTextValue
        public int iconFade = ChatInputModeModel.Default;   // 구 IconFade — 0 항상, 1 근접, 2 숨김(v6, ChatInputModeModel)

        const string V5Only = "v5 이관 전용 — iconFade(ChatInputModeModel.Hidden)를 사용";   // loc-ignore — [Obsolete] 메시지(개발자용)
    }

    /// <summary>그래픽 설정 — 프리셋 선택(0~5 에셋, 6 커스텀)과 커스텀 값·프레임 제한. 적용은 GraphicsApplier.</summary>
    [Serializable]
    public class GraphicsSettings
    {
        public const int CustomPresetId = 6;   // 구 PresetListEnum.Custom
        public int presetId = 3;               // 0~5 프리셋 에셋, 6 = Custom
        public GraphicsConfig custom = new GraphicsConfig();
        public float frameLimit = GraphicsRules.DefaultFrameLimit01;   // 0~1 → 30~300fps (VSync 없음일 때만). 새 설치 60fps(G1) — 기존 파일 값은 그대로(예외: frameLimitMigrated)
        /// <summary>
        /// 저장 프레임 제한 일회 이관을 마쳤는가(G18 사용자 확인, K11) — 업데이트 전 VeryLow·Low·Medium + 옛 기본 111fps(0.3)를 프리셋 값(30·45·60fps)으로
        /// 한 번 옮기는 판정(FrameLimitMigrationRules)의 표식. 사용자 설정이 아니라 상태 기록이다 — 부팅 이음매가 세우고 자동 저장(SaveAuto)한다
        /// (SettingsService.MigrateLegacyFrameLimit, CarryOverExternalFields가 이월). 키가 없는 예전 파일은 false로 읽혀 첫 기동에 한 번 판정한다.
        /// </summary>
        public bool frameLimitMigrated = false;
        /// <summary>커스텀 프리셋을 쓰는 중인가.</summary>
        public bool IsCustom => presetId == CustomPresetId;
    }

    /// <summary>
    /// 서버 IP·포트·접속 토큰 문자열. 설정창 서버 연결 탭이 Draft를 편집하고 [확인]이 저장한 뒤 바뀌었으면 다시 연결한다(캐릭터 앱 C5 — 숨긴 '서버 설정 적용'
    /// 버튼의 즉시 승격 경로는 코드에 남아 있다; CarryOverExternalFields 대상 아님).
    /// </summary>
    [Serializable]
    public class ServerSettings
    {
        public string ip = "";                 // 구 SetserverIP
        public string port = "";               // 구 SetserverPort
        /// <summary>
        /// 접속 토큰(보안 S2 2단계) — 서버가 토큰을 켰을 때 다른 기기에서 붙으려면 필요하다(같은 컴퓨터는 토큰 없이 통과). 빈 값이면 보내지 않는다.
        /// 서버 탭 입력칸이 Draft를 편집하고 [확인]이 저장한다(캐릭터 앱 C5). 비밀값이라 로그·디버그 탭·진단에 쓰지 않는다
        /// (클라에는 따로 비밀값 저장소가 없어 settings.json에 둔다).
        /// </summary>
        public string accessToken = "";
    }

    /// <summary>음성 입력 설정 — 마이크 장치·호출어·화자 검증 엄격도.</summary>
    [Serializable]
    public class VoiceSettings
    {
        public string micDevice = MicDeviceModel.DefaultSetting;   // 구 MicDevice
        public bool callNow = false;           // 구 IsCallNow
        public string callName = "히요리"; // 구 CallName · loc-ignore — 캐릭터 이름(기본 캐릭터 히요리, 스펙 2026-12-02 §3-0)
        public float speakerThreshold = 0.45f;  // 화자 검증 엄격도(0.30~0.80) — 등록이 있을 때만 /asr에 실어 보낸다
    }

    /// <summary>사운드 탭(스펙 2026-09-14 sound-settings §4-1). 마이크는 voice.micDevice에 그대로 둔다.</summary>
    [Serializable]
    public class SoundSettings
    {
        public string outputDeviceId = "";    // "" = 시스템 기본 장치. IMMDevice id — SoundOutputApplier가 앱별 기본 장치로 지정
        public string outputDeviceName = "";  // 저장 시점의 친숙한 이름 — 장치가 빠졌을 때 "(연결 안 됨)" 라벨용
        public float volume = VolumeModel.Default;   // 슬라이더 값 0..1 (곡선 적용 전)
        // 기존 볼륨 믹서 앱별 지정을 한 번 가져왔는지 — true면 다시 가져오지 않는다(SoundOutputApplier.AdoptPersistedRouteOnce).
        // 설정 초기화 뒤에는 false로 되돌아가지만, 그때는 이미 LoadAll이 출력 장치 지정을 지운 뒤라 가져올 게 남아 있지 않다.
        public bool routeAdopted = false;
    }

    /// <summary>리얼톡(화면 관찰)·표시 모니터 설정.</summary>
    [Serializable]
    public class DesktopSettings
    {
        public float minSendInterval = 9f / 59f; // 구 MinSendInterval 기본 InverseLerp(1,60,10)
        public string realTalkPixel = "High";    // 구 RealTalkPixel — 스펙 2026-09-08 §7: Low·Medium은 판독 불가 수준
        public bool captureVisible = true;       // 구 IsCaptureVisible
        public string targetMonitor = "";        // 표시 모니터 라벨("" = 주 모니터) — MonitorSelectionModel
        public string captureMonitor = "";       // 리얼톡 캡처 디스플레이 라벨("" = 캐릭터가 있는 화면) — CaptureMonitorModel (스펙 2026-09-13)
        public int speakLevel = SpeakLevelModel.Default;   // 리얼톡 발화 적극성 0 조용히·1 보통·2 적극적·3 말 안 함 (스펙 2026-09-08 speak-level §4·quiet-observe §4)
        public bool realTalkLookup = true;   // 리얼톡에서 모르는 대상 웹 검색(스펙 2026-09-08 observe-lookup §4)
    }

    /// <summary>잠금 설정 — 잠금 사용·부팅 잠금·비밀번호 해시/솔트(LockPasswordHasher 포맷). LockController가 Current에 직접 기록.</summary>
    [Serializable]
    public class LockSettings
    {
        public bool lockingOn = false;         // 구 IsLockingOn
        public bool bootingLocked = false;     // 구 IsBootingLocked
        public string pwHash = "";             // 구 LockPasswordHash (Base64)
        public string pwSalt = "";             // 구 LockPasswordSalt (Base64)
    }

    /// <summary>창(설정·로그)별 저장 위치·크기 — DraggableWindow가 Current에 직접 기록.</summary>
    [Serializable]
    public class WindowRect
    {
        public string id = "";                 // 구 DraggableWindow PrefsKeyPrefix (예: Win_Setting)
        /// <summary>위치 저장 여부와 값.</summary>
        public bool hasPos; public float x, y;
        /// <summary>크기 저장 여부와 값.</summary>
        public bool hasSize; public float w, h;
    }

    /// <summary>기타 탭·트레이·로그창의 잡다한 설정.</summary>
    [Serializable]
    public class MiscSettings
    {
        public bool emotion = false;           // 구 IsEmotion
        public int alertNotification = 0;      // 구 IsAlertNotification
        public bool statusDockLeft = false;    // 구 StatusDockLeft
        /// <summary>로그창 '대화만 보기' — 시스템이 먼저 말을 건 턴(알림 감지·화면 관찰)을 숨긴다.
        /// 설정창이 아니라 로그창 툴바에서 켜므로 Current에 직접 기록한다(CarryOverExternalFields가 이월).</summary>
        public bool logConversationOnly = false;
        /// <summary>윈도우 시작 시 자동 실행(HKCU Run) — 레지스트리 반영은 StartupRegistrar.Sync
        /// (커밋 부수효과·부팅 갱신). 설정창 기타 탭 토글이 Draft를 편집한다.</summary>
        public bool launchOnStartup = false;
        /// <summary>UI 언어 "ko"·"en" — ""는 첫 실행(OS 언어로 정해 저장, LocBootstrap.Sync). 설정창 기타 탭 드롭다운이
        /// Draft를 편집하고, 확인 시 바뀌었으면 소프트 리부트한다(스펙 2026-09-15 ui-i18n §4-3·§4-4).</summary>
        public string uiLanguage = "";
        /// <summary>시작할 때 마이크·리얼톡을 마지막 상태로 켜기(D27/F6, 기본 꺼짐) — 켜면 부팅 뒤 첫 헬스 OK 때 lastMicOn·lastRealTalkOn대로 켠다.
        /// 설정창 기타 탭 토글이 Draft를 편집한다.</summary>
        public bool restoreLastState = false;
        /// <summary>사용자가 마지막으로 직접 켜거나 끈 마이크 상태 — 트레이·캐릭터 메뉴 토글이 Current에 직접 기록한다(CarryOverExternalFields가 이월).</summary>
        public bool lastMicOn = false;
        /// <summary>사용자가 마지막으로 직접 켜거나 끈 리얼톡 상태 — 트레이·캐릭터 메뉴·자비스 토글이 Current에 직접 기록한다(CarryOverExternalFields가 이월).</summary>
        public bool lastRealTalkOn = false;
        /// <summary>첫 실행 안내 말풍선("캐릭터를 우클릭하면 메뉴가 열려요…")을 이미 띄웠는가(C14) — 띄운 순간 자동 저장(SaveAuto)하는 상태 기록이다.
        /// 안내는 설정 파일을 막 만든 세션(SettingsService.CreatedThisSession)에서만 뜨므로 기존 설치는 값이 false여도 보지 않는다(CarryOverExternalFields가 이월).</summary>
        public bool firstRunHintShown = false;
        /// <summary>조용한 모드(보고서 F10) — 켜면 chat·관찰·알림·인사 요청에 tts:false를 실어 서버가 목소리를 만들지 않는다(글·표정은 그대로).
        /// 트레이·캐릭터 메뉴 토글이 Current에 직접 기록하고 바로 저장한다(CarryOverExternalFields가 이월).</summary>
        public bool quietMode = false;
        /// <summary>하루 첫 인사(보고서 F22) — 그날 처음 서버에 붙으면 캐릭터가 먼저 인사한다. 설정창 기타 탭 토글이 Draft를 편집한다. 기본 켬(결정 G11).</summary>
        public bool dailyGreeting = true;
        /// <summary>마지막으로 하루 첫 인사를 마친 날짜(yyyy-MM-dd, 클라 현지) — greeting_result가 spoken·already_greeted일 때만 자동 저장(SaveAuto)한다.
        /// 사용자 설정이 아니라 상태 기록이다(CarryOverExternalFields가 이월).</summary>
        public string lastGreetingDate = "";
        /// <summary>
        /// 창 배율(보고서 C15) — 설정·로그·매핑 창과 컨텍스트 메뉴의 크기(퍼센트 100·125·150, WindowScaleModel). 기본 100 — 키가 없는 예전 파일도 100%라
        /// 기존 사용자는 그대로다. 설정창 기타 탭 드롭다운이 Draft를 편집하고 확인(커밋) 때 GUI/Window/WindowScaleApplier가 열린 창에 바로 적용한다.
        /// </summary>
        public int windowScalePercent = WindowScaleModel.DefaultPercent;
        /// <summary>
        /// '고급 설정 보기'(스펙 2026-10-16 character-app-ui §4-1) — 켜면 설정 창·표정·모션 창의 고급 항목이 보인다. 처음엔 꺼짐(새 설치·기존 설치 같음 —
        /// 키가 없는 예전 파일도 false로 읽혀 스키마 버전을 올리지 않는다). 설정 창 메뉴 아래 스위치가 Current에 바로 쓰고 바로 저장하는 표시 설정이라
        /// CarryOverExternalFields가 이월한다(확인·취소가 덮어쓰지 않게). 설정 초기화 뒤에는 꺼진다. 스위치와 이 값으로 거르기는 다음 단계(C2) —
        /// 그 전에는 검사·촬영용 명령행 -uiview만 보기를 정한다(Settings/UiDebugArgs, 저장 안 함).
        /// </summary>
        public bool showAdvanced = false;
    }

    /// <summary>업데이트 확인 설정 — 인트로 버전 확인과 건너뛴/대기 태그.</summary>
    [Serializable]
    public class UpdateSettings
    {
        /// <summary>인트로에서 GitHub Release 최신 버전 확인(설정창 '업데이트' 탭 토글로 편집).</summary>
        public bool checkOnStartup = true;
        /// <summary>[나중에]를 누른 태그(예 "v1.2.6") — 같은 버전은 다시 묻지 않는다. 더 새 버전이 나오면 다시 묻는다.</summary>
        public string skippedVersion = "";
        /// <summary>개발용: latest API URL 대체(file:///… 로컬 JSON·프리릴리스 URL 등). 비면 정식 URL.</summary>
        public string feedUrlOverride = "";
        /// <summary>설정창 '업데이트' 탭의 [지금 업데이트]가 남기는 태그 — 재시작 뒤 인트로가 묻지 않고 바로 내려받는다. 인트로가 소비 즉시 비운다.</summary>
        public string pendingTag = "";
    }

    /// <summary>자비스 모드(대화 + Windows 작업 제어) 설정 — 스펙 2026-08-22 §7.2. 평면 bool 필드(JsonUtility·WS 페이로드 공용).
    /// enabled(마스터)는 설정 탭·트레이 모두 **Current에 직접 기록 + 즉시 저장**(CarryOverExternalFields 이월), 나머지는 Draft 편집.</summary>
    [Serializable]
    public class JarvisSettings
    {
        /// <summary>자비스 마스터 토글.</summary>
        public bool enabled = false;
        // 파일 이름 색인(Everything 원리 자체 구현, 2026-08-28) — find_files 즉답용.
        public bool fileIndexOn = true;            // 끄면 기존 실시간 열거만 쓴다
        // 기본 범위 = 내 폴더(프로필) 전체 — 범위 토글 2개가 헷갈린다는 피드백(2026-08-28)으로
        // 주요 폴더/프로필 선택(구 fileIndexFullProfile)을 없앴다. 구 설정 키는 JsonUtility가 조용히 무시.
        public bool fileIndexAllDrives = false;    // true=고정 드라이브 전체(기본은 내 폴더 전체)
        public bool fileIndexWatch = true;         // 상주 감시 — 생성·삭제 즉시 반영
        // 확인(안전 등급) — 마스터 + 그룹별. powershell·app_exit은 마스터와 독립.
        /// <summary>확인 마스터 — 끄면 powershell·app_exit·alias_register 외 그룹은 묻지 않는다.</summary>
        public bool confirmMaster = true;
        /// <summary>PowerShell 실행 확인(마스터와 독립).</summary>
        public bool confirmPowershell = true;
        /// <summary>전원(종료·재부팅·절전) 확인.</summary>
        public bool confirmPower = true;
        /// <summary>휴지통 이동 확인.</summary>
        public bool confirmRecycle = true;
        /// <summary>프로세스 강제 종료 확인.</summary>
        public bool confirmForceKill = true;
        /// <summary>파일 덮어쓰기 확인.</summary>
        public bool confirmFileOverwrite = true;
        /// <summary>키·마우스 입력 주입 확인.</summary>
        public bool confirmInput = true;
        /// <summary>앱 종료·재시작(mascot quit/restart)은 되돌릴 수 없어 마스터 토글과 무관하게 물어본다 — 끄면 모델이 말없이 앱을 닫을 수 있다.</summary>
        public bool confirmAppExit = true;
        /// <summary>캐릭터 교체·생각 모드·관찰 모드(mascot set_character/toggle_think/toggle_observe) —
        /// 말투·목소리·응답 속도와 먼저 말 걸기가 통째로 바뀐다.
        /// 되돌릴 수 있는 변경이라 app_exit과 달리 마스터 토글을 따른다(일반 그룹).</summary>
        public bool confirmMascotMode = true;
        public int confirmWaitSec = 30;        // 5~120
        public bool textConfirm = true;        // 입력창/음성 "응·아니"로 확인 허용
        /// <summary>확인 패널에 "네, 다시 묻지 않기" 버튼을 보일지 — 누르면 그 대상(앱·경로·스크립트 해시·루틴)만 다음부터 묻지 않는다(3차 스펙 §2).</summary>
        public bool confirmRemember = true;
        // 도구 허용(카테고리) — shell만 기본 OFF
        /// <summary>도구 카테고리 허용 — JarvisCategories와 1:1(IsCategoryAllowed). shell만 기본 OFF.</summary>
        public bool allowApp = true, allowWindow = true, allowSystem = true, allowDisplay = true, allowFile = true,
                    allowWeb = true, allowShell = false, allowMedia = true, allowInput = true, allowTimer = true,
                    allowClipboard = true, allowNotes = true, allowScreen = true, allowSelf = true, allowNetwork = true;
        /// <summary>
        /// 기억 관리(memory — "이거 기억해 둬"·"그거 잊어 줘", 서버 실행 remember_fact·forget_fact, S9) 허용 — 기본 켬. 서버가 allow_memory 없는
        /// 구 클라에 쓰는 기본값과 같다. 끄면 서버가 두 도구를 프롬프트에서 뺀다(클라에는 실행할 도구가 없다).
        /// </summary>
        public bool allowMemory = true;
        // 한도
        /// <summary>한 턴에 허용하는 도구 호출 수.</summary>
        public int maxCalls = 4;               // 1~8
        /// <summary>도구 1회 실행 제한 시간(초).</summary>
        public int toolTimeoutSec = 30;        // 5~300
        /// <summary>도구 호출·결과를 로그창에 보일지.</summary>
        public bool showInLog = true;
        /// <summary>도구 턴에도 페르소나 LoRA를 쓸지(서버 `jarvis.use_lora`) — 기본 ON.
        /// 도구 샘플을 포함해 재학습한 Qwen LoRA(scale 8.0) 실측(스펙 부록 D·E)에서 켠 쪽이 모든 축에서 앞선다:
        /// 도구 호출 20/20 vs 18/20(같은 세션 대조), 잡담 특이도 85.7 % vs 82.1 %, 한자 혼입 1.3 % vs 5.1 %,
        /// 지연도 전 구간 더 짧다. 특히 경계선 발화에서 "말없이 실행"이 0건 vs 5건 — 끈 쪽은 "눈이 아프다"에
        /// 화면을 끄고 "소리가 안 들려"에 볼륨을 100으로 올렸다. 즉 LoRA-ON이 더 낫고 더 안전한 기본값이다.
        /// 끄는 경우는 하나뿐 — 도구 데이터 없이 학습한 구 LoRA를 쓸 때(도구 호출을 억누른다).</summary>
        public bool useLora = true;

        /// <summary>카테고리 문자열(JarvisCategories) → 허용 여부. 모르는 카테고리는 false.</summary>
        public bool IsCategoryAllowed(string category)
        {
            switch (category)
            {
                case JarvisCategories.App: return allowApp;         case JarvisCategories.Window: return allowWindow;   case JarvisCategories.System: return allowSystem;
                case JarvisCategories.Display: return allowDisplay; case JarvisCategories.File: return allowFile;       case JarvisCategories.Web: return allowWeb;
                case JarvisCategories.Shell: return allowShell;     case JarvisCategories.Media: return allowMedia;     case JarvisCategories.Input: return allowInput;
                case JarvisCategories.Timer: return allowTimer;     case JarvisCategories.Clipboard: return allowClipboard; case JarvisCategories.Notes: return allowNotes;
                case JarvisCategories.Screen: return allowScreen;   case JarvisCategories.Self: return allowSelf;       case JarvisCategories.Network: return allowNetwork;
                case JarvisCategories.Memory: return allowMemory;
                default: return false;
            }
        }

        /// <summary>그룹(null=안전)에 대해 한 번 더 물을지. powershell·app_exit은 마스터와 무관, 모르는 그룹은 마스터 ON이면 묻는다.</summary>
        public bool ShouldConfirm(string group)
        {
            if (string.IsNullOrEmpty(group)) return false;
            if (group == JarvisRiskGroups.Powershell) return confirmPowershell;
            if (group == JarvisRiskGroups.AppExit) return confirmAppExit;
            // 별칭 등록은 전용 토글 없이 항상 확인 — 모델이 엉뚱한 대상을 별칭 파일에
            // 적어 두면 이후 "열어줘"가 계속 그리로 가므로, 드문 동작 한 번의 확인이 싸다.
            if (group == JarvisRiskGroups.AliasRegister) return true;
            if (!confirmMaster) return false;
            switch (group)
            {
                case JarvisRiskGroups.Power: return confirmPower;
                case JarvisRiskGroups.Recycle: return confirmRecycle;
                case JarvisRiskGroups.ForceKill: return confirmForceKill;
                case JarvisRiskGroups.FileOverwrite: return confirmFileOverwrite;
                case JarvisRiskGroups.Input: return confirmInput;
                case JarvisRiskGroups.MascotMode: return confirmMascotMode;
                default: return true;
            }
        }

        /// <summary>숫자 한도를 UI 범위로 자른다(로드 직후 AppSettings.Normalize가 부른다).</summary>
        public void Normalize()
        {
            confirmWaitSec = Mathf.Clamp(confirmWaitSec, 5, 120);
            maxCalls = Mathf.Clamp(maxCalls, 1, 8);
            toolTimeoutSec = Mathf.Clamp(toolTimeoutSec, 5, 300);
        }
    }

    /// <summary>
    /// 전역 핫키(보고서 F8/C9) — 동작별 수식키+키(HotkeyCombo). 기본값은 예전 고정 키 그대로(영역 캡처 Pause · 화면 캡처 Shift+Pause)이고,
    /// 예전에 없던 동작(마이크·말 멈추기·입력창 열기)은 비어 있다(끔). 설정창 기타 탭 '단축키' 카드가 Draft를 편집하고, 확인(Save) 뒤
    /// Capture/GlobalHotkey가 다시 등록한다. 규칙(정화·충돌·표시)은 HotkeyRules.
    /// </summary>
    [Serializable]
    public class HotkeySettings
    {
        /// <summary>화면 전체 캡처 — 기본 Shift+Pause.</summary>
        public HotkeyCombo screenCapture = new HotkeyCombo(HotkeyRules.ModShift, HotkeyRules.VkPause);
        /// <summary>영역 캡처 — 기본 Pause.</summary>
        public HotkeyCombo regionCapture = new HotkeyCombo(0, HotkeyRules.VkPause);
        /// <summary>마이크 켜기·끄기 — 기본 없음.</summary>
        public HotkeyCombo micToggle;
        /// <summary>말 멈추기 — 기본 없음.</summary>
        public HotkeyCombo stopSpeaking;
        /// <summary>입력창 열기 — 기본 없음.</summary>
        public HotkeyCombo openInput;

        /// <summary>동작의 조합.</summary>
        public HotkeyCombo Get(HotkeyAction a)
        {
            switch (a)
            {
                case HotkeyAction.ScreenCapture: return screenCapture;
                case HotkeyAction.RegionCapture: return regionCapture;
                case HotkeyAction.MicToggle: return micToggle;
                case HotkeyAction.StopSpeaking: return stopSpeaking;
                case HotkeyAction.OpenInput: return openInput;
                default: return default;
            }
        }

        /// <summary>동작의 조합을 바꾼다.</summary>
        public void Set(HotkeyAction a, HotkeyCombo c)
        {
            switch (a)
            {
                case HotkeyAction.ScreenCapture: screenCapture = c; break;
                case HotkeyAction.RegionCapture: regionCapture = c; break;
                case HotkeyAction.MicToggle: micToggle = c; break;
                case HotkeyAction.StopSpeaking: stopSpeaking = c; break;
                case HotkeyAction.OpenInput: openInput = c; break;
            }
        }

        /// <summary>로드 직후 정화 — 조합마다 HotkeyRules.Sanitize, 같은 조합이 둘 이상이면 앞(설정 화면 순서) 동작만 남기고 뒤를 비운다(손으로 고친 파일).</summary>
        public void Normalize()
        {
            var seen = new List<HotkeyCombo>();
            foreach (var a in HotkeyRules.Actions)
            {
                var c = HotkeyRules.Sanitize(Get(a));
                if (!c.IsEmpty)
                {
                    if (seen.Contains(c)) c = default;
                    else seen.Add(c);
                }
                Set(a, c);
            }
        }
    }

    /// <summary>
    /// 방해 금지(보고서 F13) — 리얼톡 캡처와 알림 발화를 쉬는 조건. 정해 둔 시간대(현지 시각, 자정을 넘겨도 된다)와 앞에 있는 창의
    /// 프로그램 목록(쉼표 구분 exe 이름)은 설정창 기타 탭이 Draft를 편집하고, 트레이 "30분·1시간 조용히"(일시 방해 금지)는 Current에 직접 쓰고
    /// 바로 저장한다(CarryOverExternalFields 이월). 판정은 Notifications.DoNotDisturbRules. 사용자가 직접 보낸 채팅과 하루 첫 인사는 막지 않는다.
    /// </summary>
    [Serializable]
    public class DoNotDisturbSettings
    {
        /// <summary>정해 둔 시간대에 조용히 — 기본 꺼짐.</summary>
        public bool scheduleOn = false;
        /// <summary>시작 시각(자정부터 분, 0~1439) — 기본 23:00.</summary>
        public int startMinute = 23 * 60;
        /// <summary>끝 시각(자정부터 분, 0~1439, 이 시각부터는 다시 말한다) — 기본 07:00. 시작보다 이르면 자정을 넘긴다.</summary>
        public int endMinute = 7 * 60;
        /// <summary>이 프로그램이 앞에 있으면 조용히 — 쉼표로 구분한 exe 이름(".exe"는 붙여도 안 붙여도 된다, 대소문자 무시). 비면 없음.</summary>
        public string apps = "";
        /// <summary>일시 방해 금지 끝 시각(UTC ticks, 0 = 없음) — 트레이 "30분·1시간 조용히"가 Current에 직접 기록한다.</summary>
        public long snoozeUntilUtcTicks = 0;
        /// <summary>그 일시 방해 금지의 길이(분, 30·60) — 트레이 체크 표시가 어느 항목인지 가른다. 0 = 없음.</summary>
        public int snoozeMinutes = 0;

        /// <summary>로드 직후 정화 — 시각은 0~1439, 목록 null → "", 일시 방해 금지 값은 음수 → 0·길이는 0~1440.</summary>
        public void Normalize()
        {
            startMinute = Mathf.Clamp(startMinute, 0, 24 * 60 - 1);
            endMinute = Mathf.Clamp(endMinute, 0, 24 * 60 - 1);
            if (apps == null) apps = "";
            if (snoozeUntilUtcTicks < 0) snoozeUntilUtcTicks = 0;
            snoozeMinutes = Mathf.Clamp(snoozeMinutes, 0, 24 * 60);
        }
    }

    /// <summary>
    /// 알림 필터(보고서 F14) — 앱 허용·차단 목록(쉼표 구분: exe 이름이나 앱 이름·알림 제목에 든 낱말, 차단이 허용보다 먼저), 같은 앱 알림 사이
    /// 최소 간격(초), 바쁠 때(답변 재생 중·방해 금지·잠금) 온 알림을 모았다가 한가해지면 "놓친 알림 n건"으로 한 번에 전하기.
    /// 설정창 기타 탭이 Draft를 편집한다. 판정은 Notifications.NotificationFilter·NotificationRouting, 모으기는 Server.Protocol.MissedNotificationQueue.
    /// </summary>
    [Serializable]
    public class NotificationFilterSettings
    {
        /// <summary>최소 간격의 상한(초) — 한 시간.</summary>
        public const int MaxIntervalSec = 3600;
        /// <summary>이 앱 알림만 듣기 — 비면 전부 허용.</summary>
        public string allowApps = "";
        /// <summary>이 앱 알림은 듣지 않기.</summary>
        public string blockApps = "";
        /// <summary>같은 앱 알림 사이 최소 간격(초) — 0 = 제한 없음(기본, 예전과 같다).</summary>
        public int minIntervalSec = 0;
        /// <summary>바쁠 때 온 알림을 모았다가 한 번에 전하기(최대 10건) — 기본 켬. 끄면 예전처럼 바쁠 때 온 알림은 버린다.</summary>
        public bool collectWhenBusy = true;

        /// <summary>로드 직후 정화 — 목록 null → "", 간격은 0~MaxIntervalSec.</summary>
        public void Normalize()
        {
            if (allowApps == null) allowApps = "";
            if (blockApps == null) blockApps = "";
            minIntervalSec = Mathf.Clamp(minIntervalSec, 0, MaxIntervalSec);
        }
    }

    /// <summary>루트 객체 — 섹션 필드 + 창/캐릭터 상태 조회·스키마 승격·정화. version은 스키마 버전(CurrentVersion).</summary>
    [Serializable]
    public class AppSettings
    {
        /// <summary>현재 스키마 버전 — 새 파일은 이 값으로 태어나 UpgradeSchema의 승격 블록을 타지 않는다.</summary>
        public const int CurrentVersion = 6;
        /// <summary>v2 이하 저장 위치(구 세계 z=-2000·루트 스케일 1000) → v3 미터 배율. Layout.CameraRig.LegacyPositionScale과 같은 값(0.001).</summary>
        public const float V2PositionScale = 0.001f;
        /// <summary>파일에 적힌 스키마 버전.</summary>
        public int version = CurrentVersion;
        public CharacterSettings character = new CharacterSettings();
        public ChatSettings chat = new ChatSettings();
        public GraphicsSettings graphics = new GraphicsSettings();
        public ServerSettings server = new ServerSettings();
        public VoiceSettings voice = new VoiceSettings();
        public SoundSettings sound = new SoundSettings();
        public DesktopSettings desktop = new DesktopSettings();
        public LockSettings locking = new LockSettings();
        public List<WindowRect> windows = new List<WindowRect>();
        public MiscSettings misc = new MiscSettings();
        public CharactersSettings characters = new CharactersSettings();
        public UpdateSettings update = new UpdateSettings();
        public JarvisSettings jarvis = new JarvisSettings();
        /// <summary>전역 핫키(보고서 F8/C9) — 없는 구 파일은 기본값(예전 고정 키)으로 읽힌다.</summary>
        public HotkeySettings hotkeys = new HotkeySettings();
        /// <summary>방해 금지(보고서 F13).</summary>
        public DoNotDisturbSettings doNotDisturb = new DoNotDisturbSettings();
        /// <summary>알림 필터·놓친 알림 모으기(보고서 F14).</summary>
        public NotificationFilterSettings notificationFilter = new NotificationFilterSettings();
        // 구 profile(이름·생일·성별)은 유저 프로필 서버 이관(2026-08-27)으로 삭제 —
        // 기존 settings.json에 남은 "profile" 객체는 JsonUtility가 조용히 무시하고
        // 다음 Save에서 자연 소멸한다 (버전 승격 불필요).

        /// <summary>id로 창 레이아웃 항목을 찾는다 — 없으면 null (읽기 경로: 항목을 만들지 않는다).</summary>
        public WindowRect FindWindow(string id)
        {
            for (int i = 0; i < windows.Count; i++)
                if (windows[i].id == id) return windows[i];
            return null;
        }

        /// <summary>id로 창 레이아웃 항목을 찾거나 만든다 (쓰기 경로).</summary>
        public WindowRect Window(string id)
        {
            var found = FindWindow(id);
            if (found != null) return found;
            var w = new WindowRect { id = id };
            windows.Add(w);
            return w;
        }

        /// <summary>id의 캐릭터 상태 행 — 없거나 id가 비면 null(읽기 경로).</summary>
        public CharacterState FindCharacterState(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < characters.states.Count; i++)
                if (characters.states[i].id == id) return characters.states[i];
            return null;
        }

        /// <summary>id의 캐릭터별 상태를 찾거나 만든다(쓰기 경로).</summary>
        public CharacterState CharacterState(string id)
        {
            // 빈 id로 익명 행을 만들지 않는다 — 기본 캐릭터 행으로 접는다(FindCharacterState는 null 반환).
            if (string.IsNullOrEmpty(id)) id = CharactersSettings.DefaultId;
            var found = FindCharacterState(id);
            if (found != null) return found;
            var st = new CharacterState { id = id };
            characters.states.Add(st);
            return st;
        }

        /// <summary>현재 선택된 캐릭터의 상태 행(없으면 생성).</summary>
        public CharacterState CurrentCharacterState() => CharacterState(characters.currentId);

        /// <summary>캐릭터 삭제 시 상태 행 정리. 있었으면 true.</summary>
        public bool RemoveCharacterState(string id)
            => !string.IsNullOrEmpty(id)
               && characters.states.RemoveAll(s => string.Equals(s.id, id, StringComparison.OrdinalIgnoreCase)) > 0;

        /// <summary>구 스키마 승격(멱등). v1: character.scaleFactor/pos* → characters.states["Lucia"]. v2: 저장 위치 ×0.001(미터).
        /// v3: 리얼톡 해상도 Low·Medium → High(한 번). v4: 미정 UI 언어 → 한국어(기존 설치 유지). v5: 키보드 입력 끔 → 입력창 숨김.</summary>
        public void UpgradeSchema()
        {
            if (characters == null) characters = new CharactersSettings();
            if (desktop == null) desktop = new DesktopSettings();
            if (misc == null) misc = new MiscSettings();
            if (version < 2)
            {
#pragma warning disable 618   // v1 필드 읽기/비우기는 이 승격 경로의 존재 이유다
                if (character.scaleFactor != 0f || character.hasPosition)
                {
                    var st = CharacterState(CharactersSettings.LegacyDefaultId);   // 루시아 시절 값 — 새 기본 캐릭터(히요리) 행으로 보내지 않는다
                    st.scaleFactor = character.scaleFactor;
                    st.hasPosition = character.hasPosition;
                    st.posX = character.posX; st.posY = character.posY; st.posZ = character.posZ;
                }
                character.scaleFactor = 0f; character.hasPosition = false;
                character.posX = character.posY = character.posZ = 0f;
#pragma warning restore 618
                version = 2;
            }
            if (version < 3)
            {
                // 카메라 미터 단위 통일(스펙 2026-08-17 §2): 구 세계 위치 → ÷1000. hasPosition=false 행은 값이 무의미 — 손대지 않는다.
                foreach (var st in characters.states)
                {
                    if (!st.hasPosition) continue;
                    st.posX *= V2PositionScale; st.posY *= V2PositionScale; st.posZ *= V2PositionScale;
                }
                version = 3;
            }
            if (version < 4)
            {
                // 리얼톡 해상도(스펙 2026-09-08 §7·부록 A): Low(180)·Medium(360)은 글자를 읽지 못해 관찰이 창작 수준 —
                // 한 번만 High로 올린다. 이후 사용자가 다시 내리면 v4 상태라 존중된다.
                if (desktop.realTalkPixel == "Low" || desktop.realTalkPixel == "Medium")
                    desktop.realTalkPixel = "High";
                version = 4;
            }
            if (version < 5)
            {
                // UI 언어(스펙 2026-09-15 ui-i18n §4-3·§9): 구 파일이 있다 = 이미 쓰던 설치본 —
                // 지금까지 한국어로 써 왔으니 OS 언어가 영어라도 한국어를 유지한다.
                // 미정("")일 때만 채운다(사용자가 이미 고른 값은 존중). 새 설치는 version=CurrentVersion으로
                // 태어나 이 블록을 타지 않으므로 ""로 남아 OS 언어가 정한다(LocBootstrap.Sync).
                if (string.IsNullOrEmpty(misc.uiLanguage)) misc.uiLanguage = UiLanguageModel.Korean;
                version = 5;
            }
            if (version < 6)
            {
                // "키보드 입력" 토글을 입력창 표시 드롭다운의 세 번째 칸 "숨김"으로 합쳤다(2026-10-08 사용자 결정).
                // v5까지 iconFade는 0·1뿐이었다(2 이상은 구 3옵션 잔재 → 근접, 예전 Normalize 규칙 그대로).
                // 키보드 입력을 꺼 두었으면 숨김으로 옮기고, 옛 필드는 기본값으로 되돌려 다음 저장에 의미 없는 false를 남기지 않는다.
                if (chat == null) chat = new ChatSettings();
                if (chat.iconFade > ChatInputModeModel.Near) chat.iconFade = ChatInputModeModel.Near;
#pragma warning disable 618   // v5 이관 전용 필드를 읽는 유일한 자리
                if (!chat.keyboardInput) chat.iconFade = ChatInputModeModel.Hidden;
                chat.keyboardInput = true;
#pragma warning restore 618
                version = 6;
            }
        }

        /// <summary>NaN이면 기본값, 아니면 0..1로 자른다.</summary>
        static float Clamp01OrDefault(float v, float def)
            => float.IsNaN(v) ? def : Mathf.Clamp01(v);

        /// <summary>로드 직후 범위 밖·손상값 정규화. 구식 저장값 흡수 규칙 포함.</summary>
        public void Normalize()
        {
            character.idleRandomMax = Clamp01OrDefault(character.idleRandomMax, 0f);
            character.idleRandomMin = Clamp01OrDefault(character.idleRandomMin, 0f);
            character.idleFixed = Clamp01OrDefault(character.idleFixed, 0f);
#pragma warning disable 618   // v1 필드는 UpgradeSchema가 읽기 전에 손상값을 걸러야 한다
            if (float.IsNaN(character.scaleFactor)) character.scaleFactor = 0f;
            if (float.IsNaN(character.posX) || float.IsNaN(character.posY) || float.IsNaN(character.posZ))
                character.hasPosition = false;   // NaN 위치 → 미설정(중앙 복구 경로)
#pragma warning restore 618
            chat.talkingFontSize = Clamp01OrDefault(chat.talkingFontSize, 0.3f);
            if (chat.bubbleText < 0) chat.bubbleText = 0;
            chat.iconFade = ChatInputModeModel.Clamp(chat.iconFade);   // 손으로 고친 범위 밖 값 → 근접
            graphics.presetId = Mathf.Clamp(graphics.presetId, 0, GraphicsSettings.CustomPresetId);
            graphics.frameLimit = Clamp01OrDefault(graphics.frameLimit, GraphicsRules.DefaultFrameLimit01);
            graphics.custom.Normalize();
            // 화자 엄격도는 서버 범위(0.30~0.80) 밖이면 /asr가 전부 거부하거나 전부 통과한다 — 저장값 단계에서 정화한다.
            voice.speakerThreshold = float.IsNaN(voice.speakerThreshold)
                ? SpeakerThresholdModel.Default
                : SpeakerThresholdModel.Clamp(voice.speakerThreshold);
            if (sound == null) sound = new SoundSettings();
            sound.volume = VolumeModel.Clamp(sound.volume);
            if (sound.outputDeviceId == null) sound.outputDeviceId = "";
            if (sound.outputDeviceName == null || sound.outputDeviceId.Length == 0) sound.outputDeviceName = "";
            desktop.minSendInterval = Clamp01OrDefault(desktop.minSendInterval, 9f / 59f);
            desktop.speakLevel = SpeakLevelModel.Clamp(desktop.speakLevel);
            misc.alertNotification = Mathf.Clamp(misc.alertNotification, 0, 2);
            if (misc.uiLanguage == null) misc.uiLanguage = "";
            if (misc.lastGreetingDate == null) misc.lastGreetingDate = "";
            misc.windowScalePercent = WindowScaleModel.Normalize(misc.windowScalePercent);   // 손으로 고친 값은 가장 가까운 선택지(C15)
            if (server.accessToken == null) server.accessToken = "";
            if (characters == null) characters = new CharactersSettings();
            if (string.IsNullOrEmpty(characters.currentId)) characters.currentId = CharactersSettings.DefaultId;
            foreach (var st in characters.states)
            {
                if (float.IsNaN(st.scaleFactor)) st.scaleFactor = 0f;
                if (float.IsNaN(st.posX) || float.IsNaN(st.posY) || float.IsNaN(st.posZ)) st.hasPosition = false;
                st.lightIntensity = float.IsNaN(st.lightIntensity) ? 1f : Mathf.Clamp(st.lightIntensity, 0.2f, 2f);
                // AppSettings에는 CharacterState(string) 메서드가 있어 같은 이름의 타입을 가린다 —
                // 네임스페이스까지 붙여야 상수로 해석된다(CS0119).
                st.cameraPitch = float.IsNaN(st.cameraPitch) ? 0f
                    : Mathf.Clamp(st.cameraPitch,
                        -OpenMascotAI.Settings.CharacterState.CameraPitchLimit,
                        OpenMascotAI.Settings.CharacterState.CameraPitchLimit);
                st.cameraYaw = float.IsNaN(st.cameraYaw) ? 0f
                    : Mathf.Clamp(st.cameraYaw,
                        -OpenMascotAI.Settings.CharacterState.CameraYawLimit,
                        OpenMascotAI.Settings.CharacterState.CameraYawLimit);
            }
            if (jarvis == null) jarvis = new JarvisSettings();
            jarvis.Normalize();
            if (hotkeys == null) hotkeys = new HotkeySettings();
            hotkeys.Normalize();
            if (doNotDisturb == null) doNotDisturb = new DoNotDisturbSettings();
            doNotDisturb.Normalize();
            if (notificationFilter == null) notificationFilter = new NotificationFilterSettings();
            notificationFilter.Normalize();
        }
    }
}
