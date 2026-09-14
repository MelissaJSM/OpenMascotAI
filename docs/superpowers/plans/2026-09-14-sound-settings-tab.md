# 사운드 설정 탭 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 설정창에 '사운드' 탭(출력 장치·볼륨·소리 테스트·마이크)을 추가하고, 저장된 마이크가 부팅 때 적용되지 않던 결함을 고친다.

**Architecture:** 판정·옵션·곡선·파형은 순수 모델(`Layout/OutputDeviceModel`, `Settings/VolumeModel`·`MicDeviceModel`, `Audio/TestTone`, EditMode 테스트). 출력 장치는 비공개 WinRT `Windows.Media.Internal.AudioPolicyConfig`로 **이 프로세스의 앱별 기본 재생 장치**를 지정한다(`Windows/AppAudioEndpoint`, vtable 직접 호출). 구현 전에 실빌드 스파이크(Task 6)로 동작을 확인한다. 탭은 에디터 베이커(`SoundTabBaker`)가 페이지·템플릿을 굽고 기존 "마이크 설정" 카드를 옮기며, 행 조립·바인딩은 런타임 `SoundTabController`(자비스·음성 탭과 같은 템플릿 방식).

**Tech Stack:** Unity 6000.3.5f2(IL2CPP, Win64), C# 9, NUnit EditMode, Win32/COM/WinRT P/Invoke.

**Spec:** `docs/superpowers/specs/2026-09-14-sound-settings-tab-design.md`

**공통 명령** (Unity 에디터가 이 프로젝트를 열고 있지 않아야 한다 — 열려 있으면 사용자에게 닫아 달라고 요청):
- `UNITY="C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe"`, `CLIENT="C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client"`, `SCRATCH`=세션 스크래치패드.
- 컴파일+EditMode: `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testResults "$SCRATCH/editmode.xml" -logFile "$SCRATCH/editmode.log"` (**`-quit` 금지**). 기준선: 실패는 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티) 1건만 허용, 로그에 `error CS` 0.
- 특정 테스트만: 위 명령에 `-testFilter "<정규식>"`.
- 베이커: `"$UNITY" -batchmode -quit -projectPath "$CLIENT" -executeMethod OpenMascotAI.EditorTools.SoundTabBaker.Bake -logFile "$SCRATCH/bake.log"` → 로그에 `[SoundTabBaker] OK`.
- 빌드: `"$UNITY" -batchmode -quit -projectPath "$CLIENT" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "$SCRATCH/<dir>" -logFile "$SCRATCH/build.log"` → `[PlayerBuild] Succeeded`, 산출 `<dir>/OpenMascotAI.exe`.

**스펙 대비 조정** (계획 단계에서 코드 확인 후 결정):
1. 출력 장치 드롭다운·볼륨 슬라이더는 `DropDownEnum`/`ScrollbarEnum` 슬롯을 늘리지 않고 **런타임 템플릿**(`DropdownTemplate`·`SliderTemplate`) + `SoundTabController`가 `BindingSet`에 직접 등록한다(자비스·음성 탭 전례, 씬 목록 결합 없음).
2. 부팅 적용·미리보기 원복은 `LoadSettings` 명시 호출이 아니라 **바인딩 onChanged**로 한다 — `Binding.LoadFromSource`가 onChanged를 부르므로 부팅 LoadAll·설정창 열기·취소·확인이 모두 같은 경로를 탄다(글자 크기 미리보기와 같은 방식). 스펙 §4-4 "부팅" 항목과 §4-6이 이 방식으로 대체된다.
3. 21H2 이전 IID(`2a59116d-…`) 폴백은 두지 않는다. 19044 미만 Windows 10은 지원 종료이고, 이 PC에서 검증할 수 없는 vtable 호출은 엉뚱한 메서드를 부를 위험이 있다 → "지원 안 됨" 안내로 처리.
4. `AppAudioEndpoint`는 RCW(`[ComImport]`) 대신 **vtable 슬롯을 직접 호출**한다(IInspectable 마샬링을 IL2CPP에 기대지 않음). Task 6 스파이크가 IL2CPP에서 이 경로를 검증한다.
5. 진단용 `CoreAudio.ListProcessSessions(pid)`를 추가한다 — 스파이크 자동 판정과 소리 테스트 로그(실제로 어느 장치에 세션이 있는지)에 쓴다.
6. 음성 탭의 "마이크 설정" 카드(헤더 + 마이크 행)를 **카드째 이동**한다(헤더를 "마이크"로). 출력 카드 헤더는 "스피커".
7. 장치 경로 조립(`\\?\SWD#MMDEVAPI#{id}#{…}`)은 테스트를 위해 `OutputDeviceModel.ToEndpointPath/FromEndpointPath`에 둔다.
8. 자비스 오디오 도구(`SystemTools`·`CoreAudio`)를 앱별 지정 중 동작하도록 보정한다 — `CoreAudio.ProcessRenderRouted`로 가상화된 기본 장치를 감지하고, `set_audio_output`의 "이미 …" 지름길·되돌리기를 그 상태에서 건너뛰며, 볼륨·음소거 결과 문구에 "(캐릭터 출력 장치 기준)"을 덧붙인다(8927299).
9. 빠진 장치도 앱별 지정은 저장 id로 유지한다 — `Resolve`(목록 기준 장치 판정)와 별개로 `OutputDeviceModel.NeedsRoute`를 추가해 실제 적용 대상을 정한다(9a434f7, 리뷰 반영). Task 7의 "직전 적용 id와 비교" no-op 판정도 "Windows의 두 역할 지정과 비교"로 바뀐다.
10. 볼륨 믹서에 이미 걸려 있는 기존 앱별 지정을 첫 부팅에 한 번 가져온다(`SoundSettings.routeAdopted`, `SoundOutputApplier.AdoptPersistedRouteOnce`, `OutputDeviceModel.AdoptableRoute`) — 이 빌드 이전에 사용자가 볼륨 믹서로 직접 지정해 둔 장치를 사운드 탭이 못 본 척하지 않는다(사용자 결정 2026-09-14).
11. Task 5 WinRT 인터롭은 리뷰로 세 가지가 더 들어갔다 — `CoIncrementMTAUsage`로 프로세스 수명 동안 암시적 MTA 보장, `TryGetForCurrentProcess`가 멀티미디어·콘솔 두 역할을 각각 읽음(부분 지정 감지), `UnsupportedSuffix` 상수로 "이 Windows는 아예 지원 안 함" 오류만 가려냄(97c120d).

---

## File Structure

| 파일 | 역할 |
|---|---|
| Create `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Audio/TestTone.cs` | 소리 테스트 파형(두 음, 페이드) |
| Create `OpenMascotAI_Client/Assets/Tests/EditMode/TestToneTests.cs` | 위 테스트 |
| Create `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/VolumeModel.cs` | 볼륨 클램프·곡선·표시 |
| Create `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/MicDeviceModel.cs` | 저장 마이크 → 실제 장치 판정, 옵션 목록 |
| Create `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/VolumeModelTests.cs`, `MicDeviceModelTests.cs` | 위 테스트 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` | `SoundSettings`·`sound`·Normalize |
| Modify `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AppSettingsTests.cs` | sound 기본값·정화 테스트 |
| Create `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/OutputDeviceModel.cs` | 출력 장치 옵션·선택·폴백·장치 경로 |
| Create `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/OutputDeviceModelTests.cs` | 위 테스트 |
| Create `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/AppAudioEndpoint.cs` | 앱별 기본 재생 장치 지정/조회(WinRT vtable) |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/Native/CoreAudio.cs` | `ListProcessSessions(pid)`·`ProcessRenderRouted`(스펙 대비 조정 8) |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/SystemTools.cs` | 앱별 지정 중 출력·볼륨·음소거 도구 보정(스펙 대비 조정 8) |
| Create `OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/AudioDeviceMatchTests.cs` | 장치 이름 매칭·`DescribeOutputs` 테스트 |
| Create→Delete `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/SoundRouteSpike.cs` | 임시 스파이크(Task 6에서 삭제) |
| Create `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/SoundOutputApplier.cs` | 볼륨·출력 장치 적용(에디터 no-op) |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/MicrophoneRecord.cs` | 옵션 갱신 분리·저장 장치 적용·드롭다운 직접 반영 제거 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs` | `MicDeviceModel.Resolve` 사용 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GameManager.cs` | 부팅 시 저장 마이크 적용 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/SettingController.cs` | 확인 시 마이크 장치 적용 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs` | `TabsEnum.Sound = 4`, 이후 +1 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` | Order에 사운드, `ButtonHeight` 30 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/UpdateTabBaker.cs`, `DebugTabBaker.cs` | `TabIndex` 상수 +1 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/ControlSkinOriginals.cs` | `Nav_사운드` ColorBlock |
| Create `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SoundTabBaker.cs` | 사운드 탭 베이크 |
| Modify `OpenMascotAI_Client/Assets/Scenes/MainScene.unity` | 베이커 산출물 |
| Create `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SoundTabController.cs` | 행 조립·바인딩·소리 테스트·안내 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` | `OptionsRefreshing` 이벤트, 마이크 주석 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` | 마이크 카드 이동에 따른 참조 정리 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/PanelManager.cs` | 주석만(사운드 탭 인덱스) |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.Tabs.cs`, `UiRuntimeBootstrap.cs` | `WireSoundTab`(+ `AdoptPersistedRouteOnce` 호출, 스펙 대비 조정 10)·호출·탭 개수 주석 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs` | 가이드 한 줄 |

새 `.cs` 파일의 `.meta`는 Unity가 첫 배치 실행 때 만든다 — 커밋할 때 함께 `git add`.

---

### Task 0: 브랜치

- [x] `git checkout -b feature/sound-settings` (main 기준)

### Task 1: TestTone (순수 로직, TDD)

**Files:** Create `Audio/TestTone.cs`, `Tests/EditMode/TestToneTests.cs`

- [x] **Step 1: 실패하는 테스트 작성** — `Tests/EditMode/TestToneTests.cs`

```csharp
using System;
using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    public class TestToneTests
    {
        const int Rate = 48000;

        [Test]
        public void Generate_Length_IsSumOfBothTones()
        {
            int n1 = (int)(TestTone.FirstSec * Rate), n2 = (int)(TestTone.SecondSec * Rate);
            Assert.That(TestTone.Generate(Rate).Length, Is.EqualTo(n1 + n2));
        }

        [Test]
        public void Generate_PeakIsBounded_AndReached()
        {
            float max = 0f;
            foreach (var x in TestTone.Generate(Rate)) max = Math.Max(max, Math.Abs(x));
            Assert.That(max, Is.LessThanOrEqualTo(TestTone.Peak + 1e-6f));
            Assert.That(max, Is.GreaterThan(TestTone.Peak * 0.9f));
        }

        [Test]
        public void Generate_FadesToZeroAtEdgesAndJoin()
        {
            var data = TestTone.Generate(Rate);
            int n1 = (int)(TestTone.FirstSec * Rate);
            Assert.That(data[0], Is.EqualTo(0f).Within(1e-6f));
            Assert.That(data[n1 - 1], Is.EqualTo(0f).Within(1e-6f));
            Assert.That(data[n1], Is.EqualTo(0f).Within(1e-6f));
            Assert.That(data[data.Length - 1], Is.EqualTo(0f).Within(1e-6f));
        }

        [Test]
        public void Generate_InvalidRate_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => TestTone.Generate(0));
        }
    }
}
```

- [x] **Step 2: 실패 확인** — EditMode `-testFilter TestToneTests` → 컴파일 오류(`TestTone` 없음).

- [x] **Step 3: 구현** — `Audio/TestTone.cs`

```csharp
using System;

namespace OpenMascotAI.Audio
{
    /// <summary>
    /// 설정창 사운드 탭 '소리 테스트' 파형 — 짧은 두 음(660 Hz → 880 Hz), 각 음 앞뒤 10 ms 선형 페이드
    /// (스펙 2026-09-14 sound-settings §4-2). 모노 float[]만 만든다 — AudioClip 생성은 호출자(Unity 쪽).
    /// </summary>
    public static class TestTone
    {
        public const float Peak = 0.5f;
        public const float FirstHz = 660f, SecondHz = 880f;
        public const float FirstSec = 0.15f, SecondSec = 0.2f;
        const float FadeSec = 0.01f;

        public static float[] Generate(int sampleRate)
        {
            if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            int n1 = (int)(FirstSec * sampleRate), n2 = (int)(SecondSec * sampleRate);
            var data = new float[n1 + n2];
            WriteTone(data, 0, n1, FirstHz, sampleRate);
            WriteTone(data, n1, n2, SecondHz, sampleRate);
            return data;
        }

        static void WriteTone(float[] dst, int offset, int count, float hz, int sampleRate)
        {
            int fade = Math.Max(1, (int)(FadeSec * sampleRate));
            for (int i = 0; i < count; i++)
            {
                float env = 1f;
                if (i < fade) env = (float)i / fade;
                else if (i >= count - fade) env = (float)(count - 1 - i) / fade;
                dst[offset + i] = (float)(Math.Sin(2.0 * Math.PI * hz * i / sampleRate) * Peak * env);
            }
        }
    }
}
```

- [x] **Step 4: 통과 확인** — `-testFilter TestToneTests` → 4 passed.
- [x] **Step 5: 커밋** — `git add` 두 파일과 `.meta` → `feat(audio): 소리 테스트 파형 TestTone`

### Task 2: VolumeModel·MicDeviceModel (순수 로직, TDD)

**Files:** Create `Settings/VolumeModel.cs`, `Settings/MicDeviceModel.cs`, `Tests/EditMode/Settings/VolumeModelTests.cs`, `Tests/EditMode/Settings/MicDeviceModelTests.cs`

- [x] **Step 1: 실패하는 테스트 작성**

`Tests/EditMode/Settings/VolumeModelTests.cs`:

```csharp
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>사운드 탭 볼륨 — 저장값(슬라이더 0..1) 정화, AudioListener 곡선(v²), % 표시.</summary>
    public class VolumeModelTests
    {
        [Test]
        public void Clamp_NaN_Default_AndRange()
        {
            Assert.That(VolumeModel.Clamp(float.NaN), Is.EqualTo(VolumeModel.Default));
            Assert.That(VolumeModel.Clamp(-0.2f), Is.EqualTo(0f));
            Assert.That(VolumeModel.Clamp(1.7f), Is.EqualTo(1f));
            Assert.That(VolumeModel.Clamp(0.4f), Is.EqualTo(0.4f));
        }

        [Test]
        public void ToListenerVolume_IsSquared()
        {
            Assert.That(VolumeModel.ToListenerVolume(0f), Is.EqualTo(0f));
            Assert.That(VolumeModel.ToListenerVolume(0.5f), Is.EqualTo(0.25f).Within(1e-6f));
            Assert.That(VolumeModel.ToListenerVolume(1f), Is.EqualTo(1f));
            Assert.That(VolumeModel.ToListenerVolume(float.NaN), Is.EqualTo(1f));
        }

        [Test]
        public void Percent_AndDisplay()
        {
            Assert.That(VolumeModel.Percent(0.254f), Is.EqualTo(25));
            Assert.That(VolumeModel.Percent(0.256f), Is.EqualTo(26));
            Assert.That(VolumeModel.Percent(1f), Is.EqualTo(100));
            Assert.That(VolumeModel.Display(0.5f), Is.EqualTo("50%"));
        }
    }
}
```

`Tests/EditMode/Settings/MicDeviceModelTests.cs`:

```csharp
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>저장된 마이크 이름 → 실제 녹음 장치(null = 시스템 기본) 판정과 드롭다운 옵션.</summary>
    public class MicDeviceModelTests
    {
        const string Def = "Default microphone";
        static readonly string[] Devices = { "USB Mic", "Realtek Mic" };

        [TestCase("")]
        [TestCase(null)]
        [TestCase("default")]
        [TestCase(Def)]
        public void Resolve_DefaultForms_AreSystemDefault(string saved)
        {
            Assert.That(MicDeviceModel.Resolve(saved, Def, Devices, out bool missing), Is.Null);
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Resolve_Present_ReturnsDevice()
        {
            Assert.That(MicDeviceModel.Resolve("USB Mic", Def, Devices, out bool missing), Is.EqualTo("USB Mic"));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Resolve_Absent_SystemDefaultAndMissing()
        {
            Assert.That(MicDeviceModel.Resolve("Bluetooth", Def, Devices, out bool missing), Is.Null);
            Assert.That(missing, Is.True);
            Assert.That(MicDeviceModel.Resolve("USB Mic", Def, null, out missing), Is.Null);
            Assert.That(missing, Is.True);
        }

        [Test]
        public void BuildOptions_DefaultThenDevices_SkipsEmpty()
        {
            Assert.That(MicDeviceModel.BuildOptions(Def, new[] { "USB Mic", "", null, "Realtek Mic" }),
                Is.EqualTo(new[] { Def, "USB Mic", "Realtek Mic" }));
            Assert.That(MicDeviceModel.BuildOptions(Def, null), Is.EqualTo(new[] { Def }));
        }
    }
}
```

- [x] **Step 2: 실패 확인** — `-testFilter "VolumeModelTests|MicDeviceModelTests"` → 컴파일 오류.

- [x] **Step 3: 구현**

`Settings/VolumeModel.cs`:

```csharp
using System;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 사운드 탭 볼륨(스펙 2026-09-14 sound-settings §4-2). 저장값은 슬라이더 값 0..1 그대로이고,
    /// 실제 AudioListener.volume에는 체감 곡선 v²를 적용한다(선형 진폭은 위쪽 절반이 거의 같게 들린다).
    /// AudioSource.volume을 쓰지 않는 이유: 립싱크(GetOutputData) 입력까지 작아진다.
    /// </summary>
    public static class VolumeModel
    {
        public const float Default = 1f;

        public static float Clamp(float v) => float.IsNaN(v) ? Default : (v < 0f ? 0f : (v > 1f ? 1f : v));

        public static float ToListenerVolume(float slider)
        {
            float v = Clamp(slider);
            return v * v;
        }

        public static int Percent(float slider) => (int)Math.Round(Clamp(slider) * 100f, MidpointRounding.AwayFromZero);

        public static string Display(float slider) => Percent(slider) + "%";
    }
}
```

`Settings/MicDeviceModel.cs`:

```csharp
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 마이크 장치 선택 규칙(스펙 2026-09-14 sound-settings §4-7) — 메인 마이크(MicrophoneRecord)와
    /// 화자 등록 샘플러(UtteranceSampler)가 같은 판정을 쓴다. 저장값은 드롭다운 라벨(장치 이름) 문자열이고,
    /// ""·"default"(기본값)·기본 라벨은 시스템 기본 장치(null)다. 목록에 없으면 시스템 기본 + missing.
    /// </summary>
    public static class MicDeviceModel
    {
        public const string LegacyDefault = "default";

        public static string Resolve(string saved, string defaultLabel, IEnumerable<string> available, out bool missing)
        {
            missing = false;
            if (string.IsNullOrEmpty(saved) || saved == LegacyDefault || saved == defaultLabel) return null;
            if (available != null)
                foreach (var d in available)
                    if (d == saved) return saved;
            missing = true;
            return null;
        }

        public static List<string> BuildOptions(string defaultLabel, IEnumerable<string> devices)
        {
            var options = new List<string> { defaultLabel };
            if (devices != null)
                foreach (var d in devices)
                    if (!string.IsNullOrEmpty(d)) options.Add(d);
            return options;
        }
    }
}
```

- [x] **Step 4: 통과 확인** — `-testFilter "VolumeModelTests|MicDeviceModelTests"` → 전부 통과(10건).
- [x] **Step 5: 커밋** — `feat(settings): 볼륨 곡선·마이크 장치 판정 모델`

### Task 3: 설정 필드 `sound`

**Files:** Modify `Settings/AppSettings.cs`, `Tests/EditMode/Settings/AppSettingsTests.cs`

- [x] **Step 1: 테스트** — `Desktop_TargetMonitor_DefaultsToEmpty` 테스트 앞에 추가:

```csharp
        [Test]
        public void Sound_Defaults()
        {
            var s = new AppSettings();
            Assert.That(s.sound.outputDeviceId, Is.EqualTo(""));
            Assert.That(s.sound.outputDeviceName, Is.EqualTo(""));
            Assert.That(s.sound.volume, Is.EqualTo(1f));
        }

        [Test]
        public void Sound_MissingInJson_Defaults()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":4,\"voice\":{\"micDevice\":\"USB Mic\"}}");
            Assert.That(s.sound, Is.Not.Null);
            Assert.That(s.sound.outputDeviceId, Is.EqualTo(""));
            Assert.That(s.sound.volume, Is.EqualTo(1f));
        }

        [Test]
        public void Normalize_Sound_CorruptValues()
        {
            var s = new AppSettings();
            s.sound.volume = float.NaN;
            s.sound.outputDeviceId = null;
            s.sound.outputDeviceName = "헤드셋";
            s.Normalize();
            Assert.That(s.sound.volume, Is.EqualTo(1f));
            Assert.That(s.sound.outputDeviceId, Is.EqualTo(""));
            Assert.That(s.sound.outputDeviceName, Is.EqualTo(""));

            s.sound.volume = 1.7f;
            s.Normalize();
            Assert.That(s.sound.volume, Is.EqualTo(1f));

            s.sound = null;
            s.Normalize();
            Assert.That(s.sound, Is.Not.Null);
        }
```

- [x] **Step 2: 구현** — `AppSettings.cs`

`VoiceSettings` 클래스 다음에:

```csharp
    /// <summary>사운드 탭(스펙 2026-09-14 sound-settings §4-1). 마이크는 voice.micDevice에 그대로 둔다.</summary>
    [Serializable]
    public class SoundSettings
    {
        public string outputDeviceId = "";    // "" = 시스템 기본 장치. IMMDevice id — SoundOutputApplier가 앱별 기본 장치로 지정
        public string outputDeviceName = "";  // 저장 시점의 친숙한 이름 — 장치가 빠졌을 때 "(연결 안 됨)" 라벨용
        public float volume = VolumeModel.Default;   // 슬라이더 값 0..1 (곡선 적용 전)
    }
```

`AppSettings` 필드 목록의 `public VoiceSettings voice = new VoiceSettings();` 다음 줄:

```csharp
        public SoundSettings sound = new SoundSettings();
```

`Normalize()`의 `voice.speakerThreshold = …;` 문장 다음:

```csharp
            if (sound == null) sound = new SoundSettings();
            sound.volume = VolumeModel.Clamp(sound.volume);
            if (sound.outputDeviceId == null) sound.outputDeviceId = "";
            if (sound.outputDeviceName == null || sound.outputDeviceId.Length == 0) sound.outputDeviceName = "";
```

- [x] **Step 3:** `-testFilter "AppSettingsTests|SettingsServiceTests"` → 전부 통과.
- [x] **Step 4: 커밋** — `feat(settings): sound 설정 섹션(출력 장치·볼륨)`

### Task 4: OutputDeviceModel (순수 로직, TDD)

**Files:** Create `Layout/OutputDeviceModel.cs`, `Tests/EditMode/Layout/OutputDeviceModelTests.cs`

- [x] **Step 1: 실패하는 테스트 작성**

```csharp
using NUnit.Framework;

namespace OpenMascotAI.Layout.Tests
{
    public class OutputDeviceModelTests
    {
        const string Speaker = "{0.0.0.00000000}.{aaaa}";
        const string Headset = "{0.0.0.00000000}.{bbbb}";
        const string Hdmi = "{0.0.0.00000000}.{cccc}";

        static readonly OutputDeviceModel.Device[] Devices =
        {
            new OutputDeviceModel.Device(Speaker, "스피커(Realtek)"),
            new OutputDeviceModel.Device(Headset, "헤드셋"),
        };

        [Test]
        public void Build_DefaultFirst_ThenDevices()
        {
            var o = OutputDeviceModel.Build(Devices, "", "");
            Assert.That(o.Labels, Is.EqualTo(new[] { OutputDeviceModel.DefaultLabel, "스피커(Realtek)", "헤드셋" }));
            Assert.That(o.Ids, Is.EqualTo(new[] { "", Speaker, Headset }));
            Assert.That(o.Names, Is.EqualTo(new[] { "", "스피커(Realtek)", "헤드셋" }));
        }

        [Test]
        public void Build_DuplicateAndEmptyNames()
        {
            var o = OutputDeviceModel.Build(new[]
            {
                new OutputDeviceModel.Device(Speaker, "모니터"),
                new OutputDeviceModel.Device(Headset, "모니터"),
                new OutputDeviceModel.Device(Hdmi, ""),
                new OutputDeviceModel.Device("", "id 없음"),
            }, "", "");
            Assert.That(o.Labels, Is.EqualTo(new[] { OutputDeviceModel.DefaultLabel, "모니터", "모니터 (2)", OutputDeviceModel.UnknownName }));
        }

        [Test]
        public void Build_SavedMissing_AppendsMissingOption()
        {
            var o = OutputDeviceModel.Build(Devices, Hdmi, "HDMI TV");
            Assert.That(o.Labels[o.Labels.Count - 1], Is.EqualTo("HDMI TV" + OutputDeviceModel.MissingSuffix));
            Assert.That(o.Ids[o.Ids.Count - 1], Is.EqualTo(Hdmi));
            Assert.That(o.Names[o.Names.Count - 1], Is.EqualTo("HDMI TV"));
            Assert.That(OutputDeviceModel.IndexOfId(o, Hdmi), Is.EqualTo(3));
        }

        [Test]
        public void Build_SavedMissingWithoutName_UsesUnknown()
        {
            var o = OutputDeviceModel.Build(null, Hdmi, null);
            Assert.That(o.Labels, Is.EqualTo(new[] { OutputDeviceModel.DefaultLabel, OutputDeviceModel.UnknownName + OutputDeviceModel.MissingSuffix }));
        }

        [Test]
        public void Build_SavedFound_CaseInsensitive_NoMissingOption()
        {
            var o = OutputDeviceModel.Build(Devices, Headset.ToUpperInvariant(), "헤드셋");
            Assert.That(o.Labels.Count, Is.EqualTo(3));
            Assert.That(OutputDeviceModel.IndexOfId(o, Headset.ToUpperInvariant()), Is.EqualTo(2));
        }

        [Test]
        public void IndexOfId_EmptyOrUnknown_IsDefault()
        {
            var o = OutputDeviceModel.Build(Devices, "", "");
            Assert.That(OutputDeviceModel.IndexOfId(o, ""), Is.EqualTo(0));
            Assert.That(OutputDeviceModel.IndexOfId(o, null), Is.EqualTo(0));
            Assert.That(OutputDeviceModel.IndexOfId(o, Hdmi), Is.EqualTo(0));
            Assert.That(OutputDeviceModel.IndexOfId(null, Speaker), Is.EqualTo(0));
        }

        [Test]
        public void Resolve_FoundMissingEmpty()
        {
            Assert.That(OutputDeviceModel.Resolve(Devices, Headset, out bool missing), Is.EqualTo(Headset));
            Assert.That(missing, Is.False);
            Assert.That(OutputDeviceModel.Resolve(Devices, Hdmi, out missing), Is.EqualTo(""));
            Assert.That(missing, Is.True);
            Assert.That(OutputDeviceModel.Resolve(Devices, "", out missing), Is.EqualTo(""));
            Assert.That(missing, Is.False);
            Assert.That(OutputDeviceModel.Resolve(null, Speaker, out missing), Is.EqualTo(""));
            Assert.That(missing, Is.True);
        }

        [Test]
        public void EndpointPath_RoundTrip()
        {
            string path = OutputDeviceModel.ToEndpointPath(Headset);
            Assert.That(path, Is.EqualTo(@"\\?\SWD#MMDEVAPI#" + Headset + "#{e6327cad-dcec-4949-ae8a-991e976a79d2}"));
            Assert.That(OutputDeviceModel.FromEndpointPath(path), Is.EqualTo(Headset));
            Assert.That(OutputDeviceModel.ToEndpointPath(""), Is.EqualTo(""));
            Assert.That(OutputDeviceModel.FromEndpointPath(null), Is.EqualTo(""));
            Assert.That(OutputDeviceModel.FromEndpointPath(Headset), Is.EqualTo(Headset));
        }
    }
}
```

- [x] **Step 2: 실패 확인** — `-testFilter OutputDeviceModelTests` → 컴파일 오류.

- [x] **Step 3: 구현** — `Layout/OutputDeviceModel.cs`

```csharp
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 사운드 탭 출력 장치 선택 — 순수 로직(스펙 2026-09-14 sound-settings §4-2).
    /// 저장값은 IMMDevice id("" = 시스템 기본)와 저장 시점 이름. 드롭다운 옵션은 [시스템 기본, 장치…]이고,
    /// 저장 장치가 빠져 있으면 "이름 (연결 안 됨)" 옵션을 끝에 붙여 선택을 보여 준다(설정값은 보존).
    /// 실제 적용할 장치는 Resolve — 빠진 장치는 시스템 기본으로 폴백한다.
    /// </summary>
    public static class OutputDeviceModel
    {
        public const string DefaultLabel = "시스템 기본 장치";
        public const string MissingSuffix = " (연결 안 됨)";
        public const string UnknownName = "알 수 없는 장치";

        const string EndpointPrefix = @"\\?\SWD#MMDEVAPI#";
        const string RenderInterfaceSuffix = "#{e6327cad-dcec-4949-ae8a-991e976a79d2}";   // KSCATEGORY_AUDIO render 인터페이스

        public readonly struct Device
        {
            public readonly string Id, Name;

            public Device(string id, string name)
            {
                Id = id; Name = name;
            }
        }

        /// <summary>드롭다운 옵션 — 같은 인덱스의 라벨·id·이름.</summary>
        public sealed class Options
        {
            public readonly List<string> Labels = new List<string>();
            public readonly List<string> Ids = new List<string>();
            public readonly List<string> Names = new List<string>();

            internal void Add(string label, string id, string name)
            {
                Labels.Add(label); Ids.Add(id); Names.Add(name);
            }
        }

        public static Options Build(IReadOnlyList<Device> devices, string savedId, string savedName)
        {
            var o = new Options();
            o.Add(DefaultLabel, "", "");
            bool found = string.IsNullOrEmpty(savedId);
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            if (devices != null)
                foreach (var d in devices)
                {
                    if (string.IsNullOrEmpty(d.Id)) continue;
                    string name = string.IsNullOrEmpty(d.Name) ? UnknownName : d.Name;
                    seen.TryGetValue(name, out int n);
                    seen[name] = ++n;
                    o.Add(n == 1 ? name : $"{name} ({n})", d.Id, name);
                    if (SameId(d.Id, savedId)) found = true;
                }
            if (!found)
                o.Add((string.IsNullOrEmpty(savedName) ? UnknownName : savedName) + MissingSuffix, savedId, savedName ?? "");
            return o;
        }

        /// <summary>저장 id의 옵션 인덱스. ""·못 찾음·옵션 없음은 0(시스템 기본).</summary>
        public static int IndexOfId(Options options, string savedId)
        {
            if (options == null || string.IsNullOrEmpty(savedId)) return 0;
            for (int i = 1; i < options.Ids.Count; i++)
                if (SameId(options.Ids[i], savedId)) return i;
            return 0;
        }

        /// <summary>실제 적용할 장치 id("" = 시스템 기본). <paramref name="missing"/> = 저장 장치가 목록에 없음.</summary>
        public static string Resolve(IReadOnlyList<Device> devices, string savedId, out bool missing)
        {
            missing = false;
            if (string.IsNullOrEmpty(savedId)) return "";
            if (devices != null)
                foreach (var d in devices)
                    if (SameId(d.Id, savedId)) return d.Id;
            missing = true;
            return "";
        }

        /// <summary>IMMDevice id → AudioPolicyConfig가 받는 장치 인터페이스 경로. "" → "".</summary>
        public static string ToEndpointPath(string deviceId)
            => string.IsNullOrEmpty(deviceId) ? "" : EndpointPrefix + deviceId + RenderInterfaceSuffix;

        /// <summary>장치 인터페이스 경로 → IMMDevice id. 접두·접미가 없으면 그대로 돌려준다.</summary>
        public static string FromEndpointPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string s = path.StartsWith(EndpointPrefix, StringComparison.OrdinalIgnoreCase) ? path.Substring(EndpointPrefix.Length) : path;
            int suffix = s.IndexOf("#{", StringComparison.Ordinal);
            return suffix >= 0 ? s.Substring(0, suffix) : s;
        }

        static bool SameId(string a, string b)
            => !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
```

- [x] **Step 4: 통과 확인** — `-testFilter OutputDeviceModelTests` → 8 passed.
- [x] **Step 5: 커밋** — `feat(layout): 출력 장치 옵션·폴백·장치 경로 모델`

### Task 5: 앱별 출력 장치 인터롭 + 세션 진단

**Files:** Create `Windows/AppAudioEndpoint.cs`, Modify `Jarvis/Tools/Native/CoreAudio.cs`

- [x] **Step 1: AppAudioEndpoint.cs**

```csharp
using System;
using System.Runtime.InteropServices;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// 이 프로세스의 앱별 기본 재생 장치(Windows 설정 > 소리 > 볼륨 믹서의 앱별 "출력 장치") —
    /// 비공개 WinRT 팩토리 Windows.Media.Internal.AudioPolicyConfig(스펙 2026-09-14 sound-settings §4-3).
    /// Unity에는 출력 장치 API가 없어, OS가 우리 프로세스의 스트림을 고른 장치로 보내게 한다(EarTrumpet과 같은 방식).
    ///
    /// · IID는 Windows 10 21H2(19044)부터의 것만 쓴다 — 그 이전 빌드는 지원 종료이고, 확인할 수 없는 vtable을
    ///   부르면 엉뚱한 메서드가 불린다. 팩토리를 못 얻으면 "지원 안 됨"으로 실패한다.
    /// · RCW 대신 vtable 슬롯을 직접 부른다(IInspectable 마샬링을 IL2CPP에 기대지 않는다). 슬롯 순서가 곧 ABI —
    ///   IUnknown 3 + IInspectable 3 + 쓰지 않는 메서드 19개 뒤에 SetPersistedDefaultAudioEndpoint(25)·Get…(26).
    /// · 지정은 Windows에 exe 경로 기준으로 영속된다 — 시스템 기본은 빈 HSTRING으로 지운다.
    /// </summary>
    public static class AppAudioEndpoint
    {
        const string ClassId = "Windows.Media.Internal.AudioPolicyConfig";
        static readonly Guid FactoryIid = new Guid("ab3d4648-e242-459f-b02f-541c70306324");
        const int ERender = 0, ERoleConsole = 0, ERoleMultimedia = 1;
        const int SlotRelease = 2, SlotSetPersisted = 25, SlotGetPersisted = 26;
        const int CoENotInitialized = unchecked((int)0x800401F0);
        const int RoInitMultithreaded = 1;

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint ReleaseFn(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetPersistedFn(IntPtr self, uint processId, int flow, int role, IntPtr deviceId);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetPersistedFn(IntPtr self, uint processId, int flow, int role, out IntPtr deviceId);

        [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr activatableClassId, ref Guid iid, out IntPtr factory);
        [DllImport("combase.dll")] static extern int RoInitialize(int initType);
        [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string source, uint length, out IntPtr hstring);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr hstring);
        [DllImport("combase.dll")] static extern IntPtr WindowsGetStringRawBuffer(IntPtr hstring, out uint length);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();

        public static int CurrentProcessId => (int)GetCurrentProcessId();

        /// <summary>이 프로세스의 재생 장치를 지정한다(콘솔·멀티미디어 역할). deviceId ""/null = 지정 해제(시스템 기본).</summary>
        public static bool TrySetForCurrentProcess(string deviceId, out string error)
        {
            IntPtr factory = IntPtr.Zero, hDevice = IntPtr.Zero;
            try
            {
                if (!TryGetFactory(out factory, out error)) return false;
                string path = OutputDeviceModel.ToEndpointPath(deviceId);
                if (path.Length > 0)
                {
                    int hrStr = WindowsCreateString(path, (uint)path.Length, out hDevice);
                    if (hrStr != 0) { error = Hr("WindowsCreateString", hrStr); return false; }
                }
                var set = Slot<SetPersistedFn>(factory, SlotSetPersisted);
                uint pid = GetCurrentProcessId();
                foreach (int role in new[] { ERoleConsole, ERoleMultimedia })
                {
                    int hr = set(factory, pid, ERender, role, hDevice);
                    if (hr != 0) { error = Hr("SetPersistedDefaultAudioEndpoint", hr); return false; }
                }
                error = null;
                return true;
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                return false;
            }
            finally
            {
                if (hDevice != IntPtr.Zero) WindowsDeleteString(hDevice);
                ReleaseCom(factory);
            }
        }

        /// <summary>현재 지정된 재생 장치 id(멀티미디어 역할). 지정 없음 = "".</summary>
        public static bool TryGetForCurrentProcess(out string deviceId, out string error)
        {
            deviceId = "";
            IntPtr factory = IntPtr.Zero, hDevice = IntPtr.Zero;
            try
            {
                if (!TryGetFactory(out factory, out error)) return false;
                var get = Slot<GetPersistedFn>(factory, SlotGetPersisted);
                int hr = get(factory, GetCurrentProcessId(), ERender, ERoleMultimedia, out hDevice);
                if (hr != 0) { error = Hr("GetPersistedDefaultAudioEndpoint", hr); return false; }
                if (hDevice != IntPtr.Zero)
                {
                    IntPtr raw = WindowsGetStringRawBuffer(hDevice, out uint length);
                    deviceId = OutputDeviceModel.FromEndpointPath(raw == IntPtr.Zero ? "" : Marshal.PtrToStringUni(raw, (int)length));
                }
                error = null;
                return true;
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                return false;
            }
            finally
            {
                if (hDevice != IntPtr.Zero) WindowsDeleteString(hDevice);
                ReleaseCom(factory);
            }
        }

        static bool TryGetFactory(out IntPtr factory, out string error)
        {
            factory = IntPtr.Zero;
            IntPtr hClass = IntPtr.Zero;
            try
            {
                int hr = WindowsCreateString(ClassId, (uint)ClassId.Length, out hClass);
                if (hr != 0) { error = Hr("WindowsCreateString", hr); return false; }
                var iid = FactoryIid;
                hr = RoGetActivationFactory(hClass, ref iid, out factory);
                if (hr == CoENotInitialized)
                {
                    RoInitialize(RoInitMultithreaded);   // 이 스레드에 COM이 없을 때만 — 이미 STA면 위 호출이 성공한다
                    hr = RoGetActivationFactory(hClass, ref iid, out factory);
                }
                if (hr != 0 || factory == IntPtr.Zero)
                {
                    factory = IntPtr.Zero;
                    error = Hr("RoGetActivationFactory", hr) + " — 이 Windows 빌드는 앱별 출력 장치를 지원하지 않습니다";
                    return false;
                }
                error = null;
                return true;
            }
            finally
            {
                if (hClass != IntPtr.Zero) WindowsDeleteString(hClass);
            }
        }

        static T Slot<T>(IntPtr com, int slot) where T : class
        {
            IntPtr vtable = Marshal.ReadIntPtr(com);
            IntPtr fn = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
        }

        static void ReleaseCom(IntPtr com)
        {
            if (com == IntPtr.Zero) return;
            try { Slot<ReleaseFn>(com, SlotRelease)(com); } catch { /* 해제 실패는 누수일 뿐 — 호출자를 막지 않는다 */ }
        }

        static string Hr(string what, int hr) => $"{what} 0x{hr:X8}";
    }
}
```

- [x] **Step 2: CoreAudio.ListProcessSessions** — `CoreAudio.cs`의 `// ── 공개 API ──` 구역, `SetAppVolume` 메서드 다음에:

```csharp
        public sealed class ProcessSession { public string DeviceId; public string DeviceName; public bool Active; }

        /// <summary>
        /// pid의 오디오 세션이 올라간 재생 장치 목록 — 앱별 출력 장치가 실제로 적용됐는지 확인하는 진단용
        /// (스펙 2026-09-14 sound-settings §7). Unity는 오디오 스트림을 늘 열어 두므로 활성 세션 = 지금 소리가 나가는 장치.
        /// </summary>
        public static System.Collections.Generic.List<ProcessSession> ListProcessSessions(int pid)
        {
            var result = new System.Collections.Generic.List<ProcessSession>();
            foreach (var dev in ListRenderDevices())
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                object mgrObj = null; IMMDevice device = null; IAudioSessionEnumerator sessions = null;
                try
                {
                    if (enumerator.GetDevice(dev.Id, out device) != 0 || device == null) continue;
                    var iid = typeof(IAudioSessionManager2).GUID;
                    if (device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out mgrObj) != 0 || mgrObj == null) continue;
                    if (((IAudioSessionManager2)mgrObj).GetSessionEnumerator(out sessions) != 0 || sessions == null) continue;
                    if (sessions.GetCount(out int count) != 0) continue;
                    for (int i = 0; i < count; i++)
                    {
                        object sessionObj = null;
                        try
                        {
                            if (sessions.GetSession(i, out sessionObj) != 0 || sessionObj == null) continue;
                            var ctl = sessionObj as IAudioSessionControl2;
                            if (ctl == null || ctl.GetProcessId(out int sessionPid) != 0 || sessionPid != pid) continue;
                            ctl.GetState(out int state);
                            result.Add(new ProcessSession { DeviceId = dev.Id, DeviceName = dev.Name, Active = state == 1 /* AudioSessionStateActive */ });
                        }
                        catch { /* 세션 하나가 사라졌을 뿐 */ }
                        finally { Release(sessionObj); }
                    }
                }
                catch { /* 장치 하나 실패가 목록 전체를 막지 않게 */ }
                finally { Release(sessions); Release(mgrObj); Release(device); Release(enumerator); }
            }
            return result;
        }
```

- [x] **Step 3:** 컴파일+EditMode 전체 → `error CS` 0, 기준선 유지.
- [x] **Step 4: 커밋** — `feat(windows): 앱별 출력 장치 인터롭·오디오 세션 진단`

### Task 6: 실빌드 스파이크 (게이트)

**Files:** Create→Delete `Windows/SoundRouteSpike.cs`, Modify `docs/superpowers/specs/2026-09-14-sound-settings-tab-design.md` §7

- [x] **Step 1: 임시 하네스** — `Windows/SoundRouteSpike.cs`

```csharp
using System;
using System.Collections;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.Jarvis.Tools.Native;
using UnityEngine;

namespace OpenMascotAI.Windows
{
    /// <summary>임시 — 스펙 2026-09-14 sound-settings §7 스파이크. 실빌드에서 -soundspike / -soundspike-keep / -soundspike-check로만 동작. Task 6 끝에 삭제.</summary>
    public sealed class SoundRouteSpike : MonoBehaviour
    {
        string _mode;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if !UNITY_EDITOR
            string mode = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("-soundspike", StringComparison.Ordinal));
            if (mode == null) return;
            var go = new GameObject("SoundRouteSpike");
            DontDestroyOnLoad(go);
            go.AddComponent<SoundRouteSpike>()._mode = mode;
#endif
        }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(1f);
            var devices = CoreAudio.ListRenderDevices();
            Log("devices: " + string.Join(" | ", devices.Select(d => $"{d.Name}{(d.IsDefault ? "*" : "")} {d.Id}")));
            if (_mode == "-soundspike-check")
            {
                Get("startup");
                yield return Probe("D startup(persisted)");
                Set("");
                AudioSettings.Reset(AudioSettings.GetConfiguration());
                yield return Probe("D cleared + Reset");
                Quit();
                yield break;
            }
            var target = devices.FirstOrDefault(d => !d.IsDefault);
            if (target == null) { Log("RESULT SKIP — 활성 재생 장치가 2개 미만"); Quit(); yield break; }
            Log("target: " + target.Name);
            Get("before");
            yield return Probe("A0 default");
            Set(target.Id);
            Get("after set");
            yield return Probe("A1 set, no Reset");
            if (_mode == "-soundspike-keep") { Log("keep — 지정을 남기고 종료. 다음은 -soundspike-check"); Quit(); yield break; }
            Log("Reset " + AudioSettings.Reset(AudioSettings.GetConfiguration()));
            yield return Probe("B set + Reset");
            Set("");
            Get("after clear");
            Log("Reset " + AudioSettings.Reset(AudioSettings.GetConfiguration()));
            yield return Probe("C cleared + Reset");
            Quit();
        }

        IEnumerator Probe(string label)
        {
            var src = gameObject.AddComponent<AudioSource>();
            int rate = AudioSettings.outputSampleRate;
            var data = TestTone.Generate(rate);
            var clip = AudioClip.Create("spike", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            src.clip = clip;
            src.Play();
            yield return new WaitForSecondsRealtime(0.3f);
            var sessions = CoreAudio.ListProcessSessions(AppAudioEndpoint.CurrentProcessId);
            Log($"{label}: sessions = " + (sessions.Count == 0 ? "(none)"
                : string.Join(" | ", sessions.Select(s => s.DeviceName + (s.Active ? "[active]" : "")))));
            yield return new WaitForSecondsRealtime(0.4f);
            Destroy(src);
            Destroy(clip);
        }

        static void Set(string id) { bool ok = AppAudioEndpoint.TrySetForCurrentProcess(id, out var err); Log($"set('{id}') → {ok} {err}"); }
        static void Get(string label) { bool ok = AppAudioEndpoint.TryGetForCurrentProcess(out var id, out var err); Log($"get[{label}] → {ok} '{id}' {err}"); }
        static void Log(string m) => Debug.Log("[SoundSpike] " + m);
        static void Quit() { Log("done"); Application.Quit(); }
    }
}
```

- [x] **Step 2: 빌드** — `-buildDir "$SCRATCH/build-sound-spike"` → `[PlayerBuild] Succeeded`.
- [x] **Step 3: 실행 1(전체)** — `"$SCRATCH/build-sound-spike/OpenMascotAI.exe" -soundspike -logFile "$SCRATCH/spike1.log"`(종료까지 대기, 60초 제한). `grep "\[SoundSpike\]" spike1.log`.
- [x] **Step 4: 실행 2·3(재시작 영속)** — `-soundspike-keep -logFile spike2.log` 실행·종료 후 `-soundspike-check -logFile spike3.log`.
- [x] **Step 5: 판정**
  - **PASS 조건:** `set(...) → True`, `get[after set]`이 target id, `B set + Reset`의 `[active]` 세션이 target 장치, `C cleared + Reset`의 `[active]` 세션이 기본 장치.
  - `A1 set, no Reset`이 이미 target이면 → Task 7에서 `AudioSettings.Reset`을 **생략**하도록 조정(소리 끊김 제거)하고 그 사실을 기록.
  - `D startup(persisted)`가 target이면 → 부팅 때 Reset 없이 이미 적용됨(Task 7의 "현재 지정과 같으면 아무것도 안 함"이 맞다).
  - `RESULT SKIP`(장치 1개) → 사용자에게 헤드셋·HDMI 등 두 번째 재생 장치를 연결해 달라고 요청하고 재실행.
  - **FAIL**(set 실패, `MarshalDirectiveException`/`NotSupportedException`, 세션이 target으로 안 옮겨짐) → **구현 중단**. 로그를 붙여 사용자에게 방식 B(자체 WASAPI 출력기) 재논의를 요청한다.
- [x] **Step 6: 기록** — 스펙 §7 끝에 "### 결과 (2026-09-14)" 소절을 추가해 A0/A1/B/C/D 세션 줄과 판정·Reset 필요 여부를 적는다.
- [x] **Step 7: 하네스 삭제·커밋** — `git rm` 없이 파일·`.meta` 삭제(커밋된 적 없음) → 스펙만 커밋: `docs(sound): 앱별 출력 장치 스파이크 결과`

### Task 7: SoundOutputApplier

**Files:** Create `AudioBridge/SoundOutputApplier.cs`

※ 최종 코드는 리뷰 반영으로 바뀌었다(9a434f7·5e0b6a1·23b7b35 및 이후 커밋) — `NeedsRoute` 기반. 아래는 최초 계획 코드.

- [x] **Step 1: 구현** (Task 6 스파이크 PASS — Reset 불필요로 판정되어 아래 코드에 이미 반영)

```csharp
using System;
using System.Collections.Generic;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Jarvis.Tools.Native;
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
using OpenMascotAI.Windows;
using UnityEngine;

namespace OpenMascotAI.AudioBridge
{
    /// <summary>
    /// 사운드 탭 설정 → 엔진 적용(스펙 2026-09-14 sound-settings §4-4). SoundTabController 바인딩의 onChanged가 부른다 —
    /// Binding.LoadFromSource도 onChanged를 부르므로 부팅 LoadAll·설정창 열기·취소·확인이 모두 이 경로를 탄다.
    /// 볼륨은 AudioListener(립싱크 입력 무손실), 출력 장치는 앱별 기본 장치 지정 + Unity 오디오 재시작.
    /// </summary>
    public static class SoundOutputApplier
    {
        public const string UnsupportedMessage =
            "이 Windows에서는 출력 장치를 바꿀 수 없어요 — Windows 설정 > 소리 > 볼륨 믹서에서 바꿔 주세요";

        /// <summary>마지막 출력 장치 적용 실패 사유(null = 정상). 탭 안내 문구가 읽는다.</summary>
        public static string LastError { get; private set; }

        public static void ApplyVolume(float slider) => AudioListener.volume = VolumeModel.ToListenerVolume(slider);

        public static List<OutputDeviceModel.Device> ListDevices()
        {
            var list = new List<OutputDeviceModel.Device>();
            try
            {
                foreach (var d in CoreAudio.ListRenderDevices()) list.Add(new OutputDeviceModel.Device(d.Id, d.Name));
            }
            catch (Exception e)
            {
                DebugLog.Verbose($"[Sound] 재생 장치 열거 실패: {e.GetType().Name}: {e.Message}");
            }
            return list;
        }

        /// <summary>
        /// 저장 장치를 이 프로세스의 재생 장치로 지정한다. Windows에 이미 같은 지정이 있으면 아무것도 안 한다 —
        /// 설정창을 열 때마다 LoadAll이 불려도 오디오가 끊기지 않는다. 저장 장치가 목록에 없으면(분리·열거 실패) 지정을 건드리지 않는다.
        /// 에디터에서는 no-op — Unity.exe의 앱별 장치를 Windows에 남기지 않는다.
        /// </summary>
        public static void ApplyDevice(string savedId)
        {
#if UNITY_EDITOR
            LastError = null;
#else
            string target = OutputDeviceModel.Resolve(ListDevices(), savedId, out bool missing);
            if (missing)
            {
                // 장치가 잠깐 빠졌거나(블루투스 연결 전 부팅) 열거가 실패한 경우 — Windows의 앱별 지정을 지우지 않는다.
                // 지정된 장치가 없으면 OS가 기본 장치로 재생하고, 다시 연결되면 그쪽으로 돌려보낸다(코드 리뷰 2026-09-14).
                DebugLog.Verbose($"[Sound] 저장된 출력 장치 '{savedId}' 없음 — 앱별 지정은 그대로 두고 시스템 기본 장치로 재생");
                LastError = null;
                return;
            }
            if (!AppAudioEndpoint.TryGetForCurrentProcess(out string current, out string error)) { Fail(error); return; }
            if (string.Equals(current, target, StringComparison.OrdinalIgnoreCase)) { LastError = null; return; }
            if (!AppAudioEndpoint.TrySetForCurrentProcess(target, out error)) { Fail(error); return; }
            LastError = null;
            // AudioSettings.Reset은 부르지 않는다 — Windows가 열린 스트림을 즉시 옮긴다(스파이크 A1, 스펙 §7 결과). 재생 중 TTS가 끊기지 않는다.
            Debug.Log($"[Sound] 출력 장치 적용: {(target.Length == 0 ? "시스템 기본" : target)}");
#endif
        }

        static void Fail(string error)
        {
            if (LastError != error) Debug.LogWarning("[Sound] 출력 장치 적용 실패 — " + error);
            LastError = error ?? "unknown";
        }
    }
}
```

- [x] **Step 2:** 컴파일+EditMode 전체 → `error CS` 0.
- [x] **Step 3: 커밋** — `feat(audio): 볼륨·출력 장치 적용기`

### Task 8: 마이크 결함 수정

**Files:** Modify `AudioBridge/MicrophoneRecord.cs`, `AudioBridge/UtteranceSampler.cs`, `GUI/GameManager.cs`, `Server/SettingController.cs`, `GUI/SettingsUi/SettingsBindingInstaller.cs`

- [x] **Step 1: MicrophoneRecord**
  - 필드 `private bool _dropdownInitialized;` 삭제.
  - `CheckVadModel()`의 `if (!RuntimeState.IsExistedVad) return;` 줄부터 메서드 끝까지를 아래로 교체:

```csharp
            // 목록은 VAD 유무와 무관하다(스펙 2026-09-14 sound-settings §4-7) — 전에는 VAD가 없으면 비어 있었다.
            RefreshMicOptions();
        }

        /// <summary>
        /// 마이크 드롭다운 옵션 = [기본 라벨, 장치…]. 설정창을 열 때마다 SoundTabController가 다시 불러 새로 꽂은 장치를 반영한다.
        /// 옵션만 바꾸고 값은 바인딩 LoadAll이 저장값으로 맞춘다. 드롭다운 조작은 Draft만 바꾸며, 실제 녹음 장치는
        /// ApplySavedDevice(부팅·확인)가 정한다 — 전에는 조작 즉시 바뀌고 취소해도 되돌아가지 않았다.
        /// </summary>
        public void RefreshMicOptions()
        {
            if (microphoneDropdown == null) return;
            microphoneDropdown.options = MicDeviceModel.BuildOptions(microphoneDefaultLabel, AvailableMicDevices)
                .Select(text => new TMP_Dropdown.OptionData(text))
                .ToList();
        }

        /// <summary>저장된 마이크(voice.micDevice)를 다음 녹음 시작 장치로 정한다. 없는 장치면 시스템 기본.</summary>
        public void ApplySavedDevice(string saved)
        {
            _selectedMicDevice = MicDeviceModel.Resolve(saved, microphoneDefaultLabel, AvailableMicDevices, out bool missing);
            if (missing) DebugLog.Verbose($"[Mic] 저장된 마이크 '{saved}' 없음 — 기본 장치 사용");
        }
```

  - `OnMicrophoneChanged` 메서드 전체 삭제.

- [x] **Step 2: UtteranceSampler.ResolveDevice** 본문 교체(파일에 `using OpenMascotAI.Settings;`가 없으면 추가):

```csharp
        string ResolveDevice(string micDevice)
        {
            string device = MicDeviceModel.Resolve(micDevice, _mic.microphoneDefaultLabel, _mic.AvailableMicDevices, out bool missing);
            if (missing) DebugLog.Verbose($"[Sampler] 저장된 마이크 '{micDevice}' 없음 — 기본 장치 사용");
            return device;
        }
```

- [x] **Step 3: GameManager.Start** — `saveController.LoadSettings();` 다음 줄:

```csharp

            // 저장된 마이크를 실제 녹음 장치로 — 전에는 드롭다운을 만져야만 반영돼 재시작하면 기본 장치로 돌아갔다(스펙 2026-09-14 sound-settings §4-7)
            microphoneRecord.ApplySavedDevice(OpenMascotAI.Settings.SettingsService.Current.voice.micDevice);
```

- [x] **Step 4: SettingController.RunCommitSideEffects** — `// 마이크 녹음 중이면 재시작 (구 후처리)` 주석 바로 앞:

```csharp
            // 마이크 장치 — 드롭다운은 Draft만 바꾼다. 확정값을 녹음 장치로 올린 뒤 아래 재시작이 새 장치로 연다(스펙 2026-09-14 sound-settings §4-7)
            if (_microphoneRecord != null && s != null) _microphoneRecord.ApplySavedDevice(s.voice.micDevice);

```

- [x] **Step 5: SettingsBindingInstaller** — MicDevice 등록 위 주석 교체:

```csharp
            // 마이크 드롭다운(사운드 탭으로 이동) — Draft만 바꾼다. 실제 녹음 장치는 확인 시 MicrophoneRecord.ApplySavedDevice.
            // 옵션이 채워지기 전(부팅 첫 순간)에는 빈 문자열이 올 수 있으므로 저장하지 않는다.
```

  또 `// ── Voice ──` 구역 제목은 그대로 둔다(필드가 voice 섹션).

- [x] **Step 6:** 컴파일+EditMode 전체 → `error CS` 0, 기준선 유지. `grep -rn "OnMicrophoneChanged\|_dropdownInitialized" Assets/Scripts` 0건.
- [x] **Step 7: 커밋** — `fix(voice): 저장된 마이크를 부팅·확인 때 적용하고 드롭다운은 Draft만 바꾼다`

### Task 9: 탭 순서·사운드 탭 베이크

**Files:** Modify `GUI/UISettingEnums.cs`, `Editor/SettingTabOrderBaker.cs`, `Editor/UpdateTabBaker.cs`, `Editor/DebugTabBaker.cs`, `Editor/ControlSkinOriginals.cs`; Create `Editor/SoundTabBaker.cs`; Modify `Scenes/MainScene.unity`(베이커 산출)

- [x] **Step 1: TabsEnum** — `Voice = 3,` 다음부터 enum 끝까지를 교체:

```csharp
            [Tooltip("사운드 탭 — 출력 장치·볼륨·소리 테스트·마이크 (스펙 2026-09-14 sound-settings)")]
            Sound = 4,
            [Tooltip("서버 설정 탭")]
            Server = 5,
            [Tooltip("기타 설정 탭")]
            Etc = 6,

            // ── 보안 ──
            // 6차: 트레이 전용이던 기능을 항목별 탭으로 편입. 팝업 내용을 탭으로 옮겼으므로
            // 트레이는 '설정창 열고 해당 탭 선택'으로 동작한다.
            [Tooltip("잠금 탭 — 잠금 활성화/부팅 잠금")]
            Lock = 7,
            [Tooltip("비밀번호 탭 — 비밀번호 변경")]
            Password = 8,

            // ── 관리 ──
            [Tooltip("업데이트 탭 — 현재/최신 버전, 시작 시 확인 토글, 지금 업데이트")]
            Update = 9,
            [Tooltip("초기화 탭 — 설정 초기화")]
            Reset = 10,
            [Tooltip("디버그 탭 — 성능/캐릭터/윈도우·입력/로그 뷰어 (구 디버그 모드·Reporter 대체)")]
            Debug = 11,

            // ── 도움말 ──
            [Tooltip("가이드 탭 — 사용 설명 본문")]
            Guide = 12,
            [Tooltip("About me 탭 — 프로젝트/라이선스 정보")]
            About = 13,
        }
```

- [x] **Step 2: SettingTabOrderBaker**
  - `Nav_음성` 행 다음에 `            (UISettingEnums.TabsEnum.Sound,    "Nav_사운드",    "Sound",      "기능"),`
  - 버튼 높이:

```csharp
        /// <summary>탭 버튼 높이(px). 라벨이 13.5pt라 30px로도 넉넉하다 — 14탭이 최소 창(560) 레일 520에 들어가도록 32에서 줄였다(필요 515).</summary>
        const float ButtonHeight = 30f;
```

- [x] **Step 3: 베이커 상수** — `UpdateTabBaker.cs` `const int TabIndex = 9;      // UISettingEnums.TabsEnum.Update`, `DebugTabBaker.cs` `const int TabIndex = 11;            // UISettingEnums.TabsEnum.Debug`.

- [x] **Step 4: ControlSkinOriginals** — `Nav_음성` 항목 다음 줄:

```csharp
            ["SettingPanel/NavRail/NavButtons/Nav_사운드"] = new ColorBlock { normalColor = new Color(1.0000f, 1.0000f, 1.0000f, 0.0000f), highlightedColor = new Color(1.0000f, 1.0000f, 1.0000f, 0.0600f), pressedColor = new Color(1.0000f, 1.0000f, 1.0000f, 0.1200f), selectedColor = new Color(1.0000f, 1.0000f, 1.0000f, 0.0000f), disabledColor = new Color(1.0000f, 1.0000f, 1.0000f, 0.0000f), colorMultiplier = 1.00f, fadeDuration = 0.1f },
```

- [x] **Step 5: SoundTabBaker.cs**

```csharp
using System;
using System.Linq;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 '사운드' 탭 베이크(1회, 멱등) — 스펙 2026-09-14 sound-settings §4-5.
    ///  - NavRail/NavButtons/Nav_사운드 (Nav_초기화 복제)
    ///  - ContentArea/Sound (Reset 페이지 복제) → Viewport/Content = [OutputCard, MicCard]
    ///    · OutputCard: 헤더 "스피커" + 비활성 템플릿 3종(RowTemplate·SliderTemplate은 음성 SpeakerCard에서, DropdownTemplate은 마이크 행 복제)
    ///    · MicCard: 음성 탭의 "마이크 설정" 카드를 **이동**(복제 아님 — DropdownManager.dropdowns[9]·MicrophoneRecord.microphoneDropdown 참조 보존), 헤더 "마이크"
    ///  - PanelManager.tabs · SettingController.tabButtons · NavRailSelection.Markers 등록 → SettingTabOrderBaker.Apply
    /// 행 조립·배선은 런타임(SoundTabController). 선행: JarvisTabBaker·VoiceTabBaker.
    /// </summary>
    public static class SoundTabBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        public const string NavName = "Nav_사운드";
        public const string PageName = "Sound";
        public const string OutputCardName = "OutputCard";
        public const string MicCardName = "MicCard";
        public const string DropdownTemplateName = "DropdownTemplate";
        const string OutputHeader = "스피커", MicHeader = "마이크", NavLabel = "사운드";
        const int TabIndex = 4;          // UISettingEnums.TabsEnum.Sound
        const int MicDropdownIndex = 9;  // UISettingEnums.DropDownEnum.MicDevice

        [MenuItem("Tools/OpenMascotAI/Bake Sound Tab")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var settingPanel = FindInScene(scene, "GUI/TotalCanvas/SettingPanel") ?? throw new Exception("GUI/TotalCanvas/SettingPanel 없음");
            var navRail = settingPanel.Find("NavRail") ?? throw new Exception("NavRail 없음");
            var navButtons = navRail.Find("NavButtons") ?? throw new Exception("NavButtons 없음");
            var contentArea = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");
            var voicePage = contentArea.Find("Voice") ?? throw new Exception("ContentArea/Voice 없음");
            var voiceContent = voicePage.Find("Viewport/Content") ?? throw new Exception("ContentArea/Voice/Viewport/Content 없음");
            var speakerCard = voiceContent.Find(VoiceTabBaker.CardName) ?? throw new Exception("음성 탭 SpeakerCard 없음 — VoiceTabBaker 먼저 실행");

            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include) ?? throw new Exception("DropdownManager 없음");
            var micDd = dm.Dropdowns.Count > MicDropdownIndex ? dm.Dropdowns[MicDropdownIndex] : null;
            if (micDd == null) throw new Exception($"dropdowns[{MicDropdownIndex}](MicDevice) 없음");
            var micRow = micDd.transform.parent ?? throw new Exception("마이크 드롭다운 행 없음");
            var micCard = micRow.parent ?? throw new Exception("마이크 카드 없음");
            if (micCard.Find("CardHeader") == null)
                throw new Exception("마이크 행의 부모가 카드 구조가 아님: " + TargetMonitorRowBaker.PathOf(micCard));

            // 멱등 — 이전 베이크의 페이지를 지우기 전에 마이크 카드를 음성 페이지로 대피시킨다(페이지와 함께 파괴되면 씬 참조가 끊긴다).
            var oldPage = contentArea.Find(PageName);
            if (oldPage != null && micCard.IsChildOf(oldPage)) micCard.SetParent(voiceContent, false);
            DestroyIfExists(navButtons, NavName);
            DestroyIfExists(contentArea, PageName);

            // 1) Nav — Nav_초기화 복제
            var navSrc = navButtons.Find("Nav_초기화") ?? throw new Exception("Nav_초기화 없음(복제 원본)");
            var nav = Object.Instantiate(navSrc.gameObject, navButtons);
            nav.name = NavName;
            TargetMonitorRowBaker.UnpackIfInstance(nav);
            TargetMonitorRowBaker.SetText(nav.transform.Find("Label"), NavLabel);
            var selected = nav.transform.Find("Selected")?.gameObject ?? throw new Exception("Nav 마커(Selected) 없음");
            selected.SetActive(false);
            TargetMonitorRowBaker.ClearPersistentCalls(nav.transform);

            // 2) 페이지 — Reset 복제, Content에는 Card 하나만 남긴다
            var pageSrc = contentArea.Find("Reset") ?? throw new Exception("ContentArea/Reset 없음(복제 원본)");
            var page = Object.Instantiate(pageSrc.gameObject, contentArea);
            page.name = PageName;
            page.SetActive(false);
            TargetMonitorRowBaker.UnpackIfInstance(page);
            var pageContent = page.transform.Find("Viewport/Content") ?? throw new Exception("Sound/Viewport/Content 없음");
            for (int i = pageContent.childCount - 1; i >= 0; i--)
                if (pageContent.GetChild(i).name != "Card") Object.DestroyImmediate(pageContent.GetChild(i).gameObject);
            var card = pageContent.Find("Card") ?? throw new Exception("Sound/Viewport/Content/Card 없음");
            card.name = OutputCardName;
            TargetMonitorRowBaker.SetText(card.Find("CardHeader"), OutputHeader);
            foreach (Transform child in card.Cast<Transform>().ToArray())
                if (child.name != "CardHeader") Object.DestroyImmediate(child.gameObject);

            // 2-1) 템플릿
            CopyTemplate(speakerCard, card, JarvisTabBaker.RowTemplateName);
            CopyTemplate(speakerCard, card, VoiceTabBaker.SliderTemplateName);
            var ddTemplate = Object.Instantiate(micRow.gameObject, card).transform;
            ddTemplate.name = DropdownTemplateName;
            TargetMonitorRowBaker.UnpackIfInstance(ddTemplate.gameObject);
            var tdd = ddTemplate.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception("DropdownTemplate에 드롭다운 없음");
            var label = TargetMonitorRowBaker.RowLabelOf(ddTemplate, tdd);
            label.name = JarvisTabBaker.LabelName;   // TemplateRowFactory.LabelOf 경로 계약
            TargetMonitorRowBaker.SetText(label, "출력 장치");
            TargetMonitorRowBaker.ClearPersistentCalls(ddTemplate);
            tdd.ClearOptions();
            tdd.options.Add(new TMP_Dropdown.OptionData(OutputDeviceModel.DefaultLabel));
            tdd.value = 0;
            tdd.RefreshShownValue();
            SettingRowLayoutBaker.Normalize(tdd);
            ddTemplate.gameObject.SetActive(false);

            // 3) 마이크 카드 이동
            micCard.SetParent(pageContent, false);
            micCard.SetAsLastSibling();
            micCard.name = MicCardName;
            TargetMonitorRowBaker.SetText(micCard.Find("CardHeader"), MicHeader);
            TargetMonitorRowBaker.MarkChanged(micCard);

            // 4) 직렬화 목록 — 자리만 확보, 최종 배열은 SettingTabOrderBaker.Apply가 순서대로 다시 쓴다
            var selection = navRail.GetComponent<NavRailSelection>() ?? throw new Exception("NavRailSelection 없음");
            var markers = selection.Markers.ToList();
            while (markers.Count < SettingTabOrderBaker.TabCount) markers.Add(null);
            markers[TabIndex] = selected;
            selection.Markers = markers.ToArray();
            EditorUtility.SetDirty(selection);
            var pm = Object.FindFirstObjectByType<PanelManager>(FindObjectsInactive.Include) ?? throw new Exception("PanelManager 없음");
            TargetMonitorRowBaker.SetListElement(pm, "tabs", TabIndex, page);
            var sc = Object.FindFirstObjectByType<SettingController>(FindObjectsInactive.Include) ?? throw new Exception("SettingController 없음");
            TargetMonitorRowBaker.SetListElement(sc, "tabButtons", TabIndex, nav.GetComponent<Button>());

            SettingTabOrderBaker.Apply(settingPanel);

            // 5) 검증 → 저장
            SelfCheck(navButtons, contentArea, nav, page, voicePage, dm, micDd);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[SoundTabBaker] OK — " + TargetMonitorRowBaker.PathOf(page.transform)
                      + " {" + string.Join(", ", pageContent.Cast<Transform>().Select(c => c.name + "/[" + string.Join(", ", c.Cast<Transform>().Select(g => g.name)) + "]")) + "}");
        }

        static void CopyTemplate(Transform fromCard, Transform toCard, string name)
        {
            var src = fromCard.Find(name) ?? throw new Exception($"{fromCard.name}/{name} 없음");
            var go = Object.Instantiate(src.gameObject, toCard);
            go.name = name;
            go.SetActive(false);
        }

        static void SelfCheck(Transform navButtons, Transform contentArea, GameObject nav, GameObject page,
            Transform voicePage, DropdownManager dm, TMP_Dropdown micDd)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            Must(SettingTabOrderBaker.TabIndexOfNav(NavName) == TabIndex, "TabIndex가 순서 정본과 다르다");
            Must(SettingTabOrderBaker.TabPositionOfNav(navButtons, NavName) == TabIndex, $"Nav_사운드가 {TabIndex}번째 탭이 아님");
            Must(nav.transform.Find("Label").GetComponent<TMP_Text>().text == NavLabel, "Nav 라벨");
            Must(contentArea.GetChild(TabIndex).name == PageName, $"Sound 페이지가 {TabIndex}번째가 아님");
            Must(!page.activeSelf, "페이지는 기본 비활성");
            var sr = page.GetComponent<ScrollRect>();
            Must(sr != null && sr.content != null && sr.content.IsChildOf(page.transform), "ScrollRect 참조가 복제 페이지 밖");

            var content = page.transform.Find("Viewport/Content");
            Must(content.childCount == 2 && content.GetChild(0).name == OutputCardName && content.GetChild(1).name == MicCardName,
                "페이지 카드 구성은 [OutputCard, MicCard]");
            var card = content.GetChild(0);
            foreach (var n in new[] { JarvisTabBaker.RowTemplateName, VoiceTabBaker.SliderTemplateName, DropdownTemplateName })
            {
                var t = card.Find(n);
                Must(t != null && !t.gameObject.activeSelf, n + " 템플릿 없음 또는 활성");
            }
            var template = card.Find(DropdownTemplateName);
            var tdd = template.GetComponentInChildren<TMP_Dropdown>(true);
            Must(tdd != null && tdd != micDd, "DropdownTemplate 드롭다운");
            Must(template.Find(JarvisTabBaker.LabelName)?.GetComponent<TMP_Text>() != null, "DropdownTemplate/Label");
            Must(new SerializedObject(tdd).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "템플릿 드롭다운 영속 이벤트 잔존");

            Must(dm.Dropdowns[MicDropdownIndex] == micDd && micDd.transform.IsChildOf(page.transform), "마이크 드롭다운이 사운드 탭에 없음");
            Must(!micDd.transform.IsChildOf(voicePage), "음성 탭에 마이크 드롭다운 잔존");
            var mic = Object.FindFirstObjectByType<MicrophoneRecord>(FindObjectsInactive.Include);
            Must(mic != null && mic.microphoneDropdown == micDd, "MicrophoneRecord.microphoneDropdown 참조 끊김");
            Must(voicePage.Find("Viewport/Content/" + VoiceTabBaker.CardName) != null, "음성 탭 SpeakerCard 훼손");
        }

        static Transform FindInScene(Scene scene, string path)
        {
            int slash = path.IndexOf('/');
            string rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != rootName) continue;
                return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            }
            return null;
        }

        static void DestroyIfExists(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
    }
}
```

- [x] **Step 6: 베이커 실행** — `-executeMethod OpenMascotAI.EditorTools.SoundTabBaker.Bake` → `[SoundTabBaker] OK` + `[SettingTabOrderBaker]` SelfCheck 통과(레일 515 ≤ 520).
  - `micCard.SetParent`에서 "prefab instance" 관련 예외가 나면(카드가 음성 페이지 프리팹 인스턴스의 원본 자식인 경우): 중단하고 로그를 사용자에게 보여 준 뒤, 음성 페이지 프리팹 인스턴스를 `PrefabUtility.UnpackPrefabInstance(…, OutermostRoot)`로 풀어도 되는지 확인받는다(씬 diff가 커진다).
- [x] **Step 7: 커밋** — Step 1~6 변경 전부(씬 포함) → `feat(ui): 설정창 사운드 탭 베이크·마이크 카드 이동·탭 버튼 30px`
- [x] **Step 8: 멱등 확인** — 같은 베이커 명령 재실행 → OK, `git diff --stat Assets/Scenes/MainScene.unity`가 비어 있거나 fileID 재배정 외 의미 있는 변경이 없어야 한다. 의미 있는 diff가 생기면 원인을 고치고 다시 커밋.
- [x] **Step 9:** EditMode `-testFilter SceneFontScaleTests` → 통과.

### Task 10: SoundTabController·배선·가이드

**Files:** Create `GUI/SettingsUi/SoundTabController.cs`; Modify `GUI/SettingsUi/SettingsBindingInstaller.cs`, `GUI/UiRuntimeBootstrap.Tabs.cs`, `GUI/UiRuntimeBootstrap.cs`, `GUI/GuideViewer.cs`

- [x] **Step 1: 설치기 이벤트** — `SettingsBindingInstaller`의 `_captureMonitorDropdown` 선언 다음:

```csharp

        /// <summary>LoadAll이 바인딩을 동기화하기 직전 — 옵션 목록이 바뀌는 탭(사운드: 재생 장치·마이크)이 목록을 새로 채운다.</summary>
        public event Action OptionsRefreshing;
```

  `LoadAll`의 `RefreshCaptureMonitorOptions();` 다음 줄에 `OptionsRefreshing?.Invoke();`

- [x] **Step 2: SoundTabController.cs**

```csharp
using System.Collections;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 설정창 사운드 탭(스펙 2026-09-14 sound-settings §4-5) — 출력 장치 드롭다운 · 볼륨 슬라이더 · 소리 테스트 · 안내.
    /// 두 값은 Draft(SettingsService.Active)+BindingSet이라 확인/취소를 따르고, onChanged가 SoundOutputApplier로 즉시 미리 들려준다
    /// (LoadFromSource도 onChanged를 부르므로 부팅·열기·취소 때 저장값이 다시 적용된다).
    /// 마이크 행은 씬 드롭다운(dropdowns[9])이라 SettingsBindingInstaller가 묶고, 여기서는 옵션만 새로 채운다.
    /// 소리 테스트는 GameManager.AudioSource와 분리된 전용 소스 — 캐릭터 입이 움직이지 않고 TTS와 섞이지 않는다.
    /// </summary>
    public sealed class SoundTabController : MonoBehaviour
    {
        static AppSettings A => S.Active;
        const float SessionLogDelaySec = 0.3f;

        Transform _card;
        RectTransform _rowTemplate, _sliderTemplate, _dropdownTemplate;
        SettingsBindingInstaller _installer;
        MicrophoneRecord _mic;
        PageVisibilityRelay _relay;

        TMP_Dropdown _deviceDropdown;
        TMP_Text _volumeValue, _error;
        AudioSource _testSource;
        AudioClip _testClip;
        OutputDeviceModel.Options _options = OutputDeviceModel.Build(null, "", "");
        System.Collections.Generic.List<OutputDeviceModel.Device> _devices;   // null이면 ApplyDevice가 직접 열거

        /// <param name="page">SettingPanel/ContentArea/Sound</param>
        /// <returns>배선 성공 여부. false면 호출자가 컴포넌트를 걷어 간다.</returns>
        public bool Bind(Transform page, SettingsBindingInstaller installer, MicrophoneRecord mic)
        {
            _installer = installer; _mic = mic;
            _card = page != null ? page.Find("Viewport/Content/" + SoundCardNames.OutputCard) : null;
            _rowTemplate = _card != null ? _card.Find(SoundCardNames.RowTemplate) as RectTransform : null;
            _sliderTemplate = _card != null ? _card.Find(SoundCardNames.SliderTemplate) as RectTransform : null;
            _dropdownTemplate = _card != null ? _card.Find(SoundCardNames.DropdownTemplate) as RectTransform : null;
            if (_card == null || _rowTemplate == null || _sliderTemplate == null || _dropdownTemplate == null || _installer == null)
            {
                Debug.LogError("[SoundTab] 카드 구성 결손(SoundTabBaker 재실행 필요) — 배선 생략 "
                               + $"(Card {_card != null}, Row {_rowTemplate != null}, Slider {_sliderTemplate != null}, Dropdown {_dropdownTemplate != null})");
                return false;
            }

            var sourceGo = new GameObject("SoundTestSource");
            sourceGo.transform.SetParent(transform, false);
            _testSource = sourceGo.AddComponent<AudioSource>();
            _testSource.playOnAwake = false;
            _testSource.spatialBlend = 0f;

            BuildRows();
            _installer.OptionsRefreshing += RefreshOptions;
            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            RefreshOptions();
            PaintError();
            return true;
        }

        void OnDestroy()
        {
            if (_installer != null) _installer.OptionsRefreshing -= RefreshOptions;
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            if (_testClip != null) { Destroy(_testClip); _testClip = null; }
        }

        void OnVisibility(bool visible)
        {
            if (visible) PaintError();
        }

        void BuildRows()
        {
            var bindings = _installer.Bindings;

            var ddRow = TemplateRowFactory.Clone(_dropdownTemplate, _card, "Row_OutputDevice");
            _deviceDropdown = ddRow.GetComponentInChildren<TMP_Dropdown>(true);
            if (_deviceDropdown != null)
                bindings.Add(new DropdownWidget(_deviceDropdown),
                    () => OutputDeviceModel.IndexOfId(_options, A.sound.outputDeviceId),
                    i =>
                    {
                        if (i < 0 || i >= _options.Ids.Count) return;
                        A.sound.outputDeviceId = _options.Ids[i];
                        A.sound.outputDeviceName = _options.Names[i];
                    },
                    _ =>
                    {
                        SoundOutputApplier.ApplyDevice(A.sound.outputDeviceId, _devices);   // RefreshOptions가 방금 열거한 목록 재사용
                        PaintError();
                    });

            var (bar, value) = TemplateRowFactory.Slider(_sliderTemplate, _card, "볼륨");
            _volumeValue = value;
            if (bar != null)
                bindings.Add(new ScrollbarWidget(bar),
                    () => A.sound.volume,
                    v => A.sound.volume = VolumeModel.Clamp(v),
                    v =>
                    {
                        SoundOutputApplier.ApplyVolume(v);
                        if (_volumeValue != null) _volumeValue.text = VolumeModel.Display(v);
                    });

            TemplateRowFactory.Row(_rowTemplate, _card, "소리 테스트 — 지금 고른 장치·볼륨으로 짧은 신호음", "재생", OnTestClicked);
            _error = TemplateRowFactory.Note(_rowTemplate, _card, SoundOutputApplier.UnsupportedMessage);
            TemplateRowFactory.Note(_rowTemplate, _card,
                "캐릭터 목소리가 나올 장치와 크기입니다. 장치는 고르는 즉시 바뀌고, 확인을 눌러야 저장됩니다. "
                + "연결되지 않은 장치는 '(연결 안 됨)'으로 표시되며 그동안 시스템 기본 장치로 재생합니다.");
        }

        /// <summary>재생 장치·마이크 목록 갱신 — 설정창을 열 때마다(LoadAll 직전) 불린다. 값은 뒤이은 바인딩 로드가 맞춘다.</summary>
        void RefreshOptions()
        {
            var sound = A.sound;
            _devices = SoundOutputApplier.ListDevices();
            _options = OutputDeviceModel.Build(_devices, sound.outputDeviceId, sound.outputDeviceName);
            if (_deviceDropdown != null)
                _deviceDropdown.options = _options.Labels.Select(t => new TMP_Dropdown.OptionData(t)).ToList();
            if (_mic != null) _mic.RefreshMicOptions();
        }

        void PaintError()
        {
            if (_error == null) return;
            _error.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(SoundOutputApplier.LastError));
        }

        void OnTestClicked()
        {
            if (_testSource == null) return;
            int rate = AudioSettings.outputSampleRate;   // Reset 뒤 바뀔 수 있어 누를 때마다 만든다
            var data = TestTone.Generate(rate);
            if (_testClip != null) Destroy(_testClip);
            _testClip = AudioClip.Create("SoundTestTone", data.Length, 1, rate, false);
            _testClip.SetData(data, 0);
            _testSource.Stop();
            _testSource.clip = _testClip;
            _testSource.Play();
            StartCoroutine(LogSessionDevice());
        }

        /// <summary>실측 진단 — 테스트음이 실제로 어느 장치 세션에서 나가는지 로그로 남긴다(에디터 제외).</summary>
        IEnumerator LogSessionDevice()
        {
            yield return new WaitForSecondsRealtime(SessionLogDelaySec);
#if !UNITY_EDITOR
            var sessions = OpenMascotAI.Jarvis.Tools.Native.CoreAudio.ListProcessSessions(OpenMascotAI.Windows.AppAudioEndpoint.CurrentProcessId);
            Debug.Log("[Sound] 테스트음 세션: " + (sessions.Count == 0 ? "(없음)"
                : string.Join(", ", sessions.Select(s => s.DeviceName + (s.Active ? "(재생 중)" : "")))));
#endif
        }
    }

    /// <summary>SoundTabBaker가 구운 오브젝트 이름 — 베이커(에디터 전용)와 런타임의 경로 계약.</summary>
    static class SoundCardNames
    {
        public const string OutputCard = "OutputCard";
        public const string RowTemplate = "RowTemplate";
        public const string SliderTemplate = "SliderTemplate";
        public const string DropdownTemplate = "DropdownTemplate";
    }
}
```

- [x] **Step 3: WireSoundTab** — `UiRuntimeBootstrap.Tabs.cs`의 `WireUpdateTab` 메서드 다음:

```csharp
        /// <summary>
        /// 설정창 '사운드' 탭(베이크: SoundTabBaker) 배선 — 출력 장치·볼륨·소리 테스트. 마이크 행은 설치기가 묶는다.
        /// 설치기 생성 뒤·첫 LoadAll 전에 부른다: 탭 바인딩이 그 LoadAll을 타야 부팅 때 저장된 볼륨·출력 장치가 적용된다.
        /// </summary>
        static void WireSoundTab(GameManager gm, GameObject host, RectTransform settingRt, SettingsUi.SettingsBindingInstaller bindings)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Sound") : null;
            if (page == null) { Debug.LogWarning("[UiBootstrap] 사운드 탭 미발견(SoundTabBaker 미실행?) — 배선 생략"); return; }
            var ctrl = host.AddComponent<SettingsUi.SoundTabController>();
            if (!ctrl.Bind(page, bindings, gm.MicrophoneRecord)) Object.Destroy(ctrl);
            else Debug.Log("[UiBootstrap] 사운드 탭 배선 완료");
        }
```

  같은 파일 주석: 클래스 요약의 `NavRail 13탭 전환` → `NavRail 14탭 전환`, `WireNavRail` 요약의 `NavRail 탭 버튼 13개(= TabsEnum)` → `NavRail 탭 버튼 14개(= TabsEnum)`.

- [x] **Step 4: 호출** — `UiRuntimeBootstrap.cs`의 `WireVoiceSpeaker(gm, host, settingRt, settingsBindings);` 다음 줄:

```csharp
            // ── 15-3) 사운드 탭 — 출력 장치·볼륨·소리 테스트 (WireSoundTab) ────
            WireSoundTab(gm, host, settingRt, settingsBindings);
```

  주석 갱신: 35행 `(자식 13 = TabsEnum: Nav_Live2D/그래픽/서버/음성/기타/잠금/비밀번호/가이드/About/초기화/업데이트/디버그/자비스)` → `(자식 14 = TabsEnum — 순서는 SettingTabOrderBaker.Order)`, 299행 `NavRail 탭 13개(= TabsEnum)` → `NavRail 탭 14개(= TabsEnum)`.

- [x] **Step 5: 가이드** — `GuideViewer.cs` "설정 창 개요" 섹션의 `"하단 '확인'으로 저장하고, '취소' 또는 ✕는 저장 없이 닫습니다.\n" +` 다음 줄:

```csharp
             "· 사운드 — 캐릭터 목소리가 나올 출력 장치와 볼륨, 마이크를 고릅니다. 출력 장치는 고르는 즉시 " +
             "바뀌니 '소리 테스트'로 확인하세요. 연결되지 않은 장치는 '(연결 안 됨)'으로 표시되고 그동안 " +
             "시스템 기본 장치로 재생합니다.\n" +
```

- [x] **Step 6:** 컴파일+EditMode 전체 → `error CS` 0, 기준선 유지.
- [x] **Step 7: 커밋** — `feat(ui): 사운드 탭 컨트롤러·배선·가이드`

### Task 11: 빌드·마무리

- [x] **Step 1:** EditMode 전체 최종 실행 → 기준선(서드파티 1건 실패만) + 새 테스트 전부 통과, 결과 수 기록.
- [x] **Step 2:** `PlayerBuild.Win64 -buildDir "$SCRATCH/build-sound"` → Succeeded.
- [x] **Step 3: 스모크** — 빌드 실행 → Player.log(`%USERPROFILE%/AppData/LocalLow/MelissaIndustry/OpenMascotAI/Player.log`)에 `[UiBootstrap] 사운드 탭 배선 완료`, `[SoundTab]` 오류 없음, `NavRail 탭 버튼 14개` 오류 없음 확인 후 종료.
- [x] **Step 4:** 스펙 머리에 구현 상태(브랜치·커밋·스펙 대비 조정 요약) 한 줄, 계획 체크박스 갱신 → 커밋 `docs(sound): 사운드 탭 구현 상태`.
- [ ] **Step 5:** 사용자에게 스펙 §6 수동 실측 20항목 전달, 병합 방식 확인(기존 관례: main ff).
