# 설정 탭 재정리 설계 — 꼭 만지는 것은 위로, 안 봐도 되는 것은 아래로

- 작성일: 2026-10-07
- 상태: 설계 승인(사용자 2026-10-07 "전면적인 수정을 허용 — 깃북도 수정") → 구현
- 관련: `docs/manual/{ko,en}/client/guide.md`(설정 창 절·스크린샷), 스펙 `2026-09-04 ui-font-per-menu`(폰트 토큰), `2026-09-15 ui-i18n`(씬 문구 번역 게이트)

## 0. 요약

클라이언트 설정 창(14탭) 안의 카드 순서를 "**처음에 꼭 만지는 것 → 자주 켜고 끄는 것 → 한 번 맞추면 안 보는 것**"으로 다시 쌓고,
같은 주제의 작은 카드는 한 카드로 합친다(기타 탭 14장 → 8장). 두 규칙을 더한다: **스위치는 그 하위 항목보다 먼저**(VSync →
프레임 제한, 대기 모션 → 간격), **되돌리기 어려운 버튼은 맨 아래**(캐릭터 삭제·서버 재부팅). 탭 자체의 순서(NavRail)는 바꾸지 않는다.

사용자 결정(2026-10-07): 범위 = 카드 순서 + **카드 합치기·탭 사이 이동 허용**, 깃북 설명서·스크린샷도 함께 갱신. 자비스 탭의 "이런 말을
할 수 있어요"는 2026-09-09 피드백(탭을 열자마자 용도가 보여야 한다)을 지키되 모드 스위치 **다음**(두 번째)으로 — 스위치 한 줄 뒤라 스크롤 없이 보인다.

## 1. 현재 구조(조사 결과, 2026-10-07)

- 페이지 14개 = `ContentArea` 아래. 캐릭터(`Menu`)·그래픽(`Graphic`)·음성(`Voice`)·서버(`Monitoring`)·기타(`Etc`)는 `SettingContent.prefab`
  인스턴스이고 카드는 씬에서 그 `Viewport/Content` 아래에 **추가된 자식**(PrefabInstance `m_AddedGameObjects`). 자비스·사운드·잠금·비밀번호·
  업데이트·초기화·디버그·가이드·About은 씬 오브젝트. 자비스·사운드·음성(내 목소리만 듣기)의 행은 **코드**(`*TabController`)가 템플릿으로 만든다.
- `Content`는 VerticalLayoutGroup + ContentSizeFitter, 카드도 VerticalLayoutGroup(pad 12, spacing 2) → **순서 = 형제 순서**다. 옛 행
  베이커의 절대 좌표 계산은 레이아웃 그룹이 덮어쓴다. `Menu`·`Graphic`·`Voice`·`Monitoring`·`Etc`의 `*Title` 오브젝트는 비활성 잔재(레이아웃이 무시).
- 위젯 ↔ 설정 바인딩은 `SettingsBindingInstaller`가 `DropdownManager/ToggleManager/…`의 **배열 인덱스**로 찾는다 → 카드 사이·탭 사이로 옮겨도
  바인딩은 그대로다. 이름으로 찾는 곳: `UiRuntimeBootstrap.Core`(`ContentArea/Menu/Viewport/Content/CharacterCard`·`EmotionImageCard`),
  `QuietCardsBinder`(`DoNotDisturbCard`·`NotificationFilterCard` 안의 행 이름), `HotkeyRowsController.CardName`, `UiRuntimeBootstrap.Tabs.
  RebootCardPlacementOk`(ForceReset 행의 부모 카드 이름이 `"Card"`).

### 1-1. 현재 카드 순서

| 탭 | 현재 |
|---|---|
| 캐릭터 | 캐릭터 → 감정 이미지 → 캐릭터 사이즈 설정 → 폰트 사이즈 설정(말풍선 표시·폰트 크기) → 캐릭터 반응 설정 → 입력 설정(키보드 입력) |
| 그래픽 | 미리 설정 → 재생 빈도 설정 → 안티앨리어싱 설정 → 기타 설정 → 아이콘 설정(입력창 표시) → 표시 모니터 |
| 자비스 | 이런 말을 할 수 있어요 → 모드 → 도구 허용 → 한 번 더 묻기(안전 등급·따로 켜고 끄기·확인 방식) → 한도 → 기록 → 예약·메모 목록 → 파일 색인 → 사용자 별칭 → 고급 |
| 서버 | 서버 상태 확인(상태·**재부팅**) → 서버 그래픽카드 → 서버 연결 설정 |
| 기타 | 알림 감지 설정 → 사용자 감정인식 설정 → 리얼톡 설정 → 화면 캡처 설정 → 발화 적극성 → 리얼톡 검색 → 방해 금지 → 알림 필터 → 단축키 → 윈도우 시작 → 마이크·리얼톡 복원 → 하루 첫 인사 → 언어 → 창 배율 |
| 음성·사운드 | VAD 안내 → 호출 명령어 → 내 목소리만 듣기 / 스피커 → 마이크 (이미 원칙에 맞음) |

## 2. 목표 구성(단일 진실 = `SettingsLayoutSpec`)

카드는 GameObject 이름(아이디)으로 가리킨다. 이름이 `Card`로 겹치던 카드에는 아이디를 붙인다(이름 변경은 코드가 이름으로 찾지 않는 카드에만).

### 캐릭터(Menu) — 6 → 5장
| # | 아이디 | 머리글 | 행(위→아래) | 변경 |
|---|---|---|---|---|
| 1 | `CharacterCard` | 캐릭터 | 그대로 | — |
| 2 | `SizeCard` | 캐릭터 사이즈 설정 | L2dSize | 이름만(`Card`→) |
| 3 | `BubbleInputCard` | **말풍선·입력** | BubbleText(말풍선 표시) → **IconFade(입력창 표시, 그래픽 탭에서)** → IsKeyboard(키보드 입력, 입력 설정 카드에서) → FontSize(폰트 크기) | 폰트 사이즈 설정 카드를 재사용(이름·머리글 변경), 입력 설정 카드 삭제 |
| 4 | `ReactionCard` | 캐릭터 반응 설정 | 그대로 | 이름만 |
| 5 | `EmotionImageCard` | 감정 이미지 | 그대로 | 맨 아래로 |

### 그래픽(Graphic) — 6 → 5장
`TargetMonitorCard`(표시 모니터) → `PresetCard`(미리 설정) → `FrameRateCard`(재생 빈도 설정) → `AntiAliasingCard`(안티앨리어싱 설정) → `GraphicsEtcCard`(기타 설정).
아이콘 설정 카드는 IconFade 행을 캐릭터 탭으로 보낸 뒤 삭제.

### 자비스(코드, `JarvisTabController.BuildRows`)
모드 → 이런 말을 할 수 있어요 → 한 번 더 묻기(안전 등급·따로 켜고 끄기·확인 방식) → 도구 허용 → 예약·메모 목록 → 기록 → 사용자 별칭 → 한도 → 파일 색인 → 고급.
`BuildLimitsAndHistoryRows`·`BuildFileIndexAndAliasRows`를 구역별 메서드로 나눈다. 행 템플릿·바인딩은 불변.

### 서버(Monitoring) — 3 → 4장
`ConnectionCard`(서버 연결 설정: 주소·포트·접속 토큰·적용) → `StatusCard`(서버 상태 확인: 상태 행만) → `GpuCard`(서버 그래픽카드) → **`RebootCard`(서버 재부팅: ForceReset 행, 상태 카드에서 분리)**.
`RebootCardPlacementOk`는 카드 이름 `"Card"` 대신 **CardHeader 자식이 있는가**로 판정하도록 바꾼다(재부팅 확인 카드는 그 카드 바로 아래 형제로 삽입 — 현행 유지).

### 기타(Etc) — 14 → 8장
| # | 아이디 | 머리글 | 행 | 변경 |
|---|---|---|---|---|
| 1 | `LanguageCard` | 언어 (Language) | UiLanguage | 맨 위로 |
| 2 | `WindowScaleCard` | 창 배율 | WindowScale | |
| 3 | `StartupCard` | **시작할 때** | IsLaunchOnStartup(시작 시 자동 실행) → IsRestoreLastState(시작할 때 마지막 상태로 켜기) → IsDailyGreeting(하루 첫 인사) | 머리글 변경, `RestoreLastStateCard`·`DailyGreetingCard` 삭제 |
| 4 | `RealTalkCard` | **리얼톡** | RealtimePixel → minSendInterval → CaptureMonitor → SpeakLevel(말 거는 정도) → IsRealTalkLookup(모르는 건 검색) → IsCaptureVisible(라벨을 "캡처에 캐릭터·UI 포함"으로 — 머리글이 없어져 뜻이 모호) | 리얼톡 설정 카드 재사용(이름·머리글), `SpeakLevelCard`·`RealTalkLookupCard`·화면 캡처 설정 카드 삭제 |
| 5 | `NotificationFilterCard` | **알림 설정** | AlertNotification(알림 감지, 알림 감지 설정 카드에서) → NotiAllowRow → NotiBlockRow → NotiIntervalRow → NotiCollectToggle → NotiHint | 이름은 유지(`QuietCardsBinder`가 찾음), 머리글 변경, 알림 감지 설정 카드 삭제 |
| 6 | `DoNotDisturbCard` | 방해 금지 | 그대로 | |
| 7 | `EmotionAnalysisCard` | 사용자 감정인식 설정 | Emotion | 이름만 |
| 8 | `HotkeyCard` | 단축키 | 그대로 | 맨 아래 |

### 변경 없음
음성·사운드·잠금·비밀번호·업데이트·초기화·디버그·가이드·About. 비활성 `*Title` 잔재는 이번에 건드리지 않는다.

## 3. 구현

1. **`SettingsLayoutSpec`**(순수, `OpenMascotAI.Settings` asmdef): 페이지 → 카드 아이디 순서, 카드 → 행 이름 순서, 바뀐 머리글 문구(`// loc-key`).
   베이커·런타임 점검·테스트가 같은 값을 본다.
2. **`SettingsLayoutBaker`**(Editor, 메뉴 `Tools/OpenMascotAI/Bake Settings Layout` + 배치 `-executeMethod`): MainScene을 열어 (a) 카드 이름 부여,
   (b) 행 이동·카드 삭제·재부팅 카드 분리(상태 카드를 복제해 CardHeader만 남기고 ForceReset 행을 옮김), (c) 머리글 문구 교체, (d) 스펙 순서로
   `SetSiblingIndex`, (e) SelfCheck — 스펙과 실제 순서 일치·위젯 배열(Dropdowns/Toggles/Scrollbars/Texts)에 null 없음·옮긴 행이 제자리에
   있음·삭제한 카드가 없음 — 통과 시 저장. **멱등**: 이미 적용된 씬에 다시 돌려도 결과가 같다(이동할 행이 이미 목표 카드에 있으면 건너뜀).
   옛 행 베이커(`RestoreLastStateRowBaker` 등)는 이 베이커 뒤에 다시 돌리지 않는다(삭제한 카드를 되살린다) — 각 파일 머리 주석에 적는다.
3. **코드**: `JarvisTabController` 구역 순서, `RebootCardPlacementOk` 판정, `SettingController`(또는 `UiRuntimeBootstrap`)에 **기동 자가 점검** —
   실제 카드 순서가 스펙과 다르면 경고 로그 1줄(`[SettingsLayout] … 베이커 재실행 필요`), 실빌드 로그로 드리프트를 잡는다.
4. **i18n**: 새 머리글(말풍선·입력 / 시작할 때 / 리얼톡 / 알림 설정 / 서버 재부팅)을 `en.json`에 보충(`scripts/i18n/i18n_scan.py missing → fill`), 게이트 `python -m pytest scripts/i18n`.
5. **테스트**: `SettingsLayoutSpecTests`(아이디 중복 없음·모든 페이지 존재·행 중복 없음) + 씬 텍스트 검사(새 머리글이 한 번씩 있고, 없어진 머리글
   "아이콘 설정"·"입력 설정"·"폰트 사이즈 설정"·"윈도우 시작"·"마이크·리얼톡 복원"·"하루 첫 인사"·"알림 감지 설정"·"알림 필터"·"발화 적극성"·
   "리얼톡 검색"·"화면 캡처 설정"이 CardHeader 문구로 남아 있지 않음). 순서 자체는 베이커 SelfCheck + 기동 자가 점검이 맡는다.

## 4. 깃북(설명서) — 코드와 같은 커밋
- `docs/manual/{ko,en}/client/guide.md`: "설정 창" 표의 탭별 내용(그래픽에서 입력창 표시 제외, 캐릭터에 추가), 캐릭터 절(말풍선·입력 카드로 묶어
  설명, 감정 이미지를 뒤로), 그래픽 절(표시 모니터를 먼저), 서버 절(연결 설정 먼저·재부팅 카드), 자비스 절(모드 → 예시 순), 기타 절(8장 순서·통합
  카드 이름·"하루 첫 인사"·"복원"은 시작할 때 카드로).
- 스크린샷 재촬영(ko·en 각각): `settings-character.png`·`settings-character-2.png`·`settings-graphics.png`·`settings-server.png`·`settings-jarvis.png`·
  `settings-jarvis-2.png`·`settings-etc.png`. 기존 그림과 같은 크기·배율로(실빌드, 표시 언어 토글).
- `docs/release-checklist.md`에 "설정 탭 카드 순서·통합 카드(스펙 §2) 실측" 항목.

## 5. 검증 게이트
배치 컴파일 `error CS` 0 → 베이커 실행(SelfCheck 통과·씬 저장) → EditMode 테스트(기준선 3190/3191) → i18n 44 → 플레이어 빌드 → 실빌드에서 탭 7개
스크린샷(ko·en)과 기동 자가 점검 로그 "불일치 없음" 확인 → 설정 저장/취소·즉시 적용 카드(캐릭터·감정 이미지·크기)·재부팅 확인 카드 삽입 위치·
방해 금지/알림 입력칸 바인딩이 그대로인지 수동 확인.

## 6. 범위 밖
탭(NavRail) 순서, 서버 웹 UI, 비활성 `*Title` 잔재 삭제, 카드 디자인(간격·폰트) 변경, 자비스 행 문구 변경.
