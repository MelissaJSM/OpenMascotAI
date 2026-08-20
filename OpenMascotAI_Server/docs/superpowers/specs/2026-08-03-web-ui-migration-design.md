# Lucia 관리 UI 웹 전환 설계 (PyQt5 → pywebview + FastAPI + 순수 웹)

- 날짜: 2026-08-03
- 상태: 승인됨
- 브랜치: ui-layout-rebuild

## 배경과 목표

현재 관리 UI는 PyQt5 기반이며 네 가지 문제가 있다: 구식 외관/스타일링 한계,
PyQt5 지원 불안, `.ui` XML + 시그널/슬롯 개발 방식의 난해함, AI 협업 비효율.
또한 Windows뿐 아니라 Ubuntu 데스크톱에서도 동작해야 한다.

UI를 웹 기술(순수 HTML/CSS/JS, 빌드 도구 없음)로 전면 재작성하고, 창은
pywebview 우선·기본 브라우저 폴백으로 띄운다. PyQt5 의존성은 완전히 제거한다.

핵심 제약:

- 현재 UI는 단순 화면이 아니라 메인 Lucia 서버(FastAPI)·llama-server·GptSoVits를
  자식 프로세스로 기동/감시하는 런처다. 따라서 관리 백엔드는 기존
  `Core/server/app.py`(메인 서버)에 넣을 수 없고 별도 상시 프로세스여야 한다.
- 기능은 1:1 이전이 원칙. 이번 작업에서 기능 추가·삭제는 하지 않는다.
- 무설치 배포 지향. Windows는 OS 내장 WebView2, Ubuntu는 WebKit2GTK
  시스템 패키지 또는 브라우저 폴백.

## 아키텍처

### 프로세스 구성

```
lucia_manager.py (새 진입점, ui_main.py 대체)
 ├─ 관리 서버 (FastAPI, 127.0.0.1:전용포트) ← UI와 수명 공유
 │   ├─ 정적 파일 서빙: Ui/web/
 │   ├─ REST API: 서버 기동/정지, 설정 저장, 다운로드, SQL/RAG 테스트 등
 │   ├─ WebSocket /ws: 로그·서버 상태·다운로드 진행률·GPU 사용량 푸시
 │   └─ 프로세스 슈퍼바이저: 메인 서버·llama-server·GptSoVits 자식 프로세스 관리
 └─ 창 껍데기: pywebview 시도 → 실패 시 기본 브라우저로 폴백
```

- 관리 서버 포트는 메인 서버와 별개이며 127.0.0.1 바인딩(외부 접근 차단).
- 포트 충돌 시 다음 포트를 자동 탐색하고, 창은 실제 바인딩된 포트로 접속한다.
- pywebview 창 닫힘 → graceful shutdown. 브라우저 폴백 모드에서는 창 닫힘을
  감지하지 않으며 UI의 종료 버튼으로만 종료한다.

### 폴더 구조 (CLAUDE.md의 UI/CORE 분리 원칙 유지)

```
Core/manager/          관리 서버 백엔드 (신규)
  app.py               관리용 FastAPI 앱 + 라우트
  supervisor.py        자식 프로세스 기동/감시 (server_control.py 포팅)
  downloads.py         모델 다운로드 (download_task/archive_download_task 포팅)
  registry.py          모델 레지스트리 + 다운로드 오케스트레이션
  log_bus.py           logging.Handler → WS 브로드캐스트
Ui/web/                프런트 정적 파일 (신규)
  index.html
  css/
  js/                  api.js, ws.js, tabs/*.js (ES 모듈)
lucia_manager.py       진입점 (신규)
```

전환 완료 후 기존 `Ui/*.py`, `Ui/untitled.ui`, `ui_main.py`를 삭제하고
PyQt5 의존성을 제거한다.

### 통신 규약

- 명령은 REST: `POST /api/server/start`, `POST /api/server/stop`,
  `GET/PUT /api/config`, `POST /api/downloads/...`, `POST /api/shutdown` 등.
- 실시간 이벤트는 WebSocket 단일 채널 `/ws`:
  `{type: "log"|"status"|"download_progress"|"gpu", payload: {...}}` JSON.
  기존 시그널/슬롯 연결을 전부 이 이벤트 버스로 치환한다.

## 기존 코드 포팅 매핑

| 기존 (PyQt5) | 새 구조 | 비고 |
|---|---|---|
| `server_control.py` (QProcess) | `supervisor.py` — `asyncio.create_subprocess_exec` | 헬스 폴링(QTimer)→asyncio 태스크. 출력 청크 버퍼, NUL/ANSI 정화, 무해 로그 숨김, [진단] 블록 로직 그대로 이식 |
| `download_task.py`, `archive_download_task.py` | `downloads.py` — httpx 스트리밍 | 진행률은 WS `download_progress` 이벤트, 아카이브 즉시 해제 유지 |
| `download_controller.py`, `model_registrys.py` | `registry.py` + REST | QAT 5키 레지스트리 데이터 그대로 이동 |
| `config_binding.py` | 제거 — `GET/PUT /api/config` | 위젯↔JSON 수동 바인딩 소멸. 프런트 JS가 config JSON을 폼에 직접 매핑 |
| `gpu_panel.py` | `Core/gpu_info.py` 재사용 + WS `gpu` 이벤트 | 백엔드 신규 코드 최소 |
| `qt_log_handler.py` | `log_bus.py` | system/llm 로거 분리 유지, 레벨별 색상은 프런트 CSS |
| `system_controller.py` | REST 엔드포인트로 분해 | SQL/RAG 테스트, 필수 파일 점검, llama.cpp 업데이트 확인 등 |
| `nav_controller.py`, `untitled.ui` | 프런트 HTML/CSS/JS | XML 레이아웃 소멸 |
| `ui_main.py` | `lucia_manager.py` | FFmpeg PATH 주입 등 부트스트랩 이식 |

### 파일 선택기

QFileDialog 대체는 서버 측 파일 목록 API(`GET /api/browse?dir=...`) 기반의
웹 파일 선택기로 통일한다. pywebview 모드와 브라우저 폴백 모드의 동작이
완전히 같아진다. 네이티브 다이얼로그는 사용하지 않는다.

## 프런트 구성

- 탭 7개 유지: 모니터링 / LLM / TTS·필터 / 라이브러리(필수 파일·Gemma4_QAT
  서브탭) / 캐릭터 / SQL / About Me.
- `index.html` 하나 + 탭별 JS 모듈(`js/tabs/*.js`) + 공용 `js/api.js`(REST 래퍼),
  `js/ws.js`(이벤트 버스 구독). 프레임워크·빌드 도구 없이 ES 모듈만 사용.
- 다크 테마 기본, CSS 변수로 색상 일원화.
- 로그 뷰어: 레벨별 색상 + 자동 스크롤(기존 QTextBrowser 동작 재현).

## 종료·오류 처리

- 종료 경로: 창 닫힘(pywebview) 또는 종료 버튼 → `POST /api/shutdown` →
  진행 중 다운로드 취소 → 자식 프로세스 트리 종료(Windows `taskkill /T`,
  POSIX `killpg`) → 관리 서버 종료. 기존 `graceful_shutdown` 순서 유지.
- 자식 프로세스 비정상 종료 시 기존 실패 진단(`failure_diagnosis`) 경로로
  원인/해결/근거 블록을 생성해 WS로 강조 전달한다.

## 테스트 전략

- 관리 서버: FastAPI TestClient / httpx.ASGITransport 기반 REST·WS 계약 테스트.
- 기존 테스트 중 Ui 컨트롤러 대상은 위 계약 테스트로 재작성, Core 대상은 무변경.
- 프런트 JS는 로직이 얇으므로 자동 테스트 없이 수동 스모크로 커버.

## 마이그레이션 순서 (병행 개발 후 일괄 전환)

1. `Core/manager/` 백엔드 + 테스트 — 기존 PyQt5 UI는 그대로 동작 유지
2. `Ui/web/` 프런트 + `lucia_manager.py` 진입점
3. 양쪽 수동 스모크 — Windows 먼저, Ubuntu는 이후
4. 기존 `Ui/*.py`·`untitled.ui`·`ui_main.py` 삭제, PyQt5 의존성 제거

## 리스크와 대응

- pywebview 리눅스 의존성(WebKit2GTK) 미설치 → 브라우저 폴백으로 무조건 동작.
- 브라우저 폴백에서 창 닫힘 미감지 → 종료 버튼으로만 종료(의도된 단순화).
- QProcess→asyncio 포팅 중 동작 차이(출력 버퍼링, 종료 시그널) → supervisor
  계약 테스트로 기존 동작(청크 버퍼, 트리 종료, 재시작 예약)을 고정한다.
