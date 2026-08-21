# 설정창 '업데이트' 탭 설계 (수동 업데이트 경로)

날짜: 2026-08-21 · 승인: 사용자 (A안 — 재시작 후 인트로가 처리)
선행: `2026-08-21-github-release-auto-update-design.md` (인트로 자동 업데이트, 구현 완료)

## 배경과 목표

인트로 프롬프트에서 [나중에]를 누르면 그 버전은 다시 묻지 않는다(스펙 §2). 사용자가 실수로 눌렀거나
마음이 바뀌었을 때 **스스로 업데이트를 확인·실행할 수 있는 수동 경로**가 없었다. 설정창에 '업데이트'
탭을 신설해 현재/최신 버전을 보여주고, 시작 시 확인 토글(앞선 스펙에서 미룬 항목)과 [지금 업데이트]
버튼을 둔다. [나중에]의 "버전당 한 번" 규칙은 유지한다 — 수동 경로가 생기므로 잔소리 없는 쪽이 낫다.

## 범위 (사용자 확정)

- 설정창에 **'업데이트' 탭** 신설 (`TabsEnum.Update = 10`, NavRail 마지막).
- **A안**: [지금 업데이트]는 설정창 안에서 내려받지 않는다 — `update.pendingTag`를 저장하고 앱을 재시작하면,
  인트로 `UpdateCheck`가 **묻지 않고 바로** 다운로드→적용으로 간다(진행률·실패 화면·재시도 전부 재사용).
  (B안 설정창 내 다운로드는 기각: 진행률 UI 중복, 메인 씬 기능과의 충돌 차단 필요.)
- 트레이 메뉴에 '업데이트' 항목 추가(다른 탭과 같은 "설정창 열고 탭 선택" 패턴) — 비용이 거의 없고 진입점이 트레이뿐이라 넣는다.

## 1. 탭 구성

```
업데이트
 현재 버전        v1.2.5
 최신 버전        (확인 전 "—" / "v1.2.6 사용 가능" / "최신 버전입니다" / "확인 실패: …")   [최신 버전 확인]
 시작할 때 업데이트 확인   [토글]    ← update.checkOnStartup
                                          [지금 업데이트]  ← 최신 > 현재 일 때만 활성
```
- 탭을 열면 자동으로 1회 조회하지 않는다(네트워크는 버튼을 눌렀을 때만). 조회 결과는 설정창이 열려 있는 동안 유지.
- [지금 업데이트] 확인 팝업 없음 — 재시작 자체가 되돌릴 수 있는 동작이고, 인트로에서 실패하면 [그래도 시작]이 있다.
- 잠금 중에는 설정창 자체가 열리지 않으므로 별도 가드 불필요.

## 2. 동작

| 버튼 | 동작 |
|---|---|
| 최신 버전 확인 | `UpdateChecker.FetchLatest`(override 규칙 동일) → `SemVer` 비교 → 문구 갱신, [지금 업데이트] 활성/비활성 |
| 지금 업데이트 | `update.pendingTag = 최신 태그`·`update.skippedVersion = ""` 저장(Current 직접 기록 + Save) → 기존 재시작 경로(`AppRelauncher.Relaunch` 성공 시에만 `QuitNow`) |
| 토글 | Draft의 `update.checkOnStartup` 편집, 설정창 [확인]으로 커밋(다른 토글과 동일) |

인트로 `UpdateCheck` 변경:
```
 ├ update.pendingTag 가 있으면: 정리 후 조회 → 최신 == pendingTag 면 프롬프트 없이 바로 다운로드 (checkOnStartup 이 꺼져 있어도 진행)
 │   · 최신이 pendingTag 와 다르거나(그 사이 더 새 버전) 조회 실패 → pendingTag 비우고 일반 흐름
 │   · pendingTag 는 소비 즉시 비운다(Save) — 실패해도 다음 부팅에 자동 재시도하지 않는다(사용자가 다시 누른다)
 └ 나머지는 기존과 동일
```

## 3. 설정 섹션

`update.pendingTag` 추가(기본 ""). `SettingsService.CarryOverExternalFields`는 현재 `update` 섹션을 통째 이월하는데,
토글이 Draft를 편집하게 되므로 **필드 단위 이월**로 바꾼다: `skippedVersion`·`pendingTag`(인트로/탭이 Current에 직접 기록)는
이월, `checkOnStartup`(Draft 편집)은 Draft 값 유지. `feedUrlOverride`는 Current 직접 기록(개발용) — 이월.

## 4. 코드 배치

| 단위 | 위치 | 역할 |
|---|---|---|
| `UpdateTabBaker` (Editor, 1회 메뉴) | `Editor/` | MainScene에 Nav 버튼·마커·페이지(행 4개) 생성, `PanelManager.tabs[10]`·`NavRailSelection.Markers[10]`·`ToggleManager` 토글 목록 등록, 씬 저장. 기존 베이커의 행/버튼/토글 생성 헬퍼 재사용 |
| `UISettingEnums.TabsEnum.Update = 10`, `TogglesEnum.IsUpdateCheckOnStartup` | `Status/` | 인덱스 |
| `UpdateTabController` | `GUI/SettingsUi/` | 버전 표시·조회·문구·버튼 활성·재시작. 설치기(`UiRuntimeBootstrap`)가 페이지를 찾아 Bind |
| `UpdateTabModel` (순수) | `Intro/Model/` | 상태 문구·버튼 활성 판정(현재/최신/오류 → 텍스트, canUpdate) — EditMode 테스트 |
| `SettingsBindingInstaller` | 기존 | 토글 ↔ `update.checkOnStartup` |
| `SettingsService.CarryOverExternalFields` | 기존 | `update` 필드 단위 이월 (+테스트) |
| `IntroFlowController.RunUpdateCheck` | 기존 | `pendingTag` 분기 |
| `UpdateFlowModel` | 기존 | `ShouldAutoProceed(pendingTag, latestTag)` 순수 판정 (+테스트) |
| `TrayMenuModel`/`InstallTray` | 기존 | '업데이트' 항목 → `OpenTab(Update)` (+테스트 순서 갱신) |

## 5. 테스트

- EditMode: `UpdateTabModel`(문구·활성 판정), `UpdateFlowModel.ShouldAutoProceed`, `CarryOverExternalFields` 필드 이월, `TrayMenuModelTests` 순서, `AppSettingsTests` 기본값.
- 수동: 베이크 후 설정창에서 탭이 보이고 조회/토글/재시작이 동작, 재시작 뒤 인트로가 묻지 않고 내려받아 적용되는지(`C:\om-e2e` 환경 재사용).

## 비범위

- 설정창 내 다운로드 진행률(B안). 릴리스 노트 표시. 자동 재시도.

## 구현 결과 (2026-08-21)

- 커밋: `18aa930`(settings) · `fc6993f`(순수 판정) · `30355da`(씬 베이크 + enum) · `8e12645`(컨트롤러·배선·트레이) · `8e10c97`(인트로 pendingTag) · `754be05`(베이크 보정) · `e598417`(리뷰 반영). EditMode 전체 812/813(실패 1건은 기존 OnnxRuntime 패키지 테스트).
- 설계 대비: 탭 행은 5개(최신 확인 버튼을 별도 행 `CheckRow`로 분리 — 라벨+버튼 행 템플릿 재사용이 더 단순). 인트로는 `checkOnStartup`이 꺼진 채 pendingTag만 있고 그 사이 더 새 버전이 나오면 묻지 않고 통과(일반 흐름 = 확인 끔).
- 베이크: `Tools/OpenMascotAI/Bake Update Tab`(멱등, SelfCheck). 씬에 `NavRail/NavButtons/Nav_업데이트`(11번째, 마커 포함)·`ContentArea/Update`(CardHeader + CurrentVersionRow/LatestVersionRow/CheckRow/IsUpdateCheckOnStartup/UpdateNowRow), `PanelManager.tabs[10]`·`SettingController.tabButtons[10]`·`ToggleManager.toggles[13]`·`NavRailSelection.Markers[10]` 등록. `ControlSkinOriginals`에 `Nav_업데이트` 고스트 블록(스킨 재베이크 대비).
- 남은 수동 확인(빌드): 탭 표시·[최신 버전 확인]·토글 반영·[지금 업데이트] → 재시작 → 인트로가 묻지 않고 적용. 환경 `C:\om-e2e`(계획 Task 7).
