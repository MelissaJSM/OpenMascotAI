# Live2D 클라이언트 UI 전면 재구축 설계

날짜: 2026-08-09
상태: 사용자 승인 완료 (브레인스토밍 세션 기반)
대상: ProjectLucia Unity 클라이언트 (데스크톱 투명 오버레이 마스코트)

## 1. 배경과 문제

사용자 불편 신고 7건과 조사로 확인된 근본 원인:

| # | 불편 | 근본 원인 |
|---|---|---|
| 1 | 캐릭터 이동이 불편 | 드래그 중 UI 미갱신(종료 시 스냅), 임계값 사실상 1px, 경계 개념 없음 |
| 2 | 클릭 영역이 사각형 | `CubismRaycastable` 163개 전부 `Precision: 0`(BoundingBox), 클릭스루 판정도 캔버스 사각형 |
| 3 | 크기 조절 불편 | 슬라이더 전용, 가산식 스케일(`+size*150`), 피벗 기준 확대로 위치 틀어짐 |
| 4 | 아이콘 배치 부적절 | 씬 하드코딩 좌표 + 설정창 열림 여부 분기 하드코딩 |
| 5 | 아이콘 페이드 어색 | 선형 보간뿐, 개별 rect hover 판정이라 틈새 깜빡임 |
| 6 | UI 패널 배치 부적절 | 전 패널이 "캐릭터 바운드 기준 하드코딩 오프셋" |
| 7 | 말풍선 화면 이탈 | 스크린 경계 참조 코드가 배치 경로에 전무, 방향 고정, 표시 시점 재계산 없음 |

구조적 뿌리: 월드스페이스 캔버스(`TotalCanvas`) 통째를 Live2D 바운드에 이동·리사이즈하는
`Live2DButtonPosition.UpdateUIElementPositionAndSize()` 설계.

조사로 발견된 추가 결함 (본 공사에서 함께 수리):
- `CanvasBoundsChecker.IsMouseOverButton`이 루프에서 매 버튼 덮어써져 마지막 버튼 결과만 남음
- `FadeController._running` 딕셔너리가 완료 후 정리 안 돼 파괴된 키 누적
- `SetScaleRecursive`가 이름과 달리 1단계만 순회
- 파츠 화이트리스트가 빈 배열이라 기능 전체 무력화
- 설정 변경이 이벤트 없이 매 프레임 폴링으로만 반영
- 아이콘 판별이 문자열 하드코딩(`"VADDetector"` 등)

## 2. 확정된 요구사항 (사용자 결정)

1. **전체 구조: 하이브리드** — 말풍선·상태표시·빠른 액션 아이콘은 캐릭터 곁(위성형), 설정/로그는 독립 드래그 창
2. **말풍선: 자동 플립 + 경계 클램프** — 빈 공간 쪽으로 좌/우·상/하 자동 전환, 꼬리가 캐릭터 지향
3. **입력창: 말풍선과 세트** — [SPEECH] 클러스터로 함께 이동
4. **비주얼: 기존 유지** — 스프라이트·색감 그대로, 레이아웃·동작만 재작성
5. **크기 조절: Ctrl+휠 줌 + 슬라이더 병행** — 곱셈식 스케일, 발밑 고정
6. **아이콘: 캐릭터 근접 시 그룹 전체 표시** — 이징 페이드 + 지연 숨김
7. **드래그: 완전 자유** — 화면 밖 이탈 허용, 재시작 시 화면 밖이면 중앙 복구 유지, 위치 초기화 메뉴 추가
8. **터치: 실루엣 판정 + 파츠별 반응** — 파츠 그룹→모션 매핑
9. **캔버스: Screen Space Overlay 전환** — 월드스페이스 추종 구조 폐기
10. **전방 호환: 캐릭터 교체 시스템 대비** — 레이아웃·히트는 캐릭터 비의존, 캐릭터 고유 데이터는 프로필 에셋으로 분리

## 3. 아키텍처

### 3-1. 컴포넌트 구성 (신규/대체)

```
CharacterScreenBoundsProvider (신규)
  Live2D 바운드 → Camera.WorldToScreenPoint → 스크린 Rect. 매 프레임 캐시 1회 계산.
  캐릭터 비의존: GameManager가 주는 현재 모델 참조만 사용.

SatelliteLayoutSolver (신규, 순수 C# — MonoBehaviour 아님)
  입력: 캐릭터 스크린 Rect, 화면 크기, 각 요소 크기, 현재 플립 상태
  출력: 각 슬롯([SPEECH] 클러스터, [ICONS], [STATUS])의 스크린 좌표 + 플립 방향
  규칙: 열린 방향 판정 → 클러스터 스택 배치 → 플립 히스테리시스 → 개별 클램프
  Unity API 무의존 → EditMode 단위 테스트 대상.

SatelliteLayoutEngine (신규, MonoBehaviour)
  Solver 결과를 RectTransform에 적용. 매 프레임 실행(드래그 중 실시간 추종).
  말풍선 꼬리 방향/피벗 전환 담당.

DraggableWindow (신규, MonoBehaviour)
  설정창/로그창용. 타이틀바 드래그, 화면 안 클램프, PlayerPrefs 위치 저장/복원.
  최초 표시 위치는 캐릭터 옆 빈 공간(Solver의 열린 방향 재사용).

CharacterHitService (신규 — CubismHitTest의 히트 판정 부분 대체)
  2단계 판정: CubismRaycaster AABB 1차 → 통과 후보만 Triangles 정밀 판정.
  Triangles용 vertices/triangles 배열은 모델 로드 시 1회 캐싱(SDK 원본 무수정).
  CubismRaycastable Precision은 씬 수정 없이 모델 초기화 시 런타임 일괄 설정.
  매 프레임 전체 레이캐스트(구 PerformClick(true) 디버그 경로)는 제거.

ClickThroughController (신규 — CanvasBoundsChecker의 클릭스루 역할 대체)
  창 클릭 가능 영역 = 캐릭터 실루엣 히트 ∪ 표시 중인 UI 패널 Rect 목록.
  TransparentApp.SetWindows() 토글은 유지, 판정만 교체.
  실루엣 판정은 CharacterHitService 결과 재사용(프레임당 1회).

IconVisibilityController (신규 — CanvasBoundsChecker의 페이드 역할 대체)
  근접 판정: 캐릭터 스크린 Rect + 여유 마진(기본 80px, 상수로 조정 가능).
  그룹 단위 페이드(이징 커브), 숨김은 0.7초 지연(히스테리시스).
  IsIconFade 모드 재정의: 0=항상 표시, 1=상태등 상시+나머지 근접, 2=전부 근접 시.
  아이콘 식별은 문자열 대신 enum/직렬화 필드.

CharacterDragController (신규 — CubismHitTest의 드래그 부분 대체)
  임계값: 4px(스크린 픽셀 기준, DPI 곱). 이동 범위 무제한.
  드래그 중에도 LayoutEngine이 매 프레임 따라옴(별도 처리 불요).
  종료 시 PlayerPrefs 저장(기존 키 유지).

CharacterScaleController (신규 — Live2dSize 대체)
  scale = baseScale * factor (곱셈식). factor 범위 [0.3, 3.0].
  발밑 고정: 스케일 변경 전후 발밑 스크린 좌표 보존하도록 position 보정.
  입력: Ctrl+휠(캐릭터 실루엣 위에서만) + 기존 슬라이더. 양쪽 동일 값 수렴.
  SetCharacterRatio()의 3회 스케일 갈아끼우기/매직넘버(150, 7.5) 제거.

CharacterProfile (신규, ScriptableObject — 교체 시스템 대비)
  파츠 그룹 정의(드로어블 ID 목록: 머리/얼굴/몸/기타), 파츠→터치 모션 매핑,
  기본 스케일. 현재 캐릭터용 프로필 1개 제작. 추후 캐릭터 추가 = 프로필 추가.
```

### 3-2. 폐기/축소되는 기존 코드

- `Live2DButtonPosition`: 배치 로직 전체 폐기(파일 삭제 또는 바운드 계산만 남김)
- `CanvasBoundsChecker`: 3개 컨트롤러로 분해 후 삭제
- `CubismHitTest`: 히트/드래그/클릭이 신규 컴포넌트로 이관, 잔여 삭제
- 씬의 UI 하드코딩 좌표 의존: TotalCanvas를 Screen Space Overlay로 전환하며 재배치

### 3-3. 데이터 흐름 (프레임 단위)

```
Update 순서 (Script Execution Order로 고정):
1. CharacterScreenBoundsProvider — 스크린 Rect 계산·캐시
2. CharacterHitService — 마우스 위치 실루엣 판정(1회)·캐시
3. CharacterDragController / CharacterScaleController — 입력 처리, 모델 Transform 갱신
4. SatelliteLayoutEngine — Solver 호출, 위성 UI 배치
5. IconVisibilityController — 근접 판정, 페이드 상태 갱신
6. ClickThroughController — 실루엣 ∪ 패널 Rect로 WS_EX_TRANSPARENT 토글
```

말풍선/이모지 표시 시점(`PanelManager.ResponseTextProcess`, `EmotialController`)에는
별도 재배치 호출이 불필요 — LayoutEngine이 매 프레임 돌기 때문. 단 텍스트 크기 변경으로
말풍선 높이가 변하면 해당 프레임 `Canvas.ForceUpdateCanvases()` 후 배치.

### 3-4. 설정·저장 연동

- 기존 PlayerPrefs 키(`Live2D_X/Y/Z`, `Live2DSizeValue`, IconFade) 호환 유지.
  스케일 값은 구 가산식 값 → 신 factor로 1회 마이그레이션(로드 시 변환).
- 신규 키: 설정창/로그창 위치, 플립 히스테리시스 없음(상태 저장 불필요).
- 설정 변경(IconFade 등)은 폴링 대신 `SettingData` 변경 이벤트(C# event) 도입.

## 4. 오류 처리

- `Camera.main` null(씬 전환 직후): Provider가 안전 탈출, 위성 UI 해당 프레임 스킵.
- 모델 미로드 상태: LayoutEngine 전체 비활성(기존 GameManager 초기화 순서 준수).
- PlayerPrefs 손상값(NaN/화면 밖 창 위치): 기본 위치로 복구.
- 재시작 시 캐릭터가 완전히 화면 밖이면 중앙 복구(기존 `SaveController` 로직 유지).
- 우클릭 메뉴에 "위치 초기화" 항목 추가(위치·스케일 기본값 복원).

## 5. 테스트 전략

- **EditMode 단위 테스트**: `SatelliteLayoutSolver`(플립 판정·클램프·스택 배치·히스테리시스),
  스케일 factor 변환·발밑 보정 계산, 근접 판정 로직. 순수 C#이므로 완전 커버 가능.
- **PlayMode 테스트**: 컴포넌트 배선(참조 누락), 이벤트 발화, PlayerPrefs 마이그레이션.
- **빌드 스모크 체크리스트** (투명 윈도우는 에디터에서 미동작이므로 실빌드 필수):
  1. 캐릭터 우측 하단 모서리 배치 → 말풍선·입력창 전부 화면 안에 플립 표시
  2. 캐릭터 실루엣 클릭 → 모션, 실루엣 밖 사각형 영역 클릭 → 바탕화면 통과
  3. 드래그 중 위성 UI 실시간 추종(스냅 없음)
  4. Ctrl+휠 줌 — 발밑 고정 확인, 슬라이더와 값 일치
  5. 근접 시 아이콘 그룹 페이드 인, 이탈 0.7초 후 아웃, 틈새 깜빡임 없음
  6. 설정창 드래그 이동 → 재시작 후 위치 복원
  7. 말풍선 위 클릭이 데스크톱으로 통과되지 않음
  8. 머리/몸 터치 시 파츠별 모션 차이 확인

## 6. 구현 순서(개요 — 상세는 별도 구현 계획 문서)

1. 순수 계산부: `SatelliteLayoutSolver` + 단위 테스트
2. 캔버스 전환 + `SatelliteLayoutEngine` + `CharacterScreenBoundsProvider`
3. 히트/클릭스루: `CharacterHitService` + `ClickThroughController` + 런타임 Precision 설정
4. 이동/크기: `CharacterDragController` + `CharacterScaleController` + 마이그레이션
5. 아이콘: `IconVisibilityController` + 페이드 이징
6. 독립 창: `DraggableWindow` + 설정/로그 이관
7. 파츠 터치: `CharacterProfile` + 매핑
8. 구코드 제거·버그 수리 마무리 + 빌드 스모크

## 7. 캐릭터 교체 시스템 전방 호환성

- 레이아웃·히트·클릭스루·드래그·스케일은 전부 "현재 모델 참조 + 바운드"만 소비 → 모델 교체 무영향.
- Precision 설정이 런타임이므로 새 모델도 자동 적용.
- 캐릭터 고유 데이터(파츠 매핑, 터치 모션, 기본 스케일)는 `CharacterProfile` 에셋으로 격리.
- 교체 시스템 구현 시 필요한 작업 = 모델 로드 파이프라인 + 프로필 1개 추가. 본 설계와 충돌 없음.
