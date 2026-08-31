# 클라이언트 크롬 UI 폰트 크기 통일 (2026-08-31, 2차 확정)

## 배경

설정 창·다이얼로그·프리팹에 폰트 크기가 17종(10~42pt) 섞여 있었다. 카드 헤더는 13pt인데
같은 카드의 행 라벨이 24~30pt, 버튼은 13/18/20/22/24pt가 혼재 — "상단바를 비롯해 폰트가
들쑥날쑥하다"는 제보(2026-08-31). 원인: 구 UI(행 프리팹 30pt 기본)와 신 UI(카드
스킨 베이크 13~15pt)가 단계적으로 섞이며 각 베이커가 "옆 행과 같은 값"으로 지역
정합만 맞춰 왔다.

1차(전부 13~20 압축) 실측 피드백: **팝업·잠금 화면이 저밀도(DPI 축소)로 보이고**,
프리팹 인스턴스 오버라이드(SideBar/Toggle/DropDown 행 — 그래픽·자비스·음성 탭)를
놓쳐 "프레임 제한"만 컸으며, 드롭다운 캡션(16)이 라벨(18)보다 작아 어긋나 보였다.
2차에서 다이얼로그 계열을 키우고 오버라이드까지 정규화했다.

## 스케일 (UiTheme 토큰 — 단일 출처)

| 토큰 | pt | 용도 |
|---|---|---|
| `FontHeading` | 24 | 다이얼로그·잠금 제목, 구역 제목(자비스 Header), 대형 오버레이 글리프, TalkingPanel 상단바 |
| `FontDialog` | 20 | 다이얼로그 본문·안내문(잠금 안내, Alert 본문, About 제목) |
| `FontBody` | 18 | 행 라벨·값·드롭다운 캡션/항목·본문 안내 |
| `FontTitle` | 18 | 창 타이틀바·페이지 헤드 — 돋보이게 본문과 동급, 타이틀바 배경으로 구분 |
| `FontMedium` | 16 | 입력칸·다이얼로그 버튼·밀집 리스트(MotionRow)·로그·보조 설명(노트) |
| `FontSmall` | 13 | 카드 섹션 헤더·인라인 버튼·힌트·내비 레일·닫기 X |

핵심 규칙: **드롭다운 캡션·항목 = 행 라벨과 같은 18** (캡션이 작으면 "값만 작다"고 보임),
**다이얼로그는 제목 24 / 본문 20 / 버튼 16** (창 크롬보다 한 단계 크게 — 저밀도 방지),
**인라인 행 버튼은 13, 다이얼로그 하단 버튼은 16**.

## 제외 (의도적으로 다른 크기)

- 말풍선 응답 텍스트(TalkingPanel ResponseText)·입력창(TextInput 32) — `talkingFontSize`
  사용자 설정(8~72pt)이 지배.
- 자막(SubTitle·SubTitleTitle 20).
- 인트로 씬 — 전체 화면 스플래시 자체 스케일(BrandTitle 64 등), 내부 일관.
- 채팅 로그 행(13/12/10)·가이드 문서 본문(12/11) — 축소 열람용, 내부 일관.

## 적용 방식

1. `UiTheme`에 토큰 6종(상기 표) + `UiThemeTests.FontScale_IsStrictlyOrdered`.
2. 베이커·런타임 코드의 리터럴을 토큰 참조로 교체(CharacterUiBaker, JarvisTabBaker,
   UpdateTabBaker, DebugTabBaker, LogToolbarBaker, JarvisTabController, ContextMenu,
   GuideViewer). `AddDropdownRow`의 캡션 -2pt 규칙 삭제(라벨과 동일). 재베이크해도 같은 값.
3. 구워진 값은 스크립트로 일괄 치환: 1차 134건 + 2차 107건(타이틀바 15→18, 다이얼로그
   확대, 드롭다운 16→18, 입력 14→16 + `m_GlobalPointSize`, **프리팹 인스턴스
   오버라이드 28건**(SideBar/Toggle/DropDown guid 대상, 전부 18)).
   최종 씬 분포: 13×122 / 16×25 / 18×81 / 20×3 / 24×3 (+제외 32·40 각 1).

## 타이틀바 코너 (같은 날 후속 피드백)

타이틀바가 창 배경과 같은 `RoundedWindow`(4모서리 라운드) 스프라이트를 써서, 아래
구분선과 만나는 좌우 하단 라운드가 어색하게 보였다. **위 코너만 라운드**인 전용
스프라이트로 분리:

- 베이크: `Assets/UI/Baked/RoundedTitleBar.png` (28×28, RoundedWindow의 위 14줄 +
  아래 꽉 채움, spriteBorder 좌13/하2/우13/상13, guid 3f89e532…) — 씬의
  ChromeTitleBar×3·CardTitleBar·팝업 Head×4 + AlartDimmer Head가 사용.
- 런타임: `UiSprites.RoundedTitleBar`(MakeRounded topOnly) — GuideViewer 타이틀바.
- 창 본체(ChromeBg·CardBg·말풍선 등)는 기존 RoundedWindow 유지.
- 설정 창 NavRail(좌측 176px 컬럼)은 스프라이트 없는 사각 Image라 창의 좌측 하단
  라운드를 덮었다 — `RoundedNavRail.png`(좌하단만 라운드, border 좌13/하13/우2/상2,
  guid 0ad6d587…)로 교체(Sliced).

## 주의 — 다음에 씬 폰트를 만질 때

- 프리팹 자체 값만 바꾸면 안 된다: 그래픽·자비스·음성 탭 행들은 씬의 **PrefabInstance
  m_Modifications(propertyPath: m_fontSize/m_fontSizeBase)** 오버라이드가 이긴다.
- TMP는 `m_fontSize`와 `m_fontSizeBase`를 쌍으로 직렬화한다 — 둘 다 바꿔야 한다.

## 확인 필요(실측)

- 설정 창 각 탭(특히 그래픽 — 프레임 제한 행), 잠금 화면(제목 24·안내 20·입력 16·확인 16),
  Alert/다운로드 다이얼로그, 매핑 창 드롭다운(18), TalkingPanel 상단바(24) 육안 확인.
