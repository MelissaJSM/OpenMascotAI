# Live2D 모션이 키한 물리 출력 파라미터의 소유권 — 진단·설계 (2026-09-24)

- 상태: 구현 완료(2026-09-24). 사용자 실측 대기(§6).
- 대상: Unity 클라이언트 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters`(Motion·Loader)
- 발단: 사용자 제보 — "루시아 캐릭터의 애니메이션 모션이 이상하게 **덜 동작**한다."

## 0. 결론 요약

- **증상**: 루시아(멜리사3) 원작 모션(motion1~7)에서 팔 들기·프릴/치마 흔들림·머리카락 흔들림처럼 **원작자가 손으로 키한 동작**이 화면에 거의 나오지 않는다. 머리·몸 회전은 정상.
- **원인(실측 확정)**: 이 모션들은 Cubism Animator에서 **물리 연산 출력 파라미터**(오른팔/왼팔 물리 1~3, 프릴흔들림, 치마 y/x, 머리카락 흔들림, *각도·*몸의 회전 등 86개)를 직접 키했다.
  런타임에서는 `CubismPhysicsController`(갱신 순서 800)가 매 프레임 물리 시뮬레이션 값으로 그 파라미터를 **덮어쓴다**(출력 Weight 100 = 완전 덮어쓰기).
  드라이버(100)가 쓴 키 값은 800에서 지워지고, 몸 각도에서 유도된 약한 흔들림만 남는다.
- **수정**: 모션이 **실제로 키한**(값이 변하거나 기본값과 다른 상수) 물리 출력은 그 모션이 재생되는 동안 모션이 소유한다 —
  물리 출력의 `Weight`를 `원래값 × (1 − 소유 강도)`로 매 프레임 조정한다. 소유 강도는 모션 페이드 가중치와 같이 움직여
  모션 시작·교차 페이드·종료·정지 어디서도 값이 튀지 않는다. 키하지 않은 출력(생성 세트·Hiyori류 원작 모션)은 종전대로 물리가 움직인다.

## 1. 재현·진단 절차

1. 루시아 원작 모션 파일 통계(`Builds/Characters/Lucia/motion{1..7}.motion3.json`): 커브 157개 = 모델 파라미터 전부. 세그먼트는 커브당 15~19개(물리 굽기라면 프레임마다 키가 박혀 수백 개) → **손으로 키한 것**.
2. 물리 출력(`멜리사3.physics3.json`, 49 설정·출력 86개)과 겹치는 커브 중 값이 변하는 것: motion1 53개, motion4 58개, motion6 55개, motion7 61개.
   - motion6 오른팔 물리1(Param16) 키: `0 → −10(1.25s) 유지 → 0(3.6s) → +10(4s) 유지 → 0(8.45s)` — 몸 각도 Y(0..±10)와 다른 타이밍의 독립 포즈.
   - 프릴흔들림(Param13) −24..30, 머리카락 중앙 흔들림2(ParamHairBack6) −0.4..1.0.
3. EditMode 재현(`MotionPhysicsOwnershipTests`, 실제 Lucia 모델 + SDK 갱신 체인 + 물리 `Rig.Evaluate(1/60)`): motion6 재생 8.5초 동안의 실제 파라미터 범위

| 파라미터 | 원작자가 키한 범위 | 수정 전 런타임 | 비고 |
|---|---|---|---|
| Param16 오른팔 물리1 | −10 .. 10 | −2.7 .. 4.6 | 4~8초 "팔 든 채 유지" 구간은 0.00 |
| Param61 왼팔 물리1 | −10 .. 10 | −4.7 .. 2.7 | |
| Param13 프릴흔들림 | −24 .. 30 | −5.7 .. 7.8 | |
| ParamHairBack6 머리카락 | −0.4 .. 1.0 | −0.1 .. 0.07 | |

4. 갱신 체인(실측): `CubismMotionDriver@100 > ParameterStore@150 > Pose@200 > Expression@300 > EyeBlink@400 > Mouth@500 > Harmonic@600 > Look@700 > Physics@800 > Render`.
   SDK `CubismPhysicsSubRig.UpdateOutputParameterValue`: `weight = Output.Weight/100; weight ≥ 1 → parameterValue = value` — 완전 덮어쓰기.

## 2. 왜 지금까지 안 보였나

- 자동 생성 세트(`oma_*`)와 공식 샘플류 원작 모션은 물리 출력을 키하지 않는다 → 물리가 덮어써도 잃을 것이 없었다.
- 원작자는 Animator에서 물리 미리보기를 끈 채 키한 동작을 봤고(켜져 있으면 Animator도 같은 덮어쓰기를 한다), 앱은 물리를 항상 켠다.
- 회귀 테스트가 "모션이 파라미터에 쓴다"까지만 보고 물리 뒤의 최종값은 보지 않았다.

## 3. 설계

### 3-1. 소유권 판정 — `MotionClipData.IsKeyed(i, defaultValue)`

"커브가 있다"는 의도를 말해 주지 않는다(Animator 내보내기는 모든 파라미터에 상수 커브를 넣는다). 키했다고 보는 조건:

- 커브 값이 변한다(키 값이 서로 다르거나 접선이 0이 아님 — 같은 끝값 사이가 베지어로 불룩한 경우 포함), 또는
- 상수라도 **모델 기본값과 다르다**(팔을 든 채 유지하는 클립).

`IndexOfParameter(id)`로 Parameter 커브를 O(1) 조회한다. Ignored(EyeBlink/LipSync/키 없음)는 항상 false.

### 3-2. 소유 강도 — `MotionPlayer` `Playing.Ownership` · `CollectOwners`

플레이어가 매 프레임 항목별 소유 강도(0..1)를 기록한다. 값 기록 규칙은 그대로이고 **신호만 추가**한다.

| 상태 | 값 기록(종전) | 소유 강도 |
|---|---|---|
| 비페이드 최신 항목 | 원값 | 1 |
| 교차 페이드 중 항목 | 현재값 + (커브 − 현재값)×fadeIn×fadeOut | fadeIn×fadeOut |
| 비루프 종료 뒤 끝값 유지 | 끝값 | FadeOutTime 동안 1 → 0 (물리가 서서히 돌아온다) |
| `FadeOutAll` 복귀 중 | 현재값 → 끝값 EasingSine | 복귀 진행에 따라 1 → 0 |
| 정지·큐 비움 | — | 없음 |

종료 뒤 감쇠를 두는 이유: 원작 루프 클립의 끝값은 안식 자세라 물리로 넘겨도 튀지 않고, 다음 대기 모션까지(5~10초) 머리카락·치마가 시선 추종에 반응해야 한다.

### 3-3. 적용 — `CubismMotionDriver.ApplyPhysicsOwnership`

드라이버(100)가 모션을 쓴 직후, 물리 출력마다 `own = max(소유 강도 × IsKeyed)`를 구해 `Output[j].Weight = 원래 Weight × (1 − own)`.
SDK 수식 `parameterValue = parameterValue×(1−w) + value×w`가 곧 "모션 값과 물리 값의 선형 블렌드"가 된다. 물리 시뮬레이션 자체는 계속 돌아
(입력은 그대로 읽는다) 소유가 풀리는 순간 자연스러운 상태에서 이어받는다.

### 3-4. 릭 접근 — 로더가 물리 릭을 소유

SDK `CubismPhysicsController.Rig`는 private이다. `CharacterLoader.Wire.WirePhysics`가 model3의 physics3 JSON으로 릭을 직접 만들어
`physicsController.Initialize(rig)`(공개 API)로 넣고 `LoadedCharacter.PhysicsRig`에 보관, 드라이버 `BindPhysics(rig)`에 넘긴다.
리플렉션·SDK 수정 없음. `ToModel`이 만든 릭은 버려진다(같은 JSON, 파싱 1회 추가).

### 3-5. 범위 밖

- 시선(Look) Additive가 극단에서 모션 회전을 클램프하는 현상 — 2026-08-20 결정 그대로.
- 물리 출력을 모션 값 위에 **더하는** 방식(팔 포즈 + 물리 흔들림). 머리카락·치마처럼 키 값과 물리 값이 같은 것을 뜻하는 파라미터에서 두 배로 흔들려 채택하지 않았다. 필요하면 후속.
- 3D(VRM)는 해당 없음.

## 4. 영향 범위

- 루시아 원작 모션: 팔·프릴·치마·머리카락·후행 회전 파라미터가 Animator 미리보기(물리 OFF)와 같게 나온다. 모션이 끝나면 1초에 걸쳐 물리가 복귀.
- 생성 세트(`oma_*`)·물리 출력을 키하지 않은 원작 모션: 변화 없음(가중치 100 유지 — 테스트로 고정).
- 물리가 없는 모델: `PhysicsRig = null`, 드라이버는 소유권 단계를 건너뛴다.

## 5. 검증

- `MotionOwnershipTests`(순수): IsKeyed 판정 4경우, 소유 강도 5경우(단일·교차 페이드·종료 감쇠·FadeOutAll·StopAll).
- `MotionPhysicsOwnershipTests`(실제 Lucia): motion6 재생 중 팔·프릴·머리카락이 키한 범위의 90% 이상 도달 / 재생 중 해당 출력 가중치 0 / 종료+1.2초 뒤 100 복귀 / 물리 출력을 키하지 않은 클립은 내내 100 / Unbind가 원래 가중치 복원.
- EditMode 전체·배치 빌드.

## 6. 사용자 실측(대기)

1. 루시아 대기 중 motion6(팔 벌리기)·motion4(팔 들기)·motion7에서 팔이 키한 대로 올라가는가.
2. 모션이 끝난 뒤 1초 안에 머리카락·치마가 시선 추종에 다시 반응하는가(굳지 않는가).
3. 설정창 열기(정지) 직후 팔·치마가 튀지 않고 부드럽게 돌아오는가.
4. 생성 모션(oma_idle_*)만 도는 동안 머리카락 물리가 종전과 같은가.
