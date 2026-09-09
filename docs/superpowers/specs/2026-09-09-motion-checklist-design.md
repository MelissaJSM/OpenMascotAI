# 모션 체크리스트 통일 — "체크된 모션만 재생" (2026-09-09)

> **구현 완료 2026-09-09** (브랜치 `feature/motion-checklist`, 3888940..dd124d7, EditMode 1635/1636 — 실패 1건은 서드파티 `OrtUnityEnvTest` 기존, 플레이어 빌드 OK). 태스크별 리뷰·최종 통합 리뷰 반영: 3D 변환은 ScanKeys로 세트 로드 앞에서, 터치 내장 끄기는 "부위를 덮는 그룹에 원작자가 있을 때만"(touchMotions는 3D 재생 미사용), 민감 자동 보충은 빈 그룹만 개별로(변환 전 자동 세트 전제 유지), 프리셋은 비민감 그룹 불변, 3D 반응 파일은 react_<mood> 토큰, 베이커 폰트 리터럴 토큰화(재베이크 멱등). 남은 것 = §7 수동 실측 9항목.

## 1. 배경과 목표

캐릭터 매핑 창에는 "무엇이 재생되나"를 정하는 장치가 세 겹으로 겹쳐 있다.

1. **모션 출처 드롭다운**(스펙 2026-08-28 모션 출처 정책): 원작자 우선 / 프로그램 모션만 / 둘 다 섞기.
2. **대기·터치 체크리스트**: 파일 단위로 매니페스트 목록에 넣고 뺀다. 그런데 드롭다운을 바꾸면 목록 내용 자체가 바뀐다(2026-08-29 "표시=재생 통일").
3. **파츠 그룹 행**: 부위별 모션은 여기에 따로 있고, 반응(react) 목록은 UI에 없으며 민감 부위 단계 클립(스펙 2026-09-09 민감 터치)은 대기/터치 목록에 미체크 행으로 보인다.

3D는 내장 세트(CharacterPacks/DefaultVrma)가 "(내장)" 라벨의 비활성 행으로만 보이고, 상황별 경고 문구가 두 종류다.
사용자 판단(2026-09-09): "옵션이 있긴 한데 중구난방이 되어 혼란만 가중된다."

목표: **결정권을 체크리스트 하나로 통일**한다. 체크된 모션만 재생되고, 정책 드롭다운은 체크 상태를 한 번에 바꾸는 버튼으로 바뀐다. 원작자·프로그램(자동 생성)·내장(3D) 파일이 한 목록에 출처 배지와 함께 나란히 보인다.

성공 기준(수동 실측): 매핑 창에서 어떤 행을 끄면 그 모션이 다시는 나오지 않고, 켜면 나온다. 기존 캐릭터는 업데이트 후 첫 로드에서 재생되는 모션 집합이 업데이트 전과 같다. 3D 내장 클립을 하나 끄면 그 클립만 빠진다.

## 2. 확정 결정 사항 (사용자 결정 2026-09-09)

| 결정 | 선택 | 근거 |
|---|---|---|
| 모델 | **체크리스트 하나로 통일**, 드롭다운 삭제, 정책은 일괄 선택 버튼으로 | 결정권이 하나면 헷갈릴 게 없다 |
| 기본 체크 상태 | **전부 켜짐**(원작자+프로그램+내장) | 원작자 우선 기본에서는 Lucia처럼 원작자 모션이 있는 캐릭터에서 자동 생성물이 영영 안 나왔다 |
| 기존 캐릭터 | 첫 로드에서 **옛 정책을 체크 상태로 한 번 변환**(행동 불변) | 업데이트로 재생 집합이 바뀌면 안 된다 |
| 3D 내장 세트 표현 | 매니페스트에 **끈 것만** 기록(`builtinDisabled`) | 새 내장 클립은 자동으로 켜져야 한다 |
| 반응(react) 목록 | 카드로 노출 | 지금은 보이지 않아 제어할 수 없다 |
| 전부 꺼진 목록 | 아무것도 재생하지 않고 UI에 경고 | 사용자가 끈 것을 존중한다 |
| 어휘 | 버튼 **캐릭터 모션 우선 / 기본 모션만 / 모두 켜기**, 배지 **[캐릭터] / [자동 생성] / [내장]** | "프로그램"은 개발자 말 — 출처가 캐릭터 폴더·만들기·앱 내장 셋임을 그대로 드러낸다(사용자 결정 2026-09-09) |

## 3. 데이터 모델 (`CharacterManifest`)

- `schemaVersion` 2 → **3**. 3 미만이면 로더가 §3-2 변환을 하고 3으로 올려 저장한다 — 2D는 `CharacterLoader`(모션 빌드 전), 3D는 `VrmCharacterLoader`에서 모델 조립 뒤·내장 세트 로드 앞(내장 키는 `DefaultVrmaScan.ScanKeys` 폴더 스캔만으로 얻는다 — 클립 로드 불필요). `FromJson`은 버전을 올리지 않는다(변환 없이 저장되면 안 되므로).
- `motionSource` 필드는 **읽기 전용으로 남긴다**(변환 입력). 저장 시에는 그대로 남아도 무시된다. `MotionSource` 프로퍼티와 `MotionSourcePolicy` enum은 변환 코드에서만 쓰고, 재생·UI 코드에서는 참조하지 않는다.
- 신규 `string[] builtinDisabled = new string[0]` — 3D 내장 세트 중 **끈** 클립의 키. 키 = DefaultVrma 폴더 기준 상대 경로, `/` 구분(예: `touch/chest/s1_shrink_back.vrma`). `CharacterPaths.NormalizeRelative`로 정규화해 저장·비교(Ordinal). 2D 매니페스트에서는 항상 빈 배열.
- 목록(`idleMotions`·`touchMotions`·`reactMotions`·`partGroups[].motions`)의 의미는 그대로 "체크된 파일". 폴더에 있지만 목록에 없는 파일 = 꺼짐.

### 3-1. 내장 클립 키 (`VrmMotionSet`)

- 내장 세트 로드 시 각 `IVrmMotionClip`에 키를 붙인다: `DefaultKeys: Dictionary<IVrmMotionClip, string>`(키 = `DefaultVrmaScan.Found.Path`를 packRoot 기준 상대 경로로 정규화). 역방향 `DefaultByKey`도 둔다(UI 미리보기·프리셋용).
- `IsBuiltinEnabled(clip, manifest)` = `!manifest.builtinDisabled.Contains(DefaultKeys[clip])`.

### 3-2. 변환 규칙 (schemaVersion < 3, 제자리 변환·멱등 `MotionChecklistMigration.Apply(manifest, builtinKeys)`(반환값은 진단 요약))

`builtinKeys`는 3D일 때 내장 세트 키 전체(로더가 준다), 2D면 빈 목록. 정책별로 목록마다 적용한다. 목록 = 대기, 터치, 반응, 파츠 그룹 각각.

| 옛 정책 | 2D 목록 | 3D 목록 |
|---|---|---|
| author(기본·빈 값) | 목록에 원작자 파일(oma_ 아님)이 하나라도 있으면 oma_ 항목 제거. 없으면 그대로 | 대기: `idleMotions`에 원작자가 있으면 `idle/*` 전부 끔. 터치: 아래 "3D 터치 내장 끄기 규칙" | 
| builtin | 목록에서 oma_ 아닌 항목 제거 | 목록에서 원작자 파일 전부 제거(파일은 폴더에 남아 미체크 행) |
| mixed | 그대로 | 그대로 |

- **3D 터치 내장 끄기 규칙**(옛 Author 체인 "매니페스트 목록 → 버킷"을 그대로 보존): `touch/chest/*`·`touch/lower/*`는 각각 Chest·LowerBody 그룹에 원작자 파일이 있을 때만 끈다(옛 코드는 민감 부위에서 그룹이 비면 내장 단계 픽을 먼저 했다). 그 밖의 `touch/<부위>/*`는 그 부위를 덮는 그룹(`VrmBoneGroups.TouchFolderOf(group.name)`)에 원작자 파일이 있을 때만 끈다. `touchMotions`는 3D 재생에서 그룹이 항상 존재해 쓰이지 않았으므로, 그 부위를 덮는 그룹이 아예 없는(손으로 쓴) 매니페스트에서만 근거가 되며 이때도 `touch/general/*`(폴백)은 끄지 않는다. 3D 히트 부위는 코드의 콜라이더(VrmBoneGroups)에서 오므로 요청 버킷이 general이 되는 일은 없고, general은 폴백으로만 쓰인다 — 그래서 끄지 않는다.
- 3D 반응 목록은 지금까지 매니페스트가 쓰이지 않았으므로(내장만 재생) 변환 시 반응 목록은 건드리지 않고 `react/*` 내장도 끄지 않는다.
- 변환 후 `schemaVersion = 3`, 진단에 `모션 출처(<정책>) → 체크리스트로 변환(대기 N·터치 N·반응 N·그룹 N·내장 끔 N)`. 저장 실패는 진단에만 남기고 다음 로드에 다시 변환한다(멱등).
- 옛 매니페스트에 `type`이 비어 있는 schema 1 파일도 같은 경로로 3까지 올라간다(기존 1→2 로직 유지).
- 민감 부위 자동 보충(`Live2DAutoSet.NeedsAutoGroupTopUp`, 2026-09-09 민감 터치 스펙 §5-1)과의 관계: 변환이 author 정책 그룹에서 oma_ 단계 클립을 빼면 원작자 클립만 남는데, 옛 게이트('그룹에 oma_가 없음')는 같은 로드에서 그 6클립을 다시 넣어 재생 결과를 바꿔 버린다(`PickStagedFile`이 단계 클립을 먼저 고른다). 그래서 게이트를 **'그룹에 항목이 하나도 없음'**으로 좁힌다 — 체크리스트가 유일한 결정권자이고, 자동 보충은 빈 그룹만 채운다. 판정은 **그룹별로 따로**(`Live2DAutoSet.AutoGroupTopUpTargets`) 하고 로더는 대상이 아닌 그룹의 생성 결과를 지운 뒤 기록·연결한다 — 한쪽만 비었을 때 `Apply`가 양쪽을 다 연결하면 찬 쪽 목록이 되살아난다. 또한 **변환 전에 자동 세트가 있었다면(oma_가 목록에 있었다면) 변환으로 사라져도 보충 전제는 유지한다(로더가 변환 전 상태를 기억)** — 안 그러면 대기/터치/반응이 전부 원작자로 좁혀진 캐릭터에서 단계 클립이 영영 생기지 않는다. 생성물을 다시 원하면 매핑 창 프리셋 [모두 켜기]로 추가한다.

## 4. 재생 규칙

### 4-1. 2D (`EmotialController`, `Live2DAutoSet`)

- 각 목록의 파일이 곧 후보. `Live2DAutoSet.FilterBySource`와 `MotionSourcePolicy` 인자를 쓰는 오버로드는 **삭제**.
- 감정별 대기 필터(`FilterIdleByMood`)·반응 픽(`PickReactFile`)·민감 단계 픽(`PickStagedFile`)은 그대로.
- 목록이 비면 대기·반응은 재생 없음, 터치는 기존 전신 폴백 규칙(미매핑 파츠 → 터치 목록, 그것도 비면 없음), 민감은 절차 폴백.

### 4-2. 3D (`VrmMotionSet`, `EmotialController`)

정책 오버로드 `PickBucket(..., MotionSourcePolicy, out source)`를 삭제하고 **합집합 픽**으로 대체한다.

```
PickUnion(files, byBucket, bucket, fallbackBucket, flat, enabled, rand, exclude, out source)
  pool = 목록의 로드된 클립(files) ∪ enabled(byBucket[bucket])
  pool 비면 → enabled(byBucket[fallbackBucket]) → enabled(flat) 순으로 첫 비지 않은 것
  전부 비면 null
  source = 매니페스트 클립이면 SourceManifest, 아니면 고른 버킷 이름(미러링 판정 유지)
```
`enabled(list)` = `builtinDisabled`에 없는 클립만. 

- 대기: `PickUnion(idleMotions, DefaultIdleByMood, mood, "neutral", DefaultIdle, …)`.
- 반응: `PickUnion(reactMotions, DefaultReactByMood, mood, null, null, …)` — 매니페스트 반응 목록이 처음으로 3D에 참여한다. 로딩 루프는 기존 규칙(mood == loading이면 루프). 매니페스트 반응 파일은 파일명의 `react_<mood>` 토큰으로 감정을 고른다(2D와 같은 규약, `FilterReactByMood`); 토큰 없는 파일은 loading을 뺀 모든 감정 후보.
- 터치(일반 부위): `PickUnion(group.motions 또는 touchMotions, DefaultTouchByPart, folder, TouchGeneral, DefaultTouch, …)`.
- 터치(민감 부위): 후보 = `enabled(DefaultTouchByPart[folder])` 중 **해당 단계**(`StageOfName == stage`) ∪ 그룹 목록의 체크 클립을 한 풀로 섞어 랜덤(원작자 클립이 단계별 내장에 묻히지 않게). 그 풀이 비면 단계 없는 켜진 내장(common) → 그것도 비면 끄덕 폴백. 표정 오버라이드(shy/angry)는 기존대로.
- 전부 꺼지면: 대기·반응 재생 없음, 터치는 `PlayTouchReaction()` 끄덕 폴백(기존).

## 5. 매핑 창

### 5-1. 카드 구성 (`CharacterUiBaker`)

캐릭터 → 감정 이미지 → 표정 → **모션 일괄 선택**(신규, 옛 MotionSourceCard 자리) → 대기 모션 → 터치 모션 → **반응 모션**(신규) → 파츠 그룹 → 진단 → 확인 → 하단 액션(만들기/삭제·자동 배정).

**모션 일괄 선택 카드**: 설명 1줄 "체크된 모션만 재생됩니다. [캐릭터]는 캐릭터 폴더에 있던 모션, [자동 생성]은 만들기로 만든 모션, [내장]은 앱에 들어 있는 3D 기본 세트입니다. 아래 버튼은 대기·터치·반응·파츠 그룹의 체크 상태를 한 번에 바꿉니다." + 버튼 3개 `[캐릭터 모션 우선] [기본 모션만] [모두 켜기]`. 버튼 행은 기존 `AddButtonRow` 템플릿. 폰트는 `UiTheme` 토큰(SceneFontScaleTests 게이트).

### 5-2. 행 (`FillMotionList`)

- 행 = 체크박스 · 출처 배지 · 파일명 · ▶. 배지는 라벨 접두사로 `[캐릭터]` `[자동 생성]` `[내장]`(별도 컴포넌트 없이 텍스트 — 행 프리팹 변경 없음).
- 출처 판정(`CharacterUiModel.SourceOf(file, isBuiltin)`): 내장 행 → 내장, `Live2DAutoSet.IsOwnFile` → 프로그램, 그 외 → 원작자. 3D 원작자 .vrma는 항상 원작자.
- 후보 = 폴더 파일 전체(2D `.motion3.json`, 3D `.vrma`) + 3D면 그 목록 계열의 내장 클립 전부(대기 `idle/*`, 터치 `touch/*` 중 일반 부위, 반응 `react/*`). 2D 반응 목록은 이름에 `react`가 든 파일만(`PickReactFile`이 `react_<mood>`로 고르므로). 파츠 그룹 행은 폴더 파일 전체 + (3D 민감 그룹이면) `touch/chest/*`·`touch/lower/*` 내장. 일반 3D 그룹은 폴더 파일만(부위 버킷은 그룹 이름으로 자동 매칭되므로 터치 목록에서 제어). 후보에 없는데 목록에 체크된 파일(폴더에서 사라짐 등)은 `[연결됨]` 행으로 보여 끌 수 있게 한다(구현 추가).
- 내장 행 체크 = `builtinDisabled`에 키가 없음. 토글하면 키를 넣고 빼고 저장한다(`interactable` 항상 true, 리스너 있음). 라벨 `[내장] touch/chest/s1_shrink_back`.
- 정렬: 원작자 → 프로그램 → 내장, 각 그룹 안은 파일명 Ordinal. 내장은 버킷 경로 순.
- ▶ 미리보기: 내장 행도 재생 가능(기존 3D 내장 미리보기 유지).
- 2D 단계 토큰 파일(`oma_touch_chest_*`)은 대기·터치 목록 후보에서 **제외**하고 파츠 그룹 행에만 보인다(스펙 민감 터치 §8 12항 정정 — 미체크 행으로 보이던 것을 없앤다).
- 2D 자동 그룹은 머리·몸·가슴·아래 4개(`Live2DAutoSet.AutoGroupTokens`, 스펙 2026-09-09-live2d-auto-part-groups-design.md) — 로드 시 빈 그룹만 보충되고, 머리 전용 클립 `oma_touch_head_*`는 전신 터치 목록 후보에서 제외되어 머리 그룹 행에만 보인다.

### 5-3. 일괄 선택 버튼 (`CharacterUiModel.ApplyPreset(manifest, folderFiles, builtinKeys, preset)`, 순수)

| 버튼 | 대기/터치/반응/그룹 각 목록 | 3D `builtinDisabled` |
|---|---|---|
| 캐릭터 모션 우선 | 목록에 원작자 파일이 있으면 원작자만 남김(oma_ 제거). 원작자가 0개면 목록 그대로 | §3-2의 3D author 규칙과 동일(대기 `idle/*`·3D 터치 내장 끄기 규칙)을 **처음부터 다시 계산**해 `builtinDisabled`를 통째로 교체(반응 `react/*`는 켬) |
| 기본 모션만 | 원작자 제거, 폴더의 oma_ 파일을 목록 종류별로 전부 추가(2D). 3D는 목록 비움 | 전부 켬 |
| 모두 켜기 | 2D: 원작자 연결 유지 + 폴더의 oma_ 파일을 목록 종류별(`OwnFileList`)로 전부 추가. 3D: 목록 그대로(원작자 연결은 자동 배정의 영역) | 비움(전부 켬) |

- **프로그램 대안이 없는 파츠 그룹은 프리셋이 건드리지 않는다** — 세 버튼 모두 목록을 그대로 둔다. [기본 모션만]이 비우면 그 그룹은 아무것도 재생하지 못하고, 원작자 클립이 그 그룹의 존재 이유다. 프리셋 대상은 종류마다 다르다(2026-09-09 자동 파츠 그룹 스펙 §5-5): **2D는 자동 파츠 그룹 4개**(머리·몸·가슴·아래, `Live2DAutoSet.AutoGroupTokens`)만 대상이고 그 밖의 그룹(예: 사용자가 만든 "치마")은 불변, **3D는 민감 2그룹**(가슴·아래)만 대상이고 그 밖의 그룹(머리·몸·팔·다리)은 불변이다 — 자동 생성물은 2D 전용이라 3D 머리·몸에는 프로그램 대안이 없다.
- 2D에서 "기본 모션만"인데 oma_ 파일이 없으면 결과가 빈 목록 — 경고(§5-4)가 뜬다. 옛 `BuiltinMotionSetupHint`는 이 경고로 대체.
- 버튼은 저장 + `RebuildMotions` + `Populate`.

### 5-4. 안내 문구

- 기존 두 경고(`BuiltinMotionSetupHint`·`AuthorFallbackHint`)와 `_needsBuiltinMotionSetup`·`_authorFallbackActive` 상태를 삭제.
- 대기·터치·반응 카드마다(파츠 그룹 행은 제외 — 프리셋이 비우지 않으므로 경고 불필요) 체크 0개일 때 카드 안에 1줄: `⚠ 체크된 모션이 없어 이 목록은 재생하지 않습니다.` (터치·파츠 그룹의 폴백 차이는 문구로 나누지 않는다 — 단순화.)
- `VrmModeHint`는 "3D 캐릭터: 폴더의 .vrma와 내장 세트(CharacterPacks/DefaultVrma)를 함께 보여 줍니다(내장 행도 체크로 켜고 끕니다). 표정·모션 만들기는 2D 전용입니다."로 갱신.
- 자동 배정(폴더 파일로 자동 배정)은 매니페스트를 새로 만들므로 반응 목록·`builtinDisabled`(내장 토글)도 초기화된다(§5-5 "현재 연결 초기화"의 범위).

### 5-5. 2D 만들기·자동 배정·삭제

- 만들기(`Apply`)는 지금처럼 생성물을 목록에 덧붙인다 = 켜진 채 추가. 변경 없음.
- 자동 배정(`CharacterAutoMapper`)은 원작자 파일을 목록에 넣는다(켜짐). 변경 없음.
- 삭제(`Unapply`)는 oma_를 목록에서 뺀다. 변경 없음.

## 6. 변경 파일 요약

| 파일 | 변경 |
|---|---|
| `Characters/CharacterManifest.cs` | `builtinDisabled`, `CurrentSchemaVersion = 3`, 변환 호출 |
| `Characters/MotionChecklistMigration.cs` (신규) | §3-2 변환(순수) |
| `Characters/Vrm/Motion/VrmMotionSet.cs` | `DefaultKeys`/`DefaultByKey`, `PickUnion`, 민감 합집합 픽, 정책 오버로드 삭제 |
| `Characters/Vrm/Motion/DefaultVrmaScan.cs` | `Found`에 packRoot 상대 키 |
| `Characters/AutoGen/Live2DAutoSet.cs` | `FilterBySource` 삭제 |
| `Characters/Ui/CharacterUiModel.cs` | `SourceOf`, `ApplyPreset`, 목록별 내장 계열 필터, 단계 토큰 제외 |
| `Live2D/EmotialController.cs` | `MotionPolicy` 제거, 2D 필터 제거, 3D `PickUnion` 배선, 3D 반응 목록 참여 |
| `Characters/CharacterLoader.cs` (2D)·`Characters/Vrm/VrmCharacterLoader.cs`(3D) | 로드 시 변환 실행·저장·진단(3D는 `ScanKeys`로 키만 스캔, 변환 필요 시에만) |
| `Editor/CharacterUiBaker.cs` | MotionSourceCard → 일괄 선택 카드(설명+버튼 3), ReactCard 추가, SelfCheck |
| `GUI/CharacterUi/CharacterMappingController.cs` | 드롭다운·정책 상태·경고 삭제, 반응 목록, 내장 행 토글, 배지, 버튼 배선, 빈 목록 경고 |

## 7. 테스트

EditMode:
- `MotionChecklistMigration`: 2D/3D × author/builtin/mixed × (원작자 있음/없음) 표, 파츠 그룹 포함, 3D 반응 불변, 멱등(두 번 적용해도 같음), schemaVersion 3 고정. 기존 `Live2DAutoSetTests`의 `FilterBySource` 테스트는 삭제하고 "목록=후보" 동일성 테스트로 대체.
- `VrmMotionSet.PickUnion`: 합집합·제외·폴백 체인·source 판정(매니페스트/버킷), 민감 합집합 픽(단계 내장 ∪ 그룹 체크, 단계 없음 폴백). 기존 정책 오버로드 테스트 삭제.
- `CharacterUiModel.ApplyPreset` 3종 × 2D/3D, `SourceOf`, 단계 토큰 파일이 대기/터치 후보에서 빠짐, 내장 계열 필터.
- `CharacterManifest` 직렬화 라운드트립에 `builtinDisabled`·정규화.
- E2E(`Live2DAutoSetTests`): 만들기 후 목록 = 폴더 oma_ 전부 체크, 단계 토큰은 그룹에만.
- `SceneFontScaleTests`·베이커 SelfCheck(새 카드 2개).

배치 빌드 + PlayMode 수동:
1. 기존 hiyori(원작자 우선, 원작자 터치 있음): 로드 후 진단에 `모션 출처(author) → 체크리스트로 변환(대기 N·터치 N·반응 N·그룹 N·내장 끔 N)` 줄, 터치 목록에 oma_ 행이 **꺼진 채** 보이고 원작자만 켜짐. 대기(원작자 없음)는 oma_ 켜짐. 재생 집합이 업데이트 전과 같음.
2. 기존 3D(pekora 등, 원작자 .vrma 없음): 진단에 변환 줄(`…내장 끔 0`)이 한 번 뜨고, 내장 전부 켜짐, 재생 그대로. 재시작하면 변환 줄이 다시 안 뜸.
3. 프리셋(4번보다 **먼저** 실행 — 프리셋은 3D 내장 토글도 다시 계산한다): [모두 켜기] → hiyori 터치에 oma_ 행 켜짐 → 터치 시 섞여 나옴. [캐릭터 모션 우선] → 원상 복귀. [기본 모션만] → 원작자 꺼짐(비민감 파츠 그룹은 그대로).
4. 3D 내장 행 하나(예: `[내장] touch/head/…`) 끄기 → 머리 터치에서 그 클립이 안 나옴(10회). 다시 켜면 나옴. 재시작 후에도 유지.
5. 반응 카드: 2D는 이름에 `react`가 든 파일(oma_react_* 포함)만 행으로, 3D는 `react/*` 내장 행. 하나 끄면 그 감정 전환에서 안 나옴. 로딩 반응을 껐다 켜면 다음 로딩부터 반영.
6. 대기 목록 전부 끄기(3D는 폴더 행과 `idle/*` 내장 행 모두) → `⚠ 체크된 모션이 없어 이 목록은 재생하지 않습니다.` 표시, 캐릭터 대기 정지. 하나 켜면 재개.
7. 2D 파츠 그룹 Chest 행에 `oma_touch_chest_s0/s1/s2`가 켜진 채 보이고, 대기/터치 목록에는 보이지 않음. Chest 행의 oma_ 3개를 모두 끄고 재시작 → 그대로 꺼져 있고(자동 보충 안 됨) LowerBody는 영향 없음.
8. `[연결됨]` 행: 체크된 모션 파일 하나를 폴더에서 이름 변경 → 매핑 창 재오픈 → `[연결됨] <파일>` 행이 보이고 끌 수 있음. 끄면 사라짐.
9. 디버그/매핑 창 폰트·레이아웃 깨짐 없음 — 프리셋 버튼 3개 행(최소 폭 합 402 vs 행 398)이 잘리거나 겹치지 않는지, "캐릭터에서 고르기" 버튼 말줄임 해소(163px) 확인.

## 8. 범위 밖 · 후속

- 목록 안 검색/필터(내장 52행이 길면 후속).
- 전역 기본 프리셋(모든 캐릭터에 적용) — 캐릭터별로만.
- 내장 세트 자체를 사용자가 추가하는 기능.
