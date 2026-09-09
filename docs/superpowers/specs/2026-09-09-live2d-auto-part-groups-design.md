# 2D 파츠 그룹 자동 생성 — 머리·몸 영역·부위별 터치 클립 (2026-09-09)

> **구현 완료 2026-09-09** (브랜치 `feature/live2d-auto-part-groups`, 11커밋 0d40e97..45e95e6 + 문서 커밋, EditMode 1657/1658 — 실패 1건은 서드파티 `OrtUnityEnvTest.GetOrtLibPathExists` 기존, 플레이어 빌드 OK). 2D 자동 그룹 4개(머리·몸·가슴·아래)를 로드·자동 매핑에서 보장하고, 머리 전용 클립 2종(쓰다듬·털기)을 새로 만들어 배정표(`TouchPartOf`/`BelongsTo`)로 Head/Body 그룹에 연결한다. 태스크별 리뷰 반영: `MotionListKind`를 `OpenMascotAI.Characters`로 이동(AutoGen→Ui 역방향 의존 제거), `EnsureAutoGroups`가 이름만 같고 bones·접두사가 없는 그룹에 토큰을 보충, 보충 게이트를 `NeedsAutoGroupTopUp(forceOwnSet)` 하나로 단일화, **3D 프리셋 불변 규칙 회귀 수정**(자동 파츠 그룹은 2D 전용 — VRM은 예전대로 민감 2그룹만 프리셋 대상, 18daccf). 남은 것 = §7 수동 실측 8항목 → 영역 상수 보정(§3).

## 1. 배경과 목표

3D 캐릭터는 본(뼈대)이 있어 매핑 창 파츠 그룹이 머리·몸·팔·다리·가슴·아래 8개로 자동 생긴다. 2D는 모델이 부위 정보를 주지 않아
자동 배정은 model3 `HitAreas`가 있을 때만 그룹을 만들고(hiyori: Body 1개), 없으면(Lucia·LiveroiD) 민감 터치 스펙(2026-09-09)이
보장하는 Chest·LowerBody 2개뿐이다. 사용자 판단(2026-09-09): "파츠 그룹이 가슴·아래 2개뿐인 건 너무 이상하다."

민감 터치 스펙은 이미 로드 시 눈·입 드로어블로 얼굴 위치와 머리 높이를 계산한다. 같은 기하로 **머리·몸** 영역을 더 잡으면
2D도 기본 4그룹(머리·몸·가슴·아래)이 되고, 자동 생성 터치 클립을 부위별로 나눠 배정할 수 있다.

목표: (1) 2D 로드 시 머리·몸 그룹과 자동 영역을 만든다. (2) 자동 생성 터치 클립을 머리/몸에 나눠 배정하고 머리 전용 클립 2종을
새로 만든다. (3) 기존 캐릭터는 로드 시 빈 그룹만 보충받는다(민감 클립 보충과 같은 규칙).

성공 기준(수동 실측): LiveroiD·Lucia(만들기 후)에서 머리를 클릭하면 끄덕·갸웃·수줍음·쓰다듬·털기 중 하나, 몸을 클릭하면
놀람·간지럼·싫어 중 하나만 나온다. 가슴·아래는 기존 단계 반응 그대로. 매핑 창 파츠 그룹에 머리·몸·가슴·아래 4행이 보인다.

## 2. 확정 결정 사항 (사용자 결정 2026-09-09)

| 결정 | 선택 | 근거 |
|---|---|---|
| 자동 그룹 범위 | **머리 + 몸**(팔·다리 제외) | 팔·다리는 모델마다 위치가 제각각이라 기하 오판이 많다 |
| 클립 배정 | 기존 6종을 머리/몸으로 나눔 + **머리 전용 2종 신규**(쓰다듬·털기) | 부위 차이가 나면서 머리 반응이 풍부해진다 |
| 기존 캐릭터 | 로드 시 **빈 그룹만** 보충(민감 보충과 같은 게이트) | 체크리스트가 유일한 결정권(모션 체크리스트 스펙 §3-2) |
| 전신 터치 목록 | 기존 6종 유지(어느 영역에도 안 들었을 때 폴백), 머리 전용 2종은 넣지 않음 | 머리카락 끝 같은 영역 밖 클릭에 쓰다듬이 나오면 어색 |

## 3. 머리·몸 자동 영역 (`Live2DSensitiveRegions` 확장)

클래스 이름은 그대로 두고(리뷰 범위 최소화) 주석에 "민감 부위 + 머리·몸"을 명시한다.

- 입력·기호는 민감 터치 스펙 §3-2와 같다: `cx`(얼굴 중심 x), `ey`(눈 중심 y), `my`(입 중심 y), `d = ey − my`, `H = 2.8d`, `chin = my − 0.55d`.
- **머리**: x ∈ [cx − 0.8H, cx + 0.8H], y ∈ [chin, ey + 0.9H]. 모델 바운즈로 클램프.
- **몸**: x ∈ 모델 바운즈 전체, y ∈ [모델 바닥, chin). 가슴·아래 띠와 겹치는 부분은 분류 순서로 제외한다(사각형을 자르지 않는다).
- `Classify(p, chestEnabled, lowerEnabled, headEnabled, bodyEnabled)` 순서: 가슴 → 아래 → 머리 → 몸 → null. 기존 2-플래그 오버로드는 삭제하고 호출부(히트 서비스)를 4-플래그로 바꾼다.
- 눈을 못 찾으면 네 영역 모두 없음(기존과 같이 진단만). 입을 못 찾으면 기존 폴백(`d = 눈 높이 × 1.6`)으로 머리·몸도 계산.
- `Describe()`에 "머리 x[..] y[..] / 몸 x[..] y[..]"를 덧붙인다.
- 상수는 초기값이며 실측 후 보정(민감 터치 스펙과 같은 방침).

## 4. 그룹 보장·히트 판정

- `CharacterManifest.EnsureSensitiveGroups()` → **`EnsureAutoGroups()`**로 확장: 2D는 Head·Body·Chest·LowerBody 4개(`bones = [토큰]`, `drawableIdPrefixes = []`, `motions = []`)를 보장. 이름은 `VrmBoneGroups.Head`/`Body`/`Chest`/`LowerBody`. 3D는 `VrmBoneGroups.All` 8개 그대로. `Normalize`·2D/VRM `CharacterAutoMapper.Build` 모두 이 하나를 부른다(기존 `EnsureSensitiveGroups` 호출부 교체).
- 이미 같은 이름의 그룹이 있으면(hiyori `Body` = HitArea 지정) 건드리지 않는다. 단, bones도 유효 접두사도 없으면 bones에 토큰만 보충(멱등) — 이름만 같고 매칭 근거가 없는 그룹은 토큰 매칭이 영영 안 걸리는 고아 구멍이라서다.
- 히트 서비스(`CharacterHitService.ClassifySensitive` → **`ClassifyAutoRegion`**): 네 플래그(`chest/lower/head/body = !m.HasDrawablePrefixes(...)`)는 아래 `ClassifyRespectingPrefixes` 안에서 계산하고 히트 서비스는 위임만 한다. 사용자가 드로어블을 지정한 그룹은 그 그룹의 자동 영역이 꺼지고 드로어블 접두사 매칭으로 간다(민감과 같은 규칙).
- **지정 드로어블 > 자동 영역(민감 터치 스펙 §3-4, 최종 리뷰 2026-09-09)**: 머리·몸 기하 영역은 **사용자가 어느 그룹에든 직접 지정한 드로어블을 가리지 않는다.** 분류 결과가 `Head`/`Body`인데 히트 드로어블 이름이 어떤 파츠 그룹의 `drawableIdPrefixes`와 맞으면(`FindPartGroup`과 같은 `StartsWith` Ordinal) 토큰 대신 null을 돌려 접두사 매칭이 이기게 한다. 판정은 순수 함수 `Live2DSensitiveRegions.ClassifyRespectingPrefixes(p, manifest, drawableName)` 하나에 있고 `CharacterManifest.IsDrawableClaimed(name)`이 접두사 매칭을 맡는다.
  - 필요한 이유: 가슴 드로어블을 Chest에 지정하면 가슴 자동 영역이 꺼져 그 점이 새 몸 영역으로 떨어진다 — 그러면 가슴 단계 반응 대신 몸의 평범한 터치가 나온다(민감 터치 스펙 §3-3/§3-4 위반).
  - 따라서 자동 그룹 4개는 물론 사용자가 만든 임의 이름의 그룹(예: "치마")도 드로어블을 지정해 두면 몸·머리 영역에 가려지지 않는다.
  - **남은 한계**: 접두사도 토큰(`bones`)도 없이 이름만 있는 그룹은 매칭 근거가 없어 여전히 자동 영역이 이긴다(`EnsureAutoGroups`가 자동 4그룹은 토큰을 보충한다). 가슴·아래 우선순위는 그대로 — 그 그룹에 지정이 있으면 자동 영역이 꺼지는 기존 규칙으로 처리된다.
- `FindPartGroup`은 `bones` 토큰으로 이미 매칭하므로 EmotialController 변경 없음. 머리·몸은 민감이 아니므로 단계·절차 폴백 없이 `PickRandom(group.motions)` → 비면 전신 폴백(`PlayMotion()`).

## 5. 클립 배정과 신규 클립

### 5-1. 배정표 (단일 출처 `Live2DAutoSet.TouchPartOf(file)`·`BelongsTo`)

`OwnFileList`(Idle/Touch/React/Chest/Lower)는 **그대로** 둔다(기존 테스트·프리셋의 전신 목록 의미 유지). 부위 배정은 별도 함수로 정한다.

- `TouchPartOf(file)` → `Head` / `Body` / `None`: `oma_touch_head_*` → Head; 이름표 `HeadTouchNames = { "oma_touch_happy", "oma_touch_tilt", "oma_touch_shy" }` → Head; `BodyTouchNames = { "oma_touch_startle", "oma_touch_tickle", "oma_touch_dislike" }` → Body(확장자 앞 basename 일치, 대소문자 무시); 그 밖은 None.
- `IsHeadOnly(file)` = basename이 `oma_touch_head_`로 시작(전신 목록 제외 대상).
- `BelongsTo(file, MotionListKind kind, string groupName)` — "이 파일이 이 목록의 자동 생성 후보인가":
  - Idle: `OwnFileList == Idle`. React: `== React`.
  - Touch(전신): `OwnFileList == Touch && !IsHeadOnly(file)` → 기존 6종.
  - Group Head: `TouchPartOf == Head`(6종 중 3 + 머리 전용 2). Group Body: `TouchPartOf == Body`. Group Chest/Lower: `OwnFileList == Chest/Lower`. 그 밖의 그룹: 없음.
- `CharacterUiModel`의 `ApplyPreset.Own`·`ListCandidates`와 `Apply`·보충이 전부 `BelongsTo`를 쓴다(옛 `OwnListFor`는 삭제하고 이 함수로 교체).

### 5-2. 신규 클립 (`Live2DMotionCatalog`, `r.Touch`가 아니라 새 목록 `r.HeadTouch`)

| 파일 | 길이 | 내용 |
|---|---|---|
| `oma_touch_head_pat` | 2.4s | 쓰다듬: HeadZ 한쪽으로 천천히 +0.6 기울여 유지, HeadY +0.2, EyeSmile L/R 1.0(눈 감듯) 유지, MouthForm +0.8, Cheek 0.5, BodyZ +0.2. 끝에 천천히 복귀 |
| `oma_touch_head_shake` | 1.6s | 털기: HeadX 짧은 도리도리 2회(±0.5, 0.26s 주기) + HeadZ ±0.3, BrowLY/RY +0.7 → 0, MouthForm −0.3 |

- 결과 구조 `Live2DAutoSetResult.HeadTouch` 추가, `IsEmpty`·`WriteAll` 포함. `Build(..., needSensitive, needHeadTouch = true)`.
- 진폭 계약(하한 0.3)·비루프·페이드 0.3은 기존 터치 클립과 같다.

### 5-3. 연결 (`Apply`)·삭제 (`Unapply`)

- `Apply`: `touchMotions` ← 기존 6종(변경 없음). **Head 그룹 ← `r.Touch` 중 Head 배정 3종 + `r.HeadTouch` 2종**, **Body 그룹 ← `r.Touch` 중 Body 배정 3종**. 규칙은 `WireGroup`(비어 있거나 oma_만이면 교체, 원작자 있으면 덧붙임).
- `Unapply`: Head·Body 그룹의 oma_도 제거(`IsSensitiveGroup` → `IsAutoGroup`: 4개). 파일 삭제는 폴더 스캔이라 변경 없음.

### 5-4. 로드 시 보충 (`CharacterLoader.TopUpSensitiveClips` → `TopUpAutoGroupClips`)

- 게이트: 자동 세트 있음(변환 전 상태 포함, 모션 체크리스트 §3-2) **그리고** 4그룹 중 비어 있는 그룹이 하나라도 있음. `SensitiveTopUpTargets` → `AutoGroupTopUpTargets(m, out chest, out lower, out head, out body)`.
- `Build(needIdle:false, needTouch:true, needReact:false, needSensitive:true, needHeadTouch:true)` 후, 타겟이 아닌 그룹의 목록은 비우고, **`r.Touch`는 Head/Body 배정에 쓴 뒤 `touchMotions` 연결에서는 제외**(전신 목록은 보충하지 않는다 — 사용자가 끈 것을 되살리지 않기 위해). 기록되는 파일은 타겟 그룹에 필요한 것만.
- 진단: `파츠 그룹 반응 클립 N개 보충(머리 5·몸 3·가슴 3·아래 3)` 형태로 채운 그룹만.

### 5-5. 프리셋·UI

- `ApplyPreset` [기본 모션만]/[모두 켜기]: Head·Body 그룹에 배정표대로 자동 생성물 추가. [캐릭터 모션 우선]: 원작자 있으면 원작자만(기존 규칙).
- 매핑 창 그룹 행 후보: Head 그룹 = 비단계 파일 전체(원작자 포함), Body 동일 — 기존 `ListCandidates(Group)` 규칙 그대로(단계 토큰만 민감 그룹 전용).
- 전신 터치 목록 후보에서 `oma_touch_head_*`는 제외한다(§2 결정).

## 6. 변경 파일 요약

| 파일 | 변경 |
|---|---|
| `Characters/AutoGen/Live2DSensitiveRegions.cs` | Head/Body 사각형·4-플래그 `Classify`·`Describe` |
| `Characters/CharacterManifest.cs` | `EnsureAutoGroups`(2D 4개) |
| `Characters/CharacterAutoMapper.cs` | 호출부 교체 |
| `Characters/AutoGen/Live2DAutoSet.cs` | `TouchPartOf`·`IsHeadOnly`·`BelongsTo`, `Apply/Unapply` Head·Body, `IsAutoGroup`, `AutoGroupTopUpTargets` |
| `Characters/AutoGen/Live2DMotionCatalog.cs` | `HeadTouch` 목록·클립 2종·`needHeadTouch` |
| `Characters/CharacterLoader.Sensitive.cs` | `TopUpAutoGroupClips` |
| `Characters/CharacterLoader.cs` | 호출부·게이트 |
| `Characters/Ui/CharacterUiModel.cs` | `OwnListFor` 삭제 → `BelongsTo`, `ListCandidates`(전신 목록에서 head 전용 제외)·`ApplyPreset` |
| `Live2D/CharacterHitService.cs` | `ClassifyRespectingPrefixes`로 분류 위임 |
| `GUI/CharacterUi/CharacterMappingController.cs` | `MotionListKind` 네임스페이스·주석·만들기 요약에 머리 수(그룹 행은 매니페스트를 따라 자동 노출) |

## 7. 테스트

EditMode:
- `Live2DSensitiveRegionsTests`: 머리 사각형(턱~눈+0.9H, ±0.8H), 몸 사각형(바닥~턱), 분류 순서(가슴 점은 몸이 아니라 가슴, 머리 점은 머리), 플래그 비활성, 눈 없음 → 전부 null, `Describe`에 머리/몸, `ClassifyRespectingPrefixes`(지정 드로어블은 머리·몸 영역을 이기고 임자 없는 드로어블은 그대로), `IsDrawableClaimed` 접두사·Ordinal.
- `Live2DAutoSetTests`/`MotionChecklistTests`: `TouchPartOf` 이름표(happy→Head, startle→Body, head_pat→Head, 기타→None), `IsHeadOnly`, `BelongsTo` 목록별(전신 목록엔 6종만), `Apply`가 Head/Body 그룹 연결(원작자 유지·덧붙임), `Unapply` 4그룹, `AutoGroupTopUpTargets` 4플래그, 전신 목록엔 head 전용 없음, 2D `EnsureAutoGroups` 4개·3D 8개 불변, E2E(만들기 후 폴더 파일 = 목록 합집합).
- `Live2DMotionCatalogTests`: 클립 2종 생성·비루프·복귀·진폭 ≥0.3, 털기 HeadX 부호 변화 ≥3, `needHeadTouch:false`면 0개.
- `CharacterUiModelTests`: `ListCandidates(Group,"Head")` 후보, `ListCandidates(Touch)`에 `oma_touch_head_*` 없음, 프리셋이 Head/Body에 배정, 3D는 민감 2그룹만 프리셋 대상(머리·몸·팔·다리 불변).

배치 빌드 + PlayMode 수동:
1. LiveroiD: 로드 후 진단에 `민감 부위 자동 영역: … / 머리 … / 몸 …`과 `파츠 그룹 반응 클립 8개 보충(머리 5·몸 3)` 줄. 매핑 창 파츠 그룹에 머리·몸·가슴·아래 4행, 머리 행에 5개·몸 행에 3개 체크. (진단 문구는 `파츠 그룹 반응 클립 N개 보충(머리 M·몸 M·가슴 M·아래 M)` 형식이고 **채운 그룹만** 이 순서로 나열한다 — 가슴·아래가 이미 차 있으면 `(머리 5·몸 3)`, 처음부터 비어 있던 캐릭터라면 `14개 보충(머리 5·몸 3·가슴 3·아래 3)`.)
2. 머리 클릭 10회 → 끄덕·갸웃·수줍음·쓰다듬·털기만. 몸 클릭 10회 → 놀람·간지럼·싫어만. 가슴·아래 → 단계 반응 그대로.
3. 머리카락 끝(영역 밖) 클릭 → 전신 목록 6종 중 하나(쓰다듬·털기 아님).
4. hiyori: Body 그룹(HitArea)은 그대로, 머리 그룹만 새로 생김. 몸 클릭은 HitArea 매칭.
5. Lucia(자동 세트 없음): 4그룹 존재하되 비어 있음 → 전신 폴백. "만들기" 후 머리·몸에 배정.
6. 매핑 창 "캐릭터에서 고르기"로 머리 그룹에 드로어블 지정 → 머리 자동 영역 꺼지고 지정 드로어블로 매칭.
7. 전신 터치 목록에 `oma_touch_head_*` 행이 없음.
8. 사용자 정의 그룹(예: "치마", 드로어블 지정) → 몸 영역 안이어도 치마 그룹이 매칭된다(지정 드로어블 > 자동 영역, §4). 드로어블도 토큰도 없이 이름만 있는 그룹만 몸 영역에 가려진다(남은 한계).
9. (민감 터치 스펙 §8-7 대응) 가슴 드로어블을 Chest 그룹에 직접 지정한 뒤 그 지점 클릭 → 몸 반응이 아니라 가슴 단계 반응(수줍은 표정 포함).

## 8. 범위 밖 · 후속

- 팔·다리 자동 그룹(2D).
- 매핑 창에서 자동 영역 시각화·조정.
- 3D 변경 없음.
