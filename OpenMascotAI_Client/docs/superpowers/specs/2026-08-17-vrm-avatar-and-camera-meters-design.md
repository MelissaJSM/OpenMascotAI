# 3D(VRM) 아바타 지원 + 카메라 미터 단위 통일 설계

- 작성일: 2026-08-17
- 대상: Unity 클라이언트 (`Assets/Scripts/ProjectLucia`), Unity 6000.3.5f2, Built-in 렌더 파이프라인
- 브랜치: `emotion-images`를 `master`에 병합한 뒤 `camera-meters`(1단계) → master → `vrm-avatar`(2단계) 순으로 새 브랜치
- 선행 스펙: `2026-08-15-live2d-character-swap-design.md`(캐릭터 라이브러리·매니페스트·로더·모션 엔진·설정 UI), `2026-08-16-character-emotion-images-design.md`, `2026-08-14-settings-system-rebuild-design.md`

## 0. 요약

Live2D 런타임 교체 시스템 위에 **VRM 3D 아바타**를 같은 라이브러리·같은 UI로 얹는다. 그 전에 Live2D 시절부터 남아 있던 **스케일 1000 / 카메라 z=-2000** 부채를 미터 단위로 정리한다.

| 항목 | 결정 |
|---|---|
| 지원 포맷 | **VRM만**(0.x + 1.0). GLB/FBX/PMX 없음 |
| 공존 방식 | Live2D·VRM 캐릭터가 같은 `Characters/` 라이브러리에 나란히. **활성 캐릭터는 한 번에 하나**(동시 표시 없음) |
| 진행 순서 | **1단계 카메라 정리**(VRM 코드 0줄, Live2D 픽셀 결과 불변) → **2단계 VRM** |
| 세계 단위 | 미터. 카메라 z=-2, FOV 60 유지. Live2D BaseScale 1000→1. settings 스키마 v3(위치 ÷1000) |
| 3D 모션 | 앱 동봉 기본 `.vrma` 세트(사용자가 나중에 넣음) + 절차적 레이어(안식 자세·호흡·체중 이동·깜빡임·시선). 캐릭터 폴더 `.vrma`가 있으면 우선 |
| 기본 3D 캐릭터 | **없음**. 기본은 Lucia(Live2D). 3D는 사용자가 `.vrm` 가져와야 나타남 |
| 3D 터치 | Humanoid 본 기반 자동 캡슐 콜라이더 6그룹(Head/Body/LeftArm/RightArm/LeftLeg/RightLeg) |
| UI | 설정 Live2D 탭 → **"캐릭터" 탭** 하나에 통합. [2D]/[3D] 배지, 가져오기 필터 확장, 매핑 패널 내용만 타입별. 3D 전용 슬라이더 3개(조명 밝기·상하 시야각·좌우 회전) |
| 테스트 자산 | `CharacterPacks/RadDoll/RadDollV3_VRM.vrm`(VRM 0.0, 재배포 금지 라이선스) — **개발 중 검토 전용, 리포 커밋·앱 동봉 금지, 배포 전 삭제** |

## 1. 배경(실측)

### 1.1 현재 카메라·스케일
- Main Camera: 원근, FOV 60, position z=-2000 → z=0 평면의 화면 높이 ≈ 2·2000·tan30° ≈ 2309 월드 단위.
- `CharacterLoader.ReferenceCanvasHeightUnits = 1414.465f`(= 멜리사3 캔버스 1.414465 × 구 씬 루트 스케일 1000) → 멜리사3 `BaseScale 1000`, 다른 Live2D 캐릭터는 같은 화면 높이로 정규화. 루트 `localScale=(BaseScale,BaseScale,BaseScale)`.
- 캐릭터별 저장 상태(`AppSettings.characters.states[]`, 스키마 v2): `scaleFactor`(무단위 배수, 0=미설정), `hasPosition`, `posX/posY/posZ`(**월드 단위**).
- 하드코딩 깊이: `SaveController` 중앙 배치 `new Vector3(Screen.width/2, Screen.height/2, 2000f)`(L225). `Camera.main` 소비자: `SaveController`, `CharacterDragController`, `CharacterScaleController`, `CharacterScreenBoundsProvider`, `CubismLookTarget`, `SatelliteLayoutEngine`, `GraphicsPanelController`, `UiRuntimeBootstrap`, `GameManager`(시선 Center).
- 시선: `CubismLookController` Center = Main Camera Transform(모델 루트 금지 — 선행 스펙 §1.1 정정 참조). Cubism 물리는 모델 공간.
- 메모리에 "prefab 파일만 보면 scale 1로 오독" 함정으로 기록된 부채.

### 1.2 캐릭터 시스템(선행 스펙 요지)
- `Characters/<id>/` + `lucia.character.json`(schemaVersion 1: `type` 없음, `model3`, `expressions[4슬롯]`, `idleMotions/touchMotions`, `partGroups[{name, drawableIdPrefixes, motions}]`, 감정 이미지 슬롯…).
- `CharacterHost.Current`(`LoadedCharacter`) → `CharacterChanged`로 소비자 재바인드. `EmotialController`가 표정/모션 API. `MotionPlayer`(순수) + `CubismMotionDriver`.
- 설정 Live2D 탭: `CharacterCard`(선택·가져오기·삭제/기본 복원·폴더 열기·텍스처 품질·매핑 창), `EmotionImageCard`, `CharacterMappingPanel`(`MotionRow`·`PartGroupRow` 프리팹, "캐릭터에서 고르기").
- 가져오기는 비동기+진행 표시, 고르기/가져오기 중 터치 억제(`SuppressTouch`).

### 1.3 RadDoll 실측(테스트 자산)
- glTF 2, VRM 0.0(UniVRM-0.130.0 익스포트), 45MB, 메시 10·이미지 16·노드 269·버텍스 160,711, 애니메이션 0.
- 표정 프리셋 17: neutral, a/i/u/e/o, blink, joy/angry/sorrow/fun, lookup/lookdown/lookleft/lookright, blink_l/blink_r. Humanoid 본 29, SpringBone 5그룹·콜라이더 4, 재질 10 전부 `VRM/MToon`, LookAt=Bone.
- 메타: `licenseName Redistribution_Prohibited`, `allowedUser ExplicitlyLicensedPerson`.

### 1.4 VRM 생태계 판단
VRoid Studio·VRChat 변환·VSeeFace·Warudo·VMagicMirror·cluster가 VRM 표준. UniVRM(Unity 공식 구현)이 런타임 로더·Humanoid 본·표정 프리셋(happy/angry/sad/relaxed/surprised + aa/ih/ou/ee/oh + blink)·LookAt·SpringBone·VRMA(`.vrma`) 런타임 로드를 제공 → Live2D 시스템의 슬롯 개념과 1:1 대응. GLB는 표정·본 표준 없음, FBX는 런타임 임포터 없음, PMX는 비공식 → 제외.

## 2. 1단계 — 카메라 미터 단위 통일

### 2.1 변경
| 항목 | 전 | 후 |
|---|---|---|
| Main Camera z | -2000 | **-2** (FOV 60 유지 → 화면 높이 ≈ 2.31m) |
| 2026-08-18 재조정 | z=-2·FOV 60 | **z=-6.5488·FOV 20** — 3D 원근 완화, 가시 높이 2.3094m 유지로 2D 픽셀 불변 |
| near/far | 현재 값(계획 단계 실측) | 0.01 / 100(실측 후 조정) |
| `ReferenceCanvasHeightUnits` | 1414.465 | **1.414465** → 멜리사3 BaseScale 1 |
| 카메라 깊이 상수 | `2000f` 하드코딩 | `CameraRig.Distance`(= \|camera z\|) 단일 출처 |
| settings 스키마 | v2 | **v3**: `hasPosition`인 `CharacterState.posX/posY/posZ ÷ 1000`, 신규 `lightIntensity=1`, `cameraPitch=0` |

- 씬 수정은 베이커(`Tools/Lucia/…` 멱등·헤드리스 `-executeMethod`) 방식으로 코드에서 카메라 값을 세팅한다.
- `CameraRig`(MonoBehaviour, Main Camera에 부착 또는 GameManager 소유): `Distance` 상수·카메라 참조 단일 출처. `SaveController` 중앙 배치 등 깊이가 필요한 곳은 전부 이걸 읽는다.
- 계획 단계 필수 작업: `2000|1000|-2000|2309` 전수 grep + `Camera.main` 소비자 9곳 리뷰(월드 단위 상수가 숨어 있으면 `Distance` 비율로 환산 또는 화면 픽셀 기준으로 재정의).
- `scaleFactor`는 무단위 배수 → 무변화. `SatelliteLayoutEngine`은 화면 투영 기반이면 무변화(리뷰 항목).
- Cubism 물리·마스크·정렬·룩 파라미터(모델 로컬)는 스케일 무관 — 스모크로 확인.
- 스키마 승격은 멱등·1회(`schemaVersion` 필드 검사). 파일이 v3면 무변화.

### 2.2 완료 기준
- 구 빌드/신 빌드 스크린샷에서 멜리사3 픽셀 높이 동일(±1px).
- 스모크 7항목: 드래그·배율·위성 UI 위치·터치·시선·저장 위치 복원(v2 파일→v3 자동 승격)·설정 리셋.
- EditMode: 정규화 수식·v2→v3 마이그레이션(÷1000·멱등·`hasPosition=false` 무변화·신규 필드 기본값)·깊이 상수 참조.

## 3. 2단계 — VRM 아키텍처

### 3.1 패키지
- UniVRM UPM git URL 고정: `com.vrmc.gltf`(UniGLTF) + `com.vrmc.vrm`(VRM 1.0 API, 0.x 자동 마이그레이션 포함). 버전은 v0.130.0 계열로 핀, Unity 6 지원 여부는 계획 단계에서 실측해 최신 안정판으로 조정. `com.vrmc.univrm`(0.x 전용)은 넣지 않는다.
- Built-in RP `MToon10` 셰이더를 `Always Included Shaders`에 등록(빌드 누락 방지).
- 로드 API: `Vrm10.LoadPathAsync(path, canLoadVrm0X: true, …)`. 0.x 표정 프리셋(joy/sorrow/fun)은 마이그레이션이 happy/sad/relaxed로 바꾸므로 코드는 1.0 이름만 다룬다.

### 3.2 캐릭터 종류·가져오기
- 판별: 폴더에 `*.vrm` → `Vrm`, `*.model3.json` → `Live2D`. 둘 다 있으면 오류(가져오기 거부, 스캔 시 진단 표시·목록 제외).
- 가져오기: 파일 대화상자 필터 `*.model3.json;*.vrm`. `.vrm`이면 **그 파일 + 같은 폴더의 `*.vrma`만** `Characters/<파일명>/`로 복사(Live2D의 폴더 통째 복사와 다름). 기존 비동기 가져오기+진행 표시 경로 재사용.
- 매니페스트 **schemaVersion 2**:
  - `type: "Live2D" | "Vrm"` — 없으면 `Live2D`로 간주(기존 파일 호환).
  - VRM 필드: `vrm`(파일명), `expressions[{slot, key}]`(key = VRM 표정 키: 프리셋 이름 또는 커스텀 이름, "" = 없음), `idleMotions/touchMotions[.vrma 파일명]`, `partGroups[{name, bones[HumanBodyBones 이름], motions}]`. Live2D 필드는 그대로.
  - 감정 이미지 슬롯은 타입 무관 공용.
- 자동 매퍼 `CharacterAutoMapper.ForVrm(표정 키 목록, 폴더 파일 목록)`: 표정 `Happy→happy`, `Sad→sad`, `Angry→angry`, `Loading→""`; `.vrma` 파일명 `idle|wait|대기`→idle, `tap|touch|터치`→touch, 그 외 idle; 파츠 그룹 6개 고정(Head=head+neck, Body=hips+spine+chest+upperChest, LeftArm/RightArm=shoulder~hand, LeftLeg/RightLeg=upperLeg~foot), 그룹 모션 비움(터치 전체 랜덤 폴백).
- 캐릭터별 뷰 설정 `CharacterState.lightIntensity`(기본 1)·`cameraPitch`(기본 0, ±15°)는 1단계 v3 스키마에 함께 추가(마이그레이션 1회). `cameraYaw`(기본 0, ±45°)는 2026-08-18 기본값 필드로 추가(스키마 승격 없음).

### 3.3 호스트/드라이버 분리
`CharacterHost.Current`에 `Kind`(Live2D/Vrm)를 두고, 소비자가 Cubism 타입을 직접 만지는 곳을 인터페이스로 끊는다.

| 인터페이스 | 역할 | Live2D 구현 | VRM 구현 |
|---|---|---|---|
| `ICharacterBounds` | 화면 바운즈(위성 레이아웃·중앙 배치·스크린 바운즈) | 기존 드로어블 계산 | SkinnedMeshRenderer 합집합 AABB 투영 |
| `ICharacterHitTester` | `Raycast(screenPos) → 파츠 그룹명 \| null` | `CubismRaycaster` | 본 캡슐 콜라이더 `Physics.Raycast`(캐릭터 전용 레이어) |
| `ICharacterDriver` | 표정/모션/시선/립싱크 API(§4) | `Live2DDriver`(현 `EmotialController` 본체 이동) | `VrmDriver` |

- `EmotialController`는 얇은 파사드로 남겨 호출부(`ActionManager`·`ServerClient`·`SettingController`·`UiRuntimeBootstrap`) 시그니처 무변경. `CharacterChanged`에서 드라이버 교체.
- 드래그·배율은 Transform만 쓰므로 공용. VRM 루트 피벗은 발바닥 → 중앙 배치·배율 기준점·시야각 기울기 축은 바운즈 중심.
- BaseScale = 1(실측 키 그대로, 정규화 없음). 사용자 배율은 기존 `scaleFactor`.
- **로딩 비동기화**: `CharacterHost.Load`를 async로 통일(Live2D는 즉시 완료). 로드 중 상태 플래그로 터치·표정 요청 억제(선행 스펙 "로드 중 요청 무시, 마지막 감정 1회 재적용" 규칙 유지). 기동 시 현재 캐릭터가 VRM이면 로드 완료까지 캐릭터 없이 UI만 뜬다.
- **조명**: 3D 로드 시 호스트가 `Directional Light`(강도 = `lightIntensity`, 그림자 없음) + 앰비언트를 생성, 2D로 바뀌면 파괴. 씬 파일에는 조명 없음.
- **텍스처 품질**: 3D는 `Original` 고정(드롭다운 비활성).
- 파괴 시 UniVRM 인스턴스 `Dispose`(텍스처·메시·재질 누수 방지). 2D↔3D 왕복 스모크 항목.
- 실패(파손 파일·비VRM glb·마이그레이션 실패): 이전 캐릭터 유지 + `CharacterAlert` 팝업 + 진단.

## 4. VrmDriver — 표정·립싱크·깜빡임·시선·터치·모션

### 4.1 표정(감정 4슬롯)
- 한 번에 하나. 이전 감정 1→0·새 감정 0→1 **0.3초 페이드**. `Neutral`/빈 슬롯 → 전부 0.
- `overrideBlink/LookAt/Mouth`는 UniVRM 런타임에 위임(표정이 눈을 감으면 깜빡임 자동 억제).
- 매핑 패널 드롭다운은 프리셋 + 커스텀 전부 나열.

### 4.2 립싱크
`GameManager` AudioSource 출력 RMS(`GetOutputData`) → `aa` 가중치. Cubism `CubismAudioMouthInput` 의미론 계승(Gain 2, Smoothing 0.2). 모음 판별 없음.

### 4.3 깜빡임
절차적: 평균 2.5s·편차 2s(Cubism AutoEyeBlink 파라미터 계승) → `blink` 가중치(감기 0.06s·뜨기 0.1s).

### 4.4 시선
- 눈동자: VRM LookAt `SpecifiedTransform`, 타깃 = 기존 마우스 추적 GO(`CubismLookTarget` Transform, 월드 좌표).
- 머리·목 절차적 조준(Live2D `ParamAngleX/Y` 대응): Head 60%·Neck 25%·상체(Chest) 15%(2026-08-18: Live2D ParamBodyAngleX처럼 상체도 조금 따라가게), 요 ±30°·피치 ±20° 클램프, Damping 0.15. `character.lookTarget` 끄면 정면 복귀.
- 머리·눈 조준 입력은 화면 오프셋(머리→마우스, 화면 절반 = 최대각) — 카메라 거리/FOV 무관(2026-08-18, 카메라 6.5488m/FOV 20 전환에 맞춰 평면 점↔카메라 중간(LookMix) 방식 폐기).
- 업데이트 순서: `Vrm10Instance.UpdateType = None` → `LateUpdate`에서 [모션 포즈 → 절차적 레이어(안식 자세·호흡·체중 이동·머리 조준) → `Runtime.Process()`(표정·LookAt·SpringBone)].

### 4.5 터치
- 본 캡슐 콜라이더 자동 생성 6그룹(§3.2), 캐릭터 전용 레이어. 콜라이더 반지름은 본 길이 비례(계획 단계 상수).
- `PlayTouch(그룹명)` → 그룹 모션 랜덤 → 없으면 터치 전체 랜덤 → 그것도 없으면 **절차적 반응(머리 끄덕 0.4s)**.
- 매핑 패널 "캐릭터에서 고르기"·드래그 시작 판정도 같은 레이캐스트. `SuppressTouch` 규칙 유지.

### 4.6 모션
- `.vrma` 로드: UniVRM `Vrm10AnimationImporter` → Humanoid 포즈 → 인스턴스 `ControlRig` 리타깃.
- `VrmMotionPlayer`: Live2D `MotionPlayer`와 **같은 우선순위/큐/페이드 의미론**(Idle<Touch<Force, 선점 시 페이드아웃 단축, 루프, 큐 소진 이벤트). 스케줄링 코어가 커브 타입과 분리돼 있으면 재사용, 아니면 공통 코어로 추출(계획 단계 판단). 포즈 블렌딩은 본 로컬 회전 slerp + 힙 위치 lerp.
- 소스 우선순위: 캐릭터 폴더 `.vrma`(매니페스트) → 없으면 **앱 동봉 기본 세트**. 기본 세트 위치(2026-08-18 정정): `CharacterPacks/DefaultVrma/{idle,touch}/` — 에디터는 `<프로젝트>/CharacterPacks`, 빌드는 포스트빌드가 복사한 exe 옆 `CharacterPacks/`(기존 규칙 재사용; `Characters/` 밖이라 캐릭터로 오스캔되지 않음). **포스트빌드는 허용 목록(`Lucia`·`DefaultVrma`)만 복사**해 RadDoll 등 테스트 자산이 동봉되지 않는다. 비어 있어도 동작(절차적만). 진짜 모션은 사람 작업이지만, 자리 채움용 절차적 테스트 VRMA(idle sway·touch wave/bow)를 `Tools/Lucia/Dev/Generate Test VRMA`로 생성할 수 있다(2B).
- 절차적 idle 레이어(항상, 모션 위에 가산): 안식 자세(T포즈→A포즈 팔 내림 기본 회전), 호흡(가슴 ±1°·힙 상하 5mm, 0.25Hz), 체중 이동(힙 요/롤 저주파 노이즈). `character.idleMotion`·`idleRandomMin/Max/Fixed`는 `.vrma` idle 큐 타이머에만 관여.

### 4.7 3D 슬라이더 3개(조명 밝기·상하 시야각 ±15°·좌우 회전 ±45°)
- 조명 밝기: Directional Light 강도 0.2~2.0.
- 좌우 회전(`cameraYaw`): 틸트 피벗 Y축 ±45°. 좌우 회전은 빌보드(항상 시청자 정면 — 몸을 매 프레임 카메라 쪽으로 요 회전, `VrmDriver.YawToward`) 위 오프셋(2026-08-18 재결정: 원근 완화 후에도 화면 끝 옆면 노출을 없애기 위해 복원).
- 시야각: **캐릭터 루트를 바운즈 중심 기준 X축 ±15° 기울이기**(카메라 무변경 — 카메라를 실제로 회전시키면 드래그·저장·바운즈 수학이 전부 피치 보정을 타야 함). 필요 시 후속으로 진짜 카메라 오빗으로 승격.
- 셋 다 `CharacterState`에 캐릭터별 저장, 즉시 반영·즉시 저장, `ResetToDefaults` 대상.

## 5. UI 통합(설정창 "캐릭터" 탭)
- 탭 라벨 Live2D → **캐릭터**(베이커 재실행, 씬 GO 구조 유지).
- 캐릭터 카드(구현 2026-08-18): 캐릭터 드롭다운 라벨에 `[2D] `/`[3D] ` 접두사(목록은 행이 아니라 드롭다운), 가져오기 필터 확장, 텍스처 품질은 3D 선택 시 비활성, 3D일 때만 보이는 **조명 밝기·상하 회전·좌우 회전** 스크롤바 행 3개(2A에서 선행, 즉시 반영·0.5s 디바운스 저장). 삭제/기본 복원/폴더 열기/매핑 창은 공용.
- 매핑 패널(구현 2026-08-18): 같은 창. 표정 4슬롯 드롭다운은 3D에서 VRM 표정 키(프리셋 6개 한글 힌트 → 커스텀, 절차 키 제외), 고르면 3초 미리보기(`SetEmotionKey`→`ClearEmotion`). `MotionRow`는 3D에서 `.vrma` 목록(▶ 미리보기). `PartGroupRow`는 3D에서 접두사 입력칸이 **본 그룹 토큰 입력**(쉼표, 정규화·검증)으로 바뀌고 "캐릭터에서 고르기"는 클릭한 본 그룹 토큰을 토글. 진단은 로더 문구("VRM 표정 N·Humanoid 본 N·SpringBone N그룹·키", "VRMA 폴더 N·기본 idle/touch N").
- 감정 이미지 카드: 무변경. `character.*` 토글 공용.
- 로딩 표시: 3D 로드 중 카드 busy(버튼·드롭다운 비활성, 상태줄 로딩 문구). 실패 시 이전 캐릭터 유지 + 알림. 부팅 실패 알림은 비동기 로드가 끝난 뒤에만(2A 수리).

## 6. 테스트·검증

### 6.1 EditMode(`ProjectLucia.Characters.Tests` 확장, 순수 C#)
- 1단계: §2.2.
- 2단계: 매니페스트 v2 직렬화·`type` 부재→Live2D·타입 충돌 거부; VRM 자동 매퍼(프리셋 4슬롯·커스텀·`.vrma` 휴리스틱·기본 세트 폴백·본 그룹 6개); `VrmMotionPlayer` 우선순위/페이드/루프(Live2D 테스트 세트 미러); 표정 페이드 곡선; 깜빡임/조준 클램프 수식; 본 그룹→콜라이더 파라미터; 가져오기 복사 규칙(.vrm+.vrma만).
- UniVRM 실로드 조건부 테스트 1개: `CharacterPacks/RadDoll` 존재 시 로드→표정 키 17·본 29·Dispose 무누수, 없으면 Ignore.

### 6.2 수동 스모크(사람)
- 1단계 7항목(§2.2).
- 2단계: RadDoll 가져오기→[3D] 배지→교체(2D↔3D 왕복 5회, 메모리 증가 없음)→감정 4종·립싱크·깜빡임·시선→터치 6그룹→드래그/배율/저장 복원→슬라이더 3개→매핑 편집→삭제→기동 시 3D 자동 로드→배포 전 `CharacterPacks/RadDoll` 삭제 확인.

## 7. 리스크
- UniVRM Unity 6 호환·UPM git URL 해석(네트워크·git 필요) — 계획 단계에서 실측, 안 되면 `.unitypackage` 임포트로 폴백.
- Built-in RP MToon10 셰이더 빌드 포함 여부.
- VRM 0.x→1.0 마이그레이션 표정 이름·SpringBone 변환 품질.
- `Vrm10Instance` 수동 업데이트 순서(표정·LookAt·SpringBone)와 절차적 레이어 충돌.
- 45MB 로드 시간(1~2초)·메모리, 반복 교체 누수.
- 시야각을 루트 기울기로 구현하는 근사(원근 왜곡은 없음, "약간 위/아래에서 보기" 체감만).
- RadDoll 라이선스: 재배포 금지 → 커밋·동봉 금지, 배포 전 삭제. 포스트빌드 허용 목록으로 동봉은 코드상 차단됨(2B).

## 8. 범위 밖(YAGNI)
- 동시 다중 캐릭터 표시, GLB/FBX/PMX, VRM 텍스처 축소 옵션, 모음 판별 립싱크, 그림자, 진짜 카메라 오빗, VRM 메타 라이선스 UI 표시, 기본 3D 캐릭터 동봉.
