# 설정창 '디버그' 탭 설계 (디버그 오버레이·외부 로그 뷰어 대체)

날짜: 2026-08-21 · 승인: 사용자 (토글 제거·탭 완전 대체, 로그는 A안 자체 링 버퍼 + Verbose)
선행: `2026-08-21-update-tab-design.md` (탭 베이크·배선 패턴의 원형)

## 배경과 목표

현재 '디버그 모드'는 기타 탭의 토글(`misc.debug`) 하나가 세 가지를 켠다.
1. `DebugCanvas` — `HitList`·`MouseCoord`·`DebugText` 텍스트 + `FrameCounter`(OnGUI 좌상단 FPS).
   `HitList`·`MouseCoord`는 쓰는 코드가 없는 죽은 오브젝트이고, `DebugText`는 "프로그램/윈도우 집중 모드" 한 줄만 쓴다.
2. `FrameCounter.isDebug`.
3. 코드 전역 약 100곳의 `if (S.Current.misc.debug) Debug.Log*(…)`.

여기에 `ThirdParty/Unity-Logs-Viewer`(Reporter, 1.3MB)가 MainScene에 상시 활성으로 모든 로그를 수집하고
원 그리기 제스처로 뜨며 PlayerPrefs `Reporter_*`에 따로 설정을 저장한다. 죽은 UI·외부 에셋·OnGUI 오버레이가
섞여 지저분하다. **설정창에 '디버그' 탭 하나를 신설해 성능·캐릭터·윈도우/입력·로그를 실시간으로 보여주고,
위 잔재를 전부 제거한다.**

## 범위 (사용자 확정)

- 설정창 **'디버그' 탭** 신설 (`TabsEnum.Debug = 11`, NavRail 마지막). 내용: 로그 뷰어 / 성능 / 캐릭터 정보 / 윈도우·입력 상태.
- **`misc.debug` 토글 제거, 탭으로 완전 대체.** 탭은 항상 보인다.
- 게이트된 상세 로그 ~100곳은 **Verbose 레벨로 탭 버퍼에만 기록**(`DebugLog.Verbose`). Unity 콘솔·Player.log에는 가지 않는다.
  탭의 레벨 필터가 스위치 역할을 하므로 별도 토글은 없다.
- 로그 파이프라인: **자체 링 버퍼**(A안). ILogHandler 교체(B)·Player.log tail(C)은 기각.
- Reporter 에셋·DebugCanvas·FrameCounter 삭제.

## 1. 탭 구성

```
디버그  (NavRail 마지막, TabsEnum.Debug = 11)
┌ 성능 ────────────────────────────────────────────
│ FPS            60 (16.7 ms)
│ 메모리         할당 412 MB / 관리힙 38 MB
├ 캐릭터 ──────────────────────────────────────────
│ 현재           haru (Live2D)            ← CharacterHost.Current.Id / Kind
│ 위치·배율      (120.0, -40.0)  ×1.25     ← Root.transform.position(x,y), 배율 계수
│ 화면 바운즈    x 312~688, y 80~720       ← CharacterScreenBoundsProvider
├ 윈도우·입력 ──────────────────────────────────────
│ 집중 모드      프로그램 집중 모드         ← TransparentApp (기존 DebugText 문구)
│ 마우스         (812, 433)  캐릭터 위: 예   ← CharacterHitService.IsPointOnCharacter
│ 히트 파츠      HitAreaHead               ← TryHitPart (없으면 "—")  ← 옛 HitList 부활
├ 로그 ────────────────────────────────────────────
│ [V] Verbose [L] Log [W] Warn [E] Error       [복사] [지우기]
│ ┌ ScrollRect ─────────────────────────────────
│ │ 12:01:03.120 [L] [CharacterHost:haru] 시선 파라미터 …
│ │ 12:01:05.004 [W] [ASR] 인식 실패: network
│ │ …   (최신이 아래. 새 로그가 오면 자동 하단 고정, 사용자가 위로 올려보면 고정 해제)
│ └──────────────────────────────────────────────
```

### 동작
- 값 갱신은 **탭 페이지가 활성화된 동안만** 0.25초 간격. 설정창이 닫히거나 다른 탭으로 가면 멈춘다. OnGUI 없음.
- FPS: `Time.unscaledDeltaTime` 지수 평활(기존 FrameCounter 방식), 누적은 탭 활성 중에만.
- 메모리: `Profiler.GetTotalAllocatedMemoryLong()` + `GC.GetTotalMemory(false)`.
- 로그: 버퍼 용량 **500건**, 표시는 필터 통과분 중 최신 **200줄**, 한 줄 최대 **300자**(TMP 정점 한계 방어).
  새 엔트리가 와도 다음 틱에 한 번만 재렌더(틱당 최대 1회 — 로그 폭주 시에도 프레임 영향 상한 고정).
- 필터 토글 상태·스크롤 위치는 저장하지 않는다(세션 한정). 기본값: 4개 전부 켬.
- [복사]: 현재 필터 통과분 전체(최대 500건)를 `GUIUtility.systemCopyBuffer`로. [지우기]: 버퍼 비움.
- 값이 없으면(캐릭터 미로드, 히트 서비스 미바인드, 에디터에서 `TransparentApp` 비활성 등) "—".

## 2. 코드 배치

| 단위 | 위치 | 역할 |
|---|---|---|
| `DebugLogBuffer` (순수 C#) | **새 asmdef** `Diagnostics/OpenMascotAI.Diagnostics` (의존 0) | 고정 용량 링 버퍼(500). `Add(level, time, msg)`, `Snapshot(levelMask)`, `Clear()`, 변경 카운터 `Version`(재렌더 필요 판정). 락 보호(스레드 로그·VoicePipelineWorker). EditMode 테스트 |
| `DebugLog` (정적 파사드) | 같은 asmdef | `Verbose(string)` — 버퍼에만 기록. `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`에서 `Application.logMessageReceivedThreaded` 구독 → Log/Warning/Error/Exception을 버퍼에 넣는다(인트로 씬 로그부터 잡힘). `Buffer` 공개 |
| `DebugTabModel` (순수) | 같은 asmdef | 표시 문자열 조립: FPS/ms·메모리 포맷, 로그 줄 포맷(`HH:mm:ss.fff [V] …`, 300자 절단, 최신 200줄 선별, 레벨별 색 태그), 값 없음 "—". EditMode 테스트 |
| `DebugTabBaker` (Editor, 1회 메뉴, 멱등) | `Editor/` | `UpdateTabBaker` 패턴: `Nav_디버그`(Nav_초기화 복제, 마지막) + `ContentArea/Debug` 페이지(카드 4개 — 성능·캐릭터·윈도우입력은 "라벨/값" 행, 로그 카드는 필터 토글 4 + 버튼 2 + ScrollRect 본문). `PanelManager.tabs[11]`·`NavRailSelection.Markers[11]`·`SettingController.tabButtons[11]` 등록. **제거도 수행**: DebugCanvas 오브젝트(HitList/MouseCoord/DebugText/FrameCounter), Reporter 오브젝트, 기타 탭의 IsDebug 토글 행(`ToggleManager.toggles[1]` 참조로 찾아 행 삭제 → 슬롯은 null 유지), `PanelManager.debugCanvas` 참조 해제, `TextManager.texts[8,9,10]` null. 제거 대상이 없으면 건너뜀 |
| `DebugTabController` | `GUI/SettingsUi/` | 페이지 Bind(결손 시 `LogError` 후 배선 생략 — 업데이트 탭 관례). 페이지에 붙인 작은 `PageVisibilityRelay`(OnEnable/OnDisable 중계)로 활성 중에만 0.25초 틱. 틱마다 성능·캐릭터·윈도우/입력 갱신, 버퍼 `Version`이 바뀌었을 때만 로그 본문 재렌더. 의존: `CharacterHost`, `CharacterScreenBoundsProvider`, `CharacterHitService`, 배율 컨트롤러, `TransparentApp` |
| `UiRuntimeBootstrap.WireDebugTab` | 기존 | 의존을 모아 `ctrl.Bind(page, …)` |
| `UISettingEnums` | 기존 | `TabsEnum.Debug = 11` 추가. `TogglesEnum.IsDebug = 1`, `TextsEnum.MouseCoordText/HitText/DebugText` → 결번 주석(값 유지, 인덱스 안 밀림 — 기존 관례) |
| `TransparentApp` | 기존 | DebugText 쓰기 제거 → `public bool IsProgramFocus` 읽기 속성 노출(탭이 읽음) |
| `SettingsBindingInstaller` | 기존 | IsDebug 토글 바인딩 삭제 |
| `AppSettings.misc.debug` | 기존 | 필드 삭제(JSON의 구 키는 무시됨). `LegacyMigration`의 `IsDebug` 매핑 삭제(키는 삭제 목록에 유지). `DeleteLegacyKeys`에 `Reporter_*` PlayerPrefs 키 삭제 추가 |
| 전역 ~100곳 | 기존 | `if (S.Current.misc.debug) Debug.Log/LogWarning/LogError(x)` → `DebugLog.Verbose(x)`; `LogException(e)` → `DebugLog.Verbose(e.ToString())`. `DesktopObserver.showDebugLog && misc.debug` → `showDebugLog`만 남기고 Verbose. `InputHandler.CheckConditions`의 디버그 분기는 로그만 Verbose로 바꾸고 로직 단일화 |
| 삭제 | | `ThirdParty/Unity-Logs-Viewer/` 전체(1.3MB), `GUI/FrameCounter.cs`, `PanelManager.debugCanvas` 필드 |

### 제약 메모
- `Characters` asmdef가 `DebugLog`를 쓰므로 `OpenMascotAI.Diagnostics` 참조를 추가한다(Assembly-CSharp은 자동 참조).
- Reporter 삭제 순서: 베이커로 씬 오브젝트를 먼저 지우고 → 폴더 삭제(Missing Script 방지). 계획에 순서 고정.
- 게이트되어 있던 `LogWarning/LogError/LogException`도 Verbose가 된다 — 기본 상태에서는 어차피 보이지 않던 로그이고, 항상 알려야 하는 경고는 이미 게이트 밖에 있다(예: `CharacterHost.LogAdopt`의 매니페스트 경고).

## 3. 오류 처리

- 베이크 산출물 결손(행/버튼 누락) → `Bind`가 `LogError` 후 배선 생략.
- 로그 콜백은 워커 스레드에서 올 수 있음 → 버퍼만 락으로 받고, UI 갱신은 메인 스레드 틱에서만.
- 로그 폭주 → 버퍼 O(1) 덮어쓰기, 렌더는 틱당 최대 1회·200줄·300자 절단.
- 복사 실패(클립보드 없음)는 무시.

## 4. 테스트

- EditMode(`Assets/Tests/EditMode/Diagnostics/`, 새 asmdef 참조):
  - `DebugLogBufferTests` — 용량 초과 시 오래된 것부터 탈락, 레벨 마스크 스냅샷, `Clear`, `Version` 증가, 다중 스레드 Add 무손실.
  - `DebugTabModelTests` — FPS/ms·메모리 문자열, 로그 줄 포맷·300자 절단·최신 200줄 선별·레벨별 색 태그, 값 없음 "—".
- 기존 테스트 갱신: `AppSettingsTests`(misc.debug 단언 2곳 제거), `LegacyMigrationTests`(IsDebug 단언 제거).
- 수동: 베이크 → 탭 노출·4개 카드 값 갱신·필터/복사/지우기 → Verbose가 Player.log에 없고 탭에만 보이는지 →
  기타 탭에서 디버그 토글이 사라졌는지 → Reporter 제스처(원 그리기)로 더 이상 아무것도 안 뜨는지.

## 비범위

- 로그 파일 저장·검색창·스택트레이스 펼치기(Reporter에 있던 기능) — 필요해지면 추가.
- 필터/스크롤 상태 영속화.
- Verbose를 Player.log에 남기는 옵션.
