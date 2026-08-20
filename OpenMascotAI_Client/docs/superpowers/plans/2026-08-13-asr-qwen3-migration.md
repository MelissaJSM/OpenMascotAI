# 음성인식 Qwen3-ASR 전환 + 화자 검증 제거 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 클라 내장 whisper.cpp를 서버 측 Qwen3-ASR-0.6B(llama-server Vulkan 상시 인스턴스)로 교체하고, 화자 검증(ASV)을 완전히 제거한다.

**Architecture:** 유니티는 마이크+Silero VAD만 남기고 발화 WAV를 FastAPI `POST /asr`로 업로드한다. 서버는 supervisor가 상시 관리하는 ASR용 llama-server(포트 3983)를 호출해 `language X<asr_text>...` 출력을 파싱하고 한국어 필터 판정 후 텍스트를 돌려준다. ASV가 빠지므로 TTS 에코 방어는 Suppress + Resume 쿨다운 0.4초로 담당한다.

**Tech Stack:** 서버 Python(FastAPI/pytest, llama.cpp b10250+ Vulkan 프리빌드), 클라 Unity C#(EditMode NUnit), 모델 ggml-org/Qwen3-ASR GGUF.

**전제 지식 (실측·확인 완료):**
- 리포는 홈 디렉터리(C:/Users/USERNAME)가 루트인 단일 리포, 브랜치 `ui-layout-rebuild`. **git add/commit은 반드시 상대 경로 지정** (전체 스캔은 권한 오류·수십 초 소요).
- 서버 프로젝트 루트: `C:\Users\USERNAME\Documents\GitHub\Lucia_backup` (이하 "서버/")
- 클라 프로젝트 루트: `C:\Users\USERNAME\Documents\GitHub\ProjectLucia` (이하 "클라/")
- 서버 테스트: `cd 서버/ ; python -m pytest tests -q` (현재 전부 통과 상태에서 시작)
- 클라 테스트: `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -runTests -testPlatform EditMode -testResults "$env:TEMP\lucia-tests.xml" -logFile "$env:TEMP\lucia-tests.log"` (결과는 xml에서 `result="Passed"` 확인. 에디터가 열려 있으면 실패하므로 닫고 실행)
- llama-server ASR 기동 인자(실측 검증): `-m <model.gguf> --mmproj <mmproj.gguf> --host 127.0.0.1 --port 3983`. 인식 요청은 `/v1/chat/completions`에 `{"messages":[{"role":"user","content":[{"type":"input_audio","input_audio":{"data":"<b64 wav>","format":"wav"}}]}],"temperature":0}` → `choices[0].message.content` = `language Korean<asr_text>안녕하세요...`
- 모델 파일(HF): `ggml-org/Qwen3-ASR-0.6B-GGUF`의 `Qwen3-ASR-0.6B-Q8_0.gguf`(805MB), `mmproj-Qwen3-ASR-0.6B-Q8_0.gguf`(214MB) / `ggml-org/Qwen3-ASR-1.7B-GGUF`의 `Qwen3-ASR-1.7B-Q8_0.gguf`(2165MB), `mmproj-Qwen3-ASR-1.7B-Q8_0.gguf`(356MB)

---

# Part A — 서버 (Lucia_backup)

### Task A1: ASR 설정 (server_config + DB 스키마)

**Files:**
- Modify: `서버/Core/server_config.py` (FILTER 클래스 아래에 ASR 클래스 추가, PORTS·DB_TO_APPLY·_apply 갱신)
- Modify: `서버/Core/sql_schema.py` (serverSettings 컬럼 스펙에 4개 추가)
- Modify: `서버/Core/sql_settings.py` (SAVE_COLUMNS에 4개 추가)
- Test: `서버/tests/test_asr_config.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

기존 설정 테스트 파일들의 픽스처 관례를 먼저 확인하고(`grep -l "_apply" 서버/tests/`), 같은 방식으로 작성한다:

```python
# 서버/tests/test_asr_config.py
import Core.server_config as server_config


def test_asr_defaults():
    server_config._apply({})
    assert server_config.ASR.ASR_ENABLED is False
    assert server_config.ASR.ASR_MODEL == "0.6b"
    assert server_config.ASR.ASR_GPU_INDEX == -1
    assert server_config.PORTS.ASR_PORT == 3983


def test_asr_apply_from_db_row():
    server_config._apply({
        "ASR_ENABLED": 1, "ASR_MODEL": "1.7b",
        "ASR_GPU_INDEX": "2", "ASR_PORT": "4001",
    })
    assert server_config.ASR.ASR_ENABLED is True
    assert server_config.ASR.ASR_MODEL == "1.7b"
    assert server_config.ASR.ASR_GPU_INDEX == 2
    assert server_config.PORTS.ASR_PORT == 4001


def test_asr_columns_registered():
    from Core.sql_settings import SAVE_COLUMNS
    for col in ("asr_enabled", "asr_model", "asr_gpu_index", "asr_port"):
        assert col in server_config.DB_TO_APPLY
        assert col in SAVE_COLUMNS
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/test_asr_config.py -q` → Expected: FAIL (`AttributeError: ASR`)

- [ ] **Step 3: 구현**

`server_config.py`의 FILTER 클래스 아래에:

```python
class ASR:
    """음성인식(Qwen3-ASR, llama-server Vulkan 상시 인스턴스) 설정"""
    ASR_ENABLED: bool = False   # 마스터 온오프 — 꺼짐이면 인스턴스 미기동, /asr 거부
    ASR_MODEL: str = "0.6b"     # "0.6b" | "1.7b"
    ASR_GPU_INDEX: int = -1     # Vulkan gpu_id. -1=자동(기본 어댑터)
```

`PORTS` 클래스에 `ASR_HOST = "127.0.0.1"`, `ASR_PORT = 3983` 추가 (LLAMA 3982 인접 — 내부 전용이라 HOST는 DB 미노출 고정).

`DB_TO_APPLY`에 추가:

```python
    "asr_enabled": "ASR_ENABLED", "asr_model": "ASR_MODEL",
    "asr_gpu_index": "ASR_GPU_INDEX", "asr_port": "ASR_PORT",
```

`_apply()`의 FILTER 적용 아래에:

```python
    # ASR (음성인식)
    ASR.ASR_ENABLED = bool(int(data.get("ASR_ENABLED", 0) or 0))
    model = str(data.get("ASR_MODEL", "0.6b")).lower()
    ASR.ASR_MODEL = model if model in ("0.6b", "1.7b") else "0.6b"
    ASR.ASR_GPU_INDEX = int(data.get("ASR_GPU_INDEX", -1))
    PORTS.ASR_PORT = int(data.get("ASR_PORT", 3983))
```

`sql_schema.py`의 serverSettings 컬럼 스펙 dict(기존 `tts_gpu_index` 항목 형식 참고)에:

```python
    "asr_enabled": "INTEGER NOT NULL DEFAULT 0",
    "asr_model": "TEXT NOT NULL DEFAULT '0.6b'",
    "asr_gpu_index": "INTEGER NOT NULL DEFAULT -1",
    "asr_port": "INTEGER NOT NULL DEFAULT 3983",
```

`sql_settings.py`의 `SAVE_COLUMNS` 튜플에 같은 4개 컬럼명 추가 (기존 순서 규칙 준수 — 컬럼 목록·값 튜플 순서 일치 주석 참고, 값을 만드는 곳도 같은 파일에서 함께 갱신).

- [ ] **Step 4: 통과 확인** — Run: `python -m pytest tests/test_asr_config.py tests -q` → Expected: 신규 3개 포함 전부 PASS (기존 테스트 중 SAVE_COLUMNS↔DB_TO_APPLY 대조 가드가 있으므로 함께 실행해 깨짐 없는지 확인)

- [ ] **Step 5: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\Lucia_backup
git add Core/server_config.py Core/sql_schema.py Core/sql_settings.py tests/test_asr_config.py
git commit -m "feat(server): ASR 설정 4종 + 포트 3983 (스키마 자동 마이그레이션)"
```

### Task A2: ASR 모델 레지스트리 + 출력 파서 + 클라이언트 (Core/asr.py)

**Files:**
- Create: `서버/Core/asr.py`
- Test: `서버/tests/test_asr_core.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# 서버/tests/test_asr_core.py
import os
from Core import asr


def test_parse_normal():
    lang, text = asr.parse_asr_output("language Korean<asr_text>안녕하세요. 반갑습니다.")
    assert lang == "Korean"
    assert text == "안녕하세요. 반갑습니다."


def test_parse_japanese():
    lang, text = asr.parse_asr_output("language Japanese<asr_text>こんにちは")
    assert lang == "Japanese"
    assert text == "こんにちは"


def test_parse_empty_and_malformed():
    assert asr.parse_asr_output("") == ("", "")
    assert asr.parse_asr_output("그냥 텍스트") == ("", "")
    assert asr.parse_asr_output("language Korean<asr_text>") == ("Korean", "")


def test_model_files_and_dir():
    files = asr.model_files("0.6b")
    assert files == ("Qwen3-ASR-0.6B-Q8_0.gguf", "mmproj-Qwen3-ASR-0.6B-Q8_0.gguf")
    assert asr.model_dir("1.7b").endswith(os.path.join("Models", "Asr", "1.7b"))


def test_transcribe_builds_request(monkeypatch):
    captured = {}

    class FakeResp:
        status_code = 200
        def json(self):
            return {"choices": [{"message": {"content":
                "language Korean<asr_text>테스트"}}]}
        def raise_for_status(self): pass

    def fake_post(url, json=None, timeout=None):
        captured["url"] = url; captured["json"] = json; captured["timeout"] = timeout
        return FakeResp()

    monkeypatch.setattr(asr.requests, "post", fake_post)
    out = asr.transcribe(b"RIFF....fake-wav")
    assert out == "language Korean<asr_text>테스트"
    assert "/v1/chat/completions" in captured["url"]
    assert captured["json"]["temperature"] == 0
    content = captured["json"]["messages"][0]["content"][0]
    assert content["type"] == "input_audio"
    assert content["input_audio"]["format"] == "wav"
    assert captured["timeout"] == 15
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/test_asr_core.py -q` → Expected: FAIL (`ModuleNotFoundError: Core.asr`)

- [ ] **Step 3: 구현**

```python
# ──────────────────────────────────────────────────────────────────────────────
# 서버/Core/asr.py
# 음성인식(Qwen3-ASR) 모델 레지스트리 · llama-server 호출 · 출력 파서.
# 인스턴스 기동은 Core/manager/supervisor_launch.py(_start_asr), HTTP 판정은
# Core/server/app.py(/asr)가 담당한다 — 이 모듈은 순수 유틸만 둔다.
# ──────────────────────────────────────────────────────────────────────────────
import base64
import os
import re

import requests

import Core.server_config as server_config

# HF 리포 및 파일명 — 스모크 테스트(2026-08-13)에서 실측 검증된 조합
ASR_REPOS = {
    "0.6b": "ggml-org/Qwen3-ASR-0.6B-GGUF",
    "1.7b": "ggml-org/Qwen3-ASR-1.7B-GGUF",
}
_MODEL_FILES = {
    "0.6b": ("Qwen3-ASR-0.6B-Q8_0.gguf", "mmproj-Qwen3-ASR-0.6B-Q8_0.gguf"),
    "1.7b": ("Qwen3-ASR-1.7B-Q8_0.gguf", "mmproj-Qwen3-ASR-1.7B-Q8_0.gguf"),
}

# 출력 형식: "language Korean<asr_text>텍스트" — 태그 앞뒤 공백 허용, 본문은 개행 포함
_OUTPUT_RE = re.compile(r"language\s+(\w+)\s*<asr_text>(.*)", re.DOTALL)

TRANSCRIBE_TIMEOUT = 15  # 초 — 스펙 확정값


def model_files(model: str) -> tuple:
    """(model_gguf, mmproj_gguf) 파일명. 미지원 모델명은 0.6b로 폴백."""
    return _MODEL_FILES.get(model, _MODEL_FILES["0.6b"])


def model_dir(model: str) -> str:
    """모델 저장 폴더: Models/Asr/<model>"""
    return os.path.join(server_config.DOWNLOAD_DIR, "Asr", model)


def model_paths(model: str) -> tuple:
    """(모델 절대경로, mmproj 절대경로)"""
    d = model_dir(model)
    m, mm = model_files(model)
    return os.path.join(d, m), os.path.join(d, mm)


def parse_asr_output(content: str) -> tuple:
    """(감지 언어, 텍스트). 형식 이탈·빈 입력은 ("", "") — 호출부가 무음 취급한다."""
    if not content:
        return "", ""
    match = _OUTPUT_RE.search(content)
    if not match:
        return "", ""
    return match.group(1), match.group(2).strip()


def transcribe(wav_bytes: bytes) -> str:
    """ASR llama-server에 WAV를 보내고 원문 content를 돌려준다. 실패는 예외 전파."""
    b64 = base64.b64encode(wav_bytes).decode("ascii")
    url = (f"http://{server_config.PORTS.ASR_HOST}:"
           f"{server_config.PORTS.ASR_PORT}/v1/chat/completions")
    resp = requests.post(url, json={
        "messages": [{"role": "user", "content": [
            {"type": "input_audio",
             "input_audio": {"data": b64, "format": "wav"}},
        ]}],
        "temperature": 0,
    }, timeout=TRANSCRIBE_TIMEOUT)
    resp.raise_for_status()
    return resp.json()["choices"][0]["message"]["content"]


def is_ready() -> bool:
    """ASR llama-server /health 200 여부 (모델 로드 완료 판정)."""
    try:
        r = requests.get(
            f"http://{server_config.PORTS.ASR_HOST}:"
            f"{server_config.PORTS.ASR_PORT}/health", timeout=2)
        return r.status_code == 200
    except requests.RequestException:
        return False
```

- [ ] **Step 4: 통과 확인** — Run: `python -m pytest tests/test_asr_core.py -q` → Expected: 5개 PASS

- [ ] **Step 5: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\Lucia_backup
git add Core/asr.py tests/test_asr_core.py
git commit -m "feat(server): Core/asr.py — 모델 레지스트리·출력 파서·llama-server 호출"
```

### Task A3: 필수 다운로드에 Asr 추가 (registry + downloads + library 탭)

**Files:**
- Modify: `서버/Core/manager/registry.py` (EssentialItem에 files 필드 + kind "hf_files", Asr 항목, 1.7B 선택 항목 빌더)
- Modify: `서버/Core/manager/downloads.py` (hf_files 잡 핸들러 + 선택 항목 잡 등록)
- Modify: `서버/Ui/web/js/tabs/library.js` (ESSENTIAL_KEYS에 "Asr")
- Test: `서버/tests/test_asr_registry.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# 서버/tests/test_asr_registry.py
import os
from Core.manager.registry import (
    build_essential_registry, build_asr_optional_item,
)


def test_essential_has_asr():
    items = {i.key: i for i in build_essential_registry(system="Windows")}
    assert "Asr" in items
    it = items["Asr"]
    assert it.kind == "hf_files"
    assert it.source == "ggml-org/Qwen3-ASR-0.6B-GGUF"
    assert it.files == ("Qwen3-ASR-0.6B-Q8_0.gguf",
                        "mmproj-Qwen3-ASR-0.6B-Q8_0.gguf")
    assert it.save_dir.endswith(os.path.join("Models", "Asr", "0.6b"))


def test_asr_optional_17b():
    it = build_asr_optional_item()
    assert it.key == "Asr17"
    assert it.kind == "hf_files"
    assert it.source == "ggml-org/Qwen3-ASR-1.7B-GGUF"
    assert it.save_dir.endswith(os.path.join("Models", "Asr", "1.7b"))
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/test_asr_registry.py -q` → Expected: FAIL (ImportError)

- [ ] **Step 3: registry.py 구현**

`EssentialItem`에 필드 추가 (frozen dataclass 맨 끝, 기본값 있음):

```python
    files: tuple = ()   # kind="hf_files": source 리포에서 받을 파일명 목록
```

`build_essential_registry()` 반환 리스트 끝(Router 다음)에 추가하고, 함수 밖에 1.7B 빌더를 둔다:

```python
        EssentialItem(
            key="Asr", kind="hf_files",
            source="ggml-org/Qwen3-ASR-0.6B-GGUF",
            save_dir=os.path.join(server_config.DOWNLOAD_DIR, "Asr", "0.6b"),
            files=("Qwen3-ASR-0.6B-Q8_0.gguf",
                   "mmproj-Qwen3-ASR-0.6B-Q8_0.gguf"),
        ),
```

```python
def build_asr_optional_item() -> EssentialItem:
    """음성인식 1.7B — 필수 아님(음성인식 탭에서 선택 다운로드)."""
    return EssentialItem(
        key="Asr17", kind="hf_files",
        source="ggml-org/Qwen3-ASR-1.7B-GGUF",
        save_dir=os.path.join(server_config.DOWNLOAD_DIR, "Asr", "1.7b"),
        files=("Qwen3-ASR-1.7B-Q8_0.gguf",
               "mmproj-Qwen3-ASR-1.7B-Q8_0.gguf"),
    )
```

- [ ] **Step 4: downloads.py 구현**

잡 구성 분기(`elif item.kind == "hf_repo":` 근처)에 `hf_files` 분기를 추가한다.
기존 hf_repo 잡이 쓰는 진행률 보고·오류 처리·완료 판정 관례를 그대로 따르되,
전체 리포가 아니라 `item.files`의 각 파일만 `huggingface_hub.hf_hub_download(repo_id=item.source, filename=f, local_dir=item.save_dir)`로 받는다 (HfApi 지연 import 관례 유지 — **기존 지연 래퍼를 되돌리지 말 것**, 2026-08 결정).
설치 완료 판정은 "files의 모든 파일이 save_dir에 존재"로 한다.
그리고 잡 등록부(essential 항목 순회 뒤)에 선택 항목을 추가한다:

```python
        # 선택 다운로드(필수 아님): 음성인식 1.7B — 음성인식 탭 버튼이 호출
        opt = build_asr_optional_item()
        self.jobs[opt.key] = self._make_hf_files_job(opt)
```

(import에 `build_asr_optional_item` 추가. `/api/downloads/{key}/start`는 jobs 딕셔너리 기반이므로 라우트 변경 불필요. `/api/downloads/essentials` 일괄 다운로드는 essential 목록 순회라 Asr이 자동 포함되고 Asr17은 제외된다 — 의도된 동작.)

- [ ] **Step 5: library.js 수정**

```javascript
const ESSENTIAL_KEYS = ["LlamaCpp", "GptSoVits", "Ffmpeg", "Emotion", "Router", "Asr"];
```

주석의 "필수 파일 5행"을 "6행"으로 갱신 (파일 헤더 주석 포함 2곳).

- [ ] **Step 6: 통과 확인** — Run: `python -m pytest tests/test_asr_registry.py tests -q` → Expected: 전부 PASS (기존 다운로드 테스트가 항목 수를 고정 검증한다면 6개로 갱신)

- [ ] **Step 7: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\Lucia_backup
git add Core/manager/registry.py Core/manager/downloads.py Ui/web/js/tabs/library.js tests/test_asr_registry.py
git commit -m "feat(server): 필수 파일에 Asr(0.6B) 추가 + hf_files 다운로드 종류 + 1.7B 선택 항목"
```

### Task A4: supervisor에 ASR 인스턴스 기동 추가

**Files:**
- Modify: `서버/Core/manager/supervisor_launch.py` (`_start_asr`, `_build_asr_invocation` 추가)
- Modify: `서버/Core/manager/supervisor.py` (기동 시퀀스에 `_start_asr` 호출, 정지 시 `_set_service("asr", "stopped")`, 포트 확보 목록에 ASR 포트)
- Test: `서버/tests/test_asr_launch.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# 서버/tests/test_asr_launch.py
import os
import Core.server_config as server_config
from Core.manager.supervisor_launch import build_asr_args


def test_build_asr_args(monkeypatch):
    monkeypatch.setattr(server_config.PORTS, "ASR_PORT", 3983)
    args = build_asr_args(
        model_path="C:/m/Qwen3-ASR-0.6B-Q8_0.gguf",
        mmproj_path="C:/m/mmproj-Qwen3-ASR-0.6B-Q8_0.gguf")
    assert args == [
        "-m", "C:/m/Qwen3-ASR-0.6B-Q8_0.gguf",
        "--mmproj", "C:/m/mmproj-Qwen3-ASR-0.6B-Q8_0.gguf",
        "--host", "127.0.0.1", "--port", "3983",
    ]
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/test_asr_launch.py -q` → Expected: FAIL (ImportError)

- [ ] **Step 3: supervisor_launch.py 구현**

모듈 레벨(클래스 밖)에 순수 함수:

```python
def build_asr_args(*, model_path: str, mmproj_path: str) -> list:
    """ASR llama-server 기동 인자 (스모크 실측 조합 — 생성 파라미터는 요청별로 지정)."""
    return ["-m", model_path, "--mmproj", mmproj_path,
            "--host", server_config.PORTS.ASR_HOST,
            "--port", str(server_config.PORTS.ASR_PORT)]
```

`SupervisorLaunchMixin`에 `_start_tts` 아래 메서드 추가 — `_start_llm`의 구조(바이너리 준비 → 파일 검증 → 기동)를 축소 반영:

```python
    async def _start_asr(self, env_base: dict) -> bool:
        """음성인식 서버 기동 (llama-server, Qwen3-ASR). 비활성화 시 생략."""
        import Core.asr as asr_core

        if not server_config.ASR.ASR_ENABLED:
            logger.info("음성인식 끄기 설정: ASR 서버 기동을 건너뜁니다.")
            self._set_service("asr", "disabled")
            return True

        self._set_service("asr", "booting")
        server_bin = await self._resolve_llm_binary()   # LLM과 같은 프리빌드 재사용
        if server_bin is None:
            return False

        model_path, mmproj_path = asr_core.model_paths(server_config.ASR.ASR_MODEL)
        if not (os.path.exists(model_path) and os.path.exists(mmproj_path)):
            logger.error("❌ ASR 서버 시작 실패")
            logger.error(f"[진단] 원인: 음성인식 모델 파일 없음 — {model_path}")
            logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 Asr을 다운로드하세요"
                         " (1.7B는 음성인식 탭)")
            self._mark_error_hint()
            self._set_overall("오류 발생")
            return False

        # GPU 지정: LLM과 같은 Vulkan 가시성 env (자식 프로세스별 사본이라 충돌 없음)
        env_asr = dict(env_base)
        if server_config.ASR.ASR_GPU_INDEX >= 0:
            env_asr["GGML_VK_VISIBLE_DEVICES"] = str(server_config.ASR.ASR_GPU_INDEX)
        for key, value in server_bin.env.items():
            prev = env_asr.get(key, "")
            env_asr[key] = value + (os.pathsep + prev if prev else "")

        asr_args = build_asr_args(model_path=model_path, mmproj_path=mmproj_path)
        logger.info(f"ASR 시작: {server_bin.exe_path} {' '.join(asr_args)}")
        if not await self._spawn("asr", server_bin.exe_path, asr_args,
                                 server_bin.bin_dir, env_asr):
            return False
        logger.info("[ASR] 프로세스 시작됨")
        return True
```

- [ ] **Step 4: supervisor.py 결선**

`supervisor.py`의 기동 시퀀스에서 `_start_tts` 호출 지점을 찾아(`grep -n "_start_tts" Core/manager/supervisor.py`) 같은 형태로 바로 뒤에 추가:

```python
            if not await self._start_asr(env):
                self._set_service("asr", "error")
                return
```

정지 처리(`_set_service("tts", "stopped")` 위치들)에 `self._set_service("asr", "stopped")`를 나란히 추가. 서비스 상태 초기화 목록에 "asr"이 필요한지 `_set_service` 사용부를 훑어 대칭으로 맞춘다. `_spawn`이 받는 서비스명 기반 프로세스 관리(taskkill 트리 종료 포함)는 기존 코드가 서비스명 무관하게 동작하므로 추가 작업 없음 — 단, 종료 대상 서비스 목록이 하드코딩돼 있으면 "asr"을 추가한다 (`grep -n "\"llm\"\|'llm'" Core/manager/supervisor*.py`로 전수 확인).

`supervisor_launch.py`의 `_check_and_free_startup_ports`에 TTS와 같은 조건부 패턴으로:

```python
        if bool(getattr(server_config.ASR, "ASR_ENABLED", False)):
            ports_to_check.append((server_config.PORTS.ASR_HOST, server_config.PORTS.ASR_PORT))
```

- [ ] **Step 5: 통과 확인** — Run: `python -m pytest tests/test_asr_launch.py tests -q` → Expected: 전부 PASS (supervisor 관련 기존 테스트가 서비스 목록을 고정 검증하면 "asr" 반영)

- [ ] **Step 6: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\Lucia_backup
git add Core/manager/supervisor_launch.py Core/manager/supervisor.py tests/test_asr_launch.py
git commit -m "feat(server): supervisor에 ASR llama-server 상시 인스턴스 기동/정지/포트 확보"
```

### Task A5: `/asr` + `/asr/status` 엔드포인트

**Files:**
- Modify: `서버/Core/server/app.py` (`/upload/image` 아래에 2개 라우트 추가)
- Test: `서버/tests/test_asr_endpoint.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

기존 서버 엔드포인트 테스트의 TestClient 픽스처 관례를 확인 후(`grep -l "TestClient" 서버/tests/`) 동일하게:

```python
# 서버/tests/test_asr_endpoint.py
import pytest
from fastapi.testclient import TestClient

import Core.server_config as server_config
from Core.server.app import app


@pytest.fixture()
def client():
    return TestClient(app)


def _post_wav(client, data=b"RIFFfakewav"):
    return client.post("/asr", files={"file": ("u.wav", data, "audio/wav")})


def test_asr_disabled(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
    r = _post_wav(client)
    assert r.status_code == 200
    assert r.json() == {"ok": False, "code": "disabled"}


def test_asr_not_ready(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: False)
    assert _post_wav(client).json() == {"ok": False, "code": "not_ready"}


def test_asr_non_korean(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    monkeypatch.setattr("Core.server.app.asr_core.transcribe",
                        lambda b: "language Japanese<asr_text>こんにちは")
    out = _post_wav(client).json()
    assert out == {"ok": False, "code": "non_korean", "language": "Japanese"}


def test_asr_silent(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    monkeypatch.setattr("Core.server.app.asr_core.transcribe", lambda b: "")
    assert _post_wav(client).json() == {"ok": True, "code": "silent"}


def test_asr_ok(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    monkeypatch.setattr("Core.server.app.asr_core.transcribe",
                        lambda b: "language Korean<asr_text>안녕하세요")
    assert _post_wav(client).json() == {"ok": True, "code": "ok", "text": "안녕하세요"}


def test_asr_transcribe_error(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    def boom(b): raise RuntimeError("down")
    monkeypatch.setattr("Core.server.app.asr_core.transcribe", boom)
    assert _post_wav(client).json() == {"ok": False, "code": "error"}


def test_asr_status(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    assert client.get("/asr/status").json() == {"enabled": True, "ready": True}
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/test_asr_endpoint.py -q` → Expected: FAIL (404)

- [ ] **Step 3: 구현**

`Core/server/app.py` import에 `import Core.asr as asr_core` 추가, `/upload/image` 아래에:

```python
@app.get("/asr/status")
async def asr_status():
    """클라 마이크 시작 게이트용 — 설정 켜짐 + 인스턴스 준비 여부."""
    enabled = bool(server_config.ASR.ASR_ENABLED)
    ready = False
    if enabled:
        ready = await asyncio.to_thread(asr_core.is_ready)
    return {"enabled": enabled, "ready": ready}


@app.post("/asr")
async def asr_transcribe(file: UploadFile = File(...)):
    """발화 WAV → 인식 텍스트. 스펙(2026-08-13)의 판정 순서 그대로.

    모든 거부/무음도 HTTP 200 + code 필드다 — 클라가 코드로 분기한다.
    (HTTP 오류는 전송 실패와 판정 거부를 구분 못 하게 만들므로 쓰지 않는다)
    """
    if not server_config.ASR.ASR_ENABLED:
        return {"ok": False, "code": "disabled"}
    if not await asyncio.to_thread(asr_core.is_ready):
        return {"ok": False, "code": "not_ready"}

    wav_bytes = await file.read()
    try:
        content = await asyncio.to_thread(asr_core.transcribe, wav_bytes)
    except Exception as e:
        logger.warning(f"⚠️ ASR 호출 실패: {e}")
        return {"ok": False, "code": "error"}

    language, text = asr_core.parse_asr_output(content)
    if not text:
        return {"ok": True, "code": "silent"}
    if language != "Korean":
        return {"ok": False, "code": "non_korean", "language": language}
    return {"ok": True, "code": "ok", "text": text}
```

- [ ] **Step 4: 통과 확인** — Run: `python -m pytest tests/test_asr_endpoint.py tests -q` → Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\Lucia_backup
git add Core/server/app.py tests/test_asr_endpoint.py
git commit -m "feat(server): POST /asr + GET /asr/status — 판정 6분기(사유 코드)"
```

### Task A6: 음성인식 탭 (asr.js)

**Files:**
- Create: `서버/Ui/web/js/tabs/asr.js`
- Modify: `서버/Ui/web/index.html` (탭 버튼/컨테이너 — ttsfilter 항목 옆에 동일 형식)
- Modify: `서버/Ui/web/js/main.js` (탭 모듈 등록 — ttsfilter 등록부와 동일 형식)

- [ ] **Step 1: 기존 등록 지점 파악**

Run: `cd 서버/ ; grep -rn "ttsfilter" Ui/web --include="*.html" --include="*.js"`
→ index.html의 탭 버튼·`<div id="tab-ttsfilter">` 컨테이너, main.js의 import·모듈 배열 위치를 확인하고 "asr"을 같은 형식으로 1개씩 추가한다 (탭 라벨: "음성인식").

- [ ] **Step 2: asr.js 작성**

ttsfilter.js의 관례(단일 보조 GPU 슬롯, applyConfig의 "키 있을 때만" 규칙, ws "gpu" 틱 스티키 가드)를 그대로 따른다. GPU 슬롯 헬퍼는 ttsfilter.js의 `auxSlotsHtml/renderAuxSlots/collectAuxGpu/applyAuxGpu/onGpuTick` 로직을 접두어만 `asr-`로 바꿔 동일 구현한다 (현 구조상 탭 간 공유 모듈이 없으므로 복제가 관례 — ttsfilter가 LLM 탭 로직을 복제한 선례를 따른다):

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/asr.js
// 음성인식 탭 — 온오프 · 모델(0.6B/1.7B) · GPU 슬롯 · 상태 · 1.7B 선택 다운로드.
// 구성/규칙은 ttsfilter.js(보조 GPU 슬롯·applyConfig 키 보존)와 1:1.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { usageText } from "../gpu_util.js";

const GPU_SLOTS = 5;
const MODELS = [
  { value: "0.6b", label: "Qwen3-ASR-0.6B (기본, 약 1GB)" },
  { value: "1.7b", label: "Qwen3-ASR-1.7B (선택 다운로드, 약 2.5GB)" },
];

export function init(state) {
  /* gpuList/gpuError/everHadGpu 초기화 — ttsfilter.js 줄 43~45와 동일 */
  document.getElementById("tab-asr").innerHTML = `
    <div class="card">
      <div class="row"><h3>음성인식 (Qwen3-ASR)</h3>
        <span id="asr-state" class="muted"></span></div>
      <div class="row">
        <fieldset><legend>음성인식 사용</legend>
          <label><input type="radio" name="asr-enabled" value="yes"> 네</label>
          <label><input type="radio" name="asr-enabled" value="no" checked> 아니오</label>
        </fieldset>
        <fieldset class="grow"><legend>모델</legend>
          <select id="asr-model">
            ${MODELS.map((m) => `<option value="${m.value}">${m.label}</option>`).join("")}
          </select>
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="asr-gpu-group" class="grow" disabled><legend>GPU 선택</legend>
          ${auxSlotsHtml()}
        </fieldset>
      </div>
    </div>
    <div class="card">
      <h3>1.7B 모델 다운로드 (선택)</h3>
      <div class="row">
        <button id="asr-dl-17b">다운로드</button>
        <span id="asr-dl-status" class="muted">필수 파일 탭의 0.6B와 별개로, 더 정확한 1.7B를 받습니다</span>
      </div>
    </div>`;

  renderAuxSlots();
  radios("asr-enabled").forEach((r) => r.addEventListener("change", syncEnabledState));
  document.getElementById("asr-dl-17b").addEventListener("click", onDownload17b);
  syncEnabledState();
  on("gpu", onGpuTick);
  on("state", onServiceState);
}

// 온오프에 따라 모델/GPU 그룹 활성화 (ttsfilter updateTtsUiState와 같은 규칙)
function syncEnabledState() {
  const enabled = getRadio("asr-enabled");
  document.getElementById("asr-gpu-group").disabled = !enabled;
  document.getElementById("asr-model").disabled = !enabled;
}

// supervisor 서비스 상태(ws "state")에서 asr 항목을 표시
function onServiceState(payload) {
  const s = payload && payload.services && payload.services.asr;
  const el = document.getElementById("asr-state");
  if (el && s) el.textContent = `상태 : ${s}`;
}

async function onDownload17b() {
  const btn = document.getElementById("asr-dl-17b");
  const st = document.getElementById("asr-dl-status");
  btn.disabled = true;
  st.textContent = "다운로드 시작...";
  try {
    await api.post("/api/downloads/Asr17/start");
    st.textContent = "다운로드 진행 중 — 진행률은 라이브러리 탭 로그/알림을 확인하세요";
  } catch (err) {
    st.textContent = `실패 — ${err.message}`;
    btn.disabled = false;
  }
}

export function applyConfig(data) {
  if (!data) return;
  const has = (k) => data[k] !== undefined && data[k] !== null;
  if (has("ASR_ENABLED")) setRadio("asr-enabled", truthy(data.ASR_ENABLED));
  if (has("ASR_MODEL")) document.getElementById("asr-model").value = String(data.ASR_MODEL);
  if (has("ASR_GPU_INDEX")) applyAuxGpu(parseInt(data.ASR_GPU_INDEX, 10));
  syncEnabledState();
}

export function collectConfig() {
  return {
    ASR_ENABLED: getRadio("asr-enabled"),
    ASR_MODEL: document.getElementById("asr-model").value,
    ASR_GPU_INDEX: collectAuxGpu(),
  };
}

/* auxSlotsHtml / renderAuxSlots / collectAuxGpu / applyAuxGpu / onGpuTick /
   radios / getRadio / setRadio / truthy — ttsfilter.js의 동명 함수를
   접두어 "asr-"·단일 그룹으로 옮겨 그대로 구현 (스티키 가드 주석 포함 유지) */
```

주의: ws "state" 이벤트에 services 맵이 없으면(이벤트명·payload는 `grep -n "\"state\"\|services" 서버/Ui/web/js/ws.js Core/manager/event_bus.py`로 확인) 실제 이벤트 계약에 맞춰 `onServiceState` 구독부만 조정한다 — 표시 항목은 "asr 서비스 상태 문자열" 하나다.

- [ ] **Step 3: 설정 저장/복원 경로 검증**

Run: `cd 서버/ ; grep -rn "TTS_GPU_INDEX" Core/manager/config_service.py Core/manager/app.py`
→ `TTS_GPU_INDEX`가 `/api/config` GET/PUT에서 흐르는 경로(normalize/컬럼 매핑)를 확인하고, `ASR_ENABLED/ASR_MODEL/ASR_GPU_INDEX`를 같은 지점에 추가한다 (매핑이 DB_TO_APPLY 기반 제네릭이면 추가 작업 없음 — 확인만 기록).
PUT 후 재시작 안내 패턴(설정 변경 → 서버 재시작)이 ASR에도 그대로 적용되는지 확인한다 — 상시 인스턴스는 서버 재시작 시 새 설정으로 뜬다 (개별 핫스왑은 만들지 않는다, YAGNI).

- [ ] **Step 4: 수동 확인** — 관리 서버 기동 → 브라우저에서 음성인식 탭 표시·온오프에 따른 그룹 잠금·설정 저장 후 재로드 복원 확인 (자동화 테스트 없음 — 기존 탭들과 동일하게 pytest 대상 아님)

- [ ] **Step 5: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\Lucia_backup
git add Ui/web/js/tabs/asr.js Ui/web/index.html Ui/web/js/main.js Core/manager/config_service.py
git commit -m "feat(server): 음성인식 탭 — 온오프·모델·GPU 선택·1.7B 선택 다운로드"
```

### Task A7: 서버 실기동 스모크 (Part A 완결 확인)

**Files:** 없음 (검증 전용)

- [ ] **Step 1:** 관리 UI에서 필수 파일 탭 → Asr 다운로드 실행 → `서버/Models/Asr/0.6b/`에 2파일 존재 확인
- [ ] **Step 2:** 음성인식 탭 → 사용 "네" + GPU 선택 → 저장 → 서버 재시작 → 로그에 "ASR 시작" + `[ASR] 프로세스 시작됨` 확인
- [ ] **Step 3:** PowerShell로 실검증:

```powershell
Invoke-WebRequest http://127.0.0.1:3545/asr/status -UseBasicParsing | Select-Object -Expand Content
# 기대: {"enabled":true,"ready":true}  (모델 로딩 ~5초 후)
$wav = "C:\Users\USERNAME\Documents\GitHub\ProjectLucia\Assets\StreamingAssets\Vad\DetectVoice\Positive\sample_voice1.wav"
curl.exe -s -X POST http://127.0.0.1:3545/asr -F "file=@$wav"
# 기대: {"ok":true,"code":"ok","text":"안녕하세요. 지금부터 화자 인식을 위해 제 목소리 등록을 진행하겠습니다."}
```

- [ ] **Step 4:** 음성인식 "아니오" 저장 → 재시작 → status가 `{"enabled":false,"ready":false}`, POST가 `{"ok":false,"code":"disabled"}` 확인
- [ ] **Step 5:** 이상 발견 시 해당 Task로 돌아가 수정 후 재검증. 통과 시 다음 Part로.

---

# Part B — 클라이언트 (ProjectLucia)

### Task B1: WavEncoder

**Files:**
- Create: `클라/Assets/Scripts/ProjectLucia/Audio/WavEncoder.cs`
- Test: `클라/Assets/Tests/EditMode/WavEncoderTests.cs` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
// 클라/Assets/Tests/EditMode/WavEncoderTests.cs
using System;
using NUnit.Framework;
using ProjectLucia.Audio;

public class WavEncoderTests
{
    [Test]
    public void Encode_Header_44Bytes_RiffWaveFmt()
    {
        byte[] wav = WavEncoder.Encode(new float[16000], 16000);
        Assert.AreEqual(44 + 16000 * 2, wav.Length);
        Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.AreEqual("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
        Assert.AreEqual("fmt ", System.Text.Encoding.ASCII.GetString(wav, 12, 4));
        Assert.AreEqual("data", System.Text.Encoding.ASCII.GetString(wav, 36, 4));
        Assert.AreEqual(16000, BitConverter.ToInt32(wav, 24));   // sampleRate
        Assert.AreEqual(1, BitConverter.ToInt16(wav, 22));       // channels
        Assert.AreEqual(16, BitConverter.ToInt16(wav, 34));      // bits
    }

    [Test]
    public void Encode_SampleConversion_And_Clamp()
    {
        byte[] wav = WavEncoder.Encode(new[] { 0f, 1f, -1f, 2f, -2f }, 16000);
        Assert.AreEqual(0, BitConverter.ToInt16(wav, 44));
        Assert.AreEqual(short.MaxValue, BitConverter.ToInt16(wav, 46));
        Assert.AreEqual(-short.MaxValue, BitConverter.ToInt16(wav, 48));
        Assert.AreEqual(short.MaxValue, BitConverter.ToInt16(wav, 50));   // 클램프
        Assert.AreEqual(-short.MaxValue, BitConverter.ToInt16(wav, 52));  // 클램프
    }
}
```

- [ ] **Step 2: 실패 확인** — EditMode 테스트 실행 (전제 지식의 Unity 명령) → Expected: 컴파일 오류(WavEncoder 없음)로 FAIL

- [ ] **Step 3: 구현**

```csharp
// 클라/Assets/Scripts/ProjectLucia/Audio/WavEncoder.cs
using System;
using System.IO;

namespace ProjectLucia.Audio
{
    /// <summary>float[-1,1] 샘플을 16-bit PCM 모노 WAV 바이트로 인코딩한다 (서버 /asr 업로드용).</summary>
    public static class WavEncoder
    {
        public static byte[] Encode(float[] samples, int sampleRate)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            int dataSize = samples.Length * 2;

            using var ms = new MemoryStream(44 + dataSize);
            using var w = new BinaryWriter(ms);
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + dataSize);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            w.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            w.Write(16);                    // fmt 청크 크기
            w.Write((short)1);              // PCM
            w.Write((short)1);              // 모노
            w.Write(sampleRate);
            w.Write(sampleRate * 2);        // byte rate
            w.Write((short)2);              // block align
            w.Write((short)16);             // bits
            w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            w.Write(dataSize);
            foreach (float s in samples)
            {
                float c = s < -1f ? -1f : (s > 1f ? 1f : s);
                w.Write((short)(c * short.MaxValue));
            }
            return ms.ToArray();
        }
    }
}
```

- [ ] **Step 4: 통과 확인** — EditMode 테스트 실행 → Expected: 신규 2개 포함 전부 PASS

- [ ] **Step 5: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\ProjectLucia
git add Assets/Scripts/ProjectLucia/Audio/WavEncoder.cs* Assets/Tests/EditMode/WavEncoderTests.cs*
git commit -m "feat(client): WavEncoder — 발화 float[]를 16bit PCM WAV로 (서버 업로드용)"
```

(`*`는 유니티 .meta 동반 커밋용 — 이후 모든 클라 커밋 동일)

### Task B2: VoicePipeline — SpeakerGate 제거 + Resume 쿨다운

**Files:**
- Modify: `클라/Assets/Scripts/ProjectLucia/Audio/VoicePipeline.cs`
- Delete: `클라/Assets/Scripts/ProjectLucia/Audio/SpeakerGate.cs` (+ .meta)
- Modify: `클라/Assets/Tests/EditMode/VoicePipelineTests.cs`

- [ ] **Step 1: 테스트 갱신 (실패 상태로)**

`VoicePipelineTests.cs`에서 SpeakerGate/verifier mock 관련 준비·검증을 제거하고 생성자를 `new VoicePipeline(vad, settings)`로 바꾼다. `UtteranceRejected`/`SpeakerScored` 검증 테스트는 삭제. 쿨다운 테스트를 추가:

```csharp
    [Test]
    public void Resume_Cooldown_Ignores_Audio_For_Configured_Samples()
    {
        // ResumeCooldownSeconds=0.4, SampleRate=16000 → 6400샘플 무시
        var pipeline = MakePipeline();   // 기존 헬퍼에서 gate 인자 제거된 버전
        pipeline.Suppress();
        pipeline.Feed(_silence, _silence.Length);   // 억제 정리
        pipeline.Resume();

        _fakeVad.ForceSpeech = true;                 // VAD가 즉시 발화로 판정해도
        pipeline.Feed(MakeSamples(6400), 6400);      // 쿨다운 내 오디오는 폐기
        Assert.IsFalse(_utteranceFired);

        pipeline.Feed(MakeSamples(1600), 1600);      // 쿨다운 경과 후는 정상 처리
        // (발화 방출은 VAD SpeechEnded까지 가야 하므로 여기선 VAD Process 호출 여부로 검증)
        Assert.IsTrue(_fakeVad.ProcessCalledAfterReset);
    }
```

(정확한 헬퍼/필드명은 기존 테스트 파일의 것을 재사용한다 — FakeVadModel 기반. 쿨다운 검증의 본질은 "쿨다운 구간 샘플은 `_vad.Process`에 전달되지 않고, 경과 후부터 전달된다"이다.)

- [ ] **Step 2: 실패 확인** — EditMode 실행 → Expected: 컴파일 오류(생성자 시그니처) FAIL

- [ ] **Step 3: 구현**

`VoicePipeline.cs` 변경:
- 생성자: `public VoicePipeline(StreamingVad vad, VoicePipelineSettings settings)` — `_gate` 필드·null 검사·`SpeakerGate` using 제거
- `UtteranceRejected`, `SpeakerScored` 이벤트와 발화 종료 시 게이트 판정 분기 제거 — `OnSpeechEnded`에서 곧장 `UtteranceReady?.Invoke(utterance)` (기존 "게이트 통과(또는 스킵)" 주석을 "VAD 발화 종료 시 방출"로 갱신)
- `VoicePipelineSettings`에 추가:

```csharp
        /// <summary>Resume 직후 이 시간 동안 입력을 무시한다 — TTS 재생 꼬리/잔향 유입 방지.</summary>
        public float ResumeCooldownSeconds = 0.4f;
```

- 쿨다운 구현 (`Feed` 억제 처리 바로 아래):

```csharp
        private int _cooldownSamplesLeft;    // 워커 스레드 전용
        private volatile bool _resumeRequested;

        public void Resume() { _resumeRequested = true; _suppressed = false; }
```

```csharp
            // Resume 직후 쿨다운: TTS 꼬리/잔향이 첫 청크로 들어오는 것을 막는다.
            // 플래그는 어느 스레드에서든 세워지고, 소비는 워커 스레드(Feed)에서만 한다.
            if (_resumeRequested)
            {
                _resumeRequested = false;
                _cooldownSamplesLeft = _cooldownSamplesTotal;
            }
            if (_cooldownSamplesLeft > 0)
            {
                _cooldownSamplesLeft -= count;
                return;
            }
```

(`_cooldownSamplesTotal = (int)(settings.ResumeCooldownSeconds * settings.SampleRate)`를 생성자에서 계산. `Reset()`에서 `_cooldownSamplesLeft = 0`.)

- `SpeakerGate.cs` 삭제 (Unity 에디터에서 삭제하거나 .cs+.meta 동시 삭제)
- 결선부(`StreamingSampleMic.SafeStartAsync`)의 speakerGate 생성·`UtteranceRejected`/`SpeakerScored` 구독은 다음 Task B4에서 함께 제거하므로, 이 Task에서는 **컴파일이 되도록 StreamingSampleMic의 해당 줄만 최소 수정** (게이트 생성 2줄 삭제, 생성자 인자 제거, `OnSpeakerScored` 구독/핸들러 삭제)

- [ ] **Step 4: 통과 확인** — EditMode 실행 → Expected: 전부 PASS
- [ ] **Step 5: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\ProjectLucia
git add Assets/Scripts/ProjectLucia/Audio/ Assets/Tests/EditMode/VoicePipelineTests.cs* Assets/Scripts/ProjectLucia/ThirdParty/Whisper/StreamingSampleMic.cs*
git rm Assets/Scripts/ProjectLucia/Audio/SpeakerGate.cs Assets/Scripts/ProjectLucia/Audio/SpeakerGate.cs.meta
git commit -m "refactor(client): VoicePipeline 화자 게이트 제거 + Resume 쿨다운 0.4초"
```

### Task B3: ServerClient — ASR 업로드/상태 조회

**Files:**
- Modify: `클라/Assets/Scripts/ProjectLucia/Server/ServerClient.cs`

- [ ] **Step 1: 구현** (HTTP 코루틴은 기존 EditMode 테스트 대상이 아님 — `UploadImagesAndSendChat` 선례와 동일하게 수동 검증 항목)

URL 구성부(`uploadImageUrl = ...` 줄 241 근처)에:

```csharp
            asrUrl = $"http://{ip}:{pt}/asr";
            asrStatusUrl = $"http://{ip}:{pt}/asr/status";
```

필드 선언부(줄 50 근처)에 `[SerializeField] private string asrUrl;`, `[SerializeField] private string asrStatusUrl;` 추가.

응답 DTO(기존 `UploadImageResponse` 옆):

```csharp
        [Serializable]
        public class AsrResponse
        {
            public bool ok;
            public string code;      // ok/silent/disabled/not_ready/error/non_korean
            public string text;
            public string language;
        }

        [Serializable]
        public class AsrStatusResponse
        {
            public bool enabled;
            public bool ready;
        }
```

공개 메서드 2개 (기존 이미지 업로드 코루틴과 같은 형태):

```csharp
        /// <summary>발화 WAV를 서버 /asr로 보내고 판정 결과를 콜백한다. 실패 시 null.</summary>
        public void RequestAsr(byte[] wavBytes, Action<AsrResponse> onDone)
        {
            StartCoroutine(CoRequestAsr(wavBytes, onDone));
        }

        private IEnumerator CoRequestAsr(byte[] wavBytes, Action<AsrResponse> onDone)
        {
            WWWForm form = new WWWForm();
            form.AddBinaryData("file", wavBytes, "utterance.wav", "audio/wav");
            using UnityWebRequest www = UnityWebRequest.Post(asrUrl, form);
            www.timeout = 20;   // 서버 내부 15초 타임아웃 + 여유
            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                if (SettingData.IsDebug) Debug.LogWarning($"[ASR] 요청 실패: {www.error}");
                onDone?.Invoke(null);
                yield break;
            }
            AsrResponse res = null;
            try { res = JsonUtility.FromJson<AsrResponse>(www.downloadHandler.text); }
            catch (Exception e) { if (SettingData.IsDebug) Debug.LogException(e); }
            onDone?.Invoke(res);
        }

        /// <summary>마이크 시작 게이트용 — 서버 ASR 설정/준비 상태 조회. 실패 시 null.</summary>
        public void RequestAsrStatus(Action<AsrStatusResponse> onDone)
        {
            StartCoroutine(CoRequestAsrStatus(onDone));
        }

        private IEnumerator CoRequestAsrStatus(Action<AsrStatusResponse> onDone)
        {
            using UnityWebRequest www = UnityWebRequest.Get(asrStatusUrl);
            www.timeout = 5;
            yield return www.SendWebRequest();
            if (www.result != UnityWebRequest.Result.Success) { onDone?.Invoke(null); yield break; }
            AsrStatusResponse res = null;
            try { res = JsonUtility.FromJson<AsrStatusResponse>(www.downloadHandler.text); }
            catch (Exception e) { if (SettingData.IsDebug) Debug.LogException(e); }
            onDone?.Invoke(res);
        }
```

(using 문에 `System`이 이미 있는지 확인, 없으면 추가.)

- [ ] **Step 2: 컴파일 확인** — `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -logFile "$env:TEMP\lucia-compile.log"` → 로그에 컴파일 오류 없음
- [ ] **Step 3: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\ProjectLucia
git add Assets/Scripts/ProjectLucia/Server/ServerClient.cs*
git commit -m "feat(client): ServerClient에 /asr 업로드·/asr/status 조회 추가"
```

### Task B4: StreamingSampleMic — 서버 인식으로 교체

**Files:**
- Modify: `클라/Assets/Scripts/ProjectLucia/ThirdParty/Whisper/StreamingSampleMic.cs`

- [ ] **Step 1: 구현**

1. **시작 게이트 교체** (`OnButtonPressed`의 검증 블록): `IsMatchedGPU`/`ResultGPUName`/`IsExistedWhisper` 검사를 제거하고 (Vad 존재 검사 `IsExistedVad`는 유지), 서버 상태 조회로 교체:

```csharp
                if (!SettingData.IsExistedVad)
                {
                    _actionManager.ErrorCharacterAction(2002, false);
                    return;
                }
                // 서버 ASR 준비 확인 — 꺼짐/미기동이면 시작하지 않는다
                bool? asrOk = null;
                GameManager.Instance.ServerClient.RequestAsrStatus(s =>
                    asrOk = (s != null && s.enabled && s.ready));
                while (asrOk == null) await Task.Yield();
                if (asrOk != true)
                {
                    _actionManager.ErrorCharacterAction(2001, false);   // 코드 재사용: "인식 준비 안 됨"
                    return;
                }
```

(에러 코드 2001의 캐릭터 대사가 Whisper 모델 문구라면 SQL 시드/액션 문구를 "서버 음성인식이 꺼져 있거나 준비되지 않았습니다"로 갱신 — `grep -rn "2001" 클라/Assets/Scripts 서버/Core/sql*.py`로 위치 확인. `GameManager.Instance.ServerClient` 접근자가 없으면 기존 접근 방식(`FindFirstObjectByType<ServerClient>()` 또는 GameManager 프로퍼티 추가) 중 GameManager 프로퍼티 방식으로 통일.)

2. **모델 로드 제거** (`SafeStartAsync`): `whisper.InitModel()`/`verifierTask` 병렬 로드 블록 삭제 → VAD 어댑터 로드만 남김. `SafeStopAsync`의 `whisper.UnloadModel()`/`speakerVerifier.UnloadModel()` 블록 삭제.

3. **전사 교체** (`TranscribeAsync` → 이름 유지, 내용 교체):

```csharp
        private async Task TranscribeAsync(float[] audio)
        {
            if (_isDestroyed || _isAppQuitting || !_isRunning) return;

            byte[] wav = WavEncoder.Encode(audio, microphoneRecord.Frequency);
            ServerClient.AsrResponse res = null;
            bool done = false;
            GameManager.Instance.ServerClient.RequestAsr(wav, r => { res = r; done = true; });
            while (!done) await Task.Yield();

            if (_isDestroyed || !_isRunning) return;
            if (res == null || res.code == "error" || res.code == "not_ready")
            {
                if (SettingData.IsDebug) Debug.LogWarning($"[ASR] 인식 실패: {res?.code ?? "network"}");
                return;   // 이 발화만 버리고 계속 청취 (Suppress 안 함)
            }
            if (res.code != "ok")
            {
                if (SettingData.IsDebug) Debug.Log($"[ASR] 무시({res.code}): lang={res.language}");
                return;   // silent / non_korean / disabled — 잡음 취급
            }

            if (SettingData.IsDebug) Debug.Log($"[ASR] 발화 전사: {res.text}");
            string clean = TranscriptFilter.Clean(res.text);
            if (clean == null) return;
            // (이하 기존 코드 그대로 — Suppressed 검사, 웨이크워드, SuppressListening, ProcessInput)
        }
```

4. 필드 정리: `whisper`, `speakerVerifier` 필드와 `_whisperManager` 참조 제거 (`_whisperManager.isRecording` 대입은 이 클래스의 `IsRunning`만으로 대체 — `isRecording` 참조처를 `grep -rn "WhisperManager" 클라/Assets/Scripts`로 확인해 함께 정리, 전체 삭제는 Task B5).
5. using 정리: `ProjectLucia.ThirdParty.Whisper.Runtime` 계열 제거.

- [ ] **Step 2: EditMode 테스트 + 컴파일 확인** — Expected: 전부 PASS, 컴파일 오류 없음 (WhisperManager 참조가 남아 있으면 이 단계에서 걸린다 — Task B5 예고 목록에 기록)
- [ ] **Step 3: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\ProjectLucia
git add Assets/Scripts/ProjectLucia/ThirdParty/Whisper/StreamingSampleMic.cs* Assets/Scripts/ProjectLucia/GUI/*
git commit -m "feat(client): 발화 전사를 whisper 로컬 추론에서 서버 /asr 호출로 교체"
```

### Task B5: Whisper·ASV 클라 잔재 일괄 제거 + 유틸 이동

**Files:**
- Move: `클라/Assets/Scripts/ProjectLucia/ThirdParty/Whisper/Runtime/Utils/MicrophoneRecord.cs` → `클라/Assets/Scripts/ProjectLucia/AudioBridge/MicrophoneRecord.cs`
- Move: `클라/Assets/Scripts/ProjectLucia/ThirdParty/Whisper/Runtime/Utils/MainThreadDispatcher.cs` → `클라/Assets/Scripts/ProjectLucia/AudioBridge/MainThreadDispatcher.cs`
- Move: `클라/Assets/Scripts/ProjectLucia/ThirdParty/Whisper/StreamingSampleMic.cs` → `클라/Assets/Scripts/ProjectLucia/AudioBridge/StreamingSampleMic.cs`
- Delete: `클라/Assets/Scripts/ProjectLucia/ThirdParty/Whisper/` 폴더 잔여 전체, `클라/Assets/Scripts/ProjectLucia/ThirdParty/VAD/`의 ASV 관련 파일은 유지 대상과 구분(아래), `SpeakerVerifierORT.cs`, `SpeakerVerifierAdapter.cs`
- Modify: `SettingController.cs`, `DropdownManager.cs`, `AudioModelDownloader.cs`, `SettingData.cs`, `SystemInformation.cs`, `UISettingEnums.cs`, `MicrophoneRecord.cs`(ASV 인스펙터 필드), `GameManager.cs`

- [ ] **Step 1: 이동 (GUID 보존)**

**반드시 .cs와 .meta를 쌍으로 이동**한다 (GUID가 보존되어야 MainScene의 컴포넌트 참조가 살아남는다 — 씬 베이크 함정 기록 2026-08-11 참조):

```powershell
cd C:\Users\USERNAME\Documents\GitHub\ProjectLucia\Assets\Scripts\ProjectLucia
foreach ($f in @("Runtime\Utils\MicrophoneRecord", "Runtime\Utils\MainThreadDispatcher", "StreamingSampleMic")) {
  $name = Split-Path $f -Leaf
  Move-Item "ThirdParty\Whisper\$f.cs" "AudioBridge\$name.cs"
  Move-Item "ThirdParty\Whisper\$f.cs.meta" "AudioBridge\$name.cs.meta"
}
```

이동 후 세 파일의 namespace를 `ProjectLucia.AudioBridge`로 바꾸고, 참조하는 쪽 using을 갱신한다 (`grep -rn "ThirdParty.Whisper" Assets/Scripts`가 0건이 될 때까지).
MicrophoneRecord가 Whisper Runtime 유틸(AudioUtils 등)을 참조하면 해당 유틸도 같은 방식으로 AudioBridge/로 이동한다 (참조 없는 유틸은 삭제).

- [ ] **Step 2: 삭제**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\ProjectLucia
git rm -r Assets/Scripts/ProjectLucia/ThirdParty/Whisper
git rm Assets/Scripts/ProjectLucia/ThirdParty/Whisper.meta
git rm Assets/Scripts/ProjectLucia/AudioBridge/SpeakerVerifierAdapter.cs Assets/Scripts/ProjectLucia/AudioBridge/SpeakerVerifierAdapter.cs.meta
git rm -r "Assets/StreamingAssets/Vad/DetectVoice"   # 목소리 등록 샘플 (+.meta)
```

`SpeakerVerifierORT.cs`는 ThirdParty/Whisper/ 안에 있으므로 폴더 삭제에 포함된다. libwhisper 네이티브 플러그인 위치를 `Get-ChildItem 클라/Assets -Recurse -Filter "*whisper*"`로 찾아 DLL·플러그인 폴더도 git rm. `ThirdParty/VAD/`(SileroVadOnnxModel, WavImporter)는 **유지**.

- [ ] **Step 3: 설정·UI 잔재 정리**

각 파일에서 아래를 제거/갱신 (앵커는 `grep -rn "Whisper\|SpeakerVerif\|useSpeakerVerification\|asvDecisionSeconds\|IsExistedWhisper\|SetWhisperModel" Assets/Scripts` 결과 전수):
- `SettingData.cs`: `IsExistedWhisper`, `SetWhisperModel` 등 Whisper 전용 상태 제거 (`IsExistedVad`, `VadModelPath`는 유지)
- `SettingController.cs`: `WhisperModelInquiry`/`CoWhisperModelInquiry`와 Whisper 드롭다운 저장/복원 줄, Whisper using 3줄 제거
- `DropdownManager.cs`: `SetWhisperModelAfterDownload`와 WhisperModel 드롭다운 결선 제거
- `UISettingEnums.cs`: `DropDownEnum.WhisperModel` 항목 제거 — **enum 순서가 씬의 드롭다운 배열 인덱스와 결합돼 있으므로**, 뒤 항목들의 인덱스가 밀리지 않게 기존 항목 순서를 확인하고, 밀린다면 씬 쪽 배열도 함께 갱신 (씬 수정이 필요한 경우 에디터에서 1회 수동 — 코드로 씬을 고치지 않는다는 기존 원칙 유지)
- `AudioModelDownloader.cs`: Whisper 모델 다운로드(`DownloadWhisperSetRoutine`, `WhisperUrls`/`WhisperSha1` 참조, q8/q5 변형 로직) 제거 — VAD 모델 다운로드는 유지
- `SystemInformation.cs`: `SystemModelVramCheck`(Whisper VRAM 검사) 제거
- `MicrophoneRecord.cs`: `useSpeakerVerification`, `asvDecisionSeconds` 인스펙터 필드 제거
- `GameManager.cs`: `WhisperManager` 프로퍼티 제거, `ServerClient` 프로퍼티 확인/추가

- [ ] **Step 4: EditMode 테스트 + 컴파일 확인** — Expected: 전부 PASS. `grep -rn "Whisper" Assets/Scripts --include="*.cs"`가 0건 (WavImporter 등 VAD 폴더 제외 확인)
- [ ] **Step 5: 에디터 씬 확인 (수동)** — Unity 에디터에서 MainScene 열기 → StreamingSampleMic/MicrophoneRecord 컴포넌트가 Missing Script 없이 살아 있는지, 인스펙터의 whisper/speakerVerifier 슬롯이 사라졌는지 확인. Missing이 있으면 GUID 이동 실수 — 되돌리고 Step 1 재수행
- [ ] **Step 6: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\ProjectLucia
git add Assets/Scripts Assets/StreamingAssets Assets/Scenes
git commit -m "refactor(client): whisper.cpp·ASV 일괄 제거, 마이크/디스패처는 AudioBridge로 이동"
```

### Task B6: TTS 재생 경로 전수 조사 → Suppress 누락 보완

**Files:**
- Modify: 조사 결과에 따름 (예상: `클라/Assets/Scripts/ProjectLucia/Status/ActionManager.cs`, 알림 처리부)

- [ ] **Step 1: 전수 조사**

Run: `cd 클라/ ; grep -rn "PlayAudio\|AudioSource\|clip.*Play\|ResponseTextEnd" Assets/Scripts --include="*.cs" | grep -v Tests`
→ 캐릭터 음성이 재생되는 모든 경로를 나열하고, 각 경로가 재생 시작 전 `SuppressListening()` → 종료 시 `ResumeListening()`(또는 `ResponseTextEnd(true)`) 쌍을 갖는지 표로 기록한다. 알림(notification)·에러 캐릭터 발화(`ErrorCharacterAction`)가 특히 의심 지점.

- [ ] **Step 2: 누락 보완** — 누락 경로마다 재생 시작 직전 `GameManager.Instance.StreamingSampleMic?.SuppressListening()`, 재생 완료 콜백에 `ResumeListening()` 추가. 마이크 미가동 시에는 두 호출 다 no-op(`_pipeline == null`)이므로 무조건 호출해도 안전하다.
- [ ] **Step 3: EditMode 테스트 + 컴파일 확인** — Expected: 전부 PASS
- [ ] **Step 4: 커밋**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\ProjectLucia
git add Assets/Scripts
git commit -m "fix(client): TTS 재생 전 경로에 Suppress/Resume 쌍 보장 (에코 방어)"
```

### Task B7: 통합 수동 스모크 (전체 완결 확인)

**Files:** 없음 (검증 전용 — 스펙 "수동 스모크" 절 그대로)

- [ ] **Step 1:** 서버 기동(음성인식 켬) + 유니티 에디터 플레이 → 마이크 버튼 → 실발화 → 캐릭터 응답까지 전체 흐름 1회
- [ ] **Step 2:** TTS 응답 재생 중 마이크에 스피커 소리 유입 없는지 (VAD 인디케이터 미반응 + 재생 종료 0.4초 내 오탐 없음)
- [ ] **Step 3:** 서버 음성인식 끔 → 유니티 마이크 버튼 → 에러 캐릭터 액션 확인
- [ ] **Step 4:** 음성인식 탭에서 1.7B 다운로드 → 모델 1.7b로 변경 → 재시작 → 인식 1회
- [ ] **Step 5:** GPU 변경 1회, 일괄 다운로드에 Asr 포함 확인 (Models/Asr/0.6b 삭제 후 일괄 실행)
- [ ] **Step 6:** 웨이크워드(IsCallNow) 모드에서 호출명 포함/미포함 발화 각 1회
- [ ] **Step 7:** 이상 없으면 메모리/스펙의 미결 항목 갱신 후 종료. 이상 발견 시 systematic-debugging으로 원인 규명 후 해당 Task 수정

---

## 계획 셀프 리뷰 기록

- 스펙 커버리지: 설정/탭/다운로드(A1·A3·A6), 상시 인스턴스(A4), 판정 6분기(A5), 클라 교체(B3·B4), ASV 제거(B2·B5), Whisper 제거·이동(B5), 에코 방어 쿨다운(B2)·전수 조사(B6), 테스트(각 Task)·수동 스모크(A7·B7) — 전 항목 매핑 확인
- 타입 일치: AsrResponse.code 값 6종 = 서버 판정 코드 6종, build_asr_args = 스모크 실측 인자, ResumeCooldownSeconds 0.4 = 스펙 확정값
- 알려진 유의점: ① 홈 리포 git은 상대 경로 필수·전체 스캔 금지 ② 유니티 파일 이동은 .meta 동반(GUID 보존) ③ downloads.py의 HfApi 지연 import 관례 유지 ④ UISettingEnums 인덱스-씬 결합 주의
