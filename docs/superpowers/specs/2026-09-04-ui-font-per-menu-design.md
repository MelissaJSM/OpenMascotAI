# 클라이언트 크롬 UI 폰트 — 메뉴별 재조정 (2026-09-04)

## 배경

2026-08-31 통일(스펙 `2026-08-31-ui-font-scale-design.md`)로 폰트가 6단 토큰으로 정리됐지만,
실사용 피드백(2026-09-04): "생각보다 폰트가 작은 부분이 있다". 조사 결과 작다고 느낀 곳은
전부 아래 두 묶음이었다.

- **`FontSmall` 13pt 묶음(씬 124건, 전체의 절반)** — 설정 카드 헤더 18개, 인라인 버튼
  (초기화·변경·삭제·가져오기·매핑·폴더 열기), 힌트·상태문, 내비 레일 13개, 닫기 X,
  매핑 창 카드 헤더·액션 버튼·진단문, 로그 툴바, 컨텍스트 메뉴 항목.
- **토큰을 안 쓰는 런타임 리터럴** — 로그 창 채팅 행(본문 13 / 이름 12 / 시각 10),
  가이드 문서(본문 12 / 캡션 11 / 웹 링크 12). 지난 통일에서 "축소 열람용"으로 제외했으나
  실제로는 창 제목 18과 대비가 커서 작아 보인다(스크린샷 `error.png`, 로그 창).

CanvasScaler는 1920×1080 기준 높이 맞춤이라 FHD에서 13pt = 13px 그대로다.

사용자 결정(2026-09-04): 모니터 해상도/DPI 동적 스케일은 하지 않고, **메뉴별 역할에 맞춘
고정값 재조정**만 한다. 사용자 설정 "UI 글자 크기" 슬라이더(접근 C)도 이번엔 제외.

## 스케일 (UiTheme 토큰 — 변경 후)

| 토큰 | pt | 변경 | 용도 |
|---|---|---|---|
| `FontHeading` | 24 | 유지 | 다이얼로그·잠금 제목, 구역 제목 |
| `FontDialog` | 20 | 유지 | 다이얼로그 본문·안내문 |
| `FontBody` | 18 | 유지 | 행 라벨·값·드롭다운 |
| `FontTitle` | 18 | 유지 | 창 타이틀바·페이지 헤드 |
| `FontMedium` | 16 | 유지 | 입력칸·다이얼로그 버튼·**채팅 말풍선 본문(신규 용도)**·로그·보조 설명 |
| `FontSmall` | **15** | 13→15 | 카드 헤더·인라인 버튼·힌트·내비 레일·닫기 X·컨텍스트 메뉴·툴바·**가이드 본문/링크(신규 용도)** |
| `FontCaption` | **13** | 신규 | 보조 메타 텍스트 — 채팅 이름·시각, 가이드 이미지 캡션 |

역할 구분: 16은 "읽는 텍스트"(입력·본문), 15는 "조작 텍스트"(버튼·헤더·내비), 13은 "메타"
(시각·이름·캡션). 순서 `Caption < Small < Medium < Body ≤ Title < Dialog < Heading`은
`UiThemeTests.FontScale_IsStrictlyOrdered`가 지킨다(FontCaption 단언 추가).

## 메뉴별 결과

| 메뉴 | 요소 | 현재 | 변경 후 | 출처 |
|---|---|---|---|---|
| 설정 창 | 카드 헤더·인라인 버튼·힌트/상태문·내비 레일·닫기 X | 13 | 15 | 씬 리터럴(토큰 치환) |
| 로그 창 | 툴바(대화만 보기·전체 삭제) | 13 | 15 | 씬 리터럴 / LogToolbarBaker |
| 로그 창 | 채팅 말풍선 본문 | 13 | 16 | ChatRowBuilder → FontMedium |
| 로그 창 | 이름 / 시각 | 12 / 10 | 13 / 13 | ChatRowBuilder → FontCaption |
| 컨텍스트 메뉴 | 항목 | 13 | 15 | ContextMenu(이미 FontSmall) |
| 매핑 창 | 카드 헤더·액션 버튼·진단문·힌트 | 13 | 15 | CharacterUiBaker(이미 FontSmall) + 씬 |
| 가이드 | 본문·웹 링크·오류/로딩 본문 | 12 | 15 | GuideViewer·GuideDocument → FontSmall |
| 가이드 | 이미지 캡션 | 11 | 13 | GuideDocument → FontCaption |
| 프리팹 | CapturePrefab X, SettingInput 텍스트, MotionRow ▶, PartGroupRow 버튼 3, Silder "남은시간" | 13 | 15 | 프리팹 리터럴 치환 |

## 제외 (변경 없음)

- 말풍선 응답 텍스트(talkingFontSize 사용자 설정)·자막·인트로 씬·TalkingPanel 상단바 글리프·입력창 Send 글리프.
- 18 이상 요소 전부. 프리팹 인스턴스 오버라이드 28건은 모두 18이라 이번 범위 밖.
- About 라이선스 항목 16·디버그 측정/로그 16.

## 레이아웃 영향 검토

15pt의 TMP 행 높이는 약 19~20px. 컨테이너가 모두 수용한다.

- 카드 헤더 28px, 인라인 버튼 32px, 내비 버튼 32px, 컨텍스트 메뉴 항목 32px, 툴바 버튼 28px, 닫기 X 36×28 — **유지**.
- 슬라이더 행 초기화 버튼 55×32(카메라 피치·요·조명 3곳): "초기화" 3자 × 15 ≈ 45px < 55 —
  **유지**하되 실측에서 말줄임이 보이면 64px로 넓히고 슬라이더 offsetMax를 같이 민다
  (`ResetButtonWidth`·씬 3건).
- PartGroupRow "캐릭터에서 고르기" 버튼 145px: 9자 × 15 ≈ 130 — 유지, 실측 확인 항목.
- `CharacterUiBaker.Widgets.ButtonWidth`의 글자당 폭 13 → 15 (재베이크 시 라벨이 잘리지 않게).
  구워진 폭(72/80/84/93)은 라벨 길이상 여유가 있어 씬은 손대지 않는다.
- `ChatRow.NameHeight` 16 → 18 (13pt 이름 한 줄 수용). 본문·시각은 `GetPreferredValues`
  실측이라 자동 반영.
- 가이드 카드 560×480: 15pt 본문은 한 줄 약 35자 — 열람 가능. `lineSpacing 6·paragraphSpacing 10` 유지.

## 적용 방식

1. `UiTheme`: `FontSmall = 15f`, `FontCaption = 13f` 추가, 주석 갱신. `UiThemeTests` 순서·하한 단언 갱신.
2. 런타임 리터럴 → 토큰: `ChatRowBuilder`(13/12/10), `GuideViewer`(12×3), `GuideDocument`(12/11),
   `ChatRow.NameHeight`. `CharacterUiBaker.Widgets.ButtonWidth` 글자 폭 15.
3. 구워진 값 일괄 치환(스크립트): 씬 `m_fontSize: 13` + 쌍인 `m_fontSizeBase: 13` 124건 → 15,
   프리팹 5개 7건 → 15. TMP는 `m_fontSize`/`m_fontSizeBase`를 쌍으로 직렬화하므로 둘 다 바꾼다.
   13인 요소 중 제외 대상은 없음(집계 확인). 변경 후 분포 기대: 15×124 / 16×25 / 18×85 / 20×3 / 24×3.
4. 베이커를 다시 돌려도 같은 값이 나오는지 상수 참조만으로 보장(재베이크는 하지 않는다).

## 검증

- EditMode 전체(기준선 1547/1548) + `UiThemeTests` 갱신분.
- 씬·프리팹 분포 재집계로 13이 `FontCaption` 용도 외에 남지 않았는지 확인
  (씬에는 FontCaption 용도가 없으므로 13은 0건이어야 한다).
- 실측(사용자): 설정 창 각 탭 카드 헤더·초기화 버튼(말줄임 없음)·내비 레일, 로그 창 채팅 행·툴바,
  우클릭 컨텍스트 메뉴, 매핑 창 헤더/버튼("캐릭터에서 고르기" 잘림 없음), 가이드 본문.

## 결과 (2026-09-04, 브랜치 `ui-font-per-menu`)

- 커밋: 405175e 토큰(FontSmall 15·FontCaption 13) · 628a683 씬/프리팹 13→15 131건 + `SceneFontScaleTests`
  · 5cc20dc 런타임 토큰화(채팅 행 16/13/13, 가이드 15/13, NameHeight 18, ButtonWidth 글자당 15).
- EditMode: 1550건 중 1549 통과(실패 1건 = 기준선 `OrtUnityEnvTest.GetOrtLibPathExists` 서드파티).
  신규 `SceneFontScaleTests` 2건 PASS — 씬·프리팹 `m_fontSize`가 토큰 집합(15/16/18/20/24 + 예외 32·40)
  밖이면 실패. FontCaption(13)은 런타임 전용이라 씬 허용 집합에서 뺐다(허용하면 구 13 잔재와 구분 불가).
- 씬 분포: 15×124 / 16×25 / 18×85 / 20×3 / 24×3 (+예외 32·40). 13은 0건. `m_fontSizeBase` 쌍 일치.
- 배치 컴파일 error CS 0 · 배치 빌드 `PlayerBuild.Win64` Success.
- 실측(사용자): 확인 대기. 초기화 버튼(55px)·"캐릭터에서 고르기"(145px)가 잘리면
  "레이아웃 영향 검토"의 대안(64px·offsetMax 밀기)을 적용한다.

## 후속 (2026-09-04 실측 피드백 1차)

사용자 실측: "가이드 내부 폰트가 작아 눈이 아프다", "About me도 글씨가 작다",
"우클릭 메뉴 좌우가 작아 '상태등 왼쪽에 표시'가 여백 없이 꽉 찬다".

| 대상 | 변경 |
|---|---|
| 가이드 | 본문·오류/로딩 본문 15 → **18(FontBody)**, 이미지 캡션 13 → 15(FontSmall), 웹 링크 15 유지. 카드 560×480 → **660×560** (18pt에서 한 줄 ~33자). |
| About me | 항목 9개 16 → 18, 소제목(문의·사용한 라이브러리) 18 → 20, 제목 20 → 24. 카드 VLG가 childControlHeight=0이라 행 높이도 함께: 29.492 → 34, License 100 → 116, 소제목 50.09 → 56, 제목 40 → 48. CardHeader 15 유지. |
| 컨텍스트 메뉴 | 고정 168px → **가장 긴 라벨 실측 폭 기반**. `ContextMenuModel.CardWidth(maxLabelWidth, hasCheckColumn)` = 라벨 + 들여쓰기(체크 26/일반 10) + 우측 10 + 패딩 12 + 여유 8, 최소 168(짧은 라벨의 채팅 로그 메뉴는 그대로). 실측은 항목 TMP `GetPreferredValues`, 가로 클램프는 폭 확정 후. NaN·음수면 최소 폭. 테스트 3건. |

검증: EditMode 1553건 중 1552 통과(기준선 Ort 1건), 배치 빌드 Success. 실측 대기.

## 후속 2차 (2026-09-04 실측 피드백 — 가이드 표 겹침)

실측(`Builds/error.png`): 설정 창 가이드 탭의 "시스템 요구 사양" 표가 뭉쳐 겹쳐 보였다.
원인: 표를 `<mspace=0.6em>` 고정폭 텍스트로 열 맞춰 그리던 방식이 본문 18pt에서 3열 표의 총 폭
(한글 2칸 환산 ≈ 140칸 × 0.6em × 18 ≈ 1500px)이 내용 영역(~950px)을 넘겨 행마다 줄바꿈되며 열이 뒤섞임.
같은 화면의 부수 결함: UI 폰트에 없는 이모지(🖥️·⚠️)가 두부 상자로, 인용문 `>` 마커가 그대로 노출.

| 대상 | 변경 |
|---|---|
| 파서 `GuideMarkdown` | 표를 텍스트가 아닌 **`GuideBlockKind.Table` 블록**(`Rows`, 0행 = 머리행, 빈 셀로 열 수 맞춤)으로 내보내고 문서 순서(텍스트→표→텍스트)를 지킨다. 셀 `<br>`은 셀 안 줄바꿈으로 유지(고정폭 시절의 공백 접기 폐기). `ColumnWeights(rows)` = 열별 내용 길이(한글 2칸, 셀 안 가장 긴 줄) 비율, 하한 `MinColumnShare` 0.16(하한 열 고정 후 나머지 재분배). 인용문은 첫 헤딩 뒤에서는 `>`만 떼고 내용 유지(안의 목록·본문은 일반 규칙). 이모지·변형 선택자·ZWJ 제거(`EmojiRx`, 뒤따르는 공백 1개 포함). |
| 렌더러 `GuideDocument` | `BuildTable`: 행 = HorizontalLayoutGroup(간격 16), 셀 = TMP(FontMedium 16, 줄 간격 0) + LayoutElement(min/preferred 0, flexible = 가중치)로 폭은 가중치만으로 분배·높이는 TMP 접힌 높이. 머리행 굵게·TextSecondary + 1px 구분선. |
| 테스트 | GuideMarkdownTests 27건(표 블록·분할·빈 셀 채움·가중치·셀 줄바꿈·인용문·이모지 신규/교체). |

검증: EditMode 1559건 중 1557 통과 → 인용문 단언식 수정 후 GuideMarkdownTests 27/27(전체 기준선 실패 = Ort 1건), 배치 빌드 Success. 실측 대기.
