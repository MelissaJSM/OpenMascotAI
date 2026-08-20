# VRM 기본 모션 확충 · 부드러움 개선 설계

- 작성일: 2026-08-19
- 대상: Unity 클라이언트 (`Assets/Scripts/ProjectLucia`), Unity 6000.3.5f2
- 선행 스펙: `2026-08-17-vrm-avatar-and-camera-meters-design.md`(VRM 아바타·모션 엔진·본 그룹), `2026-08-15-live2d-character-swap-design.md`(캐릭터 매니페스트·모션 우선순위)
- 계기: 사용자 피드백 — "기본 제공 모션이 너무 적고, 무엇보다 각진 듯이 딱딱하다"

## 0. 요약

VRM 기본 모션 세트를 **4개 → 약 47개**로 늘리고, 절차적 생성기를 스플라인·팔로우스루·전신 본 기반으로 재작성해 각짐을 제거한다. 대기 풀은 **감정별**로, 터치 풀은 **부위별**로 나눈다. 클립 수를 늘리는 것과 별개로, 재생 쪽에 변주 레이어를 얹어 반복감과 정지 느낌을 없앤다.

| 항목 | 결정 |
|---|---|
| 대상 | **VRM(.vrma)만**. Live2D 모션은 캐릭터별 자산이라 앱이 공통 공급할 수 없어 범위 밖 |
| 제작 방식 | **절차적 생성(A) + 런타임 변주(C)**. 외부 모션캡처 자산(Mixamo 등, B)은 공개 리포 재배포 라이선스 리스크로 **채택하지 않음** |
| 분류 | `idle/<감정>`, `touch/<부위>`, `react/<감정>` 3계층 |
| 감정 | `neutral / happy / sad / angry / loading` — 기존 `EmotialController.EmotionToSlot` 접기 규칙 그대로 |
| 부위 | `head / body / arm / leg / general` — 기존 `VrmBoneGroups` 6그룹에서 좌우를 접음 |
| 감정 동작 | 전환 순간 `react` 1회 + 그 뒤 대기 풀 자체가 해당 감정으로 교체 |
| 좌우 | 클립을 좌우로 만들지 **않고** 런타임 미러링으로 처리 |
| 하위 호환 | 하위 폴더 밖 직속 `.vrma`는 `neutral`/`general`로 취급 — 기존 4개와 사용자 파일이 그대로 동작 |
| 검증 | 에디터 프리뷰 도구를 **카탈로그보다 먼저** 만들고, 그룹 단위로 보여주며 조정 |

## 1. 배경(실측)

### 1.1 현재 기본 세트

`CharacterPacks/DefaultVrma/`에 4개뿐이다. 전부 `Assets/Scripts/ProjectLucia/Editor/VrmaTestGenerator.cs`(221줄)가 만든 절차적 테스트 클립이며, git 미추적 생성물이다.

| 파일 | 길이 | 내용 |
|---|---|---|
| `idle/sway.vrma` | 4.0s | 골반 요 ±10°·롤 ±4°, 척추 피치 ±3°, 가슴 요 ∓6°, 머리 요 ±12°, 팔 ±8° |
| `idle/stretch.vrma` | 3.0s | 팔 머리 위로, 머리 뒤로 15°, 척추 뒤로 8° |
| `touch/wave.vrma` | 1.6s | 오른팔 올림 → 4Hz ±25° 흔들기 → 내림 |
| `touch/bow.vrma` | 1.4s | 척추 30°·가슴 15°·머리 9° 숙임 |

VRM 캐릭터(`RadDoll`)는 자기 `.vrma`가 0개라 **전적으로 이 4개에 의존**한다.

### 1.2 각짐의 원인 (코드 근거)

| 원인 | 근거 |
|---|---|
| 움직이는 본이 6~7개뿐 | `PoseSway`/`PoseStretch`가 건드리는 본이 Hips·Spine·Chest·Head·양 UpperArm뿐. 손목·손가락·무릎·발목·어깨 전부 identity |
| 부위별 시간차(팔로우스루) 0 | 모든 본이 같은 `t`의 같은 위상을 씀 → 온몸이 동시에 출발·정지 |
| 직선 보간 | `Mathf.Lerp` + 사인파 1개. 키프레임 사이가 곡선이 아님 |
| 30fps 균등 샘플 | `const float Fps = 30f` |
| 체중 이동 없음 | 힙 위치가 고정. 지지발 개념이 없어 공중에 뜬 느낌 |

과거 실측 기록: sway 진폭을 처음 ±2°/±1.5°/±4°로 잡았을 때 "실모델에서 거의 안 보인다"는 피드백을 받고 현재 값으로 올렸다(2026-08-18). **절차적 모션은 눈으로 보기 전에는 적정 진폭을 알 수 없다**는 것이 이미 확인된 사실이다.

### 1.3 이미 존재하는 것 (새로 만들면 안 됨)

설계 중 두 번 중복 제작을 할 뻔했다. 기록해 둔다.

- **`BreathingLayer.cs`** — 절차적 호흡·체중 이동이 이미 매 프레임 돈다(`VrmDriver.ApplyBreathing`). 가슴 피치 ±1°(0.25Hz), 힙 상하 5mm, 저주파 sway 요 ±1.5°/롤 ±1°(0.07Hz). → **신규 제작이 아니라 튜닝 대상**. 그리고 ±1°는 §1.2의 "±2°는 안 보인다" 실측과 같은 규모라 현재도 거의 안 보일 가능성이 높다.
- **`VrmBoneGroups.cs`** — 본→부위 분류표가 `Head/Body/LeftArm/RightArm/LeftLeg/RightLeg` 6그룹으로 이미 있고, 히트 콜라이더 스펙까지 공유한다. → **재사용**. 폴더 부위로 접는 매핑만 추가.

### 1.4 재생 배선은 이미 완성

`EmotialController.PlayTouch(partId)`와 `RandomIdleMotion()`이 `VrmMotionSet.DefaultTouch`/`DefaultIdle`을 폴백으로 쓰고, `VrmMotionSet.LoadDefaults`는 **폴더를 스캔**한다(`Directory.GetFiles(dir, "*.vrma")`). 즉 파일을 넣기만 하면 후보에 들어간다. 다만 현재는 부위·감정 구분 없이 한 풀에서 랜덤이다(`Pick(vgroup.motions, null, Rand)` — 기본 세트에 `defaults`로 null을 넘긴다).

## 2. 폴더 구조와 데이터 구조

### 2.1 폴더

```
CharacterPacks/DefaultVrma/
  idle/    neutral/ happy/ sad/ angry/ loading/
  touch/   head/ body/ arm/ leg/ general/
  react/   happy/ sad/ angry/ loading/
```

**하위 폴더 밖 직속 `.vrma`는 `idle/` → `neutral`, `touch/` → `general`로 취급**한다. 기존 4개 파일과 사용자가 직접 넣은 파일이 마이그레이션 없이 계속 동작한다.

`CharacterPaths`에 `DefaultVrmaReactDir(packRoot)`를 추가하고, 기존 `DefaultVrmaIdleDir`/`DefaultVrmaTouchDir`는 유지한다(하위 폴더는 로더가 순회).

### 2.2 `VrmMotionSet` 확장

기존 필드 `DefaultIdle`/`DefaultTouch`는 **전체 평탄 목록으로 유지**한다(기존 호출부·테스트 무손상, 최종 폴백으로도 쓰임). 그 위에 분류 사전을 얹는다.

```csharp
public readonly Dictionary<string, List<IVrmMotionClip>> DefaultIdleByMood;   // neutral/happy/sad/angry/loading
public readonly Dictionary<string, List<IVrmMotionClip>> DefaultTouchByPart;  // head/body/arm/leg/general
public readonly Dictionary<string, List<IVrmMotionClip>> DefaultReactByMood;
```

`LoadDefaults`는 하위 폴더를 순회하며 사전과 평탄 목록에 동시에 넣는다. 알 수 없는 이름의 하위 폴더는 무시하고 진단에 남긴다(오타를 조용히 삼키지 않기 위해).

## 3. 선택 폴백 체인

| 상황 | 순서 |
|---|---|
| 대기 | 매니페스트 `idleMotions` → `DefaultIdleByMood[현재 감정]` → `DefaultIdleByMood["neutral"]` → `DefaultIdle`(전체) |
| 터치 | 매니페스트 파츠 그룹 `motions` → `DefaultTouchByPart[부위]` → `DefaultTouchByPart["general"]` → `DefaultTouch`(전체) → `PlayTouchReaction()`(끄덕, 현행) |
| 감정 전환 | `DefaultReactByMood[감정]` → 없으면 **재생하지 않음**(표정만 바뀜) |

빈 폴더가 있어도 항상 위로 흘러 폴백되므로 클립을 단계적으로 채워도 언제나 동작한다.

부위 접기: `VrmBoneGroups.GroupOf(bone)` → `Head`→`head`, `Body`→`body`, `LeftArm`/`RightArm`→`arm`, `LeftLeg`/`RightLeg`→`leg`, `null`→`general`. 매니페스트 `partGroups`는 여전히 우선하므로 캐릭터 제작자가 덮어쓸 수 있다.

> 참고: VRM은 클릭 레이캐스트가 **본**으로 해석되고 얼굴 전용 본이 없어, 얼굴 클릭은 `Head`로 잡힌다. 따라서 "얼굴"은 별도 부위가 아니라 `head`에 포함된다.

## 4. 생성기 재설계

`VrmaTestGenerator`(포즈 함수 1개 = 클립 1개)를 **저작 라이브러리 + 클립 정의**로 분리한다. 지금 구조로 클립을 늘리면 사인파 조립 코드가 47벌 복제된다.

- `Editor/Vrma/VrmaBuilder.cs` — 키프레임·보간·지연·노이즈·내보내기
- `Editor/Vrma/Pose.cs` — 본 30개+를 이름으로 지정하는 포즈 빌더(`p.Head(yaw, pitch, roll)`, `p.LeftHand(...)`, 손가락 묶음 등)
- `Editor/Vrma/DefaultMotionCatalog.cs` — 클립 정의 목록(§5)
- `Editor/Vrma/VrmaPreviewWindow.cs` — 실제 VRM에 물려 재생하는 프리뷰(§9)

기존 `VrmaTestGenerator.cs`의 골격 구성(`BuildRig`/`ParentOf`)과 `VrmAnimationExporter` 내보내기 경로는 검증된 코드이므로 **`VrmaBuilder`로 옮겨 그대로 재사용**한다.

### 4.1 저작 API

```csharp
var b = new VrmaBuilder(length: 3.6f, fps: 60);
b.Key(0.0f, Pose.Rest);
b.Key(1.1f, p => p.Hips(yaw: 9, roll: 4).Chest(yaw: -6).Head(yaw: 12, pitch: -3));
b.Key(2.5f, p => p.Hips(yaw: -9, roll: -4).Chest(yaw: 6).Head(yaw: -12));
b.Key(3.6f, Pose.Rest);
b.Lag(Chest, 0.08f).Lag(Head, 0.15f).Lag(LeftHand, 0.22f);
b.Noise(amp: 0.7f, freq: 0.35f, seed: 11);
b.Write(path);
```

### 4.2 각짐 대응표

| §1.2 원인 | 대응 |
|---|---|
| 직선 보간 | 키 사이 **Catmull-Rom 스플라인**. 각도 성분은 unwrap 후 보간해 랩어라운드·짐벌 회피(사용 각도가 작아 오일러 보간으로 충분, 큰 회전이 필요한 클립은 키를 더 촘촘히) |
| 동시 출발·정지 | `Lag(bone, sec)` — 본별로 시간축을 `t − lag`에서 샘플. 클립 시작 전 구간은 첫 키로 클램프 |
| 본 6~7개 | `Pose`가 손목·손가락·무릎·발목·어깨 포함 30개+ 지원 |
| 주기적 반복 | `Noise(amp, freq, seed)` — Perlin 기반 미세 오프셋. **seed 고정 = 결정적**(테스트 가능) |
| 30fps | 60fps |
| 체중 이동 없음 | `Pose`가 힙 위치(수평 오프셋)를 지원. 지지발 쪽으로 골반을 옮기고 반대쪽 무릎을 살짝 굽힘 |

### 4.3 유지해야 할 계약

**모든 클립은 안식 자세에서 시작하고 안식 자세로 끝난다.** 비루프 모션이 끝날 때 `VrmMotionScheduler`가 마지막 `FadeOutTime` 동안 안식 자세로 페이드아웃하는 현행 규약(2026-08-18)이 이걸 전제한다. 어기면 클립 끝에서 자세가 튄다. §8의 테스트로 강제한다.

## 5. 클립 카탈로그 (약 47개)

| 그룹 | 개수 | 내용 |
|---|---|---|
| `idle/neutral` | 6 | 체중 이동, 둘러보기, 목 스트레칭, 머리 정리, 하품, 기지개 |
| `idle/happy` | 4 | 가벼운 스텝, 몸 흔들기, 팔 뒤로 깍지, 콧노래 끄덕 |
| `idle/sad` | 4 | 어깨 처짐, 고개 숙임, 한숨, 팔로 몸 감싸기 |
| `idle/angry` | 4 | 팔짱, 발 구르기, 홱 돌아보기, 씩씩거림 |
| `idle/loading` | 3 | 갸웃, 턱 만지기, 손가락 톡톡 |
| `touch/head` | 4 | 눈 감고 기대기, 움찔, 쓰다듬 받기, 부끄러워 고개 돌리기 |
| `touch/body` | 4 | 간지러워 몸 비틀기, 뒤로 물러서기, 웃으며 손사래, 놀람 |
| `touch/arm` | 4 | 팔 빼기, 손 잡기, 손 흔들기, 팔 들어 보이기 |
| `touch/leg` | 3 | 다리 접기, 폴짝, 아래 내려다보기 |
| `touch/general` | 4 | 인사, 손 흔들기, 끄덕임, 고개 갸웃 |
| `react/happy` | 2 | 폴짝, 두 손 모으기 |
| `react/sad` | 2 | 고개 떨구기, 어깨 늘어뜨리기 |
| `react/angry` | 2 | 팔짱 끼며 홱, 발 구르기 |
| `react/loading` | 1 | 생각하는 자세로 전환 |

기존 4개(`sway`/`stretch`/`wave`/`bow`)는 `idle/neutral`·`touch/general`로 흡수하되, 새 생성기로 다시 만든다.

## 6. 런타임 변주 레이어

클립 수와 별개로 재생 쪽에서 반복감·정지 느낌을 없앤다. 위에서부터 비용 대비 효과 순이다.

| 항목 | 내용 | 변경 위치 |
|---|---|---|
| **직전 클립 제외** | `Pick`에서 방금 튼 클립을 후보에서 제외. 후보가 1개뿐이면 그대로 사용 | `VrmMotionSet.Pick` |
| **호흡 강화** | 진폭 상향(실모델 확인 후 확정) + 사인 1개를 **들숨 빠르고 날숨 느린 비대칭 곡선**으로 교체. 모션 재생 중에는 모션 weight에 반비례해 감쇠(이중 흔들림 방지) | `BreathingLayer`, `VrmDriver.ApplyBreathing` |
| **속도 랜덤화** | 재생 시 `speed`를 0.92~1.08에서 뽑음(파라미터는 이미 존재) | `EmotialController` |
| **진폭 랜덤화** | 레이어 weight에 0.85~1.0 배율. weight를 낮추면 안식 자세와 블렌딩되어 동작이 작아진다 | `VrmMotionScheduler` |
| **좌우 미러링** | 샘플 시 좌↔우 본 스왑 + 요/롤 부호 반전. `arm`/`leg` 터치는 만진 쪽에 맞춰 자동 선택 | `VrmaClip` — **마지막 단계** |

## 7. 배선 변경 (`EmotialController`)

1. **현재 감정 상태 보유** — `UpdateLive2DExpression(emotion)`에서 접힌 슬롯을 필드로 저장. 슬롯 없음(`Idle`/`Neutral`)은 `neutral`.
2. **전환 반응** — 슬롯이 **바뀌는 순간**에만 `react` 풀에서 1회 재생. 같은 감정이 연속으로 오면 재생하지 않는다.
   우선순위는 `Normal`(2). 실측한 현행 규칙에 따른 결과는 다음과 같다 — 터치는 `VrmDriver.PlayMotion`의 **기본값이 `Force`**(3)이고 `Force`는 우선순위 검사를 통과하므로 **터치가 감정 반응을 덮어쓴다**. 대기 모션은 `Idle`(1)이므로 감정 반응이 밀어낸다. 재생 중인 감정 반응은 다른 감정 반응으로 교체되지 않는다(`CurrentPriority >= p`에서 거부).
3. **대기 풀 선택** — `RandomIdleMotion()`이 §3 체인으로 현재 감정 풀에서 뽑는다.
4. **부위 접기** — `PlayTouch(partId)`가 `VrmBoneGroups.GroupOf`로 폴더 부위를 정하고 §3 체인을 탄다.

Live2D 경로는 건드리지 않는다(현재도 `Kind == Vrm`에서 조기 반환하는 구조 유지).

## 8. 테스트 (EditMode)

- **`VrmaBuilder`** — 스플라인 연속성(키 지점에서 값 일치, 구간 경계에서 속도 급변 없음), `Lag` 시간축(지연된 본이 지연 시간만큼 뒤처짐), `Noise` 시드 결정성(같은 seed → 같은 결과), 60fps 프레임 수
- **카탈로그 전 클립** — 첫/끝 프레임이 안식 자세와 ±0.5° 이내(§4.3 계약), 본별 **최대 각속도 상한** 이내(§9 스프링본 대응)
- **`VrmMotionSet`** — 감정·부위 하위 폴더 로드, 직속 파일이 `neutral`/`general`로, 알 수 없는 폴더는 무시하고 진단 기록
- **폴백 체인** — §3 표의 각 단계가 순서대로 발동
- **`Pick`** — 직전 클립 제외, 후보 1개일 때 예외 동작
- **미러링** — 좌우 스왑 2회 = 원본(왕복 항등)

## 9. 리스크와 대응

| 리스크 | 대응 |
|---|---|
| **로드 성능** — `LoadDefaults`는 `VrmaClip.LoadSync` 동기 로드. 4개 → 47개면 캐릭터 로드가 10배 이상 느려질 수 있다 | **먼저 측정**한다. 임계를 넘으면 지연 로드(처음 뽑힐 때 로드, 그 사이엔 폴백)로 전환 |
| **스프링본 튐** — 팔 들기·폴짝 등 큰 동작에서 머리카락·꼬리가 튄다 | 클립별 최대 각속도 상한을 §8 테스트로 사전 차단. 필요 시 `ResetSpringBones()` 호출 지점 검토 |
| ~~**고정 바운즈 컬링**~~ — **해당 없음(2026-08-19 코드 확인)**. `VrmCharacterLoader.cs:85`가 `gltf.EnableUpdateWhenOffscreen()`을 호출해 스킨 메시 바운즈가 매 프레임 재계산된다. `:90-91`의 바운즈 캡처는 컬링 볼륨이 아니라 키·중심 계산용 1회 측정이다 | 조치 불필요 |
| **품질을 눈으로 봐야 안다**(§1.2 실측) | `VrmaPreviewWindow`를 **카탈로그보다 먼저** 만든다. 47개를 한 번에 쏟지 않고 **그룹 단위로 만들어 확인·조정**하는 사이클을 돈다. 첫 배치가 최종이 될 것으로 기대하지 않는다 |
| **`DefaultVrma`는 git 미추적 생성물** | 47개도 동일하게 생성물이므로 `DefaultMotionCatalog` 코드가 유일한 출처다. 배포 복사는 **확인 완료(2026-08-19)** — `CharacterPackPostBuild`가 쓰는 `CharacterLibrary.CopyTree`(`CharacterLibrary.cs:378-389`)가 하위 폴더를 재귀 복사하므로 새 3계층 구조도 그대로 동봉된다 |

## 10. 단계 구분

| 단계 | 내용 | 이 단계만으로 동작하는가 |
|---|---|---|
| 1 | `VrmaBuilder`·`Pose`·프리뷰 창. 기존 4개를 새 생성기로 재생성해 동등 이상 확인 | 예 — 클립 수 그대로, 부드러움만 개선 |
| 2 | 폴더 구조·`VrmMotionSet` 확장·폴백 체인·배선(§2·3·7) | 예 — 폴더가 비어도 직속 파일로 폴백 |
| 3 | 카탈로그 생산(§5). **그룹 단위로 확인·조정** | 예 — 그룹별로 채워지는 대로 반영 |
| 4 | 런타임 변주 레이어(§6). 미러링은 이 단계 마지막 | 예 |
| 5 | 로드 성능 측정 → 필요 시 지연 로드(§9) | 예 |

각 단계는 앞 단계만 완료된 상태에서도 앱이 정상 동작한다.

## 11. 범위 밖

- Live2D(`.motion3.json`) 모션 — 캐릭터별 자산이라 앱이 공통 공급 불가
- 외부 모션캡처 자산 도입 — 공개 리포 재배포 라이선스 리스크
- 립싱크·시선·깜빡임 — 이미 별도 레이어로 존재(`LipSyncLevel`, `HeadAim`, `BlinkTimer`)
- 매니페스트 스키마 변경 — 캐릭터가 제공하는 모션 목록 형식은 그대로
