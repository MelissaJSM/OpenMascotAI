# 사운드 설정 탭: 출력 장치·볼륨·마이크 설계 (2026-09-14)

## 구현 상태

브랜치 `feature/sound-settings`, 계획 `docs/superpowers/plans/2026-09-14-sound-settings-tab.md`. 구현이 설계와 달라진 주요 지점(계획 "스펙 대비 조정" 참고):

- 출력 장치 드롭다운·볼륨 슬라이더는 `DropDownEnum`/`ScrollbarEnum` 슬롯이 아니라 **런타임 템플릿**(`SoundTabController`가 `BindingSet`에 직접 등록).
- 부팅 적용·미리보기 원복은 `LoadSettings` 명시 호출이 아니라 **바인딩 onChanged**로(§4-6).
- `AudioSettings.Reset` 없음 — §7 스파이크 결과로 삭제.
- Windows 11(22000+)에서 검증, Windows 10은 미검증(안내 문구로 처리).
- 빠진 장치도 앱별 지정은 저장 id로 유지(§4-4 `NeedsRoute`).
- 자비스 오디오 도구는 앱별 지정 중(`CoreAudio.ProcessRenderRouted`)을 가상화된 기본 장치로 보정해 동작(§4-8).
- 첫 부팅에 볼륨 믹서의 기존 앱별 지정을 한 번 가져온다(`routeAdopted`, §3).

남은 것 = §6 수동 실측.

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
| 출력 장치 방식 | **방식 A** — Windows 앱별 기본 장치(`Windows.Media.Internal.AudioPolicyConfig`) | 코드 작음, 재생·립싱크 경로 무변경. 사용자 선택. 비공개 API라 §7 스파이크로 먼저 검증, 실패 시 방식 B(자체 WASAPI 출력기) 재논의 |
| 지원 OS | Windows 11(22000+)에서 검증. Windows 10(19041~19045)은 옛 IID일 가능성이 높아 안내 문구로 처리(미검증) | 이 PC에서 검증할 수 없는 vtable 호출은 엉뚱한 메서드를 부를 위험 |
| 볼륨 적용 | `AudioListener.volume`, 지각 곡선 `v²` | `AudioSource.volume`은 립싱크 입력을 줄인다 |
| 볼륨 UI | 0~100% 슬라이더 + 소리 테스트 버튼 | 사용자 선택 |
| 반영 시점 | 출력 장치·볼륨 = 조작 즉시 미리보기(취소 시 원복), 마이크 = 확인 시 | 테스트 버튼으로 고른 장치를 확인할 수 있어야 한다. 마이크는 녹음 재시작이 필요해 기존 커밋 부수효과를 쓴다 |
| 마이크 저장 위치 | `voice.micDevice` 그대로 | 스키마 버전 올림·이관 불필요 |
| 볼륨 믹서 기존 지정 | 첫 부팅에 한 번 가져온다(`routeAdopted`) | 앱을 처음 이 빌드로 켜기 전에 볼륨 믹서에서 이미 앱별 장치를 지정해 둔 사용자가 있을 수 있다 — 사운드 탭이 그 지정을 못 본 척하지 않는다(사용자 결정 2026-09-14) |
| 잠금 예외 | 사운드 탭은 예외 없음(음성 탭 예외 유지) | 음성 탭 예외는 VAD 다운로드 화면 때문. 잠금 중에는 마이크도 바꿀 수 없다 |

## 4. 설계

### 4-1. 설정 (`Settings/AppSettings.cs`)

```csharp
[Serializable]
public class SoundSettings
{
    public string outputDeviceId = "";    // "" = 시스템 기본 장치. IMMDevice id
    public string outputDeviceName = "";  // 저장 시점의 친숙한 이름 — 연결 안 됨 라벨용
    public float volume = 1f;             // 0~1 (슬라이더 값, 곡선 적용 전)
    public bool routeAdopted = false;     // 볼륨 믹서 기존 지정을 한 번 가져왔는지 — SoundOutputApplier.AdoptPersistedRouteOnce
}
```

- `AppSettings.sound = new SoundSettings()`. 기존 JSON에 없으면 기본값 → 버전 올림 불필요.
- `Normalize()`: `sound == null`이면 생성, `volume`은 `VolumeModel.Clamp`(NaN → 1), `outputDeviceId`가 null이면 `""`, 빈 id면 이름도 `""`.
- 설정창 밖에서 직접 쓰는 필드가 없으므로 `CarryOverExternalFields` 변경 없음.

### 4-2. 순수 로직 (EditMode 테스트 대상)

- `Settings/VolumeModel.cs`
  - `Clamp(float)` — NaN → 1, 0~1 클램프.
  - `ToListenerVolume(float slider)` = `slider²`.
  - `Percent(float slider)` → 0~100 정수(라벨용), `Display(float slider)` → `"NN%"`.
- `Layout/OutputDeviceModel.cs` — 실제 API는 설계 초안과 다르다(스펙 대비 조정, 코드 리뷰 반영):
  - `DefaultLabel = "시스템 기본 장치"`, `MissingSuffix = " (연결 안 됨)"`, `UnknownName = "알 수 없는 장치"`.
  - `readonly struct Device(string Id, string Name)`, `sealed class Options { Labels, Ids, Names }`(같은 인덱스로 대응).
  - `Build(IReadOnlyList<Device> devices, string savedId, string savedName)` → `Options`. 첫 옵션은 항상 시스템 기본. 저장 id가 목록에 없고 비어 있지 않으면 `(savedName ?? UnknownName) + MissingSuffix` 옵션을 끝에 추가. 같은 이름 장치가 둘이면 두 번째부터 `이름 (2)`.
  - `IndexOfId(Options, string savedId)` → 옵션 인덱스. `""`·못 찾음·옵션 없음은 0.
  - `Resolve(IReadOnlyList<Device> devices, string savedId, out bool missing)` → 목록 기준 실제 장치 id(`""` = 시스템 기본). 저장 장치가 없으면 `""` + `missing = true`.
  - `NeedsRoute(IReadOnlyList<Device> devices, string savedId, string currentMultimedia, string currentConsole, out string target, out bool missing)` — 앱별 지정을 바꿔야 하는지와 그 대상(§4-4가 쓴다). 저장 장치가 목록에 있으면 `Resolve`의 id, 없으면(분리·열거 실패) **저장 id 그대로**(빠진 장치도 지정은 유지). 두 역할(멀티미디어·콘솔) 중 하나라도 대상과 다르면 `true`.
  - `AdoptableRoute(string savedId, string currentMultimedia, string currentConsole)` — 저장 장치가 이미 있으면(`savedId` 비어 있지 않음) 가져올 게 없어 `""`. 비어 있으면 멀티미디어 역할을 우선, 없으면 콘솔 역할, 둘 다 없으면 `""`(§4-9·부칙).
  - `ToEndpointPath(string deviceId)` / `FromEndpointPath(string path)` — IMMDevice id ↔ `AppAudioEndpoint`가 받는 장치 인터페이스 경로 왕복 변환(접두사 대소문자 무시).
- `Settings/MicDeviceModel.cs`
  - `DefaultSetting = "default"` — `VoiceSettings.micDevice` 초기값.
  - `Resolve(string saved, string defaultLabel, IEnumerable<string> available, out bool missing)` → 실제 녹음 장치(`null` = 시스템 기본). `""`·`DefaultSetting`·기본 라벨은 시스템 기본, 목록에 없으면 시스템 기본 + `missing = true`.
  - `BuildOptions(string defaultLabel, IEnumerable<string> devices)` → `[기본 라벨, 장치…]`(빈 이름은 건너뜀).
- `Audio/TestTone.cs` (`noEngineReferences`)
  - `float[] Generate(int sampleRate)` — 두 음(660 Hz 0.15 s → 880 Hz 0.2 s), 각 음 앞뒤 10 ms 페이드, 피크 0.5.

### 4-3. 앱별 출력 장치 인터롭 (`Windows/AppAudioEndpoint.cs`, Assembly-CSharp)

옛 IID 폴백은 두지 않는다(계획 조정 3) — `RoGetActivationFactory("Windows.Media.Internal.AudioPolicyConfig")`가 `ab3d4648-e242-459f-b02f-541c70306324` 한 종류로만 팩토리를 얻는다. 실패하면(E_NOINTERFACE/REGDB_E_CLASSNOTREG) 전용 접미사(`UnsupportedSuffix`)를 오류 문자열에 붙여 "이 Windows 빌드는 지원하지 않는다"를 `SoundOutputApplier`가 가려내게 한다.

- vtable 슬롯은 RCW(`[ComImport]`) 없이 직접 부른다(IL2CPP에 IInspectable 마샬링을 기대하지 않음) — IUnknown 3 + IInspectable 3 + 안 쓰는 메서드 19개 뒤에 `SetPersistedDefaultAudioEndpoint`(슬롯 25)·`GetPersistedDefaultAudioEndpoint`(슬롯 26).
- `static bool TrySetForCurrentProcess(string deviceId, out string error)` — 멀티미디어·콘솔 두 역할 모두 지정(`OutputDeviceModel.ToEndpointPath`로 장치 경로 조립, `deviceId` 빈 값 = 지정 해제). `WindowsCreateString`/`WindowsDeleteString` P/Invoke로 HSTRING을 만들고 해제.
- `static bool TryGetForCurrentProcess(out string multimedia, out string console, out string error)` — **두 역할을 각각 읽는다**(Set이 한 역할만 성공한 부분 지정을 알아채려고). 지정 없음은 `""`, 실패하면 둘 다 `""`.
- `CoIncrementMTAUsage`로 프로세스 수명 동안 암시적 MTA만 보장(스레드 아파트는 바꾸지 않음, 코드 리뷰 반영) — 실패해도 팩토리 획득은 그대로 시도.
- `const string UnsupportedSuffix` — "이 Windows 빌드는 앱별 출력 장치를 지원하지 않습니다". `RoGetActivationFactory`가 E_NOINTERFACE/REGDB_E_CLASSNOTREG일 때만 오류 문자열에 붙는다. 그 외 오류(일시적 실패)는 붙지 않아 `SoundOutputApplier`가 재시도 가능 여부를 구분한다.
- 모든 예외를 흡수하고 `false` + 오류 문자열을 반환한다.
- 장치 목록은 기존 `Jarvis.Tools.Native.CoreAudio.ListRenderDevices()`를 재사용한다(Assembly-CSharp는 이미 `JarvisHost`에서 Jarvis asmdef를 참조). 진단용 `CoreAudio.ListProcessSessions(pid)`(§7)도 같은 파일에 있다.
- 에디터 no-op은 이 파일이 아니라 `SoundOutputApplier`(§4-4) 쪽에 있다 — `AppAudioEndpoint` 자체는 에디터에서도 호출 가능한 순수 인터롭이고, "에디터에서는 Unity.exe에 앱별 지정을 남기지 않는다"는 정책은 호출자가 진다.

### 4-4. 적용기 (`AudioBridge/SoundOutputApplier.cs`, MonoBehaviour 없는 static)

- `ApplyVolume(float slider)` → `AudioListener.volume = VolumeModel.ToListenerVolume(slider)`.
- `ListDevices()` → `CoreAudio.ListRenderDevices()`를 `OutputDeviceModel.Device`로 감싼다. 열거 실패는 흡수하고 빈 목록.
- `ApplyDevice(string savedId, IReadOnlyList<OutputDeviceModel.Device> devices = null)` — 최종 로직은 "직전 적용 id와 비교"가 아니라 **Windows가 실제로 갖고 있는 두 역할 지정과 비교**(`NeedsRoute`, 코드 리뷰 반영):
  - `devices`가 없으면 `ListDevices()`로 새로 연다(탭이 이미 열거했으면 그 목록을 넘겨 재열거를 피한다).
  - `AppAudioEndpoint.TryGetForCurrentProcess`로 현재 멀티미디어·콘솔 지정을 읽는다. 실패하면 `Fail`(아래) 후 반환.
  - `OutputDeviceModel.NeedsRoute(devices, savedId, multimedia, console, out target, out missing)`가 `false`(두 역할 모두 이미 대상과 같음)면 아무것도 안 한다 — 설정창을 열 때마다 `LoadAll`이 불려도 오디오가 끊기지 않는다. `CoreAudio.ProcessRenderRouted`만 갱신하고 반환.
  - `true`면 `AppAudioEndpoint.TrySetForCurrentProcess(target, ...)`로 두 역할을 지정한다. `missing`(저장 장치가 목록에 없음)이어도 target(=저장 id)으로 지정을 시도한다 — 그래야 재연결 때 Windows가 그 장치로 돌려보내고, 미리보기 뒤 취소도 원래 지정으로 복원된다(코드 리뷰 2026-09-14). 그 지정이 거부되면(빌드에 따라 없는 인터페이스 경로를 받지 않을 수 있다) 지정 해제(`""`)로 폴백해 최소한 시스템 기본으로는 확실히 나가게 한다.
  - `AudioSettings.Reset`은 부르지 않는다 — §7 스파이크 결과로 Windows가 열린 스트림을 즉시 옮긴다. 재생 중 TTS가 끊기지 않는다.
  - 성공·no-op 모두 `CoreAudio.ProcessRenderRouted`를 갱신한다(§4-8이 이 값을 읽는다).
  - 실패 시 `Fail`이 `LastError`(오류 문자열)·`LastErrorUnsupported`(`AppAudioEndpoint.UnsupportedSuffix` 포함 여부 — 탭이 `UnsupportedMessage` vs `ApplyFailedMessage` 중 고른다)를 갱신하고 `Debug.LogWarning`.
  - 에디터에서는 no-op(`LastError`/`LastErrorUnsupported`만 초기화) — Unity.exe의 앱별 지정을 Windows에 남기지 않는다.
- **부팅:** `WireSoundTab`이 설치기 생성 뒤·첫 `LoadAll` 전에 `SoundOutputApplier.AdoptPersistedRouteOnce()`(§4-9)를 부르고, 이어서 §4-6의 onChanged 경로가 `ApplyVolume`/`ApplyDevice`를 적용한다. 탭 페이지가 없거나 `Bind` 실패 시(SoundTabBaker 미실행 등)에는 `WireSoundTab`이 직접 한 번 `ApplyVolume`/`ApplyDevice`를 불러 저장된 지정이 죽지 않게 한다.

### 4-5. 사운드 탭 UI

- `Editor/SoundTabBaker.cs` — `JarvisTabBaker` 패턴(1회·멱등).
  - `Nav_초기화` 복제 → `Nav_사운드`, `ContentArea/Reset` 복제 → `Sound` 페이지 → `Viewport/Content` = `[OutputCard, MicCard]`.
  - `OutputCard`(헤더 "스피커"): 비활성 템플릿 3종 — `RowTemplate`·`SliderTemplate`은 음성 탭 `SpeakerCard`에서 복제, `DropdownTemplate`(높이 50으로 정규화)은 마이크 드롭다운 행을 복제해 만든다. 런타임(`SoundTabController`)이 이 템플릿으로 출력 장치 행·볼륨 행·소리 테스트 버튼·안내 문구 2개(미지원/실패용 1개 + 상시 설명 1개)를 조립한다.
  - `MicCard`(헤더 "마이크"): 음성 탭의 "마이크 설정" 카드를 **이동**(복제 아님) — `DropdownManager.dropdowns[9]`·`MicrophoneRecord.microphoneDropdown` 참조 보존.
  - `UISettingEnums`: `TabsEnum.Sound = 4`(Voice 다음)만 추가한다. `DropDownEnum.OutputDevice`·`ScrollbarEnum.SoundVolume`은 만들지 않는다 — 출력 장치·볼륨은 씬 슬롯이 아니라 런타임 템플릿이라(계획 조정 1) 결합할 씬 배열이 없다.
  - `SettingTabOrderBaker.Order`에 `(Sound, "Nav_사운드", "Sound", "기능")` 추가, `ButtonHeight = 30`. `ControlSkinOriginals`에 나브 ColorBlock 항목. `SelfCheck`가 탭 개수(14)와 최소 창에서의 레일 높이(필요 515 ≤ 레일 520)를 강제.
  - 폰트는 `UiTheme.Font*` 토큰만(`SceneFontScaleTests` 통과).
- `GUI/SettingsUi/SettingsBindingInstaller.cs`
  - `public event Action OptionsRefreshing` — `LoadAll`이 `Bindings.LoadAll()`을 부르기 직전에 발생. 캡처 디스플레이 옵션 갱신·`MicrophoneRecord.RefreshMicOptions()` 다음에 이 이벤트를 발생시켜, 옵션 목록이 바뀌는 탭(사운드)이 자기 목록을 새로 채우게 한다.
  - 마이크 드롭다운(`dropdowns[9]`) 자체의 배선·값 로드/저장은 이 설치기가 그대로 맡는다(Draft만 바꾼다) — `SoundTabController`는 출력 장치·볼륨만 다룬다.
- `GUI/SettingsUi/SoundTabController.cs` — `Bind(Transform page, SettingsBindingInstaller installer)`가 카드·템플릿 3종을 찾고 실패하면(구성 결손) `false`를 돌려줘 호출자가 컴포넌트를 걷어 가게 한다.
  - `BuildRows()`가 `TemplateRowFactory`로 드롭다운 행·슬라이더 행·소리 테스트 버튼·안내 문구 2개를 조립하고 `installer.Bindings.Add(...)`로 직접 등록한다(출력 장치: get은 `OutputDeviceModel.IndexOfId`, set은 `sound.outputDeviceId`/`outputDeviceName`, onChanged는 `SoundOutputApplier.ApplyDevice`; 볼륨: get/set은 `sound.volume`(`VolumeModel.Clamp`), onChanged는 `ApplyVolume` + `%` 라벨 갱신).
  - `RefreshOptions()`(`OptionsRefreshing` 구독)가 `SoundOutputApplier.ListDevices()`로 다시 열거해 드롭다운 옵션을 채운다. 그 직후의 1회 `onChanged`(설치기의 `LoadAll`이 바로 뒤에 부른다)만 이 목록을 재사용하고(`_devicesFresh`), 그 뒤 사용자가 다시 고를 때는 낡았을 수 있어 `ApplyDevice`가 새로 연다.
  - 소리 테스트: 전용 `AudioSource`(런타임 생성, `GameManager.AudioSource`와 분리 → 립싱크·TTS 무간섭)에 `AudioClip.Create`로 만든 `TestTone`을 재생, `CoreAudio.ListProcessSessions`로 실제 재생 세션을 로그(에디터 제외).
  - 안내 문구는 `SoundOutputApplier.LastError`가 있을 때만 보이고, `LastErrorUnsupported`에 따라 `UnsupportedMessage`("이 Windows에서는 출력 장치를 바꿀 수 없어요 — Windows 설정 > 소리 > 볼륨 믹서에서 바꿔 주세요") 또는 `ApplyFailedMessage`("출력 장치를 바꾸지 못했어요 — 다시 골라 보거나 Windows 설정 > 소리 > 볼륨 믹서에서 바꿔 주세요") 중 고른다.
- 연결: `UiRuntimeBootstrap.Tabs.cs`의 `WireSoundTab` — 설치기 생성 뒤·첫 `LoadAll` 전에 `SoundOutputApplier.AdoptPersistedRouteOnce()`(§4-9)를 먼저 부르고, 탭 컨트롤러를 배선한다. 탭 이동은 `OnTabSimple`(전용 `OnTabSound` 없음)을 쓴다.
- `GuideViewer` 대체 문구에 사운드 탭 설명 추가. 자비스 `open_tab`은 enum 이름 파싱이라 `Sound`가 자동 지원된다.

### 4-6. 미리보기 원복

취소·✕ 닫기가 별도로 `ApplyVolume`/`ApplyDevice`를 부르지 않는다(계획 조정 2, 설계 초안과 다르다). `SettingsBindingInstaller`의 `Binding.LoadFromSource`가 값을 되돌릴 때마다 그 바인딩의 `onChanged`를 함께 부르므로, 부팅 `LoadAll`·설정창 열기·취소·확인이 전부 §4-5의 같은 onChanged 경로(`SoundOutputApplier.ApplyDevice`/`ApplyVolume`)를 탄다(글자 크기 미리보기와 같은 방식). `ApplyDevice`가 Windows의 실제 지정과 비교해 no-op을 판단하므로(§4-4 `NeedsRoute`) 바뀐 적이 없으면 오디오가 끊기지 않는다.

### 4-7. 마이크 결함 수정

- `MicrophoneRecord.CheckVadModel`에서 목록 채우기를 분리해 `RefreshMicOptions()`로 만들고, VAD 유무와 관계없이 채운다(호출부는 여전히 `CheckVadModel`이지만 VAD 조건은 `RuntimeState.IsExistedVad` 판정에만 남는다). `RefreshMicOptions()`는 옵션을 갈아 끼우기 전에 **현재 표시 중인 라벨을 기억해 갈아 끼운 뒤 같은 텍스트로 복원**한다(코드 리뷰 반영) — 설정창이 열린 채 VAD 다운로드가 끝나는 등 `LoadAll` 밖에서 불려도 보이던 장치가 바뀌지 않는다. 사라진 장치면 기본 라벨(인덱스 0). `SettingsBindingInstaller.LoadAll`도 `OptionsRefreshing` 발생 전에 이를 호출한다.
- `OnMicrophoneChanged`는 삭제됐다 — 드롭다운 조작은 Draft만 바꾸고(설치기 바인딩), 실제 녹음 장치는 아래 `ApplySavedDevice`가 정한다.
- `MicrophoneRecord.ApplySavedDevice(string saved)` — `UtteranceSampler.ResolveDevice`와 같은 규칙(`MicDeviceModel.Resolve`: `""`·`MicDeviceModel.DefaultSetting`("default")·기본 라벨 → 시스템 기본, 목록에 없으면 시스템 기본 + 로그).
  - 부팅: `GameManager.Start`에서 설정 로드 직후 호출.
  - 확인: `SettingController.RunCommitSideEffects`에서 항상 호출하고(값이 같아도 무해), 녹음 중이면 기존 재시작 경로가 새 장치로 다시 연다.
- 판정 규칙은 순수 함수(`Settings/MicDeviceModel.Resolve`/`BuildOptions`)로 빼서 샘플러와 공유하고 테스트한다.

### 4-8. 자비스 오디오 도구 — 앱별 지정 중의 동작 (`Jarvis/Tools/SystemTools.cs`, `Jarvis/Tools/Native/CoreAudio.cs`)

앱별 출력 지정이 걸리면 `IMMDeviceEnumerator.GetDefaultAudioEndpoint`가 이 프로세스에서 **지정된 장치를 기본으로 돌려준다**(§7 부수 관찰) — 즉 자비스가 "시스템 기본 장치"를 물어보면 사운드 탭에서 고른 캐릭터 출력 장치가 나온다. `CoreAudio.ProcessRenderRouted`(bool, static)가 이 상태를 들고 있고 `SoundOutputApplier.ApplyDevice`가 적용·확인할 때마다 갱신한다(Jarvis asmdef는 Assembly-CSharp를 참조할 수 없어 값을 `CoreAudio`에 둔다).

- `set_audio_output`: `ProcessRenderRouted`가 켜져 있으면 "이미 이 장치로 나가고 있다" 지름길과 되돌리기(Undo) 스냅샷을 **건너뛴다** — `IsDefault`·역할별 스냅샷이 가상화돼 있어 믿을 수 없다. 전환 자체는 `CoreAudio.SetDefaultRenderDevice`(비공개 `IPolicyConfig`)가 실제 시스템 기본을 그대로 바꾸므로 다른 장치를 쓰는 다른 앱에도 적용된다. 성공 메시지에 "캐릭터 목소리는 사운드 탭에서 고른 장치로 계속 나가요"를 덧붙인다.
- `DescribeOutputs(devices, routed)` — 라우팅 중이면 "현재: (캐릭터 목소리는 사운드 탭에서 따로 지정됨 — 시스템 기본은 확인 불가)"로 시작하고 장치별 "(현재)" 표시를 생략한다(`AudioDeviceMatchTests.DescribeOutputs_*`).
- `set_volume`/`get_volume`/`set_mute`: 결과 문구에 라우팅 중이면 " (캐릭터 출력 장치 기준)"을 덧붙인다(`RoutedNote()`) — 마스터 볼륨·음소거가 캐릭터 출력 장치 기준으로 동작하기 때문.
- `SetAppVolume`(앱별 볼륨)은 활성 재생 장치 **전부**의 세션을 스캔한다 — 기본 장치만 보면 앱별 출력 장치로 다른 장치에 나가는 앱을 놓친다. 모든 장치의 세션 매니저 획득이 실패하면 도구는 `audio_failed`로 보고한다(예외를 던지는 대신 흡수해 캐치되는 경로).

### 4-9. 볼륨 믹서 기존 지정 가져오기 (`SoundOutputApplier.AdoptPersistedRouteOnce`)

이 빌드 이전에 볼륨 믹서에서 앱별 출력 장치를 이미 지정해 둔 사용자를 위해, 처음 한 번만 그 지정을 사운드 설정으로 가져온다(사용자 결정 2026-09-14).

- `SoundSettings.routeAdopted`(bool, 기본 `false`). `WireSoundTab`이 부팅 첫 `LoadAll`보다 먼저 부른다 — 이 시점엔 `SettingsService.Draft`가 아직 없어 `Current`에 바로 써도 안전하고, 여기서 채택한 값이 곧 이어질 `LoadAll`·바인딩이 읽는 값이 된다.
- 이미 채택했으면(`routeAdopted == true`) 아무것도 안 한다.
- `AppAudioEndpoint.TryGetForCurrentProcess`로 현재 멀티미디어·콘솔 지정을 읽는다. 실패가 "이 Windows는 아예 지원 안 함"(`UnsupportedSuffix`) 종류면 앞으로도 가져올 게 없으므로 `routeAdopted = true`로 마킹하고 저장한다. 그 외(일시 실패)는 마킹 없이 돌아가 다음 부팅에 재시도한다.
- `outputDeviceId`가 비어 있고(아직 저장 장치 없음) Windows에 이미 지정이 있으면(`OutputDeviceModel.AdoptableRoute` — 멀티미디어 역할 우선, 없으면 콘솔 역할) 그 id를 `sound.outputDeviceId`로, 장치 목록에서 찾은 이름을 `outputDeviceName`으로 채운다.
- 저장 장치가 이미 있으면(`AdoptableRoute`가 `""`) 가져올 게 없다 — 사운드 탭이 이미 출처다.
- 마지막에 항상 `routeAdopted = true` + `SettingsService.Save()`. 설정 초기화 뒤에는 `false`로 되돌아가지만, 그때는 이미 초기화가 출력 장치 지정을 지운 뒤라 가져올 게 남아 있지 않다.
- 에디터에서는 no-op(마킹도 안 한다 — 에디터에는 표시 장치별 지정이라는 개념이 없다).

## 5. 오류 처리

| 상황 | 동작 |
|---|---|
| 앱별 장치 API 없음/실패 | 시스템 기본으로 재생 계속, 경고 로그, 탭 안내 문구(`ApplyFailedMessage`), 드롭다운은 계속 선택 가능(저장은 됨) |
| 이 Windows 빌드가 앱별 출력 장치를 아예 지원하지 않음(E_NOINTERFACE 등) | 탭 안내 문구가 `UnsupportedMessage`로 바뀐다("Windows 설정 > 소리 > 볼륨 믹서에서 바꿔 주세요") |
| 저장 장치가 연결 안 됨(또는 장치 열거 실패) | Windows 앱별 지정은 **저장 id로 유지**한다(`NeedsRoute`가 missing이어도 target = savedId) — OS가 그동안 시스템 기본으로 재생하고, 재연결되면 그 장치로 돌아간다. 저장값 보존, 드롭다운에 `(연결 안 됨)` |
| 재생 중 장치 분리 | Windows 동작에 맡김 — §6 수동 실측 4번으로 확인 |
| 볼륨 믹서 기존 지정(첫 부팅) | `AdoptPersistedRouteOnce`가 한 번 가져와 사운드 탭에 반영, 이후는 사운드 탭 설정값이 출처(믹서 변경은 설정창 열기/부팅 때 덮어쓴다) |
| Windows 10(19041~19045) | 옛 IID일 가능성이 높아 미검증 — 실패하면 `UnsupportedMessage` |
| 일시적 적용 실패(장치는 있는데 Set 실패) | `ApplyFailedMessage` — "다시 골라 보거나 볼륨 믹서에서 바꿔 주세요" |
| 저장 마이크 없음 | 시스템 기본 마이크, 로그 |
| 볼륨 값 손상 | `Normalize`가 1로 |

## 6. 테스트

- **EditMode**
  - `VolumeModelTests`: 클램프·NaN·곡선·퍼센트·`Display`.
  - `OutputDeviceModelTests`: 기본 옵션, 연결 안 됨 라벨, 이름 중복, 선택 인덱스, `Resolve` 폴백, `NeedsRoute`(두 역할 비교·부분 지정 복구·missing이어도 저장 id 유지), `AdoptableRoute`(저장값 있음/둘 다 비어 있음/멀티미디어 우선/콘솔만/`null`), `EndpointPath` 왕복(대소문자 접두사 포함).
  - `TestToneTests`: 길이·피크 ≤ 0.5·양끝 0 근처.
  - `MicDeviceModelTests`: 기본 라벨·빈 값·목록 없음.
  - `AppSettingsTests`: `sound` 기본값(`routeAdopted` 포함)·Normalize.
  - `AudioDeviceMatchTests`: 장치 이름 매칭(정확/부분/모호/없음) + `DescribeOutputs_NotRouted_MarksDefault`/`DescribeOutputs_Routed_NoCurrentMark`(§4-8).
  - 기존 `SceneFontScaleTests` 통과.
- **베이커 SelfCheck**: 탭 14개·레일 높이(515 ≤ 520), 드롭다운 템플릿 높이(50) 정규화.
- **배치 컴파일 `error CS` 0 + EditMode 기준선 + Win64 빌드.**
- **수동 실측 (실빌드)**
  1. 출력 장치를 다른 장치로 → 소리 테스트가 그 장치에서 난다. 볼륨 믹서에도 같은 장치 표시.
  2. 취소 → 원래 장치로 돌아간다. 확인 후 재시작 → 선택 장치 유지.
  3. 시스템 기본 선택 → 볼륨 믹서의 앱별 지정이 사라진다.
  4. 선택 장치 분리 후 재시작 → 시스템 기본으로 재생, 드롭다운 `(연결 안 됨)`. 그 상태에서 장치를 다시 연결 → 앱을 재시작하지 않아도 그 장치로 돌아오는지(안 돌아오면 설정창 열기로 복귀되는지) 기록.
  5. 볼륨 20% → TTS가 작게 들리고 립싱크(2D·3D) 입 크기는 100%와 같다.
  6. 마이크를 다른 장치로 확인 → 재시작 뒤에도 그 마이크로 인식된다. 취소하면 바뀌지 않는다.
  7. 탭 레일: 최소 창 크기에서 14개 탭 모두 보인다.
  8. 출력 장치를 시스템 기본이 아닌 장치로 둔 상태에서 자비스 "볼륨 올려줘"·"출력 장치 뭐야" — 캐릭터 출력 장치 기준으로 동작하고(" (캐릭터 출력 장치 기준)"/DescribeOutputs 가상화 문구), 되돌리기·"이미 …" 지름길이 없는지 확인(§4-8).
  9. 이전 빌드에서 볼륨 믹서로 앱 출력 지정 → 새 빌드 첫 부팅 → 사운드 탭에 그 장치가 선택돼 있고 소리도 그 장치로 난다(`AdoptPersistedRouteOnce`).
  10. 앱 실행 중 볼륨 믹서에서 출력 장치를 바꿈 → 설정창을 열면 저장값으로 복귀한다(믹서 변경이 출처를 덮지 않는다).
  11. 미리보기 상태(장치를 바꿔 본 채)에서 기타 탭 > 재시작 → 저장 장치로 복귀. 초기화 → 시스템 기본·볼륨 믹서 지정 제거.
  12. 볼륨 20%로 미리보기 → 취소하면 원래 볼륨으로 복귀, 확인하면 재시작 뒤에도 20% 유지.
  13. TTS 재생 중 출력 장치를 전환해도 끊김 없이 옮겨간다(스파이크 A1 결과 확인).
  14. VAD 미설치 상태에서 마이크 목록·음성 탭 다운로드 화면·다운로드 완료 시에도 사운드 탭 드롭다운이 계속 보인다.
  15. 마이크 녹음 중 장치를 바꾸고 확인 → 새 장치로 인식되고 2005/2006류 오류가 없다.
  16. 사운드 탭에서 마이크를 바꾼 뒤 확인을 누르기 전에 화자 등록을 하면 기존(확인 전) 마이크로 녹음된다(기록만, 의도된 동작).
  17. 잠금 ON 상태에서 사운드 탭이 비활성(예외 없음, §3).
  18. 에디터 Play 모드에서 사운드 탭을 조작해도 예외가 없고 Unity.exe에 볼륨 믹서 앱별 지정이 생기지 않는다.
  19. 자비스 지정 중 "크롬 볼륨 30%"가 다른 장치를 쓰는 앱에도 적용되고, "출력 장치를 스피커로 바꿔줘" 뒤에도 캐릭터 목소리는 사운드 탭에서 고른 장치를 유지한다.
  20. 설정창 드롭다운 행(50px)이 다른 행과 겹치거나 레이아웃이 넘치지 않는다.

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
