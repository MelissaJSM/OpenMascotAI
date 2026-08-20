# 코드 정리·최적화 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 최종 완성된 Lucia 프로그램의 죽은 코드 제거, 대형 파일 분할, 실측 기반 성능 개선 — 동작 변경 없이.

**Architecture:** 위험도 오름차순 4단계(제거→배치 점검→분할→성능). 기존 테스트 전체(기준점에서 실측한 통과 수)를 안전망으로 매 태스크 검증. 분할은 책임 단위로만 하고, 기존 import 경로는 재export로 보존한다.

**Tech Stack:** Python 3.10+/FastAPI/asyncio, 순수 JS(ES modules), pytest, vulture(탐지 도구, 의존성에 추가하지 않음)

**공통 규칙 (모든 태스크에 적용):**

- 리포 루트는 홈 디렉터리다. 작업 디렉터리는 `Documents/GitHub/Lucia_backup`이며 `git add`는 반드시 상대 경로만 사용한다.
- `git commit`·`git status`는 인덱스가 커서 2분을 넘길 수 있다 — 타임아웃 300000ms로 실행하고, 타임아웃 시 `git log --oneline -1`로 실제 커밋 여부를 확인한다.
- 전체 테스트: `python -m pytest -q` (작업 디렉터리에서). 태스크 종료 시 기준점과 같은 통과 수여야 한다 (파일 이동으로 테스트 수가 늘어난 경우 그 사유를 커밋 메시지에 기록).
- 동작 변경 금지: 포트·경로·프로토콜·로직 결과가 달라지는 수정은 하지 않는다.
- `Lib/`, `Models/`, `config.json`, `config_hiyori.json`은 건드리지 않는다.
- GPU 5슬롯 상한(`llm.js`의 `GPU_SLOTS = 5` 등)은 의도된 설계다. 결함으로 취급하지 않는다.

---

### Task 0: 기준점 확보

**Files:**
- Commit: `Core/llm_handler.py`, `Core/server/app.py`, `Core/server/audio_store.py`, `Core/tts_client.py`, `tests/manual_observe_schema_check.py` (기존 수정본 그대로)

- [ ] **Step 1: 수정본 내용 최종 확인**

Run: `git diff -- Core/llm_handler.py Core/server/app.py Core/server/audio_store.py Core/tts_client.py tests/manual_observe_schema_check.py`
Expected: 호스트 바인딩(`FILE_SERVER_HOST`), TTS 포트(9880→4595) 등 소규모 마무리 수정만 존재. 예상 밖 변경이 보이면 중단하고 사용자에게 보고.

- [ ] **Step 2: 커밋**

```bash
git add Core/llm_handler.py Core/server/app.py Core/server/audio_store.py Core/tts_client.py tests/manual_observe_schema_check.py
git commit -m "fix: 파일 서버 호스트 바인딩·TTS 포트 정합 — 정리 작업 전 기준점"
```

- [ ] **Step 3: 전체 테스트로 기준점 실측**

Run: `python -m pytest -q`
Expected: 전부 통과. **통과 수를 기록**한다(이후 모든 태스크의 기준점). 실패가 있으면 정리 작업 진입 전에 원인 파악 — systematic-debugging 스킬 사용.

---

### Task 1: 죽은 코드 탐지·제거

**Files:**
- Modify: `Core/`, `Ui/web/js/`, `scripts/`, `lucia_manager.py` 중 확인된 파일만
- 참고: `requirements.txt`는 정찰 결과 이미 정돈됨(주석으로 근거 관리 중) — 건드리지 않는다.

- [ ] **Step 1: vulture 설치(로컬 전용)**

```bash
pip install vulture
```
`requirements.txt`에는 추가하지 않는다 (개발 도구).

- [ ] **Step 2: 파이썬 죽은 코드 후보 수집**

```bash
python -m vulture Core lucia_manager.py scripts --min-confidence 80 --exclude "__pycache__"
```
Expected: 후보 목록 출력. **이 목록은 후보일 뿐이다.**

- [ ] **Step 3: 후보별 실제 참조 검증**

각 후보에 대해 `Grep`으로 호출처를 확인한다. 다음은 오탐이므로 삭제 금지:
- FastAPI 라우트 핸들러 (데코레이터로 등록됨)
- WebSocket 메시지 핸들러 (문자열 키로 디스패치)
- 테스트에서만 참조되는 헬퍼 (테스트가 현역이면 유지)
- `__init__.py` 재export
- JS에서 문자열로 호출되는 API 엔드포인트 함수

확실히 참조 0건인 것만 삭제 목록에 올린다.

- [ ] **Step 4: JS 죽은 코드 후보 수집**

`Ui/web/js/` 각 파일의 `export` 함수에 대해 `Grep`으로 import처 확인:
```bash
grep -rn "from './" Ui/web/js --include="*.js"
```
export되었지만 어디서도 import되지 않는 함수, 호출되지 않는 내부 함수를 수동 확인.
주의: `index.html`에서 직접 로드되는 모듈(`main.js`)과 이벤트 핸들러로 배선되는 함수는 현역.

- [ ] **Step 5: 확정분 삭제**

검증 통과한 죽은 코드만 삭제. 애매한 항목은 삭제하지 않고 최종 보고서에 "보류 목록"으로 기록.

- [ ] **Step 6: 테스트·커밋**

Run: `python -m pytest -q`
Expected: 기준점과 동일 통과.

```bash
git add <삭제·수정한 파일들 상대 경로>
git commit -m "refactor: 죽은 코드 제거 — vulture 후보 중 참조 0건 확인분만"
```

---

### Task 2: 구식 파일·배치 점검

**Files:**
- 확인 대상: `tests/manual_observe_schema_check.py`, `tests/manual_summary_check.py`, `scripts/repackage_gptsovits.py`, `scripts/setup_env.py`, 루트 `lucia_manager.py`

- [ ] **Step 1: manual 스크립트 현역 여부 확인**

`tests/manual_*.py` 2개를 Read로 열어 무엇을 검증하는 스크립트인지 확인하고, docs/·README에서 참조 여부를 Grep. 현역 수동 스모크 도구면 유지하되 pytest가 수집하지 않는지 확인:
```bash
python -m pytest --collect-only -q tests/manual_observe_schema_check.py tests/manual_summary_check.py
```
Expected: 수집 0건(파일명이 `test_`로 시작하지 않으므로). 수집된다면 pytest.ini 확인.

- [ ] **Step 2: Ui/Core 의존 방향 검사**

```bash
grep -rn "from Ui\|import Ui" Core lucia_manager.py scripts
```
Expected: 0건 (Core는 Ui를 몰라야 한다). 발견 시 해당 코드를 Core 쪽 인터페이스로 옮기는 수정을 이 태스크에서 수행.

- [ ] **Step 3: 배치 위반 점검**

- `lucia_manager.py`: 진입점이므로 루트 유지 (README·setup 스크립트가 참조하는지 Grep으로 확인만).
- `scripts/`: 개발·배포 보조 도구만 있는지 확인. 런타임이 import하는 모듈이 섞여 있으면 Core로 이동.
- `Core/` 최상위 파일 중 `manager/`·`server/`·`LlamaCpp/` 소속이 더 자연스러운 것이 있는지 검토하되, **import 경로가 널리 쓰이는 파일은 이동 이득이 없으면 유지** (이동 자체가 목적이 아니다).

- [ ] **Step 4: 이동 발생 시 참조 갱신·테스트**

이동한 파일이 있으면 모든 import·`setup.bat`/`setup.sh`·`scripts/repackage_gptsovits.py` 참조를 Grep으로 찾아 갱신.

Run: `python -m pytest -q`
Expected: 기준점과 동일 통과.

- [ ] **Step 5: 커밋** (변경이 있는 경우만)

```bash
git add <변경 파일들 상대 경로>
git commit -m "refactor: 파일 배치 정리 — Ui/Core 원칙 정합"
```

---

### Task 3: `Core/manager/downloads.py` 분할 (588줄)

**Files:**
- Create: `Core/manager/download_jobs.py` — BaseJob·HfRepoJob·ArchiveJob + HTTP 헬퍼
- Modify: `Core/manager/downloads.py` — DownloadManager + 판정 로직 + 재export
- Test: `tests/manager/test_downloads.py` (1004줄, 소스 분할에 맞춰 분할)

- [ ] **Step 1: 현재 테스트 통과 확인**

Run: `python -m pytest tests/manager/test_downloads.py -q`
Expected: 전부 통과 (분할 전 기준).

- [ ] **Step 2: download_jobs.py 생성 — 잡 클래스 이동**

`downloads.py`에서 다음을 `Core/manager/download_jobs.py`로 **그대로 이동** (수정 없이 잘라내기):
- `http_get_stream` (38행~), `_close_quietly` (67행~)
- `BaseJob` (87행~), `HfRepoJob` (178행~), `ArchiveJob` (269행~)
- 이들이 쓰는 import·모듈 상수(타임아웃 등)는 필요한 것만 새 파일 상단으로 복사

- [ ] **Step 3: downloads.py에 재export 추가**

`downloads.py` 상단에 (기존 외부 참조·테스트 패치 경로 보존):

```python
from Core.manager.download_jobs import (  # noqa: F401 — 기존 경로 호환 재export
    ArchiveJob,
    BaseJob,
    HfRepoJob,
    http_get_stream,
)
```

주의: 테스트가 `Core.manager.downloads.http_get_stream`을 monkeypatch하는 경우, 잡 클래스가 자기 모듈의 참조를 쓰면 패치가 안 먹는다. `download_jobs.py` 내부 호출부가 모듈 전역 참조(`http_get_stream(...)` 직접 호출)라면 테스트 패치 대상을 `Core.manager.download_jobs.http_get_stream`으로 갱신한다.

- [ ] **Step 4: 테스트 실행·패치 경로 정리**

Run: `python -m pytest tests/manager/test_downloads.py -q`
Expected: 전부 통과. monkeypatch 경로 문제로 실패하는 테스트는 새 모듈 경로로 패치 대상만 수정 (검증 내용은 변경 금지).

- [ ] **Step 5: 테스트 파일 분할**

`tests/manager/test_downloads.py`에서 잡 클래스 대상 테스트를 `tests/manager/test_download_jobs.py`로 이동 (테스트 내용 무변경, import만 갱신).

Run: `python -m pytest tests/manager/ -q`
Expected: 통과 수 합계가 분할 전과 동일.

- [ ] **Step 6: 전체 테스트·커밋**

Run: `python -m pytest -q`
Expected: 기준점과 동일 통과.

```bash
git add Core/manager/downloads.py Core/manager/download_jobs.py tests/manager/test_downloads.py tests/manager/test_download_jobs.py
git commit -m "refactor: downloads.py 분할 — 잡 클래스를 download_jobs.py로, 기존 경로 재export"
```

---

### Task 4: `Core/sql.py` 분할 (615줄)

**Files:**
- Create: `Core/sql_settings.py` — 설정 조회/저장 (fetch_server_settings, fetch_server_command_settings, fetch_llm_settings, fetch_tts_settings, fetch_filter_settings, insert_default_server_settings, save_command)
- Modify: `Core/sql.py` — 연결 관리(_load_mysql_config, connect, close, _cursor) + 메모리/로그(fetch_memory_state, update_memory_*, fetch_logs_*, feedback_call) + 스키마 등록(register_schema, test_mysql_connection)

- [ ] **Step 1: 현재 관련 테스트 확인**

Run: `python -m pytest tests/test_sql_filter.py tests/test_sql_register.py tests/test_memory.py -q`
Expected: 전부 통과.

- [ ] **Step 2: MySQLManager 분할 방식 결정 — 믹스인**

`MySQLManager`는 단일 클래스이므로 파일 분할은 믹스인으로 한다. `Core/sql_settings.py`:

```python
"""MySQLManager의 서버/LLM/TTS/필터 설정 조회·저장 부분."""


class SettingsMixin:
    """Core.sql.MySQLManager에 믹스인된다. self.connection을 전제."""

    # fetch_server_settings ~ save_command 메서드들을 sql.py에서 그대로 이동
```

`Core/sql.py`:

```python
from Core.sql_settings import SettingsMixin


class MySQLManager(SettingsMixin):
    ...  # 연결 관리 + 메모리/로그 + 스키마 등록 메서드 유지
```

외부 참조는 전부 `MySQLManager` 인스턴스 경유이므로 import 경로 변화 없음.

- [ ] **Step 3: 메서드 이동 실행**

설정 관련 7개 메서드(249~562행 범위)를 수정 없이 `SettingsMixin`으로 이동. `save_command`(444행~, 약 120줄)는 이동 후 내부의 반복 패턴(필드별 UPDATE 나열 등)이 있으면 데이터 주도로 풀어쓴다 — 단, 결과 SQL과 값이 동일함을 테스트로 보장.

- [ ] **Step 4: 테스트·커밋**

Run: `python -m pytest -q`
Expected: 기준점과 동일 통과.

```bash
git add Core/sql.py Core/sql_settings.py
git commit -m "refactor: sql.py 분할 — 설정 조회·저장을 SettingsMixin(sql_settings.py)으로"
```

---

### Task 5: `Core/manager/supervisor.py` 분할 (920줄)

**Files:**
- Create: `Core/manager/managed_process.py` — `ManagedProcess` 클래스 + `init_server_settings` (32~180행)
- Create: `Core/manager/supervisor_health.py` — 헬스 폴링/프로브 메서드군 (`_poll_health_ready`, `_gen_ok`, `_poll_loop`, `_poll_forever`, `_on_poll_main_gone`, `_probe_main`, `_apply_main_health`, `_probe_hb`, `_apply_hb`, `_probe_llm`, `_apply_llm_health`, `_probe_tts`, `_probe_audio`, `_can_connect` — 671~848행)
- Create: `Core/manager/supervisor_launch.py` — 기동 준비/실행 메서드군 (`_start_llm`, `_start_tts`, `_start_main`, `_prepare_environment`, `_check_and_free_startup_ports`, `_pick_python_exe`, `_best_server_cmd_program_args` — 317~485행, 849~920행)
- Modify: `Core/manager/supervisor.py` — `Supervisor` 코어(상태 관리·start/stop/restart·_spawn/_watch/_on_finished·오류 처리) + 재export
- Test: `tests/manager/test_supervisor.py`(743줄)·`tests/manager/test_supervisor_health.py`(271줄)는 import 경로만 필요 시 갱신

- [ ] **Step 1: 현재 테스트 통과 확인**

Run: `python -m pytest tests/manager/test_supervisor.py tests/manager/test_supervisor_health.py -q`
Expected: 전부 통과.

- [ ] **Step 2: managed_process.py 분리**

`ManagedProcess`·`init_server_settings`를 그대로 이동하고, `supervisor.py` 상단에 재export:

```python
from Core.manager.managed_process import (  # noqa: F401 — 기존 경로 호환 재export
    ManagedProcess,
    init_server_settings,
)
```

Run: `python -m pytest tests/manager/ -q` → 통과 확인.

- [ ] **Step 3: 헬스·기동 메서드를 믹스인으로 분리**

`supervisor_health.py`에 `SupervisorHealthMixin`, `supervisor_launch.py`에 `SupervisorLaunchMixin`을 만들고 해당 메서드들을 수정 없이 이동:

```python
class Supervisor(SupervisorHealthMixin, SupervisorLaunchMixin):
    ...  # 코어 생명주기만 남김
```

메서드 본문은 무변경 이동이 원칙. 믹스인이 참조하는 `self._...` 속성은 전부 `Supervisor.__init__`에서 초기화되므로 추가 조치 불필요 — 단, 이동 후 각 믹스인 파일 상단 주석에 "Supervisor에 믹스인됨, 단독 사용 불가"를 명시.

- [ ] **Step 4: 몰아넣은 긴 함수 풀어쓰기**

이동이 끝난 뒤, 120줄짜리 `_start_llm`(317~436행) 내부를 이름 있는 헬퍼(예: 인자 구성 / 프로세스 기동 / 준비 대기 단계)로 분해. 동작 무변경 — 각 단계의 기존 로그 문자열·순서 유지.

- [ ] **Step 5: 테스트·커밋**

Run: `python -m pytest -q`
Expected: 기준점과 동일 통과.

```bash
git add Core/manager/supervisor.py Core/manager/managed_process.py Core/manager/supervisor_health.py Core/manager/supervisor_launch.py tests/manager/
git commit -m "refactor: supervisor.py 분할 — 프로세스/헬스/기동을 모듈 분리, 코어 생명주기만 유지"
```

---

### Task 6: `Ui/web/js/tabs/llm.js` 분할 (563줄)

**Files:**
- Create: `Ui/web/js/tabs/llm/gpu.js` — GPU 슬롯 렌더·설정 수집 (`gpuSlotsHtml`, `renderGpuSlots`, `applyGpuErrorLabel`, `onGpuCheckboxChanged`, `checkedGpuCount`, `updateParallelCheckboxState`, `onGpuTick`, `gpuConfigValid`, `applyGpuConfig`, `collectGpuSettings`, `ratioText`, `GPU_SLOTS` 상수)
- Create: `Ui/web/js/tabs/llm/paths.js` — 경로 유틸·모델 경로 (`sepIndex`, `basename`, `dirOf`, `splitPath`, `setModelPath`, `getModelPath`, `applyAutoSelect`, `locationValue`)
- Modify: `Ui/web/js/tabs/llm.js` — `init`/`applyConfig`/`collectConfig` 공개 API와 폼 렌더·배선만 유지, 분리 모듈 import

- [ ] **Step 1: 현재 참조 확인**

```bash
grep -rn "tabs/llm" Ui/web
```
Expected: `main.js`(또는 탭 로더)에서 `tabs/llm.js`를 import하는 곳 확인. 공개 API(`init`, `applyConfig`, `collectConfig`)는 경로·시그니처 유지.

- [ ] **Step 2: gpu.js·paths.js 분리**

함수들을 수정 없이 이동하고 `llm.js`에서 import:

```javascript
import * as gpu from "./llm/gpu.js";
import { setModelPath, getModelPath, applyAutoSelect } from "./llm/paths.js";
```

모듈 간 공유 상태(현재 `state`, DOM id 규약)는 함수 인자로 넘기거나 각 모듈이 `document` 조회로 해결 — 전역 변수 신설 금지.

- [ ] **Step 3: 수동 구문 검증**

JS는 자동 테스트가 없으므로 최소 검증:
```bash
node --input-type=module --check < Ui/web/js/tabs/llm.js 2>&1 || node -e "console.log('node check skip')"
```
node가 없으면 브라우저 스모크가 필요함을 미결 목록에 기록. import 경로 오탈자를 Grep으로 재확인.

- [ ] **Step 4: 전체 테스트·커밋**

Run: `python -m pytest -q` (JS를 검증하는 파이썬 테스트 — 예: 배선 가드 — 가 있으면 여기서 걸러짐)
Expected: 기준점과 동일 통과.

```bash
git add Ui/web/js/tabs/llm.js Ui/web/js/tabs/llm/
git commit -m "refactor: llm.js 분할 — GPU 슬롯·경로 유틸을 하위 모듈로"
```

---

### Task 7: 기동 성능 실측·개선

**Files:**
- Modify: 실측 결과에 따라 확정 (후보: `lucia_manager.py`, `Core/manager/app.py`, 무거운 import를 상단에 두는 모듈)

- [ ] **Step 1: import 시간 실측**

```bash
python -X importtime -c "import lucia_manager" 2> importtime_manager.log
sort -t'|' -k2 -rn importtime_manager.log | head -25
```
Expected: 누적 시간 상위 모듈 확인. 로그 파일은 스크래치패드에 두거나 확인 후 삭제 (커밋 금지).

- [ ] **Step 2: 지연 로딩 후보 판정**

상위 항목 중 **기동 경로에서 즉시 필요 없는** 모듈(예: onnxruntime, transformers, huggingface_hub, mysql.connector)이 모듈 최상단 import라면, 사용 시점 import(함수 내부)로 전환 후보. 판정 기준:
- 그 모듈을 쓰는 첫 시점이 사용자 조작 이후인가? → 후보
- 서버 기동 즉시 필요한가? → 유지

- [ ] **Step 3: 전환·재실측**

후보를 함수 내부 import로 옮기고 재실측:
```bash
python -X importtime -c "import lucia_manager" 2> importtime_after.log
sort -t'|' -k2 -rn importtime_after.log | head -10
```
Expected: 개선 전/후 수치를 기록 (최종 보고에 포함). 개선이 미미하면(수십 ms 수준) 되돌리고 "병목 없음"으로 기록.

- [ ] **Step 4: 테스트·커밋**

Run: `python -m pytest -q`
Expected: 기준점과 동일 통과.

```bash
git add <수정 파일들>
git commit -m "perf: 기동 경로 지연 로딩 — importtime 실측 <before>→<after>"
```

---

### Task 8: 모니터링/UI 반응 점검

**Files:**
- Read: `Core/gpu_info.py`, `Core/vram_usage.py`, `Core/manager/app.py`(폴링 배선), `Ui/web/js/gpu_util.js`, `Ui/web/js/tabs/monitoring.js`

- [ ] **Step 1: 폴링 구조 파악**

GPU/VRAM 조회의 호출 주기·호출 비용을 확인:
- PDH(Windows)/NVML 핸들이 **폴링마다 재초기화**되는지, 한 번 열고 재사용하는지
- 같은 틱에 같은 정보를 여러 곳에서 중복 조회하는지
- WebSocket 푸시 주기와 UI 렌더 주기가 어긋나 낭비가 있는지

- [ ] **Step 2: 중복·재초기화 발견 시 개선**

핸들 캐시·조회 결과 1틱 공유 등 **구조적 낭비만** 제거. 폴링 주기 자체(사용자 체감 갱신 속도)는 변경하지 않는다.

- [ ] **Step 3: 테스트·커밋**

Run: `python -m pytest tests/test_vram_usage.py tests/test_vram_info.py -q && python -m pytest -q`
Expected: 기준점과 동일 통과. 개선이 없었으면 "구조적 낭비 없음"으로 기록하고 커밋 생략.

```bash
git add <수정 파일들>
git commit -m "perf: GPU 모니터링 중복 조회 제거 — 핸들 재사용"
```

---

### Task 9: 대화 응답 경로 점검

**Files:**
- Read: `Core/server/handlers.py`, `Core/llm_handler.py`, `Core/tts_client.py`, `Core/server/app.py`

- [ ] **Step 1: 파이프라인 직렬 구간 확인**

메시지 수신→LLM→감정분석→TTS→오디오 전달 흐름을 코드로 추적해 다음을 확인:
- LLM 응답 **전체 완료 후에야** 후속 단계(TTS 등)가 시작되는가, 스트리밍 중첩이 있는가
- 이벤트 루프를 막는 동기 호출(requests 등)이 async 핸들러 안에 있는가
- 불필요한 중간 대기(sleep·폴링)가 있는가

- [ ] **Step 2: 개선 판정 — 보수적으로**

이 경로는 실모델 스모크 없이는 회귀 검증이 어렵다. 따라서:
- **명백한 낭비**(async 핸들러 내 동기 블로킹, 사용하지 않는 대기)만 수정
- 파이프라인 구조 변경(스트리밍 TTS 중첩 등)은 **수정하지 않고** 개선 제안으로 최종 보고서에 기록

- [ ] **Step 3: 테스트·커밋**

Run: `python -m pytest -q`
Expected: 기준점과 동일 통과. 수정분이 있으면 실모델 스모크 필요 항목으로 표시.

```bash
git add <수정 파일들>
git commit -m "perf: 대화 경로의 이벤트 루프 블로킹 제거"
```

---

### Task 10: 최종 검증·보고

- [ ] **Step 1: 전체 테스트 최종 실행**

Run: `python -m pytest -q`
Expected: 기준점과 동일(또는 분할로 인한 증가분 설명 가능) 통과.

- [ ] **Step 2: 대형 파일 재측정**

```bash
find Core Ui -name "*.py" -o -name "*.js" | grep -v __pycache__ | xargs wc -l | sort -rn | head -10
```
Expected: 분할 대상 4파일이 모두 축소됨. 결과를 보고서에 포함.

- [ ] **Step 3: 최종 보고서 작성**

사용자에게 보고: 단계별 변경 요약, 성능 개선 전/후 수치, 보류 목록(애매해서 안 지운 것), 수동 스모크 필요 목록(JS 탭 동작, TTS 실모델, 실앱 기동).

- [ ] **Step 4: superpowers:finishing-a-development-branch 스킬로 마무리 옵션 제시**
