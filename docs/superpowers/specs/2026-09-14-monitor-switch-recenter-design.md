# 표시 모니터 전환 뒤 캐릭터 위치 보정·"가운데로 불러오기" 설계 (2026-09-14)

> **구현 상태:** 브랜치 `feature/monitor-switch-recenter` 구현 완료(계획 `docs/superpowers/plans/2026-09-14-monitor-switch-recenter.md`). EditMode 1926/1927(기준선 서드파티 1건)·Win64 빌드 성공. main 병합(01512a8), 사용자 실측 확인(2026-09-14) — 완결.

## 1. 배경

증상: 주 모니터 = 가로, 보조 모니터 = 세로일 때 설정창(그래픽 탭 **표시 모니터**)에서 세로 모니터를 고르면 캐릭터가 화면 밖으로 사라진다. 가로 모니터끼리는 문제없다.

원인:

- 캐릭터 위치는 캐릭터별 상태(`characters.states`의 `posX/posY/posZ`)에 **월드 좌표(m)** 로 저장된다.
- 카메라(`Layout/CameraRig.cs`)는 원근 FOV 20°·거리 고정이라 z=0 평면의 보이는 **세로 높이가 2.3094m로 고정**되고, 보이는 가로폭은 `2.3094 × aspect`다. 가로 16:9 ≈ 4.1m(±2.05m), 세로 9:16 ≈ 1.3m(±0.65m).
- 표시 모니터를 바꾸면 `SettingController` → `TransparentApp.ApplyMonitorSelection()` → `MoveToDisplay` 코루틴이 창만 옮기고 해상도를 바꾼다. 캐릭터 위치는 다시 검사하지 않는다. 가로 모니터에서 |x| > 0.65m 자리에 두었다면 세로 모니터에서는 곧바로 화면 밖이다.
- 화면 밖 → 중앙 복구(`SaveController.LoadLive2DLocation()`)는 **기동 시(`GameManager.Start`)와 캐릭터 교체 시에만** 돈다.
- 기동 시에도 구멍이 있다: 표시 모니터가 저장돼 있으면 `MoveToDisplay`가 여러 프레임에 걸쳐 끝나는데, `GameManager.Start`의 `LoadLive2DLocation()`은 그보다 먼저 돌아 **이전(주 모니터) 해상도 기준**으로 판정한다. 그래서 세로 모니터를 저장해 둔 채 재기동해도 복구되지 않을 수 있다.

참고: 드래그 중 경계 없음(`CharacterDragController`, "범위 무제한 — 사용자 결정")은 이번 증상과 무관하며 유지한다. 중앙 복원 함수 `CharacterDragController.ResetPlacement()`는 이미 있으나 대화 로그 말풍선 우클릭 "위치 초기화"에만 연결돼 있다.

## 2. 목표

- **A.** 표시 모니터 이동이 끝난 뒤(설정 변경·기동 모두) 캐릭터 위치를 다시 검사해 화면 밖이면 중앙으로 옮긴다.
- **C.** 트레이 메뉴(= 캐릭터 우클릭 메뉴)에 **"가운데로 불러오기"** 를 추가한다.

## 3. 결정

| 항목 | 결정 | 이유 |
|---|---|---|
| 재검사 시점 | `MoveToDisplay` 완료 후, `Screen.width/height`가 목표 모니터 크기와 일치한 다음 | `SetResolution`은 프레임 지연 반영 — 이전 해상도로 판정하면 통과해 버린다(기동 시 구멍의 원인). |
| 재검사 방식 | 기존 `LoadLive2DLocation()` 재호출 | 저장 위치 적용 → 화면 밖이면 중앙, VRM 스프링본·바운즈 재캡처까지 기존 흐름 그대로. |
| 자동 복구 위치 저장 | **저장하지 않음** | 기존 기동 복구와 같은 규칙. 세로 모니터에선 중앙에 보이되, 가로 모니터로 돌아가면 원래 자리가 복원된다(사용자 확인 2026-09-14). |
| 비율 유지 재배치 | 하지 않음 | 좁은 세로 화면에서 결국 가장자리에 걸치는 경우가 생기고 복잡도 대비 이득이 적다(사용자 선택 A+C). |
| "가운데로 불러오기" 위치 | 트레이 "마스코트 보이기" 바로 아래 | 캐릭터 복구 계열 항목끼리 묶음. 캐릭터 우클릭 메뉴는 `ContextMenuModel.FromTray`로 자동 반영. |
| "가운데로 불러오기" 스케일 | **유지**(위치만 중앙) | 잃어버린 캐릭터를 불러오는 용도 — 로그 "위치 초기화"(스케일 1 복원 포함)와 구분(사용자 확인 2026-09-14). |
| "가운데로 불러오기" 저장 | 저장함(`ResetPlacement` 내부 `SavePosition`) | 사용자 명시 조작. |
| 잠금 중 | 비활성(`Act`) | 설정 파일 기록 동작 — 기존 잠금 규칙. |
| 드래그 범위 | 무제한 유지 | 기존 사용자 결정. |

## 4. 설계

### 4-1. 화면 밖 판정 순수 함수 (`Layout/PlacementRules.cs`, EditMode 테스트 대상)

- `SaveController.LoadLive2DLocation()` 안의 인라인 판정을 옮긴다.
- `public static bool IsOffScreen(float screenX, float screenY, int screenWidth, int screenHeight)` — `x < 0 || x > W || y < 0 || y > H`. NaN 입력은 `true`(비교가 전부 false로 통과하던 함정을 함수 안에서 막는다).
- `public static bool ResolutionApplied(int screenWidth, int screenHeight, int targetWidth, int targetHeight)` — 두 쌍이 같으면 `true`.
- `SaveController`는 `nanCorrupted || PlacementRules.IsOffScreen(screenResult.x, screenResult.y, Screen.width, Screen.height)`로 바꾼다(동작 동일).

### 4-2. 모니터 이동 완료 이벤트 (`Windows/TransparentApp.cs`)

- `public event System.Action DisplayMoved;` 추가(에디터 빌드에서도 선언은 존재, 발화는 플레이어 전용).
- `MoveToDisplay` 끝(창모드 경유 폴백 경로 포함, `UpdateCaptureRect()` 직후)에:
  1. `PlacementRules.ResolutionApplied(Screen.width, Screen.height, target.width, target.height)`가 참이 될 때까지 `yield return null`, 최대 30프레임.
  2. 30프레임을 넘기면 `Debug.LogWarning`(현재 `Screen` 크기·목표 크기)만 남기고 진행.
  3. `_moveRoutine = null` 후 `DisplayMoved?.Invoke()`.
- 새 이동 요청으로 이전 코루틴이 `StopCoroutine`되면 이전 코루틴은 발화하지 않는다 — 새 코루틴이 끝날 때 발화한다.
- 에디터에서는 `ApplyMonitorSelection`이 no-op이라 발화하지 않는다.

### 4-3. 재검사 배선 (`GUI/UiRuntimeBootstrap.cs`)

- `gm.TransparentApp`이 있으면 `DisplayMoved += () => gm.SaveController.LoadLive2DLocation();`
- 구독 시점 경합: 기동 시 모니터 이동 코루틴은 최소 수 프레임 걸리므로 `GameManager.Start` 안의 `UiRuntimeBootstrap.Install`이 먼저 구독한다. Intro 씬 중에 끝난 이동은 구독자가 없어도 무방하다 — Main 씬 `TransparentApp.Start`가 표시 모니터 저장 시 이동을 다시 시작한다.
- 위성 UI(말풍선 등)는 바운즈 변화로 자동 재배치되므로 추가 호출 없음.

### 4-4. "가운데로 불러오기" (`Layout/TrayMenuModel.cs`, `GUI/UiRuntimeBootstrap.Tray.cs`)

- `TrayMenuActions`에 `public Action CenterMascot;` 추가(요약 주석: 화면 밖으로 사라진 캐릭터를 현재 화면 중앙으로 — 스케일 유지·위치 저장).
- `Build()`: `Always("마스코트 보이기", …)` 바로 다음에 `Act("가운데로 불러오기", a.CenterMascot)`.
- `InstallTray`에 `CharacterDragController drag` 인자를 추가하고 `CenterMascot = () => { if (unlocked() && drag != null) drag.ResetPlacement(); }`로 배선한다. 호출부(`UiRuntimeBootstrap.cs`)는 이미 가진 `drag` 인스턴스를 넘긴다.
- `TrayMenuModelTests`: 라벨 순서 기대값에 항목 추가, 잠금 시 비활성 검사에 포함, 배선 누락(Execute null) 즉사 규칙은 기존 루프가 자동 적용.

## 5. 범위 밖

- 드래그 경계 제한, 놓을 때 가장자리 당겨 넣기.
- 비율 유지 재배치.
- 모니터 구성 변경(연결/분리)을 런타임에 감지하는 기능 — 표시 모니터 이동이 일어날 때만 재검사한다.

## 6. 검증

자동:

- 배치 컴파일 `error CS` 0.
- EditMode: `PlacementRulesTests`(가로 1920×1080 안/밖, 세로 1080×1920에서 x=1500 밖, 경계값 0·W·H 안, NaN 밖, `ResolutionApplied` 일치/불일치), `TrayMenuModelTests` 갱신.
- `PlayerBuild.Win64` 빌드 성공.

사용자 실측(주 = 가로, 보조 = 세로):

1. 가로 모니터에서 캐릭터를 오른쪽 끝 근처에 두고 설정에서 표시 모니터를 세로 모니터로 변경 → 캐릭터가 중앙에 보인다.
2. 그 상태로 재기동 → 캐릭터가 보인다.
3. 표시 모니터를 가로 모니터로 되돌림 → 원래 자리(오른쪽 끝 근처)가 복원된다.
4. 트레이 우클릭·캐릭터 우클릭 "가운데로 불러오기" → 크기 그대로 중앙으로 오고, 재기동해도 중앙이다.
5. 잠금 중 "가운데로 불러오기"가 회색이다.
