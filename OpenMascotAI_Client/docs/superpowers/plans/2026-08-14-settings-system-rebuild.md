# 설정 시스템 전면 재구축 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** PlayerPrefs 산재·하드코딩된 설정 저장/로드를 JSON 단일 파일 + ScriptableObject 그래픽 프리셋 + 선언적 바인딩으로 전면 재구축한다.

**Architecture:** 순수 C# 계층(AppSettings/SettingsStore/LegacyMigration/SettingsService/Binding 코어)을 신규 asmdef `ProjectLucia.Settings`에 만들고 EditMode 테스트로 커버한다. Unity 결합부(위젯 어댑터·GraphicsApplier·바인딩 설치기)는 Assembly-CSharp에 둔다. 전환기 동안 `SettingDataMirror`가 기존 `SettingData` 전역을 동기화해 468개 읽기 지점을 살려두고, 마지막 단계에서 일괄 치환·삭제한다.

**Tech Stack:** Unity 6000.3.5f2, JsonUtility(추가 패키지 없음), com.unity.postprocessing, NUnit EditMode.

**Spec:** `docs/superpowers/specs/2026-08-14-settings-system-rebuild-design.md`

---

## 전제 지식 (모든 태스크 공통)

**EditMode 테스트 실행 (PowerShell — Unity 에디터를 반드시 닫고 실행, 5~10분 소요):**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -runTests -testPlatform EditMode -testResults "$env:TEMP\lucia-tests.xml" -logFile "$env:TEMP\lucia-tests.log"
```

결과 확인: `Select-String -Path "$env:TEMP\lucia-tests.xml" -Pattern 'result="Failed"' | Select-Object -First 3` 가 아무것도 안 나오고, xml 루트에 `result="Passed(child)"`. 컴파일 오류 시 xml이 안 생기고 로그에 `Scripts have compile errors` — `Select-String -Path "$env:TEMP\lucia-tests.log" -Pattern "error CS"` 로 확인.

**git 함정:** 이 저장소는 홈 디렉터리(C:\Users\USERNAME)가 리포 루트다. `git add`는 반드시 프로젝트 내 상대 경로만. `git commit`은 워킹트리 스캔 때문에 2분을 넘길 수 있다 — 타임아웃 5분(300000ms)으로 실행하고, 타임아웃이 나더라도 `git log --oneline -1`로 커밋 성사를 확인할 것(커밋 자체는 대개 성사되어 있다).

**커밋 메시지:** `feat(client): ...` / `refactor(client): ...` / `test(client): ...` 형식, 마지막 줄에 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`.

**씬 수정 금지:** MainScene.unity는 절대 편집하지 않는다. 씬의 persistent onValueChanged/onClick이 참조하는 public 메서드는 삭제하지 말고 no-op 스텁으로 남긴다(기존 관례: `OnClickViewPassword`). 위젯 실배선은 코드(AddListener)로만 추가한다.

**전환 전략:** Stage 1~4 동안 기존 `SettingData` 정적 클래스는 살아 있다. `SettingDataMirror.CopyFrom(AppSettings)`가 부팅·커밋·취소 시 AppSettings → SettingData로 복사해 기존 468개 읽기 지점이 계속 동작한다. Stage 5에서 읽기 지점을 `SettingsService.Current.*`로 치환하고 SettingData와 미러를 삭제한다.

---

## File Structure (전체 조감)

**신규 — `Assets/Scripts/ProjectLucia/Settings/` (asmdef `ProjectLucia.Settings`, 순수 계층):**

| 파일 | 책임 |
|---|---|
| `ProjectLucia.Settings.asmdef` | Layout asmdef와 동일 형식 |
| `AppSettings.cs` | 직렬화 데이터 모델(섹션 10개) + 기본값 + `Normalize()` |
| `GraphicsConfig.cs` | 그래픽 상태 전체 기술 + `Clone()`/`Normalize()` |
| `GraphicsRules.cs` | 순수 판정: MSAA 샘플 수, PPAA 모드, 프레임 제한 활성 |
| `IdleIntervalModel.cs` | 대기 모션 min<max 제약 순수 모델 (SideBarManager 내부 상태 이관) |
| `SettingsStore.cs` | JSON 파일 로드/원자적 저장/손상 → .bak |
| `LegacyMigration.cs` | `ILegacySource` 인터페이스 + PlayerPrefs 키 전체 매핑 + 죽은 키 삭제 |
| `PlayerPrefsSource.cs` | ILegacySource의 PlayerPrefs 구현 |
| `SettingsPaths.cs` | 저장 경로 결정(실행 파일 옆, 쓰기 실패 시 persistentDataPath) |
| `SettingsService.cs` | Current/Draft/커밋/취소/저장, 지연 초기화 |
| `Binding.cs` | `IValueWidget<T>` + `Binding<T>` + `BindingSet` (notify 억제 규칙) |

**신규 — Assembly-CSharp (Unity 결합부):**

| 파일 | 책임 |
|---|---|
| `Assets/Scripts/ProjectLucia/GUI/SettingsUi/WidgetAdapters.cs` | TMP_Dropdown/Toggle/Scrollbar/TMP_InputField → IValueWidget 어댑터 |
| `Assets/Scripts/ProjectLucia/GUI/SettingsUi/SettingDataMirror.cs` | AppSettings → SettingData 복사 (전환기 전용, Stage 5에서 삭제) |
| `Assets/Scripts/ProjectLucia/GUI/SettingsUi/GraphicsApplier.cs` | GraphicsConfig → QualitySettings/Camera/PostProcessLayer 단일 적용점 |
| `Assets/Scripts/ProjectLucia/GUI/SettingsUi/GraphicsPanelController.cs` | 프리셋 드롭다운·세부 위젯 값 표시/interactable/미리보기 |
| `Assets/Scripts/ProjectLucia/GUI/SettingsUi/SettingsBindingInstaller.cs` | 전 위젯 바인딩 등록 + onChanged 미리보기 훅 |
| `Assets/Scripts/ProjectLucia/GUI/SettingsUi/SettingsApplyAll.cs` | 부팅/취소 시 전체 설정을 엔진·UI에 재적용 |
| `Assets/Scripts/ProjectLucia/Editor/GraphicsPresetSeeder.cs` | 프리셋 에셋 6종 + 라이브러리 생성(1회 실행 에디터 스크립트) |

**신규 — 에셋:** `Assets/Resources/GraphicsPresets/{VeryLow..Ultra}.asset`, `Assets/Resources/GraphicsPresetLibrary.asset` (Resources.Load로 씬 수정 없이 접근)

**신규 — 테스트:** `Assets/Tests/EditMode/Settings/` (asmdef `ProjectLucia.Settings.Tests`, Layout.Tests와 동일 형식)

**수정:** SaveController(설정 매핑 삭제→Live2D 위치도 Stage 4에서 이관), SettingController(Draft 흐름), DropdownManager/ToggleManager/SideBarManager(설정 메서드→스텁), InputHandler, DraggableWindow, CharacterScaleController, CharacterDragController, LockController, GameManager, UiRuntimeBootstrap, ServerClient, StatusDock, IntroFlowController

**삭제(Stage 5):** `SettingData`(Status/SettingData.cs의 정적 클래스 — DownloadUrl/DownloadSha1/GpuData는 유지), SettingDataMirror, UISettingEnums의 결번 인덱스 enum 정리

---

# Stage 1: 데이터 모델 + Store (Task 1~6)

### Task 1: asmdef + AppSettings + GraphicsConfig

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Settings/ProjectLucia.Settings.asmdef`
- Create: `Assets/Scripts/ProjectLucia/Settings/GraphicsConfig.cs`
- Create: `Assets/Scripts/ProjectLucia/Settings/AppSettings.cs`
- Create: `Assets/Tests/EditMode/Settings/ProjectLucia.Settings.Tests.asmdef`
- Test: `Assets/Tests/EditMode/Settings/AppSettingsTests.cs`

- [x] **Step 1: asmdef 2개 생성**

`Assets/Scripts/ProjectLucia/Settings/ProjectLucia.Settings.asmdef`:

```json
{
    "name": "ProjectLucia.Settings",
    "rootNamespace": "ProjectLucia.Settings",
    "references": [],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

`Assets/Tests/EditMode/Settings/ProjectLucia.Settings.Tests.asmdef`:

```json
{
    "name": "ProjectLucia.Settings.Tests",
    "rootNamespace": "ProjectLucia.Settings.Tests",
    "references": [
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner",
        "ProjectLucia.Settings"
    ],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [
        "nunit.framework.dll"
    ],
    "autoReferenced": false,
    "defineConstraints": [
        "UNITY_INCLUDE_TESTS"
    ],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [x] **Step 2: 실패 테스트 작성** — `Assets/Tests/EditMode/Settings/AppSettingsTests.cs`

```csharp
using NUnit.Framework;
using ProjectLucia.Settings;
using UnityEngine;

namespace ProjectLucia.Settings.Tests
{
    public class AppSettingsTests
    {
        [Test]
        public void Defaults_MatchLegacyGetPlayerPrefDefaults()
        {
            var s = new AppSettings();
            // 구 SaveController.GetPlayerPref의 기본값과 1:1 (동작 보존 기준)
            Assert.IsTrue(s.character.touchMotion);
            Assert.IsTrue(s.character.idleMotion);
            Assert.IsTrue(s.character.idleMotionRandom);
            Assert.IsTrue(s.character.lookTarget);
            Assert.IsTrue(s.character.thinkBalloon);
            Assert.AreEqual(0f, s.character.scaleFactor);   // 0 = 미설정 센티널
            Assert.IsFalse(s.character.hasPosition);
            Assert.IsTrue(s.chat.keyboardInput);
            Assert.AreEqual(0.3f, s.chat.talkingFontSize, 1e-5f);
            Assert.AreEqual(2, s.chat.bubbleText);
            Assert.AreEqual(1, s.chat.iconFade);
            Assert.AreEqual(3, s.graphics.presetId);
            Assert.AreEqual(0.3f, s.graphics.frameLimit, 1e-5f);
            Assert.AreEqual("", s.server.ip);
            Assert.AreEqual("default", s.voice.micDevice);
            Assert.IsFalse(s.voice.callNow);
            Assert.AreEqual("루시아 발렌타인", s.voice.callName);
            // 구 기본 Mathf.InverseLerp(1,60,10) = 9/59
            Assert.AreEqual(9f / 59f, s.desktop.minSendInterval, 1e-5f);
            Assert.AreEqual("Low", s.desktop.realTalkPixel);
            Assert.IsTrue(s.desktop.captureVisible);
            Assert.AreEqual("2000-01-01", s.profile.birthDate);
            Assert.AreEqual(0, s.profile.gender);
            Assert.IsFalse(s.locking.lockingOn);
            Assert.AreEqual("", s.locking.pwHash);
            Assert.AreEqual(0, s.windows.Count);
            Assert.IsFalse(s.misc.debug);
            Assert.IsTrue(!s.misc.statusDockLeft);
            Assert.AreEqual(0, s.misc.alertNotification);
            Assert.AreEqual(1, s.version);
        }

        [Test]
        public void GraphicsConfig_Defaults_MatchLegacy()
        {
            var c = new GraphicsConfig();
            Assert.AreEqual(3, c.qualityLevel);
            Assert.AreEqual(1, c.vsync);
            Assert.AreEqual(0, c.antiMode);
            Assert.AreEqual(1, c.msaaQuality);
            Assert.IsTrue(c.fxaaFastMode);
            Assert.IsTrue(c.fxaaKeepAlpha);
            Assert.AreEqual(1, c.smaaQuality);
            Assert.AreEqual(1f, c.taaJitterSpread);
            Assert.AreEqual(1, c.anisotropic);
            Assert.AreEqual(1, c.mipmapLimit);
            Assert.AreEqual(1, c.renderingPath);
            Assert.IsTrue(c.dynamicResolution);
        }

        [Test]
        public void Normalize_ClampsOutOfRangeAndNaN()
        {
            var s = new AppSettings();
            s.chat.iconFade = 2;              // 구 3옵션 저장값 → 1로 흡수 (IconVisibilityController 규칙)
            s.graphics.presetId = 99;
            s.graphics.frameLimit = float.NaN;
            s.chat.talkingFontSize = -0.5f;
            s.graphics.custom.antiMode = 42;
            s.graphics.custom.vsync = -1;
            s.graphics.custom.taaSharpness = float.NaN;
            s.Normalize();
            Assert.AreEqual(1, s.chat.iconFade);
            Assert.AreEqual(6, s.graphics.presetId);
            Assert.AreEqual(0.3f, s.graphics.frameLimit, 1e-5f); // NaN → 기본값
            Assert.AreEqual(0f, s.chat.talkingFontSize);
            Assert.AreEqual(4, s.graphics.custom.antiMode);
            Assert.AreEqual(0, s.graphics.custom.vsync);
            Assert.AreEqual(1f, s.graphics.custom.taaSharpness); // NaN → 기본값
        }

        [Test]
        public void GraphicsConfig_Clone_IsIndependent()
        {
            var a = new GraphicsConfig { antiMode = 3, taaSharpness = 0.5f };
            var b = a.Clone();
            b.antiMode = 1;
            Assert.AreEqual(3, a.antiMode);
            Assert.AreEqual(0.5f, b.taaSharpness);
        }

        [Test]
        public void Window_FindOrCreate_ReturnsSameEntryById()
        {
            var s = new AppSettings();
            var w1 = s.Window("Win_Setting");
            w1.hasPos = true; w1.x = 10f;
            var w2 = s.Window("Win_Setting");
            Assert.AreSame(w1, w2);
            Assert.AreEqual(1, s.windows.Count);
            Assert.AreNotSame(w1, s.Window("Win_Log"));
            Assert.AreEqual(2, s.windows.Count);
        }

        [Test]
        public void JsonRoundtrip_PreservesValues()
        {
            var s = new AppSettings();
            s.profile.userName = "테스터";
            s.graphics.presetId = 6;
            s.graphics.custom.antiMode = 4;
            s.Window("Win_Log").hasSize = true;
            s.Window("Win_Log").w = 640f;
            var json = JsonUtility.ToJson(s);
            var r = JsonUtility.FromJson<AppSettings>(json);
            Assert.AreEqual("테스터", r.profile.userName);
            Assert.AreEqual(6, r.graphics.presetId);
            Assert.AreEqual(4, r.graphics.custom.antiMode);
            Assert.AreEqual(640f, r.Window("Win_Log").w);
        }
    }
}
```

- [x] **Step 3: 테스트 실행 → 실패 확인** — 공통 명령. Expected: 컴파일 오류(`AppSettings` 없음) → 로그에 `error CS0246`

- [x] **Step 4: GraphicsConfig 구현** — `Assets/Scripts/ProjectLucia/Settings/GraphicsConfig.cs`

```csharp
using System;
using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>
    /// 그래픽 상태 전체를 값 하나로 기술한다. 프리셋(ScriptableObject) 1개 = 이 값 1개,
    /// Custom = settings.json에 저장된 이 값 1개. 적용은 GraphicsApplier 단일 경로.
    /// 기본값은 구 GetPlayerPref의 커스텀 기본값과 동일(동작 보존).
    /// </summary>
    [Serializable]
    public class GraphicsConfig
    {
        public int qualityLevel = 3;            // Unity 품질 레벨(엔진 묶음 설정)
        public int vsync = 1;                   // 0 없음, 1 켬, 2 절반
        public int antiMode = 0;                // 0 None, 1 FXAA, 2 SMAA, 3 TAA, 4 MSAA (구 AntiListEnum 순서)
        public int msaaQuality = 1;             // 드롭다운 인덱스: 0=2x, 1=4x, 2=8x
        public bool fxaaFastMode = true;
        public bool fxaaKeepAlpha = true;
        public int smaaQuality = 1;             // 0 Low, 1 Medium, 2 High
        public float taaJitterSpread = 1f;      // 슬라이더 0~1 원시값 (구 저장 방식 유지)
        public float taaStationaryBlending = 1f;
        public float taaMotionBlending = 1f;
        public float taaSharpness = 1f;
        public int anisotropic = 1;             // UnityEngine.AnisotropicFiltering 0~2
        public int mipmapLimit = 1;             // QualitySettings.globalTextureMipmapLimit
        public int renderingPath = 1;           // 0 VertexLit, 1 Forward, 2 DeferredShading (구 RenderingPathEnum)
        public bool dynamicResolution = true;

        public GraphicsConfig Clone() => (GraphicsConfig)MemberwiseClone();

        static float Clamp01OrDefault(float v, float def)
            => float.IsNaN(v) ? def : Mathf.Clamp01(v);

        public void Normalize()
        {
            qualityLevel = Mathf.Clamp(qualityLevel, 0, 5);
            vsync = Mathf.Clamp(vsync, 0, 2);
            antiMode = Mathf.Clamp(antiMode, 0, 4);
            msaaQuality = Mathf.Clamp(msaaQuality, 0, 2);
            smaaQuality = Mathf.Clamp(smaaQuality, 0, 2);
            anisotropic = Mathf.Clamp(anisotropic, 0, 2);
            mipmapLimit = Mathf.Clamp(mipmapLimit, 0, 3);
            renderingPath = Mathf.Clamp(renderingPath, 0, 2);
            taaJitterSpread = Clamp01OrDefault(taaJitterSpread, 1f);
            taaStationaryBlending = Clamp01OrDefault(taaStationaryBlending, 1f);
            taaMotionBlending = Clamp01OrDefault(taaMotionBlending, 1f);
            taaSharpness = Clamp01OrDefault(taaSharpness, 1f);
        }
    }
}
```

- [x] **Step 5: AppSettings 구현** — `Assets/Scripts/ProjectLucia/Settings/AppSettings.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLucia.Settings
{
    // 설정의 유일한 원본. JsonUtility 직렬화 대상 — public 필드만, 딕셔너리 금지.
    // 기본값은 구 SaveController.GetPlayerPref의 기본값과 1:1(동작 보존 기준).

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
        public float scaleFactor = 0f;         // 구 Live2DScaleFactor. 0 = 미설정 센티널
        public bool hasPosition = false;       // 구 Live2D_X/Y/Z 키 존재 여부
        public float posX, posY, posZ;
    }

    [Serializable]
    public class ChatSettings
    {
        public bool keyboardInput = true;      // 구 IsInputKeyboard
        public float talkingFontSize = 0.3f;   // 구 talkingFontSize (0~1)
        public int bubbleText = 2;             // 구 BubbleTextValue
        public int iconFade = 1;               // 구 IconFade (2옵션: 0 항상, 1 근접)
    }

    [Serializable]
    public class GraphicsSettings
    {
        public const int CustomPresetId = 6;   // 구 PresetListEnum.Custom
        public int presetId = 3;               // 0~5 프리셋 에셋, 6 = Custom
        public GraphicsConfig custom = new GraphicsConfig();
        public float frameLimit = 0.3f;        // 0~1 → 30~300fps (VSync 없음일 때만)
        public bool IsCustom => presetId == CustomPresetId;
    }

    [Serializable]
    public class ServerSettings
    {
        public string ip = "";                 // 구 SetserverIP
        public string port = "";               // 구 SetserverPort
    }

    [Serializable]
    public class VoiceSettings
    {
        public string micDevice = "default";   // 구 MicDevice
        public bool callNow = false;           // 구 IsCallNow
        public string callName = "루시아 발렌타인"; // 구 CallName
    }

    [Serializable]
    public class DesktopSettings
    {
        public float minSendInterval = 9f / 59f; // 구 MinSendInterval 기본 InverseLerp(1,60,10)
        public string realTalkPixel = "Low";     // 구 RealTalkPixel
        public bool captureVisible = true;       // 구 IsCaptureVisible
    }

    [Serializable]
    public class ProfileSettings
    {
        public string userName = "";           // 구 UserName
        public string birthDate = "2000-01-01";// 구 UserBirthDate
        public int gender = 0;                 // 구 UserGender
    }

    [Serializable]
    public class LockSettings
    {
        public bool lockingOn = false;         // 구 IsLockingOn
        public bool bootingLocked = false;     // 구 IsBootingLocked
        public string pwHash = "";             // 구 LockPasswordHash (Base64)
        public string pwSalt = "";             // 구 LockPasswordSalt (Base64)
    }

    [Serializable]
    public class WindowRect
    {
        public string id = "";                 // 구 DraggableWindow PrefsKeyPrefix (예: Win_Setting)
        public bool hasPos; public float x, y;
        public bool hasSize; public float w, h;
    }

    [Serializable]
    public class MiscSettings
    {
        public bool debug = false;             // 구 IsDebug
        public bool emotion = false;           // 구 IsEmotion
        public int alertNotification = 0;      // 구 IsAlertNotification
        public bool statusDockLeft = false;    // 구 StatusDockLeft
    }

    [Serializable]
    public class AppSettings
    {
        public int version = 1;
        public CharacterSettings character = new CharacterSettings();
        public ChatSettings chat = new ChatSettings();
        public GraphicsSettings graphics = new GraphicsSettings();
        public ServerSettings server = new ServerSettings();
        public VoiceSettings voice = new VoiceSettings();
        public DesktopSettings desktop = new DesktopSettings();
        public ProfileSettings profile = new ProfileSettings();
        public LockSettings locking = new LockSettings();
        public List<WindowRect> windows = new List<WindowRect>();
        public MiscSettings misc = new MiscSettings();

        /// <summary>id로 창 레이아웃 항목을 찾거나 만든다.</summary>
        public WindowRect Window(string id)
        {
            for (int i = 0; i < windows.Count; i++)
                if (windows[i].id == id) return windows[i];
            var w = new WindowRect { id = id };
            windows.Add(w);
            return w;
        }

        static float Clamp01OrDefault(float v, float def)
            => float.IsNaN(v) ? def : Mathf.Clamp01(v);

        /// <summary>로드 직후 범위 밖·손상값 정규화. 구식 저장값 흡수 규칙 포함.</summary>
        public void Normalize()
        {
            character.idleRandomMax = Clamp01OrDefault(character.idleRandomMax, 0f);
            character.idleRandomMin = Clamp01OrDefault(character.idleRandomMin, 0f);
            character.idleFixed = Clamp01OrDefault(character.idleFixed, 0f);
            if (float.IsNaN(character.scaleFactor)) character.scaleFactor = 0f;
            if (float.IsNaN(character.posX) || float.IsNaN(character.posY) || float.IsNaN(character.posZ))
                character.hasPosition = false;   // NaN 위치 → 미설정(중앙 복구 경로)
            chat.talkingFontSize = Clamp01OrDefault(chat.talkingFontSize, 0.3f);
            if (chat.bubbleText < 0) chat.bubbleText = 0;
            if (chat.iconFade > 1) chat.iconFade = 1;   // 구 3옵션 값 2 → 1 흡수
            if (chat.iconFade < 0) chat.iconFade = 0;
            graphics.presetId = Mathf.Clamp(graphics.presetId, 0, GraphicsSettings.CustomPresetId);
            graphics.frameLimit = Clamp01OrDefault(graphics.frameLimit, 0.3f);
            graphics.custom.Normalize();
            desktop.minSendInterval = Clamp01OrDefault(desktop.minSendInterval, 9f / 59f);
            profile.gender = Mathf.Clamp(profile.gender, 0, 2);
            misc.alertNotification = Mathf.Clamp(misc.alertNotification, 0, 2);
        }
    }
}
```

- [x] **Step 6: 테스트 실행 → 통과 확인** — 공통 명령. Expected: 신규 6개 포함 전부 PASS

- [x] **Step 7: 커밋**

```powershell
git add Assets/Scripts/ProjectLucia/Settings Assets/Tests/EditMode/Settings
git commit -m @'
feat(client): 설정 재구축 1 — AppSettings/GraphicsConfig 데이터 모델 + asmdef

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

※ Unity가 .meta를 생성하므로 커밋 전 `git status --porcelain -- Assets/Scripts/ProjectLucia/Settings Assets/Tests/EditMode/Settings` 로 .meta 포함 여부 확인, 함께 add.

---

### Task 2: IdleIntervalModel (대기 모션 min<max 제약 이관)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Settings/IdleIntervalModel.cs`
- Test: `Assets/Tests/EditMode/Settings/IdleIntervalModelTests.cs`

- [x] **Step 1: 실패 테스트 작성**

```csharp
using NUnit.Framework;
using ProjectLucia.Settings;

namespace ProjectLucia.Settings.Tests
{
    public class IdleIntervalModelTests
    {
        [Test]
        public void LoadFrom01_RestoresLegacyClampBehavior()
        {
            // 구 SideBarManager.Awake: min은 [1,59], max는 [min+1,60]로 클램프
            var m = new IdleIntervalModel();
            m.LoadFrom01(min01: 0f, max01: 0f);
            Assert.AreEqual(1, m.MinSec);
            Assert.AreEqual(2, m.MaxSec);   // max는 최소 min+1
        }

        [Test]
        public void SetMaxFrom01_ClampsAboveMin()
        {
            var m = new IdleIntervalModel();
            m.LoadFrom01(RangeMath.To01(5), RangeMath.To01(10));
            m.SetMaxFrom01(0f);             // 희망 1초 → min+1=6으로 클램프
            Assert.AreEqual(6, m.MaxSec);
            Assert.AreEqual(5, m.MinSec);
        }

        [Test]
        public void SetMinFrom01_ClampsBelowMax()
        {
            var m = new IdleIntervalModel();
            m.LoadFrom01(RangeMath.To01(5), RangeMath.To01(10));
            m.SetMinFrom01(1f);             // 희망 60초 → max-1=9로 클램프
            Assert.AreEqual(9, m.MinSec);
        }

        [Test]
        public void Roundtrip01_IsStable()
        {
            var m = new IdleIntervalModel();
            m.LoadFrom01(RangeMath.To01(7), RangeMath.To01(30));
            Assert.AreEqual(7, m.MinSec);
            Assert.AreEqual(30, m.MaxSec);
            var m2 = new IdleIntervalModel();
            m2.LoadFrom01(m.Min01, m.Max01);
            Assert.AreEqual(7, m2.MinSec);
            Assert.AreEqual(30, m2.MaxSec);
        }

        [Test]
        public void FixedSec_MapsSliderToSeconds()
        {
            Assert.AreEqual(1, IdleIntervalModel.FixedSecFrom01(0f));
            Assert.AreEqual(60, IdleIntervalModel.FixedSecFrom01(1f));
        }
    }
}
```

- [x] **Step 2: 테스트 실행 → 실패 확인** — Expected: `error CS0246` (IdleIntervalModel/RangeMath 없음)

- [x] **Step 3: 구현** — `Assets/Scripts/ProjectLucia/Settings/IdleIntervalModel.cs`

```csharp
using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>1~60초 범위 ↔ 0~1 슬라이더 변환 (구 SideBarManager Lerp 헬퍼 이관).</summary>
    public static class RangeMath
    {
        public const float IdleMinSec = 1f;
        public const float IdleMaxSec = 60f;
        public static float To01(float sec) => Mathf.InverseLerp(IdleMinSec, IdleMaxSec, sec);
        public static int ToSec(float t) => Mathf.RoundToInt(Mathf.Lerp(IdleMinSec, IdleMaxSec, t));
    }

    /// <summary>
    /// 대기 모션 랜덤 재생의 min&lt;max 제약 모델 — 구 SideBarManager의
    /// _idleMinSec/_idleMaxSec 내부 상태와 클램프 규칙을 그대로 이관.
    /// </summary>
    public sealed class IdleIntervalModel
    {
        public int MinSec { get; private set; } = 5;
        public int MaxSec { get; private set; } = 10;

        public float Min01 => RangeMath.To01(MinSec);
        public float Max01 => RangeMath.To01(MaxSec);

        /// <summary>저장된 0~1 값에서 복원. 구 Awake의 클램프 순서(min 먼저) 유지.</summary>
        public void LoadFrom01(float min01, float max01)
        {
            MinSec = Mathf.Clamp(RangeMath.ToSec(min01), (int)RangeMath.IdleMinSec, (int)RangeMath.IdleMaxSec - 1);
            MaxSec = Mathf.Clamp(RangeMath.ToSec(max01), MinSec + 1, (int)RangeMath.IdleMaxSec);
        }

        public void SetMaxFrom01(float t)
            => MaxSec = Mathf.Clamp(RangeMath.ToSec(t), MinSec + 1, (int)RangeMath.IdleMaxSec);

        public void SetMinFrom01(float t)
            => MinSec = Mathf.Clamp(RangeMath.ToSec(t), (int)RangeMath.IdleMinSec, MaxSec - 1);

        public static int FixedSecFrom01(float t) => RangeMath.ToSec(t);
    }
}
```

- [x] **Step 4: 테스트 실행 → 통과 확인**

- [x] **Step 5: 커밋** — `test(client): 설정 재구축 2 — IdleIntervalModel 순수 모델` (+ Co-Authored-By)

---

### Task 3: SettingsStore (JSON 파일 I/O)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Settings/SettingsStore.cs`
- Test: `Assets/Tests/EditMode/Settings/SettingsStoreTests.cs`

- [x] **Step 1: 실패 테스트 작성**

```csharp
using System.IO;
using NUnit.Framework;
using ProjectLucia.Settings;

namespace ProjectLucia.Settings.Tests
{
    public class SettingsStoreTests
    {
        string _dir;
        string PathOf(string name) => System.IO.Path.Combine(_dir, name);

        [SetUp]
        public void SetUp()
        {
            _dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "lucia-store-test-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void Load_MissingFile_ReturnsNull()
        {
            Assert.IsNull(SettingsStore.Load(PathOf("settings.json")));
        }

        [Test]
        public void SaveThenLoad_Roundtrips()
        {
            var path = PathOf("settings.json");
            var s = new AppSettings();
            s.profile.userName = "왕복";
            s.graphics.presetId = 6;
            SettingsStore.Save(path, s);
            var r = SettingsStore.Load(path);
            Assert.IsNotNull(r);
            Assert.AreEqual("왕복", r.profile.userName);
            Assert.AreEqual(6, r.graphics.presetId);
            Assert.IsFalse(File.Exists(path + ".tmp"), "임시 파일이 남으면 안 된다");
        }

        [Test]
        public void Save_OverwritesExisting()
        {
            var path = PathOf("settings.json");
            var s = new AppSettings();
            SettingsStore.Save(path, s);
            s.profile.userName = "두번째";
            SettingsStore.Save(path, s);
            Assert.AreEqual("두번째", SettingsStore.Load(path).profile.userName);
        }

        [Test]
        public void Load_CorruptJson_MovesToBakAndReturnsNull()
        {
            var path = PathOf("settings.json");
            File.WriteAllText(path, "{ this is not json !!!");
            Assert.IsNull(SettingsStore.Load(path));
            Assert.IsFalse(File.Exists(path), "손상 원본은 치워져야 한다");
            Assert.IsTrue(File.Exists(path + ".bak"), "손상 원본은 .bak으로 보존");
        }

        [Test]
        public void Load_EmptyFile_TreatedAsCorrupt()
        {
            var path = PathOf("settings.json");
            File.WriteAllText(path, "");
            Assert.IsNull(SettingsStore.Load(path));
            Assert.IsTrue(File.Exists(path + ".bak"));
        }

        [Test]
        public void Load_CorruptTwice_SecondBakOverwritesFirst()
        {
            var path = PathOf("settings.json");
            File.WriteAllText(path, "bad1");
            SettingsStore.Load(path);
            File.WriteAllText(path, "bad2");
            Assert.IsNull(SettingsStore.Load(path));
            Assert.AreEqual("bad2", File.ReadAllText(path + ".bak"));
        }
    }
}
```

- [x] **Step 2: 테스트 실행 → 실패 확인** — Expected: `error CS0246` (SettingsStore 없음)

- [x] **Step 3: 구현** — `Assets/Scripts/ProjectLucia/Settings/SettingsStore.cs`

```csharp
using System;
using System.IO;
using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>
    /// settings.json 파일 I/O. 저장은 임시 파일 경유(원자적) — 저장 중 크래시로
    /// 파일이 깨지지 않는다. 손상 파일은 .bak으로 보존하고 null을 돌려준다
    /// (호출부가 기본값/마이그레이션으로 재생성).
    /// </summary>
    public static class SettingsStore
    {
        public static AppSettings Load(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) throw new Exception("빈 파일");
                var s = JsonUtility.FromJson<AppSettings>(json);
                if (s == null) throw new Exception("역직렬화 결과 null");
                return s;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SettingsStore] settings.json 손상 → .bak 보존 후 재생성: {e.Message}");
                try
                {
                    var bak = path + ".bak";
                    if (File.Exists(bak)) File.Delete(bak);
                    File.Move(path, bak);
                }
                catch (Exception moveEx)
                {
                    Debug.LogWarning($"[SettingsStore] .bak 이동 실패: {moveEx.Message}");
                }
                return null;
            }
        }

        public static void Save(string path, AppSettings settings)
        {
            try
            {
                var json = JsonUtility.ToJson(settings, prettyPrint: true);
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch (Exception e)
            {
                // 저장 실패는 치명적이지 않다 — 메모리 값은 살아 있고 다음 저장에서 재시도.
                Debug.LogWarning($"[SettingsStore] 저장 실패({path}): {e.Message}");
            }
        }
    }
}
```

- [x] **Step 4: 테스트 실행 → 통과 확인**

- [x] **Step 5: 커밋** — `feat(client): 설정 재구축 3 — SettingsStore 원자적 JSON I/O` (+ Co-Authored-By)

---

### Task 4: LegacyMigration (PlayerPrefs → AppSettings 1회 변환)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Settings/LegacyMigration.cs`
- Create: `Assets/Scripts/ProjectLucia/Settings/PlayerPrefsSource.cs`
- Test: `Assets/Tests/EditMode/Settings/LegacyMigrationTests.cs`

- [x] **Step 1: 실패 테스트 작성** — 인메모리 페이크 소스로 검증

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using ProjectLucia.Settings;

namespace ProjectLucia.Settings.Tests
{
    class FakeLegacySource : ILegacySource
    {
        public readonly Dictionary<string, object> Data = new Dictionary<string, object>();
        public bool HasKey(string key) => Data.ContainsKey(key);
        public int GetInt(string key, int def) => Data.TryGetValue(key, out var v) && v is int i ? i : def;
        public float GetFloat(string key, float def) => Data.TryGetValue(key, out var v) && v is float f ? f : def;
        public string GetString(string key, string def) => Data.TryGetValue(key, out var v) && v is string s ? s : def;
        public void DeleteKey(string key) => Data.Remove(key);
    }

    public class LegacyMigrationTests
    {
        [Test]
        public void HasLegacyData_FalseOnEmpty_TrueWithMarkerKey()
        {
            Assert.IsFalse(LegacyMigration.HasLegacyData(new FakeLegacySource()));
            var src = new FakeLegacySource();
            src.Data["presetIndex"] = 2;
            Assert.IsTrue(LegacyMigration.HasLegacyData(src));
            var src2 = new FakeLegacySource();
            src2.Data["IsInputKeyboard"] = 1;
            Assert.IsTrue(LegacyMigration.HasLegacyData(src2));
        }

        [Test]
        public void Migrate_EmptySource_EqualsDefaults()
        {
            var m = LegacyMigration.Migrate(new FakeLegacySource());
            var d = new AppSettings();
            Assert.AreEqual(d.graphics.presetId, m.graphics.presetId);
            Assert.AreEqual(d.voice.callName, m.voice.callName);
            Assert.IsFalse(m.character.hasPosition);
            Assert.AreEqual(0f, m.character.scaleFactor);
        }

        [Test]
        public void Migrate_ReadsAllSections()
        {
            var src = new FakeLegacySource();
            src.Data["IsInputKeyboard"] = 0;
            src.Data["IsMouseChaser"] = 0;
            src.Data["IsTouchMotion"] = 0;
            src.Data["IsIdleMotion"] = 0;
            src.Data["IsIdleMotionRandom"] = 0;
            src.Data["IsThinkBalloon"] = 0;
            src.Data["IdleMotionRandomMax"] = 0.8f;
            src.Data["IdleMotionRandomMin"] = 0.2f;
            src.Data["IdleMotionFixed"] = 0.5f;
            src.Data["talkingFontSize"] = 0.7f;
            src.Data["BubbleTextValue"] = 1;
            src.Data["RealTalkPixel"] = "High";
            src.Data["MinSendInterval"] = 0.4f;
            src.Data["UserBirthDate"] = "1993-06-02";
            src.Data["UserGender"] = 1;
            src.Data["UserName"] = "멜리사";
            src.Data["presetIndex"] = 6;
            src.Data["FrameLimit"] = 0.9f;
            src.Data["DynamicResolution"] = 0;
            src.Data["RenderingPath"] = 2;
            src.Data["IconFade"] = 2;              // 구 3옵션 → Normalize로 1 흡수
            src.Data["antiIndex"] = 4;
            src.Data["Vsync"] = 0;
            src.Data["FXAAFastMode"] = 0;
            src.Data["FXAAAlphaKeep"] = 0;
            src.Data["JitterSpread"] = 0.3f;
            src.Data["StaionaryBlending"] = 0.4f;
            src.Data["MotionBlending"] = 0.5f;
            src.Data["Sharpness"] = 0.6f;
            src.Data["MsaaQuality"] = 2;
            src.Data["SmaaQuality"] = 0;
            src.Data["AnisotropicFiltering"] = 2;
            src.Data["MipMap"] = 3;
            src.Data["MicDevice"] = "USB Mic";
            src.Data["IsCallNow"] = 1;
            src.Data["CallName"] = "루시아";
            src.Data["IsDebug"] = 1;
            src.Data["IsCaptureVisible"] = 0;
            src.Data["IsEmotion"] = 1;
            src.Data["IsAlertNotification"] = 2;
            src.Data["StatusDockLeft"] = 1;
            src.Data["SetserverIP"] = "1.2.3.4";
            src.Data["SetserverPort"] = "5000";
            src.Data["IsLockingOn"] = 1;
            src.Data["IsBootingLocked"] = 1;
            src.Data["LockPasswordHash"] = "aGFzaA==";
            src.Data["LockPasswordSalt"] = "c2FsdA==";
            src.Data["Live2DScaleFactor"] = 2.5f;
            src.Data["Live2D_X"] = 1f;
            src.Data["Live2D_Y"] = 2f;
            src.Data["Live2D_Z"] = 3f;
            src.Data["Win_Setting_X"] = 100f;
            src.Data["Win_Setting_Y"] = 200f;
            src.Data["Win_Log_W"] = 640f;
            src.Data["Win_Log_H"] = 480f;

            var m = LegacyMigration.Migrate(src);

            Assert.IsFalse(m.chat.keyboardInput);
            Assert.IsFalse(m.character.lookTarget);
            Assert.IsFalse(m.character.touchMotion);
            Assert.IsFalse(m.character.idleMotion);
            Assert.IsFalse(m.character.idleMotionRandom);
            Assert.IsFalse(m.character.thinkBalloon);
            Assert.AreEqual(0.8f, m.character.idleRandomMax, 1e-5f);
            Assert.AreEqual(0.2f, m.character.idleRandomMin, 1e-5f);
            Assert.AreEqual(0.5f, m.character.idleFixed, 1e-5f);
            Assert.AreEqual(0.7f, m.chat.talkingFontSize, 1e-5f);
            Assert.AreEqual(1, m.chat.bubbleText);
            Assert.AreEqual("High", m.desktop.realTalkPixel);
            Assert.AreEqual(0.4f, m.desktop.minSendInterval, 1e-5f);
            Assert.AreEqual("1993-06-02", m.profile.birthDate);
            Assert.AreEqual(1, m.profile.gender);
            Assert.AreEqual("멜리사", m.profile.userName);
            Assert.AreEqual(6, m.graphics.presetId);
            Assert.AreEqual(0.9f, m.graphics.frameLimit, 1e-5f);
            Assert.IsFalse(m.graphics.custom.dynamicResolution);
            Assert.AreEqual(2, m.graphics.custom.renderingPath);
            Assert.AreEqual(1, m.chat.iconFade);        // Normalize 흡수 확인
            Assert.AreEqual(4, m.graphics.custom.antiMode);
            Assert.AreEqual(0, m.graphics.custom.vsync);
            Assert.IsFalse(m.graphics.custom.fxaaFastMode);
            Assert.IsFalse(m.graphics.custom.fxaaKeepAlpha);
            Assert.AreEqual(0.3f, m.graphics.custom.taaJitterSpread, 1e-5f);
            Assert.AreEqual(0.4f, m.graphics.custom.taaStationaryBlending, 1e-5f);
            Assert.AreEqual(0.5f, m.graphics.custom.taaMotionBlending, 1e-5f);
            Assert.AreEqual(0.6f, m.graphics.custom.taaSharpness, 1e-5f);
            Assert.AreEqual(2, m.graphics.custom.msaaQuality);
            Assert.AreEqual(0, m.graphics.custom.smaaQuality);
            Assert.AreEqual(2, m.graphics.custom.anisotropic);
            Assert.AreEqual(3, m.graphics.custom.mipmapLimit);
            Assert.AreEqual("USB Mic", m.voice.micDevice);
            Assert.IsTrue(m.voice.callNow);
            Assert.AreEqual("루시아", m.voice.callName);
            Assert.IsTrue(m.misc.debug);
            Assert.IsFalse(m.desktop.captureVisible);
            Assert.IsTrue(m.misc.emotion);
            Assert.AreEqual(2, m.misc.alertNotification);
            Assert.IsTrue(m.misc.statusDockLeft);
            Assert.AreEqual("1.2.3.4", m.server.ip);
            Assert.AreEqual("5000", m.server.port);
            Assert.IsTrue(m.locking.lockingOn);
            Assert.IsTrue(m.locking.bootingLocked);
            Assert.AreEqual("aGFzaA==", m.locking.pwHash);
            Assert.AreEqual("c2FsdA==", m.locking.pwSalt);
            Assert.AreEqual(2.5f, m.character.scaleFactor, 1e-5f);
            Assert.IsTrue(m.character.hasPosition);
            Assert.AreEqual(1f, m.character.posX);
            Assert.AreEqual(3f, m.character.posZ);
            var ws = m.Window("Win_Setting");
            Assert.IsTrue(ws.hasPos);
            Assert.AreEqual(100f, ws.x);
            Assert.IsFalse(ws.hasSize);
            var wl = m.Window("Win_Log");
            Assert.IsTrue(wl.hasSize);
            Assert.AreEqual(640f, wl.w);
            Assert.IsFalse(wl.hasPos);
        }

        [Test]
        public void Migrate_PositionRequiresAllThreeKeys()
        {
            var src = new FakeLegacySource();
            src.Data["Live2D_X"] = 1f;   // Y/Z 없음 → 미설정 취급
            var m = LegacyMigration.Migrate(src);
            Assert.IsFalse(m.character.hasPosition);
        }

        [Test]
        public void DeleteLegacyKeys_RemovesKnownAndDeadKeys_KeepsForeign()
        {
            var src = new FakeLegacySource();
            src.Data["presetIndex"] = 3;
            src.Data["IsWhisperModel"] = 1;        // 죽은 키
            src.Data["LockPassword"] = "3545";     // 평문 legacy — 삭제만
            src.Data["SetsqlPassword"] = "secret"; // 죽은 키
            src.Data["Live2DSizeValue"] = 1f;      // 구 가산식 스케일 — 삭제만
            src.Data["Reporter_show"] = 1;         // ThirdParty — 보존
            LegacyMigration.DeleteLegacyKeys(src);
            Assert.IsFalse(src.HasKey("presetIndex"));
            Assert.IsFalse(src.HasKey("IsWhisperModel"));
            Assert.IsFalse(src.HasKey("LockPassword"));
            Assert.IsFalse(src.HasKey("SetsqlPassword"));
            Assert.IsFalse(src.HasKey("Live2DSizeValue"));
            Assert.IsTrue(src.HasKey("Reporter_show"), "ThirdParty 키는 보존");
        }
    }
}
```

- [x] **Step 2: 테스트 실행 → 실패 확인** — Expected: `error CS0246` (ILegacySource 없음)

- [x] **Step 3: 구현** — `Assets/Scripts/ProjectLucia/Settings/LegacyMigration.cs`

```csharp
using System.Collections.Generic;

namespace ProjectLucia.Settings
{
    /// <summary>PlayerPrefs 추상화 — 마이그레이션을 인메모리로 테스트하기 위한 이음새.</summary>
    public interface ILegacySource
    {
        bool HasKey(string key);
        int GetInt(string key, int def);
        float GetFloat(string key, float def);
        string GetString(string key, string def);
        void DeleteKey(string key);
    }

    /// <summary>
    /// 구 PlayerPrefs 키 전체 → AppSettings 1회 변환. 키 목록·기본값은
    /// 구 SaveController.GetPlayerPref + 산재 사용처(스펙 6절 표)에서 그대로 옮겼다.
    /// settings.json 생성 후 DeleteLegacyKeys로 1차 키를 정리한다(Reporter_* 제외).
    /// </summary>
    public static class LegacyMigration
    {
        // 창 레이아웃 prefix — UiRuntimeBootstrap이 주입하는 값과 일치해야 한다.
        // (구현 시 `grep PrefsKeyPrefix` 로 실제 주입 값 전수 확인 후 필요하면 추가)
        static readonly string[] WindowPrefixes = { "Win_Setting", "Win_Log" };

        public static bool HasLegacyData(ILegacySource src)
            => src.HasKey("presetIndex") || src.HasKey("IsInputKeyboard");

        public static AppSettings Migrate(ILegacySource src)
        {
            var s = new AppSettings();

            bool B(string key, bool def) => src.GetInt(key, def ? 1 : 0) == 1;

            // Character
            s.character.touchMotion      = B("IsTouchMotion", true);
            s.character.idleMotion       = B("IsIdleMotion", true);
            s.character.idleMotionRandom = B("IsIdleMotionRandom", true);
            s.character.idleRandomMax    = src.GetFloat("IdleMotionRandomMax", 0f);
            s.character.idleRandomMin    = src.GetFloat("IdleMotionRandomMin", 0f);
            s.character.idleFixed        = src.GetFloat("IdleMotionFixed", 0f);
            s.character.lookTarget       = B("IsMouseChaser", true);
            s.character.thinkBalloon     = B("IsThinkBalloon", true);
            s.character.scaleFactor      = src.GetFloat("Live2DScaleFactor", 0f);
            if (src.HasKey("Live2D_X") && src.HasKey("Live2D_Y") && src.HasKey("Live2D_Z"))
            {
                s.character.hasPosition = true;
                s.character.posX = src.GetFloat("Live2D_X", 0f);
                s.character.posY = src.GetFloat("Live2D_Y", 0f);
                s.character.posZ = src.GetFloat("Live2D_Z", 0f);
            }

            // Chat
            s.chat.keyboardInput   = B("IsInputKeyboard", true);
            s.chat.talkingFontSize = src.GetFloat("talkingFontSize", 0.3f);
            s.chat.bubbleText      = src.GetInt("BubbleTextValue", 2);
            s.chat.iconFade        = src.GetInt("IconFade", 1);

            // Graphics
            s.graphics.presetId   = src.GetInt("presetIndex", 3);
            s.graphics.frameLimit = src.GetFloat("FrameLimit", 0.3f);
            var c = s.graphics.custom;
            c.antiMode              = src.GetInt("antiIndex", 0);
            c.vsync                 = src.GetInt("Vsync", 1);
            c.fxaaFastMode          = B("FXAAFastMode", true);
            c.fxaaKeepAlpha         = B("FXAAAlphaKeep", true);
            c.taaJitterSpread       = src.GetFloat("JitterSpread", 1f);
            c.taaStationaryBlending = src.GetFloat("StaionaryBlending", 1f);
            c.taaMotionBlending     = src.GetFloat("MotionBlending", 1f);
            c.taaSharpness          = src.GetFloat("Sharpness", 1f);
            c.msaaQuality           = src.GetInt("MsaaQuality", 1);
            c.smaaQuality           = src.GetInt("SmaaQuality", 1);
            c.anisotropic           = src.GetInt("AnisotropicFiltering", 1);
            c.mipmapLimit           = src.GetInt("MipMap", 1);
            c.dynamicResolution     = B("DynamicResolution", true);
            c.renderingPath         = src.GetInt("RenderingPath", 1);
            // 구 저장엔 커스텀 qualityLevel 개념이 없었다 — 기본값 유지

            // Server / Voice / Desktop / Profile
            s.server.ip   = src.GetString("SetserverIP", "");
            s.server.port = src.GetString("SetserverPort", "");
            s.voice.micDevice = src.GetString("MicDevice", "default");
            s.voice.callNow   = B("IsCallNow", false);
            s.voice.callName  = src.GetString("CallName", "루시아 발렌타인");
            s.desktop.minSendInterval = src.GetFloat("MinSendInterval", 9f / 59f);
            s.desktop.realTalkPixel   = src.GetString("RealTalkPixel", "Low");
            s.desktop.captureVisible  = B("IsCaptureVisible", true);
            s.profile.userName  = src.GetString("UserName", "");
            s.profile.birthDate = src.GetString("UserBirthDate", "2000-01-01");
            s.profile.gender    = src.GetInt("UserGender", 0);

            // Lock
            s.locking.lockingOn     = B("IsLockingOn", false);
            s.locking.bootingLocked = B("IsBootingLocked", false);
            s.locking.pwHash = src.GetString("LockPasswordHash", "");
            s.locking.pwSalt = src.GetString("LockPasswordSalt", "");

            // Misc
            s.misc.debug             = B("IsDebug", false);
            s.misc.emotion           = B("IsEmotion", false);
            s.misc.alertNotification = src.GetInt("IsAlertNotification", 0);
            s.misc.statusDockLeft    = B("StatusDockLeft", false);

            // Windows (창별 위치·크기 — 있는 것만)
            foreach (var prefix in WindowPrefixes)
            {
                bool hasPos  = src.HasKey(prefix + "_X") && src.HasKey(prefix + "_Y");
                bool hasSize = src.HasKey(prefix + "_W") && src.HasKey(prefix + "_H");
                if (!hasPos && !hasSize) continue;
                var w = s.Window(prefix);
                if (hasPos)  { w.hasPos = true;  w.x = src.GetFloat(prefix + "_X", 0f); w.y = src.GetFloat(prefix + "_Y", 0f); }
                if (hasSize) { w.hasSize = true; w.w = src.GetFloat(prefix + "_W", 0f); w.h = src.GetFloat(prefix + "_H", 0f); }
            }

            s.Normalize();
            return s;
        }

        /// <summary>1차 코드의 알려진 키 전부 + 죽은 키 삭제. Reporter_* 등 외부 키는 손대지 않는다.</summary>
        public static void DeleteLegacyKeys(ILegacySource src)
        {
            var keys = new List<string>
            {
                // 설정 탭 계열 (구 SaveController)
                "IsInputKeyboard", "IsMouseChaser", "IsTouchMotion", "IsIdleMotion",
                "IsIdleMotionRandom", "IsThinkBalloon", "IdleMotionRandomMax",
                "IdleMotionRandomMin", "IdleMotionFixed", "talkingFontSize",
                "BubbleTextValue", "RealTalkPixel", "MinSendInterval",
                "UserBirthDate", "UserGender", "UserName",
                "presetIndex", "FrameLimit", "DynamicResolution", "RenderingPath",
                "IconFade", "antiIndex", "Vsync", "FXAAFastMode", "FXAAAlphaKeep",
                "JitterSpread", "StaionaryBlending", "MotionBlending", "Sharpness",
                "MsaaQuality", "SmaaQuality", "AnisotropicFiltering", "MipMap",
                "MicDevice", "IsCallNow", "CallName",
                "IsDebug", "IsCaptureVisible", "IsEmotion", "IsAlertNotification",
                "StatusDockLeft", "SetserverIP", "SetserverPort",
                // 산재 계열
                "IsLockingOn", "IsBootingLocked", "LockPasswordHash", "LockPasswordSalt",
                "Live2DScaleFactor", "Live2D_X", "Live2D_Y", "Live2D_Z",
                // 죽은 키 (값을 읽지 않고 삭제만 — 구 DeleteKey 대상 일체)
                "ChangeThreshold", "StabilityDuration", "CheckInterval",
                "IsWhisperModel", "WhisperQuantization", "SimilarityThreshold",
                "defaultModel", "SavedGPUName",
                "SetMySqlIP", "SetdatabaseName", "SetsqlUserName", "SetsqlPassword", "SetsqlPort",
                "Live2DSizeValue", "LockPassword",
            };
            foreach (var prefix in WindowPrefixes)
            {
                keys.Add(prefix + "_X"); keys.Add(prefix + "_Y");
                keys.Add(prefix + "_W"); keys.Add(prefix + "_H");
            }
            foreach (var k in keys) src.DeleteKey(k);
        }
    }
}
```

- [x] **Step 4: PlayerPrefsSource 구현** — `Assets/Scripts/ProjectLucia/Settings/PlayerPrefsSource.cs`

```csharp
using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>ILegacySource의 실제 PlayerPrefs 구현 (마이그레이션 전용).</summary>
    public sealed class PlayerPrefsSource : ILegacySource
    {
        public bool HasKey(string key) => PlayerPrefs.HasKey(key);
        public int GetInt(string key, int def) => PlayerPrefs.GetInt(key, def);
        public float GetFloat(string key, float def) => PlayerPrefs.GetFloat(key, def);
        public string GetString(string key, string def) => PlayerPrefs.GetString(key, def);
        public void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
    }
}
```

- [x] **Step 5: 실주입 prefix 전수 확인** — `grep -rn "PrefsKeyPrefix" Assets/Scripts/ProjectLucia` 실행. `UiRuntimeBootstrap`(또는 설치기)에서 주입하는 문자열이 `Win_Setting`, `Win_Log` 외에 더 있으면 `WindowPrefixes` 배열과 테스트에 추가.

- [x] **Step 6: 테스트 실행 → 통과 확인**

- [x] **Step 7: 커밋** — `feat(client): 설정 재구축 4 — PlayerPrefs 1회 마이그레이션 매핑` (+ Co-Authored-By)

---

### Task 5: SettingsPaths + SettingsService (Current/Draft/커밋/취소)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Settings/SettingsPaths.cs`
- Create: `Assets/Scripts/ProjectLucia/Settings/SettingsService.cs`
- Test: `Assets/Tests/EditMode/Settings/SettingsServiceTests.cs`

- [x] **Step 1: 실패 테스트 작성**

```csharp
using System.IO;
using NUnit.Framework;
using ProjectLucia.Settings;

namespace ProjectLucia.Settings.Tests
{
    public class SettingsServiceTests
    {
        string _dir;
        string _path;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(),
                "lucia-svc-test-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _path = Path.Combine(_dir, "settings.json");
            SettingsService.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            SettingsService.ResetForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void Init_NoFileNoLegacy_CreatesDefaultsAndSavesFile()
        {
            SettingsService.Init(_path, legacy: null);
            Assert.IsNotNull(SettingsService.Current);
            Assert.AreEqual(3, SettingsService.Current.graphics.presetId);
            Assert.IsTrue(File.Exists(_path), "기본값으로 파일을 즉시 생성");
        }

        [Test]
        public void Init_WithLegacy_MigratesAndDeletesLegacyKeys()
        {
            var legacy = new FakeLegacySource();
            legacy.Data["presetIndex"] = 5;
            legacy.Data["UserName"] = "이관";
            SettingsService.Init(_path, legacy);
            Assert.AreEqual(5, SettingsService.Current.graphics.presetId);
            Assert.AreEqual("이관", SettingsService.Current.profile.userName);
            Assert.IsFalse(legacy.HasKey("presetIndex"), "마이그레이션 후 1차 키 삭제");
            Assert.IsTrue(File.Exists(_path));
        }

        [Test]
        public void Init_ExistingFile_LoadsAndIgnoresLegacy()
        {
            var pre = new AppSettings();
            pre.profile.userName = "파일우선";
            SettingsStore.Save(_path, pre);
            var legacy = new FakeLegacySource();
            legacy.Data["UserName"] = "레거시";
            SettingsService.Init(_path, legacy);
            Assert.AreEqual("파일우선", SettingsService.Current.profile.userName);
            Assert.IsTrue(legacy.HasKey("UserName"), "파일이 있으면 레거시는 건드리지 않는다");
        }

        [Test]
        public void Draft_CommitPersists_CancelDiscards()
        {
            SettingsService.Init(_path, null);
            var draft = SettingsService.BeginDraft();
            Assert.AreNotSame(SettingsService.Current, draft, "딥카피여야 한다");
            draft.profile.userName = "드래프트";
            Assert.AreEqual("", SettingsService.Current.profile.userName, "커밋 전 Current 불변");

            SettingsService.CommitDraft();
            Assert.AreEqual("드래프트", SettingsService.Current.profile.userName);
            Assert.IsNull(SettingsService.Draft);
            Assert.AreEqual("드래프트", SettingsStore.Load(_path).profile.userName, "커밋은 즉시 저장");

            var d2 = SettingsService.BeginDraft();
            d2.profile.userName = "버릴값";
            SettingsService.CancelDraft();
            Assert.IsNull(SettingsService.Draft);
            Assert.AreEqual("드래프트", SettingsService.Current.profile.userName);
        }

        [Test]
        public void Draft_DeepCopy_NestedGraphicsIndependent()
        {
            SettingsService.Init(_path, null);
            var draft = SettingsService.BeginDraft();
            draft.graphics.custom.antiMode = 4;
            draft.windows.Add(new WindowRect { id = "Win_Log", hasPos = true, x = 1f });
            Assert.AreEqual(0, SettingsService.Current.graphics.custom.antiMode);
            Assert.AreEqual(0, SettingsService.Current.windows.Count);
        }

        [Test]
        public void Active_ReturnsDraftWhileEditing_ElseCurrent()
        {
            SettingsService.Init(_path, null);
            Assert.AreSame(SettingsService.Current, SettingsService.Active);
            var draft = SettingsService.BeginDraft();
            Assert.AreSame(draft, SettingsService.Active);
            SettingsService.CancelDraft();
            Assert.AreSame(SettingsService.Current, SettingsService.Active);
        }

        [Test]
        public void ResetToDefaults_ReplacesCurrentAndSaves()
        {
            SettingsService.Init(_path, null);
            SettingsService.Current.profile.userName = "지워질값";
            SettingsService.Save();
            SettingsService.ResetToDefaults();
            Assert.AreEqual("", SettingsService.Current.profile.userName);
            Assert.AreEqual("", SettingsStore.Load(_path).profile.userName);
        }
    }
}
```

- [x] **Step 2: 테스트 실행 → 실패 확인** — Expected: `error CS0246` (SettingsService 없음)

- [x] **Step 3: SettingsPaths 구현** — `Assets/Scripts/ProjectLucia/Settings/SettingsPaths.cs`

```csharp
using System;
using System.IO;
using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>
    /// settings.json 위치 결정. 1순위: 실행 파일 옆(포터블 배포 —
    /// 플레이어에서 dataPath 부모 = exe 폴더, 에디터에서 = 프로젝트 루트).
    /// 쓰기 불가면 persistentDataPath 폴백. 부팅 시 1회 판정.
    /// </summary>
    public static class SettingsPaths
    {
        public const string FileName = "settings.json";

        public static string ResolveDefault()
        {
            var portableDir = Directory.GetParent(Application.dataPath)?.FullName;
            if (portableDir != null && CanWrite(portableDir))
                return Path.Combine(portableDir, FileName);
            return Path.Combine(Application.persistentDataPath, FileName);
        }

        static bool CanWrite(string dir)
        {
            try
            {
                var probe = Path.Combine(dir, ".lucia-write-probe");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch (Exception) { return false; }
        }
    }
}
```

- [x] **Step 4: SettingsService 구현** — `Assets/Scripts/ProjectLucia/Settings/SettingsService.cs`

```csharp
using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>
    /// 설정의 런타임 보관소. Current = 확정값(부팅 로드), Draft = 설정창 편집 사본.
    /// 커밋 = Current 교체 + 즉시 저장. 취소 = Draft 폐기.
    /// EnsureInitialized는 Awake 순서에 안전한 지연 초기화(멱등).
    /// </summary>
    public static class SettingsService
    {
        public static AppSettings Current { get; private set; }
        public static AppSettings Draft { get; private set; }
        public static string FilePath { get; private set; }
        public static AppSettings Active => Draft ?? Current;
        public static bool Initialized => Current != null;

        /// <summary>실사용 진입점 — 경로·레거시 소스를 기본값으로 1회 초기화.</summary>
        public static void EnsureInitialized()
        {
            if (Initialized) return;
            Init(SettingsPaths.ResolveDefault(), new PlayerPrefsSource());
        }

        public static void Init(string filePath, ILegacySource legacy)
        {
            FilePath = filePath;
            var loaded = SettingsStore.Load(filePath);
            if (loaded == null)
            {
                if (legacy != null && LegacyMigration.HasLegacyData(legacy))
                {
                    loaded = LegacyMigration.Migrate(legacy);
                    LegacyMigration.DeleteLegacyKeys(legacy);
                    Debug.Log("[SettingsService] PlayerPrefs → settings.json 마이그레이션 완료");
                }
                else
                {
                    loaded = new AppSettings();
                }
                SettingsStore.Save(filePath, loaded);
            }
            loaded.Normalize();
            Current = loaded;
            Draft = null;
        }

        public static void Save() => SettingsStore.Save(FilePath, Current);

        public static AppSettings Clone(AppSettings s)
            => JsonUtility.FromJson<AppSettings>(JsonUtility.ToJson(s));

        public static AppSettings BeginDraft()
        {
            Draft = Clone(Current);
            return Draft;
        }

        public static void CommitDraft()
        {
            if (Draft == null) return;
            Current = Draft;
            Draft = null;
            Save();
        }

        public static void CancelDraft() => Draft = null;

        /// <summary>설정 초기화(구 ResetSettings의 DeleteAll 대체) — 기본값 교체 + 저장.</summary>
        public static void ResetToDefaults()
        {
            Current = new AppSettings();
            Draft = null;
            Save();
        }

        /// <summary>테스트 전용 — 정적 상태 초기화.</summary>
        public static void ResetForTests()
        {
            Current = null;
            Draft = null;
            FilePath = null;
        }
    }
}
```

- [x] **Step 5: 테스트 실행 → 통과 확인**

- [x] **Step 6: 커밋** — `feat(client): 설정 재구축 5 — SettingsService Draft 커밋/취소 + 경로 결정` (+ Co-Authored-By)

> **[실행 중 정정 — 2026-08-14, 커밋 122d07d9]** 위 Step 4의 Init 코드는 마이그레이션 분기에서
> `DeleteLegacyKeys`를 `Save`보다 먼저 호출하는 결함이 있었다(Save가 조용히 실패하면 다음 부팅에
> settings.json도 레거시 키도 없어 데이터 영구 소실). 실구현은 `Save` 후
> `File.Exists(filePath)` 확인이 참일 때만 `DeleteLegacyKeys`를 호출하도록 수정됐고, 회귀 테스트
> `Init_MigrationSaveFails_KeepsLegacyKeys`가 추가됐다(SettingsServiceTests 8종). 이후 태스크는
> 실코드 기준으로 진행할 것.

---

### Task 6: Binding 코어 (IValueWidget / Binding / BindingSet)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Settings/Binding.cs`
- Test: `Assets/Tests/EditMode/Settings/BindingTests.cs`

- [x] **Step 1: 실패 테스트 작성**

```csharp
using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectLucia.Settings;

namespace ProjectLucia.Settings.Tests
{
    class FakeWidget<T> : IValueWidget<T>
    {
        public T Value { get; private set; }
        public readonly List<T> SilentSets = new List<T>();
        public event Action<T> Changed;
        public void SetSilently(T value) { Value = value; SilentSets.Add(value); }
        public void SimulateUserChange(T value) { Value = value; Changed?.Invoke(value); }
    }

    public class BindingTests
    {
        [Test]
        public void LoadFromSource_PushesValueSilently_AndRunsOnChanged()
        {
            int source = 3;
            int previewed = -1;
            var w = new FakeWidget<int>();
            var set = new BindingSet();
            set.Add(w, () => source, v => source = v, v => previewed = v);
            set.LoadAll();
            Assert.AreEqual(3, w.Value);
            Assert.AreEqual(1, w.SilentSets.Count, "로드는 notify 없이(SetSilently)");
            Assert.AreEqual(3, previewed, "로드 시에도 미리보기 훅 실행(부팅/취소 재적용 경로)");
        }

        [Test]
        public void UserChange_WritesSource_AndRunsOnChanged()
        {
            bool source = false;
            bool previewed = false;
            var w = new FakeWidget<bool>();
            var set = new BindingSet();
            set.Add(w, () => source, v => source = v, v => previewed = v);
            w.SimulateUserChange(true);
            Assert.IsTrue(source, "위젯 변경 → set 호출");
            Assert.IsTrue(previewed);
            Assert.AreEqual(0, w.SilentSets.Count, "사용자 변경 경로에서 위젯을 되쓰지 않는다(루프 방지)");
        }

        [Test]
        public void OnChangedIsOptional()
        {
            float source = 0.5f;
            var w = new FakeWidget<float>();
            new BindingSet().Add(w, () => source, v => source = v);
            Assert.DoesNotThrow(() => w.SimulateUserChange(0.7f));
            Assert.AreEqual(0.7f, source);
        }

        [Test]
        public void LoadAll_RunsAllBindingsInRegistrationOrder()
        {
            var order = new List<string>();
            var wa = new FakeWidget<int>();
            var wb = new FakeWidget<int>();
            var set = new BindingSet();
            set.Add(wa, () => 1, _ => { }, _ => order.Add("a"));
            set.Add(wb, () => 2, _ => { }, _ => order.Add("b"));
            set.LoadAll();
            CollectionAssert.AreEqual(new[] { "a", "b" }, order);
        }
    }
}
```

- [x] **Step 2: 테스트 실행 → 실패 확인** — Expected: `error CS0246` (IValueWidget 없음)

- [x] **Step 3: 구현** — `Assets/Scripts/ProjectLucia/Settings/Binding.cs`

```csharp
using System;
using System.Collections.Generic;

namespace ProjectLucia.Settings
{
    /// <summary>UI 위젯 추상화 — Unity 위젯 어댑터(Assembly-CSharp)와 테스트 페이크가 구현.</summary>
    public interface IValueWidget<T>
    {
        T Value { get; }
        void SetSilently(T value);      // notify 없이 값 반영 (SetValueWithoutNotify)
        event Action<T> Changed;        // 사용자 조작 시에만 발화
    }

    /// <summary>
    /// 위젯 1개 = 설정 필드 1개. 로드(소스→위젯, 조용히)와 사용자 변경(위젯→소스)의
    /// 양방향 규칙을 한 곳에 고정한다. onChanged는 미리보기 부수효과(양방향 공통).
    /// </summary>
    public sealed class Binding<T>
    {
        readonly IValueWidget<T> _widget;
        readonly Func<T> _get;
        readonly Action<T> _set;
        readonly Action<T> _onChanged;

        public Binding(IValueWidget<T> widget, Func<T> get, Action<T> set, Action<T> onChanged = null)
        {
            _widget = widget;
            _get = get;
            _set = set;
            _onChanged = onChanged;
            widget.Changed += OnWidgetChanged;
        }

        public void LoadFromSource()
        {
            var v = _get();
            _widget.SetSilently(v);
            _onChanged?.Invoke(v);
        }

        void OnWidgetChanged(T v)
        {
            _set(v);
            _onChanged?.Invoke(v);
        }
    }

    /// <summary>바인딩 묶음 — 설정창 열기/부팅/취소 시 LoadAll 한 번으로 전체 동기화.</summary>
    public sealed class BindingSet
    {
        readonly List<Action> _loaders = new List<Action>();

        public Binding<T> Add<T>(IValueWidget<T> widget, Func<T> get, Action<T> set, Action<T> onChanged = null)
        {
            var b = new Binding<T>(widget, get, set, onChanged);
            _loaders.Add(b.LoadFromSource);
            return b;
        }

        public void LoadAll()
        {
            foreach (var load in _loaders) load();
        }
    }
}
```

- [x] **Step 4: 테스트 실행 → 통과 확인** — Stage 1 전체(신규 테스트 + 기존 205개) PASS 확인

- [x] **Step 5: 커밋** — `feat(client): 설정 재구축 6 — 선언적 바인딩 코어 (Stage 1 완료)` (+ Co-Authored-By)

---

# Stage 2: 그래픽 (Task 7~9)

### Task 7: GraphicsRules (순수 판정)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Settings/GraphicsRules.cs`
- Test: `Assets/Tests/EditMode/Settings/GraphicsRulesTests.cs`

- [x] **Step 1: 실패 테스트 작성**

```csharp
using NUnit.Framework;
using ProjectLucia.Settings;

namespace ProjectLucia.Settings.Tests
{
    public class GraphicsRulesTests
    {
        [Test]
        public void MsaaSamples_MapsDropdownIndex()
        {
            Assert.AreEqual(2, GraphicsRules.MsaaSamples(0));
            Assert.AreEqual(4, GraphicsRules.MsaaSamples(1));
            Assert.AreEqual(8, GraphicsRules.MsaaSamples(2));
            Assert.AreEqual(0, GraphicsRules.MsaaSamples(-1), "범위 밖 → 0 (구 SetMsaaQuality 규칙)");
            Assert.AreEqual(0, GraphicsRules.MsaaSamples(3));
        }

        [Test]
        public void EngineMsaa_OnlyWhenMsaaMode()
        {
            var c = new GraphicsConfig { antiMode = 4, msaaQuality = 1 };
            Assert.AreEqual(4, GraphicsRules.EngineMsaa(c));
            c.antiMode = 1; // FXAA
            Assert.AreEqual(0, GraphicsRules.EngineMsaa(c), "MSAA 외 모드는 엔진 AA 끔");
        }

        [Test]
        public void PostProcessAaMode_MsaaMapsToNone()
        {
            // PostProcessLayer.Antialiasing: 0 None, 1 FXAA, 2 SMAA, 3 TAA — antiMode 0~3과 동일 배열
            Assert.AreEqual(0, GraphicsRules.PostProcessAaMode(new GraphicsConfig { antiMode = 0 }));
            Assert.AreEqual(1, GraphicsRules.PostProcessAaMode(new GraphicsConfig { antiMode = 1 }));
            Assert.AreEqual(3, GraphicsRules.PostProcessAaMode(new GraphicsConfig { antiMode = 3 }));
            Assert.AreEqual(0, GraphicsRules.PostProcessAaMode(new GraphicsConfig { antiMode = 4 }), "MSAA면 PPAA 없음");
        }

        [Test]
        public void TargetFps_MapsSlider30To300()
        {
            Assert.AreEqual(30, GraphicsRules.TargetFps(0f));
            Assert.AreEqual(300, GraphicsRules.TargetFps(1f));
            Assert.AreEqual(111, GraphicsRules.TargetFps(0.3f)); // Lerp(30,300,0.3)=111
        }

        [Test]
        public void FrameLimitActive_OnlyWithoutVsync()
        {
            Assert.IsTrue(GraphicsRules.FrameLimitActive(0));
            Assert.IsFalse(GraphicsRules.FrameLimitActive(1));
            Assert.IsFalse(GraphicsRules.FrameLimitActive(2));
        }
    }
}
```

- [x] **Step 2: 테스트 실행 → 실패 확인** — Expected: `error CS0246` (GraphicsRules 없음)

- [x] **Step 3: 구현** — `Assets/Scripts/ProjectLucia/Settings/GraphicsRules.cs`

```csharp
using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>
    /// 그래픽 상호배타 규칙의 순수 판정 — GraphicsApplier(Unity 결합부)가 사용.
    /// MSAA↔포스트프로세스 AA, VSync↔프레임 제한.
    /// </summary>
    public static class GraphicsRules
    {
        public const int AntiModeMsaa = 4;   // 구 AntiListEnum.MSAA
        static readonly int[] MsaaSampleMap = { 2, 4, 8 };

        public static int MsaaSamples(int msaaQualityIndex)
            => msaaQualityIndex >= 0 && msaaQualityIndex < MsaaSampleMap.Length
                ? MsaaSampleMap[msaaQualityIndex] : 0;

        public static bool IsMsaa(int antiMode) => antiMode == AntiModeMsaa;

        /// <summary>QualitySettings.antiAliasing에 넣을 값.</summary>
        public static int EngineMsaa(GraphicsConfig c)
            => IsMsaa(c.antiMode) ? MsaaSamples(c.msaaQuality) : 0;

        /// <summary>PostProcessLayer.Antialiasing에 넣을 값 (antiMode 0~3과 동일 배열).</summary>
        public static int PostProcessAaMode(GraphicsConfig c)
            => IsMsaa(c.antiMode) ? 0 : c.antiMode;

        public static int TargetFps(float t)
            => Mathf.RoundToInt(Mathf.Lerp(30f, 300f, Mathf.Clamp01(t)));

        public static bool FrameLimitActive(int vsync) => vsync == 0;
    }
}
```

- [x] **Step 4: 테스트 실행 → 통과 확인**

- [x] **Step 5: 커밋** — `feat(client): 설정 재구축 7 — GraphicsRules 순수 판정` (+ Co-Authored-By)

---

### Task 8: 프리셋 ScriptableObject + 라이브러리 + 에셋 시더

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Settings/GraphicsPresetAsset.cs`
- Create: `Assets/Scripts/ProjectLucia/Settings/GraphicsPresetLibrary.cs`
- Create: `Assets/Scripts/ProjectLucia/Editor/GraphicsPresetSeeder.cs`
- Create(생성물): `Assets/Resources/GraphicsPresets/*.asset` ×6, `Assets/Resources/GraphicsPresetLibrary.asset`

- [x] **Step 1: GraphicsPresetAsset 구현**

```csharp
using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>그래픽 프리셋 1개 = 에셋 1개. 값 수정은 인스펙터에서(코드 빌드 불필요).</summary>
    [CreateAssetMenu(fileName = "GraphicsPreset", menuName = "ProjectLucia/Graphics Preset")]
    public class GraphicsPresetAsset : ScriptableObject
    {
        [Tooltip("설정 드롭다운에 보이는 이름")]
        public string displayName;
        public GraphicsConfig config = new GraphicsConfig();
    }
}
```

- [x] **Step 2: GraphicsPresetLibrary 구현**

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>
    /// 프리셋 에셋 목록(인덱스 = presetId 0~5). Resources.Load로 접근해 씬 수정 없이 쓴다.
    /// </summary>
    [CreateAssetMenu(fileName = "GraphicsPresetLibrary", menuName = "ProjectLucia/Graphics Preset Library")]
    public class GraphicsPresetLibrary : ScriptableObject
    {
        public const string ResourcesPath = "GraphicsPresetLibrary";
        public List<GraphicsPresetAsset> presets = new List<GraphicsPresetAsset>();

        static GraphicsPresetLibrary _cached;
        public static GraphicsPresetLibrary LoadDefault()
        {
            if (_cached == null) _cached = Resources.Load<GraphicsPresetLibrary>(ResourcesPath);
            return _cached;
        }

        /// <summary>presetId(0~5)의 config. 범위 밖·미설정이면 null.</summary>
        public GraphicsConfig ConfigOf(int presetId)
        {
            if (presetId < 0 || presetId >= presets.Count) return null;
            var asset = presets[presetId];
            return asset != null ? asset.config : null;
        }
    }
}
```

- [x] **Step 3: 에디터 시더 구현** — `Assets/Scripts/ProjectLucia/Editor/GraphicsPresetSeeder.cs`

현 하드코딩 값을 에셋 초기값으로 이관한다(동작 보존). 구 로직: 프리셋 선택 시 `QualitySettings.SetQualityLevel(idx)` 후 vSync/이방성/밉맵은 품질 레벨 값을 읽어 UI에 반영, AA·동적해상도·렌더링경로는 `SaveController.OnGraphic`의 switch가 덮어썼다. 시더는 에디터에서 레벨별로 SetQualityLevel 후 실측값을 읽고, switch의 하드코딩 값을 겹쳐 굽는다.

```csharp
using System.IO;
using UnityEditor;
using UnityEngine;
using ProjectLucia.Settings;

namespace ProjectLucia.EditorTools
{
    /// <summary>
    /// 그래픽 프리셋 에셋 6종 + 라이브러리 1회 생성기.
    /// 값 출처: Unity 품질 레벨 실측(vsync/이방성/밉맵) + 구 SaveController.OnGraphic
    /// switch의 하드코딩(AA/동적해상도/렌더링경로). 이후 조정은 인스펙터에서.
    /// </summary>
    public static class GraphicsPresetSeeder
    {
        const string Dir = "Assets/Resources/GraphicsPresets";
        const string LibraryPath = "Assets/Resources/GraphicsPresetLibrary.asset";

        // 인덱스 = 구 PresetListEnum(VeryLow=0 .. Ultra=5)
        static readonly string[] Names = { "VeryLow", "Low", "Medium", "High", "VeryHigh", "Ultra" };

        [MenuItem("ProjectLucia/Settings/Seed Graphics Presets")]
        public static void Seed()
        {
            Directory.CreateDirectory(Dir);
            Directory.CreateDirectory("Assets/Resources");

            int originalLevel = QualitySettings.GetQualityLevel();
            var library = AssetDatabase.LoadAssetAtPath<GraphicsPresetLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<GraphicsPresetLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.presets.Clear();

            for (int level = 0; level < Names.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, false);
                var c = new GraphicsConfig
                {
                    qualityLevel = level,
                    // 품질 레벨 실측값 (구: 레벨 전환 후 UI가 읽어가던 값)
                    vsync = QualitySettings.vSyncCount,
                    anisotropic = (int)QualitySettings.anisotropicFiltering,
                    mipmapLimit = QualitySettings.globalTextureMipmapLimit,
                };
                ApplyLegacySwitchValues(level, c);

                var path = $"{Dir}/{Names[level]}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<GraphicsPresetAsset>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<GraphicsPresetAsset>();
                    AssetDatabase.CreateAsset(asset, path);
                }
                asset.displayName = Names[level];
                asset.config = c;
                EditorUtility.SetDirty(asset);
                library.presets.Add(asset);
            }

            QualitySettings.SetQualityLevel(originalLevel, false);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[GraphicsPresetSeeder] 프리셋 6종 + 라이브러리 생성 완료");
        }

        // 구 SaveController.OnGraphic switch의 프리셋별 하드코딩 값 (동작 보존의 원본)
        static void ApplyLegacySwitchValues(int level, GraphicsConfig c)
        {
            switch (level)
            {
                case 0: // VeryLow: AA 없음
                    c.antiMode = 0;
                    c.dynamicResolution = true;   // 구 switch는 VeryLow에서 미변경 — 기본 토글 상태 유지
                    c.renderingPath = 1;
                    break;
                case 1: // Low: FXAA(fast, keepAlpha) + 동적해상도 + VertexLit
                    c.antiMode = 1;
                    c.fxaaFastMode = true;
                    c.fxaaKeepAlpha = true;
                    c.dynamicResolution = true;
                    c.renderingPath = 0;
                    break;
                case 2: // Medium: SMAA Medium + 동적해상도 + Forward
                    c.antiMode = 2;
                    c.smaaQuality = 1;
                    c.dynamicResolution = true;
                    c.renderingPath = 1;
                    break;
                case 3: // High: MSAA + Deferred
                    c.antiMode = 4;
                    c.dynamicResolution = false;
                    c.renderingPath = 2;
                    break;
                case 4: // VeryHigh: SMAA High + Deferred
                    c.antiMode = 2;
                    c.smaaQuality = 2;
                    c.dynamicResolution = false;
                    c.renderingPath = 2;
                    break;
                case 5: // Ultra: MSAA + Deferred
                    c.antiMode = 4;
                    c.dynamicResolution = false;
                    c.renderingPath = 2;
                    break;
            }
        }
    }
}
```

※ `Assets/Scripts/ProjectLucia/Editor/`는 폴더명 규칙상 에디터 전용 컴파일이다(기존 IntroSceneBaker와 동일 위치).

- [x] **Step 4: 시더 실행 (배치모드)**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -executeMethod ProjectLucia.EditorTools.GraphicsPresetSeeder.Seed -logFile "$env:TEMP\lucia-seed.log"
```

Expected: `$LASTEXITCODE` = 0, 로그에 `프리셋 6종 + 라이브러리 생성 완료`. `Assets/Resources/GraphicsPresets/`에 .asset 6개 + `GraphicsPresetLibrary.asset` 존재 확인.

- [x] **Step 5: 생성된 에셋 값 실측 검증** — `Get-Content "Assets/Resources/GraphicsPresets/High.asset"` 으로 YAML을 열어 `antiMode: 4`, `renderingPath: 2`, `dynamicResolution: 0`, `qualityLevel: 3` 확인. `VeryLow.asset`의 `vsync`/`anisotropic`/`mipmapLimit`가 ProjectSettings의 해당 품질 레벨 값과 일치하는지 확인.

- [x] **Step 6: 커밋** — `feat(client): 설정 재구축 8 — 그래픽 프리셋 SO 에셋 6종 + 라이브러리` (에셋·meta 포함, + Co-Authored-By)

---

### Task 9: GraphicsApplier + 위젯 어댑터 + GraphicsPanelController (OnGraphic switch 삭제)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/SettingsUi/WidgetAdapters.cs`
- Create: `Assets/Scripts/ProjectLucia/GUI/SettingsUi/GraphicsApplier.cs`
- Create: `Assets/Scripts/ProjectLucia/GUI/SettingsUi/GraphicsPanelController.cs`
- Modify: `Assets/Scripts/ProjectLucia/Server/SaveController.cs` (OnGraphic 대체)
- Modify: `Assets/Scripts/ProjectLucia/GUI/DropdownManager.cs` (그래픽 메서드 → 스텁)
- Modify: `Assets/Scripts/ProjectLucia/GUI/ToggleManager.cs` (그래픽 토글 3종 → 스텁)
- Modify: `Assets/Scripts/ProjectLucia/GUI/SideBarManager.cs` (TAA 4종·FrameLimit → 스텁)

이 태스크는 Unity 결합부라 EditMode 테스트 불가 — 컴파일 통과 + 기존 테스트 전체 PASS + 수동 스모크(마지막 Stage에서 일괄)가 기준. **주의: 이 태스크가 끝나면 그래픽 설정의 저장·로드 경로가 아직 구 SettingData·PlayerPrefs(SaveController)와 병존한다. Stage 3에서 Draft로 일원화된다. 병존기 동작 보존을 위해 각 스텁이 신 경로를 호출한다.**

- [x] **Step 1: WidgetAdapters 구현** — `Assets/Scripts/ProjectLucia/GUI/SettingsUi/WidgetAdapters.cs`

```csharp
using System;
using TMPro;
using UnityEngine.UI;
using ProjectLucia.Settings;

namespace ProjectLucia.GUI.SettingsUi
{
    /// <summary>TMP_Dropdown의 인덱스 값 어댑터.</summary>
    public sealed class DropdownWidget : IValueWidget<int>
    {
        readonly TMP_Dropdown _dd;
        public event Action<int> Changed;
        public DropdownWidget(TMP_Dropdown dd)
        {
            _dd = dd;
            _dd.onValueChanged.AddListener(v => Changed?.Invoke(v));
        }
        public int Value => _dd.value;
        public void SetSilently(int value) => _dd.SetValueWithoutNotify(value);
    }

    /// <summary>TMP_Dropdown의 "옵션 텍스트" 어댑터 — 마이크 장치·리얼톡 픽셀처럼
    /// 저장값이 인덱스가 아니라 문자열인 경우. 목록에 없으면 0번으로 폴백(구 동작).</summary>
    public sealed class DropdownTextWidget : IValueWidget<string>
    {
        readonly TMP_Dropdown _dd;
        public event Action<string> Changed;
        public DropdownTextWidget(TMP_Dropdown dd)
        {
            _dd = dd;
            _dd.onValueChanged.AddListener(i =>
            {
                if (i >= 0 && i < _dd.options.Count) Changed?.Invoke(_dd.options[i].text);
            });
        }
        public string Value
            => _dd.options.Count > 0 && _dd.value < _dd.options.Count
                ? _dd.options[_dd.value].text : "";
        public void SetSilently(string value)
        {
            int idx = _dd.options.FindIndex(o => o.text == value);
            _dd.SetValueWithoutNotify(idx == -1 ? 0 : idx);
        }
    }

    public sealed class ToggleWidget : IValueWidget<bool>
    {
        readonly Toggle _toggle;
        public event Action<bool> Changed;
        public ToggleWidget(Toggle toggle)
        {
            _toggle = toggle;
            _toggle.onValueChanged.AddListener(v => Changed?.Invoke(v));
        }
        public bool Value => _toggle.isOn;
        public void SetSilently(bool value) => _toggle.SetIsOnWithoutNotify(value);
    }

    public sealed class ScrollbarWidget : IValueWidget<float>
    {
        readonly Scrollbar _bar;
        public event Action<float> Changed;
        public ScrollbarWidget(Scrollbar bar)
        {
            _bar = bar;
            _bar.onValueChanged.AddListener(v => Changed?.Invoke(v));
        }
        public float Value => _bar.value;
        public void SetSilently(float value) => _bar.SetValueWithoutNotify(value);
    }

    /// <summary>TMP_InputField 어댑터 — 확정은 onEndEdit(타이핑 중 매 글자 반영 방지).</summary>
    public sealed class InputWidget : IValueWidget<string>
    {
        readonly TMP_InputField _input;
        public event Action<string> Changed;
        public InputWidget(TMP_InputField input)
        {
            _input = input;
            _input.onEndEdit.AddListener(v => Changed?.Invoke(v));
        }
        public string Value => _input.text;
        public void SetSilently(string value) => _input.SetTextWithoutNotify(value);
    }
}
```

- [x] **Step 2: GraphicsApplier 구현** — `Assets/Scripts/ProjectLucia/GUI/SettingsUi/GraphicsApplier.cs`

구 적용 지점들(DropdownManager.SetAntiUI/SetMsaaQuality/SetSMAAQuality/SetAnisotropicFlitering/SetMipMap/SetRenderingPath/SetVsync, ToggleManager.IsSetDynamicResolution/IsSetFXAAFastMode/IsSetFXAAKeepAlpha, SideBarManager.SetTAA*/SetFrameLimitSideBar, DropdownManager.DropdownController의 SetQualityLevel)을 전부 이 한 곳으로 모은다.

```csharp
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using ProjectLucia.Settings;

namespace ProjectLucia.GUI.SettingsUi
{
    /// <summary>
    /// GraphicsConfig → 엔진 반영의 유일한 경로.
    /// 구 DropdownManager/ToggleManager/SideBarManager에 흩어져 있던 적용 코드 집약.
    /// </summary>
    public static class GraphicsApplier
    {
        public static void Apply(GraphicsConfig c, float frameLimit01, Camera cam, PostProcessLayer ppl)
        {
            if (c == null) return;

            QualitySettings.SetQualityLevel(c.qualityLevel, false);
            QualitySettings.vSyncCount = c.vsync;
            QualitySettings.anisotropicFiltering = (AnisotropicFiltering)c.anisotropic;
            QualitySettings.globalTextureMipmapLimit = c.mipmapLimit;
            QualitySettings.antiAliasing = GraphicsRules.EngineMsaa(c);

            if (cam != null)
            {
                cam.renderingPath = (RenderingPath)c.renderingPath;
                cam.allowMSAA = GraphicsRules.IsMsaa(c.antiMode);
                cam.allowDynamicResolution = c.dynamicResolution;
            }

            if (ppl != null)
            {
                ppl.antialiasingMode = (PostProcessLayer.Antialiasing)GraphicsRules.PostProcessAaMode(c);
                var fxaa = ppl.fastApproximateAntialiasing;
                if (fxaa != null)
                {
                    fxaa.fastMode = c.fxaaFastMode;
                    fxaa.keepAlpha = c.fxaaKeepAlpha;
                }
                if (ppl.subpixelMorphologicalAntialiasing != null)
                    ppl.subpixelMorphologicalAntialiasing.quality =
                        (SubpixelMorphologicalAntialiasing.Quality)c.smaaQuality;
                var taa = ppl.temporalAntialiasing;
                if (taa != null)
                {
                    taa.jitterSpread = c.taaJitterSpread;
                    taa.stationaryBlending = c.taaStationaryBlending;
                    taa.motionBlending = c.taaMotionBlending;
                    taa.sharpness = c.taaSharpness;
                }
            }

            // 프레임 제한 — VSync 없음일 때만 (구 SetFrameLimitSideBar 규칙)
            if (GraphicsRules.FrameLimitActive(c.vsync))
                Application.targetFrameRate = GraphicsRules.TargetFps(frameLimit01);
        }
    }
}
```

- [x] **Step 3: GraphicsPanelController 구현** — `Assets/Scripts/ProjectLucia/GUI/SettingsUi/GraphicsPanelController.cs`

프리셋 드롭다운·세부 위젯의 값 표시/interactable/종속 UI(AA별 패널 전환, VSync↔프레임 제한 슬라이더 표시, MSAA↔동적해상도 토글 표시)와 미리보기 적용을 담당한다. 값의 출처는 `Resolve()` — 비커스텀이면 라이브러리 에셋, 커스텀이면 `SettingsService.Active.graphics.custom`.

```csharp
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.UI;
using ProjectLucia.Settings;
using ProjectLucia.Status;

namespace ProjectLucia.GUI.SettingsUi
{
    /// <summary>
    /// 그래픽 탭 UI 오케스트레이션. 구 SaveController.OnGraphic(거대 switch) +
    /// DropdownManager.DropdownController(interactable 나열)를 대체한다.
    /// 위젯 참조는 기존 매니저 리스트를 그대로 사용(씬 무수정).
    /// </summary>
    public sealed class GraphicsPanelController
    {
        readonly List<TMP_Dropdown> _dropdowns;
        readonly List<Toggle> _toggles;
        readonly List<Scrollbar> _scrollbars;
        readonly List<GameObject> _antiPanels;   // DropdownManager.antiList
        readonly Camera _cam;
        readonly PostProcessLayer _ppl;
        int _lastAntiPanel = -1;

        public GraphicsPanelController(
            List<TMP_Dropdown> dropdowns, List<Toggle> toggles, List<Scrollbar> scrollbars,
            List<GameObject> antiPanels, Camera cam, PostProcessLayer ppl)
        {
            _dropdowns = dropdowns;
            _toggles = toggles;
            _scrollbars = scrollbars;
            _antiPanels = antiPanels;
            _cam = cam;
            _ppl = ppl;
        }

        TMP_Dropdown Dd(UISettingEnums.DropDownEnum e) => _dropdowns[(int)e];
        Toggle Tg(UISettingEnums.TogglesEnum e) => _toggles[(int)e];
        Scrollbar Sb(UISettingEnums.ScrollbarEnum e) => _scrollbars[(int)e];

        GraphicsSettings Gfx => SettingsService.Active.graphics;

        /// <summary>현재 선택 상태가 가리키는 config (비커스텀=에셋, 커스텀=Active.custom).</summary>
        public GraphicsConfig Resolve()
        {
            if (Gfx.IsCustom) return Gfx.custom;
            var lib = GraphicsPresetLibrary.LoadDefault();
            var cfg = lib != null ? lib.ConfigOf(Gfx.presetId) : null;
            return cfg ?? Gfx.custom;   // 라이브러리 미존재 폴백
        }

        /// <summary>프리셋 변경(사용자·로드 공통 진입점): 위젯 표시 + interactable + 적용.</summary>
        public void OnPresetChanged(int presetId)
        {
            Gfx.presetId = presetId;
            var cfg = Resolve();
            PushConfigToWidgets(cfg);
            SetCustomInteractable(Gfx.IsCustom);
            ApplyPreview();
        }

        /// <summary>커스텀 세부 위젯 변경 시 호출 — Active.custom 갱신 + 적용.</summary>
        public void OnCustomWidgetChanged()
        {
            if (!Gfx.IsCustom) return;
            ReadWidgetsIntoConfig(Gfx.custom);
            ApplyPreview();
        }

        public void ApplyPreview()
        {
            var cfg = Resolve();
            GraphicsApplier.Apply(cfg, Gfx.frameLimit, _cam, _ppl);
            UpdateDependentUi(cfg);
        }

        /// <summary>로드 경로(설정창 열기/취소 복원): 저장 상태 → 위젯 전체 동기화.</summary>
        public void LoadFromActive()
        {
            Dd(UISettingEnums.DropDownEnum.PresetDropDown).SetValueWithoutNotify(Gfx.presetId);
            Sb(UISettingEnums.ScrollbarEnum.FrameLimitScrollbar).SetValueWithoutNotify(Gfx.frameLimit);
            var cfg = Resolve();
            PushConfigToWidgets(cfg);
            SetCustomInteractable(Gfx.IsCustom);
            ApplyPreview();
        }

        void PushConfigToWidgets(GraphicsConfig c)
        {
            Dd(UISettingEnums.DropDownEnum.VSync).SetValueWithoutNotify(c.vsync);
            Dd(UISettingEnums.DropDownEnum.AntiDropDown).SetValueWithoutNotify(c.antiMode);
            Dd(UISettingEnums.DropDownEnum.MSAAQuality).SetValueWithoutNotify(c.msaaQuality);
            Dd(UISettingEnums.DropDownEnum.SmaaQuality).SetValueWithoutNotify(c.smaaQuality);
            Dd(UISettingEnums.DropDownEnum.AnisotropicFiltering).SetValueWithoutNotify(c.anisotropic);
            Dd(UISettingEnums.DropDownEnum.MipMap).SetValueWithoutNotify(c.mipmapLimit);
            Dd(UISettingEnums.DropDownEnum.RenderingPath).SetValueWithoutNotify(c.renderingPath);
            Tg(UISettingEnums.TogglesEnum.IsFXAAFastMode).SetIsOnWithoutNotify(c.fxaaFastMode);
            Tg(UISettingEnums.TogglesEnum.IsFXAAAlphaKeep).SetIsOnWithoutNotify(c.fxaaKeepAlpha);
            Tg(UISettingEnums.TogglesEnum.IsDynamicResolution).SetIsOnWithoutNotify(c.dynamicResolution);
            Sb(UISettingEnums.ScrollbarEnum.JitterSpreadScrollbar).SetValueWithoutNotify(c.taaJitterSpread);
            Sb(UISettingEnums.ScrollbarEnum.StaionaryBlendingScrollbar).SetValueWithoutNotify(c.taaStationaryBlending);
            Sb(UISettingEnums.ScrollbarEnum.MotionBlendingScrollbar).SetValueWithoutNotify(c.taaMotionBlending);
            Sb(UISettingEnums.ScrollbarEnum.SharpnessScrollbar).SetValueWithoutNotify(c.taaSharpness);
        }

        void ReadWidgetsIntoConfig(GraphicsConfig c)
        {
            c.vsync = Dd(UISettingEnums.DropDownEnum.VSync).value;
            c.antiMode = Dd(UISettingEnums.DropDownEnum.AntiDropDown).value;
            c.msaaQuality = Dd(UISettingEnums.DropDownEnum.MSAAQuality).value;
            c.smaaQuality = Dd(UISettingEnums.DropDownEnum.SmaaQuality).value;
            c.anisotropic = Dd(UISettingEnums.DropDownEnum.AnisotropicFiltering).value;
            c.mipmapLimit = Dd(UISettingEnums.DropDownEnum.MipMap).value;
            c.renderingPath = Dd(UISettingEnums.DropDownEnum.RenderingPath).value;
            c.fxaaFastMode = Tg(UISettingEnums.TogglesEnum.IsFXAAFastMode).isOn;
            c.fxaaKeepAlpha = Tg(UISettingEnums.TogglesEnum.IsFXAAAlphaKeep).isOn;
            c.dynamicResolution = Tg(UISettingEnums.TogglesEnum.IsDynamicResolution).isOn;
            c.taaJitterSpread = Sb(UISettingEnums.ScrollbarEnum.JitterSpreadScrollbar).value;
            c.taaStationaryBlending = Sb(UISettingEnums.ScrollbarEnum.StaionaryBlendingScrollbar).value;
            c.taaMotionBlending = Sb(UISettingEnums.ScrollbarEnum.MotionBlendingScrollbar).value;
            c.taaSharpness = Sb(UISettingEnums.ScrollbarEnum.SharpnessScrollbar).value;
        }

        void SetCustomInteractable(bool on)
        {
            Dd(UISettingEnums.DropDownEnum.VSync).interactable = on;
            Dd(UISettingEnums.DropDownEnum.AntiDropDown).interactable = on;
            Dd(UISettingEnums.DropDownEnum.MSAAQuality).interactable = on;
            Dd(UISettingEnums.DropDownEnum.SmaaQuality).interactable = on;
            Dd(UISettingEnums.DropDownEnum.AnisotropicFiltering).interactable = on;
            Dd(UISettingEnums.DropDownEnum.MipMap).interactable = on;
            Dd(UISettingEnums.DropDownEnum.RenderingPath).interactable = on;
            Tg(UISettingEnums.TogglesEnum.IsFXAAFastMode).interactable = on;
            Tg(UISettingEnums.TogglesEnum.IsFXAAAlphaKeep).interactable = on;
            Tg(UISettingEnums.TogglesEnum.IsDynamicResolution).interactable = on;
            Sb(UISettingEnums.ScrollbarEnum.JitterSpreadScrollbar).interactable = on;
            Sb(UISettingEnums.ScrollbarEnum.StaionaryBlendingScrollbar).interactable = on;
            Sb(UISettingEnums.ScrollbarEnum.MotionBlendingScrollbar).interactable = on;
            Sb(UISettingEnums.ScrollbarEnum.SharpnessScrollbar).interactable = on;
        }

        /// <summary>종속 UI: AA 모드별 패널 전환(구 SetAntiUI), MSAA↔동적해상도 토글 표시,
        /// VSync↔프레임 제한 슬라이더 표시(구 SetVsync).</summary>
        void UpdateDependentUi(GraphicsConfig c)
        {
            if (_antiPanels != null && _lastAntiPanel != c.antiMode)
            {
                if (_lastAntiPanel >= 0 && _lastAntiPanel < _antiPanels.Count)
                    _antiPanels[_lastAntiPanel].SetActive(false);
                if (c.antiMode >= 0 && c.antiMode < _antiPanels.Count)
                    _antiPanels[c.antiMode].SetActive(true);
                _lastAntiPanel = c.antiMode;
            }

            var dynRes = Tg(UISettingEnums.TogglesEnum.IsDynamicResolution);
            if (dynRes != null) dynRes.gameObject.SetActive(GraphicsRules.IsMsaa(c.antiMode));

            var frameLimitParent = Sb(UISettingEnums.ScrollbarEnum.FrameLimitScrollbar)?.transform.parent;
            if (frameLimitParent != null)
                frameLimitParent.gameObject.SetActive(GraphicsRules.FrameLimitActive(c.vsync));
        }
    }
}
```

- [x] **Step 4: 배선 교체** — 아래 순서로 수정한다.

4a. `SettingController`에 패널 컨트롤러 보유 필드와 지연 생성 프로퍼티 추가 (Private Fields 리전):

```csharp
// 설정 재구축(Stage 2): 그래픽 탭 오케스트레이션 — OnGraphic switch 대체
private GraphicsPanelController _graphicsPanel;
public GraphicsPanelController GraphicsPanel
{
    get
    {
        if (_graphicsPanel == null)
        {
            _graphicsPanel = new GraphicsPanelController(
                _dropdownManager.Dropdowns, _toggleManager.Toggles,
                _sideBarManager.Scrollbars, _dropdownManager.AntiPanels,
                Camera.main, postProcessLayer);
        }
        return _graphicsPanel;
    }
}
```

`DropdownManager`의 `antiList`를 공개해야 한다 — `public List<GameObject> AntiPanels => antiList;` 프로퍼티 추가.

4b. `SaveController.OnGraphic(bool isClick)` 본문 전체를 다음으로 교체 (switch·isNotCustom 나열 삭제):

```csharp
public void OnGraphic(bool isClick)
{
    // 설정 재구축(Stage 2): 프리셋 해석·위젯 동기화·적용은 GraphicsPanelController로 일원화.
    // isClick 인자는 병존기 시그니처 유지용 — 로드/클릭 모두 저장 상태 기준 재동기화로 충분.
    ProjectLucia.Settings.SettingsService.EnsureInitialized();
    _settingController.GraphicsPanel.LoadFromActive();
}
```

4c. `DropdownManager.DropdownController(bool isClick)` 본문을 교체 — 프리셋 드롭다운 씬 이벤트의 진입점 역할만 유지:

```csharp
public void DropdownController(bool isClick)
{
    ProjectLucia.Settings.SettingsService.EnsureInitialized();
    if (isClick)
    {
        // 씬 onValueChanged(true) — 사용자 프리셋 변경
        _settingController.GraphicsPanel.OnPresetChanged(
            Dropdowns[(int)UISettingEnums.DropDownEnum.PresetDropDown].value);
    }
    else
    {
        _settingController.GraphicsPanel.LoadFromActive();
    }
}
```

4d. 다음 구 메서드들의 본문을 **커스텀 변경 위임 스텁**으로 교체(씬 persistent 이벤트가 부르므로 메서드는 유지, 시그니처 불변):
- `DropdownManager`: `SetAntiUI`, `SetMsaaQuality`, `SetSMAAQuality`, `SetAnisotropicFlitering`, `SetMipMap`, `SetRenderingPath`, `SetVsync`
- `ToggleManager`: `IsSetDynamicResolution`, `IsSetFXAAFastMode`, `IsSetFXAAKeepAlpha`
- `SideBarManager`: `SetTAAJitterSpreadSideBar`, `SetTAAStationaryBlendingSideBar`, `SetTAAMotionBlendingSideBar`, `SetTAASharpnessSideBar`, `SetFrameLimitSideBar`

공통 스텁 형태 (예: SetVsync — 나머지도 동일 패턴):

```csharp
public void SetVsync(bool isClick)
{
    // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 씬 이벤트 진입점만 유지.
    if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
}
```

`SetFrameLimitSideBar`만 예외 — 프레임 제한은 프리셋과 무관하게 항상 편집 가능하므로:

```csharp
public void SetFrameLimitSideBar(bool isClick)
{
    if (isClick)
    {
        var gfx = ProjectLucia.Settings.SettingsService.Active.graphics;
        gfx.frameLimit = Scrollbars[(int)UISettingEnums.ScrollbarEnum.FrameLimitScrollbar].value;
        _settingController.GraphicsPanel.ApplyPreview();
    }
    SetText((int)UISettingEnums.TextsEnum.FrameLimitSidebarText,
        ProjectLucia.Settings.GraphicsRules.TargetFps(
            Scrollbars[(int)UISettingEnums.ScrollbarEnum.FrameLimitScrollbar].value).ToString());
}
```

TAA 4종 스텁은 값 표시 텍스트 갱신을 유지한다 (예 — Jitter, 나머지 3종 동일 패턴):

```csharp
public void SetTAAJitterSpreadSideBar(bool isClick)
{
    if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
    SetText((int)UISettingEnums.TextsEnum.JitterSpreadSidebarText,
        Scrollbars[(int)UISettingEnums.ScrollbarEnum.JitterSpreadScrollbar].value.ToString("F2"));
}
```

4e. 삭제: `DropdownManager`의 `_lastAntiIndex` 필드(패널 전환은 GraphicsPanelController로 이동), `ToggleManager`의 `_fxaa`/`_ppl` 캐시 중 그래픽 스텁만 쓰던 것, `SideBarManager`의 `_taa`/`_ppl` 캐시. 컴파일러가 미사용 경고를 내는 것 기준으로 정리.

4f. **병존기 저장 경로 유지**: `SettingController.CallSettingData`(저장 분기)의 그래픽 블록은 이번 태스크에서 다음으로 교체 — UI에서 읽는 대신 신 상태에서 읽는다:

```csharp
// Graphic — 설정 재구축(Stage 2): 신 상태(Active)가 원본, SettingData는 미러
var gfxActive = ProjectLucia.Settings.SettingsService.Active.graphics;
SettingData.PresetIndex = gfxActive.presetId;
SettingData.IsFrameLimit = gfxActive.frameLimit;
SettingData.IsVsync = gfxActive.custom.vsync;
SettingData.AntiIndex = gfxActive.custom.antiMode;
SettingData.IsMsaaQuality = gfxActive.custom.msaaQuality;
SettingData.IsFxaaFastMode = gfxActive.custom.fxaaFastMode;
SettingData.IsFxaaAlphaKeep = gfxActive.custom.fxaaKeepAlpha;
SettingData.IsDynamicResolution = gfxActive.custom.dynamicResolution;
SettingData.IsSmaaQuality = gfxActive.custom.smaaQuality;
SettingData.IsJitterSpread = gfxActive.custom.taaJitterSpread;
SettingData.IsStaionaryBlending = gfxActive.custom.taaStationaryBlending;
SettingData.IsMotionBlending = gfxActive.custom.taaMotionBlending;
SettingData.IsSharpness = gfxActive.custom.taaSharpness;
SettingData.IsAnisotropicFiltering = gfxActive.custom.anisotropic;
SettingData.IsMipMap = gfxActive.custom.mipmapLimit;
SettingData.IsRenderingPath = gfxActive.custom.renderingPath;
// 신 상태 저장 (구 PlayerPrefs 기록은 SaveSettings가 병존기 동안 계속 수행)
ProjectLucia.Settings.SettingsService.Save();
```

그리고 `SaveController.GetPlayerPref` 끝에 신 상태 동기화 1줄 추가(병존기 — 구 키에서 읽은 값을 신 상태에 반영해 두 경로가 어긋나지 않게): **아님.** 반대로 한다 — `GetPlayerPref`의 그래픽 블록 위에 다음을 추가해, 신 파일이 있으면 그 값을 구 SettingData에 덮어쓴다:

```csharp
// 설정 재구축(Stage 2) 병존기: settings.json이 진실 — 그래픽 필드는 신 상태로 덮어쓴다
ProjectLucia.Settings.SettingsService.EnsureInitialized();
var gfxCur = ProjectLucia.Settings.SettingsService.Current.graphics;
SettingData.PresetIndex = gfxCur.presetId;
SettingData.IsFrameLimit = gfxCur.frameLimit;
```

(세부 커스텀 필드 동기화는 4f의 CallSettingData 경로가 담당 — GetPlayerPref의 그래픽 GetInt/GetFloat 줄들은 이 시점부터 죽은 코드지만 Stage 3에서 일괄 삭제하므로 남겨둔다.)

- [x] **Step 5: 컴파일 + 전체 테스트 실행 → 통과 확인** — 공통 명령. Expected: 기존+신규 테스트 전부 PASS, `error CS` 없음

- [x] **Step 6: 커밋** — `refactor(client): 설정 재구축 9 — 그래픽 적용 단일화, OnGraphic switch 삭제 (Stage 2 완료)` (+ Co-Authored-By)

---

# Stage 3: 바인딩 + Draft 흐름 (Task 10~11)

### Task 10: SettingDataMirror + 부팅 초기화

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/SettingsUi/SettingDataMirror.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/GameManager.cs` (Awake 최상단 초기화)

- [x] **Step 1: SettingDataMirror 구현**

전환기 동안 468개 `SettingData.*` 읽기 지점을 살려두는 다리. Stage 5에서 통째로 삭제된다.

```csharp
using ProjectLucia.Settings;
using ProjectLucia.Status;

namespace ProjectLucia.GUI.SettingsUi
{
    /// <summary>
    /// [전환기 전용 — Stage 5에서 삭제] AppSettings → 구 SettingData 전역 복사.
    /// 부팅 로드·커밋·취소 시 호출해 기존 읽기 지점(468곳)이 신 상태를 보게 한다.
    /// 쓰기는 이제 신 상태로만 — SettingData에 직접 쓰는 코드는 이 파일과 함께 사라진다.
    /// </summary>
    public static class SettingDataMirror
    {
        public static void CopyFrom(AppSettings s)
        {
            SettingData.L2dClicked = s.character.touchMotion;
            SettingData.IsIdleMotion = s.character.idleMotion;
            SettingData.IsIdleMotionRandom = s.character.idleMotionRandom;
            SettingData.IdleMotionRandomMax = s.character.idleRandomMax;
            SettingData.IdleMotionRandomMin = s.character.idleRandomMin;
            SettingData.IdleMotionFixed = s.character.idleFixed;
            SettingData.IsLookTarget = s.character.lookTarget;
            SettingData.IsThinkBalloon = s.character.thinkBalloon;

            SettingData.IsInputKeyboard = s.chat.keyboardInput;
            SettingData.TalkingFontSize = s.chat.talkingFontSize;
            SettingData.BubbleTextValue = s.chat.bubbleText;
            SettingData.IsIconFade = s.chat.iconFade;

            SettingData.PresetIndex = s.graphics.presetId;
            SettingData.IsFrameLimit = s.graphics.frameLimit;
            SettingData.IsVsync = s.graphics.custom.vsync;
            SettingData.AntiIndex = s.graphics.custom.antiMode;
            SettingData.IsMsaaQuality = s.graphics.custom.msaaQuality;
            SettingData.IsFxaaFastMode = s.graphics.custom.fxaaFastMode;
            SettingData.IsFxaaAlphaKeep = s.graphics.custom.fxaaKeepAlpha;
            SettingData.IsDynamicResolution = s.graphics.custom.dynamicResolution;
            SettingData.IsSmaaQuality = s.graphics.custom.smaaQuality;
            SettingData.IsJitterSpread = s.graphics.custom.taaJitterSpread;
            SettingData.IsStaionaryBlending = s.graphics.custom.taaStationaryBlending;
            SettingData.IsMotionBlending = s.graphics.custom.taaMotionBlending;
            SettingData.IsSharpness = s.graphics.custom.taaSharpness;
            SettingData.IsAnisotropicFiltering = s.graphics.custom.anisotropic;
            SettingData.IsMipMap = s.graphics.custom.mipmapLimit;
            SettingData.IsRenderingPath = s.graphics.custom.renderingPath;

            SettingData.ServerIP = s.server.ip;
            SettingData.ServerPort = s.server.port;

            SettingData.MicDevice = s.voice.micDevice;
            SettingData.IsCallNow = s.voice.callNow;
            SettingData.CallName = s.voice.callName;

            SettingData.MinSendIntervalValue = s.desktop.minSendInterval;
            SettingData.RealTalkPixel = s.desktop.realTalkPixel;
            SettingData.IsCaptureVisible = s.desktop.captureVisible;

            SettingData.UserName = s.profile.userName;
            SettingData.UserBirthDate = s.profile.birthDate;
            SettingData.UserGender = s.profile.gender;

            SettingData.IsDebug = s.misc.debug;
            SettingData.IsEmotion = s.misc.emotion;
            SettingData.AlertNotification = s.misc.alertNotification;
            SettingData.StatusDockLeft = s.misc.statusDockLeft;
        }
    }
}
```

- [x] **Step 2: GameManager.Awake 최상단에 초기화 추가** — 기존 Awake 본문 첫 줄 앞에:

```csharp
// 설정 재구축(Stage 3): 부팅 시 settings.json 로드(+1회 마이그레이션) 후
// 전환기 미러 동기화 — 다른 매니저 Awake보다 먼저 보장(멱등이라 중복 호출 무해).
ProjectLucia.Settings.SettingsService.EnsureInitialized();
ProjectLucia.GUI.SettingsUi.SettingDataMirror.CopyFrom(ProjectLucia.Settings.SettingsService.Current);
```

`IntroFlowController`가 `SaveController.GetPlayerPref()`를 부르는 지점도 확인(`grep -n "GetPlayerPref" Assets/Scripts/ProjectLucia`): 호출은 유지하되, `GetPlayerPref` 본문 **최상단**에 동일한 EnsureInitialized+CopyFrom 2줄을 추가하고 나머지 구 코드는 그대로 둔다(다음 태스크에서 통째로 대체).

- [x] **Step 3: 컴파일 + 전체 테스트 → PASS 확인 후 커밋** — `feat(client): 설정 재구축 10 — SettingData 미러 + 부팅 초기화` (+ Co-Authored-By)

---

### Task 11: 바인딩 설치기 + Draft 흐름 (CallSettingData·isClick 패턴 폐기)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/SettingsUi/SettingsBindingInstaller.cs`
- Modify: `Assets/Scripts/ProjectLucia/Server/SettingController.cs` (OnSettings/OnSettingsApply/OnSettingsCancel/CallSettingData)
- Modify: `Assets/Scripts/ProjectLucia/Server/SaveController.cs` (SaveSettings/GetPlayerPref/LoadSettings/ResetSettings 대체)
- Modify: `Assets/Scripts/ProjectLucia/GUI/ToggleManager.cs`, `SideBarManager.cs`, `DropdownManager.cs`, `InputHandler.cs` (남은 설정 메서드 → 스텁화)

**핵심 아이디어:** 설치기가 모든 설정 위젯에 런타임 리스너(바인딩)를 단다. 씬 persistent 이벤트가 부르던 구 매니저 메서드들은 **빈 스텁**(본문 삭제)으로 남긴다 — 바인딩이 실배선이므로 이중 처리를 막기 위해 스텁에서는 아무것도 하지 않는다(그래픽 스텁은 Task 9 형태 유지 — GraphicsPanelController가 위젯 리스너를 직접 달지 않기 때문). 미리보기 부수효과(폰트 크기 즉시 반영 등)는 각 바인딩의 onChanged 훅으로 이관한다.

- [x] **Step 1: 설치기 구현** — `Assets/Scripts/ProjectLucia/GUI/SettingsUi/SettingsBindingInstaller.cs`

```csharp
using UnityEngine;
using ProjectLucia.Settings;
using ProjectLucia.Status;
using ProjectLucia.Windows;

namespace ProjectLucia.GUI.SettingsUi
{
    /// <summary>
    /// 위젯 1개 = 설정 필드 1개 선언 등록(한 곳). 항목 추가 = 여기 한 줄.
    /// get/set은 SettingsService.Active(Draft 편집 중엔 Draft)를 대상으로 한다.
    /// onChanged 훅 = 구 isClick=true 본문의 미리보기 부수효과 이관.
    /// </summary>
    public sealed class SettingsBindingInstaller
    {
        public BindingSet Bindings { get; } = new BindingSet();
        public IdleIntervalModel IdleModel { get; } = new IdleIntervalModel();

        static AppSettings S => SettingsService.Active;

        /// <summary>GameManager 배선 완료 후 1회 호출 (UiRuntimeBootstrap.Install 끝에서).</summary>
        public void Install(GameManager gm)
        {
            var dd = gm.DropdownManager.Dropdowns;
            var tg = gm.ToggleManager.Toggles;
            var sb = gm.SideBarManager.Scrollbars;
            var inputs = gm.InputHandler.Inputs;
            var texts = gm.TextManager.Texts;
            var panelManager = gm.PanelManager;
            var frameCounter = gm.FrameCounter;
            var notificationManager = gm.NotificationManager;
            var settingController = gm.SettingController;

            // ── Character ──────────────────────────────────────────────
            Bindings.Add(new ToggleWidget(tg[(int)UISettingEnums.TogglesEnum.IsTouchMotion]),
                () => S.character.touchMotion, v => S.character.touchMotion = v);
            Bindings.Add(new ToggleWidget(tg[(int)UISettingEnums.TogglesEnum.IsMouseChaser]),
                () => S.character.lookTarget, v => S.character.lookTarget = v);
            Bindings.Add(new ToggleWidget(tg[(int)UISettingEnums.TogglesEnum.IsThinkBalloon]),
                () => S.character.thinkBalloon, v => S.character.thinkBalloon = v);
            Bindings.Add(new ToggleWidget(tg[(int)UISettingEnums.TogglesEnum.IsIdleMotion]),
                () => S.character.idleMotion, v => S.character.idleMotion = v,
                _ => UpdateIdleWidgets(gm));
            Bindings.Add(new ToggleWidget(tg[(int)UISettingEnums.TogglesEnum.IsIdleMotionRandom]),
                () => S.character.idleMotionRandom, v => S.character.idleMotionRandom = v,
                _ => UpdateIdleWidgets(gm));
            // 대기 모션 슬라이더 — min<max 제약은 IdleIntervalModel이 판정,
            // 제약 결과(클램프된 초)를 다시 0~1로 저장한다.
            Bindings.Add(new ScrollbarWidget(sb[(int)UISettingEnums.ScrollbarEnum.IdleMotionRandomMax]),
                () => S.character.idleRandomMax,
                v => { IdleModel.SetMaxFrom01(v); S.character.idleRandomMax = IdleModel.Max01; },
                _ => texts[(int)UISettingEnums.TextsEnum.IdleMotionRandomMax].text = $"{IdleModel.MaxSec}");
            Bindings.Add(new ScrollbarWidget(sb[(int)UISettingEnums.ScrollbarEnum.IdleMotionRandomMin]),
                () => S.character.idleRandomMin,
                v => { IdleModel.SetMinFrom01(v); S.character.idleRandomMin = IdleModel.Min01; },
                _ => texts[(int)UISettingEnums.TextsEnum.IdleMotionRandomMin].text = $"{IdleModel.MinSec}");
            Bindings.Add(new ScrollbarWidget(sb[(int)UISettingEnums.ScrollbarEnum.IdleMotionFixed]),
                () => S.character.idleFixed, v => S.character.idleFixed = v,
                v => texts[(int)UISettingEnums.TextsEnum.IdleMotionFixed].text
                    = $"{IdleIntervalModel.FixedSecFrom01(v)}");

            // ── Chat ───────────────────────────────────────────────────
            Bindings.Add(new ToggleWidget(tg[(int)UISettingEnums.TogglesEnum.IsKeyboard]),
                () => S.chat.keyboardInput, v => S.chat.keyboardInput = v);
            Bindings.Add(new ScrollbarWidget(sb[(int)UISettingEnums.ScrollbarEnum.TalkFontScrollbar]),
                () => S.chat.talkingFontSize, v => S.chat.talkingFontSize = v,
                t =>
                {
                    // 구 SetTalkFontSize 미리보기: 8~72pt 매핑 + % 표시
                    gm.TextManager.TalkText.fontSize = Mathf.Lerp(8f, 72f, t);
                    texts[(int)UISettingEnums.TextsEnum.FontSizeText].text = $"{(int)(t * 100)}%";
                });
            Bindings.Add(new DropdownWidget(dd[(int)UISettingEnums.DropDownEnum.BubbleText]),
                () => S.chat.bubbleText, v => S.chat.bubbleText = v,
                v =>
                {
                    // 구 SetBubbleText 미리보기: 폰트 크기 조절 UI 표시 여부
                    if (settingController.FontSizeObject != null)
                        settingController.FontSizeObject.SetActive(v > 0);
                });
            Bindings.Add(new DropdownWidget(dd[(int)UISettingEnums.DropDownEnum.IconFade]),
                () => S.chat.iconFade, v => S.chat.iconFade = v);

            // ── Voice ──────────────────────────────────────────────────
            Bindings.Add(new DropdownTextWidget(dd[(int)UISettingEnums.DropDownEnum.MicDevice]),
                () => S.voice.micDevice, v => { if (!string.IsNullOrEmpty(v)) S.voice.micDevice = v; });
            Bindings.Add(new ToggleWidget(tg[(int)UISettingEnums.TogglesEnum.IsCallNow]),
                () => S.voice.callNow, v => S.voice.callNow = v);

            // ── Desktop ────────────────────────────────────────────────
            Bindings.Add(new ScrollbarWidget(sb[(int)UISettingEnums.ScrollbarEnum.MinSendIntervalScrollbar]),
                () => S.desktop.minSendInterval, v => S.desktop.minSendInterval = v,
                t =>
                {
                    // 구 SetMinSendInterval 미리보기: 1~60s 표시 + 옵저버 즉시 반영
                    float val = Mathf.Lerp(1f, 60f, t);
                    texts[(int)UISettingEnums.TextsEnum.MinSendIntervalText].text = $"{val:F1}s";
                    var observer = Object.FindFirstObjectByType<DesktopObserver>();
                    if (observer != null) observer.minSendInterval = val;
                });
            Bindings.Add(new DropdownTextWidget(dd[(int)UISettingEnums.DropDownEnum.RealtimePixel]),
                () => S.desktop.realTalkPixel, v => S.desktop.realTalkPixel = v);
            Bindings.Add(new ToggleWidget(tg[(int)UISettingEnums.TogglesEnum.IsCaptureVisible]),
                () => S.desktop.captureVisible, v => S.desktop.captureVisible = v,
                v =>
                {
                    // 구 IsCaptureVisibleController 미리보기: 창 표시 어피니티 즉시 반영
                    var app = gm.TransparentApp;
                    if (app != null) app.ApplyCaptureVisibility(v);
                });

            // ── Profile ────────────────────────────────────────────────
            Bindings.Add(new InputWidget(inputs[(int)UISettingEnums.InputEnum.UserName]),
                () => S.profile.userName, v => S.profile.userName = v);
            Bindings.Add(new DropdownWidget(dd[(int)UISettingEnums.DropDownEnum.UserGender]),
                () => S.profile.gender, v => S.profile.gender = v);
            // 생년월일 — BirthDateField(복합 위젯)는 별도 어댑터 없이 직접 훅:
            if (settingController.BirthDateField != null)
                settingController.BirthDateField.Changed += v => S.profile.birthDate = v;

            // ── Server ─────────────────────────────────────────────────
            Bindings.Add(new InputWidget(inputs[(int)UISettingEnums.InputEnum.ServerIP]),
                () => S.server.ip, v => S.server.ip = v);
            Bindings.Add(new InputWidget(inputs[(int)UISettingEnums.InputEnum.ServerPort]),
                () => S.server.port, v => S.server.port = v);

            // ── Misc ───────────────────────────────────────────────────
            Bindings.Add(new ToggleWidget(tg[(int)UISettingEnums.TogglesEnum.IsDebug]),
                () => S.misc.debug, v => S.misc.debug = v,
                v =>
                {
                    // 구 IsDebugController 미리보기
                    if (panelManager?.DebugCanvas != null) panelManager.DebugCanvas.gameObject.SetActive(v);
                    if (frameCounter != null) frameCounter.isDebug = v;
                });
            Bindings.Add(new ToggleWidget(tg[(int)UISettingEnums.TogglesEnum.IsEmotion]),
                () => S.misc.emotion, v => S.misc.emotion = v);
            Bindings.Add(new DropdownWidget(dd[(int)UISettingEnums.DropDownEnum.Notification]),
                () => S.misc.alertNotification, v => S.misc.alertNotification = v,
                v => notificationManager.SetMode(v));
        }

        /// <summary>구 SetMotionCheck: 대기 모션 토글 조합에 따른 슬라이더 표시.</summary>
        void UpdateIdleWidgets(GameManager gm)
        {
            var am = gm.ActionManager;
            if (am == null) return;
            bool isIdle = S.character.idleMotion;
            bool isRandom = S.character.idleMotionRandom;
            if (am.IsIdleMotionRandom != null) am.IsIdleMotionRandom.SetActive(isIdle);
            if (am.IdleMotionRandomMax != null) am.IdleMotionRandomMax.SetActive(isIdle && isRandom);
            if (am.IdleMotionRandomMin != null) am.IdleMotionRandomMin.SetActive(isIdle && isRandom);
            if (am.IdleMotionFixed != null) am.IdleMotionFixed.SetActive(isIdle && !isRandom);
        }

        /// <summary>설정창 열기/취소/부팅 공통: 저장 상태 → 위젯·미리보기 전체 동기화.</summary>
        public void LoadAll(GameManager gm)
        {
            IdleModel.LoadFrom01(S.character.idleRandomMin, S.character.idleRandomMax);
            Bindings.LoadAll();
            gm.SettingController.GraphicsPanel.LoadFromActive();
        }
    }
}
```

**구현 시 주의(반드시 확인):**
- `BirthDateField`에 `Changed` 이벤트가 없으면 추가한다: `BirthDateField.cs`의 `OnChanged()`에서 `Changed?.Invoke(Value);` 발화하는 `public event System.Action<string> Changed;` — 기존 `Value` 프로퍼티는 유지.
- `GameManager`에 `NotificationManager`/`FrameCounter`/`TransparentApp`/`InputHandler`/`TextManager` 접근자가 이미 있는지 확인(`grep -n "public .*Manager" Assets/Scripts/ProjectLucia/GUI/GameManager.cs`), 없으면 기존 패턴대로 추가.
- `InputHandler.Inputs`, `TextManager.Texts`, `TextManager.TalkText` 프로퍼티 존재 확인(기존 코드가 이미 사용 중이므로 있을 것).
- `DesktopObserver` 즉시 반영·`RealtimePixel` 변경 시 `UpdateRealtimePixelSetting()` 호출은 구 코드가 "클릭 즉시 SettingData에 썼던" 동작 — Draft 방식에서는 커밋 훅으로 이동한다(Step 3). 미리보기로는 텍스트 표시만.

- [x] **Step 2: 설치 지점 배선** — `UiRuntimeBootstrap`의 Install 마지막(모든 매니저 배선 완료 후)에 추가. 정확한 삽입 위치는 `grep -n "Install" Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs`로 기존 설치 흐름 끝을 찾아 결정:

```csharp
// 설정 재구축(Stage 3): 선언적 바인딩 설치 — 모든 위젯 배선 뒤에 1회
var settingsBindings = new ProjectLucia.GUI.SettingsUi.SettingsBindingInstaller();
settingsBindings.Install(GameManager.Instance);
GameManager.Instance.SettingsBindings = settingsBindings;
```

`GameManager`에 보관 프로퍼티 추가: `public ProjectLucia.GUI.SettingsUi.SettingsBindingInstaller SettingsBindings { get; set; }`

- [x] **Step 3: SettingController를 Draft 흐름으로 전환**

3a. `OnSettings()` 열기 분기에서 `_saveController.LoadSettings();`를 다음으로 교체:

```csharp
ProjectLucia.Settings.SettingsService.BeginDraft();
_gameManagerRef.SettingsBindings.LoadAll(_gameManagerRef);
```

(`_gameManagerRef`는 Awake에서 `GameManager.Instance` 보관 — 기존 필드 재활용 가능하면 그걸로.)

3b. `OnSettingsApply()`의 `CallSettingData(true)`를 다음으로 교체:

```csharp
ProjectLucia.Settings.SettingsService.CommitDraft();
SettingDataMirror.CopyFrom(ProjectLucia.Settings.SettingsService.Current);
RunCommitSideEffects();
```

3c. `OnSettings()` 닫기 분기와 `OnSettingsCancel()`의 `CallSettingData(false)`를 다음으로 교체:

```csharp
ProjectLucia.Settings.SettingsService.CancelDraft();
SettingDataMirror.CopyFrom(ProjectLucia.Settings.SettingsService.Current);
_gameManagerRef.SettingsBindings.LoadAll(_gameManagerRef);   // 미리보기 원복
```

3d. 커밋 부수효과 메서드 신설 (구 CallSettingData(true)의 후처리 + 구 커밋형 동작 이관):

```csharp
/// <summary>확인 버튼 커밋 후 부수효과 — 구 CallSettingData(true) 후처리 이관.</summary>
private void RunCommitSideEffects()
{
    var s = ProjectLucia.Settings.SettingsService.Current;

    // 서버 접속 정보 적용 + 재접속 (구 ServerSettingApply(true))
    _serverClient.ApplyServerSettingsAndReconnect();

    // 리얼톡 픽셀 — 구 SetRealtimePixel(true)의 즉시 갱신
    var observer = FindFirstObjectByType<DesktopObserver>();
    if (observer != null) observer.UpdateRealtimePixelSetting();

    // 사용자 이름 표시 갱신 (구 OnSettingsApply의 SetUserName(true))
    _inputHandler.SetUserName(true);

    // 대기 모션 상태 재판정 (구 후처리)
    _gameManagerRef.SettingsBindings.LoadAll(_gameManagerRef);

    // 마이크 녹음 중이면 재시작 (구 후처리)
    if (_microphoneRecord.isRecording) _streamingSampleMic.OnRestart();
}
```

※ `OnSettingsApply`에 이미 있는 `_inputHandler.SetUserName(true)` 호출은 중복되지 않게 제거. `ServerSettingApply`/`SetUserName`의 실제 시그니처·부수효과는 `grep -n "SetserverIP\|SetUserName\|ServerSettingApply" Assets/Scripts/ProjectLucia`로 확인해 맞춘다 — InputHandler.SetserverIP(true)가 PlayerPrefs에 직접 쓰는 부분은 Stage 4에서 제거하므로 여기서는 호출 순서만 보존.

3e. `CallSettingData` 메서드 전체 삭제. `SaveController`의 `SaveSettings`/`GetPlayerPref`/`LoadSettings`는 다음으로 대체:

```csharp
/// <summary>[전환기] 부팅·인트로 경로 호환용 — 신 상태 로드 + 미러 동기화.</summary>
public static void GetPlayerPref()
{
    ProjectLucia.Settings.SettingsService.EnsureInitialized();
    ProjectLucia.GUI.SettingsUi.SettingDataMirror.CopyFrom(
        ProjectLucia.Settings.SettingsService.Current);
}

/// <summary>부팅 시 저장 설정을 시스템 전체에 반영 (구 LoadSettings의 적용 반쪽).</summary>
public void LoadSettings()
{
    GetPlayerPref();
    _gameManager.SettingsBindings.LoadAll(_gameManager);

    // 바인딩 밖 적용 항목 (구 OnLive2DGUI/OnVoice/OnServer/OnEtc 잔재)
    _sideBarManager.ScrollbarController(false);          // 캐릭터 스케일 복원
    _panelManager.SetTalkCharacterName();
    _settingController.ServerSettingApply(false);        // 서버 입력창 표시
    _lockController.LockBootController(false);           // 잠금 부팅 상태
    if (_settingController.BirthDateField != null)
        _settingController.BirthDateField.Value = ProjectLucia.Settings.SettingsService.Current.profile.birthDate;
    _toggleManager.IsSetDownloadAgree((int)UISettingEnums.DownloadEnums.All);
}

public void SaveSettings()
{
    // [전환기] 신 상태가 원본 — PlayerPrefs 기록 전면 제거.
    ProjectLucia.Settings.SettingsService.Save();
}

public void ResetSettings()
{
    ProjectLucia.Settings.SettingsService.ResetToDefaults();
    LoadSettings();
}
```

`OnLive2DGUI`/`OnVoice`/`OnServer`/`OnEtc`/`OnGraphic` 메서드는 삭제(소비자는 LoadSettings뿐이었는지 `grep -n "OnLive2DGUI\|OnVoice()\|OnEtc()"` 로 확인 — OnGraphic은 DropdownManager가 부르므로 Task 9 형태로 유지하되 내부는 GraphicsPanel 호출 1줄).

주의: **ResetSettings의 구 `PlayerPrefs.DeleteAll()`은 절대 복원하지 말 것** — Reporter_* 등 외부 키까지 지웠던 과잉 동작이며, 신 구조에서는 ResetToDefaults가 대체한다.

- [x] **Step 4: 남은 isClick 메서드 스텁화** — 씬 persistent 이벤트 전용 진입점만 남긴다. 다음 메서드들의 본문을 비운다(`// 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지` 주석 1줄):
- `ToggleManager`: IsKeyboardInputController, IsMouseChaserController, IsTouchMotionController, IsWakeUpController, IsIdleMotionController, IsIdleMotionRandomController, IsDebugController, IsCaptureVisibleController, IsEmotion, IsThinkBalloon (+ `SetMotionCheck` 삭제 — 설치기의 UpdateIdleWidgets로 이관됨)
- `SideBarManager`: SetTalkFontSize, SetIdleMotionRandomMax, SetIdleMotionRandomMin, SetIdleMotionFixed, SetMinSendInterval (+ `GetIdleMotion*01` 3종 삭제 — 소비자였던 CallSettingData가 사라짐, `_idleMinSec/_idleMaxSec`와 Awake의 초기화 코드도 삭제)
- `DropdownManager`: SetMicDevice, SetBubbleText, SetRealtimePixel, SetUserGender, SetAlertNotification, SetIconFade
- `InputHandler`: SetUserName 등 설정 입력 관련 — **먼저 `grep -n "SetserverIP\|SetserverPort\|SetUserName" `으로 본문과 소비자를 읽고**, PlayerPrefs 기록 줄만 제거하고 표시 갱신 로직은 유지(완전 스텁화는 Stage 4에서).

단, `IsIdleMotionController`의 `_actionManager.IdleCharacterAction()` 호출은 대기 모션 즉시 반영 동작이므로 설치기의 해당 토글 onChanged 훅으로 옮긴다(UpdateIdleWidgets 뒤에 `gm.ActionManager.IdleCharacterAction();` 추가).

- [x] **Step 5: 컴파일 + 전체 테스트 → PASS. 미사용 경고 정리** — `Select-String -Path "$env:TEMP\lucia-tests.log" -Pattern "warning CS0414|warning CS0169"` 로 이번 수정 파일의 미사용 필드 확인 후 삭제.

- [x] **Step 6: 커밋** — `refactor(client): 설정 재구축 11 — 선언 바인딩 + Draft 커밋/취소, isClick 패턴 폐기 (Stage 3 완료)` (+ Co-Authored-By)

---

# Stage 4: 산재 PlayerPrefs 흡수 (Task 12~15)

공통 규칙: 각 파일에서 `PlayerPrefs.*` 호출을 `SettingsService.Current.<섹션>` 읽기/쓰기 + `SettingsService.Save()`로 바꾼다. 즉시 저장형 항목(트레이 토글, 창 드래그 종료 등)은 구 코드가 `PlayerPrefs.Save()`를 부르던 지점에서만 `Save()`를 부른다(매 프레임 저장 금지). 각 태스크 끝: 전체 테스트 PASS + 커밋.

### Task 12: DraggableWindow (창 위치·크기)

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/DraggableWindow.cs`

- [x] **Step 1: 본문 교체** — 파일을 읽고 PlayerPrefs 6개 지점을 교체한다.

로드(OnEnable, 구 `HasKey(PrefsKeyPrefix + "_X")` 분기):

```csharp
if (string.IsNullOrEmpty(PrefsKeyPrefix)) return;
ProjectLucia.Settings.SettingsService.EnsureInitialized();
var rect = ProjectLucia.Settings.SettingsService.Current.Window(PrefsKeyPrefix);
if (rect.hasPos)
{
    // (구 GetFloat _X/_Y 적용 코드와 동일 — 기존 적용 줄에 rect.x/rect.y 대입)
}
```

크기 로드(구 `HasKey(_W)`/`HasKey(_H)` 분기)도 동일하게 `rect.hasSize` + `rect.w/rect.h`.

위치 저장(구 SetFloat _X/_Y + Save 지점):

```csharp
if (string.IsNullOrEmpty(PrefsKeyPrefix)) return;
var rect = ProjectLucia.Settings.SettingsService.Current.Window(PrefsKeyPrefix);
rect.hasPos = true;
rect.x = _rt.position.x;
rect.y = _rt.position.y;
ProjectLucia.Settings.SettingsService.Save();
```

크기 저장(구 SetFloat _W/_H + Save 지점)도 동일하게 `hasSize/w/h`.

- [x] **Step 2: 전체 테스트 → PASS 후 커밋** — `refactor(client): 설정 재구축 12 — 창 위치·크기 Windows 섹션 이관` (+ Co-Authored-By)

### Task 13: 캐릭터 스케일·위치 (기록 주체 단일화)

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Live2D/CharacterScaleController.cs`
- Modify: `Assets/Scripts/ProjectLucia/Live2D/CharacterDragController.cs`
- Modify: `Assets/Scripts/ProjectLucia/Server/SaveController.cs` (SaveLive2DLocation/LoadLive2DLocation)

현재 위치 키(Live2D_X/Y/Z)를 3곳이 중복 기록한다. 신 구조: **SaveController.SaveLive2DLocation이 유일한 기록 경로**(이미 다른 두 곳이 이 메서드를 부르거나 동일 키를 직접 쓴다 — 직접 쓰는 곳은 호출로 교체).

- [x] **Step 1: SaveController 위치 저장/로드 교체**

```csharp
public void SaveLive2DLocation(Vector3 live2dLimitBounds)
{
    var ch = ProjectLucia.Settings.SettingsService.Current.character;
    ch.hasPosition = true;
    ch.posX = live2dLimitBounds.x;
    ch.posY = live2dLimitBounds.y;
    ch.posZ = live2dLimitBounds.z;
    ProjectLucia.Settings.SettingsService.Save();
}
```

`LoadLive2DLocation`: `PlayerPrefs.GetFloat("Live2D_X", worldCenter.x)` 3줄을 다음으로 교체(NaN 가드·화면 밖 복구 로직은 그대로 유지 — AppSettings.Normalize가 NaN이면 hasPosition을 내리지만 이중 방어 유지):

```csharp
var ch = ProjectLucia.Settings.SettingsService.Current.character;
float x = ch.hasPosition ? ch.posX : worldCenter.x;
float y = ch.hasPosition ? ch.posY : worldCenter.y;
float z = ch.hasPosition ? ch.posZ : worldCenter.z;
```

- [x] **Step 2: CharacterScaleController 교체** — 파일을 읽고:
- `FactorPrefsKey`/`LegacyPrefsKey` 로드 경로(LoadFactor): `SettingsService.Current.character.scaleFactor`가 0이 아니면 `ScaleMath.ClampFactor(scaleFactor)` 반환, 0이면 구 기본값 경로. legacy 마이그레이션 분기(구 `Live2DSizeValue` 읽기)는 삭제 — Stage 1 마이그레이션이 이미 처리했다.
- 저장(FlushSave/SetFloat(FactorPrefsKey)): `SettingsService.Current.character.scaleFactor = newFactor; SettingsService.Save();`
- 위치 직접 기록 3줄(`PlayerPrefs.SetFloat("Live2D_X"...)`)은 `Save.SaveLive2DLocation(Model.position);` 호출로 통일(이미 있는 분기 — else 갈래 제거).

- [x] **Step 3: CharacterDragController 교체** — `PlayerPrefs.SetFloat("Live2D_X"...)` 3줄 + Save를 `SaveController.SaveLive2DLocation(...)` 호출로 교체 (SaveController 참조는 GameManager.Instance.SaveController — 기존 참조 패턴 확인).

- [x] **Step 4: 전체 테스트 → PASS 후 커밋** — `refactor(client): 설정 재구축 13 — 캐릭터 스케일·위치 Character 섹션 이관, 기록 주체 단일화` (+ Co-Authored-By)

### Task 14: LockController (잠금·비밀번호)

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/LockController.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/GameManager.cs` (IsLockingOn/IsBootingLocked 읽기 지점)

- [x] **Step 1: LockController 교체** — 파일을 읽고 매핑 적용:

| 구 코드 | 신 코드 |
|---|---|
| `PlayerPrefs.SetInt(KeyIsLockingOn, 1); ... PlayerPrefs.Save();` | `SettingsService.Current.locking.lockingOn = true; SettingsService.Save();` |
| `PlayerPrefs.GetInt(KeyIsLockingOn, 0) == 1` | `SettingsService.Current.locking.lockingOn` |
| `PlayerPrefs.GetInt(KeyIsBootingLocked, 0)` 토글+Save | `locking.bootingLocked = !locking.bootingLocked; SettingsService.Save();` |
| `PlayerPrefs.GetString(KeyPwHash/KeyPwSalt, "")` | `locking.pwHash` / `locking.pwSalt` |
| `PlayerPrefs.SetString(KeyPwSalt/KeyPwHash, ...); Save();` | `locking.pwSalt = ...; locking.pwHash = ...; SettingsService.Save();` |
| legacy 평문(`KeyLegacyPassword`) 읽기·삭제 분기 | **삭제** — 마이그레이션이 키를 지웠고 평문 이관은 하지 않는다. 해시·솔트가 비어 있으면 구 코드의 `DefaultPassword` 폴백 경로를 그대로 탄다(파일을 읽고 폴백이 정확히 어떻게 동작하는지 확인 후 동일 동작 유지) |

키 상수 5개(`KeyIsLockingOn` 등)는 참조가 0이 되면 삭제.

- [x] **Step 2: GameManager 226행 부근** — `PlayerPrefs.GetInt("IsLockingOn"...)`/`GetInt("IsBootingLocked"...)` 읽기를 `SettingsService.Current.locking.lockingOn`/`bootingLocked`로 교체. 201~202행 `SavedGPUName` Delete/Set은 죽은 기능(SaveController가 매 저장마다 지우던 키) — `grep -rn "SavedGPUName\|ResultGPUName"` 으로 소비자 0 확인 후 두 줄과 관련 로직 삭제.

- [x] **Step 3: 전체 테스트 → PASS 후 커밋** — `refactor(client): 설정 재구축 14 — 잠금·비밀번호 Lock 섹션 이관` (+ Co-Authored-By)

### Task 15: 잔여 산재 지점 (InputHandler·ServerClient·UiRuntimeBootstrap·StatusDock 계열)

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/InputHandler.cs`
- Modify: `Assets/Scripts/ProjectLucia/Server/ServerClient.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs`

- [x] **Step 1: InputHandler** — `SetserverIP`/`SetserverPort`/`SetUserName`의 `PlayerPrefs.SetString(...)` 줄을 `SettingsService.Current.server.ip = ...`(각 필드) + `SettingsService.Save()`로 교체. 단, Stage 3 이후 이 값들은 Draft 바인딩이 이미 기록하므로, **파일을 읽고** 남은 역할(표시 갱신·검증)만 유지하고 저장 줄은 삭제가 맞는지 판단 — 바인딩 경로와 이중 기록이면 삭제.

- [x] **Step 2: ServerClient 837행 부근** — `PlayerPrefs.SetString("CallName", ...)`(+Save)을 `SettingsService.Current.voice.callName = ...; SettingsService.Save();`로 교체.

- [x] **Step 3: UiRuntimeBootstrap 795행 부근** — 트레이 상태등 도킹 토글의 `PlayerPrefs.SetInt("StatusDockLeft", ...)`(+Save)을 `SettingsService.Current.misc.statusDockLeft = ...; SettingsService.Save();`로 교체. 값 반전 로직은 유지. `StatusDock`(LateUpdate 변경 감지)은 SettingData.StatusDockLeft를 읽으므로 미러 갱신도 함께: `SettingData.StatusDockLeft = SettingsService.Current.misc.statusDockLeft;` (Stage 5에서 미러 삭제 시 직접 읽기로 전환됨).

- [x] **Step 4: 1차 코드 PlayerPrefs 잔존 0 확인**

```powershell
# ThirdParty·마이그레이션(PlayerPrefsSource) 제외하고 잔존 호출이 없어야 한다
```

`grep -rn "PlayerPrefs\." Assets/Scripts/ProjectLucia --include=*.cs` 실행 → 허용 목록: `ThirdParty/**`, `Settings/PlayerPrefsSource.cs`. 그 외 파일에서 나오면 이 태스크에서 마저 이관.

- [x] **Step 5: 전체 테스트 → PASS 후 커밋** — `refactor(client): 설정 재구축 15 — 산재 PlayerPrefs 전면 이관 (Stage 4 완료)` (+ Co-Authored-By)

---

# Stage 5: SettingData 제거 (Task 16~17)

### Task 16: RuntimeState 분리 + SettingData 읽기 지점 기계적 치환

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Settings/RuntimeState.cs`
- Modify: `SettingData.*`를 참조하는 1차 코드 전체 (37파일 중 ThirdParty 3파일 포함 — Reporter의 `SettingData.IsDebug` 참조도 치환)

- [x] **Step 1: RuntimeState 신설** — 저장되지 않는 런타임 상태만 분리:

```csharp
namespace ProjectLucia.Settings
{
    /// <summary>
    /// 저장되지 않는 세션 상태 — 구 SettingData의 비영속 필드 이관.
    /// 영속 설정은 SettingsService.Current, 여기는 앱 생명주기 동안만 유효한 플래그.
    /// </summary>
    public static class RuntimeState
    {
        public static bool IsStartMode;        // 부팅 시퀀스 진행 중
        public static bool IsIntroServer;      // 인트로 서버 연결 확인
        public static bool IsThink;            // 추론 모드 토글
        public static bool IsRealTalk;         // 리얼톡 모드 토글
        public static bool CanPressedPicture;  // 캡처 가능 상태
        public static bool IsExistedVad;       // VAD 모델 파일 존재
        public static string VadModelPath;     // VAD 모델 경로
    }
}
```

- [x] **Step 2: 치환 표 적용** — 아래 매핑으로 전 파일 기계적 치환. 파일 단위로 진행하고, 각 파일 치환 후 해당 파일에 `using ProjectLucia.Settings;` 추가 + `using ProjectLucia.Status;`가 다른 참조(UISettingEnums 등) 없이 SettingData만을 위한 것이었다면 제거.

편의 별칭: 치환 대상 코드가 길어지므로 각 파일 상단에서 `using S = ProjectLucia.Settings.SettingsService;`를 선언하고 `S.Current.*`로 쓴다.

| 구 (SettingData.) | 신 |
|---|---|
| IsInputKeyboard | S.Current.chat.keyboardInput |
| IsLookTarget | S.Current.character.lookTarget |
| L2dClicked | S.Current.character.touchMotion |
| IsIdleMotion / IsIdleMotionRandom | S.Current.character.idleMotion / .idleMotionRandom |
| IdleMotionRandomMax / Min / IdleMotionFixed | S.Current.character.idleRandomMax / .idleRandomMin / .idleFixed |
| IsThinkBalloon | S.Current.character.thinkBalloon |
| TalkingFontSize | S.Current.chat.talkingFontSize |
| BubbleTextValue | S.Current.chat.bubbleText |
| IsIconFade | S.Current.chat.iconFade |
| PresetIndex | S.Current.graphics.presetId |
| IsFrameLimit | S.Current.graphics.frameLimit |
| AntiIndex / IsVsync / IsMsaaQuality / IsSmaaQuality / IsAnisotropicFiltering / IsMipMap / IsRenderingPath / IsFxaaFastMode / IsFxaaAlphaKeep / IsDynamicResolution / IsJitterSpread / IsStaionaryBlending / IsMotionBlending / IsSharpness | S.Current.graphics.custom.{antiMode / vsync / msaaQuality / smaaQuality / anisotropic / mipmapLimit / renderingPath / fxaaFastMode / fxaaKeepAlpha / dynamicResolution / taaJitterSpread / taaStationaryBlending / taaMotionBlending / taaSharpness} |
| ServerIP / ServerPort | S.Current.server.ip / .port |
| MicDevice / IsCallNow / CallName | S.Current.voice.micDevice / .callNow / .callName |
| MinSendIntervalValue / RealTalkPixel / IsCaptureVisible | S.Current.desktop.minSendInterval / .realTalkPixel / .captureVisible |
| UserName / UserBirthDate / UserGender | S.Current.profile.userName / .birthDate / .gender |
| IsDebug / IsEmotion / AlertNotification / StatusDockLeft | S.Current.misc.debug / .emotion / .alertNotification / .statusDockLeft |
| IsStartMode / IsIntroServer / IsThink / IsRealTalk / CanPressedPicture / IsExistedVad / VadModelPath | RuntimeState.동명 필드 |

**쓰기 지점 주의:** `SettingData.X = ...` 대입은 대부분 미러·구 저장 경로의 잔재다. 치환 시 그대로 `S.Current.X = ...`로 옮기되, 설정창 편집 흐름(바인딩이 이미 기록)과 겹치는 대입은 삭제한다. 각 대입마다 "이 값은 어디서 확정되는가"를 확인하고, 즉시 저장형(구 코드가 곧이어 PlayerPrefs.Save를 부르던 곳)만 `S.Save()`를 유지한다.

**진행 방식:** `grep -ln "SettingData\." Assets/Scripts/ProjectLucia` 목록을 위에서부터 한 파일씩. 파일 수가 많으므로 5~8파일 단위로 컴파일 확인(테스트 명령) 후 중간 커밋 — `refactor(client): 설정 재구축 16-n — SettingData 치환 (파일군 목록)`.

- [x] **Step 3: 전체 테스트 → PASS 후 커밋**

### Task 17: SettingData·미러 삭제 + 최종 정리

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Status/SettingData.cs` (정적 클래스 삭제, DownloadUrl/DownloadSha1/GpuData 유지)
- Delete: `Assets/Scripts/ProjectLucia/GUI/SettingsUi/SettingDataMirror.cs`
- Modify: `Assets/Scripts/ProjectLucia/Status/UISettingEnums.cs` (죽은 enum 정리)
- Modify: `Assets/Scripts/ProjectLucia/Server/SaveController.cs` (전환기 GetPlayerPref 제거)

- [x] **Step 1: 참조 0 확인 후 삭제**
- `grep -rn "SettingData\." Assets/Scripts/ProjectLucia` → 0건 (ThirdParty 포함)
- `SettingData` 클래스 본체 삭제 (파일 내 `DownloadUrl`/`DownloadSha1`/`GpuData`는 유지 — 파일명이 어색해지면 `Status/DownloadInfo.cs`로 분리하고 SettingData.cs 삭제)
- `SettingDataMirror.cs` 삭제, `SaveController.GetPlayerPref`는 `SettingsService.EnsureInitialized()` 1줄만 남기거나 호출부(IntroFlowController)를 직접 EnsureInitialized로 바꾸고 메서드 삭제
- 미러 호출 지점(GameManager.Awake, SettingController 커밋/취소, UiRuntimeBootstrap StatusDock) 제거

- [x] **Step 2: UISettingEnums 정리** — 그래픽 값 enum(PresetListEnum/RenderingPathEnum/VsyncEnum/SMAAEnum/AntiListEnum)은 참조가 남으면 유지, GraphicsConfig 상수로 대체 가능한 것 확인 후 죽은 것만 삭제. 위젯 인덱스 enum(DropDownEnum 등)은 설치기·GraphicsPanelController가 아직 쓰므로 유지 — **삭제하지 말 것** (완전 제거는 씬 배열 재구성이 필요한 후속 공사).

- [x] **Step 3: 죽은 코드 최종 수색**

- `grep -rn "isClick" Assets/Scripts/ProjectLucia` → 남은 것은 씬 이벤트 스텁 시그니처뿐인지 확인
- `grep -rn "PlayerPrefs\." Assets/Scripts/ProjectLucia` → ThirdParty + PlayerPrefsSource만
- 테스트 로그의 `warning CS0169|CS0414` 정리

- [x] **Step 4: 전체 테스트 → PASS 후 커밋** — `refactor(client): 설정 재구축 17 — SettingData·미러 삭제, 전환 완료 (Stage 5 완료)` (+ Co-Authored-By)

---

## 최종 수동 스모크 체크리스트 (구현 완료 후 사용자와 함께)

앱 실기동 후:

1. **마이그레이션 1회**: 구 PlayerPrefs 값이 있는 상태에서 첫 부팅 → settings.json 생성, 기존 설정(프리셋·사용자 이름·잠금 등) 유지 확인. 레지스트리(HKCU\Software\...)에서 1차 키 삭제 확인(Reporter_* 잔존 확인).
2. **설정 저장/취소**: 설정창에서 값 변경 → 확인 → 재부팅 후 유지 / 값 변경 → 취소 → 원복(특히 그래픽 미리보기 원복).
3. **프리셋 전환**: VeryLow~Ultra 전환 시 세부 위젯 값·interactable 갱신, Custom 전환 시 편집 가능 + 저장된 커스텀 값 표시.
4. **커스텀 그래픽**: AA 모드 전환(패널 전환·MSAA 시 동적해상도 토글 표시), VSync 끔 → 프레임 제한 슬라이더 표시·FPS 반영.
5. **창·캐릭터**: 설정/로그 창 이동·리사이즈 후 재부팅 복원, 캐릭터 위치·스케일 복원, 화면 밖 → 중앙 복구.
6. **잠금**: 비밀번호 설정 → 잠금 → 해제, 부팅 잠금 토글 유지.
7. **settings.json 손상 내성**: 파일을 일부러 깨뜨리고 부팅 → .bak 생성 + 기본값 재생성 확인.
8. **트레이 즉시 저장형**: 상태등 도킹 토글 → 재부팅 유지.

---

## 완료 기록 (2026-08-14, 구현 완료)

**17개 태스크 전부 완료.** 커밋 범위 `caaf81a0..ba44b3b6` (~32커밋: 태스크 17 + 리뷰 보완 커밋 + docs). 각 태스크는 스펙 준수 리뷰 + 품질 리뷰 2단계를 통과했고, 지적 사항은 보완 커밋으로 흡수했다. 최종 통합 리뷰 판정: **머지 가능**(스모크 전제). 테스트 최종 상태: EditMode 244개 중 243 통과(유일 실패는 공사 전부터 있던 서드파티 OrtUnityEnvTest — 무관), Settings 스위트 39개 신설.

### 플랜 대비 주요 실측 편차 (전부 리뷰 판정 완료)

- **Task 5**: 마이그레이션에서 `DeleteLegacyKeys`가 `Save`보다 앞서던 플랜 결함 수정 — 저장 성사 확인(`File.Exists`) 후에만 레거시 키 삭제 (`122d07d9`, 본문 정정 메모 참조).
- **Task 9**: OnGraphic에 SetIconFade 유지·라벨 갱신 5종 추가·GetPlayerPref 동기화를 메서드 끝에 배치 등 편차 7건. 보완으로 그래픽 Draft 선도입(취소 복원), 리부트 경로 정합, Camera 지연 재해결, Apply 무변경 가드 (`0719288c`).
- **Task 10**: 단방향 미러가 비그래픽 설정을 되돌리는 결함 → 역방향 `CopyTo` 도입(이후 Task 11에서 바인딩으로 대체·삭제), 잠금 병존기 원복(기본값 0) + lock 4키 삭제 보류 (`7b0419e1`·`5aff84f9`).
- **Task 11**: 플랜 밖 실위험 2건 자체 발견·수정 — InputHandler `RemoveAllListeners`가 바인딩 전멸시키는 문제, 마이크 드롭다운 notify 오염. '이월 목록'(설정창 밖 Current 기록자를 커밋 시 Draft로 이월) 도입 (`93bac29a`).
- **Task 14**: 잠금 재이관 브리지(`ReconcileLegacyLockKeys`) — 최초 마이그레이션 스냅숏 이후 PlayerPrefs로 갱신된 잠금 상태를 흡수 후 키 삭제.
- **Task 15**: '서버 적용' 버튼이 Draft 값을 못 보는 결함 → 즉시 확정 경로(Draft→Current 승격) 복원 (`6ab18e98`).
- **Task 16**: Reporter(executionOrder -12000)가 GameManager보다 선행해 NRE — 초기화 자체 보증 추가 (`a15203b3`).

### 최종 리뷰 잔여 이슈 (후속 과제)

- **I1 (스모크 9번으로 판정)**: Custom 프리셋 시 `qualityLevel=3` 고정 적용 — 구 코드는 Custom에서 SetQualityLevel을 안 불러 직전 레벨 유지. Ultra→Custom 전환 시 비노출 항목(그림자 등) 하향 가능. 스모크에서 체감되면 수정 필요.
- **I3**: 이월 목록(SettingController.OnSettingsApply)이 수기 유지 — `CarryOverExternalFields` 순수 함수 추출 + 회귀 테스트 권장.
- **M3~M7**: Normalize 전 저장(무해), Window(id) 읽기 경로 부수효과, 재이관 브리지 수명 조건 주석, 스펙 문구 정정, 프리셋 해석 테스트 부재.
- `AlertNotificationEnums`는 코드 소비자 0 (NotificationMode 주석의 값 일치 계약만) — 삭제 후보.

### 08-15 스펙 대조 전수 감사 및 정리 (`4d22cec7`, 후속 커밋)

스펙 9절 전부를 4영역(데이터·저장·마이그레이션 / 그래픽 / 바인딩·Draft / 산재 키·SettingData)으로 나눠 HEAD 코드와 대조. 핵심 계약은 전부 확인됐고 실결함 2건 + 사소 항목을 정리했다. EditMode 267/266(신규 20).

- **실결함 수리 (`4d22cec7`)**: ① `TransparentApp` 빌드 전용 `Start`가 IntroScene 프레임 0에 `S.Current`를 읽어 NRE(설정 로드는 FadeIn 뒤) → `EnsureInitialized`. **에디터에선 `#if !UNITY_EDITOR`라 테스트로 못 잡는다 — 실빌드 스모크 필수.** ② '내 IP 조회'가 `.text` 대입만 해 onEndEdit 전용 바인딩이 Draft 미갱신 → 성공 시 `onEndEdit.Invoke`.
- **저장·마이그레이션 견고성**: `SettingsStore.Save`→bool(File.Exists 대체, 잠금 브리지도 동일), `Load(path, out LoadStatus)`로 IO 실패(Unreadable)와 손상(Corrupt) 분리 — Unreadable이면 파일·레거시를 손대지 않고 메모리 기본값으로만 기동; `ILegacySource.Flush`(PlayerPrefs.Save) 삭제 직후 호출; `HasLegacyData` 마커를 산재 키(캐릭터·창·잠금·프로필·서버…)까지 확장(설정창 미확정 설치본 누락 봉쇄).
- **후속 과제 해소**: I3 이월 목록 → `SettingsService.CarryOverExternalFields` 순수 함수 + 회귀 테스트 / M4 `AppSettings.FindWindow`(읽기 경로 항목 미생성) / M7 `GraphicsPresetLibrary.Resolve` 순수 해석 + 테스트 / `AlertNotificationEnums` 삭제 / `SaveController.GetPlayerPref`→`EnsureSettingsLoaded` 개명 / `ResetSettings`는 설정창 열림 시에만 BeginDraft + `OnReset` 리로드 직전 CancelDraft.
- **동작 변경 1건(의도)**: Custom '디퍼드'는 `GraphicsRules.EngineRenderingPath`로 `DeferredShading(3)`에 매핑 — 구 `(RenderingPath)2` 캐스팅은 구식 `DeferredLighting`이었다(프리셋은 전 Forward라 영향은 Custom 한정).
- **테스트 보강**: 삭제 목록 ⊇ 읽은 키 불변식, 죽은 키 15종 미읽기·전삭제, flush, Init 경유 정규화·손상 파일 종단 복구·읽기 불가 무손상 기동, Save 반환값·교체 실패 시 원본 보존, NaN 위치 가드, 렌더링 경로 매핑, 프리셋 해석, 이월 목록.
- **미해결로 남긴 것**: I1(Custom qualityLevel=3 고정 — 스모크 9 판정), 마이크 저장값 미반영(공사 전 동작), `bubbleText` 상한 미클램프(드롭다운이 흡수), MySQL 잔재 슬롯(공사 전 유산).

### 수동 스모크 최종 체크리스트 (본문 8항목 + 추가 7항목)

기존 1~8(마이그레이션 1회·저장/취소·프리셋 전환·커스텀 그래픽·창/캐릭터 복원·잠금·손상 내성·트레이 즉시 저장)에 추가:

9. **[우선] Custom 품질 레벨**: Ultra→Custom 전환 시 그림자·텍스처 체감 하향 여부 + settings.json의 `graphics.custom.qualityLevel` 확인 (I1 판정).
10. **[우선] 설정창 열어둔 채 외부 기록→확인/취소**: 창 드래그·캐릭터 드래그/휠·트레이 도킹·잠금 변경 후 확인/취소 각각 → 전부 유지되어야 함 (이월 목록 검증).
11. '서버 적용' 후 취소 → 재부팅: 새 IP 유지 (즉시 확정 경로). '서버 적용' 후 확인: 재접속 1회만.
12. VAD 미설치 상태에서 설정창 확인 → micDevice가 빈 값으로 덮이지 않음.
13. 설치 폴더 읽기 전용 → persistentDataPath 폴백 동작.
14. 병존기 설치본(레지스트리 잠금 4키 잔존)에서 부팅 → 잠금 유지 + 4키 소멸 (재이관 브리지).
15. 설정 초기화 후: 잠금 비밀번호 기본값(3545)·창 위치·스케일 초기화 — 구 DeleteAll과 동일한 의도된 동작인지 체감 확인.
16. 프리셋↔Custom 전환 시 TAA 숫자 라벨 일치, TAA 슬라이더 드래그 히칭 여부.

---

## 자기 검토 기록 (플랜 작성 시점)

- 스펙 커버리지: 스펙 1~9절 전부 태스크에 대응(1↔T1, 2↔T3~5, 3↔T7~9, 4·5↔T10~11, 6↔T12~15, 7↔T3·AppSettings.Normalize, 8↔각 태스크 테스트, 9↔Stage 구조).
- 미확정 지점은 전부 "grep으로 확인 후 진행" 단계로 명시(창 prefix 전수, InputHandler 소비자, GameManager 접근자 유무 등) — 실코드와 어긋나면 플랜이 아니라 실측이 우선.
- 병존기(Stage 2~4)의 이중 상태는 SettingDataMirror + "신 상태가 진실" 규칙으로 고정. Stage 경계마다 전체 테스트 PASS가 게이트.
