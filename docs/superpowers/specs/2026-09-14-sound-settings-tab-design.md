# 사운드 설정 탭: 출력 장치·볼륨·마이크 설계 (2026-09-14)

## 1. 배경

클라이언트에 기본 사운드 설정이 빠져 있다.

- **출력 장치 선택 없음.** TTS는 `GameManager.AudioSource`(씬 `AudioInput`, 유일한 AudioSource) 하나로 재생되고 Unity는 항상 Windows 기본 재생 장치로 내보낸다. Unity에는 출력 장치를 고르는 API가 없다.
- **볼륨 조절 없음.** 어디서도 `.volume`을 설정하지 않는다.
- **마이크 선택은 있지만 결함이 있다.** 음성 탭 `voice.micDevice` 드롭다운(`DropdownManager.dropdowns[9]`, `MicrophoneRecord.microphoneDropdown`).
  - 부팅 시 `Bindings.LoadAll`이 위젯만 조용히 맞추고 `MicrophoneRecord.OnMicrophoneChanged`는 불리지 않는다 → 메인 마이크(`SelectedMicDevice`)는 재시작하면 항상 시스템 기본으로 돌아간다. 저장값을 읽는 곳은 화자 등록 샘플러(`UtteranceSampler`)뿐이다.
  - 드롭다운 변경이 Draft를 거치지 않고 즉시 `SelectedMicDevice`에 반영되며 취소해도 되돌아가지 않는다.
  - 목록(`[Default microphone] + Microphone.devices`)은 VAD 모델이 있어야만 채워진다(`MicrophoneRecord.CheckVadModel`).

립싱크(VRM `VrmDriver.cs:296`, Live2D `CubismAudioMouthInput.cs:139`)는 같은 AudioSource의 `GetOutputData`를 읽는다. 따라서 볼륨을 `AudioSource.volume`으로 줄이면 입 움직임도 약해진다.

## 2. 목표

- 설정창에 **사운드** 탭을 새로 만든다: 출력 장치·볼륨·소리 테스트·마이크 장치.
- 마이크 드롭다운을 음성 탭에서 사운드 탭으로 옮기고 §1의 결함을 고친다.
- 서버 수정 없음.

범위 밖: 소리 종류별 볼륨(현재 소리는 캐릭터 목소리뿐), 음소거 토글, 트레이 메뉴 항목, 마이크 입력 게인.

## 3. 결정

| 항목 | 결정 | 이유 |
|---|---|---|
| 탭 구성 | 새 '사운드' 탭 + 마이크 행 이동 | 사용자 선택(2026-09-14) |
| 탭 위치 | 기능 그룹, 음성 바로 아래 (`자비스 · 음성 · 사운드 · 서버 · 기타`) | 음성과 인접, 새 그룹 구분선 없음 |
| 레일 높이 | `SettingTabOrderBaker.ButtonHeight` 32 → 30 | 14탭 필요 515 ≤ 레일 520(최소 창 560 − 40). 최소 창 크기 유지. 사용자 선택 |
| 출력 장치 방식 | **방식 A** — Windows 앱별 기본 장치(`Windows.Media.Internal.AudioPolicyConfig`) + `AudioSettings.Reset` | 코드 작음, 재생·립싱크 경로 무변경. 사용자 선택. 비공개 API라 §7 스파이크로 먼저 검증, 실패 시 방식 B(자체 WASAPI 출력기) 재논의 |
| 볼륨 적용 | `AudioListener.volume`, 지각 곡선 `v²` | `AudioSource.volume`은 립싱크 입력을 줄인다 |
| 볼륨 UI | 0~100% 슬라이더 + 소리 테스트 버튼 | 사용자 선택 |
| 반영 시점 | 출력 장치·볼륨 = 조작 즉시 미리보기(취소 시 원복), 마이크 = 확인 시 | 테스트 버튼으로 고른 장치를 확인할 수 있어야 한다. 마이크는 녹음 재시작이 필요해 기존 커밋 부수효과를 쓴다 |
| 마이크 저장 위치 | `voice.micDevice` 그대로 | 스키마 버전 올림·이관 불필요 |
| 잠금 예외 | 사운드 탭은 예외 없음(음성 탭 예외 유지) | 음성 탭 예외는 VAD 다운로드 화면 때문 |

## 4. 설계

### 4-1. 설정 (`Settings/AppSettings.cs`)

```csharp
[Serializable]
public class SoundSettings
{
    public string outputDeviceId = "";    // "" = 시스템 기본 장치. IMMDevice id
    public string outputDeviceName = "";  // 저장 시점의 친숙한 이름 — 연결 안 됨 라벨용
    public float volume = 1f;             // 0~1 (슬라이더 값, 곡선 적용 전)
}
```

- `AppSettings.sound = new SoundSettings()`. 기존 JSON에 없으면 기본값 → 버전 올림 불필요.
- `Normalize()`: `sound == null`이면 생성, `volume`은 `VolumeModel.Clamp`(NaN → 1), `outputDeviceId`가 null이면 `""`, 빈 id면 이름도 `""`.
- 설정창 밖에서 직접 쓰는 필드가 없으므로 `CarryOverExternalFields` 변경 없음.

### 4-2. 순수 로직 (EditMode 테스트 대상)

- `Settings/VolumeModel.cs`
  - `Clamp(float)` — NaN → 1, 0~1 클램프.
  - `ToListenerVolume(float slider)` = `slider²`.
  - `Percent(float slider)` → 0~100 정수(라벨용).
- `Layout/OutputDeviceModel.cs` (`CaptureMonitorModel` 패턴)
  - `DefaultLabel = "시스템 기본 장치"`, `MissingSuffix = " (연결 안 됨)"`.
  - `BuildOptions(IReadOnlyList<(string id, string name)> devices, string savedId, string savedName)` → 옵션 라벨 목록 + 라벨별 id. 저장 id가 목록에 없고 비어 있지 않으면 `savedName + MissingSuffix`(이름이 비면 `"알 수 없는 장치"`) 옵션을 끝에 추가.
  - 같은 이름 장치가 둘이면 두 번째부터 `이름 (2)`로 구분.
  - `SelectedIndex(options, savedId)`.
  - `Resolve(devices, savedId, out bool missing)` → 실제 적용할 id(`""` = 시스템 기본). 저장 장치가 없으면 `""` + `missing = true`.
- `Audio/TestTone.cs` (`noEngineReferences`)
  - `float[] Generate(int sampleRate)` — 두 음(예: 660 Hz 0.15 s → 880 Hz 0.2 s), 각 음 앞뒤 10 ms 페이드, 피크 0.5.

### 4-3. 앱별 출력 장치 인터롭 (`Windows/AppAudioEndpoint.cs`, Assembly-CSharp)

- `static bool TrySetForCurrentProcess(string deviceId, out string error)`
  - `RoGetActivationFactory("Windows.Media.Internal.AudioPolicyConfig")`로 팩토리를 얻는다. IID는 21H2 이후 `ab3d4648-e242-459f-b02f-541c70306324`를 먼저, 실패하면 이전 `2a59116d-6c4f-45e0-a74f-707e3fef9258`.
  - `SetPersistedDefaultAudioEndpoint(pid, eRender, eConsole|eMultimedia 각각, HSTRING)`. 장치 문자열 = `\\?\SWD#MMDEVAPI#{deviceId}#{e6327cad-dcec-4949-ae8a-991e976a79d2}`, 시스템 기본은 빈 HSTRING(null).
  - 인터페이스는 IInspectable 3칸 + 팩토리 vtable 순서를 그대로 지킨다(`CoreAudio`와 같은 원칙). HSTRING은 `WindowsCreateString`/`WindowsDeleteString` P/Invoke.
  - 모든 예외를 흡수하고 `false` + 오류 문자열을 반환한다.
- 장치 목록은 기존 `Jarvis.Tools.Native.CoreAudio.ListRenderDevices()`를 재사용한다(Assembly-CSharp는 이미 `JarvisHost`에서 Jarvis asmdef를 참조).
- 에디터에서는 no-op(`#if UNITY_EDITOR` → `true`)로 두어 에디터 오디오를 건드리지 않는다.

### 4-4. 적용기 (`AudioBridge/SoundOutputApplier.cs`, MonoBehaviour 없는 static)

- `ApplyVolume(float slider)` → `AudioListener.volume = VolumeModel.ToListenerVolume(slider)`.
- `ApplyDevice(string savedId)`
  - `Resolve`로 실제 id를 정하고, **직전 적용 id와 같으면 아무것도 안 한다**(설정창을 열 때마다 `LoadAll`이 불려 오디오가 끊기는 것 방지).
  - 다르면 `AppAudioEndpoint.TrySetForCurrentProcess` → 성공 시 `AudioSettings.Reset(AudioSettings.GetConfiguration())`.
  - 실패 시 `DebugLog` 경고 + `LastError` 보관(탭 안내 문구가 읽는다). 직전 적용 id는 갱신하지 않는다.
  - `Reset`은 재생 중인 소리를 끊는다 — 장치를 실제로 바꿀 때만 일어나므로 허용한다.
- **부팅:** `GameManager`의 설정 로드 직후(첫 TTS 이전) `ApplyVolume` + `ApplyDevice`를 부른다.

### 4-5. 사운드 탭 UI

- `Editor/SoundTabBaker.cs` — `JarvisTabBaker` 패턴(1회·멱등).
  - `Nav_초기화` 복제 → `Nav_사운드`, `ContentArea/Reset` 복제 → `Sound` 페이지(`Card`만 남김).
  - 카드 **출력**: 출력 장치 드롭다운 행, 볼륨 슬라이더 행(오른쪽 `NN%` 값 표시), 소리 테스트 버튼, 안내 문구(기본 숨김).
  - 카드 **입력**: 기존 마이크 행(`SettingContent` 프리팹 인스턴스)을 음성 페이지에서 **이동**(복제 아님) — `DropdownManager.dropdowns[9]`·`MicrophoneRecord.microphoneDropdown` 참조 보존.
  - `UISettingEnums`: `TabsEnum.Sound`(Voice 다음), `DropDownEnum.OutputDevice = 20`, `ScrollbarEnum.SoundVolume = 12`.
  - `SettingTabOrderBaker.Order`에 `(Sound, "Nav_사운드", "Sound", "기능")` 추가, `ButtonHeight = 30`. `ControlSkinOriginals`에 나브 ColorBlock 항목.
  - 폰트는 `UiTheme.Font*` 토큰만(`SceneFontScaleTests` 통과).
- `GUI/SettingsUi/SettingsBindingInstaller.cs`
  - 출력 장치: `AddDropdownText` — get은 `OutputDeviceModel` 옵션 라벨, set은 라벨 → `sound.outputDeviceId`·`outputDeviceName`. `onChanged` → `SoundOutputApplier.ApplyDevice`.
  - 볼륨: `AddScrollbar` → `sound.volume`, `onChanged` → `ApplyVolume` + % 라벨 갱신.
  - `LoadAll`에서 `Bindings.LoadAll()` 전에 출력 장치 옵션을 새로 만든다(캡처 디스플레이와 같은 위치).
- `GUI/SettingsUi/SoundTabController.cs`
  - 소리 테스트: 전용 `AudioSource`(런타임 생성, `GameManager.AudioSource`와 분리 → 립싱크·TTS 무간섭)에 `AudioClip.Create`로 만든 `TestTone`을 재생.
  - 탭 열 때 장치 목록 갱신, `SoundOutputApplier.LastError`가 있으면 안내 문구 "이 Windows에서는 출력 장치를 바꿀 수 없어요 — 시스템 소리 설정을 사용해 주세요" 표시.
- 연결: `UiRuntimeBootstrap.Tabs.cs`에 `WireSoundTab`(주석의 "13" 갱신), 필요 시 `SettingController.Tabs.cs`에 `OnTabSound`.
- `GuideViewer` 대체 문구에 사운드 탭 설명 추가. 자비스 `open_tab`은 enum 이름 파싱이라 `Sound`가 자동 지원된다.

### 4-6. 미리보기 원복

- 취소·✕ 닫기 → `CancelDraft` → `RestoreFromCurrent` → `LoadSettings`. `LoadAll`은 위젯을 조용히 맞출 뿐 `onChanged`를 부르지 않으므로, `LoadSettings`(바인딩 밖 적용 항목)에서 `SoundOutputApplier.ApplyVolume/ApplyDevice(Active.sound)`를 명시적으로 부른다. `ApplyDevice`의 직전 id 비교 덕분에 바뀐 적 없으면 오디오가 끊기지 않는다.

### 4-7. 마이크 결함 수정

- `MicrophoneRecord.CheckVadModel`에서 목록 채우기를 분리해 `RefreshMicOptions()`로 만들고, VAD 유무와 관계없이 `GameManager.Start`에서 채운다. VAD 조건은 녹음 시작 쪽에만 남긴다.
- `OnMicrophoneChanged`는 더 이상 `SelectedMicDevice`를 바꾸지 않는다(Draft 기록은 바인딩이 이미 한다).
- `MicrophoneRecord.ApplySavedDevice(string saved)` 신설 — `UtteranceSampler.ResolveDevice`와 같은 규칙(`""`·`"default"`·기본 라벨 → null, 목록에 없으면 null + 로그).
  - 부팅: 설정 로드 직후 호출.
  - 확인: `RunCommitSideEffects`에서 `prevMic`와 다를 때 호출하고, 녹음 중이면 기존 `OnRestart` 경로로 재시작.
- 판정 규칙은 순수 함수(`Settings/MicDeviceModel.Resolve`)로 빼서 샘플러와 공유하고 테스트한다.

## 5. 오류 처리

| 상황 | 동작 |
|---|---|
| 앱별 장치 API 없음/실패 | 시스템 기본으로 재생 계속, 경고 로그, 탭 안내 문구, 드롭다운은 계속 선택 가능(저장은 됨) |
| 저장 장치가 연결 안 됨(또는 장치 열거 실패) | Windows 앱별 지정을 **건드리지 않는다**(OS가 기본 장치로 재생, 재연결 시 복귀 기대). 저장값 보존, 드롭다운에 `(연결 안 됨)` — 코드 리뷰 2026-09-14 반영 |
| 재생 중 장치 분리 | Windows 동작에 맡김(§7 스파이크에서 확인해 기록) |
| 저장 마이크 없음 | 시스템 기본 마이크, 로그 |
| 볼륨 값 손상 | `Normalize`가 1로 |

## 6. 테스트

- **EditMode**
  - `VolumeModelTests`: 클램프·NaN·곡선·퍼센트.
  - `OutputDeviceModelTests`: 기본 옵션, 연결 안 됨 라벨, 이름 중복, 선택 인덱스, `Resolve` 폴백.
  - `TestToneTests`: 길이·피크 ≤ 0.5·양끝 0 근처.
  - `MicDeviceModelTests`: 기본 라벨·빈 값·목록 없음.
  - `AppSettingsTests`: `sound` 기본값·Normalize.
  - 기존 `SceneFontScaleTests` 통과.
- **베이커 SelfCheck**: 탭 14개·레일 높이(515 ≤ 520).
- **배치 컴파일 `error CS` 0 + EditMode 기준선 + Win64 빌드.**
- **수동 실측 (실빌드)**
  1. 출력 장치를 다른 장치로 → 소리 테스트가 그 장치에서 난다. 볼륨 믹서에도 같은 장치 표시.
  2. 취소 → 원래 장치로 돌아간다. 확인 후 재시작 → 선택 장치 유지.
  3. 시스템 기본 선택 → 볼륨 믹서의 앱별 지정이 사라진다.
  4. 선택 장치 분리 후 재시작 → 시스템 기본으로 재생, 드롭다운 `(연결 안 됨)`. 그 상태에서 장치를 다시 연결 → 앱을 재시작하지 않아도 그 장치로 돌아오는지(안 돌아오면 설정창 열기로 복귀되는지) 기록.
  5. 볼륨 20% → TTS가 작게 들리고 립싱크(2D·3D) 입 크기는 100%와 같다.
  6. 마이크를 다른 장치로 확인 → 재시작 뒤에도 그 마이크로 인식된다. 취소하면 바뀌지 않는다.
  7. 탭 레일: 최소 창 크기에서 14개 탭 모두 보인다.
  8. 출력 장치를 시스템 기본이 아닌 장치로 둔 상태에서 자비스 "볼륨 올려줘"·"출력 장치 뭐야" — 어느 장치 기준으로 동작하는지 기록(§7 부수 관찰: 캐릭터 출력 장치 기준이 예상). 불편하면 후속 과제로 분리.

## 7. 0단계 스파이크 (구현 전 필수)

실빌드(IL2CPP)에서 임시 코드로 확인한다.

1. `AppAudioEndpoint.TrySetForCurrentProcess(다른 장치)` → `AudioSettings.Reset` → TTS/테스트음이 그 장치로 나는가.
2. `Reset` 없이도 옮겨 가는가(그렇다면 `Reset` 생략 — 소리 끊김 제거).
3. 빈 HSTRING으로 지정 해제가 되는가.
4. 재생 중 장치 분리 시 동작.

1이 실패하면 구현을 멈추고 방식 B(자체 WASAPI 출력기)를 사용자와 다시 논의한다. 결과는 이 문서 §7에 기록한다.

### 결과 (2026-09-14) — **PASS**

환경: Windows 11 26200.9168, IL2CPP Win64 빌드(`97c120d` + 임시 하네스), 메인 스레드 아파트 MainSTA(`CoGetApartmentType` aptType=3). 재생 장치 3개(기본 Realtek Digital Output, 대상 LC32G5xT, BenQ GW2480). 예외·마샬링 오류 0건 — vtable 직접 호출(`GetDelegateForFunctionPointer`)이 IL2CPP에서 동작한다.

| 단계 | 결과 |
|---|---|
| 지정 전 `get` | `''` |
| A0 기본 | 활성 세션 = Realtek |
| `set(LC32G5xT)` → `get` | True, 같은 id 왕복 |
| **A1 지정만(Reset 없음)** | 활성 세션 = **LC32G5xT** (Realtek 세션 state=0) |
| B 지정 + Reset | 활성 세션 = LC32G5xT |
| C 해제(빈 HSTRING) + Reset | 활성 세션 = Realtek 복귀, `get` = `''` |
| **D 지정 남기고 재시작** | 새 프로세스가 Set 없이 시작부터 LC32G5xT 활성 — Windows가 exe 경로 기준으로 영속 적용 |

결정:
- **`AudioSettings.Reset` 생략** — OS가 열린 스트림을 즉시 옮긴다(A1). 장치를 바꿔도 재생 중 TTS가 끊기지 않는다(스펙 §4-4의 Reset 단계 삭제).
- 부팅 때 추가 작업 불필요(D) — "현재 지정과 같으면 아무것도 안 함"이 그대로 맞다.
- 4번(재생 중 장치 분리)은 자동 검증 불가 → §6 수동 실측 4번으로 확인.

부수 관찰(구현 시 유의):
- 앱별 지정이 걸린 프로세스에서는 `IMMDeviceEnumerator.GetDefaultAudioEndpoint`가 **지정된 장치를 기본으로 돌려준다**(D 실행의 장치 목록에서 LC32G5xT에 `*`). 따라서 같은 프로세스의 자비스 도구 — `CoreAudio.GetMasterVolume/SetMasterVolume/GetMute/SetMute`(볼륨·음소거), `ListRenderDevices`의 IsDefault 표시, `DefaultRenderDeviceIds`(출력 장치 전환 되돌리기 스냅샷) — 는 사용자가 사운드 탭에서 장치를 고른 동안 **시스템 기본 장치가 아니라 캐릭터 출력 장치**를 기준으로 동작한다. §6 수동 실측에 자비스 "볼륨 올려줘"·"출력 장치 바꿔줘" 동작 확인을 추가한다(8번).
