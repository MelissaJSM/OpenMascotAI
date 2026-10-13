# 관리 패널 사용자 중심 UI 1단계 — 서버 ② 화면 문구 다시 쓰기·새 읽기 전용 정보 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 패널 기본 화면에 나오는 서버 문구(다운로드 상태·오류, 서버 업데이트, 컨셉 만들기, 백업·되돌리기·초기화·데이터 파일 열기 실패, 외부 서비스 연결 확인, '처음 설정' 준비 상태, 그래픽카드 메모리 예상 메모)를 쉬운 말로 다시 쓰고 기술 원문은 `tech` 칸('▸ 자세히')으로 옮긴다. 없는 화면을 가리키는 문구를 새 탭 이름으로 바꾼다 — 스펙 §6-2 목록과, 같은 옛 이름(라이브러리·필수 파일·LLM·모니터링 탭)을 쓰는 대화 엔진 준비 사유·API 키 안내·미리 듣기 거부·점검 로그까지. 새 읽기 전용 정보 둘 — 이 PC의 사설 IPv4 주소(`config.LAN_ADDRESSES`)와 서버 설정 기본값(`defaults`·`defaults_ignore`) — 을 `GET /api/config`에 싣는다. 기본 화면 문구 금지어 게이트를 파일 단위로 넓히고, 서버 문자열 리터럴에 옛 탭 이름이 다시 들어오지 않게 막는 게이트를 더한다.

**Architecture:** 화면 문구는 그 문구를 만드는 서버 모듈에서 고친다(웹 JS는 그대로 — 받은 문구를 `tMsg`로 그린다). 실패 응답·이벤트에는 `tech`(원문 — 예외 이름·HTTP 상태·포트·빠진 표 이름)를 덧붙이고, 기계가 고를 값이 필요한 곳에는 `code`/`error_code`를 둔다(컨셉 만들기 409 `server_running`·`busy`, 연결 확인 `address`·`no_key`·`key_rejected`·`timeout`·`network`·`bad_response`·`service_error`). 업데이트는 오류 코드별 쉬운 사유 표(`update/service.py` `_FAILURE_TEXT`)를 진행 줄과 [지금 업데이트] 거부에 쓴다(예외 원문은 지금처럼 `status.error`). 게이트(`tests/manager/test_basic_view_copy.py`)는 번역 추출기(`scripts/i18n/i18n_scan.scan_python`)로 파일의 화면 문구를 모아 용어 검사기(`scripts/ui/check_simple_view.py`)로 한국어·영어를 검사한다 — 고급 전용 문구는 파일마다 빼기(`BASIC_VIEW_FILES`)·고르기(`BASIC_VIEW_ONLY`) 목록으로 가른다. 옛 탭 이름 게이트는 `ast`로 `Core`의 문자열 리터럴(독스트링·주석 제외)을 모두 본다. 네트워크 주소는 새 모듈 `Core/runtime/lan_addresses.py`(psutil — 이미 의존성), 기본값은 `config_service.setting_defaults()`(빈 메모리 DB에 `serverSettings` DDL로 행을 만들어 읽음 — '서버 설정 처음으로'와 같은 값). 스펙: `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §4·§6-2·§7·§8, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §5.

**Tech Stack:** Python 3.13(FastAPI·pytest·psutil·sqlite3), `scripts/ui` 용어 검사기, `scripts/i18n` 번역 도구.

**작업 환경:**
- 이 계획은 ① 계획 `docs/superpowers/plans/2026-10-13-control-panel-3a-server-diagnosis.md`가 끝난 뒤에 실행한다(게이트 파일 `tests/manager/test_basic_view_copy.py`를 ①이 만든다).
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. 시작 전에 `git status --short`에 `?? result.json`과 아직 커밋하지 않은 계획 문서(`?? docs/superpowers/plans/…`) 말고는 없어야 한다(다른 단계의 미커밋 변경이 이 계획의 커밋에 섞이지 않게). 웹 JS·HTML·CSS는 고치지 않는다(`Ui/web/i18n/en.json`은 번역 도구가 고친다).
- 문구는 2단계 뒤의 탭 이름(홈·캐릭터·기억·대화 모델·목소리·듣기·다운로드·기기 연결·데이터·업데이트·정보·기록·진단)과 영어 이름(Home·Character·Memory·Chat model·Voice & listening·Downloads·Devices·Data·Update·About·Logs & diagnostics)을 쓴다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`를 붙인다.
- 서버 테스트는 `OpenMascotAI_Server` 폴더에서, 번역 게이트(`scripts/i18n`, 지금 44개)와 `scripts/ui`는 저장소 루트에서 돌린다.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 화면 문구는 `ui_str`·`ui_text`·`ui_fields`, 로그·원문은 감싸지 않는다(로그는 자동 제외 — `tech` 원문은 한국어를 넣지 않는다). 새 한국어 문구는 Task마다 `$PY scripts/i18n/i18n_scan.py sync` → 스크래치 폴더에 채움 파일 → `fill web <파일>` → `missing web`이 `[]`. `sync`는 코드에서 사라진 옛 문구도 표에서 지운다(− 숫자).
- 한국어·역슬래시가 든 파일은 Bash heredoc 대신 Write/Edit 도구로 쓴다. `\uXXXX` 이스케이프는 쓰지 않는다.
- CPU 사용을 낮게: 테스트는 Task가 적은 파일만 돌리고, 서버 전체 pytest는 Task 11에서 한 번만.
- Expected의 테스트 수는 이 계획을 쓴 시점(2026-10-13 저장소에 ① 계획을 적용한 상태) 기준이다. 웹 단계(1단계 기반·2단계 탭 이동)가 같은 테스트 파일에 테스트를 더했으면 `passed`·`deselected` 수만 다를 수 있다 — `failed` 수와 실패하는 테스트가 같으면 된다.
- 추적하지 않는 `result.json`은 건드리지 않는다. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>`의 `{구현 모델 이름}`은 구현하는 모델 이름으로 바꿔 쓴다(예: `Claude Opus 5.5`).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` | 파일 단위 게이트(`BASIC_VIEW_FILES`·`BASIC_VIEW_ONLY`·`_file_keys`) — Task마다 파일을 더한다. 옛 탭 이름 게이트(`test_server_strings_do_not_name_old_screens`, Task 10) |
| `OpenMascotAI_Server/Core/manager/download_jobs.py`·`downloads.py` | 다운로드 상태·오류 쉬운 말, 진행 이벤트에 `tech` |
| `OpenMascotAI_Server/Core/manager/update/service.py` | 실패 코드별 쉬운 사유(`_FAILURE_TEXT`·`failure_text`), [지금 업데이트] 거부 문구, 업데이트 잡 `tech` |
| `OpenMascotAI_Server/Core/manager/startup_checks.py` | 기동 점검 로그의 옛 탭 이름("필수 파일 탭"·"라이브러리 탭") |
| `OpenMascotAI_Server/Core/manager/concept_gen.py`·`routes/character.py` | 컨셉 만들기 오류·진행 쉬운 말, `ConceptGenError.tech`·`ConceptGenBusy.code`, 응답·이벤트에 `tech`·`code` |
| `OpenMascotAI_Server/Core/manager/db_backup.py`·`db_service.py`·`routes/db.py`·`routes/system.py`·`diag_bundle.py` | 백업·되돌리기·초기화 결과와 데이터 파일 열기 실패(`DbProblem`·`/api/state.db_error_tech`) |
| `OpenMascotAI_Server/Core/manager/routes/llm_api.py` | 연결 확인 결과 분류(`error_code`·쉬운 `error`·`tech`) |
| `OpenMascotAI_Server/Core/manager/readiness.py`·`autostart.py`·`app.py` | '처음 설정' 대화 모델 준비 문구(+`tech`), 자동 시작 안내의 옛 화면 이름 |
| `OpenMascotAI_Server/Core/hardware/vram_estimate.py` | 그래픽카드 메모리 예상 메모 다섯 가지 |
| `OpenMascotAI_Server/Core/runtime/lan_addresses.py` (새) | 이 PC의 사설 IPv4 목록 |
| `OpenMascotAI_Server/Core/manager/routes/config.py` | `GET /api/config` — `config.LAN_ADDRESSES`(읽기 전용, PUT은 버림)·최상위 `defaults`·`defaults_ignore` |
| `OpenMascotAI_Server/Core/manager/config_service.py` | `setting_defaults()`·`DEFAULTS_IGNORE` |
| `OpenMascotAI_Server/Core/LlamaCpp/backend_select.py`·`binaries.py`, `Core/runtime/essential_check.py`, `Core/llm/client.py`·`providers/*`, `Core/manager/supervisor_launch.py`·`routes/downloads.py`·`routes/tts.py`·`startup_checks.py`(주석), `Core/speech/speaker.py`·`tts_launcher.py`·`tts_speed.py` | 남은 옛 탭 이름 → 새 이름(Task 10) |
| 테스트 | `test_download_jobs.py`·`test_downloads.py`·`test_update_service.py`·`test_concept_gen.py`·`test_db_health.py`·`test_db_service.py`·`test_manager_app.py`·`test_routes_llm_api.py`·`test_readiness.py`·`test_vram_estimate.py`·`test_routes_vram.py`·`test_lan_addresses.py`(새)·`test_routes_access.py`·`test_config_service.py`·`test_config_restart_keys.py`·`test_llamacpp_backend_select.py`·`test_llamacpp_binaries.py`·`test_llm_handler_api_mode.py`·`test_supervisor_api_mode.py` |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구의 영어(도구가 고친다) |

`tech` 칸 정리 — 웹 '▸ 자세히'가 보일 원문. 한국어 문장을 넣지 않는다(번역 대상이 아니다).

| 응답·이벤트 | 기본 화면 문구 | `tech` | 기계용 값 |
|---|---|---|---|
| `download_progress` | `status_text` | 실패 사유(`HTTP 404`·`예외: 메시지`), 다음 실행이 지움 | `error_code`(그대로) |
| 업데이트 잡 `download_progress` | `상태: 실패 — {쉬운 사유}` | `예외: 메시지` | `error_code`(그대로) |
| `POST /api/character/generate` 400·409 | `detail`(+`detail_i18n`) | 예외·포트·백엔드 | 409 `code`: `server_running`·`busy` |
| `concept_gen` 이벤트 | `detail`(+`detail_i18n`) | 실패 원문(없으면 `""`) | `stage` |
| `GET /api/db/export` 실패·`POST /api/db/import`·`reset-settings`·`clear-logs` | `error`(+`error_i18n`) | 예외·빠진 표 | — |
| `/api/state` | `db_error`(+`db_error_i18n`) | `db_error_tech` | — |
| `POST /api/llm/test` 실패 | `error`(+`error_i18n`) | 서비스 예외 원문(+`tech_i18n`) | `error_code` |
| `GET /api/setup-check`의 `model` | `problem`(+`problem_i18n`) | 모델 폴더 판정 사유(+`tech_i18n`) | — |

---

### Task 1: 파일 단위 게이트 + 다운로드 상태·오류

**Files:**
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`
- Modify: `OpenMascotAI_Server/Core/manager/download_jobs.py`
- Modify: `OpenMascotAI_Server/Core/manager/downloads.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_download_jobs.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_downloads.py`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (번역 도구가 고친다)

웹 `library.js`의 `DOWNLOAD_ERROR_TEXT`와 같은 원문인 네 문구(연결 실패·시간 초과·저장 공간 부족·권한 없음)와 `library.js`가 `"설치 완료"`를 찾는 `상태: 다운로드·설치 완료!`는 그대로 둔다.

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`에 번역 추출기를 불러온다(Edit 도구).

바꾸기 전:
```python
GATE = _load_script("check_simple_view", "scripts/ui/check_simple_view.py")
TERMS = GATE.load_terms()
```
바꾼 뒤:
```python
GATE = _load_script("check_simple_view", "scripts/ui/check_simple_view.py")
TERMS = GATE.load_terms()
SCAN = _load_script("i18n_scan", "scripts/i18n/i18n_scan.py")
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` 끝에 파일 단위 검사를 덧붙인다(Edit 도구).

바꾸기 전:
```python
    problems = []
    for where, d in _diagnoses():
        problems += _check(f"{where}/summary", d.summary)
        problems += _check(f"{where}/advice", d.advice)
    assert not problems, "\n".join(problems)
```
바꾼 뒤:
```python
    problems = []
    for where, d in _diagnoses():
        problems += _check(f"{where}/summary", d.summary)
        problems += _check(f"{where}/advice", d.advice)
    assert not problems, "\n".join(problems)


# ── 파일 단위(스펙 §6-2) — 화면 문구(ui_str·ui_fields·ui_text 리터럴)를 번역 추출기와 같은 규칙으로 모은다 ──────────
# BASIC_VIEW_FILES: 파일 → 기본 화면에 나오지 않아 빼는 문구(이유는 주석에). 나머지 화면 문구는 전부 검사한다.
# BASIC_VIEW_ONLY: 화면 문구 대부분이 고급(개발자 도구 등)인 파일 → 검사할 기본 화면 문구만.
BASIC_VIEW_FILES = {
    "Core/manager/download_jobs.py": set(),
    "Core/manager/downloads.py": set(),
}
BASIC_VIEW_ONLY: dict = {}


def _file_keys(rel: str) -> set:
    """서버 파일의 화면 문구 키 — i18n_scan.scan_python(번역 게이트와 같은 추출 규칙, 한글이 든 리터럴만)."""
    path = SERVER_DIR / rel
    scan = SCAN.scan_python(f"OpenMascotAI_Server/{rel}", path.read_text(encoding="utf-8"), False)
    return {key.ko for key in scan.keys}


def test_basic_view_files_have_no_dev_terms():
    """기본 화면에 나오는 서버 문구(다운로드·업데이트·컨셉·데이터·연결 확인·준비 상태·메모리 예상)에 금지어가 없다 — 한국어·영어.
    빼기·고르기 목록이 코드에 없는 문구를 가리키면 실패한다(문구를 고치며 목록을 빠뜨리지 않게)."""
    problems = []
    for rel, skip in BASIC_VIEW_FILES.items():
        keys = _file_keys(rel)
        problems += [f"{rel}: 빼기 목록에만 있는 문구 {k!r}" for k in sorted(skip - keys)]
        problems += [p for k in sorted(keys - skip) for p in _check(rel, k)]
    for rel, only in BASIC_VIEW_ONLY.items():
        keys = _file_keys(rel)
        problems += [f"{rel}: 고르기 목록에만 있는 문구 {k!r}" for k in sorted(only - keys)]
        problems += [p for k in sorted(only & keys) for p in _check(rel, k)]
    assert not problems, "\n".join(problems)
```

`OpenMascotAI_Server/tests/manager/test_download_jobs.py`의 미업로드 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert last["running"] is False and "미업로드" in last["status_text"]
```
바꾼 뒤:
```python
    assert last["running"] is False and "준비 중" in last["status_text"]
```

`OpenMascotAI_Server/tests/manager/test_download_jobs.py`의 HTTP 오류 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    last = bus.events[-1][1]
    assert last["error"] == "HTTPStatusError"
    assert "에러" in last["status_text"] and last["done"] is False
```
바꾼 뒤:
```python
    last = bus.events[-1][1]
    assert last["error"] == "HTTPStatusError"
    assert last["status_text"] == "상태: 받지 못했습니다 — 잠시 뒤 다시 시도하세요" and last["done"] is False
    assert last["tech"] == "HTTPStatusError: 404"             # 사유 원문은 '▸ 자세히'로(스펙 2026-10-13 §6-2)
```

`OpenMascotAI_Server/tests/manager/test_download_jobs.py`의 상태 템플릿 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
def test_status_text_i18n_template_then_reset_by_fixed_report(tmp_path, monkeypatch):
    """값이 끼는 상태 문구는 status_text_i18n 템플릿을 싣고, 이어진 고정 문구 보고가 그것을 None으로 되돌린다
    (report가 self.last에 병합하므로 옛 템플릿이 남으면 받는 쪽이 이전 문구로 번역한다 — 계획 Task 22).
    알 수 없는 오류는 예외 이름을 끼운 "상태: 에러 ({0})"로 남는다."""
    def boom(url):
        raise ValueError("odd payload")
    monkeypatch.setattr(dl, "http_get_stream", boom)
    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="G", url="http://x/a.zip", save_dir=str(tmp_path),
                     already_installed=lambda: False)
    assert job.last["status_text_i18n"] is None          # 초기 "상태: 대기"
    job.run()
    last = bus.events[-1][1]
    assert last["status_text_i18n"] == {"tpl": "상태: 에러 ({0})", "args": ["ValueError"]}
    assert last["error_code"] == "unknown"

    job.already_installed = lambda: True
    job.run()
    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 이미 설치됨" and last["status_text_i18n"] is None
```
바꾼 뒤:
```python
def test_unknown_failure_keeps_the_reason_in_tech_and_the_next_run_clears_it(tmp_path, monkeypatch):
    """알 수 없는 오류의 상태 줄은 쉬운 말(예외 이름 없음)이고 사유 원문은 tech로 싣는다(웹 '▸ 자세히', 스펙 2026-10-13
    control-panel-ui §6-2). 다음 실행이 tech를 지우고, 고정 문구 보고는 status_text_i18n을 None으로 둔다(report가 self.last에
    병합하므로 옛 값이 남으면 받는 쪽이 이전 문구를 보인다 — 계획 Task 22)."""
    def boom(url):
        raise ValueError("odd payload")
    monkeypatch.setattr(dl, "http_get_stream", boom)
    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="G", url="http://x/a.zip", save_dir=str(tmp_path),
                     already_installed=lambda: False)
    assert job.last["status_text_i18n"] is None and job.last["tech"] is None     # 초기 "상태: 대기"
    job.run()
    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 받지 못했습니다 — 잠시 뒤 다시 시도하세요" and last["status_text_i18n"] is None
    assert last["error_code"] == "unknown" and last["tech"] == "ValueError: odd payload"

    job.already_installed = lambda: True
    job.run()
    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 이미 설치됨" and last["status_text_i18n"] is None
    assert last["tech"] is None
```

`OpenMascotAI_Server/tests/manager/test_download_jobs.py`의 최신 버전 확인 실패 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
def test_latest_release_failure_nests_reason_template(tmp_path):
    """최신 버전 확인 실패 사유(ui_text RuntimeError)는 status_text_i18n args에 중첩 템플릿으로 실린다."""
    from Core.runtime.ui_text import ui_text

    def provider():
        raise RuntimeError(ui_text("이번 릴리즈({0})에 {1} 자산이 없습니다", "b1", "CUDA 13.3"))
    bus = FakeBus()
    ArchiveJob(bus=bus, key="L", save_dir=str(tmp_path), url_provider=provider).run()
    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 최신 버전 확인 실패 — 이번 릴리즈(b1)에 CUDA 13.3 자산이 없습니다"
    assert last["status_text_i18n"] == {"tpl": "상태: 최신 버전 확인 실패 — {0}",
                                        "args": [{"tpl": "이번 릴리즈({0})에 {1} 자산이 없습니다",
                                                  "args": ["b1", "CUDA 13.3"]}]}
    job = ArchiveJob(bus=FakeBus(), key="N", save_dir=str(tmp_path),
                     url_provider=lambda: (_ for _ in ()).throw(OSError("dns")))
    job.run()
    assert job.last["status_text_i18n"] == {"tpl": "상태: 최신 버전 확인 실패 — {0}",
                                            "args": [{"tpl": "네트워크를 확인하세요", "args": []}]}
```
바꾼 뒤:
```python
def test_latest_release_failure_says_what_happened_and_keeps_the_reason_in_tech(tmp_path):
    """최신 버전 확인 실패 — 우리 진단(RuntimeError: 릴리스에 자산 없음 등)은 "지금 받을 새 버전이 없다", 그 밖(네트워크)은
    "확인하지 못했다 — 인터넷 연결"로 가른다. 사유 원문(CUDA 줄 이름 등)은 기본 화면 문구가 아니라 tech에 싣는다."""
    from Core.runtime.ui_text import ui_text

    def provider():
        raise RuntimeError(ui_text("이번 릴리즈({0})에 {1} 자산이 없습니다", "b1", "CUDA 13.3"))
    bus = FakeBus()
    ArchiveJob(bus=bus, key="L", save_dir=str(tmp_path), url_provider=provider).run()
    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 지금 받을 수 있는 새 버전을 찾지 못했습니다 — 잠시 뒤 다시 시도하세요"
    assert last["status_text_i18n"] is None
    assert last["tech"] == "RuntimeError: 이번 릴리즈(b1)에 CUDA 13.3 자산이 없습니다"
    job = ArchiveJob(bus=FakeBus(), key="N", save_dir=str(tmp_path),
                     url_provider=lambda: (_ for _ in ()).throw(OSError("dns")))
    job.run()
    assert job.last["status_text"] == "상태: 새 버전을 확인하지 못했습니다 — 인터넷 연결을 확인하세요"
    assert job.last["tech"] == "OSError: dns"
```

`OpenMascotAI_Server/tests/manager/test_downloads.py`의 llama.cpp 최신 버전 조회 실패 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert "최신 버전 확인 실패" in bus.events[-1][1]["status_text"]
```
바꾼 뒤:
```python
    assert "새 버전을 확인하지 못했습니다" in bus.events[-1][1]["status_text"]
```

`OpenMascotAI_Server/tests/manager/test_downloads.py`의 설치 보류 테스트(빌드를 못 알아봄)를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert "설치 보류" in bus.events[-1][1]["status_text"]


def test_latest_release_holds_install_when_archive_corrupt(tmp_path, monkeypatch):
```
바꾼 뒤:
```python
    assert "설치를 미뤘습니다" in bus.events[-1][1]["status_text"]


def test_latest_release_holds_install_when_archive_corrupt(tmp_path, monkeypatch):
```

`OpenMascotAI_Server/tests/manager/test_downloads.py`의 설치 보류 테스트(열리지 않는 파일)를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert "설치 보류" in bus.events[-1][1]["status_text"]


def test_latest_release_keeps_archive_when_install_fails(tmp_path, monkeypatch):
```
바꾼 뒤:
```python
    assert "설치를 미뤘습니다" in bus.events[-1][1]["status_text"]


def test_latest_release_keeps_archive_when_install_fails(tmp_path, monkeypatch):
```

`OpenMascotAI_Server/tests/manager/test_downloads.py`의 cudart 자산 없음 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    text = bus.events[-1][1]["status_text"]
    assert "최신 버전 확인 실패" in text and "cudart" in text
```
바꾼 뒤:
```python
    last = bus.events[-1][1]
    assert "새 버전을 찾지 못했습니다" in last["status_text"] and "cudart" in last["tech"]
```

`OpenMascotAI_Server/tests/manager/test_downloads.py`의 진행 이벤트 키 집합 테스트에 `tech`를 넣는다(Edit 도구).

바꾸기 전:
```python
    """행마다 필드가 다르면 프런트가 .get 방어를 강요당한다 — 키 집합을 균질하게 유지.
    error_code(D17)·available·installed·size_bytes(R3, 웹 W2 U5)도 모든 행에 같이 실린다."""
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path))
    key_sets = {frozenset(payload) for payload in mgr.snapshot().values()}

    assert len(key_sets) == 1
    assert {"key", "running", "done", "error", "error_code", "pct", "received", "total",
```
바꾼 뒤:
```python
    """행마다 필드가 다르면 프런트가 .get 방어를 강요당한다 — 키 집합을 균질하게 유지.
    error_code(D17)·available·installed·size_bytes(R3, 웹 W2 U5)·tech(실패 원문, 스펙 2026-10-13 §6-2)도 모든 행에 같이 실린다."""
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path))
    key_sets = {frozenset(payload) for payload in mgr.snapshot().values()}

    assert len(key_sets) == 1
    assert {"key", "running", "done", "error", "error_code", "tech", "pct", "received", "total",
```

`OpenMascotAI_Server/tests/manager/test_downloads.py`의 CUDA 두 파일 진행 테스트가 cudart 단계를 새 상태 줄로 찾게 한다(Edit 도구).

바꾸기 전:
```python
    i = next(i for i, p in enumerate(payloads) if "cudart" in p["status_text"])
```
바꾼 뒤:
```python
    i = next(i for i, p in enumerate(payloads) if "추가 파일" in p["status_text"])
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py tests/manager/test_download_jobs.py tests/manager/test_downloads.py -q -p no:cacheprovider`
Expected: FAIL — `11 failed, 119 passed`. 게이트는 옛 다운로드 문구의 금지어(`Core/manager/download_jobs.py [ko] engine-names: 'CUDA'` 등)로, 다운로드 테스트 10개는 새 문구 단언·`KeyError: 'tech'`·진행 이벤트 키 집합(`tech` 없음)으로 실패

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/manager/download_jobs.py` 머리 주석의 payload 줄을 바꾼다(Edit 도구).

바꾸기 전:
```python
#   key, running, done, error, error_code, pct, received, total, speed_bps, eta_s,
#   status_text, status_text_i18n, disabled, available, installed, size_bytes
```
바꾼 뒤:
```python
#   key, running, done, error, error_code, tech, pct, received, total, speed_bps, eta_s,
#   status_text, status_text_i18n, disabled, available, installed, size_bytes
# tech는 실패 사유 원문(예외 이름·HTTP 상태 — 웹 '▸ 자세히', 스펙 2026-10-13 control-panel-ui §6-2) — 다음 실행이 지운다.
```

`OpenMascotAI_Server/Core/manager/download_jobs.py`의 import를 바꾼다(Edit 도구) — 최신 버전 확인 사유를 더는 문구에 끼우지 않아 `exc_text`를 쓰지 않는다.

바꾸기 전:
```python
from Core.runtime.ui_text import exc_text, ui_fields, ui_str, ui_text
```
바꾼 뒤:
```python
from Core.runtime.ui_text import ui_fields, ui_str, ui_text
```

`OpenMascotAI_Server/Core/manager/download_jobs.py`의 미업로드 문구를 바꾼다(Edit 도구) — 웹 라이브러리 탭이 쓰는 같은 원문(번역 키를 함께 쓴다).

바꾸기 전:
```python
NOT_UPLOADED_TEXT = ui_str("상태: 미업로드 (아직 다운로드할 수 없습니다)")   # 리포 ID 미채움 항목 공통 안내
```
바꾼 뒤:
```python
NOT_UPLOADED_TEXT = ui_str("상태: 준비 중 — 아직 받을 수 있는 파일이 올라오지 않았습니다")   # 리포 ID 미채움 항목 공통 안내(웹 library.js와 같은 원문)
```

`OpenMascotAI_Server/Core/manager/download_jobs.py`의 실패 문구 표와 `error_status`를 바꾼다(Edit 도구).

바꾸기 전:
```python
# 실패 코드 → 상태 줄(고정 문구). 앞 넷은 웹 library.js DOWNLOAD_ERROR_TEXT와 같은 원문이다(번역 키를 함께 쓴다).
# 알 수 없는 오류(unknown)는 여기 없고 예외 이름을 끼운 "상태: 에러 ({0})"를 쓴다(error_status).
_ERROR_STATUS = {
    "network": ui_str("상태: 연결 실패 — 인터넷 연결을 확인하고 다시 시도하세요"),
    "timeout": ui_str("상태: 시간 초과 — 잠시 뒤 다시 시도하세요"),
    "disk_full": ui_str("상태: 저장 공간 부족 — 공간을 비운 뒤 다시 시도하세요"),
    "permission": ui_str("상태: 권한 없음 — 폴더 쓰기 권한을 확인하세요"),
    "not_found": ui_str("상태: 받을 파일을 찾지 못했습니다 — 잠시 뒤 다시 시도하거나 서버를 업데이트하세요"),
    "verify_failed": ui_str("상태: 받은 파일 검증 실패 — 다시 시도하세요"),
}


def error_status(code: str, exc: BaseException) -> dict:
    """실패 → 상태 줄 dict(status_text·status_text_i18n). DownloadError가 든 상태(숫자를 넣은 공간 부족 등)가 있으면
    그것, 없으면 코드별 고정 문구, 알 수 없는 오류는 예외 이름을 끼운 "상태: 에러 ({0})"(문의할 때 단서)."""
    if isinstance(exc, DownloadError) and exc.status:
        return dict(exc.status)
    text = _ERROR_STATUS.get(code)
    if text:
        return {"status_text": text, "status_text_i18n": None}
    return ui_fields("status_text", "상태: 에러 ({0})", type(exc).__name__)
```
바꾼 뒤:
```python
# 실패 코드 → 상태 줄(고정 문구). 앞 넷은 웹 library.js DOWNLOAD_ERROR_TEXT와 같은 원문이다(번역 키를 함께 쓴다).
# 알 수 없는 오류(unknown)는 _UNKNOWN_STATUS — 예외 이름은 기본 화면 문구에 넣지 않고 run()이 tech로 싣는다(스펙 §6-2).
_ERROR_STATUS = {
    "network": ui_str("상태: 연결 실패 — 인터넷 연결을 확인하고 다시 시도하세요"),
    "timeout": ui_str("상태: 시간 초과 — 잠시 뒤 다시 시도하세요"),
    "disk_full": ui_str("상태: 저장 공간 부족 — 공간을 비운 뒤 다시 시도하세요"),
    "permission": ui_str("상태: 권한 없음 — 폴더 쓰기 권한을 확인하세요"),
    "not_found": ui_str("상태: 받을 파일을 찾지 못했습니다 — 잠시 뒤 다시 시도하거나 서버를 업데이트하세요"),
    "verify_failed": ui_str("상태: 받은 파일이 올바르지 않습니다 — 다시 시도하세요"),
}
_UNKNOWN_STATUS = ui_str("상태: 받지 못했습니다 — 잠시 뒤 다시 시도하세요")


def error_status(code: str, exc: BaseException) -> dict:
    """실패 → 상태 줄 dict(status_text·status_text_i18n). DownloadError가 든 상태(숫자를 넣은 공간 부족 등)가 있으면
    그것, 없으면 코드별 고정 문구, 알 수 없는 오류는 _UNKNOWN_STATUS — 문의할 때 단서인 사유 원문은 run()이 tech로 싣는다."""
    if isinstance(exc, DownloadError) and exc.status:
        return dict(exc.status)
    return {"status_text": _ERROR_STATUS.get(code) or _UNKNOWN_STATUS, "status_text_i18n": None}
```

`OpenMascotAI_Server/Core/manager/download_jobs.py`의 잡 초기 상태에 `tech`를 더한다(Edit 도구).

바꾸기 전:
```python
        self.last: dict = {"key": key, "running": False, "done": False, "error": None, "error_code": None,
```
바꾼 뒤:
```python
        self.last: dict = {"key": key, "running": False, "done": False, "error": None, "error_code": None, "tech": None,
```

`OpenMascotAI_Server/Core/manager/download_jobs.py`의 `run()` 설명을 바꾼다(Edit 도구).

바꾸기 전:
```python
        들어온 cancel()이 곧바로 지워져 유실된다. 실패는 사람 말 상태 줄 + error_code(웹 문구 표)로 보고하고,
        error에는 예외 이름을 남긴다(로그·문의용). 끝나면 설치 여부·용량을 다시 본다(웹 U5).
```
바꾼 뒤:
```python
        들어온 cancel()이 곧바로 지워져 유실된다. 실패는 사람 말 상태 줄 + error_code(웹 문구 표)로 보고하고,
        error에는 예외 이름, tech에는 사유 원문(_log_reason — HTTP 상태는 번호만)을 남긴다(로그·'▸ 자세히'·문의용).
        끝나면 설치 여부·용량을 다시 본다(웹 U5).
```

`OpenMascotAI_Server/Core/manager/download_jobs.py`의 `run()` 시작 보고에서 지난 `tech`를 지운다(Edit 도구).

바꾸기 전:
```python
        self.report(running=True, done=False, error=None, error_code=None, pct=0,
                    received=0, total=0, speed_bps=None, eta_s=None)
```
바꾼 뒤:
```python
        self.report(running=True, done=False, error=None, error_code=None, tech=None, pct=0,
                    received=0, total=0, speed_bps=None, eta_s=None)
```

`OpenMascotAI_Server/Core/manager/download_jobs.py`의 실패 보고에 `tech`를 싣는다(Edit 도구).

바꾸기 전:
```python
            self.report(error=type(e).__name__, error_code=code, **error_status(code, e))
```
바꾼 뒤:
```python
            self.report(error=type(e).__name__, error_code=code, tech=_log_reason(e), **error_status(code, e))
```

`OpenMascotAI_Server/Core/manager/download_jobs.py`의 취소 정리 실패 문구를 바꾼다(Edit 도구).

바꾸기 전:
```python
        except Exception as e:
            self.report(**ui_fields("status_text", "상태: 취소됨 (삭제 실패: {0})", e), pct=0, received=0,
                        speed_bps=None, eta_s=None)
```
바꾼 뒤:
```python
        except Exception as e:
            self.report(**ui_fields("status_text", "상태: 취소됨 — 받던 파일 일부를 지우지 못했습니다"),
                        tech=f"{type(e).__name__}: {e}", pct=0, received=0, speed_bps=None, eta_s=None)
```

`OpenMascotAI_Server/Core/manager/download_jobs.py`의 최신 버전 확인 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
            except Exception as e:
                logger.warning(f"[다운로드] 최신 버전 확인 실패: {type(e).__name__}: {e}")
                # RuntimeError는 우리 코드의 진단 메시지(자산 없음 등) — 그대로 노출.
                # 그 외(네트워크 계열)는 일반 안내로 뭉뚱그린다.
                reason = exc_text(e) if isinstance(e, RuntimeError) else ui_text("네트워크를 확인하세요")
                self.report(**ui_fields("status_text", "상태: 최신 버전 확인 실패 — {0}", reason))
                return
```
바꾼 뒤:
```python
            except Exception as e:
                logger.warning(f"[다운로드] 최신 버전 확인 실패: {type(e).__name__}: {e}")
                # RuntimeError는 우리 코드의 진단 메시지(릴리스에 자산 없음 등) — 아직 받을 새 버전이 없다는 뜻이다. 그 외(네트워크
                # 계열)는 연결 문제다. 사유 원문은 기본 화면 문구에 넣지 않고 tech로 싣는다(스펙 2026-10-13 control-panel-ui §6-2).
                status = (ui_fields("status_text", "상태: 지금 받을 수 있는 새 버전을 찾지 못했습니다 — 잠시 뒤 다시 시도하세요")
                          if isinstance(e, RuntimeError)
                          else ui_fields("status_text", "상태: 새 버전을 확인하지 못했습니다 — 인터넷 연결을 확인하세요"))
                self.report(tech=_log_reason(e), **status)
                return
```

`OpenMascotAI_Server/Core/manager/download_jobs.py`의 cudart 받기 문구를 바꾼다(Edit 도구).

바꾸기 전:
```python
            self.report(**ui_fields("status_text", "상태: CUDA 런타임(cudart) 다운로드 중..."),
```
바꾼 뒤:
```python
            self.report(**ui_fields("status_text", "상태: NVIDIA 전용 추가 파일 받는 중..."),
```

`OpenMascotAI_Server/Core/manager/downloads.py`의 llama.cpp(Vulkan) 설치 보류 문구를 바꾼다(Edit 도구) — "로그를 확인하세요"는 고급 화면을 가리킨다.

바꾸기 전:
```python
                    f"인식되지 않음 (기대 {build!r}, 인식 {found.build if found else None!r})")
                job.report(**ui_fields("status_text", "상태: 다운로드 완료 — 설치 보류 (로그를 확인하세요)"))
```
바꾼 뒤:
```python
                    f"인식되지 않음 (기대 {build!r}, 인식 {found.build if found else None!r})")
                job.report(**ui_fields("status_text", "상태: 받은 파일을 확인하지 못해 설치를 미뤘습니다 — 다시 받아 보세요"))
```

`OpenMascotAI_Server/Core/manager/downloads.py`의 llama.cpp(CUDA) 설치 보류 문구를 바꾼다(Edit 도구).

바꾸기 전:
```python
                    f"인식되지 않음 (기대 {resolved.get('build')!r}, 인식 {seen!r})")
                job.report(**ui_fields("status_text", "상태: 다운로드 완료 — 설치 보류 (로그를 확인하세요)"))
```
바꾼 뒤:
```python
                    f"인식되지 않음 (기대 {resolved.get('build')!r}, 인식 {seen!r})")
                job.report(**ui_fields("status_text", "상태: 받은 파일을 확인하지 못해 설치를 미뤘습니다 — 다시 받아 보세요"))
```

- [ ] **Step 4: 번역 표 채우기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`
Expected: `web: +7 −7 → …개`(새 다운로드 문구 7개를 더하고 옛 문구 7개를 지운다. 다른 진행 중 작업의 새 키가 있으면 +가 그만큼 크다)

스크래치 폴더에 `fill_3b_t1.json`을 아래 내용으로 만든다(Write 도구).

```json
{
  "상태: NVIDIA 전용 추가 파일 받는 중...": "Status: downloading the extra NVIDIA-only files...",
  "상태: 받은 파일을 확인하지 못해 설치를 미뤘습니다 — 다시 받아 보세요": "Status: couldn't verify the downloaded file, so installation was postponed - try downloading again",
  "상태: 받은 파일이 올바르지 않습니다 — 다시 시도하세요": "Status: the downloaded file is not valid - please try again",
  "상태: 받지 못했습니다 — 잠시 뒤 다시 시도하세요": "Status: couldn't download - please try again in a moment",
  "상태: 새 버전을 확인하지 못했습니다 — 인터넷 연결을 확인하세요": "Status: couldn't check for a new version - check your internet connection",
  "상태: 지금 받을 수 있는 새 버전을 찾지 못했습니다 — 잠시 뒤 다시 시도하세요": "Status: no new version is available to download right now - please try again later",
  "상태: 취소됨 — 받던 파일 일부를 지우지 못했습니다": "Status: cancelled - some partly downloaded files couldn't be deleted"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <fill_3b_t1.json 경로>`
Expected: `web: 7개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 5: 테스트·게이트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py tests/manager/test_download_jobs.py tests/manager/test_downloads.py -q -p no:cacheprovider`
Expected: PASS — `130 passed`
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/Core/manager/download_jobs.py OpenMascotAI_Server/Core/manager/downloads.py OpenMascotAI_Server/tests/manager/test_download_jobs.py OpenMascotAI_Server/tests/manager/test_downloads.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(manager): 다운로드 상태·오류를 쉬운 말로(예외 이름·CUDA·로그 안내 제거), 실패 원문은 진행 이벤트의 tech — 기본 화면 문구 게이트를 파일 단위로

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 2: 서버 업데이트 문구 + 기동 점검 로그의 옛 탭 이름

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/update/service.py`
- Modify: `OpenMascotAI_Server/Core/manager/startup_checks.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_update_service.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (번역 도구가 고친다)

화면에 보이는 업데이트 서버 문구는 진행 카드 상태 줄(잡의 `status_text`)과 [지금 업데이트] 거부 사유(409 → 사이드바 알림)다. 확인 결과 줄은 지금도 웹 `update.js`의 `ERROR_TEXT`가 `error_code`로 그리고, 예외 원문 `status.error`는 툴팁('▸ 자세히' 자리) — 그대로 둔다. 기동 점검(`startup_checks.py`)은 로그만 남기므로 스펙 §6-2의 옛 화면 이름("필수 파일 탭"·"라이브러리 탭")만 고친다.

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_update_service.py`의 확인 실패 뒤 거부 사유 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    """확인 실패 뒤 적용 거부 사유는 _set이 벗긴 평문이 아니라 템플릿을 든 UiText — 409 detail_i18n으로 번역된다."""
    from Core.runtime.ui_text import UiText, ui_msgs, ui_text, ui_value

    svc, _, _, _ = _service(tmp_path, monkeypatch)
    err = ui_text("허용되지 않는 피드 URL 스킴")
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: (_ for _ in ()).throw(RuntimeError(err)))
    ok, reason = svc.start_apply()
    expected = {"tpl": "{0}: {1}", "args": ["RuntimeError", {"tpl": "허용되지 않는 피드 URL 스킴", "args": []}]}
    assert not ok and reason == "RuntimeError: 허용되지 않는 피드 URL 스킴"
    assert isinstance(reason, UiText) and reason.i18n == expected
```
바꾼 뒤:
```python
    """확인 실패 뒤 적용 거부 사유는 예외 원문이 아니라 오류 코드의 쉬운 사유를 든 템플릿(UiText) — 409 detail_i18n으로
    번역된다. 예외 원문은 status.error(웹 툴팁·'▸ 자세히')에 그대로 남는다(스펙 2026-10-13 control-panel-ui §6-2)."""
    from Core.runtime.ui_text import UiText, ui_msgs, ui_text, ui_value

    svc, _, _, _ = _service(tmp_path, monkeypatch)
    err = ui_text("허용되지 않는 피드 URL 스킴")
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: (_ for _ in ()).throw(RuntimeError(err)))
    ok, reason = svc.start_apply()
    expected = {"tpl": "새 버전 정보를 가져오지 못했습니다 — {0}",
                "args": [{"tpl": "알 수 없는 문제로 멈췄습니다 — 기록·진단 탭의 서버 기록을 확인하세요", "args": []}]}
    assert not ok and isinstance(reason, UiText) and reason.i18n == expected
    assert svc.status["error"] == "RuntimeError: 허용되지 않는 피드 URL 스킴"
```

`OpenMascotAI_Server/tests/manager/test_update_service.py`의 스테이징 실패 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert last["status_text_i18n"] == {"tpl": "상태: 실패 — {0}", "args": [{"tpl": "sha256 불일치", "args": []}]}
```
바꾼 뒤:
```python
    assert last["status_text_i18n"] == {"tpl": "상태: 실패 — {0}",
                                        "args": [{"tpl": "받은 파일이 올바르지 않습니다 — 다시 시도하세요", "args": []}]}
    assert last["tech"] == "RuntimeError: sha256 불일치"            # 검증 사유 원문은 '▸ 자세히'로
```

`OpenMascotAI_Server/tests/manager/test_update_service.py`의 진행 중 거부 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
        assert not ok and "이미 진행 중" in reason, phase
```
바꾼 뒤:
```python
        assert not ok and "이미 업데이트를 진행하고 있습니다" in reason, phase
```

`OpenMascotAI_Server/tests/manager/test_update_service.py`의 적용기 실행 중 거부 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert not ok and "적용기" in reason
```
바꾼 뒤:
```python
    assert not ok and "아직 적용하고 있습니다" in reason
```

`OpenMascotAI_Server/tests/manager/test_update_service.py`의 복구 미완료 거부 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert not ok and "복구" in reason
```
바꾼 뒤:
```python
    assert not ok and "되돌리지 못한 파일" in reason
```

`OpenMascotAI_Server/tests/manager/test_update_service.py` 끝에 사유 표 테스트를 덧붙인다(Edit 도구).

바꾸기 전:
```python
    st = svc.snapshot()
    assert st["stage"] == "failed" and st["error_code"] == "unknown"
    svc.mark_failed("이벤트 루프 없음")
    assert svc.snapshot()["error_code"] == "unknown"
```
바꾼 뒤:
```python
    st = svc.snapshot()
    assert st["stage"] == "failed" and st["error_code"] == "unknown"
    svc.mark_failed("이벤트 루프 없음")
    assert svc.snapshot()["error_code"] == "unknown"


def test_failure_text_covers_every_error_code():
    """실패 코드마다 기본 화면용 쉬운 사유가 있다(스펙 2026-10-13 control-panel-ui §6-2) — 표에 없는 코드는 unknown."""
    for code in service_mod.ERROR_CODES:
        assert service_mod.failure_text(code) is service_mod._FAILURE_TEXT[code]
    assert service_mod.failure_text("zzz") is service_mod._FAILURE_TEXT["unknown"]
    assert service_mod.failure_text(None) is service_mod._FAILURE_TEXT["unknown"]
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`에 업데이트 파일을 더한다(Edit 도구) — 검증 단계 사유와 예외 형식은 `status.error`·`tech`(원문)로만 가므로 뺀다.

바꾸기 전:
```python
    "Core/manager/downloads.py": set(),
}
```
바꾼 뒤:
```python
    "Core/manager/downloads.py": set(),
    # 업데이트 검증 단계 사유 — RuntimeError로 status.error(웹 툴팁)와 잡의 tech에만 실린다
    "Core/manager/update/service.py": {
        "sha256 불일치", "sha256 사이드카 형식 오류", "zip 경로 탈출: {0}", "zip 루트에 openmascotai.py 없음",
        "매니페스트 검증 실패: {0}", "매니페스트 버전({0})이 릴리스 태그({1})와 다릅니다", "release-manifest.json 없음",
        "안전하지 않은 zip 경로: {0}", "허용되지 않는 피드 URL 스킴", "적용할 업데이트 정보가 없습니다", "적용기 기동 실패: {0}",
    },
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_update_service.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: FAIL — `5 failed, 44 passed` — `AttributeError: module 'Core.manager.update.service' has no attribute 'failure_text'`, 나머지 넷은 옛 문구(`이미 진행 중`·`적용기가 아직 실행 중입니다`·`{0}: {1}` 원문 사유·`상태: 실패 — …` 원문) 단언으로 실패. 게이트는 옛 업데이트 문구에도 금지어가 없어 이 단계에서 통과한다

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/manager/update/service.py`의 import를 바꾼다(Edit 도구) — 거부 사유를 더는 `status.error`에서 되살리지 않아 `ui_of`를 쓰지 않는다.

바꾸기 전:
```python
from Core.runtime.ui_text import UiText, exc_text, ui_fields, ui_of, ui_text
```
바꾼 뒤:
```python
from Core.runtime.ui_text import UiText, exc_text, ui_fields, ui_text
```

`OpenMascotAI_Server/Core/manager/update/service.py`에 실패 코드별 쉬운 사유 표를 더한다(Edit 도구).

바꾸기 전:
```python
    "network": "GitHub에 연결하지 못했습니다 — 인터넷 연결을 확인하세요(오프라인으로 쓰는 중이면 무시해도 됩니다)",   # loc-ignore — 로그
}
```
바꾼 뒤:
```python
    "network": "GitHub에 연결하지 못했습니다 — 인터넷 연결을 확인하세요(오프라인으로 쓰는 중이면 무시해도 됩니다)",   # loc-ignore — 로그
}
# 실패 코드 → 기본 화면에 보일 쉬운 사유(진행 카드 상태 줄·[지금 업데이트] 거부 알림 — 스펙 2026-10-13 control-panel-ui
# §4-8·§6-2). disk_full·permission은 웹 update.js ERROR_TEXT와 같은 원문(번역 키를 함께 쓴다). 예외 원문은 status.error와
# 잡의 tech에만 남는다.
_FAILURE_TEXT = {
    "no_release": ui_text("아직 올라온 새 버전이 없습니다"),
    "rate_limited": ui_text("새 버전 확인 요청이 너무 많았습니다 — 잠시 뒤(길어도 1시간) 다시 시도하세요"),
    "network": ui_text("인터넷에 연결하지 못했습니다 — 연결을 확인하세요"),
    "disk_full": ui_text("저장 공간이 부족합니다 — 서버 폴더가 있는 드라이브의 공간을 비운 뒤 다시 시도하세요"),
    "permission": ui_text("서버 폴더에 쓸 권한이 없습니다 — 폴더 권한을 확인하거나 다른 위치에 설치하세요"),
    "verify_failed": ui_text("받은 파일이 올바르지 않습니다 — 다시 시도하세요"),
    "unknown": ui_text("알 수 없는 문제로 멈췄습니다 — 기록·진단 탭의 서버 기록을 확인하세요"),
}


def failure_text(code) -> UiText:
    """실패 코드 → 쉬운 사유(_FAILURE_TEXT) — 표에 없는 코드는 unknown."""
    return _FAILURE_TEXT.get(code) or _FAILURE_TEXT["unknown"]
```

`OpenMascotAI_Server/Core/manager/update/service.py`의 진행 중·적용기 실행 중 거부를 바꾼다(Edit 도구).

바꾸기 전:
```python
            if self.status["phase"] in BUSY_PHASES or self.job.running:
                return False, ui_text("이미 진행 중")
            if self.applier_running():
                return False, ui_text("적용기가 아직 실행 중입니다")
```
바꾼 뒤:
```python
            if self.status["phase"] in BUSY_PHASES or self.job.running:
                return False, ui_text("이미 업데이트를 진행하고 있습니다")
            if self.applier_running():
                return False, ui_text("지난 업데이트를 아직 적용하고 있습니다 — 잠시 뒤 다시 시도하세요")
```

`OpenMascotAI_Server/Core/manager/update/service.py`의 복구 미완료 거부를 바꾼다(Edit 도구) — "System 로그"는 고급 화면의 '서버 기록'이다.

바꾸기 전:
```python
                        return False, ui_text("지난 업데이트의 복구가 끝나지 않았습니다 — 되돌리지 못한 파일이 있습니다"
                                              "(System 로그 참고). 관리 패널을 다시 시작하면 다시 시도합니다")
```
바꾼 뒤:
```python
                        return False, ui_text("지난 업데이트를 되돌리지 못한 파일이 있습니다 — 관리 패널을 다시 시작하면 "
                                              "다시 시도합니다(자세한 내용은 기록·진단 탭의 서버 기록)")
```

`OpenMascotAI_Server/Core/manager/update/service.py`의 업데이트 없음·확인 실패 거부를 바꾼다(Edit 도구).

바꾸기 전:
```python
            if self._info is None:
                # _set이 error를 평문+error_i18n으로 나눠 두므로 ui_of로 템플릿을 되살린다(409 detail_i18n)
                return False, ui_of(self.status, "error") or ui_text("최신 버전입니다 — 적용할 업데이트가 없습니다")
```
바꾼 뒤:
```python
            if self._info is None:
                # 확인이 실패했으면 그 오류 코드의 쉬운 사유(예외 원문은 status.error — 웹 툴팁), 아니면 최신 버전이다(409 detail_i18n)
                if self.status.get("error"):
                    return False, ui_text("새 버전 정보를 가져오지 못했습니다 — {0}",
                                          failure_text(self.status.get("error_code")))
                return False, ui_text("최신 버전입니다 — 적용할 업데이트가 없습니다")
```

`OpenMascotAI_Server/Core/manager/update/service.py`의 자산 주소 거부를 바꾼다(Edit 도구).

바꾸기 전:
```python
                if u and not feed.url_allowed(u, override):
                    return False, ui_text("허용되지 않는 자산 URL 스킴: {0}", u)
```
바꾼 뒤:
```python
                if u and not feed.url_allowed(u, override):
                    logger.warning(f"[업데이트] 허용되지 않는 자산 주소라 받지 않습니다: {u}")
                    return False, ui_text("업데이트 파일 주소가 안전하지 않아 받지 않았습니다")
```

`OpenMascotAI_Server/Core/manager/update/service.py`의 검증 단계 상태 줄을 바꾼다(Edit 도구) — 다운로드 잡과 같은 원문.

바꾸기 전:
```python
                job.report(**ui_fields("status_text", "상태: 검증 중(sha256)..."))
```
바꾼 뒤:
```python
                job.report(**ui_fields("status_text", "상태: 받은 파일 확인 중..."))
```

`OpenMascotAI_Server/Core/manager/update/service.py`의 스테이징 실패 보고를 바꾼다(Edit 도구).

바꾸기 전:
```python
            job.report(done=False, error=type(e).__name__, error_code=code,
                       **ui_fields("status_text", "상태: 실패 — {0}", exc_text(e)))
```
바꾼 뒤:
```python
            job.report(done=False, error=type(e).__name__, error_code=code, tech=f"{type(e).__name__}: {exc_text(e)}",
                       **ui_fields("status_text", "상태: 실패 — {0}", failure_text(code)))
```

`OpenMascotAI_Server/Core/manager/startup_checks.py`의 필수 파일 누락·손상 안내를 바꾼다(Edit 도구) — 스펙 §6-2 "필수 파일 탭".

바꾸기 전:
```python
                    logger.warning(
                        f"[필수 파일] {r.label}: 누락{extra} — "
                        f"라이브러리 탭 → 필수 파일에서 다운로드하세요.")
                else:
                    logger.error(
                        f"[필수 파일] {r.label}: 손상 의심 ({r.detail}) — "
                        f"필수 파일 탭에서 다시 다운로드하면 복구됩니다.")
```
바꾼 뒤:
```python
                    logger.warning(
                        f"[필수 파일] {r.label}: 누락{extra} — "
                        f"다운로드 탭 → 필수 파일에서 받으세요.")
                else:
                    logger.error(
                        f"[필수 파일] {r.label}: 손상 의심 ({r.detail}) — "
                        f"다운로드 탭 → 필수 파일에서 다시 받으면 복구됩니다.")
```

`OpenMascotAI_Server/Core/manager/startup_checks.py`의 API 모드 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
                            f"(그 기능을 켤 때 라이브러리 탭 → 필수 파일에서 받으세요)")
```
바꾼 뒤:
```python
                            f"(그 기능을 켤 때 다운로드 탭 → 필수 파일에서 받으세요)")
```

`OpenMascotAI_Server/Core/manager/startup_checks.py`의 llama.cpp 새 버전 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
                               f"(현재 {installed.build}) — 라이브러리 탭 → 필수 파일에서 "
                               f"다운로드하세요{note}")
```
바꾼 뒤:
```python
                               f"(현재 {installed.build}) — 다운로드 탭 → 필수 파일에서 "
                               f"받으세요{note}")
```

- [ ] **Step 4: 번역 표 채우기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`
Expected: `web: +10 −5 → …개`(옛 문구 5개 — `상태: 검증 중(sha256)...`·`이미 진행 중`·`적용기가 아직 실행 중입니다`·옛 복구 미완료 문구·`허용되지 않는 자산 URL 스킴: {0}`)

스크래치 폴더에 `fill_3b_t2.json`을 아래 내용으로 만든다(Write 도구).

```json
{
  "받은 파일이 올바르지 않습니다 — 다시 시도하세요": "The downloaded file is not valid - please try again",
  "새 버전 정보를 가져오지 못했습니다 — {0}": "Couldn't get the new version information - {0}",
  "새 버전 확인 요청이 너무 많았습니다 — 잠시 뒤(길어도 1시간) 다시 시도하세요": "Too many update checks - try again a little later (within an hour at most)",
  "아직 올라온 새 버전이 없습니다": "No new version has been released yet",
  "알 수 없는 문제로 멈췄습니다 — 기록·진단 탭의 서버 기록을 확인하세요": "Stopped because of an unknown problem - check the server log on the Logs & diagnostics tab",
  "업데이트 파일 주소가 안전하지 않아 받지 않았습니다": "The update file address is not safe, so it was not downloaded",
  "이미 업데이트를 진행하고 있습니다": "An update is already in progress",
  "인터넷에 연결하지 못했습니다 — 연결을 확인하세요": "Couldn't connect to the internet - check your connection",
  "지난 업데이트를 되돌리지 못한 파일이 있습니다 — 관리 패널을 다시 시작하면 다시 시도합니다(자세한 내용은 기록·진단 탭의 서버 기록)": "Some files from the last update could not be rolled back - restarting the control panel tries again (details in the server log on the Logs & diagnostics tab)",
  "지난 업데이트를 아직 적용하고 있습니다 — 잠시 뒤 다시 시도하세요": "The last update is still being applied - try again in a moment"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <fill_3b_t2.json 경로>`
Expected: `web: 10개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 5: 테스트·게이트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_update_service.py tests/manager/test_basic_view_copy.py tests/manager/test_readiness.py -q -p no:cacheprovider`
Expected: PASS — `60 passed`
Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_manager_app.py -q -p no:cacheprovider -k "startup or update"`
Expected: PASS — 실패 0
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/update/service.py OpenMascotAI_Server/Core/manager/startup_checks.py OpenMascotAI_Server/tests/manager/test_update_service.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(manager): 서버 업데이트 진행·거부 문구를 오류 코드별 쉬운 사유로(원문은 status.error·tech), 기동 점검 로그의 옛 탭 이름 정리

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 3: 컨셉 만들기 오류·진행

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/concept_gen.py`
- Modify: `OpenMascotAI_Server/Core/manager/routes/character.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_concept_gen.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (번역 도구가 고친다)

웹 `character.js`는 실패 응답의 `detail`(tErr)과 `concept_gen` 이벤트의 `detail`(tMsg)을 그린다 — 두 곳 모두 쉬운 말이 되고, 원문은 응답·이벤트의 `tech`로 간다. 서버가 켜져 있어 못 만들 때 409 응답에 `code: "server_running"`을 싣는다(스펙 §4-5 [서버 잠시 멈추기] 바로 가기의 열쇠 — 웹 `api.js`가 이미 `err.code`로 받는다).

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_concept_gen.py`의 서버 실행 중 거부 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
def test_generate_rejects_while_server_running():
    with pytest.raises(concept_gen.ConceptGenBusy):
        asyncio.run(concept_gen.generate({}, _Sup(alive=True), bus=None))
```
바꾼 뒤:
```python
def test_generate_rejects_while_server_running():
    with pytest.raises(concept_gen.ConceptGenBusy) as e:
        asyncio.run(concept_gen.generate({}, _Sup(alive=True), bus=None))
    assert e.value.code == "server_running" and "서버가 켜져 있으면" in str(e.value)
```

`OpenMascotAI_Server/tests/manager/test_concept_gen.py`의 기동 실패 이벤트 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    first = [p for t, p in bus.events if t == "concept_gen"][0]
    assert first["detail_i18n"] == {"tpl": "모델 로드 중", "args": []}
    assert [p for t, p in bus.events if t == "concept_gen"][-1]["detail_i18n"] is None
```
바꾼 뒤:
```python
    first = [p for t, p in bus.events if t == "concept_gen"][0]
    assert first["detail_i18n"] == {"tpl": "대화 모델을 불러오는 중", "args": []} and first["tech"] == ""
    assert [p for t, p in bus.events if t == "concept_gen"][-1]["detail_i18n"] is None
```

`OpenMascotAI_Server/tests/manager/test_concept_gen.py`의 자동 모드 로드 실패 문구 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
def test_wait_ready_exit_message_carries_template(monkeypatch):
    """자동 모드 CUDA 로드 실패 문구는 백엔드 라벨을 인자로 한 템플릿(웹 tErr·tMsg가 번역)."""
    from Core.runtime.ui_text import UiText, exc_text

    class _Dead:
        returncode = 1
    with pytest.raises(concept_gen.ConceptGenError) as ei:
        asyncio.run(concept_gen._wait_ready(_Dead(), "CUDA 13.3", auto=True))
    msg = exc_text(ei.value)
    assert isinstance(msg, UiText) and "CUDA 13.3" in msg and "자동 모드" in msg
    assert msg.i18n["args"] == ["CUDA 13.3"]
```
바꾼 뒤:
```python
def test_wait_ready_exit_message_is_plain_and_keeps_the_backend_in_tech(monkeypatch):
    """자동 모드 로드 실패 — 쉬운 문구(실행 백엔드를 바꿔 보라는 할 일)는 템플릿(웹 tErr·tMsg가 번역), 백엔드 라벨·종료 코드는
    tech('▸ 자세히')에만(스펙 2026-10-13 control-panel-ui §6-2)."""
    from Core.runtime.ui_text import UiText, exc_text

    class _Dead:
        returncode = 1
    with pytest.raises(concept_gen.ConceptGenError) as ei:
        asyncio.run(concept_gen._wait_ready(_Dead(), "CUDA 13.3", auto=True))
    msg = exc_text(ei.value)
    assert isinstance(msg, UiText) and "실행 백엔드" in msg and "CUDA" not in msg
    assert ei.value.tech == "llama-server(CUDA 13.3) exit 1 (auto backend)"
```

`OpenMascotAI_Server/tests/manager/test_concept_gen.py`의 포트를 쥔 프로그램 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    msg = str(e.value)
    assert "other.exe(PID 4321)" in msg and "3982" in msg
    assert e.value.args[0].i18n["tpl"] == "LLM 포트 {0}를 다른 프로그램이 쓰고 있습니다 — {1}을(를) 닫은 뒤 다시 시도하세요"
```
바꾼 뒤:
```python
    msg = str(e.value)
    assert "other.exe" in msg and "PID" not in msg and "3982" not in msg      # 이름만 쉬운 문구에
    assert e.value.tech == "port 3982: other.exe(PID 4321)"                  # PID·포트는 '▸ 자세히'로
    assert e.value.args[0].i18n["tpl"] == ("다른 프로그램({0})이 대화 엔진이 쓰는 통로(포트)를 쓰고 있습니다 — 그 프로그램을 "
                                           "닫은 뒤 다시 시도하세요")
```

`OpenMascotAI_Server/tests/manager/test_concept_gen.py`의 포트 확보 실패 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    with pytest.raises(concept_gen.ConceptGenError, match="확보할 수 없습니다"):
        asyncio.run(concept_gen._spawn_llama("k"))
```
바꾼 뒤:
```python
    with pytest.raises(concept_gen.ConceptGenError, match="비우지 못했습니다") as e:
        asyncio.run(concept_gen._spawn_llama("k"))
    assert e.value.tech == "port 3982"
```

`OpenMascotAI_Server/tests/manager/test_concept_gen.py`의 라우트 오류 매핑 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    res = client.post("/api/character/generate", json={"profile": {}})
    assert res.status_code == 409

    async def fail(fields, supervisor, bus):
        raise concept_gen.ConceptGenError("모델 미설정")
    monkeypatch.setattr(character_routes.concept_gen, "generate", fail)
    res = client.post("/api/character/generate", json={"profile": {}})
    assert res.status_code == 400
```
바꾼 뒤:
```python
    res = client.post("/api/character/generate", json={"profile": {}})
    assert res.status_code == 409 and res.json()["code"] == "busy" and res.json()["tech"] == ""

    async def server_on(fields, supervisor, bus):
        raise concept_gen.ConceptGenBusy("서버가 켜져 있습니다", code="server_running")
    monkeypatch.setattr(character_routes.concept_gen, "generate", server_on)
    res = client.post("/api/character/generate", json={"profile": {}})
    assert res.status_code == 409 and res.json()["code"] == "server_running"     # 웹이 [서버 잠시 멈추기]를 붙일 열쇠

    async def fail(fields, supervisor, bus):
        raise concept_gen.ConceptGenError("모델 미설정", tech="ValueError: x")
    monkeypatch.setattr(character_routes.concept_gen, "generate", fail)
    res = client.post("/api/character/generate", json={"profile": {}})
    assert res.status_code == 400 and res.json()["detail"] == "모델 미설정" and res.json()["tech"] == "ValueError: x"
```

`OpenMascotAI_Server/tests/manager/test_concept_gen.py`의 API 모드 오류 매핑 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
        last = [p for t, p in bus.events if t == "concept_gen"][-1]
        assert last["stage"] == "error" and last["detail"] == str(ei.value)   # detail = 사용자 문구 전체(로컬과 동일)
        return str(ei.value)

    # 키 없음/거부 — 원인이 덧붙는다(401·403 구분 가능)
    msg = run(base.LLMUnauthorized("API 키가 거부되었습니다(HTTP 403)"), "API 키를 먼저 저장하세요")
    assert msg.endswith("— API 키가 거부되었습니다(HTTP 403)")
    run("", "비었")
    run(RuntimeError("HTTP 500 — boom"), "API 호출 실패 — HTTP 500 — boom")
    # HTTP 경로 requests.Timeout(180s)은 시간 초과 문구로
    run(requests.Timeout("read timed out"), f"{concept_gen.COMPLETE_TIMEOUT_S}초 안에 끝나지 않았습니다")
    # own_transport(Anthropic) 어댑터의 시간 초과는 builtin TimeoutError — HTTP 경로와 같은 문구(API 호출 실패 아님)
    msg = run(TimeoutError("Anthropic 요청 시간 초과"), f"{concept_gen.COMPLETE_TIMEOUT_S}초 안에 끝나지 않았습니다")
    assert "API 호출 실패" not in msg
```
바꾼 뒤:
```python
        last = [p for t, p in bus.events if t == "concept_gen"][-1]
        assert last["stage"] == "error" and last["detail"] == str(ei.value)   # detail = 사용자 문구 전체(로컬과 동일)
        assert last["tech"] == ei.value.tech                                   # 원문은 이벤트에도 같이
        return ei.value

    # 키 없음/거부 — 쉬운 문구, 원인(401·403 구분)은 tech
    err = run(base.LLMUnauthorized("API 키가 거부되었습니다(HTTP 403)"), "API 키가 없거나 맞지 않습니다")
    assert err.tech == "API 키가 거부되었습니다(HTTP 403)" and "HTTP" not in str(err)
    run("", "비었")
    err = run(RuntimeError("HTTP 500 — boom"), "외부 서비스에 요청하지 못했습니다")
    assert err.tech == "RuntimeError: HTTP 500 — boom"
    # HTTP 경로 requests.Timeout(180s)은 시간 초과 문구로
    run(requests.Timeout("read timed out"), f"{concept_gen.COMPLETE_TIMEOUT_S}초 안에 만들지 못했습니다")
    # own_transport(Anthropic) 어댑터의 시간 초과는 builtin TimeoutError — HTTP 경로와 같은 문구(요청 실패 아님)
    err = run(TimeoutError("Anthropic 요청 시간 초과"), f"{concept_gen.COMPLETE_TIMEOUT_S}초 안에 만들지 못했습니다")
    assert "요청하지 못했습니다" not in str(err)
```

`OpenMascotAI_Server/tests/manager/test_concept_gen.py`의 API 모드 모델 없음 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    with pytest.raises(concept_gen.ConceptGenError, match="모델 ID"):
```
바꾼 뒤:
```python
    with pytest.raises(concept_gen.ConceptGenError, match="모델을 고르지 않았습니다"):
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`에 컨셉 만들기 파일을 더한다(Edit 도구).

바꾸기 전:
```python
        "안전하지 않은 zip 경로: {0}", "허용되지 않는 피드 URL 스킴", "적용할 업데이트 정보가 없습니다", "적용기 기동 실패: {0}",
    },
}
```
바꾼 뒤:
```python
        "안전하지 않은 zip 경로: {0}", "허용되지 않는 피드 URL 스킴", "적용할 업데이트 정보가 없습니다", "적용기 기동 실패: {0}",
    },
    "Core/manager/concept_gen.py": set(),
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_concept_gen.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: FAIL — `9 failed, 12 passed` — `AttributeError: 'ConceptGenBusy' object has no attribute 'code'`·`KeyError: 'code'`·옛 문구 단언(`Regex pattern did not match` 등), 게이트는 `Core/manager/concept_gen.py [ko] acronym: 'LLM'` 등으로 실패

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/manager/concept_gen.py` 머리 주석의 진행 상태 줄을 바꾼다(Edit 도구).

바꾸기 전:
```python
# 진행 상태는 이벤트 버스 type="concept_gen" {stage}로 흐른다. (스펙 §3.4, 2026-08-27)
#   로컬: loading → generating → done/error, API: api → done/error
```
바꾼 뒤:
```python
# 진행 상태는 이벤트 버스 type="concept_gen" {stage, detail, tech}로 흐른다. (스펙 §3.4, 2026-08-27)
#   로컬: loading → generating → done/error, API: api → done/error
# 실패 문구는 쉬운 말(무슨 일 + 할 일)이고 예외·포트·백엔드 이름 같은 원문은 tech(웹 '▸ 자세히')로 싣는다 — 라우트 응답도 같다.
# 서버가 켜져 있어 못 만들 때는 ConceptGenBusy.code "server_running"(웹이 [서버 잠시 멈추기]를 붙인다, 스펙 2026-10-13
# control-panel-ui §4-5·§6-2).
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 import를 바꾼다(Edit 도구).

바꾸기 전:
```python
from Core.runtime.ui_text import exc_text, ui_text, ui_value
```
바꾼 뒤:
```python
from Core.runtime.ui_text import UiText, exc_text, ui_join, ui_text, ui_value
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 예외 두 개에 원문·코드 칸을 더한다(Edit 도구).

바꾸기 전:
```python
class ConceptGenError(Exception):
    """생성 불가(모델 미설정·기동 실패·타임아웃) — 사용자에게 그대로 보여줄 메시지(ui_text — 웹이 번역)."""


class ConceptGenBusy(ConceptGenError):
    """지금은 생성할 수 없음(서버 구동 중 / 이미 생성 중)."""
```
바꾼 뒤:
```python
class ConceptGenError(Exception):
    """생성 불가(모델 미설정·기동 실패·타임아웃) — args[0]은 사용자에게 보여 줄 쉬운 문구(ui_text — 웹이 번역),
    tech는 '▸ 자세히'에 둘 원문(예외·포트·백엔드 이름 — 없으면 "")."""

    def __init__(self, message, tech: str = ""):
        super().__init__(message)
        self.tech = str(tech or "")


class ConceptGenBusy(ConceptGenError):
    """지금은 생성할 수 없음 — code는 웹이 고를 바로 가기("server_running": 서버가 켜져 있다, "busy": 이미 만드는 중)."""

    def __init__(self, message, code: str = "busy"):
        super().__init__(message)
        self.code = code
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 대화 엔진 준비 실패 문구를 상수로 둔다(Edit 도구).

바꾸기 전:
```python
LOAD_TIMEOUT_S = 300      # 모델 로드 대기 상한 (대형 모델 + 첫 압축 해제 여유)
```
바꾼 뒤:
```python
LOAD_TIMEOUT_S = 300      # 모델 로드 대기 상한 (대형 모델 + 첫 압축 해제 여유)
_ENGINE_UNAVAILABLE = ui_text("대화 엔진을 준비하지 못했습니다 — 다운로드 탭에서 대화 엔진을 받으세요")
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 `_publish`에 원문 칸을 더한다(Edit 도구).

바꾸기 전:
```python
def _publish(bus, stage: str, detail: str = ""):
    """진행 스테이지를 concept_gen 이벤트로 발행한다. bus가 None(테스트·직접 호출)이면 아무것도 안 한다."""
    if bus is not None:
        bus.publish("concept_gen", {"stage": stage, **ui_value("detail", detail)})   # detail_i18n — character.js tMsg
```
바꾼 뒤:
```python
def _publish(bus, stage: str, detail: str = "", tech: str = ""):
    """진행 스테이지를 concept_gen 이벤트로 발행한다 — detail은 화면 문구, tech는 실패 원문(웹 '▸ 자세히'). bus가 None(테스트·
    직접 호출)이면 아무것도 안 한다."""
    if bus is not None:
        bus.publish("concept_gen", {"stage": stage, **ui_value("detail", detail), "tech": tech})   # detail_i18n — character.js tMsg
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 `generate()` 거부 문구를 바꾼다(Edit 도구).

바꾸기 전:
```python
    if _lock.locked():
        raise ConceptGenBusy(ui_text("이미 컨셉 생성이 진행 중입니다"))
    api_mode = server_config.is_api_mode()
    if not api_mode and any(mp.alive for mp in supervisor.procs.values()):
        raise ConceptGenBusy(ui_text("서버 구동 중에는 생성할 수 없습니다 — 서버를 정지한 뒤 시도하세요"))
    async with _lock:
        if api_mode:
            if not str(server_config.API.MODEL or "").strip():
                raise ConceptGenError(ui_text("LLM 탭에서 모델 ID를 고르세요"))
        else:
            model_dir = str(server_config.LLM.LOCATION or "").strip()
            model_file = str(server_config.LLM.LOCATION_MODEL or "").strip()
            if not model_dir or not model_file:
                raise ConceptGenError(ui_text("LLM 모델이 설정되지 않았습니다 — LLM 탭에서 모델을 지정하세요"))
```
바꾼 뒤:
```python
    if _lock.locked():
        raise ConceptGenBusy(ui_text("이미 컨셉을 만들고 있습니다 — 끝날 때까지 기다려 주세요"), code="busy")
    api_mode = server_config.is_api_mode()
    if not api_mode and any(mp.alive for mp in supervisor.procs.values()):
        raise ConceptGenBusy(ui_text("서버가 켜져 있으면 컨셉을 만들 수 없습니다 — 서버를 잠시 멈춘 뒤 다시 누르세요"),
                             code="server_running")
    async with _lock:
        if api_mode:
            if not str(server_config.API.MODEL or "").strip():
                raise ConceptGenError(ui_text("외부 서비스의 모델을 고르지 않았습니다 — 대화 모델 탭에서 고른 뒤 "
                                              "[설정 적용]을 누르세요"))
        else:
            model_dir = str(server_config.LLM.LOCATION or "").strip()
            model_file = str(server_config.LLM.LOCATION_MODEL or "").strip()
            if not model_dir or not model_file:
                raise ConceptGenError(ui_text("대화 모델을 고르지 않았습니다 — 대화 모델 탭에서 고른 뒤 [설정 적용]을 "
                                              "누르세요"))
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 API 모드 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
    except (TimeoutError, requests.Timeout):
        # TimeoutError 하나로 wait_for(asyncio.TimeoutError — 3.11+에선 builtin과 같은 클래스)와 own_transport 어댑터의
        # 시간 초과(Anthropic APITimeoutError → TimeoutError)를 모두 받는다. HTTP 경로는 requests.Timeout.
        err = ConceptGenError(ui_text("컨셉 생성이 {0}초 안에 끝나지 않았습니다", COMPLETE_TIMEOUT_S))
    except LLMUnauthorized as e:
        err = ConceptGenError(ui_text("API 키를 먼저 저장하세요 (LLM 탭) — {0}", exc_text(e)))
    except Exception as e:      # noqa: BLE001 — HTTP·연결 오류 등은 메시지째로 사용자에게
        err = ConceptGenError(ui_text("API 호출 실패 — {0}", exc_text(e)))
    except BaseException:
        # 취소(CancelledError) 등 — 로컬 경로와 같이 스트림만 터미널로 닫고 그대로 올린다
        _publish(bus, "error", ui_text("생성이 중단됐습니다"))
        raise
    else:
        err = None if text.strip() else ConceptGenError(ui_text("모델 응답이 비었습니다 — 다시 시도해 보세요"))
    if err is not None:
        _publish(bus, "error", exc_text(err))
        raise err
```
바꾼 뒤:
```python
    except (TimeoutError, requests.Timeout) as e:
        # TimeoutError 하나로 wait_for(asyncio.TimeoutError — 3.11+에선 builtin과 같은 클래스)와 own_transport 어댑터의
        # 시간 초과(Anthropic APITimeoutError → TimeoutError)를 모두 받는다. HTTP 경로는 requests.Timeout.
        err = ConceptGenError(ui_text("컨셉을 {0}초 안에 만들지 못했습니다 — 다시 시도해 보세요", COMPLETE_TIMEOUT_S),
                              tech=f"{type(e).__name__}: {e}")
    except LLMUnauthorized as e:
        err = ConceptGenError(ui_text("외부 서비스의 API 키가 없거나 맞지 않습니다 — 대화 모델 탭에서 키를 확인하세요"),
                              tech=exc_text(e))
    except Exception as e:      # noqa: BLE001 — HTTP·연결 오류 등 — 쉬운 문구, 원문은 tech로
        err = ConceptGenError(ui_text("외부 서비스에 요청하지 못했습니다 — 잠시 뒤 다시 시도해 보세요"),
                              tech=f"{type(e).__name__}: {exc_text(e)}")
    except BaseException:
        # 취소(CancelledError) 등 — 로컬 경로와 같이 스트림만 터미널로 닫고 그대로 올린다
        _publish(bus, "error", ui_text("컨셉 만들기를 멈췄습니다"))
        raise
    else:
        err = None if text.strip() else ConceptGenError(ui_text("모델 응답이 비었습니다 — 다시 시도해 보세요"))
    if err is not None:
        _publish(bus, "error", exc_text(err), err.tech)
        raise err
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 로컬 생성 진행·실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
    _publish(bus, "loading", ui_text("모델 로드 중"))
    try:
        proc, decision = await _spawn_llama(api_key)
        await _wait_ready(proc, decision.backend.label, decision.fallback_allowed)
        _publish(bus, "generating", ui_text("컨셉 생성 중"))
        text = await asyncio.wait_for(
            asyncio.to_thread(_request_completion, messages, api_key), COMPLETE_TIMEOUT_S)
        _publish(bus, "done", "")
        return {"concept": text}
    except asyncio.TimeoutError:
        _publish(bus, "error", ui_text("컨셉 생성 시간 초과"))
        raise ConceptGenError(ui_text("컨셉 생성이 {0}초 안에 끝나지 않았습니다", COMPLETE_TIMEOUT_S))
    except ConceptGenError as e:
        _publish(bus, "error", exc_text(e))
        raise
    except BaseException:
        # 취소(CancelledError) 등 — 정리는 finally가 하고, 스트림만 터미널로 닫는다.
        _publish(bus, "error", ui_text("생성이 중단됐습니다"))
        raise
```
바꾼 뒤:
```python
    _publish(bus, "loading", ui_text("대화 모델을 불러오는 중"))
    try:
        proc, decision = await _spawn_llama(api_key)
        await _wait_ready(proc, decision.backend.label, decision.fallback_allowed)
        _publish(bus, "generating", ui_text("컨셉을 만드는 중"))
        text = await asyncio.wait_for(
            asyncio.to_thread(_request_completion, messages, api_key), COMPLETE_TIMEOUT_S)
        _publish(bus, "done", "")
        return {"concept": text}
    except asyncio.TimeoutError:
        err = ConceptGenError(ui_text("컨셉을 {0}초 안에 만들지 못했습니다 — 다시 시도해 보세요", COMPLETE_TIMEOUT_S))
        _publish(bus, "error", exc_text(err))
        raise err
    except ConceptGenError as e:
        _publish(bus, "error", exc_text(e), e.tech)
        raise
    except BaseException:
        # 취소(CancelledError) 등 — 정리는 finally가 하고, 스트림만 터미널로 닫는다.
        _publish(bus, "error", ui_text("컨셉 만들기를 멈췄습니다"))
        raise
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 대화 엔진 바이너리 준비 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
    except Exception as e:
        raise ConceptGenError(ui_text("llama-server 바이너리 준비 실패 — {0}", exc_text(e)))
    if decision.error:
        raise ConceptGenError(ui_text("llama-server 바이너리 준비 실패 — {0}", decision.error))
```
바꾼 뒤:
```python
    except Exception as e:
        raise ConceptGenError(_ENGINE_UNAVAILABLE, tech=f"{type(e).__name__}: {exc_text(e)}")
    if decision.error:
        raise ConceptGenError(_ENGINE_UNAVAILABLE, tech=decision.error)
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 모델 파일 검증 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
    except ValueError as e:
        raise ConceptGenError(ui_text("모델 파일 검증 실패 — {0}", exc_text(e)))
```
바꾼 뒤:
```python
    except ValueError as e:
        raise ConceptGenError(ui_text("고른 대화 모델에 필요한 파일이 없습니다 — 대화 모델 탭에서 다시 고르세요"),
                              tech=exc_text(e))
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 포트 확보 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
        holders = process_utils.port_conflict(port)
        if holders:
            raise ConceptGenError(ui_text("LLM 포트 {0}를 다른 프로그램이 쓰고 있습니다 — {1}을(를) 닫은 뒤 다시 시도하세요",
                                          port, process_utils.describe_holders(holders)))
        raise ConceptGenError(ui_text("LLM 포트 {0}를 확보할 수 없습니다", port))
```
바꾼 뒤:
```python
        holders = process_utils.port_conflict(port)
        if holders:
            raise ConceptGenError(
                ui_text("다른 프로그램({0})이 대화 엔진이 쓰는 통로(포트)를 쓰고 있습니다 — 그 프로그램을 닫은 뒤 다시 "
                        "시도하세요", ui_join(", ", [UiText(h.name) for h in holders])),
                tech=f"port {port}: {process_utils.describe_holders(holders)}")
        raise ConceptGenError(ui_text("대화 엔진이 쓰는 통로(포트)를 비우지 못했습니다 — PC를 다시 시작한 뒤 다시 "
                                      "시도하세요"), tech=f"port {port}")
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 그래픽카드 지정 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
    except ValueError as e:
        raise ConceptGenError(ui_text("GPU 지정 실패 — {0}", exc_text(e)))
```
바꾼 뒤:
```python
    except ValueError as e:
        raise ConceptGenError(ui_text("그래픽카드 선택이 맞지 않아 대화 엔진을 켜지 못했습니다 — 대화 모델 탭 고급 설정의 "
                                      "그래픽카드 선택을 확인하세요"), tech=exc_text(e))
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 대화 엔진 실행 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
    except OSError as e:
        raise ConceptGenError(ui_text("llama-server 기동 실패 — {0}", exc_text(e)))
```
바꾼 뒤:
```python
    except OSError as e:
        raise ConceptGenError(ui_text("대화 엔진을 켜지 못했습니다 — 다운로드 탭에서 대화 엔진을 다시 받아 보세요"),
                              tech=f"{type(e).__name__}: {e}")
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 로드 실패·시간 초과를 바꾼다(Edit 도구).

바꾸기 전:
```python
        if proc.returncode is not None:
            if auto:
                raise ConceptGenError(ui_text(
                    "llama-server({0})가 로드 중 종료됐습니다 — 모델·VRAM을 확인하세요"
                    " (자동 모드입니다 — LLM 탭에서 실행 백엔드를 Vulkan으로 바꿔 보세요)", label))
            raise ConceptGenError(ui_text("llama-server({0})가 로드 중 종료됐습니다 — 모델·VRAM을 확인하세요", label))
        ok = await asyncio.to_thread(_health_ok, url)
        if ok:
            return
        await asyncio.sleep(1.0)
    raise ConceptGenError(ui_text("모델 로드가 {0}초 안에 끝나지 않았습니다", LOAD_TIMEOUT_S))
```
바꾼 뒤:
```python
        if proc.returncode is not None:
            tech = f"llama-server({label}) exit {proc.returncode}" + (" (auto backend)" if auto else "")
            if auto:
                raise ConceptGenError(ui_text("대화 모델을 불러오다 멈췄습니다 — 대화 모델 탭 고급 설정에서 실행 백엔드를 "
                                              "바꿔 보거나 더 작은 대화 모델을 골라 보세요"), tech=tech)
            raise ConceptGenError(ui_text("대화 모델을 불러오다 멈췄습니다 — 그래픽카드 메모리가 모자랄 수 있습니다. 더 "
                                          "작은 대화 모델을 골라 보세요"), tech=tech)
        ok = await asyncio.to_thread(_health_ok, url)
        if ok:
            return
        await asyncio.sleep(1.0)
    raise ConceptGenError(ui_text("대화 모델을 {0}초 안에 불러오지 못했습니다 — 더 작은 대화 모델을 골라 보세요",
                                  LOAD_TIMEOUT_S))
```

`OpenMascotAI_Server/Core/manager/concept_gen.py`의 생성 요청 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
        raise ConceptGenError(ui_text("생성 요청 실패 — {0}", exc_text(e)))
```
바꾼 뒤:
```python
        raise ConceptGenError(ui_text("컨셉을 만들지 못했습니다 — 다시 시도해 보세요"), tech=f"{type(e).__name__}: {e}")
```

`OpenMascotAI_Server/Core/manager/routes/character.py`의 컨셉 실패 응답에 `code`·`tech`를 싣는다(Edit 도구).

바꾸기 전:
```python
        except concept_gen.ConceptGenBusy as e:
            # {"detail", "detail_i18n"} — HTTPException과 같은 detail에 템플릿을 덧붙인다(웹 tErr가 번역)
            return JSONResponse(status_code=409, content=ui_msgs([ui_value("msg", exc_text(e))]))
        except concept_gen.ConceptGenError as e:
            return JSONResponse(status_code=400, content=ui_msgs([ui_value("msg", exc_text(e))]))
```
바꾼 뒤:
```python
        except concept_gen.ConceptGenBusy as e:
            # {"detail", "detail_i18n"} — HTTPException과 같은 detail에 템플릿을 덧붙인다(웹 tErr가 번역). code는 웹이 바로 가기를
            # 고르는 값(server_running → [서버 잠시 멈추기]), tech는 '▸ 자세히' 원문(스펙 2026-10-13 control-panel-ui §4-5)
            return JSONResponse(status_code=409,
                                content={**ui_msgs([ui_value("msg", exc_text(e))]), "code": e.code, "tech": e.tech})
        except concept_gen.ConceptGenError as e:
            return JSONResponse(status_code=400, content={**ui_msgs([ui_value("msg", exc_text(e))]), "tech": e.tech})
```

- [ ] **Step 4: 번역 표 채우기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`
Expected: `web: +20 −19 → …개`

스크래치 폴더에 `fill_3b_t3.json`을 아래 내용으로 만든다(Write 도구).

```json
{
  "고른 대화 모델에 필요한 파일이 없습니다 — 대화 모델 탭에서 다시 고르세요": "Files the chosen chat model needs are missing - choose it again on the Chat model tab",
  "그래픽카드 선택이 맞지 않아 대화 엔진을 켜지 못했습니다 — 대화 모델 탭 고급 설정의 그래픽카드 선택을 확인하세요": "The chat engine couldn't start because the graphics card selection doesn't fit - check the graphics card selection in the Chat model tab's advanced settings",
  "다른 프로그램({0})이 대화 엔진이 쓰는 통로(포트)를 쓰고 있습니다 — 그 프로그램을 닫은 뒤 다시 시도하세요": "Another program ({0}) is using a channel (port) the chat engine needs - close it and try again",
  "대화 모델을 {0}초 안에 불러오지 못했습니다 — 더 작은 대화 모델을 골라 보세요": "Couldn't load the chat model within {0} seconds - try a smaller chat model",
  "대화 모델을 고르지 않았습니다 — 대화 모델 탭에서 고른 뒤 [설정 적용]을 누르세요": "No chat model is chosen - choose one on the Chat model tab and click [Apply settings]",
  "대화 모델을 불러오는 중": "Loading the chat model",
  "대화 모델을 불러오다 멈췄습니다 — 그래픽카드 메모리가 모자랄 수 있습니다. 더 작은 대화 모델을 골라 보세요": "The chat model stopped while loading - graphics memory may be too low. Try a smaller chat model",
  "대화 모델을 불러오다 멈췄습니다 — 대화 모델 탭 고급 설정에서 실행 백엔드를 바꿔 보거나 더 작은 대화 모델을 골라 보세요": "The chat model stopped while loading - try another Backend in the Chat model tab's advanced settings, or choose a smaller chat model",
  "대화 엔진을 준비하지 못했습니다 — 다운로드 탭에서 대화 엔진을 받으세요": "The chat engine could not be prepared - download it in the Downloads tab",
  "대화 엔진을 켜지 못했습니다 — 다운로드 탭에서 대화 엔진을 다시 받아 보세요": "The chat engine couldn't start - try downloading it again in the Downloads tab",
  "대화 엔진이 쓰는 통로(포트)를 비우지 못했습니다 — PC를 다시 시작한 뒤 다시 시도하세요": "Couldn't free the channel (port) the chat engine needs - restart the PC and try again",
  "서버가 켜져 있으면 컨셉을 만들 수 없습니다 — 서버를 잠시 멈춘 뒤 다시 누르세요": "A concept can't be made while the server is running - pause the server, then try again",
  "외부 서비스에 요청하지 못했습니다 — 잠시 뒤 다시 시도해 보세요": "Couldn't reach the external service - please try again in a moment",
  "외부 서비스의 API 키가 없거나 맞지 않습니다 — 대화 모델 탭에서 키를 확인하세요": "The external service's API key is missing or wrong - check the key on the Chat model tab",
  "외부 서비스의 모델을 고르지 않았습니다 — 대화 모델 탭에서 고른 뒤 [설정 적용]을 누르세요": "No model is chosen for the external service - choose one on the Chat model tab and click [Apply settings]",
  "이미 컨셉을 만들고 있습니다 — 끝날 때까지 기다려 주세요": "A concept is already being made - please wait until it finishes",
  "컨셉 만들기를 멈췄습니다": "Concept making was stopped",
  "컨셉을 {0}초 안에 만들지 못했습니다 — 다시 시도해 보세요": "Couldn't make the concept within {0} seconds - please try again",
  "컨셉을 만드는 중": "Making the concept",
  "컨셉을 만들지 못했습니다 — 다시 시도해 보세요": "Couldn't make the concept - please try again"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <fill_3b_t3.json 경로>`
Expected: `web: 20개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 5: 테스트·게이트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_concept_gen.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `21 passed`
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/concept_gen.py OpenMascotAI_Server/Core/manager/routes/character.py OpenMascotAI_Server/tests/manager/test_concept_gen.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(manager): 컨셉 만들기 오류·진행을 쉬운 말로, 원문은 tech(응답·이벤트), 서버가 켜져 있을 때 409 code server_running

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 4: 데이터 — 백업·되돌리기·초기화 결과와 데이터 파일 열기 실패

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/db_backup.py`
- Modify: `OpenMascotAI_Server/Core/manager/db_service.py`
- Modify: `OpenMascotAI_Server/Core/manager/routes/db.py`
- Modify: `OpenMascotAI_Server/Core/manager/routes/system.py`
- Modify: `OpenMascotAI_Server/Core/manager/diag_bundle.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_db_health.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_db_service.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_manager_app.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (번역 도구가 고친다)

DB 브라우저(개발자 도구 — 고급)의 문구("PK 컬럼은…" 등)와 SQL 탭 상태 줄은 그대로 둔다 — 게이트는 `db_service.py`에서 기본 화면 문구만 고른다(`BASIC_VIEW_ONLY`).

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_db_health.py`의 열기 실패 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    problem = db_service.db_problem()
    assert isinstance(problem, UiText) and problem.i18n["tpl"] == "DB 파일을 열 수 없습니다 — {0}"
    assert "not a database" in problem
```
바꾼 뒤:
```python
    problem = db_service.db_problem()
    assert problem.message == "데이터 파일을 열지 못했습니다"        # 쉬운 말 — /api/state.db_error
    assert "not a database" in problem.tech                           # 원문 — /api/state.db_error_tech('▸ 자세히')
```

`OpenMascotAI_Server/tests/manager/test_db_health.py`의 import를 정리한다(Edit 도구).

바꾸기 전:
```python
from Core.runtime.ui_text import UiText
```
바꾼 뒤:
```python
from Core.runtime.ui_text import ui_str
```

`OpenMascotAI_Server/tests/manager/test_db_health.py`의 설정 읽기 실패 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert db_service.db_problem().i18n["tpl"] == "저장된 설정을 읽지 못해 기본값으로 동작 중입니다 — {0}"
    monkeypatch.setattr(server_config, "_EVER_LOADED", True)
    assert db_service.db_problem().i18n["tpl"] == "설정을 다시 읽지 못해 앞서 읽은 값으로 동작 중입니다 — {0}"
```
바꾼 뒤:
```python
    assert db_service.db_problem() == (ui_str("저장된 설정을 읽지 못해 기본값으로 동작하고 있습니다"),
                                       "no such table: serverSettings")
    monkeypatch.setattr(server_config, "_EVER_LOADED", True)
    assert db_service.db_problem().message == "설정을 다시 읽지 못해 앞서 읽은 값으로 동작하고 있습니다"
```

`OpenMascotAI_Server/tests/manager/test_db_service.py`의 빈 업로드 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert result["ok"] is False and "SQLite DB 파일이 아닙니다" in result["error"]
```
바꾼 뒤:
```python
    assert result["ok"] is False and result["error"] == "이 파일은 OpenMascotAI 백업 파일이 아닙니다 — 백업으로 받은 파일을 고르세요"
    assert result["tech"] == "not a SQLite database file"
```

`OpenMascotAI_Server/tests/manager/test_db_service.py`의 교체 뒤 경고 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert result["warning"] and "스키마 보강 실패" in result["warning"]
```
바꾼 뒤:
```python
    assert result["warning"] and "데이터 정리가 덜 됐습니다" in result["warning"]
```

`OpenMascotAI_Server/tests/manager/test_db_service.py`의 대화 기록 지우기 위임 테스트를 바꾼다(Edit 도구) — 결과에 `tech` 칸이 늘었다.

바꾸기 전:
```python
    assert db_service.clear_logs() == {"ok": True, "error": None}
```
바꾼 뒤:
```python
    assert db_service.clear_logs() == {"ok": True, "error": None, "tech": ""}
```

`OpenMascotAI_Server/tests/manager/test_db_service.py`의 대화 기록 지우기 실패 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert report["ok"] is False and "locked" in report["error"]
```
바꾼 뒤:
```python
    assert report["ok"] is False and "locked" in report["tech"] and "locked" not in report["error"]
```

`OpenMascotAI_Server/tests/manager/test_db_service.py`의 파일 사용 중 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert result["ok"] is False and "사용 중" in result["error"]
```
바꾼 뒤:
```python
    assert result["ok"] is False and "다른 프로그램이 쓰고 있습니다" in result["error"]
    assert result["tech"].startswith("PermissionError")
```

`OpenMascotAI_Server/tests/manager/test_db_service.py`의 서버 설정 초기화 위임 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert db_service.reset_settings() == {"ok": True, "error": None}
```
바꾼 뒤:
```python
    assert db_service.reset_settings() == {"ok": True, "error": None, "tech": ""}
```

`OpenMascotAI_Server/tests/manager/test_manager_app.py`의 상태 응답 DB 오류 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    from Core.manager import db_service
    from Core.runtime.ui_text import ui_text
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "db_problem", lambda: None)
        body = c.get("/api/state").json()
        assert body["db_error"] is None and body["db_error_i18n"] is None
        monkeypatch.setattr(db_service, "db_problem",
                            lambda: ui_text("DB 파일을 열 수 없습니다 — {0}", "DatabaseError: file is not a database"))
        body = c.get("/api/state").json()
        assert body["db_error"] == "DB 파일을 열 수 없습니다 — DatabaseError: file is not a database"
        assert body["db_error_i18n"]["tpl"] == "DB 파일을 열 수 없습니다 — {0}"
```
바꾼 뒤:
```python
    from Core.manager import db_service
    from Core.runtime.ui_text import ui_str
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "db_problem", lambda: None)
        body = c.get("/api/state").json()
        assert body["db_error"] is None and body["db_error_i18n"] is None and body["db_error_tech"] is None
        monkeypatch.setattr(db_service, "db_problem",
                            lambda: db_service.DbProblem(ui_str("데이터 파일을 열지 못했습니다"),
                                                         "DatabaseError: file is not a database"))
        body = c.get("/api/state").json()
        assert body["db_error"] == "데이터 파일을 열지 못했습니다" and body["db_error_i18n"] is None
        assert body["db_error_tech"] == "DatabaseError: file is not a database"
```

`OpenMascotAI_Server/tests/manager/test_manager_app.py`의 대화 기록 지우기 실패 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
        assert body["ok"] is False and "locked" in body["error"]
```
바꾼 뒤:
```python
        assert body["ok"] is False and body["error"] == "대화 기록을 지우지 못했습니다 — 잠시 뒤 다시 시도하세요"
        assert body["tech"] == "RuntimeError: locked"
```

`OpenMascotAI_Server/tests/manager/test_manager_app.py`의 실행 중 되돌리기 거부 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
        assert body["ok"] is False and "먼저 중지" in body["error"]
```
바꾼 뒤:
```python
        assert body["ok"] is False and "서버를 멈춘 뒤" in body["error"]
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`에 데이터 파일들을 더한다(Edit 도구).

바꾸기 전:
```python
    "Core/manager/concept_gen.py": set(),
}
BASIC_VIEW_ONLY: dict = {}
```
바꾼 뒤:
```python
    "Core/manager/concept_gen.py": set(),
    "Core/manager/db_backup.py": set(),
    "Core/manager/routes/db.py": set(),
}
BASIC_VIEW_ONLY: dict = {
    # DB 브라우저(개발자 도구)·SQL 탭 상태 문구는 고급 — 데이터 파일 열기 실패 카드와 초기화 결과만 기본 화면
    "Core/manager/db_service.py": {
        "데이터 파일을 열지 못했습니다", "설정을 다시 읽지 못해 앞서 읽은 값으로 동작하고 있습니다",
        "저장된 설정을 읽지 못해 기본값으로 동작하고 있습니다", "서버 설정을 처음으로 되돌리지 못했습니다 — 잠시 뒤 다시 시도하세요",
        "대화 기록을 지우지 못했습니다 — 잠시 뒤 다시 시도하세요",
    },
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_db_health.py tests/manager/test_db_service.py tests/manager/test_basic_view_copy.py tests/manager/test_manager_app.py -q -p no:cacheprovider -k "db or basic_view or state_reports"`
Expected: FAIL — `12 failed, 66 passed, 113 deselected` — `AttributeError: 'UiText' object has no attribute 'message'`(`db_problem`이 아직 `DbProblem`을 돌려주지 않는다)·`KeyError: 'tech'`·`KeyError: 'db_error_tech'`·옛 문구 단언, 게이트는 `Core/manager/db_backup.py [ko] data-terms: 'DB'` 등으로 실패

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/manager/db_backup.py`에 문구 상수를 더한다(Edit 도구).

바꾸기 전:
```python
_REQUIRED_TABLES = ("logs", "memoryState", "serverSettings")
```
바꾼 뒤:
```python
_REQUIRED_TABLES = ("logs", "memoryState", "serverSettings")
# 기본 화면 문구(스펙 2026-10-13 control-panel-ui §4-7·§6-2) — 원문(예외·빠진 표)은 응답의 tech로 따로 싣는다.
_EXPORT_FAILED = ui_str("백업 파일을 만들지 못했습니다 — 저장 공간과 서버 폴더의 쓰기 권한을 확인하세요")
_NOT_A_BACKUP = ui_str("이 파일은 OpenMascotAI 백업 파일이 아닙니다 — 백업으로 받은 파일을 고르세요")
```

`OpenMascotAI_Server/Core/manager/db_backup.py`의 내보내기 결과를 바꾼다(Edit 도구).

바꾸기 전:
```python
    Returns:
        dict: {ok, path(임시 파일 경로), filename(다운로드용 이름), error}
    """
    from Core.db.sql import DatabaseManager

    db_path = os.path.abspath(server_config.DB_PATH)
    if not os.path.exists(db_path):
        return {"ok": False, "path": None, "filename": None,
                "error": ui_str("DB 파일이 아직 없습니다 (서버 첫 실행 전)")}

    tmp_path = os.path.join(os.path.dirname(db_path),
                            f"lucia-export-{uuid.uuid4().hex}.tmp")
    try:
        if not DatabaseManager().snapshot_to(tmp_path):
            _remove_quiet(tmp_path)
            return {"ok": False, "path": None, "filename": None,
                    "error": ui_str("DB 스냅샷 생성에 실패했습니다")}
        # 파일명 타임스탬프는 로컬 시간 — DB 기록 시각과 같은 의미론
        filename = datetime.now().strftime("lucia-backup-%Y%m%d-%H%M%S.db")
        return {"ok": True, "path": tmp_path, "filename": filename, "error": None}
    except Exception as e:
        logger.exception("DB 내보내기 중 오류")
        _remove_quiet(tmp_path)
        return {"ok": False, "path": None, "filename": None, "error": str(e)}
```
바꾼 뒤:
```python
    Returns:
        dict: {ok, path(임시 파일 경로), filename(다운로드용 이름), error(쉬운 말), tech(원문 — 웹 '▸ 자세히')}
    """
    from Core.db.sql import DatabaseManager

    db_path = os.path.abspath(server_config.DB_PATH)
    if not os.path.exists(db_path):
        return {"ok": False, "path": None, "filename": None,
                "error": ui_str("아직 백업할 데이터가 없습니다 — 서버를 한 번 켠 뒤 다시 시도하세요"), "tech": ""}

    tmp_path = os.path.join(os.path.dirname(db_path),
                            f"lucia-export-{uuid.uuid4().hex}.tmp")
    try:
        if not DatabaseManager().snapshot_to(tmp_path):
            _remove_quiet(tmp_path)
            return {"ok": False, "path": None, "filename": None, "error": _EXPORT_FAILED,
                    "tech": "snapshot_to failed"}
        # 파일명 타임스탬프는 로컬 시간 — DB 기록 시각과 같은 의미론
        filename = datetime.now().strftime("lucia-backup-%Y%m%d-%H%M%S.db")
        return {"ok": True, "path": tmp_path, "filename": filename, "error": None, "tech": ""}
    except Exception as e:
        logger.exception("DB 내보내기 중 오류")
        _remove_quiet(tmp_path)
        return {"ok": False, "path": None, "filename": None, "error": _EXPORT_FAILED,
                "tech": f"{type(e).__name__}: {e}"}
```

`OpenMascotAI_Server/Core/manager/db_backup.py`의 실패 응답 모양에 원문 칸을 더한다(Edit 도구).

바꾸기 전:
```python
def _import_fail(error: str, backup: str | None = None) -> dict:
    """import_db 실패 응답 한 벌 — 반환 키를 성공 경로와 동일하게 유지한다(error_i18n·warning_i18n 포함)."""
    return {"ok": False, **ui_value("error", error), "warning": None, "warning_i18n": None, "backup": backup}
```
바꾼 뒤:
```python
def _import_fail(error: str, backup: str | None = None, tech: str = "") -> dict:
    """import_db 실패 응답 한 벌 — 반환 키를 성공 경로와 동일하게 유지한다(error_i18n·warning_i18n·tech 포함).
    error는 쉬운 말, tech는 원문(예외·빠진 표 이름 — 웹 '▸ 자세히', 스펙 2026-10-13 control-panel-ui §6-2)."""
    return {"ok": False, **ui_value("error", error), "warning": None, "warning_i18n": None, "backup": backup,
            "tech": tech}
```

`OpenMascotAI_Server/Core/manager/db_backup.py`의 업로드 검증을 (쉬운 사유, 원문)으로 바꾼다(Edit 도구).

바꾸기 전:
```python
    Returns:
        str | None: 거부 사유 (통과 시 None)
    """
```
바꾼 뒤:
```python
    Returns:
        tuple | None: (쉬운 거부 사유, 원문) — 통과 시 None
    """
```

`OpenMascotAI_Server/Core/manager/db_backup.py`의 업로드 검증 결과를 바꾼다(Edit 도구).

바꾸기 전:
```python
    except sqlite3.Error as e:
        return ui_text("업로드 파일을 DB로 열 수 없습니다: {0} — 내보내기로 받은 .db 파일을 선택하세요", e)
    missing = [t for t in _REQUIRED_TABLES if t not in tables]
    if missing:
        return ui_text("필수 테이블 누락({0}) — Lucia 백업 파일이 맞는지 확인하세요", ", ".join(missing))
    return None
```
바꾼 뒤:
```python
    except sqlite3.Error as e:
        return _NOT_A_BACKUP, f"{type(e).__name__}: {e}"
    missing = [t for t in _REQUIRED_TABLES if t not in tables]
    if missing:
        return (ui_str("이 파일에는 필요한 데이터가 없습니다 — OpenMascotAI 백업 파일이 맞는지 확인하세요"),
                "missing tables: " + ", ".join(missing))
    return None
```

`OpenMascotAI_Server/Core/manager/db_backup.py`의 되돌리기 전 백업 실패 문구를 바꾼다(Edit 도구).

바꾸기 전:
```python
        return ui_text("복원 전 자동 백업 실패로 중단했습니다 — data/ 폴더의 "
                       "쓰기 권한과 디스크 공간을 확인하세요"), None
```
바꾼 뒤:
```python
        return ui_text("지금 데이터를 먼저 따로 저장하지 못해 되돌리기를 멈췄습니다 — 저장 공간과 서버 폴더의 쓰기 "
                       "권한을 확인하세요"), None
```

`OpenMascotAI_Server/Core/manager/db_backup.py`의 남은 임시 파일 경고를 바꾼다(Edit 도구) — 파일 이름은 위 로그 줄에 이미 남는다.

바꾸기 전:
```python
        return ui_text("WAL 잔재 정리 실패(무시 가능): {0}", ", ".join(failed))
```
바꾼 뒤:
```python
        return ui_text("되돌리기는 끝났지만 남은 임시 파일 일부를 지우지 못했습니다(그대로 둬도 됩니다)")
```

`OpenMascotAI_Server/Core/manager/db_backup.py`의 스키마 보강 실패 경고를 바꾼다(Edit 도구) — 예외는 위 로그 줄에 남는다.

바꾸기 전:
```python
        return ui_text("스키마 보강 실패(다음 연결에서 재시도됩니다): {0}", e)
```
바꾼 뒤:
```python
        return ui_text("되돌리기는 끝났지만 데이터 정리가 덜 됐습니다 — 서버를 켤 때 다시 정리합니다")
```

`OpenMascotAI_Server/Core/manager/db_backup.py`의 매직 헤더 거부를 바꾼다(Edit 도구).

바꾸기 전:
```python
    if not upload_bytes.startswith(_SQLITE_MAGIC):
        return _import_fail(ui_text("SQLite DB 파일이 아닙니다 — "
                                    "내보내기로 받은 .db 파일을 선택하세요"))
```
바꾼 뒤:
```python
    if not upload_bytes.startswith(_SQLITE_MAGIC):
        return _import_fail(_NOT_A_BACKUP, tech="not a SQLite database file")
```

`OpenMascotAI_Server/Core/manager/db_backup.py`의 검증 결과 처리를 바꾼다(Edit 도구).

바꾸기 전:
```python
        error = _validate_upload(upload_bytes, tmp_path)
        if error:
            return _import_fail(error)
```
바꾼 뒤:
```python
        rejected = _validate_upload(upload_bytes, tmp_path)
        if rejected:
            return _import_fail(rejected[0], tech=rejected[1])
```

`OpenMascotAI_Server/Core/manager/db_backup.py`의 교체 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
        except PermissionError:
            return _import_fail(ui_text("DB 파일이 사용 중입니다 — 메인 서버와 다른 "
                                        "프로그램을 닫고 다시 시도하세요"), backup=backup_name)
    except Exception as e:
        logger.exception("DB 가져오기 중 오류 (교체 전 — 원본 무손상)")
        return _import_fail(str(e))
```
바꾼 뒤:
```python
        except PermissionError as e:
            return _import_fail(ui_text("데이터 파일을 다른 프로그램이 쓰고 있습니다 — 서버와 데이터 파일을 연 프로그램을 "
                                        "닫고 다시 시도하세요"), backup=backup_name, tech=f"{type(e).__name__}: {e}")
    except Exception as e:
        logger.exception("DB 가져오기 중 오류 (교체 전 — 원본 무손상)")
        return _import_fail(ui_str("되돌리지 못했습니다 — 지금 데이터는 그대로입니다"), tech=f"{type(e).__name__}: {e}")
```

`OpenMascotAI_Server/Core/manager/db_backup.py`의 성공 응답에 원문 칸을 맞춘다(Edit 도구).

바꾸기 전:
```python
            "warning_i18n": dict(warning.i18n) if isinstance(warning, UiText) else None, "backup": backup_name}
```
바꾼 뒤:
```python
            "warning_i18n": dict(warning.i18n) if isinstance(warning, UiText) else None, "backup": backup_name,
            "tech": ""}
```

`OpenMascotAI_Server/Core/manager/db_service.py`의 import를 바꾼다(Edit 도구).

바꾸기 전:
```python
import logging
import math
import os

import Core.runtime.server_config as server_config
from Core.runtime.ui_text import ui_fields, ui_str, ui_text
```
바꾼 뒤:
```python
import logging
import math
import os
from typing import NamedTuple

import Core.runtime.server_config as server_config
from Core.runtime.ui_text import ui_fields, ui_str, ui_text
```

`OpenMascotAI_Server/Core/manager/db_service.py`의 데이터 파일 열기 실패를 (쉬운 말, 원문)으로 바꾼다(Edit 도구).

바꾸기 전:
```python
def db_problem():
    """DB 열기·설정 읽기 실패 사유(ui_text) 또는 None — 관리 패널 상태 db_error(조사 A2 #16, 웹 W2가 카드로 보인다).
```
바꾼 뒤:
```python
class DbProblem(NamedTuple):
    """데이터 파일 열기·설정 읽기 실패 — message는 쉬운 말(/api/state.db_error), tech는 원문(db_error_tech, '▸ 자세히')."""
    message: str
    tech: str


def db_problem():
    """DB 열기·설정 읽기 실패(DbProblem — 쉬운 말 + 원문) 또는 None — 관리 패널 상태 db_error(조사 A2 #16, 웹 W2가 카드로 보인다).
```

`OpenMascotAI_Server/Core/manager/db_service.py`의 실패 사유 세 가지를 바꾼다(Edit 도구).

바꾸기 전:
```python
    if not ok:
        return ui_text("DB 파일을 열 수 없습니다 — {0}", last_connect_error() or "?")
    load_error = server_config.last_load_error()
    if not load_error:
        return None
    if server_config.ever_loaded():
        return ui_text("설정을 다시 읽지 못해 앞서 읽은 값으로 동작 중입니다 — {0}", load_error)
    return ui_text("저장된 설정을 읽지 못해 기본값으로 동작 중입니다 — {0}", load_error)
```
바꾼 뒤:
```python
    if not ok:
        return DbProblem(ui_str("데이터 파일을 열지 못했습니다"), last_connect_error() or "?")
    load_error = server_config.last_load_error()
    if not load_error:
        return None
    if server_config.ever_loaded():
        return DbProblem(ui_str("설정을 다시 읽지 못해 앞서 읽은 값으로 동작하고 있습니다"), load_error)
    return DbProblem(ui_str("저장된 설정을 읽지 못해 기본값으로 동작하고 있습니다"), load_error)
```

`OpenMascotAI_Server/Core/manager/db_service.py`의 초기화 두 가지 결과를 바꾼다(Edit 도구).

바꾸기 전:
```python
def reset_settings() -> dict:
```
바꾼 뒤:
```python
# 초기화 실패의 쉬운 말(스펙 2026-10-13 control-panel-ui §4-7 '초기화' 카드) — 원문은 결과의 tech로 따로 싣는다.
_RESET_FAILED = ui_str("서버 설정을 처음으로 되돌리지 못했습니다 — 잠시 뒤 다시 시도하세요")
_CLEAR_FAILED = ui_str("대화 기록을 지우지 못했습니다 — 잠시 뒤 다시 시도하세요")


def reset_settings() -> dict:
```

`OpenMascotAI_Server/Core/manager/db_service.py`의 서버 설정 초기화 결과를 바꾼다(Edit 도구).

바꾸기 전:
```python
        return {"ok": bool(ok), "error": None if ok else ui_str("설정 초기화 실패")}
    except Exception as e:
        logger.exception("설정 초기화 중 오류")
        return {"ok": False, "error": str(e)}
```
바꾼 뒤:
```python
        return {"ok": bool(ok), "error": None if ok else _RESET_FAILED, "tech": "" if ok else "reset_settings returned False"}
    except Exception as e:
        logger.exception("설정 초기화 중 오류")
        return {"ok": False, "error": _RESET_FAILED, "tech": f"{type(e).__name__}: {e}"}
```

`OpenMascotAI_Server/Core/manager/db_service.py`의 대화 기록 지우기 결과를 바꾼다(Edit 도구).

바꾸기 전:
```python
        return {"ok": bool(ok), "error": None if ok else ui_str("로그 초기화 실패")}
    except Exception as e:
        logger.exception("로그 초기화 중 오류")
        return {"ok": False, "error": str(e)}
```
바꾼 뒤:
```python
        return {"ok": bool(ok), "error": None if ok else _CLEAR_FAILED, "tech": "" if ok else "delete_all_logs returned False"}
    except Exception as e:
        logger.exception("로그 초기화 중 오류")
        return {"ok": False, "error": _CLEAR_FAILED, "tech": f"{type(e).__name__}: {e}"}
```

`OpenMascotAI_Server/Core/manager/routes/db.py`의 내보내기 실패 응답에 원문을 싣는다(Edit 도구).

바꾸기 전:
```python
            return {"ok": False, "error": out["error"]}      # 고정 문구(ui_str) — sql.js tMsg
```
바꾼 뒤:
```python
            return {"ok": False, "error": out["error"], "tech": out.get("tech", "")}   # 고정 문구(ui_str) — sql.js tMsg, tech는 원문
```

`OpenMascotAI_Server/Core/manager/routes/db.py`의 실행 중 되돌리기 거부를 바꾼다(Edit 도구).

바꾸기 전:
```python
                    "error": ui_str("서버를 먼저 중지하세요 — 실행 중에는 DB를 교체할 수 없습니다")}
```
바꾼 뒤:
```python
                    "error": ui_str("서버를 멈춘 뒤 되돌릴 수 있습니다 — 홈에서 [중지]를 누르세요")}
```

`OpenMascotAI_Server/Core/manager/routes/system.py`의 상태 응답에 원문 칸을 더한다(Edit 도구).

바꾸기 전:
```python
            **(ui_value("db_error", db_problem) if db_problem else {"db_error": None, "db_error_i18n": None}),
```
바꾼 뒤:
```python
            **(ui_value("db_error", db_problem.message) if db_problem else {"db_error": None, "db_error_i18n": None}),
            "db_error_tech": db_problem.tech if db_problem else None,     # 원문(예외 이름·메시지) — 웹 '▸ 자세히'
```

`OpenMascotAI_Server/Core/manager/diag_bundle.py`의 진단 묶음 DB 칸을 바꾼다(Edit 도구) — 문의용이라 원문을 함께 싣는다.

바꾸기 전:
```python
        "db_problem": None if problem is None else str(problem),
```
바꾼 뒤:
```python
        "db_problem": None if problem is None else f"{problem.message} — {problem.tech}",
```

- [ ] **Step 4: 번역 표 채우기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`
Expected: `web: +15 −15 → …개`

스크래치 폴더에 `fill_3b_t4.json`을 아래 내용으로 만든다(Write 도구).

```json
{
  "대화 기록을 지우지 못했습니다 — 잠시 뒤 다시 시도하세요": "Couldn't delete the chat history - please try again in a moment",
  "데이터 파일을 다른 프로그램이 쓰고 있습니다 — 서버와 데이터 파일을 연 프로그램을 닫고 다시 시도하세요": "Another program is using the data file - close the server and any program that has the data file open, then try again",
  "데이터 파일을 열지 못했습니다": "Couldn't open the data file",
  "되돌리기는 끝났지만 남은 임시 파일 일부를 지우지 못했습니다(그대로 둬도 됩니다)": "Restore finished, but some leftover temporary files couldn't be deleted (you can leave them)",
  "되돌리기는 끝났지만 데이터 정리가 덜 됐습니다 — 서버를 켤 때 다시 정리합니다": "Restore finished, but data cleanup isn't complete - it runs again when the server starts",
  "되돌리지 못했습니다 — 지금 데이터는 그대로입니다": "Couldn't restore - your current data is unchanged",
  "백업 파일을 만들지 못했습니다 — 저장 공간과 서버 폴더의 쓰기 권한을 확인하세요": "Couldn't create the backup file - check free space and write permission for the server folder",
  "서버 설정을 처음으로 되돌리지 못했습니다 — 잠시 뒤 다시 시도하세요": "Couldn't reset the server settings - please try again in a moment",
  "서버를 멈춘 뒤 되돌릴 수 있습니다 — 홈에서 [중지]를 누르세요": "You can restore after stopping the server - click [Stop] on Home",
  "설정을 다시 읽지 못해 앞서 읽은 값으로 동작하고 있습니다": "Couldn't reread the settings, so the previous values are in use",
  "아직 백업할 데이터가 없습니다 — 서버를 한 번 켠 뒤 다시 시도하세요": "There is no data to back up yet - start the server once, then try again",
  "이 파일에는 필요한 데이터가 없습니다 — OpenMascotAI 백업 파일이 맞는지 확인하세요": "This file is missing data the server needs - check that it is an OpenMascotAI backup file",
  "이 파일은 OpenMascotAI 백업 파일이 아닙니다 — 백업으로 받은 파일을 고르세요": "This file is not an OpenMascotAI backup - choose a file you saved as a backup",
  "저장된 설정을 읽지 못해 기본값으로 동작하고 있습니다": "Couldn't read the saved settings, so the defaults are in use",
  "지금 데이터를 먼저 따로 저장하지 못해 되돌리기를 멈췄습니다 — 저장 공간과 서버 폴더의 쓰기 권한을 확인하세요": "Stopped restoring because the current data couldn't be saved first - check free space and write permission for the server folder"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <fill_3b_t4.json 경로>`
Expected: `web: 15개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 5: 테스트·게이트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_db_health.py tests/manager/test_db_service.py tests/manager/test_basic_view_copy.py tests/manager/test_diag_bundle.py -q -p no:cacheprovider`
Expected: PASS — `63 passed`
Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_manager_app.py -q -p no:cacheprovider -k "db or state"`
Expected: PASS — 실패 0
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/db_backup.py OpenMascotAI_Server/Core/manager/db_service.py OpenMascotAI_Server/Core/manager/routes/db.py OpenMascotAI_Server/Core/manager/routes/system.py OpenMascotAI_Server/Core/manager/diag_bundle.py OpenMascotAI_Server/tests/manager/test_db_health.py OpenMascotAI_Server/tests/manager/test_db_service.py OpenMascotAI_Server/tests/manager/test_manager_app.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(manager): 백업·되돌리기·초기화 결과와 데이터 파일 열기 실패를 쉬운 말로 — 원문은 tech·/api/state.db_error_tech

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 5: 외부 서비스 연결 확인 결과

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/routes/llm_api.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_routes_llm_api.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (번역 도구가 고친다)

웹 `api_view.js`는 실패면 `t("실패: {0}", tMsg(r, "error"))`를 그린다 — `error`가 쉬운 분류 문구가 되고, 서비스 예외 원문은 `tech`(+`tech_i18n`)로 간다. 성공 응답 모양은 그대로다.

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_routes_llm_api.py`의 키 없음 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert r.json()["ok"] is False and "키" in r.json()["error"]
    assert r.json()["error_i18n"] is None      # 고정 문구 — 웹 tMsg가 error 원문으로 번역
```
바꾼 뒤:
```python
    assert r.json()["ok"] is False and "키" in r.json()["error"]
    assert r.json()["error_i18n"] is None      # 고정 문구 — 웹 tMsg가 error 원문으로 번역
    assert r.json()["error_code"] == "no_key" and r.json()["tech"] == ""
```

`OpenMascotAI_Server/tests/manager/test_routes_llm_api.py`의 키 거부 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert r.json()["ok"] is False and "401" in r.json()["error"]
```
바꾼 뒤:
```python
    body = r.json()
    assert body["ok"] is False and body["error_code"] == "key_rejected"
    assert "401" not in body["error"] and "401" in body["tech"]          # 상태 번호는 '▸ 자세히' 원문에만
```

`OpenMascotAI_Server/tests/manager/test_routes_llm_api.py`의 위험한 주소 테스트를 바꾸고 분류 테스트를 덧붙인다(Edit 도구).

바꾸기 전:
```python
    assert r["ok"] is False and r["models"] == [] and r["error"]
    assert called == []
```
바꾼 뒤:
```python
    assert r["ok"] is False and r["models"] == [] and r["error"]
    assert r["error_code"] == "address" and r["tech"].startswith("API 설정")    # 저장 검사 문구는 원문으로
    assert called == []


@pytest.mark.parametrize("exc_name,code", [
    ("timeout", "timeout"), ("connection", "network"), ("http", "service_error"), ("json", "bad_response"),
])
def test_connection_test_classifies_failures_plainly(tmp_path, monkeypatch, exc_name, code):
    """연결 확인 실패는 서비스 예외 원문 대신 쉬운 분류(error_code·error) — 원문은 tech로(스펙 2026-10-13 control-panel-ui §6-2)."""
    import requests
    exc = {"timeout": requests.exceptions.ReadTimeout("read timed out"),
           "connection": ConnectionError("refused"),
           "http": RuntimeError("HTTP 500"),
           "json": RuntimeError("응답이 JSON이 아닙니다 — base_url을 확인하세요")}[exc_name]
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "k")

    def boom(self):
        raise exc
    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models", boom)
    body = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""}).json()
    assert body["ok"] is False and body["models"] == [] and body["error_code"] == code
    assert str(exc) in body["tech"] and str(exc) not in body["error"]
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`에 연결 확인 파일을 더한다(Edit 도구).

바꾸기 전:
```python
    "Core/manager/routes/db.py": set(),
}
```
바꾼 뒤:
```python
    "Core/manager/routes/db.py": set(),
    "Core/manager/routes/llm_api.py": set(),
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_routes_llm_api.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: FAIL — `10 failed, 21 passed` — 연결 확인 테스트 9개가 `KeyError: 'error_code'`, 게이트는 `Core/manager/routes/llm_api.py [ko] base-url: 'base_url'`로 실패

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/manager/routes/llm_api.py` 머리 주석에 분류 줄을 더한다(Edit 도구).

바꾸기 전:
```python
# 연결 테스트는 저장과 같은 base_url 검사(config_service.api_base_url_problem)를 먼저 통과해야 저장된 키로 요청한다.
```
바꾼 뒤:
```python
# 연결 테스트는 저장과 같은 base_url 검사(config_service.api_base_url_problem)를 먼저 통과해야 저장된 키로 요청한다.
# 실패는 쉬운 분류(error_code·error)로 답하고 서비스 예외 원문은 tech로 싣는다(스펙 2026-10-13 control-panel-ui §4-1·§6-2).
```

`OpenMascotAI_Server/Core/manager/routes/llm_api.py`의 연결 확인 실패 응답을 바꾼다(Edit 도구).

바꾸기 전:
```python
        problem = await asyncio.to_thread(config_service.api_base_url_problem, preset, base_url, "error")
        if problem:
            return {"ok": False, "models": [], **problem}
        if not secrets.has_api_key(presets.key_preset_for(preset)):
            return {"ok": False, "models": [], **ui_fields("error", "이 프리셋의 API 키가 없습니다 — 먼저 저장하세요")}
```
바꾼 뒤:
```python
        problem = await asyncio.to_thread(config_service.api_base_url_problem, preset, base_url, "error")
        if problem:      # 저장 검사와 같은 base_url 문구는 원문(tech·tech_i18n)으로, 기본 화면에는 쉬운 사유
            return {**_test_failure("address", ""), "tech": problem["error"], "tech_i18n": problem["error_i18n"]}
        if not secrets.has_api_key(presets.key_preset_for(preset)):
            return _test_failure("no_key", "")
```

`OpenMascotAI_Server/Core/manager/routes/llm_api.py`의 모델 목록 조회 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
        except asyncio.TimeoutError:
            return {"ok": False, "models": [], **ui_fields("error", "{0}초 안에 응답이 없습니다 — base_url·네트워크를 확인하세요", 15)}
        except Exception as e:      # noqa: BLE001 — 사유를 그대로 보여준다
            return {"ok": False, "models": [], **ui_value("error", exc_text(e))}
```
바꾼 뒤:
```python
        except asyncio.TimeoutError:
            return _test_failure("timeout", "no response within 15 s")
        except Exception as e:      # noqa: BLE001 — 쉬운 분류 + 원문(tech)
            return _test_failure(_failure_code(e), exc_text(e))
```

`OpenMascotAI_Server/Core/manager/routes/llm_api.py` 끝에 분류 표와 도우미를 덧붙인다(Edit 도구).

바꾸기 전:
```python
def _bad_preset(preset: str) -> JSONResponse:
    """400 {"detail", "detail_i18n"} — HTTPException(400, 문구)와 같은 detail에 템플릿을 덧붙인다(웹 tErr)."""
    return JSONResponse(status_code=400, content=ui_msgs([ui_fields("msg", "알 수 없는 프리셋: {0}", preset)]))
```
바꾼 뒤:
```python
def _bad_preset(preset: str) -> JSONResponse:
    """400 {"detail", "detail_i18n"} — HTTPException(400, 문구)와 같은 detail에 템플릿을 덧붙인다(웹 tErr)."""
    return JSONResponse(status_code=400, content=ui_msgs([ui_fields("msg", "알 수 없는 프리셋: {0}", preset)]))


# 연결 확인 실패 분류 → 기본 화면에 보일 쉬운 사유(웹 api_view.js "실패: {0}"). error_code는 웹이 도움말·바로 가기를 고를 열쇠다.
_TEST_FAILURES = {
    "address": ui_str("외부 서비스 주소가 올바르지 않습니다 — 고급 설정의 주소 칸을 확인하세요"),
    "no_key": ui_str("API 키가 저장돼 있지 않습니다 — 키를 넣어 저장한 뒤 다시 확인하세요"),
    "key_rejected": ui_str("서비스가 API 키를 받아들이지 않았습니다 — 키를 다시 확인하세요"),
    "timeout": ui_str("서비스가 제때 답하지 않았습니다 — 인터넷 연결을 확인하고 잠시 뒤 다시 시도하세요"),
    "network": ui_str("서비스에 연결하지 못했습니다 — 인터넷 연결과 주소를 확인하세요"),
    "bad_response": ui_str("서비스가 알아볼 수 없는 답을 보냈습니다 — 고른 서비스와 주소가 맞는지 확인하세요"),
    "service_error": ui_str("서비스에서 오류가 났습니다 — 잠시 뒤 다시 시도하세요"),
}


def _test_failure(code: str, tech) -> dict:
    """연결 확인 실패 응답 — {"ok": False, "models": [], "error_code", "error"(쉬운 사유)·error_i18n, "tech"(원문)·tech_i18n}."""
    return {"ok": False, "models": [], "error_code": code, **ui_value("error", _TEST_FAILURES[code]),
            **ui_value("tech", tech)}


def _failure_code(exc: BaseException) -> str:
    """list_models 예외 → 실패 분류. 401·403(PermissionError)은 키 거부, 요청 시간 초과·연결 실패, JSON이 아닌 응답(프로바이더
    문구), 나머지(HTTP 5xx 등)는 서비스 오류."""
    import requests            # 프로바이더가 이미 불러온 뒤다(관리 서버 지연 import 원칙 — 모듈 머리에 두지 않는다)
    if isinstance(exc, PermissionError):
        return "key_rejected"
    if isinstance(exc, (requests.exceptions.Timeout, TimeoutError)):
        return "timeout"
    if isinstance(exc, (requests.exceptions.ConnectionError, ConnectionError)):
        return "network"
    if "JSON" in str(exc):
        return "bad_response"
    return "service_error"
```

- [ ] **Step 4: 번역 표 채우기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`
Expected: `web: +7 −2 → …개`(옛 문구 가운데 번역 키였던 것은 `{0}초 안에 응답이 없습니다 — …`·`이 프리셋의 API 키가 없습니다 — …` 둘뿐이다)

스크래치 폴더에 `fill_3b_t5.json`을 아래 내용으로 만든다(Write 도구).

```json
{
  "API 키가 저장돼 있지 않습니다 — 키를 넣어 저장한 뒤 다시 확인하세요": "No API key is saved - enter and save the key, then check again",
  "서비스가 API 키를 받아들이지 않았습니다 — 키를 다시 확인하세요": "The service did not accept the API key - check the key again",
  "서비스가 알아볼 수 없는 답을 보냈습니다 — 고른 서비스와 주소가 맞는지 확인하세요": "The service sent a reply that couldn't be understood - check that the chosen service and address match",
  "서비스가 제때 답하지 않았습니다 — 인터넷 연결을 확인하고 잠시 뒤 다시 시도하세요": "The service didn't answer in time - check your internet connection and try again in a moment",
  "서비스에 연결하지 못했습니다 — 인터넷 연결과 주소를 확인하세요": "Couldn't connect to the service - check your internet connection and the address",
  "서비스에서 오류가 났습니다 — 잠시 뒤 다시 시도하세요": "The service returned an error - please try again in a moment",
  "외부 서비스 주소가 올바르지 않습니다 — 고급 설정의 주소 칸을 확인하세요": "The external service address is not valid - check the address field in the advanced settings"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <fill_3b_t5.json 경로>`
Expected: `web: 7개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 5: 테스트·게이트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_routes_llm_api.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `31 passed`
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/routes/llm_api.py OpenMascotAI_Server/tests/manager/test_routes_llm_api.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(manager): 외부 서비스 연결 확인 결과를 쉬운 분류(error_code·error)로, 서비스 예외 원문은 tech

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 6: '처음 설정' 준비 문구와 자동 시작 안내

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/readiness.py`
- Modify: `OpenMascotAI_Server/Core/manager/autostart.py`
- Modify: `OpenMascotAI_Server/Core/manager/app.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_readiness.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (번역 도구가 고친다)

`GET /api/setup-check`의 `model.problem`은 '처음 설정' ② 줄과 [시작] 확인 창에 보인다(웹 `monitoring.js`가 `tMsg(model, "problem")`). 모델 폴더 판정 사유("코어 GGUF 없음" — LLM 탭 목록과 같은 `autoselect` 문구)는 `model.tech`로 옮긴다. 자동 시작 로그 두 줄은 스펙 §6-2의 '시작하기 카드'·모니터링 탭을 새 이름으로 바꾼다.

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_readiness.py` 끝에 덧붙인다(Edit 도구).

바꾸기 전:
```python
    lines = _essential_log(monkeypatch, caplog)
    assert ("[필수 파일] 점검: 1/2 정상 (API 모드 기준) — 문제 1건", logging.WARNING) in lines
    assert any("GptSoVits" in m and "누락" in m and lv == logging.WARNING for m, lv in lines)
```
바꾼 뒤:
```python
    lines = _essential_log(monkeypatch, caplog)
    assert ("[필수 파일] 점검: 1/2 정상 (API 모드 기준) — 문제 1건", logging.WARNING) in lines
    assert any("GptSoVits" in m and "누락" in m and lv == logging.WARNING for m, lv in lines)


# ── 준비 문구(스펙 2026-10-13 control-panel-ui §3-2·§6-2) — 쉬운 말, 모델 폴더 판정 사유는 tech로 ──────────────
def test_model_problem_is_plain_and_the_folder_reason_goes_to_tech(lib, tmp_path, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "local")
    monkeypatch.setattr(server_config.LLM, "LOCATION", "")
    m = readiness.model_readiness()
    assert m["ok"] is False and m["problem"] == "대화 모델을 고르지 않았습니다" and m["tech"] is None
    empty = tmp_path / "Models" / "LLM" / "Empty"
    empty.mkdir(parents=True)
    monkeypatch.setattr(server_config.LLM, "LOCATION", str(empty))
    m = readiness.model_readiness()
    assert m["ok"] is False and m["problem"] == "고른 대화 모델 폴더에 필요한 파일이 없습니다"
    assert m["tech"] == "코어 GGUF 없음" and m["tech_i18n"] is None      # LLM 탭 목록과 같은 autoselect 원문
    _local_model(monkeypatch, tmp_path)
    m = readiness.model_readiness()
    assert m["ok"] is True and m["problem"] == "" and m["tech"] is None


def test_api_model_problems_are_plain(lib, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api")
    monkeypatch.setattr(server_config.API, "PRESET", "openai")
    monkeypatch.setattr(server_config.API, "MODEL", "")
    assert readiness.model_readiness()["problem"] == "외부 서비스의 모델을 고르지 않았습니다"
    monkeypatch.setattr(server_config.API, "MODEL", "gpt-x")
    m = readiness.model_readiness()
    assert m["problem"] == "외부 서비스의 API 키가 저장돼 있지 않습니다" and m["tech"] is None
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`에 준비 상태 파일을 더한다(Edit 도구).

바꾸기 전:
```python
    "Core/manager/routes/llm_api.py": set(),
}
```
바꾼 뒤:
```python
    "Core/manager/routes/llm_api.py": set(),
    "Core/manager/readiness.py": set(),
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_readiness.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: FAIL — `2 failed, 13 passed` — 옛 문구 단언(`'대화 모델 폴더가 정해지지 않았습니다' == '대화 모델을 고르지 않았습니다'`·`'API 모델 ID가 정해지지 않았습니다' == '외부 서비스의 모델을 고르지 않았습니다'`). 게이트는 옛 준비 문구에도 금지어가 없어 이 단계에서 통과한다

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/manager/readiness.py` 머리 주석의 부르는 곳을 바꾼다(Edit 도구).

바꾸기 전:
```python
# 부르는 곳: routes/system.py(GET /api/setup-check — 모니터링 탭 시작하기 카드·[시작] 확인창, 보고서 U8)와
```
바꾼 뒤:
```python
# 부르는 곳: routes/system.py(GET /api/setup-check — 홈 '처음 설정'·[시작] 확인 창, 보고서 U8)와
```

`OpenMascotAI_Server/Core/manager/readiness.py`의 대화 모델 준비 판정을 바꾼다(Edit 도구).

바꾸기 전:
```python
def model_readiness() -> dict:
    """대화 모델 준비 여부(첫 실행 카드 ②) — {"ok", "mode", "name", "problem", "problem_i18n"}. 저장된 설정 기준이다.
    로컬: 모델 폴더가 정해졌고 코어·mmproj GGUF가 있다. API: 모델 ID가 있고(사용자 정의가 아니면) 키가 저장돼 있다."""
    mode = server_config.normalize_provider_mode(server_config.LLM.PROVIDER_MODE)
    if mode == "api":
        preset = server_config.normalize_api_preset(server_config.API.PRESET)
        model = str(server_config.API.MODEL or "").strip()
        has_key = preset == "custom" or bool(secrets.key_hint(presets.key_preset_for(preset)))
        if not model:
            problem = ui_str("API 모델 ID가 정해지지 않았습니다")
        elif not has_key:
            problem = ui_str("API 키가 저장돼 있지 않습니다")
        else:
            problem = None
        return {"ok": problem is None, "mode": mode, "name": model or None, **ui_value("problem", problem)}
    location = str(server_config.LLM.LOCATION or "").strip()
    if not location:
        return {"ok": False, "mode": mode, "name": None,
                **ui_value("problem", ui_str("대화 모델 폴더가 정해지지 않았습니다"))}
    entry = describe_model_folder(location)
    ok = entry["status"] == "ok"
    return {"ok": ok, "mode": mode, "name": entry["id"] or None, **ui_value("problem", None if ok else entry["problem"])}
```
바꾼 뒤:
```python
def model_readiness() -> dict:
    """대화 모델 준비 여부('처음 설정' ②) — {"ok", "mode", "name", "problem", "problem_i18n", "tech", "tech_i18n"}. 저장된
    설정 기준이다. 로컬: 모델 폴더가 정해졌고 코어·mmproj GGUF가 있다. API: 모델 ID가 있고(사용자 정의가 아니면) 키가 저장돼
    있다. problem은 쉬운 말, tech는 모델 폴더 판정 사유 원문(웹 '▸ 자세히', 스펙 2026-10-13 control-panel-ui §6-2)."""
    mode = server_config.normalize_provider_mode(server_config.LLM.PROVIDER_MODE)
    no_tech = {"tech": None, "tech_i18n": None}
    if mode == "api":
        preset = server_config.normalize_api_preset(server_config.API.PRESET)
        model = str(server_config.API.MODEL or "").strip()
        has_key = preset == "custom" or bool(secrets.key_hint(presets.key_preset_for(preset)))
        if not model:
            problem = ui_str("외부 서비스의 모델을 고르지 않았습니다")
        elif not has_key:
            problem = ui_str("외부 서비스의 API 키가 저장돼 있지 않습니다")
        else:
            problem = None
        return {"ok": problem is None, "mode": mode, "name": model or None, **ui_value("problem", problem), **no_tech}
    location = str(server_config.LLM.LOCATION or "").strip()
    if not location:
        return {"ok": False, "mode": mode, "name": None,
                **ui_value("problem", ui_str("대화 모델을 고르지 않았습니다")), **no_tech}
    entry = describe_model_folder(location)
    if entry["status"] == "ok":
        return {"ok": True, "mode": mode, "name": entry["id"] or None, **ui_value("problem", None), **no_tech}
    return {"ok": False, "mode": mode, "name": entry["id"] or None,
            **ui_value("problem", ui_str("고른 대화 모델 폴더에 필요한 파일이 없습니다")),
            **ui_value("tech", entry["problem"])}
```

`OpenMascotAI_Server/Core/manager/autostart.py`의 준비 안 됨 로그를 바꾼다(Edit 도구) — 스펙 §6-2의 '시작하기 카드'.

바꾸기 전:
```python
        logger.warning("[자동 시작] 필수 파일이나 대화 모델이 준비되지 않아 서버를 자동으로 시작하지 않았습니다 — "
                       "모니터링 탭 시작하기 카드를 확인하세요")
```
바꾼 뒤:
```python
        logger.warning("[자동 시작] 필수 파일이나 대화 모델이 준비되지 않아 서버를 자동으로 시작하지 않았습니다 — "
                       "홈의 '처음 설정'을 확인하세요")
```

`OpenMascotAI_Server/Core/manager/app.py`의 자동 시작 판정 오류 로그를 바꾼다(Edit 도구).

바꾸기 전:
```python
            logger.exception("[자동 시작] 판정 중 오류 — 서버는 모니터링 탭 [시작]으로 띄우세요")
```
바꾼 뒤:
```python
            logger.exception("[자동 시작] 판정 중 오류 — 서버는 홈의 [시작]으로 켜세요")
```

- [ ] **Step 4: 번역 표 채우기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`
Expected: `web: +4 −3 → …개`

스크래치 폴더에 `fill_3b_t6.json`을 아래 내용으로 만든다(Write 도구).

```json
{
  "고른 대화 모델 폴더에 필요한 파일이 없습니다": "The chosen chat model folder is missing files it needs",
  "대화 모델을 고르지 않았습니다": "No chat model is chosen",
  "외부 서비스의 API 키가 저장돼 있지 않습니다": "No API key is saved for the external service",
  "외부 서비스의 모델을 고르지 않았습니다": "No model is chosen for the external service"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <fill_3b_t6.json 경로>`
Expected: `web: 4개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 5: 테스트·게이트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_readiness.py tests/manager/test_autostart.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `40 passed`
Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_manager_app.py -q -p no:cacheprovider -k "setup_check"`
Expected: PASS — 실패 0
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/readiness.py OpenMascotAI_Server/Core/manager/autostart.py OpenMascotAI_Server/Core/manager/app.py OpenMascotAI_Server/tests/manager/test_readiness.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(manager): '처음 설정' 대화 모델 준비 문구를 쉬운 말로(폴더 판정 사유는 model.tech), 자동 시작 안내의 옛 화면 이름 정리

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 7: 그래픽카드 메모리 예상 메모

**Files:**
- Modify: `OpenMascotAI_Server/Core/hardware/vram_estimate.py`
- Modify: `OpenMascotAI_Server/tests/hardware/test_vram_estimate.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_routes_vram.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (번역 도구가 고친다)

메모는 대화 모델 탭 기본 화면의 '그래픽카드 메모리 예상' 아래 줄이다(스펙 §4-1). 스펙 §6-2의 "(LLM 탭에서 경로 확인)"을 포함해 다섯 가지를 쉬운 말로 바꾼다. 자동 배정 메모의 부품 이름은 `gpu_roles`의 역할 값(LLM·TTS·감정분석·ASR — 캐릭터 앱 GPU 카드도 쓰는 식별자) 대신 용어 사전 이름으로 끼운다.

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/hardware/test_vram_estimate.py`의 모델 없음 메모 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert out["llm"] is None and any("LLM 모델" in n for n in out["notes"])
```
바꾼 뒤:
```python
    assert out["llm"] is None and any("대화 모델을 고르지 않아" in n for n in out["notes"])
```

`OpenMascotAI_Server/tests/hardware/test_vram_estimate.py`의 자동 배정 메모 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert any("자동" in n for n in out["notes"])
    auto = next(m for m in out["notes_i18n"] if m["tpl"].startswith("자동 배정 항목"))
    assert auto["args"][0]["tpl"].count("{") >= 2          # 역할 목록은 원소별 중첩 인자(감정분석 번역)
    assert {"tpl": "감정분석", "args": []} in auto["args"][0]["args"]
```
바꾼 뒤:
```python
    assert any("자동" in n for n in out["notes"])
    auto = next(m for m in out["notes_i18n"] if m["tpl"].startswith("자동으로 정해지는 부품"))
    assert auto["args"][0]["tpl"].count("{") >= 2          # 부품 목록은 원소별 중첩 인자(용어 사전 이름 — 웹이 번역)
    assert {"tpl": "감정 분석", "args": []} in auto["args"][0]["args"]
    assert {"tpl": "목소리", "args": []} in auto["args"][0]["args"]
```

`OpenMascotAI_Server/tests/hardware/test_vram_estimate.py`의 균등 분할 메모 단언을 바꾼다(Edit 도구).

바꾸기 전:
```python
        assert any("LLM GPU 지정" in n for n in out["notes"])
```
바꾼 뒤:
```python
        assert any("고르게 나눠 계산했습니다" in n for n in out["notes"])
```

`OpenMascotAI_Server/tests/hardware/test_vram_estimate.py`의 모델 폴더 대체 테스트(`test_estimate_per_gpu_mmproj_fallback_from_model_dir`)에서 메모가 없어야 한다는 단언을 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert not any("mmproj 경로 없음" in n for n in out["notes"])
```
바꾼 뒤:
```python
    assert not any("그림 이해용 파일" in n for n in out["notes"])
```

`OpenMascotAI_Server/tests/hardware/test_vram_estimate.py`의 경로 없음 테스트(`test_estimate_per_gpu_missing_mmproj_path_notes`)에서 메모가 있어야 한다는 단언을 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert any("mmproj 경로 없음" in n for n in out["notes"])
```
바꾼 뒤:
```python
    assert any("그림 이해용 파일" in n for n in out["notes"])
```

`OpenMascotAI_Server/tests/manager/test_routes_vram.py`의 기본 메모 단언을 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert any("LLM 모델 미지정" in n for n in data["notes"]) and not any("추정 실패" in n for n in data["notes"])
    # notes_i18n은 notes와 같은 순서의 {tpl, args} — llm.js가 번역
    assert len(data["notes_i18n"]) == len(data["notes"])
    assert {"tpl": "LLM 모델 미지정 — LLM 탭에서 모델을 고르면 LLM 몫이 계산됩니다", "args": []} in data["notes_i18n"]
```
바꾼 뒤:
```python
    assert any("대화 모델을 고르지 않아" in n for n in data["notes"]) and not any("추정 실패" in n for n in data["notes"])
    # notes_i18n은 notes와 같은 순서의 {tpl, args} — llm.js가 번역
    assert len(data["notes_i18n"]) == len(data["notes"])
    assert {"tpl": "대화 모델을 고르지 않아 대화 모델 몫은 빼고 계산했습니다", "args": []} in data["notes_i18n"]
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`에 메모리 예상 파일을 더한다(Edit 도구).

바꾸기 전:
```python
    "Core/manager/readiness.py": set(),
}
```
바꾼 뒤:
```python
    "Core/manager/readiness.py": set(),
    "Core/hardware/vram_estimate.py": set(),
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/hardware/test_vram_estimate.py tests/manager/test_routes_vram.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: FAIL — `6 failed, 43 passed, 1 skipped` — 새 메모 단언(`assert False`·`StopIteration`), 게이트는 `Core/hardware/vram_estimate.py [ko] acronym: 'KV'` 등으로 실패

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/hardware/vram_estimate.py`에 부품 이름 표를 더한다(Edit 도구).

바꾸기 전:
```python
ASR_MB = {"0.6b": 1900, "1.7b": 3200}
SPEAKER_MB = 0
```
바꾼 뒤:
```python
ASR_MB = {"0.6b": 1900, "1.7b": 3200}
SPEAKER_MB = 0
# 메모 문구에 끼우는 부품 이름(용어 사전, 스펙 2026-10-13 control-panel-ui §6-2) — gpu_roles의 역할 값(LLM·TTS·감정분석·ASR)은
# 캐릭터 앱 GPU 카드도 쓰는 식별자라 그대로 두고 여기서만 바꿔 부른다.
_ROLE_NAMES = {gpu_roles.ROLE_LLM: ui_text("대화 모델"), gpu_roles.ROLE_TTS: ui_text("목소리"),
               gpu_roles.ROLE_EMOTION: ui_text("감정 분석"), gpu_roles.ROLE_ASR: ui_text("음성 인식")}
```

`OpenMascotAI_Server/Core/hardware/vram_estimate.py`의 모델 없음 메모를 바꾼다(Edit 도구).

바꾸기 전:
```python
            notes.append(ui_text("LLM 모델 미지정 — LLM 탭에서 모델을 고르면 LLM 몫이 계산됩니다"))
```
바꾼 뒤:
```python
            notes.append(ui_text("대화 모델을 고르지 않아 대화 모델 몫은 빼고 계산했습니다"))
```

`OpenMascotAI_Server/Core/hardware/vram_estimate.py`의 mmproj 경로 없음 메모를 바꾼다(Edit 도구) — 스펙 §6-2 "(LLM 탭에서 경로 확인)".

바꾸기 전:
```python
                notes.append(ui_text("mmproj 경로 없음 — 기동 시 실패합니다(LLM 탭에서 경로 확인)"))
```
바꾼 뒤:
```python
                notes.append(ui_text("대화 모델의 그림 이해용 파일이 지정한 곳에 없어 서버가 켜지지 않습니다 — 대화 모델 "
                                     "탭에서 모델을 다시 고르세요"))
```

`OpenMascotAI_Server/Core/hardware/vram_estimate.py`의 헤더를 못 읽은 메모를 바꾼다(Edit 도구).

바꾸기 전:
```python
                notes.append(ui_text("GGUF 헤더를 읽지 못해 KV 캐시를 뺀 값입니다"))
```
바꾼 뒤:
```python
                notes.append(ui_text("모델 파일 정보를 읽지 못해 대화 내용을 담는 메모리는 빼고 계산했습니다"))
```

`OpenMascotAI_Server/Core/hardware/vram_estimate.py`의 자동 배정 메모를 바꾼다(Edit 도구).

바꾸기 전:
```python
        notes.append(ui_text("자동 배정 항목({0})은 첫 GPU에 올라간다고 가정했습니다", ui_join("·", auto)))
```
바꾼 뒤:
```python
        notes.append(ui_text("자동으로 정해지는 부품({0})은 첫 번째 그래픽카드에 올라간다고 보고 계산했습니다",
                             ui_join("·", [_ROLE_NAMES.get(role, role) for role in auto])))
```

`OpenMascotAI_Server/Core/hardware/vram_estimate.py`의 균등 분할 메모를 바꾼다(Edit 도구).

바꾸기 전:
```python
        notes.append(ui_text("LLM GPU 지정 없음/목록에 없음 — 모든 GPU 균등 분할로 가정했습니다"))
```
바꾼 뒤:
```python
        notes.append(ui_text("대화 모델에 쓸 그래픽카드를 정하지 않아(또는 목록에 없어) 모든 그래픽카드에 고르게 나눠 "
                             "계산했습니다"))
```

- [ ] **Step 4: 번역 표 채우기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`
Expected: `web: +8 −5 → …개`(부품 이름 `감정 분석`·`목소리`·`음성 인식`도 새 키다)

스크래치 폴더에 `fill_3b_t7.json`을 아래 내용으로 만든다(Write 도구).

```json
{
  "감정 분석": "Emotion analysis",
  "대화 모델에 쓸 그래픽카드를 정하지 않아(또는 목록에 없어) 모든 그래픽카드에 고르게 나눠 계산했습니다": "No graphics card is chosen for the chat model (or it isn't in the list), so it was estimated as split evenly across all graphics cards",
  "대화 모델을 고르지 않아 대화 모델 몫은 빼고 계산했습니다": "No chat model is chosen, so the chat model's share was left out",
  "대화 모델의 그림 이해용 파일이 지정한 곳에 없어 서버가 켜지지 않습니다 — 대화 모델 탭에서 모델을 다시 고르세요": "The chat model's image-understanding file isn't where it was set, so the server won't start - choose the model again on the Chat model tab",
  "모델 파일 정보를 읽지 못해 대화 내용을 담는 메모리는 빼고 계산했습니다": "Couldn't read the model file details, so the memory that holds the conversation was left out",
  "목소리": "Voice",
  "음성 인식": "Speech recognition",
  "자동으로 정해지는 부품({0})은 첫 번째 그래픽카드에 올라간다고 보고 계산했습니다": "Parts placed automatically ({0}) were estimated on the first graphics card"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <fill_3b_t7.json 경로>`
Expected: `web: 8개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 5: 테스트·게이트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/hardware/test_vram_estimate.py tests/manager/test_routes_vram.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `49 passed, 1 skipped`
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/hardware/vram_estimate.py OpenMascotAI_Server/tests/hardware/test_vram_estimate.py OpenMascotAI_Server/tests/manager/test_routes_vram.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(hardware): 그래픽카드 메모리 예상 메모 다섯 가지를 쉬운 말로(LLM·GPU·KV·mmproj·옛 탭 이름 제거), 부품 이름은 용어 사전대로

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 8: 이 PC의 네트워크 주소(`config.LAN_ADDRESSES`)

**Files:**
- Create: `OpenMascotAI_Server/Core/runtime/lan_addresses.py`
- Create: `OpenMascotAI_Server/tests/runtime/test_lan_addresses.py`
- Modify: `OpenMascotAI_Server/Core/manager/routes/config.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_routes_access.py`

'기기 연결' 탭의 "캐릭터 앱에 넣을 주소"(스펙 §4-4·§8). `GET /api/config`의 `config` 안에 싣는다 — '다른 기기에서 접속' 카드(`remote.js`)가 이미 같은 응답의 `ALLOW_REMOTE`·`SERVER_ACCESS_TOKEN_SET`(읽기 전용 파생 값)을 `applyConfig(config)`로 받으므로 새 배선이 필요 없다. `PUT /api/config`은 다른 읽기 전용 칸처럼 버린다. 새 의존성은 없다(psutil은 이미 `requirements.txt`).

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/runtime/test_lan_addresses.py`를 아래 내용으로 만든다(Write 도구).

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_lan_addresses.py
# 이 PC의 사설 IPv4 목록(스펙 2026-10-13 control-panel-ui §4-4·§8) — psutil 응답을 대역으로 바꿔 거르기·순서·실패를 본다.
# 실제 어댑터·네트워크는 만지지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import socket
from types import SimpleNamespace

import pytest

from Core.runtime import lan_addresses as la


def _addr(address, family=socket.AF_INET):
    return SimpleNamespace(family=family, address=address, netmask=None, broadcast=None, ptp=None)


def _up(isup=True):
    return SimpleNamespace(isup=isup)


class _FakePsutil:
    def __init__(self, addrs, stats):
        self._addrs, self._stats = addrs, stats

    def net_if_addrs(self):
        return self._addrs

    def net_if_stats(self):
        return self._stats


@pytest.fixture
def fake(monkeypatch):
    """psutil·기본 경로를 대역으로 — install(어댑터 → 주소 목록, 상태, 기본 경로 주소)."""
    def install(addrs, stats=None, primary=None):
        stats = stats if stats is not None else {name: _up() for name in addrs}
        monkeypatch.setattr(la, "psutil", _FakePsutil(addrs, stats))
        monkeypatch.setattr(la, "primary_address", lambda: primary)
    return install


def test_keeps_private_ipv4_of_real_adapters_and_puts_the_primary_first(fake):
    fake({
        "Wi-Fi": [_addr("192.168.0.10"), _addr("fe80::1", socket.AF_INET6)],
        "Ethernet": [_addr("10.0.0.5")],
        "vEthernet (WSL)": [_addr("172.20.0.1")],
        "VMware Network Adapter VMnet8": [_addr("192.168.80.1")],
        "Loopback Pseudo-Interface 1": [_addr("127.0.0.1")],
        "Bluetooth Network Connection": [_addr("169.254.3.4")],
        "Public": [_addr("8.8.8.8")],
    }, primary="10.0.0.5")
    assert la.private_ipv4_addresses() == [
        {"address": "10.0.0.5", "interface": "Ethernet", "primary": True},
        {"address": "192.168.0.10", "interface": "Wi-Fi", "primary": False},
    ]


def test_skips_adapters_that_are_down_and_duplicate_addresses(fake):
    fake({"Wi-Fi": [_addr("192.168.0.10")], "Ethernet 2": [_addr("192.168.0.11")], "Other": [_addr("192.168.0.10")]},
         stats={"Wi-Fi": _up(), "Ethernet 2": _up(False), "Other": _up()})
    assert la.private_ipv4_addresses() == [{"address": "192.168.0.10", "interface": "Wi-Fi", "primary": False}]


def test_empty_when_psutil_is_missing_or_fails(monkeypatch):
    monkeypatch.setattr(la, "psutil", None)
    assert la.private_ipv4_addresses() == []

    class Broken:
        def net_if_addrs(self):
            raise OSError("boom")
    monkeypatch.setattr(la, "psutil", Broken())
    assert la.private_ipv4_addresses() == []


@pytest.mark.parametrize("address,private", [
    ("10.1.2.3", True), ("172.16.0.1", True), ("172.31.255.255", True), ("172.32.0.1", False), ("192.168.1.1", True),
    ("169.254.1.1", False), ("127.0.0.1", False), ("100.64.0.1", False), ("8.8.8.8", False), ("fe80::1", False),
    ("not-an-ip", False),
])
def test_private_range_check(address, private):
    assert la.is_private_ipv4(address) is private


@pytest.mark.parametrize("name,virtual", [
    ("vEthernet (Default Switch)", True), ("VirtualBox Host-Only Network", True), ("docker0", True), ("br-1a2b", True),
    ("Wi-Fi", False), ("이더넷", False), ("eth0", False),
])
def test_virtual_adapter_names(name, virtual):
    assert la.is_virtual(name) is virtual


def test_primary_address_is_none_without_a_route(monkeypatch):
    class NoRoute:
        def __init__(self, *args):
            pass

        def __enter__(self):
            return self

        def __exit__(self, *args):
            return False

        def connect(self, target):
            raise OSError("Network is unreachable")
    monkeypatch.setattr(la.socket, "socket", NoRoute)
    assert la.primary_address() is None
```

`OpenMascotAI_Server/tests/manager/test_routes_access.py` 끝에 덧붙인다(Edit 도구).

바꾸기 전:
```python
    assert secrets.access_token_status() == (False, None)
    assert server_config.API.MODEL == before
```
바꾼 뒤:
```python
    assert secrets.access_token_status() == (False, None)
    assert server_config.API.MODEL == before


def test_config_lists_this_pcs_private_addresses_read_only(tmp_path, monkeypatch):
    """GET /api/config의 config.LAN_ADDRESSES — 이 PC의 사설 IPv4('기기 연결'의 넣을 주소, 스펙 2026-10-13 control-panel-ui §8).
    GET 응답을 그대로 PUT에 돌려보내도 설정으로 저장하지 않고 버린다."""
    from Core.runtime import lan_addresses
    rows = [{"address": "192.168.0.10", "interface": "Wi-Fi", "primary": True}]
    monkeypatch.setattr(lan_addresses, "private_ipv4_addresses", lambda: [dict(r) for r in rows])
    c = make_client(tmp_path, monkeypatch)
    full = c.get("/api/config").json()["config"]
    assert full["LAN_ADDRESSES"] == rows
    r = c.put("/api/config", json=full)
    assert r.status_code == 200 and "LAN_ADDRESSES" not in r.json()["changed_keys"]
    assert "LAN_ADDRESSES" not in server_config.snapshot()
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/runtime/test_lan_addresses.py tests/manager/test_routes_access.py -q -p no:cacheprovider`
Expected: FAIL — 수집 오류로 멈춘다 — `ImportError: cannot import name 'lan_addresses' from 'Core.runtime'`(`1 error`). `tests/manager/test_routes_access.py`만 돌리면 `1 failed, 24 passed`(새 접속 테스트)

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/runtime/lan_addresses.py`를 아래 내용으로 만든다(Write 도구).

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/lan_addresses.py
# 이 PC의 사설 IPv4 주소 목록 — 관리 패널 '기기 연결'의 "캐릭터 앱에 넣을 주소"(스펙 2026-10-13 control-panel-ui §4-4·§8).
# 사설 범위(10/8·172.16/12·192.168/16)만 고르고, 꺼진 어댑터와 이름으로 알 수 있는 가상 어댑터(Hyper-V·WSL 스위치,
# VMware·VirtualBox 호스트 전용망, Docker·libvirt 브리지)는 뺀다 — 다른 기기가 닿지 못하는 주소다. 이 PC가 밖으로 나갈 때
# 쓰는 주소(기본 경로)를 맨 앞에 primary로 둔다 — UDP 소켓을 connect만 해서 운영체제 경로표에 묻는다(패킷은 나가지 않는다).
# psutil이 없거나 조회가 실패하면 빈 목록이다(예외 없음 — 설정 조회를 깨지 않는다). 새 의존성 없음(psutil은 이미 requirements).
# 부르는 곳: Core/manager/routes/config.py(GET /api/config의 config.LAN_ADDRESSES).
# EN: Private IPv4 addresses of this PC for the control panel's "address to enter in the character app" — RFC 1918
#     only, skipping down adapters and virtual ones recognisable by name, with the default-route address first
#     (primary). Never raises; an empty list when psutil is missing or the lookup fails.
# ──────────────────────────────────────────────────────────────────────────────
import ipaddress
import socket

try:
    import psutil
except Exception:      # 없음·반쯤 깔린 패키지 — process_utils와 같은 규칙으로 "못 찾음"으로 낮춘다
    psutil = None

# 가상 어댑터 이름 조각(소문자 비교) — Hyper-V·WSL 가상 스위치(vEthernet …), VMware·VirtualBox 호스트 전용망, Docker·libvirt
# 브리지(br-…·virbr…·veth…), 루프백 장치.
VIRTUAL_NAME_PARTS = ("vethernet", "hyper-v", "wsl", "vmware", "vmnet", "virtualbox", "vbox", "docker", "loopback",
                      "virbr", "veth", "br-")
_PRIVATE_NETS = tuple(ipaddress.ip_network(n) for n in ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16"))
# 기본 경로 조회용 목적지 — 문서용 주소(RFC 5737). UDP connect는 경로만 고르고 아무것도 보내지 않는다.
_PROBE_TARGET = ("192.0.2.1", 9)


def is_virtual(name: str) -> bool:
    """어댑터 이름이 가상 어댑터 모양인가(VIRTUAL_NAME_PARTS 중 하나가 들어 있다)."""
    low = str(name or "").lower()
    return any(part in low for part in VIRTUAL_NAME_PARTS)


def is_private_ipv4(address: str) -> bool:
    """사설 IPv4(10/8·172.16/12·192.168/16)인가 — 루프백·링크 로컬(169.254)·공인·IPv6·주소가 아닌 글은 아니다."""
    try:
        ip = ipaddress.IPv4Address(str(address))
    except ValueError:
        return False
    return any(ip in net for net in _PRIVATE_NETS)


def primary_address():
    """이 PC가 밖으로 나갈 때 쓰는 IPv4(기본 경로) — 경로가 없으면(오프라인) None."""
    try:
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
            sock.connect(_PROBE_TARGET)
            return sock.getsockname()[0]
    except OSError:
        return None


def private_ipv4_addresses() -> list:
    """[{"address", "interface", "primary"}] — 켜진 실제 어댑터의 사설 IPv4. primary(기본 경로 주소)가 맨 앞, 나머지는
    운영체제가 준 어댑터 순서. 같은 주소는 한 번만."""
    if psutil is None:
        return []
    try:
        addrs = psutil.net_if_addrs()
        stats = psutil.net_if_stats()
    except Exception:       # psutil.Error·OSError 등 — 목록이 없을 뿐 설정 조회는 계속된다
        return []
    primary = primary_address()
    found, seen = [], set()
    for name, entries in addrs.items():
        stat = stats.get(name)
        if (stat is not None and not stat.isup) or is_virtual(name):
            continue
        for entry in entries:
            address = getattr(entry, "address", "")
            if entry.family != socket.AF_INET or address in seen or not is_private_ipv4(address):
                continue
            seen.add(address)
            found.append({"address": address, "interface": str(name), "primary": address == primary})
    found.sort(key=lambda item: not item["primary"])     # 안정 정렬 — primary만 앞으로
    return found
```

`OpenMascotAI_Server/Core/manager/routes/config.py`의 import에 새 모듈을 더한다(Edit 도구).

바꾸기 전:
```python
from Core.manager.context import ManagerContext
from Core.runtime.ui_text import exc_text, ui_fields, ui_msgs, ui_value
```
바꾼 뒤:
```python
from Core.manager.context import ManagerContext
from Core.runtime import lan_addresses
from Core.runtime.ui_text import exc_text, ui_fields, ui_msgs, ui_value
```

`OpenMascotAI_Server/Core/manager/routes/config.py`의 `GET /api/config`에 주소 목록을 싣는다(Edit 도구).

바꾸기 전:
```python
        data["SERVER_ACCESS_TOKEN_SET"] = bool(secrets.access_token_status()[0])
        data["SERVER_ACCESS_TOKEN_HINT"] = secrets.access_token_hint()
        current = await asyncio.to_thread(gpu_info.get_all_vram_info)
```
바꾼 뒤:
```python
        data["SERVER_ACCESS_TOKEN_SET"] = bool(secrets.access_token_status()[0])
        data["SERVER_ACCESS_TOKEN_HINT"] = secrets.access_token_hint()
        # 이 PC의 사설 IPv4 — '기기 연결'의 "캐릭터 앱에 넣을 주소"(스펙 2026-10-13 control-panel-ui §8, 읽기 전용 — PUT은 버린다)
        data["LAN_ADDRESSES"] = await asyncio.to_thread(lan_addresses.private_ipv4_addresses)
        current = await asyncio.to_thread(gpu_info.get_all_vram_info)
```

`OpenMascotAI_Server/Core/manager/routes/config.py`의 `PUT /api/config`이 주소 목록을 버리게 한다(Edit 도구).

바꾸기 전:
```python
        data.pop("SERVER_ACCESS_TOKEN_SET", None)
        data.pop("SERVER_ACCESS_TOKEN_HINT", None)
```
바꾼 뒤:
```python
        data.pop("SERVER_ACCESS_TOKEN_SET", None)
        data.pop("SERVER_ACCESS_TOKEN_HINT", None)
        data.pop("LAN_ADDRESSES", None)          # GET이 실은 읽기 전용 주소 목록(스펙 2026-10-13 §8) — 설정이 아니다
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/runtime/test_lan_addresses.py tests/manager/test_routes_access.py tests/manager/test_config_restart_keys.py -q -p no:cacheprovider`
Expected: PASS — `68 passed`
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`(새 모듈에는 한국어 화면 문구가 없다)

이 PC에서 실제 값 확인(정보용 — 주소는 보고하지 않아도 된다):
Run(`OpenMascotAI_Server` 폴더에서): `$PY -c "from Core.runtime import lan_addresses; print(lan_addresses.private_ipv4_addresses())"`
Expected: 사설 IPv4 목록(가상 어댑터 `vEthernet …` 주소는 없고, 기본 경로 주소가 `primary: True`로 맨 앞)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/runtime/lan_addresses.py OpenMascotAI_Server/tests/runtime/test_lan_addresses.py OpenMascotAI_Server/Core/manager/routes/config.py OpenMascotAI_Server/tests/manager/test_routes_access.py
git commit -m "feat(manager): GET /api/config에 이 PC의 사설 IPv4 목록(config.LAN_ADDRESSES — 가상 어댑터 제외, 기본 경로 주소 먼저), PUT은 버림

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 9: 서버 설정 기본값(`defaults`·`defaults_ignore`)

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/config_service.py`
- Modify: `OpenMascotAI_Server/Core/manager/routes/config.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_config_service.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_config_restart_keys.py`

숨긴 값 알림(스펙 §7 — "고급 설정에서 바꾼 값이 N개 있습니다")의 기본값. 출처는 `Core/db/sql_schema.py`의 `serverSettings` DDL DEFAULT — '서버 설정 처음으로'(`DatabaseManager.reset_settings`: 행을 지우고 `(id)`만 다시 넣는다)가 만드는 값과 같다. 값의 형은 켜기·끄기 칸은 `bool`, JSON 칸은 객체·목록, 나머지는 SQLite가 주는 값 그대로(`INTEGER`→정수, `REAL`→실수, `TEXT`→글자)다 — 스냅샷의 숫자 칸은 저장 경로에 따라 글자(`"0.8"`)일 수도 있어 형을 억지로 맞추지 않고, 웹이 저장 판정(`_same_setting`)처럼 숫자를 수로 비교한다. `config` 밖 최상위에 싣는다(`panel_only_keys`와 같은 자리 — 설정 칸이 아니라 웹 판정용 표라서). 그래픽카드 구성에 따라 정해지는 키 여섯 개는 `defaults_ignore`로 따로 알려 알림이 비교에서 뺀다.

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_config_service.py` 끝에 덧붙인다(Edit 도구).

바꾸기 전:
```python
    config_service.normalize_numbers(data)
    assert data["CONTEXT"] == 4096 and type(data["CONTEXT"]) is int
    assert data["LLM_TEMPERATURE"] == 0.8 and type(data["LLM_TEMPERATURE"]) is float
    assert data["LLM_TOP_K"] == 40 and type(data["LLM_TOP_K"]) is int
    assert data["CPU_THREADS"] == "abc" and data["LOCATION"] == "C:/m"
```
바꾼 뒤:
```python
    config_service.normalize_numbers(data)
    assert data["CONTEXT"] == 4096 and type(data["CONTEXT"]) is int
    assert data["LLM_TEMPERATURE"] == 0.8 and type(data["LLM_TEMPERATURE"]) is float
    assert data["LLM_TOP_K"] == 40 and type(data["LLM_TOP_K"]) is int
    assert data["CPU_THREADS"] == "abc" and data["LOCATION"] == "C:/m"


# ── 서버 설정 기본값(스펙 2026-10-13 control-panel-ui §7 숨긴 값 알림) ─────────────────────
def test_setting_defaults_match_a_fresh_reset_row():
    """기본값은 '서버 설정 처음으로'가 만드는 DDL 기본값 — 켜기·끄기 칸은 bool, JSON 칸은 객체·목록, 나머지는 SQLite 값
    그대로(int·float·str). DDL 기본값이 없는 캐릭터 이름·컨셉(비면 코드 기본값)만 빠진다."""
    import Core.runtime.server_config as server_config
    d = config_service.setting_defaults()
    assert set(config_service.SETTING_APPLY) - set(d) == {"CHARACTER_NAME", "CHARACTER_CONCEPT"}
    assert set(d) <= set(config_service.SETTING_APPLY)
    assert d["CONTEXT"] == 13312 and d["CPU_THREADS"] == 1 and d["LLM_TEMPERATURE"] == 0.8
    assert d["SPLIT_MODE"] == "layer" and d["BACKEND"] == "auto" and d["MAIN_SERVER_HOST"] == "127.0.0.1"
    assert d["MEMORY_ENABLE"] is True and d["MTP_ENABLED"] is False and d["ASR_ENABLED"] is False
    assert d["TTS_REF_AUDIO_OVERRIDES"] == {} and d["CHARACTER_PROFILE"] == {} and d["GPU_DEVICES"] == []
    snap = server_config.snapshot()
    for key, value in d.items():
        if isinstance(snap[key], (bool, dict, list)):
            assert type(value) is type(snap[key]), key
        else:
            assert type(value) in (int, float, str), key


def test_defaults_ignore_lists_the_graphics_card_keys():
    """그래픽카드 구성에 따라 정해지는 키 — 숨긴 값 알림이 비교에서 뺀다(웹이 [설정 적용]마다 이 PC의 카드 목록에서 다시 만든다)."""
    assert set(config_service.DEFAULTS_IGNORE) == {"GPU_DEVICES", "GPU_INDEX", "GPU_SPLIT", "TTS_GPU_INDEX",
                                                   "FILTER_GPU_INDEX", "ASR_GPU_INDEX"}
    assert set(config_service.DEFAULTS_IGNORE) <= set(config_service.SETTING_APPLY)
```

`OpenMascotAI_Server/tests/manager/test_config_restart_keys.py`의 관리 전용 키 응답 테스트 뒤에 덧붙인다(Edit 도구).

바꾸기 전:
```python
    assert body["panel_only_keys"] == sorted(config_service.PANEL_ONLY_KEYS)
    assert "panel_only_keys" not in body["config"]
```
바꾼 뒤:
```python
    assert body["panel_only_keys"] == sorted(config_service.PANEL_ONLY_KEYS)
    assert "panel_only_keys" not in body["config"]


def test_get_config_carries_setting_defaults_and_the_keys_to_ignore(tmp_path, monkeypatch):
    """숨긴 값 알림(스펙 2026-10-13 control-panel-ui §7)용 읽기 전용 표 — config 밖 최상위의 defaults·defaults_ignore."""
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/config").json()
    assert body["defaults"] == config_service.setting_defaults()
    assert body["defaults_ignore"] == list(config_service.DEFAULTS_IGNORE)
    assert "defaults" not in body["config"] and "defaults_ignore" not in body["config"]
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_config_service.py tests/manager/test_config_restart_keys.py -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 97 passed` — `AttributeError: module 'Core.manager.config_service' has no attribute 'setting_defaults'`·`... 'DEFAULTS_IGNORE'`, 응답 테스트는 `KeyError: 'defaults'`

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/manager/config_service.py`의 import에 `sqlite3`을 더한다(Edit 도구).

바꾸기 전:
```python
import re
import wave
```
바꾼 뒤:
```python
import re
import sqlite3
import wave
```

`OpenMascotAI_Server/Core/manager/config_service.py`에 기본값 절을 더한다(Edit 도구) — 자비스 절 바로 앞.

바꾸기 전:
```python
# ── 자비스 컨텍스트 하한 (웹 LLM 탭 경고, 보고서 U7) ───────────────────────────
```
바꾼 뒤:
```python
# ── 서버 설정 기본값(스펙 2026-10-13 control-panel-ui §7 숨긴 값 알림) ─────────────────────────────
# 출처는 서버 설정 스키마(Core/db/sql_schema.EXPECTED_SCHEMA의 serverSettings DDL DEFAULT) — '서버 설정 처음으로'
# (DatabaseManager.reset_settings: 행을 지우고 (id)만 다시 넣는다)가 만드는 값과 같다. GET /api/config가 읽기 전용으로 싣는다.
# 그래픽카드 구성에 따라 정해지는 키(DEFAULTS_IGNORE)는 기본값과 비교해도 뜻이 없다 — 웹은 [설정 적용] 때마다 이 PC의 카드
# 목록에서 이 값들을 다시 만들어 저장하므로(웹 tabs/llm/gpu.js collectGpuSettings·tabs/ttsfilter/aux_gpu.js collectAuxGpu)
# 그대로 비교하면 늘 '바뀐 값'으로 보인다.
DEFAULTS_IGNORE = ("GPU_DEVICES", "GPU_INDEX", "GPU_SPLIT", "TTS_GPU_INDEX", "FILTER_GPU_INDEX", "ASR_GPU_INDEX")


def setting_defaults() -> dict:
    """설정 키 → 기본값. 빈 메모리 DB에 serverSettings 표를 DDL 그대로 만들고 (id)만 넣어 DDL DEFAULT를 읽는다
    (reset_settings와 같은 원리). DDL 기본값이 없는 칸(캐릭터 이름·컨셉 — 비면 코드 기본값을 쓴다)은 싣지 않는다. 켜기·끄기 칸은
    bool, JSON 칸은 객체·목록, 나머지는 SQLite 값 그대로(INTEGER는 int, REAL은 float, TEXT는 str). 웹은 저장 판정(_same_setting)과
    같이 숫자를 수로 비교해야 한다 — 샘플링 값은 "0.8" 글자로 저장돼 있을 수 있다."""
    from Core.db.sql_schema import EXPECTED_SCHEMA   # 함수 안 import — db_service와 같은 규칙(관리 앱 기동 경로를 가볍게)
    columns = EXPECTED_SCHEMA["serverSettings"]["columns"]
    conn = sqlite3.connect(":memory:")
    try:
        conn.row_factory = sqlite3.Row
        conn.execute("CREATE TABLE serverSettings (" + ", ".join(f"{name} {ddl}" for name, ddl in columns.items()) + ")")
        conn.execute("INSERT INTO serverSettings (id) VALUES (1)")
        row = conn.execute("SELECT * FROM serverSettings WHERE id = 1").fetchone()
    finally:
        conn.close()
    current = server_config.snapshot()
    out = {}
    for column in row.keys():
        key = server_config.DB_TO_APPLY.get(column)
        if key is None or key not in SETTING_APPLY or row[column] is None:
            continue
        out[key] = _default_value(current.get(key), row[column])
    return out


def _default_value(sample, raw):
    """DDL 기본값(raw — SQLite가 준 int·float·str)을 화면 판정용 값으로. 형은 지금 스냅샷 값(sample)에서 늘 같은 것만 본다 —
    켜기·끄기 칸(_as_flag라 늘 bool)과 JSON 칸(늘 dict·list). 나머지는 그대로."""
    if isinstance(sample, bool):
        return bool(int(raw))
    if isinstance(sample, (dict, list)):
        try:
            value = json.loads(raw) if str(raw).strip() else type(sample)()
        except ValueError:
            value = type(sample)()
        return value if isinstance(value, type(sample)) else type(sample)()
    return raw


# ── 자비스 컨텍스트 하한 (웹 LLM 탭 경고, 보고서 U7) ───────────────────────────
```

`OpenMascotAI_Server/Core/manager/routes/config.py`의 `GET /api/config` 설명을 바꾼다(Edit 도구).

바꾸기 전:
```python
        반환: {"config": 스냅샷(API_KEY_SET·API_KEY_HINT 포함), "gpu_valid": bool, "panel_only_keys": [키…]}.
```
바꾼 뒤:
```python
        반환: {"config": 스냅샷(API_KEY_SET·API_KEY_HINT·LAN_ADDRESSES 포함), "gpu_valid": bool, "panel_only_keys": [키…],
        "defaults": {키: 기본값}, "defaults_ignore": [키…]}. defaults·defaults_ignore는 숨긴 값 알림용(스펙 2026-10-13 §7).
```

`OpenMascotAI_Server/Core/manager/routes/config.py`의 `GET /api/config` 응답에 기본값을 싣는다(Edit 도구).

바꾸기 전:
```python
                "panel_only_keys": sorted(config_service.PANEL_ONLY_KEYS)}
```
바꾼 뒤:
```python
                "panel_only_keys": sorted(config_service.PANEL_ONLY_KEYS),
                # 서버 설정 기본값과 비교에서 뺄 키 — 숨긴 값 알림(스펙 2026-10-13 control-panel-ui §7, 읽기 전용)
                "defaults": await asyncio.to_thread(config_service.setting_defaults),
                "defaults_ignore": list(config_service.DEFAULTS_IGNORE)}
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_config_service.py tests/manager/test_config_restart_keys.py tests/manager/test_routes_access.py -q -p no:cacheprovider`
Expected: PASS — `125 passed`
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/config_service.py OpenMascotAI_Server/Core/manager/routes/config.py OpenMascotAI_Server/tests/manager/test_config_service.py OpenMascotAI_Server/tests/manager/test_config_restart_keys.py
git commit -m "feat(manager): GET /api/config에 서버 설정 기본값(defaults — '서버 설정 처음으로'와 같은 DDL 값)과 비교에서 뺄 그래픽카드 키(defaults_ignore)

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 10: 남은 옛 탭 이름 — 대화 엔진 준비·API 키·미리 듣기·점검 로그

**Files:**
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`
- Modify: `OpenMascotAI_Server/tests/llamacpp/test_llamacpp_backend_select.py`
- Modify: `OpenMascotAI_Server/tests/llamacpp/test_llamacpp_binaries.py`
- Modify: `OpenMascotAI_Server/tests/llm/test_llm_handler_api_mode.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_supervisor_api_mode.py`
- Modify: `OpenMascotAI_Server/Core/LlamaCpp/backend_select.py`
- Modify: `OpenMascotAI_Server/Core/LlamaCpp/binaries.py`
- Modify: `OpenMascotAI_Server/Core/runtime/essential_check.py`
- Modify: `OpenMascotAI_Server/Core/manager/startup_checks.py`
- Modify: `OpenMascotAI_Server/Core/llm/client.py`
- Modify: `OpenMascotAI_Server/Core/llm/providers/anthropic_native.py`
- Modify: `OpenMascotAI_Server/Core/llm/providers/oneshot.py`
- Modify: `OpenMascotAI_Server/Core/llm/providers/openai_compat.py`
- Modify: `OpenMascotAI_Server/Core/llm/providers/openai_responses.py`
- Modify: `OpenMascotAI_Server/Core/manager/supervisor_launch.py`
- Modify: `OpenMascotAI_Server/Core/manager/routes/downloads.py`
- Modify: `OpenMascotAI_Server/Core/manager/routes/tts.py`
- Modify: `OpenMascotAI_Server/Core/speech/speaker.py`
- Modify: `OpenMascotAI_Server/Core/speech/tts_launcher.py`
- Modify: `OpenMascotAI_Server/Core/speech/tts_speed.py`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (번역 도구가 고친다)

앞 Task들이 고친 파일 밖에도 2단계에서 이름이 바뀐 탭을 가리키는 서버 문구가 남아 있다. 스펙 §6-2의 "필수 파일 탭"이 대화 엔진 준비 실패 사유(`binaries.py` — ① 계획 진단의 '▸ 자세히'와 대화 모델 탭 실행 백엔드 줄에 보인다)와 필수 파일 점검 로그(`essential_check.py`)에 있고, 같은 길의 `backend_select.py`·외부 서비스 API 키 안내(대화 모델 탭·홈의 상태 줄)·목소리 미리 듣기 거부·다운로드·TTS 로그(기록·진단 탭)가 "라이브러리 탭"·"LLM 탭"·"모니터링 탭"을 쓴다. 뜻은 그대로 두고 탭 이름만 바꾼다: 라이브러리 탭 → 다운로드 탭, 필수 파일 탭 → 다운로드 탭 → 필수 파일, LLM 탭 → 대화 모델 탭, 모니터링 탭 → 홈. "다운로드 탭에서 … 다시 다운로드하세요"처럼 겹치는 곳은 "받으세요"로 쓴다. 회귀 게이트(`test_server_strings_do_not_name_old_screens`)는 `Core`·`openmascotai.py`의 문자열 리터럴(f-문자열 조각 포함, 독스트링·주석 제외)을 `ast`로 모아 옛 이름을 찾는다. 주석·독스트링의 옛 이름은 동작과 무관해 그대로 둔다(`startup_checks.py` 머리 주석의 "시작하기 카드"만 Task 11의 확인 grep에 걸려 고친다).

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`의 머리 설명에 새 검사를 적는다(Edit 도구).

바꾸기 전:
```python
# 쓰는 단일 파일이라 경로로 바로 불러올 수 있다. 서버 전체 pytest에 들어가 문구를 고칠 때마다 함께 돈다.
```
바꾼 뒤:
```python
# 쓰는 단일 파일이라 경로로 바로 불러올 수 있다. 서버 전체 pytest에 들어가 문구를 고칠 때마다 함께 돈다.
# 옛 탭 이름 검사(test_server_strings_do_not_name_old_screens)는 기본 화면에 한정하지 않고 Core·openmascotai.py의 문자열
# 리터럴 전부(화면·예외·로그 — 로그도 기록·진단 탭에 보인다)를 ast로 본다. 독스트링·주석은 뺀다.
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`의 import에 `ast`를 더한다(Edit 도구).

바꾸기 전:
```python
import importlib.util
import json
```
바꾼 뒤:
```python
import ast
import importlib.util
import json
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` 끝에 덧붙인다(Edit 도구).

바꾸기 전:
```python
        problems += [p for k in sorted(only & keys) for p in _check(rel, k)]
    assert not problems, "\n".join(problems)
```
바꾼 뒤:
```python
        problems += [p for k in sorted(only & keys) for p in _check(rel, k)]
    assert not problems, "\n".join(problems)


# ── 옛 탭 이름(스펙 2026-10-13 control-panel-ui §2·§6-2) — 2단계에서 이름이 바뀐 탭을 서버 문구가 가리키지 않는다 ─────────
# 새 이름: 라이브러리 탭 → 다운로드 탭(필수 파일), LLM 탭 → 대화 모델 탭, 모니터링 탭 → 홈, TTS 탭 → 목소리·듣기 탭,
# 시작하기 카드 → 홈의 '처음 설정'.
OLD_SCREEN_NAMES = ("라이브러리 탭", "필수 파일 탭", "LLM 탭", "모니터링 탭", "TTS 탭", "시작하기 카드")


def _string_literals(path: Path) -> list:
    """파이썬 파일의 문자열 리터럴(f-문자열 조각 포함, 독스트링 제외) → [(줄, 값)]."""
    tree = ast.parse(path.read_text(encoding="utf-8"))
    docstrings = set()
    for node in ast.walk(tree):
        if isinstance(node, (ast.Module, ast.ClassDef, ast.FunctionDef, ast.AsyncFunctionDef)) and node.body:
            first = node.body[0]
            if isinstance(first, ast.Expr) and isinstance(first.value, ast.Constant) and isinstance(first.value.value, str):
                docstrings.add(id(first.value))
    return [(n.lineno, n.value) for n in ast.walk(tree)
            if isinstance(n, ast.Constant) and isinstance(n.value, str) and id(n) not in docstrings]


def test_server_strings_do_not_name_old_screens():
    """서버 문구(화면·예외·로그)가 옛 탭 이름을 쓰지 않는다 — 다운로드 탭·대화 모델 탭·홈으로 쓴다."""
    problems = []
    for path in sorted((SERVER_DIR / "Core").rglob("*.py")) + [SERVER_DIR / "openmascotai.py"]:
        for line, text in _string_literals(path):
            problems += [f"{path.relative_to(SERVER_DIR).as_posix()}:{line}: {old!r} — {text[:60]!r}"
                         for old in OLD_SCREEN_NAMES if old in text]
    assert not problems, "\n".join(sorted(problems))
```

`OpenMascotAI_Server/tests/llamacpp/test_llamacpp_backend_select.py`의 Vulkan 다운로드 안내 단언을 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert none.error.i18n["args"][0] == {"tpl": "라이브러리 탭 → 필수 파일에서 llama.cpp (Vulkan)을 다운로드하세요",
```
바꾼 뒤:
```python
    assert none.error.i18n["args"][0] == {"tpl": "다운로드 탭 → 필수 파일에서 llama.cpp (Vulkan)을 받으세요",
```

`OpenMascotAI_Server/tests/llamacpp/test_llamacpp_binaries.py`의 손상 아카이브 테스트(`test_resolve_corrupt_archive_raises_with_recovery_hint`) 단언을 바꾼다(Edit 도구).

바꾸기 전:
```python
    msg = str(excinfo.value)
    assert "b10300" in msg
    assert "다시 다운로드" in msg
```
바꾼 뒤:
```python
    msg = str(excinfo.value)
    assert "b10300" in msg
    assert "다시 받으세요" in msg and "다운로드 탭" in msg
```

`OpenMascotAI_Server/tests/llamacpp/test_llamacpp_binaries.py`의 잘린 tar.gz 테스트(`test_resolve_linux_truncated_targz_raises_recovery_hint`) 단언을 바꾼다(Edit 도구).

바꾸기 전:
```python
        binaries.resolve_server_binary(base, system="Linux", backend=VULKAN)
    assert "다시 다운로드" in str(excinfo.value)
```
바꾼 뒤:
```python
        binaries.resolve_server_binary(base, system="Linux", backend=VULKAN)
    assert "다시 받으세요" in str(excinfo.value)
```

`OpenMascotAI_Server/tests/llamacpp/test_llamacpp_binaries.py`의 손상 아카이브 설치 테스트(`test_install_from_archive_corrupt_keeps_archive_and_old`) 단언을 바꾼다(Edit 도구).

바꾸기 전:
```python
        binaries.install_from_archive(base, corrupt, system="Windows", backend=VULKAN)

    assert "다시 다운로드" in str(excinfo.value)
```
바꾼 뒤:
```python
        binaries.install_from_archive(base, corrupt, system="Windows", backend=VULKAN)

    assert "다시 받으세요" in str(excinfo.value)
```

`OpenMascotAI_Server/tests/llamacpp/test_llamacpp_binaries.py`의 cudart 대기 안내 단언을 바꾼다(Edit 도구).

바꾸기 전:
```python
    assert state.pending_note == "b11312(CUDA 13.4) 본체만 받음, cudart 대기 — 라이브러리 탭에서 다시 받으세요"
```
바꾼 뒤:
```python
    assert state.pending_note == "b11312(CUDA 13.4) 본체만 받음, cudart 대기 — 다운로드 탭에서 다시 받으세요"
```

`OpenMascotAI_Server/tests/llm/test_llm_handler_api_mode.py`의 키 없음 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    with pytest.raises(base.LLMUnauthorized, match="API 키 미설정 — LLM 탭에서 입력하세요"):
```
바꾼 뒤:
```python
    with pytest.raises(base.LLMUnauthorized, match="API 키 미설정 — 대화 모델 탭에서 입력하세요"):
```

`OpenMascotAI_Server/tests/llm/test_llm_handler_api_mode.py`의 키 거부 테스트를 바꾼다(Edit 도구) — 정규식 문자열을 raw(`r"…"`)로 바꿔 지금 나는 `SyntaxWarning: invalid escape sequence` 두 개도 없앤다(정규식 뜻은 같다).

바꾸기 전:
```python
    with pytest.raises(base.LLMUnauthorized, match="llama-server가 내부 API 키를 거부했습니다\(HTTP 401\) — 서버를 재시작하세요"):
        llm_handler._post_checked({"messages": []}, stream=False)
    _api_mode(monkeypatch)
    _patch_post(monkeypatch, [_FakeResp(403)])
    with pytest.raises(base.LLMUnauthorized, match="API 키가 거부되었습니다\(HTTP 403\) — LLM 탭에서 API 키를 확인하세요"):
```
바꾼 뒤:
```python
    with pytest.raises(base.LLMUnauthorized, match=r"llama-server가 내부 API 키를 거부했습니다\(HTTP 401\) — 서버를 재시작하세요"):
        llm_handler._post_checked({"messages": []}, stream=False)
    _api_mode(monkeypatch)
    _patch_post(monkeypatch, [_FakeResp(403)])
    with pytest.raises(base.LLMUnauthorized, match=r"API 키가 거부되었습니다\(HTTP 403\) — 대화 모델 탭에서 API 키를 확인하세요"):
```

`OpenMascotAI_Server/tests/manager/test_supervisor_api_mode.py`의 키 없음 사유 단언을 바꾼다(Edit 도구).

바꾸기 전:
```python
        assert sup.snapshot()["llm_backend"]["reason_i18n"] == {"tpl": "API 키 미설정 — LLM 탭에서 입력하세요", "args": []}
```
바꾼 뒤:
```python
        assert sup.snapshot()["llm_backend"]["reason_i18n"] == {"tpl": "API 키 미설정 — 대화 모델 탭에서 입력하세요", "args": []}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py tests/llamacpp/test_llamacpp_backend_select.py tests/llamacpp/test_llamacpp_binaries.py tests/llm/test_llm_handler_api_mode.py tests/manager/test_supervisor_api_mode.py -q -p no:cacheprovider`
Expected: FAIL — `9 failed, 168 passed` — 새 게이트가 옛 탭 이름 30곳(`Core/LlamaCpp/backend_select.py:110: '라이브러리 탭' — …` 등)을, 바꾼 단언 8개가 옛 문구를 보고 실패

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/LlamaCpp/backend_select.py`의 Vulkan 다운로드 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
                "라이브러리 탭 → 필수 파일에서 llama.cpp (Vulkan)을 다운로드하세요"))
```
바꾼 뒤:
```python
                "다운로드 탭 → 필수 파일에서 llama.cpp (Vulkan)을 받으세요"))
```

`OpenMascotAI_Server/Core/LlamaCpp/backend_select.py`의 CUDA 미설치 안내 둘을 바꾼다(Edit 도구).

바꾸기 전:
```python
                         ui_text("CUDA 바이너리가 설치되지 않았습니다. 라이브러리 탭에서 llama.cpp (CUDA)를 받으세요 ({0})",
                                 detail) if detail else
                         ui_text("CUDA 바이너리가 설치되지 않았습니다. 라이브러리 탭에서 llama.cpp (CUDA)를 받으세요"))
```
바꾼 뒤:
```python
                         ui_text("CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 llama.cpp (CUDA)를 받으세요 ({0})",
                                 detail) if detail else
                         ui_text("CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 llama.cpp (CUDA)를 받으세요"))
```

`OpenMascotAI_Server/Core/LlamaCpp/binaries.py`의 cudart 없음 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
                "라이브러리 탭 → 필수 파일에서 llama.cpp ({0})를 다시 다운로드하세요.", backend.label))
```
바꾼 뒤:
```python
                "다운로드 탭 → 필수 파일에서 llama.cpp ({0})를 다시 받으세요.", backend.label))
```

`OpenMascotAI_Server/Core/LlamaCpp/binaries.py`의 cudart 손상 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
                    "이 파일을 지우고 라이브러리 탭에서 llama.cpp ({0})를 다시 다운로드하세요. ({2})",
```
바꾼 뒤:
```python
                    "이 파일을 지우고 다운로드 탭에서 llama.cpp ({0})를 다시 받으세요. ({2})",
```

`OpenMascotAI_Server/Core/LlamaCpp/binaries.py`의 본체 손상 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
                "필수 파일 탭에서 다시 다운로드하세요. ({3})",
```
바꾼 뒤:
```python
                "다운로드 탭 → 필수 파일에서 다시 받으세요. ({3})",
```

`OpenMascotAI_Server/Core/LlamaCpp/binaries.py`의 llama-server 없음 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
                "필수 파일 탭에서 다시 다운로드하세요.", build, archive_path))
```
바꾼 뒤:
```python
                "다운로드 탭 → 필수 파일에서 다시 받으세요.", build, archive_path))
```

`OpenMascotAI_Server/Core/LlamaCpp/binaries.py`의 런타임 DLL 없음 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
                "라이브러리 탭에서 llama.cpp ({0})를 다시 다운로드하세요.",
```
바꾼 뒤:
```python
                "다운로드 탭에서 llama.cpp ({0})를 다시 받으세요.",
```

`OpenMascotAI_Server/Core/LlamaCpp/binaries.py`의 프리빌드 없음 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
            "라이브러리 탭 → 필수 파일에서 llama.cpp ({0})을 다운로드하거나, "
```
바꾼 뒤:
```python
            "다운로드 탭 → 필수 파일에서 llama.cpp ({0})을 받거나, "
```

`OpenMascotAI_Server/Core/LlamaCpp/binaries.py`의 cudart 대기 안내(로그 전용)를 바꾼다(Edit 도구).

바꾸기 전:
```python
                f"라이브러리 탭에서 다시 받으세요")
```
바꾼 뒤:
```python
                f"다운로드 탭에서 다시 받으세요")
```

`OpenMascotAI_Server/Core/LlamaCpp/binaries.py`의 아카이브 없음 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
            "라이브러리 탭 → 필수 파일에서 다시 다운로드하세요.",
```
바꾼 뒤:
```python
            "다운로드 탭 → 필수 파일에서 다시 받으세요.",
```

`OpenMascotAI_Server/Core/runtime/essential_check.py`의 선택 항목 안내(로그 전용)를 바꾼다(Edit 도구).

바꾸기 전:
```python
                               "선택 항목 — 미설치 (NVIDIA면 라이브러리 탭에서 받을 수 있습니다)")
```
바꾼 뒤:
```python
                               "선택 항목 — 미설치 (NVIDIA면 다운로드 탭에서 받을 수 있습니다)")
```

`OpenMascotAI_Server/Core/runtime/essential_check.py`의 GptSoVits 일부만 남음 안내(로그 전용)를 바꾼다(Edit 도구).

바꾸기 전:
```python
        note = "다운로드 산출물 없음 (일부 파일만 남아 있음) — 필수 파일 탭에서 받으세요"
```
바꾼 뒤:
```python
        note = "다운로드 산출물 없음 (일부 파일만 남아 있음) — 다운로드 탭 → 필수 파일에서 받으세요"
```

`OpenMascotAI_Server/Core/manager/startup_checks.py` 머리 주석의 옛 화면 이름을 바꾼다(Edit 도구).

바꾸기 전:
```python
# 필수 파일 점검은 시작하기 카드·자동 시작과 같은 기준(readiness.required_essentials)으로 센다 — API 모드는 그 모드에 필요한
```
바꾼 뒤:
```python
# 필수 파일 점검은 홈의 '처음 설정'·자동 시작과 같은 기준(readiness.required_essentials)으로 센다 — API 모드는 그 모드에 필요한
```

`OpenMascotAI_Server/Core/llm/client.py`의 키 없음 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
        raise LLMUnauthorized("API 키 미설정 — LLM 탭에서 입력하세요")
```
바꾼 뒤:
```python
        raise LLMUnauthorized("API 키 미설정 — 대화 모델 탭에서 입력하세요")
```

`OpenMascotAI_Server/Core/llm/client.py`의 키 거부 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
                raise LLMUnauthorized(f"API 키가 거부되었습니다(HTTP {code}) — LLM 탭에서 API 키를 확인하세요")
```
바꾼 뒤:
```python
                raise LLMUnauthorized(f"API 키가 거부되었습니다(HTTP {code}) — 대화 모델 탭에서 API 키를 확인하세요")
```

`OpenMascotAI_Server/Core/llm/providers/anthropic_native.py`의 키 없음 예외를 바꾼다(Edit 도구).

바꾸기 전:
```python
            raise LLMUnauthorized(ui_text("API 키 미설정 — LLM 탭에서 입력하세요"))
```
바꾼 뒤:
```python
            raise LLMUnauthorized(ui_text("API 키 미설정 — 대화 모델 탭에서 입력하세요"))
```

`OpenMascotAI_Server/Core/llm/providers/anthropic_native.py`의 키 거부·권한 없음 예외를 바꾼다(Edit 도구).

바꾸기 전:
```python
                raise LLMUnauthorized(ui_text("API 키가 거부되었습니다(HTTP {0}) — LLM 탭에서 API 키를 확인하세요", 401)) from e
            except anthropic.PermissionDeniedError as e:
                raise LLMUnauthorized(ui_text("API 키 권한이 없습니다(HTTP {0}) — LLM 탭에서 API 키를 확인하세요", 403)) from e
```
바꾼 뒤:
```python
                raise LLMUnauthorized(ui_text("API 키가 거부되었습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요", 401)) from e
            except anthropic.PermissionDeniedError as e:
                raise LLMUnauthorized(ui_text("API 키 권한이 없습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요", 403)) from e
```

`OpenMascotAI_Server/Core/llm/providers/anthropic_native.py`의 도달성 판정 키 없음 문구를 바꾼다(Edit 도구).

바꾸기 전:
```python
            return {"status": "unauthorized", **ui_fields("detail", "API 키 미설정 — LLM 탭에서 입력하세요")}
```
바꾼 뒤:
```python
            return {"status": "unauthorized", **ui_fields("detail", "API 키 미설정 — 대화 모델 탭에서 입력하세요")}
```

`OpenMascotAI_Server/Core/llm/providers/oneshot.py`의 키 거부 예외를 바꾼다(Edit 도구).

바꾸기 전:
```python
        raise LLMUnauthorized(ui_text("API 키가 거부되었습니다(HTTP {0}) — LLM 탭에서 API 키를 확인하세요", code))
```
바꾼 뒤:
```python
        raise LLMUnauthorized(ui_text("API 키가 거부되었습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요", code))
```

`OpenMascotAI_Server/Core/llm/providers/oneshot.py`의 키 없음 예외를 바꾼다(Edit 도구).

바꾸기 전:
```python
        raise LLMUnauthorized(ui_text("API 키 미설정 — LLM 탭에서 입력하세요"))
```
바꾼 뒤:
```python
        raise LLMUnauthorized(ui_text("API 키 미설정 — 대화 모델 탭에서 입력하세요"))
```

`OpenMascotAI_Server/Core/llm/providers/openai_compat.py`의 도달성 판정 키 없음 문구를 바꾼다(Edit 도구).

바꾸기 전:
```python
            return {"status": "unauthorized", **ui_fields("detail", "API 키 미설정 — LLM 탭에서 입력하세요")}
```
바꾼 뒤:
```python
            return {"status": "unauthorized", **ui_fields("detail", "API 키 미설정 — 대화 모델 탭에서 입력하세요")}
```

`OpenMascotAI_Server/Core/llm/providers/openai_responses.py`의 키 없음 예외를 바꾼다(Edit 도구).

바꾸기 전:
```python
            raise LLMUnauthorized(ui_text("API 키 미설정 — LLM 탭에서 입력하세요"))
```
바꾼 뒤:
```python
            raise LLMUnauthorized(ui_text("API 키 미설정 — 대화 모델 탭에서 입력하세요"))
```

`OpenMascotAI_Server/Core/llm/providers/openai_responses.py`의 키 거부 예외를 바꾼다(Edit 도구).

바꾸기 전:
```python
                raise LLMUnauthorized(ui_text("API 키가 거부되었습니다(HTTP {0}) — LLM 탭에서 API 키를 확인하세요", code))
```
바꾼 뒤:
```python
                raise LLMUnauthorized(ui_text("API 키가 거부되었습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요", code))
```

`OpenMascotAI_Server/Core/manager/supervisor_launch.py`의 API 모드 키 없음 안내를 바꾼다(Edit 도구).

바꾸기 전:
```python
            self._llm_api_hint = ui_text("API 키 미설정 — LLM 탭에서 입력하세요")
```
바꾼 뒤:
```python
            self._llm_api_hint = ui_text("API 키 미설정 — 대화 모델 탭에서 입력하세요")
```

`OpenMascotAI_Server/Core/manager/routes/downloads.py`의 일괄 다운로드 요약 로그를 바꾼다(Edit 도구).

바꾸기 전:
```python
                   f"— 라이브러리 탭에서 [다시 시도]를 누르세요")
```
바꾼 뒤:
```python
                   f"— 다운로드 탭에서 [다시 시도]를 누르세요")
```

`OpenMascotAI_Server/Core/manager/routes/tts.py`의 서버 꺼짐 거부 문구를 바꾼다(Edit 도구).

바꾸기 전:
```python
        return _error(503, "server_off", ui_fields("msg", "서버가 꺼져 있습니다 — 모니터링 탭에서 서버를 시작한 뒤 미리 들어 보세요"))
```
바꾼 뒤:
```python
        return _error(503, "server_off", ui_fields("msg", "서버가 꺼져 있습니다 — 홈에서 [시작]을 누른 뒤 미리 들어 보세요"))
```

`OpenMascotAI_Server/Core/speech/speaker.py`의 화자 모델 미설치 예외를 바꾼다(Edit 도구).

바꾸기 전:
```python
            raise SpeakerModelError("화자 모델 미설치 — 라이브러리 탭에서 다운로드: " + model_path())
```
바꾼 뒤:
```python
            raise SpeakerModelError("화자 모델 미설치 — 다운로드 탭에서 받으세요: " + model_path())
```

`OpenMascotAI_Server/Core/speech/tts_launcher.py`의 api_v2.py 없음 출력을 바꾼다(Edit 도구).

바꾸기 전:
```python
        print(f"❌ TTS 서버 파일(api_v2.py)이 없습니다: {API_V2_PATH} — 라이브러리 탭 → 필수 파일에서 GptSoVits를 받으세요")
```
바꾼 뒤:
```python
        print(f"❌ TTS 서버 파일(api_v2.py)이 없습니다: {API_V2_PATH} — 다운로드 탭 → 필수 파일에서 GptSoVits를 받으세요")
```

`OpenMascotAI_Server/Core/speech/tts_speed.py`의 ffmpeg 없음 경고(로그)를 바꾼다(Edit 도구).

바꾸기 전:
```python
        _warn_once("missing", "⚠️ [말 속도] ffmpeg를 찾지 못해 원래 속도로 재생합니다 — 라이브러리 탭에서 FFmpeg를 받으세요")   # loc-ignore — 로그
```
바꾼 뒤:
```python
        _warn_once("missing", "⚠️ [말 속도] ffmpeg를 찾지 못해 원래 속도로 재생합니다 — 다운로드 탭에서 FFmpeg를 받으세요")   # loc-ignore — 로그
```

- [ ] **Step 4: 번역 표 채우기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`
Expected: `web: +14 −14 → …개`(대화 엔진 준비 사유 10개·API 키 안내 3개·미리 듣기 거부 1개 — 옛 문구 14개는 지운다)

스크래치 폴더에 `fill_3b_t10.json`을 아래 내용으로 만든다(Write 도구). 여러 줄 문구의 `\n`은 JSON 줄바꿈 이스케이프라 그대로 둔다.

```json
{
  "API 키 권한이 없습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요": "API key lacks permission (HTTP {0}) - check your API key in the Chat model tab",
  "API 키 미설정 — 대화 모델 탭에서 입력하세요": "No API key set - enter it in the Chat model tab",
  "API 키가 거부되었습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요": "API key was rejected (HTTP {0}) - check your API key in the Chat model tab",
  "CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 llama.cpp (CUDA)를 받으세요": "CUDA binary isn't installed. Download llama.cpp (CUDA) in the Downloads tab",
  "CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 llama.cpp (CUDA)를 받으세요 ({0})": "CUDA binary isn't installed. Download llama.cpp (CUDA) in the Downloads tab ({0})",
  "llama.cpp {0} 프리빌드가 없습니다: {1}\n다운로드 탭 → 필수 파일에서 llama.cpp ({0})을 받거나, https://github.com/ggml-org/llama.cpp/releases 의 {2} 형식(b10245는 예시 빌드) 아카이브를 Lib/LlamaCpp/ 에 두세요.": "No prebuilt llama.cpp {0} build found: {1}\nDownload llama.cpp ({0}) from the Downloads tab -> Required files, or put a {2}-style archive (b10245 is an example build) from https://github.com/ggml-org/llama.cpp/releases in Lib/LlamaCpp/.",
  "llama.cpp 아카이브({0})에 llama-server가 없습니다: {1}\n다운로드 탭 → 필수 파일에서 다시 받으세요.": "llama.cpp archive ({0}) has no llama-server: {1}\nDownload it again from the Downloads tab -> Required files.",
  "llama.cpp 아카이브({0}, {1})가 손상된 것 같습니다: {2}\n다운로드 탭 → 필수 파일에서 다시 받으세요. ({3})": "llama.cpp archive ({0}, {1}) seems to be damaged: {2}\nDownload it again from the Downloads tab -> Required files. ({3})",
  "llama.cpp 프리빌드 아카이브가 없습니다: {0}\n다운로드 탭 → 필수 파일에서 다시 받으세요.": "No prebuilt llama.cpp archive found: {0}\nDownload it again from the Downloads tab -> Required files.",
  "{0} 런타임 DLL({1})이 없습니다: {2}\n다운로드 탭에서 llama.cpp ({0})를 다시 받으세요.": "{0} runtime DLL ({1}) is missing: {2}\nDownload llama.cpp ({0}) again from the Downloads tab.",
  "{0} 런타임 아카이브(cudart)가 손상된 것 같습니다: {1}\n이 파일을 지우고 다운로드 탭에서 llama.cpp ({0})를 다시 받으세요. ({2})": "{0} runtime archive (cudart) seems to be damaged: {1}\nDelete this file and download llama.cpp ({0}) again from the Downloads tab. ({2})",
  "{0} 런타임 아카이브(cudart)가 없습니다 — 다운로드 탭 → 필수 파일에서 llama.cpp ({0})를 다시 받으세요.": "{0} runtime archive (cudart) is missing - download llama.cpp ({0}) again from the Downloads tab -> Required files.",
  "다운로드 탭 → 필수 파일에서 llama.cpp (Vulkan)을 받으세요": "download llama.cpp (Vulkan) from the Downloads tab -> Required files",
  "서버가 꺼져 있습니다 — 홈에서 [시작]을 누른 뒤 미리 들어 보세요": "The server is off. Press [Start] on Home, then try the preview"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <fill_3b_t10.json 경로>`
Expected: `web: 14개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 5: 테스트·게이트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py tests/llamacpp/test_llamacpp_backend_select.py tests/llamacpp/test_llamacpp_binaries.py tests/llm/test_llm_handler_api_mode.py tests/llm/test_anthropic_native.py tests/llm/test_oneshot.py tests/llm/test_openai_responses.py tests/llm/test_providers_openai_compat.py tests/manager/test_supervisor_api_mode.py tests/manager/test_tts_preview.py tests/manager/test_downloads.py tests/runtime/test_essential_check.py tests/speech/test_speaker.py tests/speech/test_tts_launcher.py tests/server/test_speaker_endpoints.py -q -p no:cacheprovider`
Expected: PASS — `495 passed, 1 skipped`
Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_manager_app.py -q -p no:cacheprovider -k "startup_check"`
Expected: PASS — 실패 0
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/tests/llamacpp/test_llamacpp_backend_select.py OpenMascotAI_Server/tests/llamacpp/test_llamacpp_binaries.py OpenMascotAI_Server/tests/llm/test_llm_handler_api_mode.py OpenMascotAI_Server/tests/manager/test_supervisor_api_mode.py OpenMascotAI_Server/Core/LlamaCpp/backend_select.py OpenMascotAI_Server/Core/LlamaCpp/binaries.py OpenMascotAI_Server/Core/runtime/essential_check.py OpenMascotAI_Server/Core/manager/startup_checks.py OpenMascotAI_Server/Core/llm/client.py OpenMascotAI_Server/Core/llm/providers/anthropic_native.py OpenMascotAI_Server/Core/llm/providers/oneshot.py OpenMascotAI_Server/Core/llm/providers/openai_compat.py OpenMascotAI_Server/Core/llm/providers/openai_responses.py OpenMascotAI_Server/Core/manager/supervisor_launch.py OpenMascotAI_Server/Core/manager/routes/downloads.py OpenMascotAI_Server/Core/manager/routes/tts.py OpenMascotAI_Server/Core/speech/speaker.py OpenMascotAI_Server/Core/speech/tts_launcher.py OpenMascotAI_Server/Core/speech/tts_speed.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "fix(server): 남은 옛 탭 이름을 새 이름으로(라이브러리·필수 파일 탭 → 다운로드 탭, LLM 탭 → 대화 모델 탭, 모니터링 탭 → 홈) + 문자열 리터럴 회귀 게이트

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 11: 전체 확인

**Files:** (코드 변경 없음)

- [ ] **Step 1: 서버 테스트 전체(한 번만)**

다른 무거운 작업이 없을 때 돌린다. 실제 서버가 3545·3982에 떠 있으면 `test_supervisor` 일부가 포트 때문에 실패할 수 있다 — 그때는 서버를 끄고 다시 돌린다.

Run(`OpenMascotAI_Server` 폴더에서, PowerShell): `Measure-Command { & C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest -q -p no:cacheprovider | Tee-Object -Variable out | Out-Host }; $out[-1]`
Expected: PASS — 마지막 줄 `N passed`(실패 0). 걸린 시간(`TotalSeconds`)을 보고에 적는다.

- [ ] **Step 2: 스크립트 게이트**

Run(저장소 루트): `$PY -m pytest scripts/ui scripts/i18n -q -p no:cacheprovider`
Expected: PASS — 실패 0

- [ ] **Step 3: 옛 문구·옛 화면 이름이 남지 않았는지**

Run(저장소 루트): `git grep -n -e "LLM 탭에서 경로 확인" -e "필수 파일 탭" -e "시작하기 카드" -e "위쪽 원시 로그" -e "Asr을 다운로드" -e "모델 파일을 다시 지정" -e "GPU 인덱스 설정" -e "LLM 탭의 모델 경로" -- OpenMascotAI_Server/Core`
Expected: 출력 없음(스펙 §6-2의 옛 문구 — 주석까지 본다)

Run(저장소 루트): `git grep -n "상태: 에러 (" -- OpenMascotAI_Server/Core`
Expected: `OpenMascotAI_Server/Core/manager/lora_merge_service.py` 한 줄만(LoRA 합치기 — 텐서 병렬용 고급 기능이라 이 계획 밖. 다운로드의 같은 문구는 Task 1이 바꿨다)

Run(저장소 루트): `git status --short`
Expected: `?? result.json`(과 커밋하지 않은 계획 문서) 말고는 없다

---

## 이 계획이 하지 않는 것(다음 단계·후속)

- 웹이 새 칸을 그리는 일 — 웹 단계에서 한다: 홈 '문제' 카드(`status.diagnosis` — ① 계획), 다운로드 줄 '▸ 자세히'(`download_progress.tech`), 업데이트 탭 확인 결과 줄을 `ERROR_TEXT` 대신 서버와 같은 원문으로(스펙 §4-8 "아직 올라온 새 버전이 없습니다"·"인터넷에 연결하지 못했습니다" — 서버 `update/service.py` `_FAILURE_TEXT`의 원문을 그대로 쓰면 번역 키가 겹친다), 컨셉 만들기 409 `code: "server_running"`이면 [서버 잠시 멈추기] 바로 가기, 데이터 탭 결과의 `tech`, 데이터 파일 열기 실패 카드의 `db_error_tech`, 연결 확인 `error_code`·`tech`, '처음 설정' `model.tech`, '기기 연결'의 `config.LAN_ADDRESSES`(복사 버튼), 숨긴 값 알림(`defaults`·`defaults_ignore`와 `levels.js`의 고급 키).
- 웹 요청 실패 문구 `METHOD /path → status`(`js/api.js` — `tErr`가 `err.message`로 떨어질 때)와 탭 실패 카드의 원문 예외(`js/main.js` `showTabFailure`·`showBootFailure`) — `api.js`만 고치면 `main.js`(1·2단계가 고치는 중)의 부팅 실패 카드 문구가 함께 바뀌므로 웹 단계에서 한다.
- 이 계획이 손대지 않는 서버 문구 — `Core/manager/routes/vram.py`("추정 실패: {0}: {1}"), `Core/manager/routes/character.py`·`routes/export.py`("DB를 열 수 없어 …"), `Core/manager/lora_merge_service.py`(LoRA 합치기 진행 줄 "상태: 에러 ({0})"·텐서 이름 — 고급 전용), `Core/manager/routes/tts.py`의 TTS 꺼짐 안내("음성 합성(TTS)이 꺼져 있습니다 — …"), 주석·독스트링의 옛 탭 이름(동작과 무관 — 게이트도 보지 않는다).
- 웹 JS·HTML의 옛 탭 이름 문구(`js/tabs/llm.js` "라이브러리 탭에서 llama.cpp (CUDA)를 받으세요…", `js/tabs/llm/model_select.js` `EMPTY_TEXT`, `js/tabs/monitoring.js` 시작하기 단계의 "라이브러리 탭", `js/main.js`·`js/tabs/character/profiles.js` "모니터링 탭에서 [재시작]…", `js/tabs/llm/api_view.js` "그만두려면 모니터링 탭에서 [로컬]…") — 2단계(탭 구성) 또는 그 뒤 웹 단계의 몫이다.
- 설명서(덩어리 3) — 문제 해결 표가 옛 원인 문구를 쓴다.
