# 소개 영상 Implementation Plan

> **For agentic workers:** 이 계획은 화면 좌표·답의 내용을 실행 중에 보고 정해야 해서 **이 세션에서 직접**(superpowers:executing-plans) 실행한다. 단계는 체크박스(`- [ ]`)로 추적한다.

**Goal:** 배포판 1.0.1을 집 서버에 연결해 자동으로 조종·녹화하고, 긴 영상(3~4분)과 짧은 영상(약 1분)을 한국어·영어 자막으로 만든다.

**Architecture:** 스크래치 `video\` 아래에 도구 스크립트 다섯 개를 둔다 — 입력 조종(`drive.py`, Win32 SendInput), 녹화(`rec.py`, ffmpeg gdigrab 영상 + WASAPI 루프백 소리, 벽시계 시각으로 맞춤), 검은 배경(`bg.py`), 장면 실행(`scenes.py`), 편집(`edit.py`, 제목·끝 화면 그림 + ASS 자막 + ffmpeg 이어 붙이기). 저장소에는 설계·계획 문서만 남는다.

**Tech Stack:** Python 3.12(uv 임시 환경: `pyaudiowpatch`·`pillow`), ffmpeg(서버 `Lib/ffmpeg/ffmpeg.exe` — gdigrab·libx264·h264_nvenc), Windows 11.

**스펙:** `docs/superpowers/specs/2026-12-10-intro-video-design.md`

---

## 공통

- 스크래치 `S` = `C:\Users\RPIO_DEV_EX\AppData\Local\Temp\claude\5e4e7f0c8883a66d\ae04f7b7-c1a2-4c9e-818a-b0887ca86e61\scratchpad`, 작업 폴더 `S\video`
- ffmpeg: `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI\OpenMascotAI_Server\Lib\ffmpeg\ffmpeg.exe`(이하 `FF`), ffprobe는 같은 폴더
- 파이썬: `uv run --no-project --with pyaudiowpatch --with pillow python …`(uv 경로는 `…\WinGet\Packages\astral-sh.uv_…\uv.exe`)
- 집 서버 주소는 대화에서 받은 값으로 `settings.json` 에만 쓴다(저장소·문서·영상에 남기지 않는다)
- 앱은 `-logFile S\video\app.log` 로 띄운다 — 제품 이름이 사용자 앱과 같아 LocalLow `Player.log` 를 덮지 않게
- 녹화 전 `GetLastInputInfo` 로 사용자 입력이 1분 이상 없는지 본다. 사용자가 PC를 쓰기 시작하면 장면 사이에서 멈춘다

## Task 1: 도구 스크립트

**Files (스크래치):** `S\video\drive.py`, `S\video\rec.py`, `S\video\bg.py`

- [ ] **Step 1: `drive.py`** — 커서 이동(`SetCursorPos`, 부드럽게 여러 걸음), 왼쪽·오른쪽 클릭(SendInput 마우스), 유니코드 글자 입력(SendInput `KEYEVENTF_UNICODE`, 글자마다 down/up, 사람 속도 약 0.06초 간격), Enter·Esc(가상 키 0x0D·0x1B), `idle_seconds()`(GetLastInputInfo), `foreground_title()`(GetForegroundWindow·GetWindowTextW), `screenshot(path)`(PIL `ImageGrab.grab(all_screens=True)` 에서 주 모니터 영역 자르기)
- [ ] **Step 2: `rec.py`** — `Recorder(name)`:
  - 영상: `FF -f gdigrab -framerate 30 -draw_mouse 1 -offset_x X -offset_y Y -video_size 1920x1032 -use_wallclock_as_timestamps 1 -i desktop -c:v libx264 -preset ultrafast -crf 16 S\video\raw\<name>.mkv`(주 모니터의 가상 화면 좌표 X·Y는 실행 때 읽는다, 아래 1032 = 작업표시줄 제외)
  - 소리: `pyaudiowpatch` 로 기본 출력 장치의 루프백을 16-bit로 받아 `S\video\raw\<name>.wav`. 소리가 없을 때 루프백이 멈춰 길이가 줄지 않게, 같은 장치에 무음을 계속 흘리는 출력 스트림을 함께 연다. 첫 버퍼를 받은 벽시계 시각을 `<name>.json` 에 적는다
  - `stop()`: ffmpeg에 `q` 를 보내 끝내고, 소리 스레드를 멈춘다
  - `mux(name)`: `ffprobe` 로 mkv의 `start_time`(벽시계)을 읽어 소리 시작과의 차이만큼 `-itsoffset` 을 줘 `S\video\clips\<name>.mp4`(H.264 + AAC 48k)로 합친다
- [ ] **Step 3: `bg.py`** — tkinter로 주 모니터 크기의 테두리 없는 검은 창(맨 위 고정 아님). `--close` 로 끈다
- [ ] **Step 4: 문법 확인** — `python -m py_compile drive.py rec.py bg.py`(uv 환경)

## Task 2: 앱 준비

- [ ] **Step 1:** `dist\OpenMascotAI-v1.0.1-win64.zip` 을 `S\video\app` 에 푼다
- [ ] **Step 2:** `S\video\app\settings.json` 을 쓴다 — `server.ip`·`server.port`(대화에서 받은 집 서버), `misc.uiLanguage="ko"`·`misc.dailyGreeting=false`, `update.checkOnStartup=false`, `jarvis.enabled=true`·`jarvis.fileIndexOn=false`
- [ ] **Step 3:** 사용자 앱이 꺼져 있는지(`Get-Process OpenMascotAI`) 확인

## Task 3: 멈춤 — 녹화 허락

사용자에게 보낸다: 평소 캐릭터 앱 끄기, 소리 나는 프로그램 끄기, 스피커 음량 보통, 30~60분 동안 PC 쓰지 않기. "녹화 시작"이라고 하면 시작한다.

## Task 4: 시험 녹화와 좌표 잡기

- [ ] **Step 1:** 검은 배경을 띄우고 앱을 실행(`-logFile`) → 시작 화면이 끝날 때까지 기다린다(로그의 메인 진입 표식 `사운드 탭 배선 완료`)
- [ ] **Step 2:** 화면을 찍어 캐릭터 위치를 본다. 커서를 캐릭터 머리 옆에 두고 다시 찍어 입력창 위치를 정한다. 우클릭 메뉴의 '설정' 위치, 설정 창 탭 위치도 같은 방법으로
- [ ] **Step 3:** 10초 시험 녹화(입력창에 "안녕!" 하나) → `mux` → 프레임 몇 장과 소리 길이·싱크 확인
- [ ] **Step 4:** '새 대화 시작'(우클릭 메뉴)을 한 번 해 둔다

## Task 5: 장면 녹화

`scenes.py` 에 장면마다 함수 하나(시작 전 커서를 화면 밖 근처로, 끝난 뒤 말풍선이 닫힐 때까지 기다림). 장면마다 녹화 → 합침 → 2초 간격 프레임을 뽑아 확인(개인정보·잘린 답·이상한 답이면 다시).

- [ ] S1 첫 실행(앱을 녹화 중에 띄움)
- [ ] S2 대화 두 개(기분·힘든 날)
- [ ] S3 머리 쓰다듬기(클릭 두세 번)
- [ ] S4 자비스 — 설정 창 자비스 탭 보여 주기 → 계산기·계산 → 3분 타이머 → '소개영상' 폴더 만들기(확인 창이 뜨면 [확인]) → 되돌리기 → 서울 날씨
- [ ] S5 설정 창 둘러보기(캐릭터·그래픽·소리 탭)
- [ ] 정리: 계산기 닫기, 타이머 취소("타이머 취소해줘"), 바탕화면 '소개영상' 폴더가 없는지 확인

## Task 6: 편집

- [ ] **Step 1:** 제목·끝 화면·관리 패널 슬라이드 그림(1920×1080, PIL — 로고 `docs/brand/hero.png`, 설명서 그림 `docs/manual/ko/images/server/library.png`·`character.png`)
- [ ] **Step 2:** 장면별 자막(ASS, 맑은 고딕, 한국어 위·영어 아래) — 말풍선 답은 그대로 보이므로 자막은 무엇을 하는 장면인지만
- [ ] **Step 3:** 긴 영상: 제목 → S1 → S2 → S3 → S4 → S5 → 패널 슬라이드 → 끝 화면. 짧은 영상: 제목(짧게) → S2 한 개 → S3 → S4의 계산기·폴더 → 끝 화면. 1920×1080(녹화 1032줄은 위아래 검은 띠), H.264 CRF 20 + AAC 160k, `-movflags +faststart`
- [ ] **Step 4:** 결과의 프레임 몇 장을 직접 열어 보고, 소리 싱크·자막 겹침을 확인

## Task 7: 전달과 정리

- [ ] 결과 두 파일 경로와 길이를 사용자에게 알리고 확인을 받는다(저장소·릴리스에 올릴지는 사용자 결정)
- [ ] 시험 앱 프로세스 종료, 검은 배경 종료, `S\video\app` 삭제(영상과 원본 클립은 사용자 확인 뒤 정리)

## Self-Review

- 스펙 장면 1~8 → Task 5(S1~S5)·Task 6(제목·패널·끝 화면). 짧은 영상 → Task 6 Step 3
- 목소리 → Task 1 Step 2(루프백·무음 스트림)
- 개인정보 → 새 대화(Task 4 Step 4), 프레임 확인(Task 5), 최종 확인(Task 7), 서버 주소는 settings.json에만
- 계산기(메모장·크롬 아님) → S4
- 녹화 허락 → Task 3
