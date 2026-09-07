# OpenMascotAI 브랜드 아이콘·히어로 이미지 설계 (2026-09-04)

## 1. 목적
저장소에 전용 브랜드 에셋이 없어 클라이언트 앱 아이콘은 캐릭터 감정 그림(`lucia_intro_idle.png`, 614×543 비정사각)을,
서버는 `sample.png`(실제 JPEG)를 파비콘·사이드바·About 세 곳에 돌려 쓰고 있었다.
네 가지를 새로 만들어 적용한다.

| 용도 | 산출물 | 적용 위치 |
|---|---|---|
| 공통 마크 | `openmascotai_mark.png` 512, 투명 | 서버 사이드바 로고 |
| About me 배너 (히어로와 같은 틀) | `openmascotai_about.png` 1280×400, 배경 = 각 앱 카드색 | 클라 About 탭 Profile Image(배경 `#262939`=UiTheme.Surface, Client 칩) · 서버 About 탭(배경 `#1E2128`=--panel, Server 칩) |
| GitHub 히어로 | `docs/brand/hero.png` 1280×400 | 루트·클라·서버 README 제목 바로 아래 |
| 클라이언트 아이콘 | `openmascotai_client_icon.png` 512 | `ProjectSettings.asset` Default Icon → exe·트레이(exe에서 추출) |
| 서버 아이콘 | `openmascotai_server.ico`(16~256) · `openmascotai_server_icon.png` 256 | pywebview 창·작업표시줄 · 웹 파비콘 |

## 2. 컨셉 — "말하는 마스코트"
- **마크** = 둥근 말풍선 + 두 개의 점 눈. 말풍선은 "대화", 눈은 "캐릭터(마스코트)". 형태 하나로 뜻이 전달되며 16px에서도 읽힌다.
- **색**은 각 프로젝트의 단일 출처 토큰을 그대로 쓴다. 클라 `UiTheme.Accent #7C5CFF`(보라), 서버 `--accent #4F8CFF`(파랑).
  - 공통 마크 = 보라→파랑 대각 그라데이션 풍선 + 흰 눈. 클라+서버가 합쳐진 하나의 제품.
  - 클라 아이콘 = 보라 타일(rx 58/256) + 흰 풍선 + 보라 눈 → "얼굴".
  - 서버 아이콘 = 어두운 타일(`#1E2128`, 서버 `--panel`) + 파랑 아웃라인 풍선 + 파랑 눈 → "무대 뒤 엔진". 32px 이하는 선 굵기 14→20.
- **About me 배너** = 히어로와 같은 틀(마크+워드마크+슬로건)에 해당 앱 칩 하나만, 배경은 그 앱의 카드색과 동일해 카드에 녹아든다. 마크 단독·로크업(마크+워드마크)은 심심하거나 어색하다는 사용자 판단으로 기각(2026-09-04). 배너에 이름이 있으므로 카드의 이름 텍스트(클라 `Title` TMP, 서버 `<h3>`)는 제거.
- **히어로** = 어두운 배경(`#181A21`) 위 마크 + 워드마크 "OpenMascotAI" + 한 줄 태그라인 + Client/Server 소형 아이콘 라벨 2개. 그 외 장식 없음.

검토한 대안: 고양이 귀 실루엣(특정 캐릭터에 묶임), 풍선+스파크(범용 AI 아이콘과 구분 안 됨), 서버에 랙 바·상태 점 추가(색이 셋으로 늘어 복잡) — 모두 기각.

## 3. 원본·생성
- 원본 SVG와 생성기: `docs/brand/`(`openmascotai-mark.svg`, `openmascotai-client-icon.svg`, `openmascotai-server-icon.svg`, `hero.svg`, `about-client.svg`, `about-server.svg`, `generate.py`).
- `python docs/brand/generate.py` 가 Chrome 헤드리스로 PNG를 뽑아 클라/서버 위치에 배치하고 ICO를 조립한다.
  ICO는 256 항목만 PNG 압축, 나머지는 비압축 32bpp DIB(Windows 관례, `LoadImageW` 16/256/기본 로드 확인).
- 색을 바꿀 때는 `generate.py` 상단 상수(PURPLE/BLUE/DARK_TILE)만 고치고 재실행한다. 각 앱의 토큰(`UiTheme.cs`, `style.css`)과 같은 값을 유지한다.

## 4. 적용 상세
### 클라이언트
- `Assets/Icons/Brand/` 신설. 아이콘은 `textureType 0`(Default), About 배너는 `textureType 8`(Sprite). 새 guid 발급.
- `ProjectSettings.asset` `m_BuildTargetIcons`(빈 타깃 = Default Icon) guid → 클라 아이콘. 별도 Standalone 아이콘 블록은 없고, `TrayIconService`가 exe에서 아이콘을 추출하므로 트레이도 함께 바뀐다.
- `MainScene.unity` About 카드 `Profile` Image의 `m_Sprite` guid → About 배너. Card의 VerticalLayoutGroup이 폭을 채우고(childControlWidth) 높이는 SizeDelta/LayoutElement를 따르므로 160→200으로 올림(preserveAspect, 배경이 카드색이라 여백 안 보임). 중복 이름 `Title` TMP는 `m_IsActive: 0`. Profile Button 색 전이는 평상시 1.0(카드에 녹음)·hover 0.86·눌림 0.75로 뒤집음(원래는 평상시 0.92·hover 1.0이라 배너가 평소에 사각형으로 떠 보였음). 코드 수정 없음.
- 캐릭터 감정 그림 5종은 인트로 `emotionSprite[5]`에서 계속 쓰므로 유지.

### 서버
- `openmascotai.py` `WINDOW_ICON` → `openmascotai_server.ico`. 헤더 검사·`webview.start(icon=...)` 전달 경로는 그대로(테스트 계약 유지).
- `index.html`: 파비콘 → `openmascotai_server_icon.png`, 사이드바 `#logo` → `openmascotai_mark.png`, About 이미지 → `openmascotai_about.png`(폭 640, 테두리 제거), 중복 제목 `<h3>OpenMascotAI - Server</h3>` 제거.
- `style.css` `#logo`: 사이드바 폭 100% → 96px 중앙 정렬.
- `lucia.ico`·`sample.png` 삭제(참조 0건 확인).

### README
- 루트·클라·서버 README 제목 바로 아래 `<p align="center"><img src=".../docs/brand/hero.png" width="960"></p>`.

## 5. 검증
- 서버 pytest 전체, 클라 EditMode 배치 테스트(씬·메타 무결성), Win32 `LoadImageW`로 ICO 로드.
- 사용자 실측: 빌드 exe/트레이 아이콘, 클라 About 탭 마크, 서버 창·작업표시줄·파비콘·사이드바·About, GitHub README 렌더.
