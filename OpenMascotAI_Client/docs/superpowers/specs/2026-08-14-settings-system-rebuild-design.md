# 설정 시스템 전면 재구축 설계 (2026-08-14)

## 배경 및 문제 (실측)

- `SettingData`: 정적 public 필드 수십 개짜리 전역 상태. 이름·타입 어긋남 다수
  (`IsVsync`가 int, `IsFrameLimit`이 float, `IsLookTarget`↔키 `"IsMouseChaser"`).
- 같은 매핑이 3곳에 중복: PlayerPrefs 키 ↔ `SettingData` (SaveController.SaveSettings /
  GetPlayerPref), UI 위젯 ↔ `SettingData` (SettingController.CallSettingData),
  UI 위젯 ↔ 엔진 (DropdownManager 등의 `isClick` 이중 경로 메서드들).
- 그래픽 프리셋이 `SaveController.OnGraphic`의 switch문에 하드코딩 — 값 하나
  바꾸려도 코드 수정 필요. 유니티의 데이터 주도(에셋) 이점을 못 씀.
- PlayerPrefs 직접 접근이 1차 코드 9개 파일에 산재 (창 위치, 캐릭터 위치·스케일,
  잠금 해시, 서버 IP 등). Windows에서는 레지스트리에 저장되어 포터블 배포 목표와 상충.
- UI 접근이 전부 `Dropdowns[(int)Enum.X]` 인덱스 배열 — 항목 추가 시 enum·배열·매핑
  3곳 수정, "결번" 주석 누적.

## 확정된 방향 (사용자 선택)

1. 범위: **설정 계열 전부** — 설정 탭 파이프라인 + 그래픽 프리셋 + 산재 PlayerPrefs 흡수.
2. 저장 백엔드: **JSON 파일 전환** (`settings.json`) + 기존 PlayerPrefs 값 최초 1회 마이그레이션.
3. 프리셋: **ScriptableObject 에셋** (프리셋 1개 = 에셋 1개) + 순수 C# 적용기.
4. UI 연결: **선언적 바인딩** (위젯 1개 = 필드 1개, 등록 한 줄).

## 아키텍처 (5계층)

```
AppSettings          직렬화 가능한 순수 C# 데이터 클래스 — 설정의 유일한 원본
SettingsStore        JSON 파일 I/O + PlayerPrefs 1회 마이그레이션 (순수 C#, 테스트 가능)
SettingsService      런타임 보관: Current(확정값) + Draft(편집 사본), 커밋/취소
SettingsBinder       위젯↔필드 1:1 선언 바인딩 (드롭다운·토글·슬라이더·입력창)
Appliers             설정 → 엔진 반영 (GraphicsApplier, NotificationApplier 등)
```

- 위 3계층(AppSettings/SettingsStore/GraphicsConfig 해석)은 UnityEngine 비의존
  순수 C#으로 만들어 EditMode 테스트 대상. 파일 위치는 `Assets/Scripts/ProjectLucia/Settings/`.
- 매핑 중복 3곳 → 바인딩 등록 1곳. 항목 추가 = 필드 1개 + 바인딩 1줄.

## 1. 데이터 모델 — `AppSettings`

`[Serializable]` 중첩 클래스. JsonUtility로 직렬화한다(추가 패키지 없음 —
딕셔너리 미지원이므로 창 레이아웃은 리스트로 표현).

| 섹션 | 필드 (구 키) |
|---|---|
| `Character` | touchMotion(IsTouchMotion), idleMotion(IsIdleMotion), idleMotionRandom(IsIdleMotionRandom), idleRandomMax/Min(IdleMotionRandomMax/Min), idleFixed(IdleMotionFixed), lookTarget(IsMouseChaser), thinkBalloon(IsThinkBalloon), scaleFactor(Live2DScaleFactor), posX/Y/Z(Live2D_X/Y/Z) |
| `Chat` | keyboardInput(IsInputKeyboard), talkingFontSize(talkingFontSize), bubbleText(BubbleTextValue), iconFade(IconFade) |
| `Graphics` | presetId(presetIndex), custom: `GraphicsConfig`(antiIndex, Vsync, FXAAFastMode, FXAAAlphaKeep, JitterSpread, StaionaryBlending, MotionBlending, Sharpness, MsaaQuality, SmaaQuality, AnisotropicFiltering, MipMap, DynamicResolution, RenderingPath), frameLimit(FrameLimit) |
| `Server` | ip(SetserverIP), port(SetserverPort) |
| `Voice` | micDevice(MicDevice), callNow(IsCallNow), callName(CallName) |
| `Desktop` | minSendInterval(MinSendInterval), realTalkPixel(RealTalkPixel), captureVisible(IsCaptureVisible) |
| `Profile` | userName(UserName), birthDate(UserBirthDate), gender(UserGender) |
| `Lock` | lockingOn(IsLockingOn), bootingLocked(IsBootingLocked), pwHash(LockPasswordHash), pwSalt(LockPasswordSalt) — 평문 legacy 키 LockPassword는 삭제 대상 |
| `Windows` | 창별 `{id, x, y, w, h}` 리스트 (DraggableWindow의 `{prefix}_X/_Y/_W/_H`, prefix 예: Win_Setting, Win_Log) |
| `Misc` | debug(IsDebug), emotion(IsEmotion), alertNotification(IsAlertNotification), statusDockLeft(StatusDockLeft) |

- 이름·타입을 전부 바로잡는다 (bool은 bool로, `Is` 접두어 남발 제거).
- 최상위에 `version` 필드(int, 초기 1).
- 정적 전역 `SettingData`는 **삭제**. 읽기 지점은 `SettingsService.Current.섹션.필드`로
  기계적 치환. `IsStartMode`/`IsRealTalk`/`IsThink`/`IsExistedVad` 등 **저장되지 않는
  런타임 상태**는 설정이 아니므로 별도의 작은 런타임 상태 클래스로 분리해 남긴다.

## 2. 저장 계층 — `SettingsStore`

- **위치**: 실행 파일 옆 `settings.json` (포터블 목표 부합). 에디터에서는 프로젝트
  루트. 쓰기 권한 실패 시 `Application.persistentDataPath` 폴백 — 부팅 시 1회 판정.
- **원자적 저장**: 임시 파일에 쓴 뒤 교체(File.Replace / Move) — 저장 중 크래시로
  파일이 깨지지 않음.
- **손상 처리**: 파싱 실패 시 원본을 `settings.json.bak`으로 치우고 기본값 재생성
  (조용히 덮어쓰지 않는다).
- **마이그레이션**: settings.json이 없으면 위 표의 구 키 전체를 PlayerPrefs에서 읽어
  1회 변환 후, 알려진 1차 키만 삭제. `Reporter_*`(ThirdParty)는 건드리지 않는다.
  죽은 키(ChangeThreshold, IsWhisperModel, SetMySql* 등 기존 DeleteKey 대상 일체와
  legacy Live2DSizeValue·평문 비밀번호 키)는 값을 읽지 않고 삭제만 한다.
- 저장 API는 명시적 `Save()` 1개 — 지금처럼 트레이 토글 등이 개별 키를 즉시
  기록하는 경로도 `SettingsService.Current` 수정 + `Save()`로 통일.

## 3. 그래픽 — ScriptableObject 프리셋 + 단일 적용기

- `GraphicsConfig` (`[Serializable]`, 순수 C#): qualityLevel, vsync, antiMode,
  msaaQuality, fxaaFastMode, fxaaAlphaKeep, smaaQuality, taaJitterSpread,
  taaStationaryBlending, taaMotionBlending, taaSharpness, anisotropicFiltering,
  mipmapLimit, renderingPath, dynamicResolution — 그래픽 상태 전체를 값 하나로 기술.
- `GraphicsPresetAsset : ScriptableObject` — `GraphicsConfig` 1개 + 표시 이름.
  VeryLow~Ultra 6개 에셋을 `Assets/Settings/GraphicsPresets/`에 생성. 프리셋 목록은
  `GraphicsPresetLibrary`(ScriptableObject, 에셋 리스트 보유) 하나로 참조 — 값 수정은
  인스펙터에서, 코드 빌드 불필요.
- 현 하드코딩 값(OnGraphic switch + ProjectSettings 품질 레벨의 실제 값)을 그대로
  에셋 초기값으로 옮긴다 — 동작 변화 없음이 기준.
- `GraphicsApplier.Apply(GraphicsConfig, Camera, PostProcessLayer)` 단일 적용점.
  MSAA↔포스트프로세스 AA 상호배타, VSync 시 프레임 제한 무시 같은 규칙도 여기 집약.
- 프리셋 선택 UI: 비커스텀 → 라이브러리의 에셋 config를 표시·적용, 세부 위젯
  interactable=false. Custom → `AppSettings.Graphics.custom`을 표시·적용,
  interactable=true. `SaveController.OnGraphic`의 switch와 `DropdownManager`의
  그래픽 적용 메서드들은 전부 삭제.

## 4. 설정창 흐름 — Draft 방식

- 열기: `Draft = Current 딥카피` → 바인더가 Draft 값을 위젯에 로드(notify 없음).
- 위젯 조작: 바인더가 Draft를 갱신하고 즉시 미리보기 적용(그래픽은 지금처럼 실시간).
- 확인: `Current = Draft` 커밋 + `Save()` + 부수효과 실행(마이크 재시작, 알림 모드,
  서버 재접속 등 — 기존 Apply 경로의 부수효과를 커밋 훅으로 이관).
- 취소/✕: Draft 폐기 + Current 재적용(미리보기 원복).
- 기존 `isClick(true/false)` 이중 경로와 `CallSettingData`는 전부 사라진다.

## 5. 바인딩 — `SettingsBinder`

- 위젯 타입별 바인딩 4종: `BindDropdown(dd, get, set)`, `BindToggle`, `BindSlider`,
  `BindInput`. get/set은 Draft를 대상으로 하는 람다.
- 등록은 `SettingsBindingInstaller` 한 파일에 모은다. 위젯 참조는 **기존 매니저들의
  리스트(Dropdowns/Toggles/Scrollbars/Inputs)를 그대로 참조** — 씬은 건드리지 않는다
  (씬 베이크 원칙 유지).
- 종속 UI 규칙(예: VSync 꺼짐일 때만 프레임 제한 표시, AA 모드별 패널 전환,
  랜덤/고정 모션 위젯 전환)은 바인딩에 붙는 onChanged 훅으로 선언.
- 매니저들(DropdownManager·ToggleManager·SideBarManager·InputHandler)은 설정 외
  역할만 남기고 대폭 축소. `UISettingEnums`의 위젯 인덱스 enum은 바인딩 전환이 끝난
  범위부터 제거.

## 6. 산재 키 흡수

| 파일 | 현재 | 전환 |
|---|---|---|
| DraggableWindow | `{prefix}_X/_Y/_W/_H` 직접 기록 | `Windows` 섹션 경유 |
| CharacterScaleController / CharacterDragController / SaveController | Live2D_X/Y/Z, Live2DScaleFactor 3곳 중복 기록 | `Character` 섹션, 기록 주체 단일화 |
| LockController | 해시·솔트·잠금 플래그 직접 기록 | `Lock` 섹션 |
| InputHandler | SetserverIP/Port, UserName 직접 기록 | `Server`/`Profile` 섹션 |
| GameManager / UiRuntimeBootstrap / ServerClient | IsLockingOn 읽기, StatusDockLeft, CallName 등 | 해당 섹션 |

1차 코드의 PlayerPrefs 직접 호출은 마이그레이션 코드 한 곳만 남는다.

## 7. 에러 처리

- 로드: 파일 없음 → 마이그레이션 or 기본값. 파싱 실패 → `.bak` 보존 + 기본값.
- 저장: 실패 시 로그만 남기고 메모리 값 유지(다음 저장에서 재시도). 원자적 쓰기로
  부분 손상 방지.
- 범위 밖 값(구식 저장값 포함)은 로드 직후 정규화 훅에서 클램프
  (예: IconFade>1→1 흡수 규칙 이관, NaN 위치 가드 유지).

## 8. 테스트 전략

기존 `Assets/Tests/EditMode/` 순수 모델 패턴을 따른다.

- SettingsStore: 직렬화 라운드트립, 손상 파일 → bak+기본값, 마이그레이션 매핑
  (구 키 표 전체), 죽은 키 삭제, 원자적 쓰기(임시 파일 경유).
- AppSettings: 기본값, 정규화(클램프) 규칙.
- GraphicsConfig: 프리셋 해석(비커스텀→에셋, 커스텀→저장값), 상호배타 규칙
  (MSAA↔PPAA, VSync↔프레임 제한)을 순수 판정 함수로 분리해 검증.
- Draft: 커밋/취소 의미론(딥카피 독립성, 취소 시 Current 불변).
- 바인더: 순수 부분(값 왕복, notify 억제 규칙)을 위젯 어댑터 인터페이스로 추상화해 검증.

## 9. 실행 단계 (단계별 커밋)

1. **데이터 모델 + Store**: AppSettings/SettingsStore/마이그레이션 + 테스트.
   기존 코드는 아직 안 건드림.
2. **그래픽**: GraphicsConfig/프리셋 에셋 6종/라이브러리/Applier + 프리셋 UI 전환.
   OnGraphic switch 삭제.
3. **바인딩**: SettingsBinder + Installer + Draft 흐름. CallSettingData·isClick
   패턴 삭제, SaveController의 설정 탭 매핑 삭제.
4. **산재 키 흡수**: 6절 표의 파일들 전환.
5. **SettingData 제거**: 전역 읽기 지점 치환, 런타임 상태 분리, UISettingEnums 정리,
   죽은 코드 삭제.

각 단계 완료 기준: 전체 EditMode 테스트 통과 + 해당 범위 동작 변화 없음.
최종 단계 후 수동 스모크(설정 저장/로드/취소, 프리셋 전환, 마이그레이션 1회,
창·캐릭터 위치 복원, 잠금)를 체크리스트로 수행한다.

## 스코프 제외

- ThirdParty(Unity-Logs-Viewer Reporter)의 자체 PlayerPrefs 키.
- 서버(Python) 측 저장 구조, SQLite(대화 기록) — 이번 공사 범위 아님.
- 씬 파일 수정 — 바인딩은 전부 코드 배선.
