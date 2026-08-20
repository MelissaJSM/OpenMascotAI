# 캐릭터별 감정 이미지(말풍선·채팅 프로필) 교체 설계

- 작성일: 2026-08-16
- 대상: Unity 클라이언트 (`Assets/Scripts/ProjectLucia`)
- 브랜치: `master`에서 새 브랜치(캐릭터 교체 시스템 병합 후 후속 작업)
- 선행 스펙: `2026-08-15-live2d-character-swap-design.md`(§3 매니페스트·§6 설정 UI), `2026-08-14-settings-system-rebuild-design.md`

## 0. 요약

Live2D 캐릭터는 이제 런타임에 교체되지만, **감정 말풍선(ThinkPanel)과 채팅 로그의 어시스턴트 프로필 이미지는 여전히 루시아 얼굴 5장이 씬에 고정**돼 있다. 이 둘을 캐릭터별 "감정 이미지 세트"로 묶어 설정창에서 슬롯별로 교체할 수 있게 한다.

| 항목 | 결정 |
|---|---|
| 귀속 단위 | **캐릭터별**. `Characters/<id>/` 안에 이미지 + `lucia.character.json`에 슬롯 매핑 |
| 슬롯 | 5개 고정: `Idle`(평상)·`Happy`(기쁨)·`Sad`(슬픔)·`Angry`(화남)·`Loading`(생각중). 말풍선은 5개 전부, 채팅 프로필은 앞 4개(생각중→평상) |
| 폴백 | 슬롯이 비었거나 파일이 없으면 **내장 루시아 이미지**(`LogController.emotionSprite`, 씬 고정) 사용. 기본 캐릭터 Lucia는 아무 파일도 넣지 않는다 |
| 소비처 | ① `EmotialController` 말풍선 ② `LogController` 채팅 행 프로필 — 둘 다 같은 리졸버 |
| UI | 설정 > Live2D 탭, `캐릭터` 카드 바로 아래 **`감정 이미지` 카드**. 슬롯 5행(썸네일·라벨·[변경]·[기본으로]). 즉시 반영·즉시 저장(캐릭터 카드와 같은 Draft 예외) |
| 파일 형식 | PNG·JPG(JPEG). 크기 제한 없음(원본 유지), 4096 초과 시 진단 경고 1줄 |
| 이미지 저장 | 파일 대화상자로 고른 원본을 `Characters/<id>/emotion/<slot>.<ext>`로 복사(같은 슬롯의 다른 확장자 잔재는 삭제) |

## 1. 배경(실측)

- 말풍선: `EmotialController.UpdateLive2DExpression`이 `EmotionMapBalloon`(감정 문자열→`ThinkBalloonEnum` 인덱스)로 `LogController.EmotionSprite[index]`를 골라 `thinkBalloonImage`(씬 `ThinkPanel/.../ThinkCharacterImage`, 256×256, `preserveAspect=false`)에 넣는다.
- 채팅 프로필: `LogController.CreateSingleLogItem`이 `EmotionProfile(log.emotion)`(감정→`SpriteEnum` 0~3)로 같은 리스트에서 골라 `ChatRowBuilder.Build(..., profileSprite, ...)`에 넘긴다. 행 안 `Profile/Picture` Image(32px 원형 마스크, `preserveAspect=true`).
- `LogController.emotionSprite`(씬 직렬화 5장) = `Assets/Icons/Images/Characters/lucia_intro_{idle,happy,sad,angry,think}.png`(614×543 / think 954×843, 투명 PNG). 인덱스 순서 `idle,happy,sad,angry,loading`.
- 두 대응표는 따로 구현돼 있으나 내용은 동일: `Fear→Sad`, `Tender→Happy`, `Idle/Neutral/Surprise/미지정→Idle`, `Loading→Loading`(말풍선만). 대소문자 무시.
- 로그 창은 열 때마다 서버에서 목록을 다시 받아 행을 새로 만든다(`OnLogs` → `DeleteAllprefabs` → `CreatePrefabsRoutine`). 설정창과 로그 창은 동시에 열릴 수 있다.
- 캐릭터 폴더 규칙·매니페스트 저장(원자적)·`Validate`(참조 파일 부재 → 항목 비움+경고)·`IsInside` 탈출 검사는 선행 스펙 §3 그대로.

## 2. 아키텍처

```
Characters asmdef
  EmotionImageSlots           슬롯 상수·라벨·감정 문자열→슬롯 대응(단일 출처)
  CharacterManifest           + emotionImages[] {slot,file}  (+ EmotionImageFor/SetEmotionImage/Validate)
  CharacterEmotionImageStore  파일 복사/정리/삭제(순수 IO, 테스트 가능)
  CharacterEmotionImageLoader 파일 → Texture2D → Sprite (+ 진단)
  LoadedCharacter             + EmotionImages: Dictionary<slot, Sprite>
  CharacterLoader             로드 단계에서 5슬롯 로드; ReloadEmotionImage(c, slot) 단일 슬롯 교체
  CharacterHost               + event EmotionImageChanged(string slot)

GUI
  EmotionImageResolver        (character, slot) → Sprite  : 캐릭터 이미지 ?? 내장 폴백
  EmotialController           말풍선: 리졸버 사용, 마지막 표시 슬롯 기억, 이벤트로 즉시 갱신
  LogController               채팅 행: 리졸버 사용, RefreshProfiles()로 떠 있는 행 갱신
  ChatRow                     + EmotionSlot(string) 기억
  CharacterUi/EmotionImageCardController   설정 카드 배선

Editor
  CharacterUiBaker            + EmotionImageCard 베이크(멱등)
```

데이터 흐름:
1. 캐릭터 로드(`CharacterLoader.LoadSteps`) 말미에 매니페스트 `emotionImages` 5슬롯을 읽어 `LoadedCharacter.EmotionImages`에 Sprite로 채운다(빈 슬롯/실패는 항목 없음 + 진단). 텍스처·스프라이트는 `Owned`에 등록해 교체 시 `Dispose`가 해제.
2. 말풍선/채팅 프로필은 `EmotionImageResolver.Resolve(host.Current, slot)` → 캐릭터 이미지가 있으면 그것, 없으면 `LogController.EmotionSprite[EmotionImageSlots.BuiltInIndex(slot)]`.
3. 설정 카드 [변경] → 파일 대화상자 → 디코드 프로브(`CharacterEmotionImageLoader.TryLoad`, 실패면 알림·무변경) → `CharacterEmotionImageStore.Assign(dir, slot, srcPath)`(복사) → `manifest.SetEmotionImage(slot, rel)` → `manifest.Save` → `CharacterLoader.ReloadEmotionImage(c, slot, out diag)`(해당 슬롯만 다시 로드, 옛 텍스처 해제) → `host.NotifyEmotionImageChanged(slot)` → 카드 썸네일·말풍선·채팅 행 갱신.
4. [기본으로] → 매니페스트 슬롯 비움 → Save → `Store.Reset(dir, slot, rel)`(emotion/ 안의 관리 파일만 삭제) → `ReloadEmotionImage`(항목 제거) → 이벤트.

## 3. 데이터

### 3.1 `EmotionImageSlots` (Characters)
```csharp
public static class EmotionImageSlots
{
    public const string Idle = "Idle", Happy = "Happy", Sad = "Sad", Angry = "Angry", Loading = "Loading";
    public static readonly string[] All = { Idle, Happy, Sad, Angry, Loading };   // 순서 = 내장 리스트 인덱스
    public static string Label(string slot);          // 평상/기쁨/슬픔/화남/생각중
    public static int BuiltInIndex(string slot);      // All에서의 위치(내장 emotionSprite 인덱스), 미지정 -1
    public static string SlotFor(string emotion);     // 감정 문자열 → 슬롯(대소문자 무시). Angry→Angry, Fear/Sad→Sad,
                                                      // Happy/Tender→Happy, Loading→Loading, 그 외(Idle/Neutral/Surprise/빈값/미지정)→Idle
    public static string ChatSlotFor(string emotion); // SlotFor 후 Loading→Idle 접힘(채팅 프로필용)
}
```
`EmotialController.EmotionMapBalloon`·`LogController.EmotionProfile`은 이것으로 대체·삭제한다. `Live2DEnums.SpriteEnum`/`ThinkBalloonEnum`은 다른 소비자가 없으면 함께 삭제(계획 단계에서 사용처 재확인; 11건 모두 위 두 곳으로 확인됨).

`EmotionSlots`(표정 슬롯 4개)와는 별개 타입으로 둔다 — 표정에는 Idle이 없고(표정 없음=-1) 감정 이미지에는 Idle이 있다.

### 3.2 매니페스트 필드
```json
"emotionImages": [
  { "slot": "Idle",    "file": "emotion/Idle.png" },
  { "slot": "Happy",   "file": "" },
  { "slot": "Sad",     "file": "" },
  { "slot": "Angry",   "file": "" },
  { "slot": "Loading", "file": "" }
]
```
- `[Serializable] class EmotionImageSlot { string slot; string file; }` — `ExpressionSlot`과 같은 꼴(별도 타입, 혼용 방지).
- `Normalize`: null/빈 배열이면 5슬롯 기본(`file=""`) 생성, 누락 슬롯 보충. 구 매니페스트(필드 없음)는 그대로 빈 슬롯으로 읽힌다 — `schemaVersion` 유지(1). 자동 매핑(`CharacterAutoMapper`)은 빈 5슬롯을 기록.
- `Validate(fileExists)`: 참조 파일 부재 → 경고 `"감정 이미지 파일 없음(<slot>): <file>"` + `file=""`.
- 경로 규칙: 캐릭터 폴더 기준 상대·`/` 구분자, 결합 후 `CharacterPaths.IsInside(dir, full)` 실패 시 로드 거부(진단).
- `EmotionImageFor(slot)` / `SetEmotionImage(slot, file)`.

### 3.3 `CharacterEmotionImageStore` (순수 파일 유틸, static)
- `const string DirName = "emotion"`, 허용 확장자 `.png .jpg .jpeg`.
- `bool Assign(string characterDir, string slot, string srcPath, out string relPath, out string error)`
  - 확장자 불허 → 실패. `srcPath` 부재 → 실패.
  - 대상 `characterDir/emotion/<slot><ext>`(확장자는 원본 소문자). 같은 슬롯의 다른 확장자 파일(`<slot>.png/.jpg/.jpeg`)은 삭제.
  - 원본이 이미 대상 경로 자체면 복사 생략·성공.
  - `File.Copy(overwrite:true)`; 예외 → 실패(부분 산출물은 삭제 시도).
  - 반환 `relPath = "emotion/<slot><ext>"`.
- `void Reset(string characterDir, string slot, string relPath)`
  - `relPath`가 `emotion/` 안(`IsInside`)이고 파일명이 `<slot>.<허용확장자>`일 때만 삭제. 사용자가 손으로 매니페스트에 적은 다른 경로 파일은 지우지 않는다(매핑만 비움).
- 실패는 `bool + error` — 예외를 UI로 흘리지 않는다.

### 3.4 `CharacterEmotionImageLoader`
- `bool TryLoad(string fullPath, string slot, out Texture2D tex, out Sprite sprite, out string diag)`
  - `File.ReadAllBytes` → `new Texture2D(2,2, RGBA32, mipChain:false)` → `LoadImage(bytes, markNonReadable:true)`; 실패/0바이트 → false + 진단.
  - `Sprite.Create(tex, full rect, pivot 0.5, pixelsPerUnit 100)`. 텍스처·스프라이트 이름에 슬롯 표기(디버깅용).
  - 변 4096 초과 → 진단 경고(로드는 계속).
  - `wrapMode Clamp`, `filterMode Bilinear`. 알파 팽창은 하지 않는다(UI Image는 Cubism 셰이더가 아니라 프리멀티 문제 없음 — 선행 스펙의 흰 테두리 함정과 무관).
- `CharacterLoader`:
  - `LoadSteps` 말미(표정/모션 빌드 뒤) `LoadEmotionImages(c)`: 5슬롯 순회, `file` 비면 건너뜀, `IsInside` 실패·로드 실패는 `Diagnostics`에 1줄. 성공 시 `c.EmotionImages[slot] = sprite`, `Owned`에 tex·sprite 추가.
  - `public static bool ReloadEmotionImage(LoadedCharacter c, string slot, out string diag)`: 매니페스트 현재 값으로 새 파일을 먼저 로드해 성공하면 기존 슬롯 sprite·tex를 `Owned`에서 빼서 파괴하고 교체; 실패하면 기존 이미지 유지 + false; 빈 값이면 항목 제거만(true). 진단은 `RebuildDiagnostics`가 아니라 `Diagnostics`에 붙이지 않고 반환값(bool + diag)으로만 알린다(카드가 상태줄에 표시).
- 텍스처 품질(`TextureQuality`) 옵션은 감정 이미지에 적용하지 않는다(소형·UI 전용).

### 3.5 `LoadedCharacter`
- `public readonly Dictionary<string, Sprite> EmotionImages = new(StringComparer.Ordinal);` — 슬롯 이름 키. `Dispose`는 기존 `Owned` 경로로 해제(추가 코드 없음), `EmotionImages.Clear()` 추가.

### 3.6 `CharacterHost`
- `public event Action<string> EmotionImageChanged;` + `public void NotifyEmotionImageChanged(string slot)` — 카드 컨트롤러가 호출. 발행은 `CharacterChanged`와 같은 핸들러별 try/catch 격리.

## 4. 소비처

### 4.1 `EmotionImageResolver` (GUI, static)
```csharp
public static Sprite Resolve(LoadedCharacter c, IReadOnlyList<Sprite> builtIn, string slot)
```
- `c?.EmotionImages.TryGetValue(slot)` 성공 → 그 스프라이트(파괴된 유니티 가짜 null은 `== null`로 걸러 폴백).
- 아니면 `builtIn[BuiltInIndex(slot)]`(범위 밖·null이면 null).
- 순수 함수(MonoBehaviour 의존 없음) — 테스트 대상.

### 4.2 `EmotialController` (말풍선)
- `EmotionMapBalloon` 삭제 → `var slot = EmotionImageSlots.SlotFor(emotion)`; 스프라이트는 `EmotionImageResolver.Resolve(_character, _logController.EmotionSprite, slot)`.
- `_lastBalloonSlot` 기억. `Start`에서 `_host.EmotionImageChanged += OnEmotionImageChanged` — ThinkPanel이 활성이고 `slot == _lastBalloonSlot`이면 스프라이트만 다시 대입. `Bind`(캐릭터 교체) 시에도 ThinkPanel 활성이면 `_lastBalloonSlot`으로 재대입(새 캐릭터 얼굴로 즉시 전환). `OnDestroy`에서 구독 해제.
- **`thinkBalloonImage.preserveAspect = true`를 런타임 1회 설정한다** — 씬 값은 false라 256×256 정사각형에 임의 비율 이미지가 늘어난다. 내장 루시아 이미지(614×543)도 지금까지 약 13% 가로로 늘어져 있었으므로 이 변경으로 폭이 살짝 줄어 보인다(정비율). 사용자 확인 항목(§8).

### 4.3 `LogController` (채팅 프로필)
- `EmotionProfile` 삭제 → `CreateSingleLogItem`에서 `slot = EmotionImageSlots.ChatSlotFor(log.emotion)`; `profile = EmotionImageResolver.Resolve(host?.Current, emotionSprite, slot)`; `ChatRowBuilder.Build(...)` 반환 행에 `row.EmotionSlot = slot`.
- `public void RefreshProfiles()`: `chatContainer` 하위 `ChatRow`(IsUser=false) 순회 → `Profile/Picture` Image의 sprite를 리졸버로 재대입. Picture가 없으면(폴백도 null이던 경우) 생성하지 않는다(현재 폴백은 항상 있으므로 실질적으로 항상 존재).
- 구독: `CharacterHost.CharacterChanged`·`EmotionImageChanged` → `RefreshProfiles()`(로그 창이 닫혀 있으면 행이 없어 no-op). 구독은 `Awake`가 아니라 호스트가 준비된 뒤(`UiRuntimeBootstrap`에서 `logController.AttachCharacterHost(host)`)에 붙이고 `OnDestroy`에서 푼다.
- `emotionSprite` 리스트는 **내장 폴백으로 존치**(이름·씬 참조 불변).

### 4.4 `ChatRow`
- `public string EmotionSlot;` 추가(런타임 전용, 직렬화 무관).

## 5. 설정 UI

### 5.1 베이크(`CharacterUiBaker`, 멱등)
- `DestroyIfExists(live2dContent, "EmotionImageCard")` 후 `CloneCard(sizeCard, live2dContent, "EmotionImageCard", "감정 이미지")`, `CharacterCard` 바로 다음 형제로 배치(`SetSiblingIndex(CharacterCard+1)`).
- 안내 행 `EmotionImageHint`(작은 회색 TMP, 13px, 2줄 허용): "말풍선과 채팅 로그 프로필에 함께 쓰입니다. PNG/JPG, 투명 배경 권장. 비어 있으면 기본 이미지."
- 슬롯 행 5개 `Slot_<slot>` (Idle/Happy/Sad/Angry/Loading), 높이 56:
  - `Thumb`(RectTransform 48×48, Image `preserveAspect=true`, 배경으로 `RoundedControl` 스프라이트 + Surface 색의 부모 프레임)
  - `Label`(TMP, 카드 라벨 폰트, 텍스트 = `EmotionImageSlots.Label(slot)`), 신축
  - `ChangeButton`("변경")·`ResetButton`("기본으로") — 기존 `AddButtonRow`와 같은 버튼 스타일(폰트 13, fill 아님, 고정 폭 84)
  - 행 구현은 `HorizontalLayoutGroup` 1개(기존 행 프리팹은 라벨+위젯 2열 구조라 재사용하지 않고 새로 만든다; 색·스프라이트는 카드 안 기존 버튼/라벨에서 가져온다).
- 상태 행 `EmotionImageStatus`(`AddStatusRow`).
- SelfCheck: 카드·5행·각 행의 4위젯 존재 확인.
- 씬 GO 수 변화는 계획의 검증 기록에 적는다.

### 5.2 `EmotionImageCardController` (GUI/CharacterUi)
- `Bind(CharacterHost host, LogController log, Transform card)` — 위젯 이름 탐색, 결손 시 로그·비활성(캐릭터 카드와 동일 관례).
- `Refresh()`: 5행 썸네일 = `EmotionImageResolver.Resolve(host.Current, log.EmotionSprite, slot)`; `ResetButton.interactable = 슬롯 file 비어있지 않음`; `host.IsLoading`이면 전 버튼 잠금; 상태줄에 마지막 오류/진단.
- 구독: `host.CharacterChanged` → Refresh.
- [변경]: `TransparentApp.EnableInteractionForDialog` + `WindowsFileBrowser.ShowDialog("감정 이미지 선택 — <라벨>", "이미지 (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg", "png", null, owner)` + `finally SetWindows()`(캐릭터 가져오기와 동일). 다중 선택은 첫 파일만. → 디코드 프로브(`CharacterEmotionImageLoader.TryLoad`, 실패면 `CharacterAlert("이미지 열기 실패")`·무변경) → `Store.Assign` → 매니페스트 `SetEmotionImage`+`Save`(저장 실패해도 이미지는 적용, `CharacterAlert("저장 실패")` 알림만 — 메모리 매핑은 새 값 유지, 다음 성공 저장 때 반영) → `CharacterLoader.ReloadEmotionImage` (로드 실패 시 매니페스트 되돌리고 복사본 삭제 + `CharacterAlert("이미지 적용 실패", diag)`, 기존 이미지 유지) → `host.NotifyEmotionImageChanged(slot)` → Refresh.
- [기본으로]: 매니페스트 슬롯 비움 → Save(실패 시 메모리 되돌리고 알림, 파일은 아직 무변경) → `Store.Reset`(emotion/ 안 관리 파일만 삭제) → `ReloadEmotionImage`(항목 제거) → 이벤트 → Refresh. 확인 팝업 없음(원본은 사용자 PC에 남아 있고 재지정 1클릭).
- 즉시 반영·즉시 저장. Draft/Apply/Cancel 무관 — `SettingController.OnSettingsApply` 이월 목록과도 무관(설정 파일이 아니라 매니페스트).
- 카드가 상태를 갖지 않는다: 매 Refresh마다 매니페스트·로드 결과로 전체 정렬(씬 초기 상태 불신 원칙).

### 5.3 `UiRuntimeBootstrap`
- 캐릭터 카드 배선(16번) 직후: `EmotionImageCard` 탐색 → `host.AddComponent<EmotionImageCardController>().Bind(charHost, logController, cardTr)`; 미발견 시 경고. `logController.AttachCharacterHost(charHost)` 호출.

## 6. 오류 처리

| 상황 | 동작 |
|---|---|
| 확장자 불허·파일 부재 | `CharacterAlert("이미지 선택", 사유)`, 아무것도 안 바뀜 |
| 복사 실패(IO) | 알림, 매니페스트 미변경 |
| 매니페스트 저장 실패 | 알림; 이미지는 적용된 채 유지(복사본·메모리 매핑 모두 새 값), 매니페스트는 다음 성공 저장 때 반영 |
| 이미지 디코드 실패 | 복사 전에 디코드 검사 → 알림, 아무것도 안 바뀜 |
| 매니페스트 경로 탈출(`../`) | 로드 거부 + 진단, 폴백 이미지 사용 |
| 캐릭터 로드 중(IsLoading) | 카드 잠금 |
| 로그 창 열린 채 변경 | `RefreshProfiles`로 즉시 갱신 |
| 캐릭터 삭제/가져오기 | 삭제는 폴더 단위라 자동 동반. 가져오기는 항상 자동 매핑으로 매니페스트를 새로 쓰므로 빈 5슬롯으로 시작(동봉 `emotionImages`는 무시 — 선행 시스템의 기존 동작). 매핑 창 [자동 매핑]은 감정 이미지 매핑을 새 매니페스트로 옮겨 담아 보존 |

## 7. 테스트 (EditMode)

Characters 스위트:
- `EmotionImageSlotsTests`: `All` 순서·`BuiltInIndex`, `SlotFor` 8종+대소문자+공백/빈/미지정→Idle, `ChatSlotFor` Loading→Idle.
- `CharacterManifestTests` 추가(7건): 기본 5슬롯 순서, `emotionImages` 왕복, `SetEmotionImage` 미지 슬롯 무시, 구 JSON(필드 없음) → 5슬롯 빈 값, 누락/미지 슬롯 정규화, `Validate` 부재 파일 → 비움+경고, 자동 매핑 시 새 매니페스트로 옮겨 담아 보존.
- `CharacterEmotionImageStoreTests`(임시 폴더): Assign 복사·상대경로·다른 확장자 정리·불허 확장자 거부·원본 부재 거부·대상과 동일 경로 무해; Reset은 `emotion/<slot>.*`만 삭제, 임의 경로는 보존.
- `CharacterEmotionImageLoaderTests`: 1×1 PNG(코드 생성 `Texture2D.EncodeToPNG`) 로드 성공·크기, 손상 바이트 실패+진단, 빈 파일 실패.
- `CharacterLoaderTests`(기존 픽스처): 매니페스트에 이미지 지정 → `EmotionImages` 채움·`Owned` 등록·Dispose 후 파괴; `ReloadEmotionImage` 교체/제거.
- `CharacterHostTests`: `EmotionImageChanged` 발행·핸들러 예외 격리.

Layout/GUI 순수 부분:
- `EmotionImageResolverTests`: 캐릭터 이미지 우선, 없으면 내장, 내장 범위 밖 null.

기준선: Characters 103 + Settings 70 = 173 통과 유지 + 신규. 실행 명령·주의(`-runTests`에 `-quit` 금지, Unity 프로세스 폴링, 에디터 열려 있으면 BLOCKED)는 `plans/2026-08-16-live2d-character-swap-finish.md` 상단과 동일.

## 8. 사람 확인 항목(스모크)

1. 설정 > Live2D에 "감정 이미지" 카드가 캐릭터 카드 바로 아래 5행으로 보이고 썸네일이 루시아 얼굴(폴백)로 채워짐.
2. Hiyori 등 가져온 캐릭터에서 [변경] → PNG 선택 → 썸네일 즉시 교체, `Characters/<id>/emotion/<slot>.png` 생성, `lucia.character.json`에 기록.
3. 대화 후 말풍선이 새 이미지로 뜸(정비율, 늘어남 없음). 루시아 말풍선의 정비율 변화가 어색하지 않은지 확인.
4. 로그 창 열어 둔 채 [변경]/[기본으로] → 떠 있는 어시스턴트 행 프로필 즉시 갱신. 로그 창을 다시 열어도 유지.
5. 캐릭터 교체 → 말풍선(표시 중이면 즉시)·로그 프로필·카드 썸네일이 그 캐릭터 것으로.
6. [기본으로] → 파일 삭제·슬롯 비움·썸네일 폴백. 손상 이미지 선택 → 알림, 아무것도 안 바뀜.
7. 파일 대화상자가 설정창 위에 뜸(z-order).

## 9. 범위 밖

- 인트로 씬 이미지, `Lucia_SD.png`, 죽은 에셋 `emotion_*.png` 5종 정리(참조 0건 — 별도 정리 후보).
- 캐릭터별 대화 이력 분리(과거 로그가 어느 캐릭터였는지 기록) — 모든 행은 현재 캐릭터 이미지.
- 매핑 창에 감정 이미지 섹션 추가, 전역 기본 세트 교체, 이미지 크기 자동 축소, 말풍선 배경 프레임(`think_balloon_reverse.png`) 교체.
