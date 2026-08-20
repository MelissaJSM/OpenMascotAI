# Live2D 캐릭터 교체 시스템 설계 (빌드 내 런타임 교체)

- 작성일: 2026-08-15
- 대상: Unity 클라이언트 (`Assets/Scripts/ProjectLucia`), Cubism SDK for Unity 5-r.3
- 브랜치: `ui-layout-rebuild`
- 선행 스펙: `2026-08-09-live2d-ui-rebuild-design.md`(§7 교체 시스템 전방 호환), `2026-08-14-settings-system-rebuild-design.md`

## 0. 요약

VTube Studio처럼 **빌드된 앱 안에서** Live2D 캐릭터를 가져오고 교체한다. 결정 사항:

| 항목 | 결정 |
|---|---|
| 가져오기 | `*.model3.json` 파일 선택 → 부모 폴더 전체를 앱 옆 `Characters/<이름>/`로 복사. `Characters/`에 수동 배치한 폴더도 기동 시 스캔 |
| 매핑 | 자동 배정(model3 항목 → 폴더 스캔 → 이름 휴리스틱) + 설정창 "캐릭터 매핑" 패널에서 수동 재지정. 파츠별 터치는 자동 + 그룹 편집 UI |
| 파이프라인 | **단일 런타임 파이프라인** — 기본 캐릭터(멜리사3)도 씬 prefab을 걷어내고 같은 로더로 기동 시 로드 |
| 캐릭터별 상태 | 위치·배율은 `settings.json`의 캐릭터별 항목, 매핑은 캐릭터 폴더의 `lucia.character.json` |
| 텍스처 | 기본 원본 무압축, 캐릭터별 옵션 `원본/BC3 압축/축소 4096/축소 2048` |
| 파라미터 배선 | 표준 ID 자동 + 진단 표시(수동 UI 없음, 매니페스트 필드로만 재정의 가능) |
| 모션 엔진 | 자체 평가기 — SDK `CubismMotionLayer` + `CubismFadeController` 의미론을 Playables 없이 1:1 재현 |

## 1. 배경과 제약

### 1.1 현재 상태(실측)
- 씬 `MainScene`의 `Live2D Character`(RectTransform, scale 1) 아래 prefab 인스턴스 `멜리사3`(root localScale 1). 카메라는 원근(FOV 60, z=-2000).
- prefab 컴포넌트: CubismModel/RenderController/MaskController(마스크 텍스처 `멜리사3MaskTexture` size 1024·subdivisions 3)/Physics/Pose/Expression/EyeBlink/Fade/Update/ParameterStore 등. 씬에서 손으로 추가: `CubismMotionController(LayerCount 1)`, `CubismLookController(BlendMode Override, Center=**Main Camera Transform**(fileID 963194228, localPosition (0,0,-2000) — 2026-08-15 스모크에서 '모델 루트' 오독 정정: SDK 수식 `Goal = root.InverseTransformPoint(target) − Center.localPosition`이라 Center가 모델 루트면 배치 좌표만큼 어긋나 시선이 극단 고정), Damping 0.15, Target=CubismLookTarget GO)`, `CubismMouthController(BlendMode Additive(1), MouthOpening 1)`, `CubismAudioMouthInput(AudioInput=GameManager AudioSource, SamplingQuality High(0), Gain 2, Smoothing 0.2)`, `CubismAutoEyeBlinkInput(Mean 2.5, MaximumDeviation 2, Timescale 20)`, `CubismHarmonicMotionController(BlendMode Override(0), ChannelTimescales [1])` **(2026-08-16 정정: enum은 Override=0/Additive=1/Multiply=2 — 씬 실측 숫자 입 1·호흡 0을 이름으로 잘못 옮겨 적었던 것을 바로잡음)**, `CubismRaycaster` + 전 드로어블 `CubismRaycastable`.
- 씬 렌더 오버라이드: `CubismRenderController` `_sortingMode 2`(BackToFrontOrder), 루트 `SortingOrder 22`.
- 룩 파라미터 10개(`CubismLookParameter`): `ParamAngleX(X,30)`, `ParamAngleY(Y,30)`, `ParamBodyAngleX(X,10)`, `ParamBodyAngleY(Y,10)`, `ParamBodyAngleZ(X,10)`, `ParamBodyAngleX2(X,10)`, `ParamBodyAngleX3(X,10)`, `ParamBodyAngleZ2(X,10)`, `ParamEyeBallX(X,1)`, `ParamEyeBallY(Y,1)`. 입: `ParamMouthOpenY`에 `CubismMouthParameter`(model3 Groups.LipSync는 빈 배열). 눈: model3 Groups.EyeBlink(`ParamEyeLOpen/ROpen`). 호흡: `CubismHarmonicMotionParameter` **없음**(컨트롤러만 있고 파라미터 미지정 = 현재 무동작).
- 표정 리스트(`Characters.expressionList.asset`) 순서: 0 해킹중(Loading) / 1 하트눈(Happy) / 2 경멸(Sad) / 3 빠직(Angry) / 4 talk(미사용). `Live2DList` enum(Idle=-1)이 인덱스.
- `EmotialController` 인스펙터: idle = motion1/2/3/7, touch = motion1/4/5/6. 기본 우선순위 Force, `defaultLoop=false`. 모션 9종 전부 `Loop:true`, `Meta`에 페이드 시간 없음(SDK 기본 1.0s), `Model` 타깃 커브 `Opacity`·`EyeBlink` 포함.
- `model3.json`에는 `Motions/Expressions/HitAreas` 항목이 **없다**(파일만 폴더에 존재).
- **현재 모션 값의 출처(코드 판독)**: 단일 모션 재생 중엔 Animator(Playables)가 클립 원값을 그대로 쓰고, 큐에 모션이 2개 이상이며 최신 모션이 페이드인 중일 때만 `CubismFadeController`가 `RestoreParameters()` 후 `.fade.asset`(motion3 커브 사본)을 가중 블렌딩한다. 매 프레임 `CubismModel`은 ParameterStore 저장값(실행 순서 150, 모션 직후·표정 직전)으로 파라미터 기준선을 복원한다.

### 1.2 SDK 제약
- `CubismModel3Json.LoadAtPath(path, loader).ToModel()`, `CubismExp3Json`/`CubismExpressionData.CreateInstance`, `CubismFadeMotionData.CreateInstance(motion3Json, ...)`은 런타임 사용 가능.
- **빌드에서 `CubismMotion3Json.ToAnimationClip()`은 `legacy=true` 클립을 만들고, legacy 클립은 Animator/Playables(`CubismMotionController`)로 재생 불가**(Live2D 공식 답변). 따라서 런타임 로드 모델의 모션은 자체 평가기로 재생한다.

## 2. 아키텍처

```
CharacterPacks/                  ← 동봉 원본(읽기 전용). 소스는 <프로젝트>/CharacterPacks/ (Assets 밖 —
  Lucia/                             Cubism 에디터 임포터의 자동 prefab/anim 생성을 피한다). 빌드 시
                                     IPostprocessBuildWithReport 훅이 exe 옆으로 복사. 에디터에선 실행 폴더=프로젝트 루트.
Characters/                      ← 실행 파일 옆(settings.json과 동일 규칙, 포터블). 런타임 작업 폴더.
  Lucia/                          ← 기본 캐릭터: 첫 기동 시 CharacterPacks/Lucia에서 복사
    멜리사3.model3.json, .moc3, .physics3.json, .cdi3.json, 멜리사3.8192/texture_00.png
    motion1..7.motion3.json, 돌아가기.motion3.json, 해킹중.motion3.json
    해킹중/하트눈/경멸/빠직/talk.exp3.json
    lucia.character.json          ← 매니페스트(§3)
  <가져온 캐릭터>/ ...
```

새 네임스페이스 `ProjectLucia.Characters`. Unity 비의존 부분은 별도 asmdef(`ProjectLucia.Characters`)로 분리해 EditMode 테스트.

| 단위 | 역할 | 의존 |
|---|---|---|
| `CharacterLibrary` | `Characters/` 스캔·가져오기(복사)·삭제·기본 캐릭터 보장/복원·목록. 폴더명 = 캐릭터 ID | 파일 시스템 |
| `CharacterManifest` | `lucia.character.json` 모델(§3), 로드/저장/검증 | JsonUtility |
| `CharacterAutoMapper` | model3.json + 폴더 스캔 → 초기 매니페스트(§3.2) | 순수 C# |
| `CharacterLoader` | 모델 생성·텍스처 품질·표정 리스트·모션 데이터·부가 컴포넌트 배선·크기 정규화(§4) | Cubism SDK |
| `MotionEngine` | `MotionClipData` + `MotionPlayer`(순수) + `CubismMotionDriver`(MonoBehaviour, `ICubismUpdatable`)(§5) | Cubism Core |
| `CharacterHost` (MonoBehaviour, GameManager GO) | 현재 캐릭터 소유. `Load(id)` → 새 모델 생성·기존 파괴 → `CharacterChanged` 발행(§6.3) | 위 전부 |
| `EmotialController` (개편) | 매니페스트 슬롯 기반 표정·모션 API(§5.4) | MotionEngine, ExpressionController |
| 설정 UI 캐릭터 블록·매핑 패널 | §6.2 | SettingsBindingInstaller 패턴 + 에디터 베이커 |

**소비자 리바인드**: `CharacterScreenBoundsProvider.Bind`, `CharacterHitService.Bind`, `CharacterDragController.Model`, `CharacterScaleController.Bind`, `SaveController`(위치 복원), `CubismLookTarget`, `ServerClient`(표정 직접 접근) → 전부 `CharacterHost.Current`를 읽고 `CharacterChanged`에서 재바인드. `GameManager.Live2DGameObject`는 `CharacterHost.Current?.Root` 프록시로 유지(호출부 최소 변경). `Live2DOriginalScale`은 로더의 `BaseScale`로 대체.

## 3. 매니페스트와 자동 매핑

### 3.1 `lucia.character.json`
JsonUtility 호환(public 필드·배열만). 파일 경로는 캐릭터 폴더 기준 상대 경로, 구분자 `/`.

```jsonc
{
  "schemaVersion": 1,
  "displayName": "멜리사3",
  "model3": "멜리사3.model3.json",
  "textureQuality": "Original",            // Original | CompressedBC3 | Down4096 | Down2048
  "expressions": [                         // 앱 감정 슬롯 4개 고정, file "" = 표정 없음
    { "slot": "Happy",   "file": "하트눈.exp3.json" },
    { "slot": "Sad",     "file": "경멸.exp3.json" },
    { "slot": "Angry",   "file": "빠직.exp3.json" },
    { "slot": "Loading", "file": "해킹중.exp3.json" }
  ],
  "idleMotions":  ["motion1.motion3.json", "motion2.motion3.json", "motion3.motion3.json", "motion7.motion3.json"],
  "touchMotions": ["motion1.motion3.json", "motion4.motion3.json", "motion5.motion3.json", "motion6.motion3.json"],
  "partGroups": [                          // 비면 전신 랜덤(구 CharacterProfile 의미 계승)
    { "name": "Head", "drawableIdPrefixes": ["HitAreaHead"], "motions": ["motion4.motion3.json"] }
  ],
  // 아래 3개는 선택 필드. 존재하면(빈 배열 포함) 자동 배선을 대체, 없으면 §4.3 자동 규칙.
  "lookParameters":     [ { "id": "ParamAngleX", "axis": "X", "factor": 30 } ],
  "mouthParameters":    [ "ParamMouthOpenY" ],
  "harmonicParameters": [ ]
}
```

- **선택 필드 존재 표기(구현 확정)**: JsonUtility는 "필드 없음"을 표현하지 못하므로 `hasLookParameters`/`hasMouthParameters`/`hasHarmonicParameters` 불리언으로 존재를 표시한다. 수기 매니페스트가 플래그 없이 `"lookParameters": [...]`만 적어도 `FromJson`이 키 존재를 추론해 플래그를 세운다(빈 배열 = 명시적 '없음').
- 앱 감정 문자열 → 슬롯 매핑은 기존 `EmotionMap` 그대로 코드에 유지(Fear→Sad, Tender→Happy, Neutral/Idle→없음). `Live2DList` enum 삭제. 말풍선 이모지(`ThinkBalloonEnum`)는 캐릭터 무관 UI 자산이라 유지.
- 멜리사3 동봉 매니페스트는 자동 매핑 결과가 아니라 **현재 씬과 동일하게 수기 작성**: 위 표정 4·대기 1/2/3/7·터치 1/4/5/6·파츠 그룹 없음·`lookParameters` = §1.1의 10개 그대로·`mouthParameters: ["ParamMouthOpenY"]`·`harmonicParameters: []`(현재 호흡 무동작을 그대로 보존).
- 루프 옵션은 두지 않음(현재 `defaultLoop=false` 유지).

### 3.2 자동 매핑(`CharacterAutoMapper`) — 결정적 순수 함수
1. **후보 수집**: model3 `FileReferences.Expressions/Motions` 우선. 없거나 비면 폴더 재귀 스캔(`*.exp3.json`, `*.motion3.json`). 두 출처 합집합(경로 정규화 후 중복 제거).
2. **표정 슬롯**: 파일명(확장자 제거)과 model3 `Name`을 소문자화해 키워드 매칭. Happy: `happy|smile|joy|love|heart|기쁨|웃음|하트|행복`, Sad: `sad|cry|tear|슬픔|울|경멸|우울`, Angry: `angry|anger|mad|rage|화|분노|빠직`, Loading: `loading|think|wait|busy|hack|생각|로딩|해킹|대기`. 슬롯당 첫 매칭 1개, 한 파일은 한 슬롯에만(선점). 미매칭 슬롯은 `""`.
3. **대기 모션**: 그룹명 `Idle`(대소문자 무시) 목록 → 없으면 파일명 `idle|wait|breath|대기|기본` → 그것도 없으면 **전체 모션 파일**.
4. **터치 모션**: 그룹명 `Tap*|Touch*|Flick*|Pinch*` 합집합 → 없으면 파일명 `tap|touch|click|터치|반응` → 그것도 없으면 대기 목록과 동일.
5. **파츠 그룹**: `HitAreas[{Id,Name}]`가 있으면 Name당 그룹 1개(접두사 = 드로어블 Id), 모션 그룹 `Tap@<Name>`/`Tap<Name>`/`Touch<Name>`이 있으면 그 목록, 없으면 빈 목록(터치 전체 랜덤 폴백). HitAreas 없으면 빈 배열.
6. 모션 페이드 시간은 매니페스트에 넣지 않고 로드 시 motion3 `Meta`(없으면 1.0s)로 읽음.

- **다시 스캔**: 기존 매핑을 덮어쓰지 않고 새로 발견된 파일만 후보 목록에 추가. **자동 매핑으로 되돌리기**: 확인 후 매니페스트 재생성.
- **검증**: 참조 파일 부재 → 해당 항목만 제거 + 진단 기록(캐릭터 전체를 막지 않음). model3/moc3/텍스처 부재는 치명 → 로드 실패, 이전 캐릭터 유지. 매니페스트 손상(파싱 실패) → 자동 매핑으로 재생성 + 경고.

## 4. `CharacterLoader`

**입력** `CharacterEntry(id, dir, manifest)` → **출력** `LoadResult`: 성공 시 `LoadedCharacter { Root, Model(CubismModel), Expressions(CubismExpressionList), SlotToIndex, Motions(Dictionary<상대경로, MotionClipData>), Manifest, BaseScale, Diagnostics }`, 실패 시 사유 문자열. 예외는 내부에서 잡아 실패로 변환.

### 4.1 단계
1. **model3 파싱**: `CubismModel3Json.LoadAtPath(model3Path, FileLoader)`. `FileLoader(Type, path)`는 `byte[]`(moc3)·`string`(json)·`Texture2D`(png)를 파일 시스템에서 반환. moc3는 `CubismMoc.CreateFrom(bytes)`.
2. **텍스처**: `File.ReadAllBytes`(스레드 풀) → `Texture2D(2,2,RGBA32,mipChain:true).LoadImage(bytes)`(메인 스레드) → **알파 팽창**(`AlphaDilation.Dilate`, 깊이 16 BFS — Cubism 임포터가 강제하는 `alphaIsTransparency`의 런타임 대체; 없으면 투명 텍셀의 흰 RGB가 필터링에 섞여 흰 테두리 발생, 2026-08-15 스모크 실측) → 품질: `Down4096/2048`은 `Graphics.Blit`으로 축소(비율 유지·최대 변 기준) 후 새 텍스처로 복사, `CompressedBC3`는 `Compress(highQuality:true)`; 마지막 `Apply(updateMipmaps:true, makeNoLongerReadable:true)`. wrap Clamp, filter Trilinear, aniso 4. 텍스처 1장/프레임으로 분할(코루틴).
3. **`ToModel()`** 후처리:
   - `CubismFadeController`·`Animator` 제거(Playables 미사용). `CubismMotionController` 미부착.
   - `CubismRenderController`: `SortingMode=BackToFrontOrder`, `SortingOrder=22`, `Opacity 1`, 나머지 prefab 기본값. `CubismMaskController.MaskTexture` = 런타임 생성 `CubismMaskTexture(size 1024, subdivisions 3, renderTextureCount 0)`(캐릭터당 1개, 언로드 시 파괴).
   - **레이캐스트**: 전 드로어블에 `CubismRaycastable(Precision=BoundingBox)` + 루트 `CubismRaycaster` — `CharacterHitService.Bind`가 기존처럼 정밀 삼각형 판정을 얹음.
   - **표정**: `UseLegacyBlendCalculation = true`(씬 실측: MainScene 오버라이드 값 1 — 표정 전환 블렌딩을 현재 앱과 동일하게). 매니페스트 슬롯 순서로 `CubismExp3Json.LoadFrom` → `CubismExpressionData.CreateInstance` → `CubismExpressionList` SO → `ExpressionsList` 주입. 빈 슬롯은 리스트에 넣지 않고 `SlotToIndex`로 매핑. `UseLegacyBlendCalculation` prefab 값 유지.
   - **눈깜빡임**: `ToModel`이 Groups.EyeBlink로 `CubismEyeBlinkParameter` 부착. Groups 비면 `ParamEyeLOpen/ParamEyeROpen`에 수동 부착. 루트 `CubismAutoEyeBlinkInput(Mean 2.5, MaximumDeviation 2, Timescale 20)`.
   - **립싱크**: `mouthParameters`(없으면 Groups.LipSync, 그것도 비면 `ParamMouthOpenY`)에 `CubismMouthParameter`, 루트 `CubismMouthController(Additive(1), MouthOpening 1)` (2026-08-16 정정: enum은 Override=0/Additive=1/Multiply=2 — Multiply면 기본값 0인 파라미터에 0을 곱해 입이 안 열린다) + `CubismAudioMouthInput(AudioInput=GameManager.AudioSource, SamplingQuality High, Gain 2, Smoothing 0.2)`.
   - **시선**: `CubismLookController(Override, Center=LoaderContext.LookCenter(=Main Camera Transform; 폴백 부모 앵커 — 모델 루트 금지), Damping 0.15, Target=씬 CubismLookTarget)`. `CubismLookParameter`는 §4.3 규칙.
   - **호흡**: `CubismHarmonicMotionController(Override(0), ChannelTimescales [1])` + §4.3 규칙으로 `CubismHarmonicMotionParameter(Direction Centric, NormalizedOrigin 0.5, NormalizedRange 0.5, Duration 3)`. (2026-08-16 정정: enum은 Override=0/Additive=1/Multiply=2 — `Evaluate()`가 절대값을 돌려주므로 Additive면 포화돼 호흡이 안 보인다.)
   - **모션**: 매니페스트가 참조하는 motion3 전부 `MotionClipData`로 사전 빌드(파일당 1회, 대기·터치·파츠 공유).
   - `CubismUpdateController.Refresh()`로 런타임 부착 `ICubismUpdatable` 재수집.
   - **`model.RefreshParameterStore()` 필수**(2026-08-15 스모크 실측): SDK `Revive()`는 생성 시 1회만 ParameterStore를 잡는데 `ToModel(OW)`가 그 뒤에 Store를 추가하므로 호출하지 않으면 기준선 복원이 영영 없다 → 눈깜빡임(Multiply)·표정(Add)·립싱크(Additive)가 프레임마다 누적돼 눈이 감기고 파라미터가 포화된다. (2026-08-16 정정: 호흡은 Override라 누적 대상이 아니다.)
4. **크기 정규화**: `BaseScale = ReferenceCanvasHeightUnits / (CanvasHeight / PixelsPerUnit)`. `ReferenceCanvasHeightUnits = 1414.465f`(2026-08-15 멜리사3 `CanvasInformation.CanvasHeight/PixelsPerUnit` 실측 1.414465 × 구 씬 prefab 루트 스케일 1000 — 멜리사3 로드 시 BaseScale=1000, 즉 현 씬 크기. **함정**: 구 씬의 스케일 1000은 prefab이 아니라 씬 오버라이드에 있었다). 루트 `localScale = BaseScale × 사용자 배율`; `CharacterScaleController.Bind(root, BaseScale, bounds)`.
5. **배치**: 루트를 씬 `Live2D Character`(RectTransform) 아래, 레이어 동일, `localPosition.z=0`. 캐릭터별 저장 위치가 있으면 복원, 없으면 `SaveController` 중앙 배치 경로.

### 4.2 언로드
새 캐릭터 로드 **성공 후에만** 이전 `LoadedCharacter` 파괴: Root → 텍스처·마스크 텍스처·SO(표정 리스트/데이터·MotionClipData)·`CubismMoc` 명시 `Destroy` → `Resources.UnloadUnusedAssets()` 1회.

### 4.3 파라미터 자동 배선 규칙(매니페스트 필드 없을 때)
- 시선: `ParamAngleX(X,30)`, `ParamAngleY(Y,30)`, `ParamBodyAngleX(X,10)`, `ParamBodyAngleY(Y,10)`, `ParamBodyAngleZ(X,10)`, `ParamEyeBallX(X,1)`, `ParamEyeBallY(Y,1)` 중 존재하는 것.
- 입: Groups.LipSync → `ParamMouthOpenY`. 눈: Groups.EyeBlink → `ParamEyeLOpen/ROpen`. 호흡: `ParamBreath`.
- 마지막 폴백은 cdi3 표시명 휴리스틱(`angle x|각도 x`, `mouth open|입 벌림`, `breath|호흡`). 미배선 항목은 진단에 경고로 기록하고 해당 기능만 비활성.

### 4.4 비동기 정책
교체 시: 파일 읽기는 스레드 풀, `LoadImage`·`ToModel`은 메인 스레드 코루틴으로 프레임 분할. 로딩 중 설정창 캐릭터 블록 잠금 + "불러오는 중…". **기동 시 첫 로드는 동기**(`GameManager.Awake`, 다른 컴포넌트의 Start보다 앞) — 소비자들의 Start 순서 의존을 깨지 않기 위함. 같은 로더 단계를 `LoadSync`/`LoadAsync(코루틴)` 두 진입점으로 제공.

## 5. `MotionEngine`

SDK `CubismMotionLayer`(상태) + `CubismFadeController.UpdateFade`(블렌딩)를 Playables 없이 재현. 수식·상수는 SDK 코드에서 1:1로 옮긴다.

### 5.1 `MotionClipData`
`CubismFadeMotionData.CreateInstance(motion3Json, name, length)`를 런타임 호출해 얻는 SO(파라미터/파츠 커브·커브별 페이드·`FadeInTime/FadeOutTime` 기본 1.0s·`MotionLength`) + 우리가 파싱하는 `Model` 타깃 커브 중 `Opacity`(→ `CubismRenderController.Opacity`) + `Loop`. `Model/EyeBlink`·`Model/LipSync`는 현재도 `CubismAutoEyeBlinkInput`/`AudioMouthInput` LateUpdate가 덮어써 무효이므로 동일하게 무시(주석 명시). AnimationClip은 만들지 않음.

### 5.2 `MotionPlayer`(순수 C#, 시각은 주입)
SDK 실측(2026-08-15 코드 판독): `CubismFadeController`는 **큐에 모션이 2개 이상이고 최신 모션의 페이드인이 진행 중일 때만** `RestoreParameters()`+블렌딩을 수행한다. 그 외(단일 모션 재생·첫 모션 시작·모션 종료 후)엔 Animator가 클립 원값을 그대로 쓰고, 종료 후엔 마지막 프레임을 유지한다(매 프레임 `CubismModel`이 ParameterStore 저장값(150)으로 기준선을 복원하므로 "정지"와 "마지막 프레임 유지"는 수치상 동일). 엔진은 이 두 모드를 그대로 재현한다.
- `Play(clip, priority, loop, speed)`: `currentPriority >= priority && priority != Force`면 거부(SDK 동일). 수락 시 직전 항목 `EndTime = min(EndTime, now + FadeOutTime)`(루프면 `StartTime`을 현재 주기로 당김), 새 항목 `StartTime=now`, `EndTime = loop ? -1 : now + Length/speed` 추가, `currentPriority = priority`.
- 매 프레임 `Update(now, target)`:
  - `isFading = 큐.Count > 1 && (elapsedLatest <= FadeInTime || 커브별 fadeIn 조건)`.
  - **비페이드**: 최신 항목만 원값 기록 `value = curve(t)`(`t = loop ? elapsed mod Length : elapsed`, AnimationCurve는 끝값 clamp). 종료된 이전 항목(`now > EndTime`) 제거. 최신이 비루프이고 `now > EndTime`이면 1회 `MotionEnded` + `currentPriority = 0`(항목은 유지 = 마지막 프레임 유지).
  - **페이드**: 큐 순서대로 `fadeIn = EasingSine(elapsed/FadeInTime)`, `fadeOut = EndTime<0 ? 1 : EasingSine((EndTime-now)/FadeOutTime)`, `weight = fadeIn×fadeOut`; 커브별 페이드 시간이 있으면 SDK `Evaluate` 분기 동일. `value = current + (curve(t) − current) × weight`.
  - 대상: 파라미터·파츠 불투명도·모델 Opacity(`Model/Opacity` 커브).
- `StopAll()`: 큐 비우기(즉시 정지, SDK `StopAllAnimation`과 동일). 속도는 `t = elapsed × speed`(앱은 항상 1).

### 5.3 `CubismMotionDriver`(MonoBehaviour, `ICubismUpdatable`, `ExecutionOrder = 100`)
기존 `CubismFadeController` 자리. 기준선 복원은 `CubismModel`이 매 프레임 이미 수행하므로 드라이버는 `MotionPlayer.Update(Time.time, target)`만 호출한다(target = 파라미터/파츠 ID→컴포넌트 사전, 바인드 시 1회 구축). 이후 SDK 순서(150 ParameterStore 저장 → 200 Pose → 300 Expression → 400 EyeBlink → 500 Mouth → 600 Harmonic → 700 Look → 800 Physics → Render)는 불변.

### 5.4 `EmotialController` 개편
리플렉션·인스펙터 배열·`Live2DList` 제거. API: `PlayMotion(MotionClipData, priority=Force, loop=false, speed=1)`, `PlayTouch(string drawableId)`(파츠 그룹 → 그룹 모션 랜덤 → 없으면 터치 전체 랜덤), `RandomIdleMotion()`, `StopMotion()`, `UpdateLive2DExpression(string)`(EmotionMap → 슬롯 → `SlotToIndex`, 빈 슬롯/Neutral → `-1`), `ClearExpression()`, 말풍선 로직 유지. `CharacterChanged`에서 내부 참조 교체. 로드 중 도착한 표정/모션 요청은 무시(로그)하고 마지막 감정만 교체 완료 후 1회 재적용. 호출부(`ActionManager`·`ServerClient`·`SettingController`·`UiRuntimeBootstrap` 터치 구독)는 시그니처만 맞춤 — `ServerClient`의 `GetComponent<CubismExpressionController>()` 직접 접근은 `ClearExpression()`으로 대체.

## 6. 저장·UI·흐름·오류

### 6.1 settings.json (`version` 1→2)
```jsonc
"characters": {
  "currentId": "Lucia",
  "states": [ { "id": "Lucia", "scaleFactor": 0.0, "hasPosition": false, "posX": 0, "posY": 0, "posZ": 0 } ]
}
```
`character.scaleFactor/hasPosition/pos*` 제거, v1 값은 `states["Lucia"]`로 이관(`LegacyMigration`에 규칙 추가). `AppSettings.CharacterState(id)`(쓰기)·`FindCharacterState(id)`(읽기)를 `Window(id)`와 같은 꼴로 제공. `character.*` 나머지(터치/대기/시선/말풍선)는 전역 유지.

### 6.2 UI
**설정창 Live2D 탭 "캐릭터" 블록(맨 위)**: `[현재 캐릭터 ▼] [가져오기…] [삭제] [폴더 열기] [텍스처 품질 ▼] [매핑 편집…]`
- 드롭다운 선택 = **즉시 교체·즉시 저장**(VTube Studio 방식). 설정창 적용/취소 스테이징 대상이 아님(교체는 눈으로 확인해야 하고 취소=재로드 수 초) — 코드 주석·본 스펙에 명시된 예외.
- 가져오기: `WindowsFileBrowser`(`*.model3.json`; 앱 창 HWnd를 owner로 지정하고 `TransparentApp.EnableInteractionForDialog()`로 최상위를 잠시 해제해야 대화상자가 앞에 뜬다 — 2026-08-15 스모크 실측) → 검증(파싱·moc3·텍스처 존재) → `Characters/<원본 폴더명>`(충돌 시 `_2`, `_3`…) 재귀 복사 → 자동 매핑 → 목록 갱신 → 곧바로 교체. 실패는 기존 경고 팝업으로 사유 표시, 복사 잔여물 삭제.
- 삭제: Lucia 불가(버튼 비활성, 자리에 "기본 캐릭터 복원" 표시 = CharacterPacks 원본으로 덮어쓰기·매니페스트 초기화). 현재 캐릭터 삭제 시 Lucia로 교체 후 폴더 삭제. 확인 다이얼로그 경유.
- 텍스처 품질 변경 → 현재 캐릭터 재로드.

**"캐릭터 매핑" 패널**(새 창, `WindowChrome`/`DraggableWindow` 패턴, 에디터 베이커로 1회 구움; 가변 개수 행만 행 프리팹 런타임 생성):
1. 표정: 슬롯 4행(기쁨/슬픔/화남/로딩) 드롭다운 = `없음` + exp3 목록. 선택 즉시 미리보기(3초 후 해제).
2. 대기 모션 / 터치 모션: motion3 체크리스트, 행 ▶ 시험 재생.
3. 파츠 그룹: 그룹 행(이름·드로어블 접두사(쉼표 구분)·"캐릭터에서 고르기"·모션 체크리스트 펼침·삭제) + "그룹 추가". "캐릭터에서 고르기"는 다음 캐릭터 클릭 1회를 가로채 히트 드로어블 ID를 접두사에 추가.
4. 진단(읽기 전용): 감지된 시선/눈/입/호흡 파라미터, 텍스처 크기·품질·VRAM 추정, 누락 파일 경고, 자동 매핑 근거.
5. 하단: `[다시 스캔]` `[자동 매핑으로 되돌리기]`. 모든 변경은 즉시 매니페스트 저장·즉시 반영(표정 리스트/모션 사전만 교체, 모델 재로드 없음).

### 6.3 기동·교체 흐름(`CharacterHost`)
1. 기동: `CharacterLibrary.EnsureDefault()`(Lucia 폴더 없으면 CharacterPacks에서 복사) → `currentId` 로드 → 실패 시 Lucia 폴백(경고 로그+팝업) → Lucia도 실패면 캐릭터 없이 기동(기존 `Bind(null)` 내성 유지, 설정창에서 복원 가능).
2. 교체: `StopMotion`·`ClearExpression` → 새 캐릭터 코루틴 로드(성공 후에만) → 이전 파괴 → `CharacterChanged(prev, next)` → 소비자 리바인드(§2) → 캐릭터별 위치/배율 복원(없으면 중앙 배치·배율 1) → 대기 모션 타이머 재판정. 로드 중 캐릭터 블록 잠금, 나머지 UI 응답.
3. 재시작 경로는 `currentId` 저장만으로 충분.

### 6.4 오류 처리 원칙
치명(모델 못 만듦) = 이전 캐릭터 유지 + 팝업. 부분(모션/표정 파일 누락) = 항목 제외 + 진단 + 계속. 매니페스트 손상 = 자동 매핑 재생성 + 경고. 파일 복사·삭제는 `Characters/` 밖을 절대 건드리지 않음(경로 정규화 후 접두사 검사).

## 7. 검증·단계·정리·리스크

### 7.1 테스트
- `ProjectLucia.Characters.Tests`(EditMode): 매니페스트 직렬화/검증, 자동 매퍼 3픽스처(멜리사3형·Cubism 표준형(`Idle`/`TapBody`/`HitAreas`/`Expressions` 정식 기재)·이름 무규칙형), `MotionPlayer`(우선순위 거부/Force 선점, 페이드 가중치 경계값·커브별 페이드, 선점 시 EndTime 단축, 루프 t, 큐 소진 → 종료 이벤트·priority 리셋, 블렌딩 순서), 경로 안전 검사, settings v1→v2 마이그레이션, 크기 정규화 수식.
- `MotionClipData` 파싱: 멜리사3 실물 motion3 1개 픽스처 → `.fade.asset` 값(FadeIn 1/FadeOut 1/Length 6.07)과 일치.
- 로더 스모크(EditMode, 실물): `CharacterPacks/Lucia` 로드 → 드로어블/파라미터 수·표정 4·모션 9·룩 10/입/눈 배선·호흡 0·BaseScale=1·드라이버 등록 단언.

### 7.2 단계(각 단계 끝에 앱 실기동)
**진행 기록(2026-08-16, 3부)**: §8 항목 1~10 코드·문서 완료(`docs/superpowers/plans/2026-08-16-live2d-character-swap-finish.md` Task 1~7). 커밋: 2fcbe576(팽창 병렬화) 797530e3(진단 분리) 6ba4da12(Obsolete·부팅 저장 생략·로그 요약) 53d72dd3(가져오기 비동기) 046e169d(고르기 중 터치 억제) 34207697(버튼 2줄 재베이크) f9fa917d(통합 리뷰 반영: 자동 매핑 진단 보존·가져오기 예외 경로·사소 8건) 099692e0(손상 exp3 파일 단위 격리). 전체 EditMode 387 중 386 통과(실패 1 = 기존 ORT). 스모크 수리 이력(1~4차: 2aa3e135·d6b34296·125d2aed·21dad9c3·736c19b7·6bcbce02·bacd3a7f·257ea2eb)은 계획서 검증 기록 참조. 남은 것: 사용자 실빌드 스모크 → 브랜치 통합.
**진행 기록(2026-08-15)**: 4~5단계(UI) 코드 완료(`docs/superpowers/plans/2026-08-15-live2d-character-swap-ui.md` Task 1~7; EditMode 전체 366 중 365 통과 — 실패 1건은 기존 ORT). 구현 메모: 삭제/자동 매핑 확인은 팝업 대신 **인라인 확인 행**(잠금 탭 관례), 메시지 팝업은 7번째 AlartDimmer 인스턴스 `Dimmers/CharacterAlert`, 매핑 창은 `PanelManager.panels[3]`(`PanelsEnum.CharacterMappingPanel`, 구 OptionPanel 슬롯), 씬 베이크는 `Tools/Lucia/Bake Character UI`(멱등). 1~3단계 코드 완료(`docs/superpowers/plans/2026-08-15-live2d-character-swap-core.md`, Task 1~19; EditMode 전체 353 중 352 통과 — 실패 1건은 기존 서드파티 ORT 경로 테스트). 2단계 나란히 비교·3단계 실기동 스모크·실빌드는 수동 검증 대기(계획서 하단 "검증 기록" 참조). 4~5단계(UI)는 2부 계획에서.
1. **엔진·데이터 코어**: 매니페스트·자동 매퍼·`MotionPlayer`·`MotionClipData` + 테스트.
2. **로더**: `CharacterLoader`·`CubismMotionDriver`·`CharacterHost`, `CharacterPacks/Lucia` 동봉(원본 파일 + 수기 매니페스트). 씬 prefab은 유지한 채 **로더 멜리사3와 씬 멜리사3를 나란히 비교**(크기·정렬·표정·모션 동일성) — `ReferenceCanvasHeightUnits` 상수 확정.
3. **인계 전환**: `EmotialController` 개편·소비자 리바인드·`Live2DGameObject` 프록시화·settings v2 → 씬에서 prefab 인스턴스·`Characters.expressionList/fadeMotionList`·`CharacterProfile` 참조 제거(에디터 스크립트로 1회 수행 후 커밋). 에디터 임포트 산물(`*.anim/.fade/.exp3.asset/.prefab/.controller`) 삭제, 원본 json/moc3/png는 CharacterPacks로 이동.
4. **UI**: 캐릭터 블록·매핑 패널 베이커 + 런타임 배선·가져오기/삭제/복원·"캐릭터에서 고르기".
5. **마무리**: 실빌드 스모크(타사 모델 1종 이상 — Cubism 공식 샘플 히요리/마오 권장), 문서·메모리 갱신.

### 7.3 삭제·정리 대상(3단계)
`Live2DEnums.Live2DList`, `EmotialController` 리플렉션 경로·인스펙터 배열, `CharacterProfile.cs`·`Resources.Load<CharacterProfile>`, `Live2DOriginalScale`, `SaveController` 직접 위치 저장(캐릭터별 상태로 이관), 씬의 Cubism 부가 컴포넌트 수기 배선.

### 7.4 리스크
| 리스크 | 대응 |
|---|---|
| 런타임 모델이 씬 모델과 미세하게 다름(정렬·마스크·크기) | 2단계 나란히 비교 게이트; 씬 실측값(§1.1)을 로더 상수로 복제 |
| 8192 텍스처 로딩 지연·메모리 | 코루틴 분할·품질 옵션·진단 VRAM 추정 |
| `CubismUpdateController`가 런타임 부착 `ICubismUpdatable`을 못 잡음 | 부착 후 `Refresh()`; 스모크 테스트가 드라이버 실행 단언 |
| 타사 모델의 비표준 파라미터 ID | 진단 + 해당 기능만 비활성; 매니페스트 필드로 재정의 가능 |
| 사용자 폴더명 한글/공백/긴 경로 | 폴더명=ID 그대로, `Path.Combine`+정규화, 접두사 검사로 탈출 차단 |
| 교체 중 서버 응답 도착 | 로드 중 요청 무시(로그), 마지막 감정 교체 완료 후 1회 재적용 |

### 7.5 완료 기준
1. 멜리사3가 새 파이프라인에서 기존과 동일 동작(선택 영역·클릭스루·드래그·휠 배율·터치·대기·표정 4·립싱크·눈깜빡임·시선·물리·위치 저장; 호흡은 기존과 같이 무동작).
2. 타사 model3.json 폴더를 가져와 자동 매핑만으로 표시·터치·대기 모션 동작.
3. 매핑 패널 재지정 즉시 반영·재기동 후 유지.
4. 캐릭터별 위치·배율 기억.
5. 전 테스트 통과 + 실빌드 스모크.

## 8. 3부 — 마무리·머지 준비 (2026-08-16 승인)

리뷰에서 이월된 항목을 정리하고 브랜치를 통합 가능한 상태로 만든다. 새 기능은 없다.

| # | 항목 | 설계 |
|---|---|---|
| 1 | 알파 팽창 병렬화 ✅ | `AlphaDilation.Dilate` 레벨별 색 계산을 `Parallel.For`(프론티어 청크)로. 각 프론티어 텍셀은 자기 자신만 쓰고 이전 레벨까지의 `Solid` 텍셀만 읽으므로 결과는 순차와 동일(테스트로 바이트 일치 보장). 목표 8192² 약 1.0s → 0.3s |
| 2 | 고르기 중 터치 억제 ✅ | `EmotialController.SuppressTouch`(bool). 매핑 컨트롤러가 "캐릭터에서 고르기" 무장 시 true, 클릭 처리·창 비활성·해제 시 false. `PlayTouch`는 true면 즉시 반환 |
| 3 | 설정 카드 버튼 2줄 ✅ | 베이커: `CharacterButtons`(가져오기…/삭제) + `CharacterButtons2`(폴더 열기/매핑 편집…). 컨트롤러 경로 갱신 |
| 4 | 가져오기 비동기 ✅ | `CharacterLibrary.CopyDirectory(src,dst, Action<int,int> progress=null)`; `CharacterLibrary.Import`는 동기 유지(테스트용). `CharacterHost.ImportAsync(model3Path, Action<int,int> progress, Action<ImportResult> done)`: 검증은 메인 스레드, 복사·매니페스트 저장은 `Task.Run`, 완료 폴링 코루틴 → 메인 스레드 콜백. 카드 상태줄 "복사 중… n/N", 완료 후 `SwitchTo`. 로딩 잠금은 복사 시작부터 |
| 5 | 진단 누적 해소 ✅ | `LoadedCharacter.RebuildDiagnostics`(별도 리스트, 재빌드마다 초기화). `CharacterUiModel.BuildDiagnosticsText(entry, loadDiags, rebuildDiags)` — 로드 진단 + "최근 재빌드" 섹션 + 안내 "(텍스처·파라미터 배선은 재로드 후 갱신)" |
| 6 | `[Obsolete]` v1 필드 ✅ | `CharacterSettings.scaleFactor/hasPosition/posX/posY/posZ`에 `[Obsolete("v1 이관 전용 — characters.states 사용", false)]`. `UpgradeSchema`·`Normalize`·관련 테스트만 `#pragma warning disable 618` |
| 7 | 로그 소음 ✅ | `CharacterHost.Adopt`: `misc.debug`일 때만 진단 전량, 아니면 요약 1줄(`[CharacterHost] {id} 로드 — 시선 N/입 N/호흡 N, BaseScale x, 텍스처 요약`). 구현: 진단 줄 중 키워드(시선/립싱크/호흡/BaseScale/텍스처) 일치 줄을 이어 붙인 1줄 + 엔트리 경고는 항상 경고 로그 |
| 8 | 부팅 저장 생략 ✅ | `Adopt`에서 `characters.currentId`가 이미 같으면 `Save()` 생략(따라서 v1→v2 스키마 승격은 다음 설정 변경 때 디스크에 반영 — `UpgradeSchema`는 멱등이라 무해). 저장 실패는 경고 로그 |
| 9 | 매핑 창 안내 ✅ | 진단 카드 하단 안내 문구(#5의 텍스트로 통합), 자동 매핑 완료 후 "자동 매핑으로 되돌렸습니다" 상태 |
| 10 | 문서 정합 ✅ | 스펙 §1.1/§4/§6 실측 정정 확인, 1·2부 계획 검증 기록 마감, `GuideViewer` 문구, 메모리 |

제외: `CharacterAlert` 2버튼 확인(소비자 없음), `MotionRow` 잔여 `Background`(비가시).

3부 통합 리뷰 추가 반영(f9fa917d·099692e0): 자동 매핑은 `RebuildExpressions` → `RebuildMotions(clearDiagnostics:false)`로 두 섹션 진단을 함께 보존; 손상 `.exp3.json`은 파일 단위 격리(예전엔 JsonUtility 예외가 표정 전체·로드 시엔 캐릭터 전체를 무너뜨림); `ImportAsync`의 `IsLoading`은 코루틴 안에서 세팅, `StartCoroutine` 예외는 실패 콜백; `CopyDirectory`는 빈 트리도 골격 복사; 터치 핸들러는 매핑 컨트롤러보다 먼저 `CharacterClicked`에 구독해야 함(주석). 알려진 잔여: `parallel=false`는 레벨 색 계산만 순차(초기 주사는 항상 병렬·결정적).

마무리 절차: 전체 EditMode → 사용자 실빌드 스모크(립싱크·매핑 창 시각·가져오기 대화상자 복원·첫 실행 CharacterPacks 복사) → 최종 코드 리뷰 → 브랜치 통합 방식 결정(머지/PR).

