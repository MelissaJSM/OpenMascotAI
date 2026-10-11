# 감정 이미지 배경(감정 카드) 설계

- 작성일: 2026-09-16
- 대상: Unity 클라이언트 (`OpenMascotAI_Client/Assets/Scripts/OpenMascotAI`)
- 선행 스펙: `OpenMascotAI_Client/docs/superpowers/specs/2026-08-16-character-emotion-images-design.md`(감정 이미지 슬롯 시스템), `2026-09-10-transparent-window-review-design.md`(투명 창 제약)
- 시안: `.superpowers/mockups/emotion-backdrop.html` · `emotion-card-shape.html` · `emotion-card-color.html` (gitignore 대상, 참고용)
- 구현: `docs/superpowers/plans/2026-09-16-emotion-card-backdrop.md` — Task 1~6 완료(`feature/emotion-card`, b36e54f까지), EditMode 1984건 중 1983 통과(실패 1건은 서드파티 기존), Win64 빌드 OK. 수동 실측(§8) 대기.

## 0. 요약

캐릭터 옆 감정 이미지(`ThinkPanel`)가 **배경 없이 이미지만 떠 있어** 바탕화면과 섞인다. 앱의 크롬 UI와 같은 톤의 **라운드 카드**를 뒤에 깔고, 캐릭터 쪽으로 작은 꼬리를 붙이며, 테두리 색으로 감정을 표시한다.

| 항목 | 결정 |
|---|---|
| 배경 형태 | 크롬 UI 라운드 카드 (`RoundedWindow` 12px · `Surface` #262939 · 2px 테두리 · 그림자) — 시안 B |
| 꼬리 | 캐릭터 쪽을 향하는 삼각형. 좌/우 자동 전환 — 시안 1 |
| 감정 표시 | **테두리 색만** 감정에 따라 변경(배경 틴트·글로우 없음) — 시안 ② |
| 등장·퇴장 | 기존 `WindowAnimator` 재사용(페이드 0.15s/0.12s + 팝 0.96→1). 감정만 바뀔 때는 재생 없이 이미지·색만 교체 |
| 구성 시점 | **런타임 구성**(씬 베이크 없음) — `UiSprites`의 절차 생성 스프라이트가 런타임 전용 |
| 클릭스루 | 카드의 모든 Image는 `raycastTarget = false` — 감정 이미지 위 클릭이 바탕화면으로 통과하는 현재 동작 유지 |
| 범위 밖 | 채팅 로그 32px 원형 프로필, 대화 말풍선(`TalkingPanel`) 구조, 배경 전용 on/off 설정 |

## 1. 배경(실측)

- `ThinkPanel`(씬 `MainScene`, 256×256, pivot/anchor (0,0))은 루트 `Image`가 **비활성**(`m_Enabled: 0`, 스프라이트는 옛 `think_balloon_reverse.png`)이라 배경이 전혀 그려지지 않는다. 자식 `ThinkCharacterImage`(150×132.65, `anchoredPosition` y=22)만 보인다.
- `EmotialController.UpdateLive2DExpression` 말미가 `think.SetActive(true/false)` + `ApplyBalloonSprite(slot)`으로 표시를 제어한다. 스프라이트는 `EmotionImageResolver.Resolve(캐릭터 슬롯 이미지 ?? 내장 5장)`.
- `PanelManager`에도 임시 패널 정리 경로에서 `panels[ThinkPanel].SetActive(false)`가 있다(총 2개 소비처).
- `SatelliteLayoutEngine`이 `ThinkPanel`을 위성으로 배치한다.
  - 크기 입력은 `rt.rect.size`(현재 256×256) → **카드보다 100px 가까이 큰 빈 영역이 간격으로 잡혀 있다.**
  - `ApplyScale`이 입력 변화 시·`ForceInterval`(≤0.5s)마다 `ThinkPanel.localScale = uiScale`로 **덮어쓴다** → 이 오브젝트에 `WindowAnimator`를 붙이면 팝 스케일이 무력화된다(WindowAnimator 주석에 명시된 함정).
  - 배치는 캐릭터 한쪽에 세로 스택(감정 → 대화 말풍선 → 입력창)이며, 각 요소는 **캐릭터에 인접한 면**을 기준으로 정렬된다(`ElemX`). 스택과 캐릭터 사이 간격은 `Spacing`(8 × uiScale).
  - `SatelliteLayoutEngine.CurrentSpeechSide`가 현재 스택이 캐릭터의 어느 쪽인지(`HorizontalSide.Left/Right`) 노출한다.
- `UiRuntimeBootstrap`은 `ThinkPanel`을 `ClickThroughController`에 **일부러 등록하지 않는다**(루트 Image가 꺼져 있어 레이캐스트 대상이 아님 → 이미지 위 클릭은 캐릭터 히트 판정/데스크톱 통과로 처리). `ClickThroughController`에는 EventSystem 폴백이 있어, 레이캐스트 대상인 그래픽이 생기면 미등록이어도 창이 인터랙티브로 전환된다.
- `WindowAnimator`는 투명 창에서 CanvasGroup 알파가 **정확히 0**인 프레임이 렌더되면 창이 흰색으로 번쩍이는 문제(2026-08-22 실빌드 버그)를 `MinRenderedAlpha`·퇴장 마지막 프레임 처리로 이미 해결해 두었다.
- `UiSprites`는 절차 생성 9-slice 스프라이트(`RoundedWindow`/`RoundedControl`/`Circle`/`Shadow`)를 1px 안티에일리어싱으로 만든다.
- asmdef: `OpenMascotAI.Layout`은 `Localization`만 참조하고 `Characters`를 참조하지 않는다 → `Characters`에 `Layout` 참조를 추가해도 순환이 생기지 않는다.

## 2. 아키텍처

```
Layout asmdef (순수·테스트 대상)
  UiTheme                   + 감정 색 토큰 5개
  ThinkBalloonGeometry      꼬리 방향 → 꼬리 위치·회전, 이미지 영역 계산 (순수 static)

Characters asmdef (순수·테스트 대상)
  Ui/EmotionCardPalette     슬롯 → 테두리 색 (UiTheme 토큰 참조)

GUI (Assembly-CSharp)
  UiSprites                 + Triangle (절차 생성 AA 삼각형)
  ThinkBalloonView          카드 구성·표시/숨김·감정 적용 (MonoBehaviour)
  UiRuntimeBootstrap        ThinkBalloonView 배선
  PanelManager              ThinkPanel 직접 SetActive(false) → View.Hide()

Live2D
  EmotialController         think.SetActive/ApplyBalloonSprite → View 경유
```

데이터 흐름:

1. 부팅 시 `UiRuntimeBootstrap`이 `ThinkPanel`에 `ThinkBalloonView`를 붙이고 `SatelliteLayoutEngine`·`LogController`·`CharacterHost`를 넘긴다. View가 `Awake`에서 카드 자식들을 만들고 `ThinkPanel.sizeDelta`를 카드 크기로 맞춘다.
2. 감정 도착 → `EmotialController`가 `view.Show(slot, sprite)` 호출.
   - 패널이 꺼져 있었으면 `ThinkPanel.SetActive(true)` → `Card`의 `WindowAnimator.OnEnable` → 페이드+팝 재생.
   - 이미 켜져 있으면 애니메이션 없이 이미지·테두리 색만 교체.
3. 매 `LateUpdate`(View) — `engine.CurrentSpeechSide`가 직전 값과 다르면 꼬리 위치·회전만 갱신.
4. 숨김 → `view.Hide()` → `Card`의 `WindowAnimator.Hide(onHidden: ThinkPanel.SetActive(false))`.

## 3. 카드 구조

`ThinkPanel` 자식으로 런타임에 만든다. **기존 `ThinkCharacterImage`는 삭제하지 않고 `Card` 아래로 옮긴다** — `EmotialController.thinkBalloonImage`의 씬 직렬화 참조를 보존하기 위해서다.

```
ThinkPanel                 sizeDelta = CardSize (View가 런타임 설정), 루트 Image는 계속 비활성
  └ Card                   stretch(부모 꽉 채움) + CanvasGroup + WindowAnimator
      ├ Shadow             UiSprites.Shadow,        offset  +12 사방, y −3, 알파 0.45
      ├ Border             UiSprites.RoundedWindow, stretch,           color = 감정색
      ├ Fill               UiSprites.RoundedWindow, stretch − 2px 사방, color = UiTheme.Surface
      ├ TailBorder         UiSprites.Triangle,      18 × 8
      ├ TailFill           UiSprites.Triangle,      18 × 8, 카드 안쪽으로 TailFillShift(2.7px) 이동
      └ ThinkCharacterImage  기존 오브젝트 — stretch − Padding, preserveAspect = true
```

- 그리기 순서 = 형제 순서(뒤가 위). 그림자 → 테두리 → 채움 → 꼬리 → 이미지.
- `TailFill`이 `Border`의 밑변 구간을 덮어 이음매가 보이지 않는다(꼬리는 카드 **위**에 그린다).
- 모든 `Image.raycastTarget = false`.

### 3.1 치수 상수 (`ThinkBalloonGeometry`)

| 이름 | 값 | 비고 |
|---|---|---|
| `CardSize` | 168 × 152 | `ThinkPanel.sizeDelta`와 동일 |
| `Padding` | 12 | 이미지 영역 = 144 × 128 (현재 표시 크기 150 × 132.65와 유사) |
| `TailBase` / `TailHeight` | 18 / 8 | 높이는 `SatelliteLayoutEngine.Spacing`(8)과 같게 두어 꼬리 끝이 캐릭터 바운즈에 닿는다 |
| `BorderWidth` | 2 | `Border`/`Fill` 두께와 동일 |
| `TailFillShift` | 2.7 | `TailFill`을 카드 쪽으로 미는 거리. 빗변에 수직 2px가 남도록 = `BorderWidth / sin(α)`, α = 빗변과 축이 이루는 각 (밑변 18·높이 8 → 법선 (8, 9)/√145, 계수 0.747 → 2 / 0.747 ≈ 2.7) |
| `TailBottomOffset` | 36 | 카드 아래쪽에서 꼬리 중심까지 |
| `ShadowSpread` / `ShadowDrop` | 12 / 3 | |

- 꼬리는 `ThinkPanel` rect **밖으로** 삐져나온다(마스크 없음 → 정상 렌더). 패널 rect는 카드 크기 그대로라 **아래 대화 말풍선과 정렬 모서리가 정확히 맞는다.**
- 카드는 `Card.localScale`로만 팝을 받고, `ThinkPanel.localScale`은 엔진이 계속 소유한다 → 레이아웃 지터 없음.

### 3.2 꼬리 방향 (`ThinkBalloonGeometry`, 순수)

```csharp
public readonly struct TailPlacement { public Vector2 AnchoredPosition; public float ZRotation; }

/// side = 스택이 캐릭터의 어느 쪽에 있는지(SatelliteLayoutEngine.CurrentSpeechSide).
/// Right(캐릭터 오른쪽에 스택) → 꼬리는 왼쪽을 향한다. Left → 오른쪽.
public static TailPlacement Tail(HorizontalSide side, bool border);
```

- 기준 삼각형은 **위를 향한다**(`Triangle` 스프라이트). z를 `+90°` 돌리면 왼쪽(CCW), `-90°`면 오른쪽을 향한다.
- 앵커는 `Card` 중심 기준. 왼쪽 꼬리: `x = -(CardSize.x/2 + TailHeight/2)`, 오른쪽 꼬리: 부호 반전. `y = -(CardSize.y/2) + TailBottomOffset`.
- `TailFill`은 같은 위치에서 카드 쪽으로 `TailFillShift`(2.7px)만큼 이동 — 바깥 두 빗변에 수직 2px 테두리가 남고, 밑변 쪽은 카드에 묻힌다.

### 3.3 `UiSprites.Triangle` (신규)

```csharp
public static Sprite Triangle => _triangle ??= MakeTriangle(32);
```

- 위를 향하는 이등변삼각형. 밑변 = 텍스처 폭, 꼭짓점 = 상단 중앙.
- 기존 `RoundedAlpha`와 같은 결의 1px 커버리지 안티에일리어싱(각 픽셀 중심에서 두 빗변까지의 부호 거리 → `Clamp01(d + 0.5)`).
- 9-slice 아님(`border = Vector4.zero`) — 삼각형은 늘리면 모양이 유지되므로 단순 스트레치.

## 4. 감정 색

### 4.1 토큰 (`UiTheme`)

```csharp
// 감정 카드 테두리 — 감정별 색 강조(스펙 2026-09-16 §4)
public static readonly Color EmotionIdle    = SurfaceBorder;                     // #3A3E52
public static readonly Color EmotionHappy   = new(1f,     0.706f, 0.302f, 1f);   // #FFB44D
public static readonly Color EmotionSad     = new(0.353f, 0.663f, 0.902f, 1f);   // #5AA9E6
public static readonly Color EmotionAngry   = new(1f,     0.373f, 0.341f, 1f);   // #FF5F57
public static readonly Color EmotionLoading = Accent;                            // #7C5CFF
```

`Warning`·`Danger`와 값이 겹치는 것이 있어도 **별도 토큰으로 둔다** — 의미(주의/오류)와 용도(감정)가 달라 한쪽을 바꿔도 다른 쪽이 따라가면 안 된다.

### 4.2 매핑 (`Characters/Ui/EmotionCardPalette`, 순수 static)

```csharp
public static Color BorderFor(string slot);   // EmotionImageSlots.All 5종, 그 외/빈 값 → EmotionIdle
```

- `Characters.asmdef`의 `references`에 `OpenMascotAI.Layout`을 추가한다(Layout → Characters 참조 없음 → 순환 없음).
- 색을 직접 들고 있지 않고 `UiTheme` 토큰만 가리킨다(디자인 토큰 단일 출처 유지).

## 5. `ThinkBalloonView` (GUI, MonoBehaviour)

```csharp
public void Bind(SatelliteLayoutEngine engine, LogController log, CharacterHost host);
public void Show(string slot, Sprite sprite);   // 표시 + 감정 적용
public void ApplyEmotion(string slot, Sprite sprite);  // 이미 표시 중일 때 이미지·색만 교체
public void Hide();                             // 페이드 아웃 후 ThinkPanel 비활성
public bool IsShown { get; }
```

- `Awake`: 카드 자식 생성(멱등 — 이름으로 찾아 있으면 재사용), `ThinkPanel.sizeDelta = CardSize`, `ThinkCharacterImage`를 `Card` 아래로 이동·`preserveAspect = true`·stretch−`Padding`.
  - 씬 초기 상태를 믿지 않는다 — 크기·앵커·`preserveAspect`·`raycastTarget`을 전부 코드에서 정렬한다.
- `Show(slot, sprite)`: 꺼져 있었으면 `ThinkPanel.SetActive(true)` + `Card.SetActive(true)`(→ `WindowAnimator.OnEnable`이 등장 재생). 이미 켜져 있으면 `ApplyEmotion`만.
- `ApplyEmotion(slot, sprite)`: `Border.color = TailBorder.color = EmotionCardPalette.BorderFor(slot)`, `ThinkCharacterImage.sprite = sprite`(null이면 이미지 유지 — 현재 동작과 동일). **애니메이션 재생 없음.**
- `Hide()`: 켜져 있으면 `animator.Hide(() => ThinkPanel.SetActive(false))`. 꺼져 있으면 no-op.
- `LateUpdate`: `engine.CurrentSpeechSide`가 직전 값과 다를 때만 `ThinkBalloonGeometry.Tail`로 꼬리 2개를 재배치(`SatelliteLayoutEngine`의 유휴 절감 원칙과 동일 — 변화 없으면 아무것도 안 한다).

## 6. 소비처 수정

- `EmotialController`
  - `thinkBalloonImage`(직렬화 필드)와 `ApplyBalloonSprite`는 남기되, 표시 제어를 `_balloonView`로 옮긴다: `think.SetActive(true)` + `ApplyBalloonSprite` → `_balloonView.Show(slot, sprite)`, `think.SetActive(false)` → `_balloonView.Hide()`.
  - `OnEmotionImageChanged`(설정 카드에서 슬롯 이미지 교체) → `_balloonView.ApplyEmotion(slot, sprite)` — 애니메이션 없이 갈아 끼움.
  - View가 없으면(에디터 단독 실행 등) 기존 `SetActive` 경로로 폴백 — 로그 1줄.
- `PanelManager`의 `panels[ThinkPanel].SetActive(false)` → View가 있으면 `Hide()`.
- `UiRuntimeBootstrap`: `emotion` 참조 취득 직후 `ThinkBalloonView`를 붙이고 `Bind`. `ClickThroughController` 등록은 **하지 않는다**(현행 유지) — 근거 주석을 "루트 Image가 꺼져 있어서"에서 "카드 그래픽이 전부 `raycastTarget=false`라서"로 갱신한다.

## 7. 오류 처리

| 상황 | 동작 |
|---|---|
| `ThinkPanel` 없음(씬 파손) | `UiRuntimeBootstrap`이 경고 1줄, View 미부착. 감정 표시 없음(기존과 동일) |
| `ThinkCharacterImage` 없음 | View가 같은 이름으로 새로 만들고 경고 1줄 |
| 슬롯이 빈 값·미지 문자열 | `EmotionCardPalette` → `EmotionIdle` 테두리 |
| 스프라이트 null(해결 실패) | 직전 이미지 유지(현재 동작과 동일), 카드는 그대로 표시 |
| `Hide` 중 재표시 | `WindowAnimator.Show()`가 현재 알파에서 이어받아 등장 재생(스냅 없음) |
| 외부에서 `ThinkPanel.SetActive(false)` 직접 호출 | `WindowAnimator.OnDisable`이 알파·스케일을 원복 — 다음 표시 정상 |

## 8. 테스트

### EditMode 신규

- `ThinkBalloonGeometryTests` (Layout 스위트)
  - `Tail(Right, …)` → 스택이 캐릭터 오른쪽 = 꼬리는 왼쪽 → 회전 `+90°`, x 음수(카드 왼쪽 밖), y = `-CardSize.y/2 + TailBottomOffset`
  - `Tail(Left, …)` → 회전 `-90°`, x 양수, y 동일
  - `border:false`(TailFill)는 `border:true`보다 카드 중심 쪽으로 정확히 `TailFillShift`만큼 가깝다(좌·우 양쪽)
  - 이미지 영역 = `CardSize − 2*Padding`
- `EmotionCardPaletteTests` (Characters 스위트)
  - 5슬롯 각각 기대 토큰과 일치(`UiTheme` 값 참조 — 리터럴 중복 금지)
  - 빈 문자열·null·미지 문자열 → `EmotionIdle`
  - 대소문자가 다른 슬롯 문자열은 `EmotionImageSlots`가 정규화하는 지점 밖이므로 **정확 일치만 인정**하고 그 외는 Idle(현 슬롯 상수는 전부 정확 문자열로 전달된다)
`UiSprites.Triangle`은 단위 테스트하지 않는다 — `UiSprites`는 `Assembly-CSharp`(GUI)에 있고 EditMode 테스트 어셈블리 10개 중 여기를 참조하는 것이 없다(새 테스트 어셈블리를 만드는 것은 이 변경의 범위를 넘는다). 모양은 §8 수동 항목 10으로 확인한다.

기준선: main 1969건 중 1968 통과(실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`는 서드파티 기존). 이 스펙 구현 후 1984건 중 1983 통과(신규 15건).

### 수동 실빌드 (PlayerBuild.Win64)

1. 감정 5종(평상·기쁨·슬픔·화남·생각중)에서 테두리 색이 §4 표대로 바뀐다.
2. 캐릭터를 화면 좌↔우로 드래그해 스택이 반대쪽으로 넘어갈 때 꼬리도 따라 뒤집힌다.
3. 카드가 뜰 때 페이드+팝이 보이고, **흰색 번쩍임이 없다**(투명 창).
4. **카드 위를 클릭하면 바탕화면이 눌린다**(클릭스루 유지). 카드 위에서 드래그해도 창이 잡히지 않는다.
5. 설정창·로그창을 열면 카드가 사라지고, 닫고 다시 대화하면 정상 표시된다.
6. 설정 > 캐릭터 > 감정 이미지에서 슬롯 이미지를 바꾸면 카드 안 이미지가 즉시 바뀐다(카드는 다시 튀어나오지 않는다).
7. 캐릭터 크기 배율을 바꾸면 카드도 같은 비율로 커지고, 대화 말풍선과의 간격·정렬이 유지된다.
8. 대화 말풍선이 함께 떠 있을 때 카드의 좌/우 정렬 모서리가 말풍선과 일치한다.
9. 꼬리 삼각형의 빗변이 매끄럽고(안티에일리어싱), 카드 테두리와 꼬리 테두리 사이에 이음매·색 끊김이 없다.
10. 디버그 탭 측정 모드로 유휴 CPU/프레임이 변경 전과 유의미하게 다르지 않은지 확인(카드는 변화가 없으면 아무것도 하지 않아야 한다).

## 9. 범위 밖 (명시)

- 채팅 로그의 32px 원형 프로필 — 지금도 배경(원형 마스크)이 있어 어색하지 않다.
- 대화 말풍선(`TalkingPanel`)과 한 덩어리로 합치기 — 말풍선은 크기·스크롤·폰트 설정이 따로 있어 이번 범위로는 과하다(시안 3번, 사용자가 1번 선택).
- 감정색 배경 틴트·빛무리(시안 ③) — 사용자가 넣은 커스텀 이미지 색과 부딪칠 수 있어 제외.
- 배경 on/off 전용 설정 — 기존 `설정 > 캐릭터 > 감정 말풍선 표시`(`character.thinkBalloon`)가 전체를 켜고 끈다.
- 옛 `think_balloon_reverse.png` 삭제 — 이번 변경으로 참조가 완전히 끊기지만, 에셋 정리는 별건으로 둔다.

## 10. UI 문구

새로 화면에 보이는 문구가 없다 — i18n 게이트(`scripts/i18n`) 대상 변경 없음. 코드 안 한국어 주석·오브젝트 이름에는 `// loc-ignore`를 단다.

## 11. 구현 중 확정된 사항 (스펙 대비)

계획서 "스펙 대비 조정" 5건에 더해, 구현·검토 과정에서 다음이 확정됐다.

| 항목 | 내용 |
|---|---|
| `SatelliteLayoutSolver.DefaultSpacing` 신설 | 위성 간격 리터럴 `8f`가 `SatelliteLayoutEngine.Spacing`과 `ThinkBalloonGeometry.TailHeight` 두 곳에 흩어져 있어 한쪽만 바꾸면 조용히 어긋났다. Layout asmdef에 상수 하나로 모으고 엔진 필드 초기값이 이를 참조하게 했다. 꼬리 높이는 리터럴 8f로 두되 테스트가 두 값을 교차 비교한다 |
| `ThinkBalloonView.OnEnable` | `Hide` 완료 뒤 `Card`가 꺼진 채 남아, `Show()`를 거치지 않고 `ThinkPanel`만 켜는 경로가 **빈 패널**을 만들었다. 패널이 켜지는 모든 경로에서 Card를 되살린다 |
| `_hiding` + `WindowAnimator.Show()` 되감기 | 퇴장 페이드(0.12초) 중 `Show()`가 들어오면 두 활성화 분기가 모두 걸리지 않아 퇴장이 완주, 방금 띄우라고 한 카드가 사라졌다. 퇴장 중일 때만 되감는다 |
| `raycastTarget` 1회 스윕 | 클릭스루 계약이 "`MakeImage`를 써야만 지켜진다"는 관습에 의존했다. `EnsureBuilt` 말미에 `Card` 하위 전체 `Graphic`을 쓸어 계약으로 굳혔다 |
| 패널 anchor/pivot 고정 | `EnsureBuilt`가 `ThinkPanel`의 anchor·pivot도 `(0,0)`으로 못 박는다 — 엔진이 그 전제로 `position`을 찍으므로 씬 베이크에 기대지 않는다 |
| `IsShown` 신설 | `ThinkPanel.activeSelf`는 퇴장 페이드 동안 아직 true라 표시 판정으로 쓸 수 없다. `EmotialController.IsThinkPanelActive()`가 이를 쓴다 |
| `BorderWidth` 이름 | 스펙 §3.1의 `TailBorderWidth`는 카드 본체 테두리에도 쓰이므로 `BorderWidth`로 부른다 |
| 코너 테두리 두께 | `Border`/`Fill`이 같은 반경 12 9-slice라 직선 2px·코너 대각 2.83px이다. 정확히 맞추려면 Fill 전용 반경 10 스프라이트가 필요한데, 0.83px 차이는 수동 실측에서 눈에 띌 때 처리하기로 했다 |
| 그림자 제거(2026-10-12) | 실측에서 카드 그림자(§3 `Shadow`, 사방 +12·y −3·알파 0.45)가 캐릭터·배경과 따로 튀어 보여 **그림자 계층을 뺐다**. `ThinkBalloonGeometry.ShadowSpread/ShadowDrop` 상수도 삭제. 그리기 순서는 테두리 → 채움 → 꼬리 → 이미지 |
