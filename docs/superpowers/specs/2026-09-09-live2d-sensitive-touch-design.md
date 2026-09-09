# Live2D 민감 부위 터치 반응 — 기하 자동 판정·단계 클립 6종·로드 시 보충 (2026-09-09)

> **구현 완료 2026-09-09** (브랜치 `feature/live2d-sensitive-touch`, 16커밋 f4d9fba..2ce6bcc, EditMode 1603/1604 — 실패 1건은 서드파티 `OrtUnityEnvTest` 기존, 플레이어 빌드 OK). 태스크별 스펙·품질 리뷰 + 최종 통합 리뷰 반영: 눈썹 부호(s1 곤란+/s2 화남−), 도리도리 주기 0.3/0.22s, 절차 폴백은 기본값 기준 반폭 환산 + 프레임 누적 방지(직전 델타 되돌리기), 자동 매핑 결과에 Chest/LowerBody 그룹 보장·단계 토큰 파일 전신 풀 제외, 표시 중인 드로어블만 모델 바운즈, 프로브는 RefreshParameterStore 앞(순서 계약). 남은 것 = §8 수동 실측 12항목 → 영역 상수 보정(§3-2).

## 1. 배경과 목표

3D(VRM)는 가슴/아랫부위 터치에 단계별 전용 클립(`touch/chest`·`touch/lower` s0/s1/s2)과 표정 오버라이드가
붙어 있어 반응이 자연스럽다. Live2D는 같은 기능이 있다고 알고 있었으나(스펙 2026-08-28 §6 절차 폴백),
사용자 실측(2026-09-09)은 "일반 반응인지 특수 반응인지 구별이 안 된다, 얼굴 좌우 흔들기조차 없다"였다.

조사 결과(Builds/Characters의 실제 매니페스트·moc3 확인):

1. **민감 판정이 한 번도 발동하지 않는다(주원인).** Live2D 캐릭터 3종(Lucia·hiyori·LiveroiD) 모두 Chest/LowerBody
   그룹의 `drawableIdPrefixes`가 비어 있다. 2026-08-29의 이름 휴리스틱(bust/mune/crotch…)은 드로어블 ID가
   `ArtMesh79`·`B_BODY_00` 같은 기계 이름이라 후보 0개. 그래서 가슴을 눌러도 `FindPartGroup`이 실패하고
   "미매핑 파츠" 경로로 전신 랜덤 터치 클립을 튼다 — 사용자가 본 것이 정확히 이것이다.
2. **매핑돼도 반응이 약하다.** 2D 경로는 1.4초 감쇠 진동(머리 X ±10°·몸 X ±8°, ID 하드코딩이라 역할 맵 무시)
   + 홍조뿐. 단계(0 창피→1 가림→2 화냄)는 진폭 0.8/1.0/1.5배 차이이고 표정 전환은 당시 범위 제외.
   자동 생성 touch_shy/dislike는 전신 풀에만 있고 민감 부위엔 연결이 없다. 3D의 단계별 6클립에 해당하는 2D 클립이 없다.

목표: 이름이 어떻든 Live2D에서 가슴/아랫부위를 **자동으로 판정**하고, 3D와 같은 어휘의 **단계별 반응 클립 6종**을
자동 생성해 재생하며, 이미 자동 세트를 만든 캐릭터는 **로드 시 6클립만 보충**받아 사용자가 손댈 일이 없게 한다.

성공 기준(수동 실측): hiyori·LiveroiD에서 가슴을 3번 연타하면 움찔(홍조) → 움츠리며 도리도리(홍조) → 화난 도리도리(홍조 없음)
순으로 서로 다른 반응이 나온다. 아랫부위도 같다. 다른 부위 클릭은 기존 일반 터치 그대로다. 매핑 창 "캐릭터에서 고르기"는
여전히 드로어블 이름을 기록한다.

## 2. 확정 결정 사항 (사용자 결정 2026-09-09)

| 결정 | 선택 | 근거 |
|---|---|---|
| 부위 자동 판정 | **기하 추정**(눈·입 드로어블에서 얼굴 위치·머리 크기 → 턱 아래 띠) | 이름 휴리스틱은 동봉 3모델 전부 실패. 수동 매핑은 캐릭터마다 손이 감 |
| 반응 내용 | **3D와 같은 3단계 6클립을 자동 생성**, 얼굴 커브(홍조·눈썹·입)를 클립에 내장 | 2D 표정 오버라이드 소유권 문제(2026-08-28 제외)를 건드리지 않음. 절차 반응만 키우면 딱딱함이 남음 |
| 기존 캐릭터 | **로드 시 부족분만 자동 보충**(자동 세트가 있는 캐릭터만) | 8/29 강화 때처럼 재생성을 잊으면 계속 옛 반응 |
| 물리 자극 | 하지 않음 | 물리 파라미터 이름이 모델마다 달라 자동화 불가. 몸 회전만으로 물리가 따라옴 |
| 출처 우선순위 재설계 | **이번 범위 밖** — 기존 `MotionSourcePolicy`(Author/Builtin/Mixed·`FilterBySource`)를 그대로 적용 | 내장·자동 생성·배포자 모션의 우선순위 정리는 별도 후속 스펙 |

## 3. 부위 자동 판정 (기하 추정)

### 3-1. 얼굴 앵커 탐지 (`CharacterLoader`, Live2D 로드 시)

`Wire`·`BuildMotions` 이후, 마지막 `RefreshParameterStore`/`ForceUpdateNow` **이전**에 1회 수행한다.

- 눈 파라미터: `Live2DOwnedParameters`가 쓰는 것과 같은 출처 — model3 `Groups[EyeBlink]` ID, 없으면 표준 `ParamEyeLOpen`/`ParamEyeROpen`.
- 입 파라미터: 매니페스트 `mouthParameters`, 없으면 model3 `Groups[LipSync]`, 없으면 `ParamMouthOpenY`.
- 절차: 대상 파라미터를 모두 최솟값으로 → `ForceUpdateNow` → 전 드로어블 바운즈(정점 min/max) 스냅샷 A;
  최댓값으로 → 갱신 → 스냅샷 B; 원래 값 복원 → 갱신. 바운즈 중심 이동 또는 크기 변화가
  캔버스 높이의 0.2% 이상이면 그 파라미터 그룹에 "반응한 드로어블"로 분류한다.
- 눈 드로어블 합집합 바운즈 → `EyeBounds`, 입 → `MouthBounds`, 표시 중인 전 드로어블 합집합 → `ModelBounds`.
  "표시 중인 드로어블" = 히트 판정과 같은 신호(`CubismRenderer.MeshRenderer`가 있고 `enabled`) — 숨겨 둔 대체 의상·
  하반신 메시가 `ModelBounds`를 늘려 반신 모델에 아랫부위가 생기는 것을 막는다. 눈·입 프로브는 전 드로어블을 본다
  (쉬는 자세에서 숨어 있는 감은 눈 메시도 눈이다).
  좌표계는 모델 로컬(드로어블 정점 단위, 히트 서비스가 `Model.transform.InverseTransformPoint`로 얻는 것과 같다).
- 정점은 이 1회만 `CubismDrawable.VertexPositions` 할당 getter를 써도 된다(로드 1회, 매 프레임 아님).
- 눈 드로어블을 못 찾으면 영역 없음. 진단: "민감 부위 자동 영역: 눈이 움직이는 드로어블을 찾지 못해 생략 — 매핑 창에서 수동 지정".
  표시 중인 드로어블이 하나도 없으면 진단 "민감 부위 자동 영역: 표시 중인 드로어블 정점이 없어 생략".
  프로브 중 예외는 로드를 깨지 않고 진단 "민감 부위 자동 영역: 추정 실패(<예외명>) — 매핑 창에서 수동 지정"으로 강등한다.

### 3-2. 영역 계산 (`Live2DSensitiveRegions`, Characters asmdef, 순수)

입력: `EyeBounds`, `MouthBounds`(없을 수 있음), `ModelBounds`. 출력: `Chest`·`Lower` 사각형(각각 null 가능).

- `cx` = EyeBounds 중심 x, `ey` = EyeBounds 중심 y, `my` = MouthBounds 중심 y.
- `d` = ey − my. 입이 없으면 `d` = EyeBounds 높이 × 1.6. `d ≤ 0`이면 영역 없음.
- 머리 높이 `H` = 2.8·d, 턱 `chin` = my − 0.55·d.
- 가슴: y ∈ [chin − 1.3H, chin − 0.4H], x ∈ [cx − 0.75H, cx + 0.75H].
- 아랫부위: y ∈ [chin − 3.2H, chin − 2.3H], x ∈ [cx − 0.5H, cx + 0.5H]. **ModelBounds.min.y ≤ chin − 2.6H일 때만** 만든다(반신 모델 제외).
- 두 사각형 모두 ModelBounds로 클램프한다. 클램프 후 높이가 0.1H 미만이면 그 영역은 버린다.
- `Classify(Vector2 p)` → `"Chest"` / `"LowerBody"` / null. 두 영역이 겹치지 않도록 상수를 잡았으므로 우선순위 규칙은 두지 않는다.
- 위 상수는 초기값이다. **구현 중 동봉 3모델에서 진단 카드 수치와 클릭 실측으로 보정**하되, 보정된 값도 이 파일에 반영한다.

### 3-3. 그룹 연결·활성 조건

- `LoadedCharacter.SensitiveRegions`(2D 전용)에 저장. 진단 카드에 각 사각형 수치를 1줄씩 남긴다.
- 그룹별 활성: 매니페스트 Chest/LowerBody 그룹에 사용자가 `drawableIdPrefixes`를 지정했으면 **그 그룹의 자동 영역은 끈다**(사용자 지정 존중 — 기존 FillSensitiveGroup과 같은 규칙). 지정이 없으면 켠다. 활성 여부는 저장하지 않고 **히트 시 매니페스트를 매번 봐서** 판정한다(`CharacterManifest.HasDrawablePrefixes`) — 매핑 창에서 지정한 직후에도 반영된다.
- 기존 이름 휴리스틱(`SuggestSensitiveDrawables`)은 남긴다. 이름으로 잡히면 그것이 사용자 지정과 같은 자리를 차지하므로 자동 영역은 꺼진다.

### 3-4. 히트 서비스 (`CharacterHitService`, 2D 경로)

- `TryHit`가 성공하면 그 히트의 월드 좌표(`CubismRaycastHit.WorldPosition`)를 캐시에 함께 보관한다.
- `TryHitPart`(2D): 히트 성공 시 월드 좌표 → 모델 로컬로 변환 → `SensitiveRegions.Classify`. 활성 영역에 들면 `partId = 토큰`, 아니면 기존대로 드로어블 이름.
- `EmotialController.FindPartGroup`은 이미 `g.bones`에서 토큰을 찾고, `CharacterManifest.Normalize`가 2D에도 Chest/LowerBody 그룹을 `bones = [토큰]`으로 보장하므로 **EmotialController의 그룹 매칭 변경은 없다**.
- 우선순위: 사용자 지정 드로어블(그룹 활성 시 영역 꺼짐) > 자동 영역 > hiyori `Body(HitArea)` 같은 넓은 그룹 > 미매핑. 머리카락이 가슴을 덮어도 점 기준이라 가슴으로 친다(의도).
- 디버그 탭의 파츠 표시는 토큰이 그대로 보인다(진단에 유용, 변경 없음).

### 3-5. 매핑 창 "캐릭터에서 고르기"

pick 모드에서 토큰을 드로어블 접두사로 기록하면 안 된다. `CharacterMappingController.OnCharacterClicked`는 2D일 때
`HitService.TryHit(마우스 좌표, out drawable)`로 **실제 드로어블 이름**을 다시 얻어 기록한다(같은 프레임 캐시라 추가 판정 없음).
`TryHit` 결과가 없으면 클릭을 무시한다. 3D는 기존 그대로.

## 4. 단계별 2D 클립 6종 (자동 생성기)

### 4-1. 클립 목록 (`Live2DMotionCatalog`)

| 파일 | 길이 | 내용 |
|---|---|---|
| `oma_touch_chest_s0_flinch` | 1.6s | 움찔 뒤로: BodyZ −0.6 → 복귀, HeadY +0.5 튐, HeadX −0.3. Cheek 0→1(0.25s)·유지·소거, EyeSmile L/R 0.6, BrowLY/RY +0.8 → 0, MouthForm −0.4 |
| `oma_touch_chest_s1_shrink_shake` | 2.0s | 움츠림 유지: BodyZ −0.5, HeadY −0.4, HeadX −0.6 돌린 뒤 **도리도리 ±0.7 × 3회(0.3s 주기)**. Cheek 1 유지, 곤란 눈썹(BrowForm +0.6·BrowAngle +0.5), MouthForm −0.5, EyeSmile 0.4 |
| `oma_touch_chest_s2_swat_angry` | 1.8s | 밀치기: BodyZ +0.7 앞으로 튐 → −0.2 → 0, BodyX ±0.4, HeadY −0.3. **도리도리 ±1.0 × 4회(0.22s 주기)**. BrowLForm/RForm −1.0, BrowLAngle/RAngle −0.8, BrowLY/RY −0.6, MouthForm −0.9. Cheek 커브 없음 |
| `oma_touch_lower_s0_guard` | 1.6s | 웅크림 움찔: BodyY −0.4, BodyZ −0.4, HeadY −0.5. Cheek 1, BrowLY/RY +0.7, EyeSmile 0.5, MouthForm −0.3 |
| `oma_touch_lower_s1_crouch_shy` | 2.0s | 웅크림 유지: BodyY −0.7, BodyZ ±0.15 떨림, HeadY −0.6, HeadX −0.5 → **도리도리 ±0.6 × 3회**. Cheek 1, 곤란 눈썹(BrowForm +0.6·BrowAngle +0.5), MouthForm −0.6 |
| `oma_touch_lower_s2_stomp_angry` | 2.0s | 발구름: BodyY −0.3 → +0.5 → −0.6 → +0.2 → 0, BodyZ +0.6 앞으로. **도리도리 ±1.0 × 4회**. Brow 성남(Form −1, Angle −0.8, Y −0.7), MouthForm −1.0. Cheek 없음 |

- 전부 비루프, 페이드 0.3. 값은 역할 맵 정규화 단위(−1..1, `Live2DCurveWriter.Level`이 파라미터 범위로 환산).
- 역할은 기존 `Live2DRoleMap`으로 해석(BodyX/Y/Z·HeadX/Y/Z·EyeSmile·Brow·MouthForm·Cheek). 시선 소유 역할(HeadX/Y 등)도 **모션은 허용**(Live2DParamResolver 규칙).
- 생존 진폭 계약(하한 0.3)은 기존 `AddClip` 검사 그대로. 터치 클립이므로 생존 채널 요구(`survivalMap`)는 없음(기존 터치 클립과 동일).
- 도리도리는 s1·s2 모두 HeadX 커브에 **부호 변화가 각각 5회·7회 이상** 들어가야 한다(테스트 게이트).
- 결과 구조 `Live2DAutoSetResult`에 `SensitiveChest`·`SensitiveLower` 목록을 추가한다. `Build(map, slots, needIdle, needTouch)`에 `needSensitive` 인자를 더한다(기본 true). `IsEmpty`·`WriteAll`·`PruneAndWrite`가 두 목록을 포함한다.

### 4-2. 단계 토큰 규약

- `DefaultVrmaScan.StageOfName`을 확장한다: 파일명(basename)이 `sN_`으로 시작하거나 **`_sN_` 토큰을 포함**하면 N(0..2). 3D 클립은 앞 규칙, 2D 자동 생성물은 뒤 규칙으로 잡힌다. 기존 3D 이름에는 `_sN_`이 없음을 테스트로 고정한다.
- 2D 픽: `Live2DAutoSet.PickStagedFile(string[] files, int stage, Func<int> rand, string exclude)` — 해당 단계 → 단계 없는 파일 → 전체 순으로 폴백한다. (2026-09-09 모션 체크리스트 이후 3D는 `VrmMotionSet.PickSensitiveUnion`이 단계 → common에서 끝나고 끄덕 폴백으로 넘어간다 — 2D만 전체 폴백을 유지.)

### 4-3. 연결 (`Live2DAutoSet.Apply` / `Unapply`)

- `Apply`: `SensitiveChest` → Chest 그룹 `motions`, `SensitiveLower` → LowerBody 그룹 `motions`에 `WireMotions`와 같은 규칙으로 연결(비어 있거나 oma_만 있을 때 채움/갱신, 원작자 파일은 유지·덧붙임). 요약 줄 "가슴 반응 3개 ← …".
- `Unapply`: 두 그룹 `motions`에서 oma_ 항목도 제거한다(요약 줄 "가슴/아래 반응 N개 연결 해제"). 파일 삭제는 기존처럼 폴더 스캔(`CharacterLibrary.RelativeFiles`) 기반이라 새 6파일도 자동으로 포함된다 — 호출부 변경 없음. 삭제 후에는 §5-1 조건 2가 거짓이 되어 다음 로드에 보충되지 않는다(의도: "만들기"를 눌러야 다시 생김).
- 매핑 창 "만들기"는 인자만 추가되고 흐름은 그대로(전부 생성 → WriteAll → Apply → 저장 → Rebuild).

### 4-4. 재생 (`EmotialController.PlayTouch`, 2D 분기)

```
files = FilterBySource(group.motions, MotionPolicy)
clip  = sensitive ? Resolve(PickStagedFile(files, stage, Rand, _lastSensitiveFile)) : PickRandom(files)
if clip != null: PlayMotion(clip)                      // 얼굴 커브가 클립 안에 있으므로 절차 홍조 안 켬
else if !sensitive: PlayMotion()                       // 기존 전신 폴백
if sensitive && clip == null: Driver.StartTouchReaction(stage)   // §5 절차 폴백(비틀림+도리도리+홍조)
```

- 연타 중 같은 파일 반복을 피하려고 `_lastSensitiveFile`을 기억한다(캐릭터 교체 시 초기화).
- 단계·에스컬레이션(`TouchEscalation` 10초 창)은 변경 없음.

## 5. 로드 시 부족분 보충

### 5-1. 조건 (`Live2DAutoSet.NeedsSensitiveTopUp(CharacterManifest m)`, 순수)

셋 다 참일 때만:
1. `m.Kind == Live2D`.
2. `idleMotions`·`touchMotions`·`reactMotions` 중 하나라도 `IsOwnFile` 항목이 있다(= 자동 세트를 만든 캐릭터).
3. Chest 또는 LowerBody 그룹 `motions`에 `IsOwnFile` 항목이 하나도 없다.

> (2026-09-09 모션 체크리스트) 조건 3은 '그룹에 항목이 하나도 없음'으로 좁힌다 — 원작자 클립을 넣어 둔 그룹은 자동 보충하지 않는다(프리셋 [전부]로 추가).

Lucia(원작자 모션만, 자동 세트 없음)는 대상이 아니다. "만들기"를 누르면 그때 6클립도 함께 생긴다.

### 5-2. 동작 (`CharacterLoader`, `Wire` 다음 · `BuildMotions` 앞)

- 역할 맵 구성(파라미터 목록·cdi3 이름·`RuntimeOwnedParameterIds`·`LookOwnedParameterIds`)을 `CharacterMappingController.OnGenerate`에서 **`CharacterLoader.ResolveRoleMap(LoadedCharacter, Model3Info, CharacterManifest, List<string> notes)`로 옮기고** 두 곳이 같이 쓴다.
- `Live2DMotionCatalog.Build(map, slots: 없음, needIdle:false, needTouch:false, needSensitive:true)` → `WriteAll`(6파일만) → `Apply`(두 그룹만 변경됨: 나머지 목록은 결과가 비어 있어 `WireMotions`가 손대지 않는다는 것을 테스트로 고정) → `m.Save(dir)` → `BuildMotions`가 새 파일을 읽도록 **보충은 BuildMotions 앞에서** 수행한다.
- 진단: "민감 부위 반응 클립 6개 보충(가슴 3·아래 3)". 생성 0개면 "민감 부위 반응 클립: 쓸 파라미터 없음 → 절차 폴백" 1줄, 매 로드 반복을 막기 위해 그 경우는 조용히 넘어간다(파일이 없으니 다음 로드에도 조건이 참이지만 비용은 Build 1회뿐).
- 저장 실패는 진단에만 남기고 로드는 계속(메모리 연결은 유효, 다음 실행에 다시 보충).

## 6. 절차 폴백 강화 (`ProceduralTouchReaction` / `CubismMotionDriver`)

클립이 없을 때만(생성 실패·정책 필터로 0개·미보충) 쓴다.

- 드라이버 바인드 시 로더가 역할 맵에서 뽑은 `(role → id, min, max, default)`를 넘긴다(`BindTouchRoles`). 하드코딩 ID 제거. 역할이 없으면 그 채널은 생략.
- 진폭은 파라미터 범위 비율로: 정규화 값 f ≥ 0이면 f × (max − default), f < 0이면 f × (default − min)(`Live2DCurveWriter.Level`과 같은 기본값 기준 반폭). 기존 도 단위 상수(8/4/10/6)는 폐기. 드라이버(실행 순서 100)는 파라미터 저장소(150)보다 앞이라 덧셈이 스냅샷에 실려 누적되므로, 매 프레임 직전 델타를 되돌린 뒤 다시 더한다(구현 리뷰 반영).
- 채널: BodyX·BodyZ·HeadX·HeadZ 감쇠 진동(기존) + **HeadX 도리도리**(단계 0: 2회 ±0.4, 1: 3회 ±0.6, 2: 4회 ±0.9; 3.5Hz, 단계 2는 4.5Hz) + BrowForm/BrowAngle(단계 2에서 화남 −0.8, 그 외 곤란 +0.4) + MouthForm(−0.3/−0.5/−0.9) + Cheek(단계 0·1은 1.0, 2는 0).
- 길이 1.4s → 1.8s. 홍조는 기존처럼 덮어쓰기, 나머지는 덧셈.
- `Sample`은 순수 함수 유지(EditMode 테스트).

## 7. 변경 파일 요약

| 파일 | 변경 |
|---|---|
| `Characters/AutoGen/Live2DSensitiveRegions.cs` (신규) | 영역 추정·분류(순수) |
| `Characters/CharacterLoader.cs` (+ partial) | 얼굴 앵커 탐지, `ResolveRoleMap` 공용화, 로드 시 보충, 드라이버 역할 바인드 |
| `Characters/LoadedCharacter.cs` | `SensitiveRegions` 필드 |
| `Characters/AutoGen/Live2DMotionCatalog.cs` | 6클립 커브·`needSensitive`·결과 목록 |
| `Characters/AutoGen/Live2DAutoSet.cs` | `PickStagedFile`·`NeedsSensitiveTopUp`·Apply/Unapply/WriteAll 확장 |
| `Characters/Vrm/Motion/DefaultVrmaScan.cs` | `StageOfName` `_sN_` 토큰 확장 |
| `Characters/ProceduralTouchReaction.cs`, `Characters/Motion/CubismMotionDriver.cs` | 역할 맵 기반·도리도리·얼굴 채널 |
| `Live2D/CharacterHitService.cs` | 히트 월드 좌표 캐시, 영역 토큰 반환 |
| `Live2D/EmotialController.cs` | 2D 민감 분기 단계 픽·절차 폴백 조건 |
| `GUI/CharacterUi/CharacterMappingController.cs` | 역할 맵 구성 호출 교체, pick 모드 드로어블 재조회, 만들기 진단에 `·민감 N` |
| `Characters/CharacterAutoMapper.cs` | 2D/VRM Build에 `EnsureSensitiveGroups`, 단계 토큰 파일은 전신 풀에서 제외 |

## 8. 테스트

EditMode(Characters.Tests):
- `Live2DSensitiveRegions`: 정상 입력에서 가슴·아래 사각형 위치가 턱 아래 구간에 있다, 반신(ModelBounds 짧음)이면 아래 영역 없음, 입 없음 폴백, 눈 없음 → 영역 없음, `Classify` 경계.
- `Live2DMotionCatalog`: 6클립 생성, 파일명에 `_sN_` 토큰, s1·s2 HeadX 부호 변화 횟수 게이트, s2에 Cheek 커브 없음, 진폭 계약 통과, 역할 없는 모델(HeadX 없음)에서도 나머지 채널로 생성.
- `DefaultVrmaScan.StageOfName`: `s0_x`·`oma_touch_chest_s2_x` → 0/2, `s3_`·`oma_touch_shy` → −1; 동봉 3D 클립 이름 전부 `_sN_` 미포함.
- `Live2DAutoSet.PickStagedFile`: 단계 → 무단계 → 전체 폴백, exclude 회피.
- `Live2DAutoSet.NeedsSensitiveTopUp`: 3조건 조합 8가지.
- `Apply/Unapply`: 두 그룹 연결·해제, 원작자 파일 유지, 빈 결과는 다른 목록을 건드리지 않음.
- `ProceduralTouchReaction`: 역할 없는 채널 생략, 단계별 도리도리 부호 변화 횟수, 단계 2 Cheek 0.

배치 빌드 성공 + PlayMode 수동 체크리스트:
1. hiyori: 가슴 1·2·3회 연타 → s0/s1/s2가 순서대로, 10초 뒤 다시 s0.
2. hiyori: 아랫부위 3회 → lower s0/s1/s2.
3. LiveroiD: 1·2 반복.
4. 진단 카드에 `민감 부위 자동 영역: 가슴 x[..] y[..] / 아래 …`·`민감 부위 반응 클립 6개 보충(가슴 3·아래 3)` 줄이 있고, 매니페스트 Chest/LowerBody `motions`에 oma_ 3개씩 저장됨. 재시작하면 보충 줄이 다시 나오지 않는다.
5. 머리카락이 덮인 가슴 위치 클릭 → 가슴 반응.
6. 얼굴·팔 클릭 → 기존 일반 터치.
7. 매핑 창 "캐릭터에서 고르기"로 가슴 위치 클릭 → 드로어블 이름이 기록됨(토큰 아님). 그 그룹은 이후 자동 영역 대신 지정을 따름.
8. Lucia(자동 세트 없음): 가슴 클릭 → 절차 폴백 재생(1회 움찔+홍조, 2회 도리도리+홍조, **3회 연타 시 빠른 도리도리이고 홍조가 꺼져 있음**), 보충 없음. "만들기" 후 진단에 `…·민감 6`, 6클립 생성·재생.
9. 정책 Builtin/Author/Mixed 전환에서 8번·1번이 정책대로 필터됨(Author라도 oma_만 있으면 재생 — `FilterBySource`의 기존 폴백).
10. 디버그 탭 파츠 표시에 `Chest`/`LowerBody` 토큰이 보임.
11. LiveroiD(모션 그룹 없는 모델): 만들기 후 "자동 매핑"을 다시 눌러도 머리·팔 클릭에 가슴/아래 단계 클립이 나오지 않는다(전신 터치 풀 오염 없음).
12. 매핑 창에서 `oma_touch_chest_*`·`oma_touch_lower_*` 6행은 파츠 그룹 Chest/LowerBody 행에서만 보인다(대기/터치 목록엔 없음 — 2026-09-09 모션 체크리스트 §5-2).

> **후속(2026-09-09 자동 파츠 그룹 스펙)**: 2D 자동 그룹이 가슴·아래에 **머리·몸**을 더해 4개가 되었다. 그래서 4·10·12항의 매핑 창·디버그 표시에는 `Head`/`Body` 행도 함께 보이고, 보충 진단은 `파츠 그룹 반응 클립 N개 보충(머리 M·몸 M·가슴 M·아래 M)`(채운 그룹만)으로 바뀌었다. 머리·몸 쪽 실측은 그 스펙 §7 8항목을 따른다.

## 9. 범위 밖 · 후속

- 내장·자동 생성·배포자 모션의 **출처 우선순위 재설계**(사용자 요청 2026-09-09, 별도 스펙).
- 2D 표정 오버라이드(shy/angry exp3)는 계속 제외 — 얼굴은 클립 커브가 담당.
- 매핑 창에서 자동 영역을 시각적으로 보여주거나 손으로 조정하는 UI.
- 물리 파라미터 직접 자극.
