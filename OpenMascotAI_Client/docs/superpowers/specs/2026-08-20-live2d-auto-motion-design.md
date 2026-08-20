# Live2D 감정·모션 자동 생성 — 설계 (2026-08-20)

## 1. 배경·목적

사용자가 구해 넣은 Live2D 모델에 표정(.exp3.json)·모션(.motion3.json)이 없거나 부족한 경우가 많다.
Live2D는 파라미터 ID가 모델마다 달라 VRM의 DefaultVrma처럼 앱이 공통 클립을 동봉할 수 없다.
대신 **선택된 모델의 파라미터 목록을 읽어, 그 모델에 실제로 존재하는 파라미터만으로 감정·모션을
그 자리에서 합성**하는 "자동 생성" 버튼을 캐릭터 매핑 창에 추가한다.

근거(가능성):
- 로드된 모델에서 `CubismModel.Parameters`로 각 파라미터의 Id·Min/Max/Default를 전부 읽을 수 있다.
- 커뮤니티 모델 대부분이 Cubism 표준 ID(`ParamAngleX`, `ParamMouthForm` 등)를 따른다.
- exp3/motion3은 단순 JSON이라 절차적으로 쓸 수 있고, 생성물은 기존
  `Model3Reader → CharacterAutoMapper → MotionClipData → CubismMotionDriver` 경로가 그대로 소비한다.
- 모델에 physics3이 있으면 생성한 몸/머리 모션이 머리카락·옷 흔들림을 자동 유발한다.

## 2. 확정 결정 (2026-08-20 사용자 문답)

| 항목 | 결정 |
|---|---|
| 접근 | **A안** — 순수 생성기 + 매핑 창 버튼 (VRM `DefaultMotionCatalog`의 "절차적 저작 + 순수 계산부 격리" 패턴 이식) |
| 생성 범위 | **빈 슬롯만 채움** — 비어 있는 감정 슬롯·대기 목록·터치 목록만 생성해 연결. 원작자 자산 우선 |
| 세트 규모 | **기본기 세트** — 감정 exp3 4종 + 대기 모션 2~3종 + 터치 모션 2종 |
| 저장 위치 | **model3.json 옆에 직접**(다른 Live2D 도구에서도 보이게). `oma_` 접두사로 소유권 표시 |
| 비표준 모델 | **cdi3 이름 휴리스틱** — 표준 ID → cdi3.json 표시 이름 추정 → 그래도 없으면 건너뛰고 진단에 요약 |

## 3. 비목표

- 수동 파라미터 지정 UI(향후 확장 후보 — C안).
- VRM 캐릭터 지원(이미 DefaultVrma 46종이 있다). 버튼은 Live2D 캐릭터에서만 활성.
- 파츠 그룹(HitArea)별 전용 모션 생성 — HitArea 유무가 모델마다 달라 이번 범위에서 제외.
  터치 모션은 공용(touchMotions)으로만 연결한다.
- 립싱크·눈 깜빡임 대체(기존 `CubismAudioMouthInput`/`CubismAutoEyeBlinkInput`이 담당).

## 4. 파라미터 소유권 — 생성물이 절대 만지면 안 되는 것

런타임에 매 프레임 파라미터를 덮어쓰는 시스템이 셋 있다. 생성물이 이들과 싸우면 떨림·무효가 된다.

| 소유자 | 파라미터 | 생성 정책 |
|---|---|---|
| `CubismAutoEyeBlinkInput` | model3 `EyeBlink` 그룹(통상 ParamEyeL/ROpen) | 모션·표정 모두 **금지** |
| `CubismAudioMouthInput` → `CubismMouthController`(**Additive**) | model3 `LipSync` 그룹(통상 ParamMouthOpenY — LiveroiD_A-Y01은 ParamMouthForm도 포함) | **허용**(2026-08-20 정정): Additive라 생성물 위에 진폭이 더해질 뿐 지우지 않는다. 초안의 전면 금지는 LipSync 그룹에 입꼬리를 넣은 모델에서 Sad/Angry 입꼬리를 통째로 막아 Sad가 사라지는 결함을 낳았다. 레시피가 MouthOpenY를 쓰지는 않는다 |
| `CubismLookController` (**Additive** — 2026-08-20 품질 점검에서 Override→Additive로 변경; 시선 켜짐+UI 미차단 시) | AutoLook 7종: ParamAngleX/Y, ParamBodyAngleX/Y/Z, ParamEyeBallX/Y (manifest `lookParameters` 있으면 그 목록) | 표정 **금지**(표정 델타가 시선 중심을 밀어 버린다). 모션은 **허용** — `CubismLookParameter`가 0 중심 오프셋(목표×Factor)을 돌려주므로 Additive면 "모션 위에 시선"이 되어 시선이 켜져 있어도 대기·터치의 머리/몸 채널이 그대로 보인다(Override 시절엔 머리 Z만 남았다). 누적 없음: ParameterStore가 Save(150, 모션 직후·시선 이전) 값을 다음 프레임에 복원. 생존 채널 규약은 방어선으로 유지 |
| `CubismHarmonicMotionController` (Override, ExecutionOrder 600 — 로더가 항상 부착, manifest harmonicParameters 또는 기본 ParamBreath 구동) | 하모닉 소유 ID | 모션·표정 모두 **금지** — 호출부가 하모닉 ID(기본 ParamBreath)를 금지 목록에 넣는다 (2026-08-20 리뷰에서 발견된 소유자) |

시선 비소유 "생존 채널": **ParamAngleZ(머리 갸웃)**, 눈썹·입꼬리·볼·눈웃음. (초안의 ParamBreath는 하모닉 컨트롤러 소유로 밝혀져 제외 — 2026-08-20 리뷰 정정.) 생존 채널은 클립마다 |f| ≥ 0.15의 가시 진폭으로 저작한다.
모든 생성 대기 모션은 생존 채널을 최소 1개 포함해야 한다(시선 켜짐 상태에서도 정지해 보이지 않게).

## 5. 생성 세트 정의 (기본기 세트)

파일명은 전부 `oma_` 접두사, model3.json과 같은 폴더에 기록.

**표정 exp3 4종** (역할이 해석된 파라미터만 담는다; Blend는 전부 Add — 값은 목표 − Default 델타. 초안의 "0..1은 Overwrite"는 2026-08-20 구현 리뷰에서 델타 Add로 통일·비준):

눈썹 부호 규약(2026-08-20 품질 점검에서 정정): Cubism 표준에서 **Form −1 = 각진 화남 / +1 = 둥근 곤란·온화**, **Angle −1 = 화남 / +1 = 곤란**.
근거는 이 리포 Hiyori 원작자 exp3(happy Form +0.67, angry Form −1)와 공식 Mao 샘플(angry Angle −1·Form −1, 곤란 Form +1). 초안 Sad의 "눈썹 높이 −0.7"은 눈썹을 내리눌러 화난 얼굴에 가까웠다.
| 파일 | 슬롯 | 구성(역할 기준) |
|---|---|---|
| `oma_happy.exp3.json` | Happy | 눈웃음 L/R 1.0, 입꼬리 +1.0, 볼홍조 1.0, 눈썹 Form +0.5, 눈썹 높이 +0.2 |
| `oma_sad.exp3.json` | Sad | 눈썹 Angle +0.7, 눈썹 Form +0.6, 입꼬리 −1.0 |
| `oma_angry.exp3.json` | Angry | 눈썹 Angle −0.8, 눈썹 Form −0.7, 눈썹 높이 −0.4, 입꼬리 −0.7 |
| `oma_loading.exp3.json` | Loading | 눈썹 높이 좌우 비대칭(+0.5/−0.2), 왼눈썹 Angle +0.3, 입꼬리 −0.3 (생각하는 표정) |

**대기 motion3 2~3종** (Loop=true, 4~6초, 시작=끝 값으로 루프 이음매 보장):
| 파일 | 내용 | 생존 채널 |
|---|---|---|
| `oma_idle_breath.motion3.json` | 호흡 사이클(하모닉 비소유 모델만 유효) + 몸 X·머리 Z 가시 진폭 | Breath, AngleZ |
| `oma_idle_sway.motion3.json` | 몸 X/Z 좌우 스웨이 + 머리 X 카운터(몸이 이끄는 실루엣 — 초안의 "동조"를 구현 리뷰에서 카운터로 비준) + 머리 Z 반대 위상 | AngleZ |
| `oma_idle_look.motion3.json` | 머리 X/Y·눈동자 둘러보기 + 머리 Z 갸웃 (머리 역할 있을 때만 생성) (머리 역할이 하나도 없으면 생성하지 않는다) | AngleZ |

**터치 motion3 2종** (Loop=false, 1.5~2초, 시작·끝 = 기본값):
| 파일 | 내용 |
|---|---|
| `oma_touch_startle.motion3.json` | 움찔 — 몸 X/Z 급반동 + 머리 Z 움츠림 + 머리 Y 젖힘 + **눈썹 치켜뜸(+1→복귀)·입꼬리 살짝 처짐(얼굴 생존 채널, 2026-08-20 품질 점검에서 추가 — 시선 켜짐 시 몸·머리 Y가 덮여도 "!"로 읽힌다)**, 이후 진정(반동 0.25초 이상). 머리 Y는 2026-08-20 구현에서 추가·비준. |
| `oma_touch_happy.motion3.json` | 기쁨 — 끄덕임 2박(머리 Y) + 머리 Z 기울임 + 입꼬리·눈웃음·볼. 머리 Z·볼은 구현에서 추가·비준(머리 Z가 시선 켜짐 상태의 생존 채널). |

진폭은 절대값이 아니라 **해당 파라미터 [Min, Max] 범위의 비율**(Default 중심)로 계산한다 —
"±2° 안 보임" 류의 진폭 실패를 원천 차단하고, 커브 값은 항상 [Min, Max]로 클램프한다.
커브 보간은 **단조 3차 에르미트(Fritsch–Carlson) → 제한 베지어**(2026-08-20 품질 점검에서 Catmull-Rom 교체):
키 사이 값이 두 키 값을 벗어나지 않으므로 **키가 곧 극값**이고(저작한 f가 그대로 나온다, 오버슈트 없음),
양끝 접선 0으로 정지에서 출발·정지로 복귀한다(EmotialController는 loop:false 재생). 초안의 "극값 사이 영점 교차 키 필수"
규약은 Catmull-Rom 오버슈트 회피용이었으므로 폐기. 부위별 위상 어긋냄, 반동 0.25초 이상(physics3 모델 튐 방지)은 유지.
대기 클립의 생존 채널(머리 Z) 진폭은 0.2~0.3(±30° 모델에서 6~9°) — 시선이 켜진 기본 상태에서 이것만 보인다.

## 6. 파라미터 역할 해석

역할(Role) 열거: HeadX, HeadY, HeadZ, BodyX, BodyY, BodyZ, EyeSmileL, EyeSmileR,
BrowLY, BrowRY, BrowLForm, BrowRForm, BrowLAngle, BrowRAngle, MouthForm, Cheek, EyeBallX, EyeBallY, Breath.

해석 순서(역할마다 독립):
1. **표준 ID 정확 일치** — `ParamAngleX` → HeadX 등 Cubism 표준 표.
   대소문자 무시, `Param` 접두사 유무 허용(구형 모델 `PARAM_ANGLE_X` 표기 포함).
2. **cdi3 표시 이름 휴리스틱** — model3의 `DisplayInfo`(cdi3.json)를 SDK `CubismDisplayInfo3Json`으로
   파싱해 파라미터 표시 이름에 역할 키워드가 있으면 매칭. 키워드 표는 **Cubism 공식 표시 이름 한/영/일/중**
   ("각도 X"·"몸의 회전 X"·"볼터치"·"입 변형"·"왼쪽 눈썹 모양"·"Body Rotation X"·"体の回転 X"·"身体旋转 X"·"脸红"·"眼珠 X" 등,
   2026-08-20 품질 점검에서 확충) + 관용 표현. 한 파라미터는 한 역할에만(선점). 머리 행의 광역 키워드(anglex·각도x)는
   몸·눈·머리카락·팔다리·꼬리·날개·치마·리본 마커가 있는 이름을 건너뛴다(도용 방지).
3. **실패 시 건너뜀** — 그 역할을 쓰는 커브만 빠진다. 클립의 남은 커브가 0개면 그 클립은 생성하지 않는다.

입력은 `CubismModel.Parameters`(Id·Min/Max/Default) + cdi3 이름. EyeBlink/LipSync/시선 소유 ID는
해석 전에 각 정책(§4)에 따라 제외 목록으로 넘긴다.

## 7. 구성 요소·데이터 흐름

전부 `Characters` 어셈블리(테스트 asmdef가 참조 가능). UI만 Assembly-CSharp.

```
[버튼 클릭: CharacterMappingController]
   ↓ LoadedCharacter (Model, Entry.Dir, Manifest, Model3Info 경유 EyeBlink/LipSync/DisplayInfo)
Live2DParamDescriptor[]  ← 순수 데이터 (Id, Min, Max, Default, DisplayName)
   ↓
Live2DParamResolver.Resolve(descriptors, blinkLipSyncIds, lookOwnedIds) → RoleMap   [순수]
   · blink/lipsync ID는 해석에서 아예 제외(어디에도 안 씀)
   · look 소유 역할은 RoleMap에 "표정 사용 금지" 표시만 — 카탈로그가 표정에서 생략, 모션은 사용
   ↓
Live2DMotionCatalog.Build(roleMap, 채울 대상: 빈 감정 슬롯 집합·대기 필요·터치 필요)
   → List<GeneratedFile>(fileName, json) + List<string> skippedNotes                [순수]
   ↓
Live2DAutoSetWriter — model3 폴더에 기록(oma_* 만 덮어씀), 실패 시 IO 예외 → 진단   [IO]
   ↓
매니페스트 연결: 빈 감정 슬롯 ← oma exp3, 빈 idleMotions ← oma idle들, 빈 touchMotions ← oma touch들
   ↓
SaveManifest → CharacterLoader.RebuildExpressions + RebuildMotions → Populate (기존 경로 재사용)
```

JSON 직렬화는 `JsonUtility` + exp3/motion3 스키마 DTO. motion3 Meta의 CurveCount·
TotalSegmentCount·TotalPointCount는 커브에서 계산해 채운다(SDK 파서가 읽는 값과 정합).
세그먼트는 베지어(식별자 1) 위주로 쓰되, SDK `CubismMotion3Json.ConvertCurveSegmentsToKeyframes`가
읽을 수 있는 형식만 사용한다(라운드트립 테스트가 지킨다).

## 8. UI 흐름 (매핑 창)

- `Actions`에 버튼 추가(기존 Rescan/AutoMap 옆). Live2D 캐릭터가 아닐 때 비활성. **라벨(2026-08-20 정리 — "자동 생성"/"자동 매핑으로 되돌리기"가 헷갈린다는 피드백)**:
  "표정·모션 만들기"(이 기능) / "목록 새로고침"(Rescan) / "폴더 파일로 자동 배정"(AutoMap, 확인 문구 "폴더의 표정·모션 파일을 이름 기준으로 다시 배정할까요? 지금 지정한 연결은 모두 초기화됩니다."). 버튼 위 두 줄 안내(`ActionsHint`)가 두 기능의 차이를 상시 표시.
- 확인 카드 없이 즉시 실행한다 — 파일 추가 + 빈 슬롯 연결뿐이라 파괴적이지 않고,
  `oma_*` 덮어쓰기는 자기 생성물 갱신이다. (AutoMap의 확인 카드는 기존 매핑을 전부 갈아엎기 때문.)
- 완료 후 진단 카드 맨 앞에 1회성 요약을 붙인다(AutoMapDoneLabel 패턴 재사용):
  "자동 생성: 표정 3·대기 2·터치 2 생성, Happy는 기존 파일 유지, 몸 회전 파라미터 없음 → 스웨이 축소" 식.
- 채울 빈 슬롯이 하나도 없으면 아무것도 쓰지 않고 "빈 슬롯이 없습니다"만 알린다.

## 9. 오류 처리

- 파라미터가 하나도 해석되지 않는 모델: 파일 0개 생성, 진단에 "표준/cdi3 어느 쪽으로도 파라미터를
  찾지 못했습니다" 요약. 버튼은 여러 번 눌러도 같은 결과(결정적).
- cdi3 없음/손상: 휴리스틱 단계만 건너뛴다(표준 ID 단계는 그대로).
- 파일 쓰기 실패(잠금·권한): 해당 파일만 건너뛰고 진단에 남긴다. 부분 성공 허용.
- 생성 JSON이 자체 라운드트립 검증(파싱→커브 수 확인)에 실패하면 그 파일은 쓰지 않는다(방어선).

## 10. 테스트 전략 (EditMode, Characters.Tests)

VRMA 교훈 그대로: "값이 그럴듯한가"가 아니라 "소비자가 실제로 읽고 범위 안인가"를 잰다.

1. **라운드트립** — 생성 motion3을 `MotionClipData.FromMotion3Json`으로 읽어 성공·커브 수·Length·Loop 일치.
   생성 exp3을 `CubismExpressionData.CreateInstance` 경로(파서)로 읽어 파라미터 수 일치.
2. **범위** — 모든 커브 샘플값이 해당 파라미터 [Min, Max] 안(클램프 검증).
3. **루프 이음매** — Loop 클립은 t=0과 t=Length 값 동일.
4. **소유권** — EyeBlink/LipSync 제외 ID가 커브·표정에 절대 등장하지 않음. 표정에 시선 소유 ID 없음.
   대기 모션마다 생존 채널 ≥ 1.
5. **해석기** — 표준 ID 세트/구형 표기/비표준+cdi3 세트/아무것도 없는 세트 각각의 RoleMap·건너뜀 목록.
6. **빈 슬롯 정책** — 일부 슬롯이 찬 매니페스트를 주면 찬 슬롯은 손대지 않고 빈 슬롯만 연결.
7. **결정성** — 같은 입력이면 같은 출력(바이트 동일).

수동 스모크(구현 후): 실제 표준 모델 1개·비표준 모델 1개에서 버튼 → 생성물 재생 확인.

## 11. 리스크·미해결

- **표정 Blend**: 전부 델타 Add로 비준(§5) — Add 중첩은 런타임 클램프가 상한을 지키므로 위험이 격하됨. 실모델 스모크에서 볼·눈웃음 포화만 확인.
- **cdi3 키워드 표의 재현율**: 초판은 소표로 시작하고, 실패 사례가 모이면 확장한다(진단 문구가 수집 창구).
- ~~시선 켜짐 기본값이면 생성 대기 모션의 머리 X/Y 채널이 평소 안 보인다~~ → 2026-08-20 품질 점검에서 시선 블렌드를
  Additive로 바꿔 해소(§4). 진단의 "시선을 끄면 더 풍부" 안내도 제거.
- **대기 클립의 루프 플래그는 현재 런타임에서 무효**: `EmotialController`가 `loop:false`로 재생하므로 `Meta.Loop=true`는 사실상 쓰이지 않는다(시작=끝=기본값이라 무해). 루프 이음매 저작 규약은 향후 루프 재생을 켤 때를 위해 유지한다.
- ~~생성 exp3에 `Version` 필드가 없다~~ → 비문제로 정정(2026-08-20 품질 점검): Cubism Editor 산출물(Hiyori·Mao exp3 실측)도 `Version` 없이 `Type/FadeInTime/FadeOutTime/Parameters`만 쓴다. 생성물과 동일 스키마.
- **§4 소유권 목록의 단일 출처는 `CharacterLoader`의 네 질의**(Blink/Mouth/Harmonic/Look)다. 로더 배선을 바꾸면 생성기 금지 목록이 자동으로 따라온다 — 새 소유자가 생기면 질의를 추가하고 `RuntimeOwnedParameterIds`에 합류시킬 것.
