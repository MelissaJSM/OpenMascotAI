# 캐릭터 우클릭 컨텍스트 메뉴 — 설계

작성일: 2026-08-19

## 배경

트레이 아이콘을 클릭·우클릭하면 13개 항목의 메뉴가 나온다. 마스코트는 화면 한가운데
눈앞에 떠 있는데, 같은 메뉴를 쓰려면 매번 화면 구석의 트레이까지 가야 한다.
캐릭터 위에서 우클릭하면 같은 메뉴가 나오게 한다.

현재 캐릭터 우클릭은 아무 동작도 없다. 좌클릭만 드래그(이동)와 터치 모션에 쓰인다.

## 이미 갖춰진 것

- **`CharacterHitService.IsPointOnCharacter(screenPos)`** — 실루엣 단위 히트 테스트.
  2D(Live2D 드로어블 메시)와 3D(VRM, `TryHitVrm`)를 **한 API로** 처리한다.
  `ClickThroughController`·`CharacterDragController`·`CharacterScaleController`가 이미 쓴다.
- **`ClickThroughController`** — 커서가 캐릭터 위일 때 투명 창을 인터랙티브로 만든다.
  즉 우클릭 이벤트는 이미 앱까지 도달한다. 추가 작업 없음.
- **`TrayMenuModel.Build(TrayMenuActions)`** — 메뉴 항목의 단일 정의.
  Win32 비의존이라 EditMode 테스트 대상이며, 배선 누락 시 예외를 던지는 불변식 검증이 있다.
- **`ContextMenu`** — 커서 위치 다크 메뉴. 지금은 채팅 로그 행 우클릭에만 쓰인다.
  화면 경계 클램프, 바깥 클릭/ESC/우클릭/휠클릭 닫기, 연 프레임의 잔여 입력 무시
  (`ContextMenuCloser._openFrame`)까지 되어 있다.

## 결정 사항

| 항목 | 결정 | 이유 |
|---|---|---|
| 메뉴 렌더러 | 인게임 다크 메뉴 (`ContextMenu` 확장) | 앱의 다크 테마·채팅 로그 메뉴와 일관. 네이티브 Win32 메뉴는 OS 기본 밝은 스타일이라 따로 논다 |
| 항목 구성 | 트레이와 완전히 동일 | `TrayMenuModel` 하나를 공유해 divergence가 원천적으로 불가능. "어디에 뭐가 있더라" 혼란 없음 |
| 반응 영역 | 캐릭터 실루엣만 | 좌클릭 드래그·터치 모션과 같은 판정. 투명 여백은 바탕화면 우클릭이 그대로 통과 |
| 재열기 | 우클릭 토글 (열려 있으면 닫힘) | 순서 의존 제거. 아래 "재열기" 참조 |

## 아키텍처

```
UiRuntimeBootstrap ──소유──> TrayMenuActions ──┬──> TrayIconService   (네이티브 트레이)
                                               └──> 어댑터 ──> ContextMenu (캐릭터 우클릭)

CharacterContextMenuController ──콜백(ShowMenu)──> 위 어댑터
        └── 의존: CharacterHitService, ClickThroughController, CharacterDragController
```

항목 정의는 `TrayMenuModel` 한 곳뿐이다. 항목을 고치면 두 메뉴가 함께 바뀐다.

### ① `ContextMenu` 확장

지금 시그니처는 `(string label, Action run)[]`이라 토글·구분선을 표현할 수 없다.
중립 뷰모델을 도입한다:

```csharp
public readonly struct ContextMenuItem
{
    public string Label;    // null이면 구분선
    public Action Run;      // null이면 비활성(회색) — 기존 규약 유지
    public bool? Checked;   // null이면 체크 열 없음, true/false면 토글
}
```

`TrayMenuItem`을 직접 받지 않는다. 그러면 `ContextMenu`가 트레이 개념에 묶여
채팅 로그 용도와 엉킨다. 변환은 호출부의 어댑터가 맡는다.

기존 `(label, run)[]` 오버로드는 남겨 채팅 로그 호출부를 건드리지 않는다.

**체크 표시는 스프라이트로 그린다.** 폰트 글리프(`✓`, U+2713)는 폰트에 없으면
두부(□)가 된다 — 같은 날 `▶`(U+25B6)가 TMP 기본 폰트에 없어 베이크가 멈춘 전례가 있다.
체크 표시에 그 위험을 감수할 이유가 없다. `Assets/UI/Baked/Circle.png`를 켜짐 상태의
작은 점으로 쓰면 폰트 의존이 0이다.

구분선은 얇은 `Image` 한 줄. 항목 높이(`ItemHeight` 32)와 별도 높이를 쓴다.

### ② `CharacterContextMenuController` (신규)

위치: `Assets/Scripts/ProjectLucia/Live2D/` (`CharacterDragController` 옆 —
같은 입력 패턴·같은 가드를 쓴다. 폴더명은 레거시지만 2D/3D 공용이다).

*언제* 열지만 판단하고 *무엇을* 그릴지는 모른다. 열기 콜백을 주입받는다.

판정부는 순수 함수로 분리해 Unity 입력 없이 테스트한다:

```csharp
public static bool ShouldOpen(bool overUi, bool onCharacter, bool dragging, bool menuOpen)
    => !overUi && onCharacter && !dragging && !menuOpen;
```

드래그/누름 중 여부는 `CharacterDragController.IsPressing`(기존 공개 프로퍼티)을 쓴다.
좌클릭 down부터 up까지 참이므로 드래그 중과 단순 누름 중을 모두 덮는다 — 추가 작업 없음.

### ③ `UiRuntimeBootstrap` 조정

현재 `InstallTray` 내부에서 `TrayMenuActions`를 만들어 쓰고 버린다. 이를 밖으로 빼
트레이와 캐릭터 메뉴가 **같은 인스턴스 하나**를 공유하게 한다. 그래야 잠금 가드
(`unlocked()`)와 토글 상태 소스가 자동으로 따라온다.

메뉴 항목은 **열 때마다** `TrayMenuModel.Build(actions)`로 새로 만든다.
`IsChecked`가 그 시점에 평가되어야 체크 표시가 현재 상태를 반영한다.

## 동작 규칙

### 열기 조건

우클릭 down 시 아래가 **모두** 참일 때만 연다.

| 조건 | 이유 |
|---|---|
| `!overUi` | 설정창·팝업 위에서는 안 뜬다. `ClickThrough.IsPointerOverUi` + `EventSystem.IsPointerOverGameObject()` 2중 판정 — 드래그 컨트롤러와 동일 |
| `IsPointOnCharacter()` | 투명 여백에서는 안 뜬다 → 바탕화면 우클릭이 그대로 통과 |
| 드래그/누름 중 아님 | 좌클릭으로 캐릭터를 옮기는 중의 우클릭은 무시 |
| `!ContextMenu.IsOpen` | 아래 참조 |

### 재열기 — 우클릭은 토글처럼 동작

메뉴가 열린 상태에서 다시 우클릭하면 `ContextMenuCloser`도 같은 프레임에 그 입력을 보고
닫으려 한다. 컨트롤러가 동시에 열려고 하면 **실행 순서에 따라 결과가 달라지는** 코드가 된다.

규칙: **메뉴가 열려 있으면 컨트롤러는 열지 않는다.** 닫는 것은 `Closer`에게 맡긴다.
결과적으로 우클릭이 토글처럼 동작한다 — 열려 있으면 닫히고, 한 번 더 누르면 새 위치에 열린다.
커서를 옮겨 즉시 이동시키지는 못하지만 순서 의존이 없고 채팅 로그 메뉴와 감각이 같다.

### 닫기

기존 `ContextMenuCloser` 그대로 — 바깥 좌클릭 / ESC / 우클릭 / 휠클릭, 항목 실행 시.

### 잠금 — 이중 안전

1. `LockPanel`이 화면을 덮으므로 `overUi`에 걸려 **애초에 안 뜬다**
2. 설령 뜨더라도 각 액션의 `unlocked()` 가드가 차단한다 — 종료·재시작·도킹 토글만 동작

트레이와 완전히 같은 정책이다. `TrayMenuActions`를 공유하므로 자동으로 따라온다.

### 모달성

메뉴가 열린 동안 `ContextMenu`가 전체 화면 캐처를 깔아 **바탕화면 클릭이 막힌다.**
아무 데나 클릭하면 닫히므로 갇히지 않는다. 채팅 로그 우클릭 메뉴의 기존 동작과 동일하며
이번 작업으로 새로 생기는 제약이 아니다.

클릭스루 판정은 `ClickThroughController`의 EventSystem 폴백이 커버한다
(등록 목록 밖 런타임 UI 커버 규약 — `ContextMenu` 주석에 명시됨). 추가 작업 없음.

## 에러 처리

배선이 빠지면 조용히 죽는 대신 드러나게 한다 — `TrayMenuModel`의 불변식 검증과 같은 태도다.

- 필수 참조(히트 서비스·클릭스루·캔버스·폰트)가 없으면 `Debug.LogError` 후 컨트롤러 자기 비활성.
  조용한 no-op은 "우클릭이 왜 안 되지"로 이어지고 원인 추적이 어렵다.
- 캐릭터 미로드 상태는 정상 경로다 — `IsPointOnCharacter`가 false를 반환해 자연히 안 뜬다.

## 검증

### EditMode 테스트

- `ShouldOpen(overUi, onCharacter, dragging, menuOpen)` 진리표 — 4개 인자 조합
- 어댑터 변환: 구분선 → `Label == null`, 토글 → `Checked` 채워짐, 액션 → `Checked == null`
- `IsChecked` **지연 평가** — 상태를 바꾼 뒤 다시 만들면 체크가 따라오는지.
  이게 깨지면 체크 표시가 첫 값으로 굳는다
- 기존 `TrayMenuModel` 테스트는 그대로 유지

### 수동 스모크 (실앱)

1. 2D 캐릭터 우클릭 → 항목 13 + 구분선 3
2. 3D(VRM) 캐릭터 우클릭 → 동일
3. 투명 여백 우클릭 → 안 뜨고 바탕화면 메뉴가 뜸
4. 토글 4개(마이크·리얼톡·생각 모드·상태등)의 체크 표시가 현재 상태와 일치 / 클릭 시 반영
5. 드래그 중 우클릭 무시
6. 열린 상태에서 우클릭 → 닫힘
7. 설정창 위에서 우클릭 → 안 뜸
8. 잠금 중 — 설정을 눌러도 안 열리고 종료는 동작
9. 메뉴가 화면 가장자리에서 잘리지 않음 (기존 클램프 재사용)

## 범위 밖 (일부러 넣지 않음)

- 캐릭터 전용 항목(숨기기·위치 초기화) — 트레이와 동일 구성 유지
- 상태등·말풍선 우클릭 — 해당 UI의 고유 우클릭 동작을 나중에 넣기 어려워진다
- 서브메뉴 — 트레이에 없다
- 네이티브 Win32 메뉴 경로 — 인게임 메뉴로 결정됨
