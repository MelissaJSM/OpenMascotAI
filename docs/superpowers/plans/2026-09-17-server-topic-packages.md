# 서버 주제 패키지 재배치·큰 파일 분할 — 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-09-17-server-topic-packages-design.md` — `Core/ai`·`Core/server`에 흩어진 주제를 `llm`·`speech`·`emotion`·`jarvis`·`observe`·`memory` 패키지로 옮기고 1,000줄급 파일 5개를 책임별로 나눈다. 동작 변경 0.

**Architecture:** 층 패키지(db·runtime·hardware·LlamaCpp·manager·server)는 유지, 주제 패키지 6개 신설, `Core/ai` 삭제. 이동은 `git mv` + 공용 import 재작성 스크립트, 분할은 정의를 통째로 옮기고 패키지 `__init__` 재수출로 공개 이름을 유지. 매 태스크 pytest 전체(2,479 passed·2 skipped)가 게이트.

**Tech Stack:** Python 3.13(conda `ProjectLucia`), pytest, pyflakes 3.4.

**공통 명령** (Git Bash, 작업 디렉터리 `OpenMascotAI_Server`):
- `PY=/c/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`, `SRV=/c/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI/OpenMascotAI_Server`, `SCRATCH`=세션 스크래치패드.
- 게이트: `cd "$SRV" && "$PY" -m pytest -q -p no:cacheprovider 2>&1 | tail -2` → `2479 passed, 2 skipped`(경고 1건은 jieba의 pkg_resources — 무시). 수집 수 확인: `"$PY" -m pytest --co -q 2>/dev/null | tail -1` → `2481 tests collected`.
- pyflakes: `"$PY" -m pyflakes Core openmascotai.py`.
- 잔재 검색: `grep -rn "Core\.ai\b\|Core/ai/" Core tests Ui scripts devtools README.md --include=*.py --include=*.md --include=*.js`.
- **테스트 폴더 규칙**: `tests/<pkg>/`에 `__init__.py`가 있는지 먼저 본다(`ls tests/ai/__init__.py`). 있으면 새 폴더에도 빈 `__init__.py`를 만들고, 없으면 만들지 않는다(같은 파일명이 두 폴더에 있으면 rootdir 충돌이 나므로 `--co`로 확인).
- 커밋 메시지는 한국어, 끝에 두 줄:
  `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>`
  `Claude-Session: https://claude.ai/code/session_01NLQ4oT5SdbTtQkJqopncSC`

**이동·분할의 공통 규칙**
1. 파일 이동은 항상 `git mv`. 파일 머리 주석 `# Core/ai/xxx.py`는 새 경로로 고친다.
2. 정의를 다른 파일로 옮길 때는 **본문·주석·데코레이터를 한 글자도 바꾸지 않고** 잘라 붙인다. 필요한 import만 새 파일 상단에 추가하고, 원본에서 더는 안 쓰는 import는 지운다(pyflakes로 확인).
3. 테스트가 `monkeypatch.setattr(module, "name", …)`로 바꾸는 이름은 **호출부가 그 모듈의 속성으로 조회**해야 한다. 분할로 호출부와 정의가 다른 모듈로 갈라지면, 호출부는 `from X import name`이 아니라 `import X` 후 `X.name(...)`으로 부른다(또는 테스트의 patch 대상을 정의 모듈로 옮긴다 — 둘 중 하나를 고르고 테스트가 통과함을 확인).
4. 한 태스크 안에서 "이동 → 게이트 → 커밋", "분할 → 게이트 → 커밋"을 나눠 커밋한다(문제가 나면 되돌릴 단위).

---

### Task 1: 준비 — import 재작성 스크립트·pyflakes 정리·BOM

**Files:**
- Create: `$SCRATCH/rewrite_imports.py` (저장소에 넣지 않는다)
- Modify: `Core/manager/db_service.py:16`, `Core/manager/supervisor.py:16`, `Core/manager/update/service.py:26`, `Core/ai/web_tools.py:25-27`, `Core/ai/llm_prompts.py:272`, `Core/server/handlers/chat.py:243`, `Core/server/handlers/__init__.py`, BOM 파일 2개

- [x] **Step 1: 재작성 스크립트 작성** — `$SCRATCH/rewrite_imports.py`:

```python
"""모듈 경로 재작성: python rewrite_imports.py <root> OLD=NEW [OLD=NEW ...]
- 점 경로(Core.ai.memory)를 문자열·import 어디서든 단어 경계로 치환한다.
- `from Core.ai import memory [as X]` 꼴은 `from Core.memory import facts as memory` 꼴로 바꾼다(로컬 이름 유지).
대상: <root> 아래 *.py, *.md (docs/superpowers 제외, __pycache__ 제외)."""
import os, re, sys

root = sys.argv[1]
pairs = [a.split("=", 1) for a in sys.argv[2:]]
# 긴 경로부터(접두 겹침 방지)
pairs.sort(key=lambda p: -len(p[0]))

def rewrite(text):
    for old, new in pairs:
        # 1) from <oldpkg> import <name> [as alias]
        opkg, _, oname = old.rpartition(".")
        npkg, _, nname = new.rpartition(".")
        pat = re.compile(r"^(\s*)from\s+" + re.escape(opkg) + r"\s+import\s+" + re.escape(oname) + r"(\s+as\s+(\w+))?\s*(#.*)?$", re.M)
        def _sub(m):
            alias = m.group(3) or (oname if nname != oname else None)
            s = f"{m.group(1)}from {npkg} import {nname}"
            if alias and alias != nname:
                s += f" as {alias}"
            if m.group(4):
                s += "  " + m.group(4)
            return s
        text = pat.sub(_sub, text)
        # 2) 점 경로 그대로(문자열·import Core.ai.x as y·monkeypatch 문자열)
        text = re.sub(r"(?<![\w.])" + re.escape(old) + r"(?![\w])", new, text)
    return text

changed = 0
for dp, dn, fn in os.walk(root):
    if "__pycache__" in dp or os.sep + "superpowers" in dp or ".git" in dp:
        continue
    for f in fn:
        if not f.endswith((".py", ".md")):
            continue
        p = os.path.join(dp, f)
        with open(p, encoding="utf-8-sig") as fh:
            src = fh.read()
        out = rewrite(src)
        if out != src:
            with open(p, "w", encoding="utf-8", newline="") as fh:
                fh.write(out)
            changed += 1
            print("rewrote", os.path.relpath(p, root))
print("files changed:", changed)
```

`<root>`는 `OpenMascotAI_Server`. 스크립트는 파일을 `utf-8-sig`로 읽어 BOM을 없앤 채 다시 쓴다(줄바꿈은 그대로).

- [x] **Step 2: pyflakes 정리** — `"$PY" -m pyflakes Core openmascotai.py`의 지적을 하나씩:
  - `db_service.py:16` `export_snapshot`·`import_db` 미사용 import 삭제(다른 곳에서 `db_service.export_snapshot`처럼 재수출로 쓰는지 `grep -rn "db_service\.\(export_snapshot\|import_db\)" Core tests Ui`로 먼저 확인 — 쓰이면 남기고 `# noqa: F401` 대신 `__all__`에 올린다).
  - `supervisor.py:16` `init_server_settings` 동일 절차.
  - `update/service.py:26` `ui_join`·`ui_str` 동일 절차.
  - `web_tools.py:25-27` `server_config` 3중 import → 1줄.
  - `llm_prompts.py:272` 미사용 `now` 삭제(대입 우변에 부수효과가 없는지 확인).
  - `chat.py:243` 자리표시자 없는 f-string → 일반 문자열.
  - `handlers/__init__.py`: 재수출 8개를 `__all__ = [...]`로 선언하고 `# noqa: F401` 주석은 지운다.
  Run: `"$PY" -m pyflakes Core openmascotai.py | wc -l` → `0`.

- [x] **Step 3: BOM 제거** — `grep -rl $'^\xEF\xBB\xBF' --include=*.py Core openmascotai.py tests` 로 찾은 파일을 스크립트로 다시 쓴다. **주의**: 읽기·쓰기를 한 리스트 컴프리헨션 안에서 `open(p,'w',...).write(open(p,encoding='utf-8-sig').read())` 형태로 쓰면 안 된다 — `open(p, 'w', ...)`가 인자 평가 순서상 `.read()`보다 먼저 실행되어 파일을 0바이트로 잘라 버린 뒤에 읽으므로 내용을 통째로 날린다(실제로 겪은 버그, 2026-09-17 리뷰). 반드시 두 단계로 나눠 읽기를 먼저 끝낸다:
  ```python
  # Write/스크립트로 실행 — 절대 read와 write를 한 표현식에 묶지 않는다.
  for p in files:
      data = open(p, encoding="utf-8-sig").read()   # 1) 먼저 전체를 읽는다
      open(p, "w", encoding="utf-8", newline="").write(data)  # 2) 그 다음에 연다·쓴다
  ```
  다시 grep → 0.

- [x] **Step 4: 게이트** — pytest `2479 passed`.

- [x] **Step 5: 커밋** — `chore(server): pyflakes 0건·재수출 __all__·BOM 제거 (3차 정리 1단계 준비)`.

---

### Task 2: `Core/speech/`·`Core/emotion/` 신설

**Files:**
- Move: `Core/ai/asr.py`→`Core/speech/asr.py`, `Core/ai/tts_client.py`→`Core/speech/tts_client.py`, `Core/ai/speaker.py`→`Core/speech/speaker.py`, `Core/server/speaker_store.py`→`Core/speech/speaker_store.py`, `Core/server/audio_store.py`→`Core/speech/audio_store.py`, `Core/ai/emotion_analyzer.py`→`Core/emotion/analyzer.py`, `Core/ai/onnx_classifier.py`→`Core/emotion/onnx_classifier.py`, `Core/ai/onnx_device.py`→`Core/emotion/onnx_device.py`
- Create: `Core/speech/__init__.py`, `Core/emotion/__init__.py` (헤더 주석 3줄만)
- Tests move: `tests/ai/test_asr*.py`·`test_tts*`·`test_speaker*`·`tests/server/test_speaker_store*`·`test_audio_store*` → `tests/speech/`; `tests/ai/test_emotion*`·`test_onnx*` → `tests/emotion/` (실제 파일명은 `ls tests/ai tests/server | grep -i "asr\|tts\|speaker\|audio_store\|emotion\|onnx"`로 확인)

- [x] **Step 1: 이동**

```bash
cd "$SRV" && mkdir -p Core/speech Core/emotion
git mv Core/ai/asr.py Core/speech/asr.py; git mv Core/ai/tts_client.py Core/speech/tts_client.py; git mv Core/ai/speaker.py Core/speech/speaker.py
git mv Core/server/speaker_store.py Core/speech/speaker_store.py; git mv Core/server/audio_store.py Core/speech/audio_store.py
git mv Core/ai/emotion_analyzer.py Core/emotion/analyzer.py; git mv Core/ai/onnx_classifier.py Core/emotion/onnx_classifier.py; git mv Core/ai/onnx_device.py Core/emotion/onnx_device.py
printf '# ──────────────────────────────────────────────────────────────────────────────\n# Core/speech — 음성 입출력·화자: ASR·TTS 클라이언트·화자 검증·음성 파일 저장\n# ──────────────────────────────────────────────────────────────────────────────\n' > Core/speech/__init__.py
printf '# ──────────────────────────────────────────────────────────────────────────────\n# Core/emotion — 감정 분류(ONNX)\n# ──────────────────────────────────────────────────────────────────────────────\n' > Core/emotion/__init__.py
```

- [x] **Step 2: import 재작성**

```bash
"$PY" "$SCRATCH/rewrite_imports.py" "$SRV" Core.ai.asr=Core.speech.asr Core.ai.tts_client=Core.speech.tts_client Core.ai.speaker=Core.speech.speaker Core.server.speaker_store=Core.speech.speaker_store Core.server.audio_store=Core.speech.audio_store Core.ai.emotion_analyzer=Core.emotion.analyzer Core.ai.onnx_classifier=Core.emotion.onnx_classifier Core.ai.onnx_device=Core.emotion.onnx_device
grep -rn "emotion_analyzer\|speaker_store\|audio_store\|onnx_device\|onnx_classifier\|tts_client\|Core\.ai\.asr\|Core\.ai\.speaker" Core tests devtools --include=*.py | grep -v "Core\.speech\|Core\.emotion" | grep "import\|Core\." | head
```
남는 줄(예: `from Core.server.handlers import …` 안의 재수출, 상대 import)은 손으로 고친다. 이동한 파일 8개의 머리 주석 경로도 고친다.

- [x] **Step 3: 테스트 이동** — 해당 테스트를 `git mv`로 `tests/speech/`·`tests/emotion/`에 옮기고(테스트 폴더 규칙 참고), `--co -q | tail -1` → `2481 tests collected`.

- [x] **Step 4: 게이트** — pytest `2479 passed`.

- [x] **Step 5: 커밋** — `refactor(server): Core/speech·Core/emotion 패키지 신설 — ASR·TTS·화자·음성 파일·감정 분류 이동`.

---

### Task 3: `Core/llm/` 신설 (파일 통째 이동)

**Files:**
- Move: `Core/ai/llm_handler.py`→`Core/llm/handler.py`, `Core/ai/llm_prompts.py`→`Core/llm/prompts.py`, `Core/ai/providers/`→`Core/llm/providers/`(디렉터리째), `Core/ai/usage_ledger.py`→`Core/llm/usage_ledger.py`, `Core/ai/context_guard.py`→`Core/llm/context_guard.py`, `Core/ai/rag_search.py`→`Core/llm/rag_search.py`, `Core/ai/web_tools.py`→`Core/llm/web_tools.py`, `Core/ai/sentence_splitter.py`→`Core/llm/sentence_splitter.py`
- Create: `Core/llm/__init__.py` (헤더 주석)
- Tests move: `tests/ai/test_llm_*`·`test_providers*`·`test_usage_ledger*`·`test_context_guard*`·`test_rag*`·`test_web_tools*`·`test_sentence_splitter*`·`tests/ai/providers/` 등 → `tests/llm/` (실제 목록은 `ls tests/ai`로 확인; 이 태스크가 끝나면 `tests/ai`에는 jarvis·memory 테스트만 남아야 한다)

- [x] **Step 1: 이동** — `git mv` 8건 + `__init__.py`. `providers/` 안의 상대 import(`from . import base` 등)는 그대로 동작한다.

- [x] **Step 2: import 재작성**

```bash
"$PY" "$SCRATCH/rewrite_imports.py" "$SRV" Core.ai.llm_handler=Core.llm.handler Core.ai.llm_prompts=Core.llm.prompts Core.ai.providers=Core.llm.providers Core.ai.usage_ledger=Core.llm.usage_ledger Core.ai.context_guard=Core.llm.context_guard Core.ai.rag_search=Core.llm.rag_search Core.ai.web_tools=Core.llm.web_tools Core.ai.sentence_splitter=Core.llm.sentence_splitter
grep -rn "llm_handler\|llm_prompts\|Core\.ai\.providers\|usage_ledger\|context_guard\|rag_search\|web_tools\|sentence_splitter" Core tests devtools --include=*.py | grep "import" | grep -v "Core\.llm" | head
```
주의: `from Core.ai import llm_prompts` → 스크립트가 `from Core.llm import prompts as llm_prompts`로 바꾼다(로컬 이름 유지). 문자열 patch 대상 `"Core.ai.llm_handler"`·`"Core.ai.rag_search.run_ddgs_search"`·`"Core.ai.providers.registry.active"`도 점 경로 치환으로 함께 바뀐다 — `grep -rn '"Core\.ai\.' tests`로 잔재 0 확인.

- [x] **Step 3: 테스트 이동** — `tests/llm/`로 `git mv`, `--co` 2481 확인.

- [x] **Step 4: 게이트·커밋** — pytest `2479 passed`. 커밋 `refactor(server): Core/llm 패키지 신설 — LLM 호출·프롬프트·프로바이더·웹 도구 이동`.

---

### Task 4: `Core/llm/handler.py` 분할 → `client.py`·`payload.py`·`handler.py`

**Files:**
- Create: `Core/llm/client.py`, `Core/llm/payload.py`
- Modify: `Core/llm/handler.py` (1,164줄 → 약 330줄)
- Tests: `tests/llm/test_llm_handler*.py` 등에서 monkeypatch 대상 경로 조정

- [x] **Step 1: 어떤 이름을 테스트가 patch하는지 목록화**

```bash
grep -rhoE "(llm_handler|handler)\.[_A-Za-z]+" tests | sort | uniq -c | sort -rn
grep -rn "monkeypatch.setattr(.*llm_handler\|patch(\"Core.llm.handler" tests | head -40
```
결과를 메모해 두고 Step 4에서 규칙 3을 적용한다.

- [x] **Step 2: `client.py` 생성** — 스펙 §3.1 표의 정의를 순서대로 잘라 붙인다: `_llm_auth_headers`·`_provider`·`_chat_url`·`_request_headers`·`_execution_lock`·`_log_usage`·`_close_response`·`_backoff`·`_post_checked`·`_call_llama_server`·`LLMCancelled`·`_call_llama_server_cancellable`·`_abort_response_socket`·`_stream_llm_sse_deltas`·`_stream_llm_sse`·`_local_health_status`·`check_llm_backend_status`·`reset_grammar_support`·`_grammar_rejected`·`_payload_without_grammar`·`_stream_llm_sse_deltas_with_retry`. 이들이 쓰는 모듈 상수(예: 재시도 횟수·타임아웃·`_grammar_supported` 같은 모듈 상태 변수)도 함께 옮긴다(`grep -n "^[A-Z_a-z]* = " Core/llm/handler.py`로 상수 목록을 뽑아 각 정의가 참조하는 것만). 헤더 주석: `# Core/llm/client.py — llama-server/API HTTP 호출·SSE 스트림·재시도·취소`.

- [x] **Step 3: `payload.py` 생성** — `InputTypeValue`·`_auto_tokenizer_cls`·`init_tokenizer`·`reset_lora_override_cache`·`_configured_lora_ids`·`_lora_off_adapters`·`_strip_reasoning_tags`·`_ThinkFilter`·`_jpeg_image_part`·`_encode_image_part`·`_message_text`·`_attach_images`·`_warmup_jpeg_bytes`·`build_warmup_payload`·`warmup_llm`·`_prepare_llm_payload` + 이들이 쓰는 상수·토크나이저 모듈 상태. `warmup_llm`이 `client`의 호출 함수를 쓰면 `from Core.llm import client` 후 `client._call_llama_server(...)`.

- [x] **Step 4: `handler.py` 정리** — 남는 것: `_execute_llm_request`·`generate_llm_response`·`generate_chat_response_stream`·`stream_plain_response`·`run_memory_request`·`run_jarvis_turn`·`_ToolCallAssembler`·`stream_jarvis_turn`. 상단에 `from Core.llm import client, payload`를 두고, 옮겨 간 이름은 `client.xxx`·`payload.xxx`로 부른다. **호환 재수출**: 다른 모듈이 `llm_handler.InputTypeValue`·`llm_handler.init_tokenizer`·`llm_handler.warmup_llm`·`llm_handler.check_llm_backend_status`·`llm_handler.LLMCancelled`·`llm_handler.reset_lora_override_cache`·`llm_handler.reset_grammar_support`·`llm_handler.build_warmup_payload`처럼 쓰는 이름은 `grep -rhoE "llm_handler\.[_A-Za-z]+" Core tests devtools | sort -u`로 뽑아 handler.py 상단에 `from Core.llm.client import LLMCancelled, check_llm_backend_status, reset_grammar_support  # 재수출` / `from Core.llm.payload import InputTypeValue, init_tokenizer, warmup_llm, ...` 로 유지하고 `__all__`에 올린다. 단, 테스트가 `monkeypatch.setattr(llm_handler, "_stream_llm_sse_deltas", …)`처럼 **사설 이름을 patch**하는 경우는 재수출로 해결되지 않는다(handler가 `client._stream_llm_sse_deltas`를 호출하므로 patch가 안 먹는다) → 그 테스트의 patch 대상을 `Core.llm.client`로 바꾼다.

- [x] **Step 5: `_prepare_llm_payload` 단계 분할**(payload.py, 114줄) — 함수 안의 연속 블록을 단계 헬퍼로: 예를 들어 `_resolve_generation_params(...)`(온도·토큰 상한·슬롯), `_apply_lora_fields(payload, use_lora, lora_off)`, `_apply_tools_and_grammar(payload, tools, json_schema, grammar)`, `_finalize_messages(messages, image_paths, use_think)`. 나누는 기준: 단계 사이에 넘어가는 값이 3개 이하. 로그 문구·키 이름·순서는 그대로.

- [x] **Step 6: 게이트** — pytest `2479 passed`, pyflakes 0.

- [x] **Step 7: 커밋 2건** — (분할) `refactor(llm): handler를 client(HTTP·SSE)·payload(조립·이미지·LoRA)·handler(공개 API)로 분할`, (단계) `refactor(llm): _prepare_llm_payload 단계 분할`.

---

### Task 5: `Core/memory/` 신설·분할

**Files:**
- Move: `Core/ai/memory.py`→`Core/memory/facts.py`, `Core/server/memory_worker.py`→`Core/memory/worker.py`, `Core/manager/memory_service.py`→`Core/memory/service.py`
- Create: `Core/memory/__init__.py`, `Core/memory/extract.py`
- Tests: `tests/ai/test_memory*.py`·`tests/server/test_memory_worker*.py`·`tests/manager/test_memory_service*.py` → `tests/memory/`

- [x] **Step 1: 이동 + 재작성**

```bash
mkdir -p Core/memory && git mv Core/ai/memory.py Core/memory/facts.py && git mv Core/server/memory_worker.py Core/memory/worker.py && git mv Core/manager/memory_service.py Core/memory/service.py
printf '# ──────────────────────────────────────────────────────────────────────────────\n# Core/memory — 사실 기억: 블록 조립(facts)·추출(extract)·백그라운드 워커(worker)·관리 API 동기 작업(service)\n# ──────────────────────────────────────────────────────────────────────────────\n' > Core/memory/__init__.py
"$PY" "$SCRATCH/rewrite_imports.py" "$SRV" Core.ai.memory=Core.memory.facts Core.server.memory_worker=Core.memory.worker Core.manager.memory_service=Core.memory.service
```
`from Core.ai import memory as memory_mod` → `from Core.memory import facts as memory_mod`, `import Core.ai.memory as memory`(service.py) → `import Core.memory.facts as memory`가 된다. 게이트 → 커밋 `refactor(server): Core/memory 패키지 신설 — 사실 기억 모듈·워커·관리 서비스 이동`.

- [x] **Step 2: `extract.py` 분리** — `facts.py`에서 스펙 §3.4의 추출 쪽 정의(`EXTRACT_JSON_SCHEMA`·`EXTRACT_SYSTEM_PROMPT`·`build_extract_messages`·`sanitize_fact_content`·`validate_patch`·`_note_batch_failure`·`_parse_log_time`·`_attach_lead_ins`·`run_pending_extraction`)를 `extract.py`로 옮긴다. `extract.py`는 `from Core.memory import facts`로 상수(`FACT_CATEGORIES`·`LEAD_IN_*`·`BACKGROUND_EVENT_*`)를 쓴다. `worker.py`·`service.py`·`server/handlers/chat.py`·`manager/routes/memory.py`·테스트가 옮긴 이름을 `facts.xxx`로 부르던 곳을 `extract.xxx`로 바꾼다(`grep -rn "memory_mod\.\|facts\.\|memory\." Core tests | grep -E "run_pending_extraction|validate_patch|build_extract_messages|sanitize_fact_content|EXTRACT_"`). 규칙 3(monkeypatch)을 확인.

- [x] **Step 3: 게이트·커밋** — pytest `2479 passed`, pyflakes 0. 커밋 `refactor(memory): facts(읽기·블록)와 extract(추출·패치) 분리`.

---

### Task 6: `Core/observe/` 신설·`handle_observe` 단계 분할

**Files:**
- Move: `Core/server/observe_gate.py`→`Core/observe/gate.py`, `observe_guard.py`→`guard.py`, `observe_lookup.py`→`lookup.py`, `observe_timeline.py`→`timeline.py`, `frame_gate.py`→`frame_gate.py`, `Core/server/handlers/observe.py`→`Core/observe/handler.py`, `Core/server/handlers/notification.py`→`Core/observe/notification.py`
- Create: `Core/observe/__init__.py`, `Core/observe/support.py`
- Modify: `Core/server/handlers/__init__.py`(재수출 경로), `Core/server/app.py:47`, `Core/server/ws_loop.py:24`
- Tests: `tests/server/test_ws_observe*.py`·`test_observe_*`·`test_ws_notification*`·`test_frame_gate*` → `tests/observe/`; `tests/db/test_db_isolation.py`·`tests/server/test_server_logging.py`·`tests/server/test_ws_notification.py`의 `handlers.observe`·`handlers.notification` patch 대상은 `Core.observe.handler`·`Core.observe.notification`으로

- [x] **Step 1: 이동 + 재작성**

```bash
mkdir -p Core/observe
for p in gate guard lookup timeline; do git mv Core/server/observe_$p.py Core/observe/$p.py; done
git mv Core/server/frame_gate.py Core/observe/frame_gate.py
git mv Core/server/handlers/observe.py Core/observe/handler.py; git mv Core/server/handlers/notification.py Core/observe/notification.py
printf '# ──────────────────────────────────────────────────────────────────────────────\n# Core/observe — 리얼톡: 프레임 게이트·관찰·발화 예산·검색·타임라인·알림 반응\n# ──────────────────────────────────────────────────────────────────────────────\n' > Core/observe/__init__.py
"$PY" "$SCRATCH/rewrite_imports.py" "$SRV" Core.server.observe_gate=Core.observe.gate Core.server.observe_guard=Core.observe.guard Core.server.observe_lookup=Core.observe.lookup Core.server.observe_timeline=Core.observe.timeline Core.server.frame_gate=Core.observe.frame_gate Core.server.handlers.observe=Core.observe.handler Core.server.handlers.notification=Core.observe.notification
```
손으로: `handlers/__init__.py`의 `from Core.server.handlers.observe import handle_observe` → `from Core.observe.handler import handle_observe`(notification도), `app.py`의 `from Core.server.handlers import observe as observe_handler` → `from Core.observe import handler as observe_handler`, 테스트의 `handlers.observe` 속성 접근(`monkeypatch.setattr(handlers.observe, …)`) → `from Core.observe import handler as observe_handler` 후 `observe_handler`. `grep -rn "handlers\.observe\|handlers\.notification" Core tests` → 0.

**순환 import 주의**: `handlers/__init__.py`가 `handle_observe`/`handle_notification`을 계속 재수출하면 `Core.observe.handler`/`Core.observe.notification`이 `Core.server.handlers.common`을 import할 때 `Core.server.handlers.__init__` → `Core.observe.handler`로 되돌아오는 순환이 생겨 `Core.observe.handler`를 단독 import하면 부분초기화 `ImportError`가 난다(다른 모듈이 먼저 `Core.server.ws_loop`를 import해 우연히 동작할 뿐). 그러니 이 재수출은 만들지 말고, `Core/server/ws_loop.py`가 `from Core.observe.handler import handle_observe`·`from Core.observe.notification import handle_notification`으로 **직접** import하게 한다(`handlers/__init__.py`의 `__all__`·재수출 목록에는 이 둘을 넣지 않는다). `app.py`의 `observe_handler` import는 다른 `Core.*` import들 옆 제자리에 둔다(ws_loop보다 먼저 와도 상관없다 — 순환이 없으므로 순서 의존성이 사라진다). Task 완료 뒤 회귀 가드로 `tests/observe/test_import_standalone.py`(`import Core.observe.handler`/`Core.observe.notification`이 단독으로 성공하는지 서브프로세스로 확인)를 추가한다.

- [x] **Step 2: 게이트·커밋** — pytest `2479 passed`. 커밋 `refactor(server): Core/observe 패키지 신설 — 리얼톡 게이트·검색·타임라인·핸들러·알림 이동`.

- [x] **Step 3: `support.py` 분리** — `_lookup_cached`·`_scrub_pass`·`_fetch_speak_memory_block`·`_since_text`를 `support.py`로(순수 보조; `handler.py`는 `from Core.observe import support`로 부른다). 테스트가 이 넷을 patch하는지 `grep -rn "_lookup_cached\|_scrub_pass\|_fetch_speak_memory_block\|_since_text" tests`로 확인해 규칙 3 적용.

- [x] **Step 4: `handle_observe` 단계 분할** (같은 모듈 안) — 먼저 함수를 읽고 단계 경계를 적는다(예상: ① 입력·상태 준비 ② 프레임 게이트 판정+로그 ③ 관찰 LLM(`run_observe`)+타임라인 갱신 ④ 발화 가능 판단(예산·쿨다운·continued) ⑤ 검색(lookup) ⑥ 발화 LLM(`run_speak`)+`<pass>` 처리 ⑦ TTS 합성·전송·기록). 공유 상태를 `@dataclass class _Tick`(tick_started·client_id·image_id·image_path·state·gate·timeline·last_spoken·last_ask·stats·level·lookup_enabled·cancel_ev·frame_sent·bg_turn)로 묶고, 각 단계를 `async def _stage_gate(t, websocket, data) -> Optional[Decision]`처럼 모듈 함수로 꺼낸다. `nonlocal frame_sent`는 `t.frame_sent = True`로. `try/except/finally`의 경계(특히 catch-all의 `error:internal` 프레임 보장과 `is_processing` 해제)는 `handle_observe`에 남긴다. LLM·감정·TTS 호출(`generate_llm_response`·`analyze_emotion`·`text_to_speech`·`store_wav`)은 이 모듈의 전역 이름으로만 부른다(테스트 patch). 완료 뒤 `handle_observe` 본문은 80줄 이하, 각 단계 함수 70줄 이하.

- [x] **Step 5: 게이트·커밋** — pytest `2479 passed`, pyflakes 0. 커밋 `refactor(observe): handle_observe를 틱 컨텍스트 + 단계 함수 7개로 분할`.

---

### Task 7: `Core/jarvis/` 신설·`jarvis_tools` 분할

**Files:**
- Move: `Core/ai/jarvis_tools.py`→`Core/jarvis/catalog.py`, `Core/server/tool_waiter.py`→`Core/jarvis/tool_waiter.py`
- Create: `Core/jarvis/__init__.py`(재수출), `Core/jarvis/risk.py`, `Core/jarvis/schema.py`, `Core/jarvis/parse.py`, `Core/jarvis/say.py`
- Tests: `tests/ai/test_jarvis_tools*.py`·`tests/server/test_tool_waiter*.py` → `tests/jarvis/`

- [x] **Step 1: 이동** — `git mv` 2건. `__init__.py`는 일단 헤더 주석 + `from Core.jarvis.catalog import *  # 임시`가 아니라, **명시 목록**: 아래 Step 2에서 뽑은 공개 이름을 `from Core.jarvis.catalog import (build_tools, build_web_tools, risk_for, validate_args, parse_tool_calls, ToolCall, get_tool, SERVER_TOOLS, CATALOG, category_allowed, MAX_OUTPUT_CHARS, ROUTINE_MAX_STEPS, saved_routine_names, new_call_id, SAY_MAX_CHARS, DEFAULT_SAY, TOOL_SAY, default_say, estimate_tools_tokens, format_args, TOOL_SUMMARY_PREFIX, summarize_calls, CATEGORIES, DEFAULT_ALLOW, RISK_GROUPS, ToolSpec)`와 `__all__`.

- [x] **Step 2: 호출부 재작성** — 호출부는 모두 `import Core.ai.jarvis_tools as jt|jarvis_tools` 꼴이다. 스크립트 매핑 `Core.ai.jarvis_tools=Core.jarvis`로 돌리면 `import Core.jarvis as jt`가 되고 `jt.build_tools` 등은 `__init__` 재수출로 그대로 동작한다. 테스트가 쓰는 이름을 전수 확인: `grep -rhoE "\b(jt|jarvis_tools)\.[_A-Za-z]+" tests devtools Core | sort -u` — 목록에 있는데 `__init__`에 없는 이름(사설 `_write_risk` 등)은 그 테스트에서 `from Core.jarvis import catalog`(분할 뒤엔 해당 서브모듈)로 직접 가져오게 고친다. `Core.server.tool_waiter=Core.jarvis.tool_waiter`도 함께.

- [x] **Step 3: 게이트·커밋** — pytest `2479 passed`. 커밋 `refactor(server): Core/jarvis 패키지 신설 — 도구 카탈로그·왕복 대기표 이동`.

- [x] **Step 4: 분할** — 스펙 §3.3 표대로 `catalog.py`에서 `risk.py`·`schema.py`·`parse.py`·`say.py`를 잘라 낸다. 의존: `risk.py`(import 없음) ← `catalog.py`(`from Core.jarvis.risk import _close_app_risk, …`) ← `schema.py`(`from Core.jarvis import catalog`; `risk_for`는 여기) ← `parse.py`·`say.py`(필요한 것만). `__init__.py`의 재수출을 각 서브모듈로 갈라 쓴다. 테스트의 사설 이름 import를 새 서브모듈로.

- [x] **Step 5: `_write_risk` 표 분리** — 해당 없음(3줄 함수). "212줄"은 측정 스크립트가 다음 `def`가 나올 때까지(뒤에 이어지는 모듈 상수·다른 함수까지)를 몸통으로 잰 착시였다 — 실제 `_write_risk`는 `append` 여부만 보는 조건문 한 줄짜리 3줄 함수라 상수 표로 뺄 경로·확장자·키워드가 없다(2026-09-17 리뷰로 확인).

- [x] **Step 6: 게이트·커밋** — pytest `2479 passed`, pyflakes 0. 커밋 `refactor(jarvis): 도구 정의(catalog)·위험 판정(risk)·스키마/검증(schema)·파싱(parse)·안내 문구(say)로 분할`.

---

### Task 8: `handlers/chat.py` 분할 → `chat_support.py` + `Core/jarvis/turn.py`·긴 함수 단계 분할

**Files:**
- Create: `Core/server/handlers/chat_support.py`, `Core/jarvis/turn.py`
- Modify: `Core/server/handlers/chat.py` (1,026줄 → 약 380줄)
- Tests: `tests/server/test_ws_chat_jarvis*.py`·`test_ws_chat_web_tools.py` 등의 patch 대상 조정

- [x] **Step 1: `chat_support.py`** — chat.py에서 `_log_llm_reply`·`_context_tokens`·`_existing_image_paths`·`_start_memory_worker`·`_finalize_chat`·`_capture_followup`·`_clamp_int`·`_as_float`를 옮긴다. chat.py는 `from Core.server.handlers import chat_support as cs` 후 `cs._finalize_chat(...)`로 부른다(테스트가 `chat._finalize_chat`·`chat._start_memory_worker`를 patch하면 규칙 3: patch 대상을 `chat_support`로 옮긴다 — `grep -rn "setattr(chat\|handlers.chat\b" tests`).

- [x] **Step 2: `Core/jarvis/turn.py`** — `_tool_message`부터 `_run_jarvis_chat_streaming`까지(427-1026행, 스펙 §3.2)를 옮긴다. 상단 import: `from Core.server.handlers import chat_support as cs`, `from Core import jarvis`(카탈로그·파서), `from Core.jarvis import tool_waiter`, `from Core.llm import handler as llm_handler` 등 실제 필요한 것. chat.py는 `from Core.jarvis import turn as jarvis_turn` 후 `jarvis_turn._run_jarvis_chat(...)`·`jarvis_turn._run_jarvis_chat_streaming(...)`. 테스트가 `chat._dispatch_tool_batch`·`chat._request_tool_result` 등을 patch하면 `Core.jarvis.turn`으로.

- [x] **Step 3: 게이트·커밋** — pytest `2479 passed`. 커밋 `refactor(server): 채팅 핸들러에서 자비스 턴(jarvis/turn)과 공용 지원(chat_support) 분리`.

- [x] **Step 4: 단계 분할** — (a) `_handle_chat_streaming`(145줄)의 내부 `producer`(131줄): 문장 분리기·TTS 합성·세그먼트 방출 단계를 `_produce_segments(...)`류의 모듈 함수 2~4개로. (b) `turn.py`의 `_run_jarvis_chat_streaming`(126줄)의 `producer`도 같은 방식. (c) `_dispatch_tool_batch`(99줄): 서버 도구/클라 도구 분기·결과 메시지 조립·요약을 헬퍼로. 클로저 변수는 작은 컨텍스트 객체나 인자로. 로그·프레임 순서 불변.

- [x] **Step 5: 게이트·커밋** — pytest `2479 passed`, pyflakes 0. 커밋 `refactor(chat): 스트리밍 producer·자비스 스트리밍·도구 배치를 단계 함수로 분할`.

---

### Task 9: `server_config._apply`·`parse_ref_audio_overrides` 단계 분할

**Files:**
- Modify: `Core/runtime/server_config.py`

- [x] **Step 1: `_apply`(113줄)** — 설정 dict → 모듈 전역 반영 함수. 섹션별(LLM·TTS·ASR·관찰·자비스·API…)로 `_apply_<section>(data)` 헬퍼로 나눈다. 키 이름·기본값·순서 불변.
- [x] **Step 2: `parse_ref_audio_overrides`(110줄)** — 파싱 단계(문자열/JSON 정규화 → 항목 검증 → 결과 조립)로 헬퍼 2~3개.
- [x] **Step 3: 게이트·커밋** — pytest `2479 passed`(server_config 테스트 132건이 이 파일을 잠근다). 커밋 `refactor(runtime): server_config._apply·parse_ref_audio_overrides 단계 분할`.

---

### Task 10: 마무리 — `Core/ai` 삭제·루트 테스트 정리·문서·게이트

**Files:**
- Delete: `Core/ai/__init__.py`(+빈 폴더), `tests/ai/`(비어 있어야 함)
- Move: 루트 `tests/test_*.py` 16개(스펙 §2 마지막 문단 배정)
- Modify: `OpenMascotAI_Server/CLAUDE.md` 3번, `OpenMascotAI_Server/README.md` 구조 절·121행, `devtools/dataset/README.md`
- Modify: `docs/superpowers/specs/2026-09-17-server-topic-packages-design.md` 상태 줄

- [x] **Step 1: 잔재 확인·삭제**

```bash
ls Core/ai tests/ai   # 각각 __init__.py(또는 빈 폴더)만 남아야 한다
git rm -q Core/ai/__init__.py; rmdir Core/ai 2>/dev/null; [ -f tests/ai/__init__.py ] && git rm -q tests/ai/__init__.py; rmdir tests/ai 2>/dev/null
grep -rn "Core\.ai\b\|Core/ai/" Core tests Ui scripts devtools README.md --include=*.py --include=*.md --include=*.js   # → 0건
```

- [x] **Step 2: 루트 테스트 이동** — `git mv tests/test_llamacpp_*.py tests/llamacpp/`(폴더 신설), `tests/test_dataset_*.py tests/test_web_autosearch_battery.py tests/test_observe_probe.py → tests/devtools/`, `tests/test_web_ui_static.py → tests/manager/`, `tests/test_requirements_*.py tests/test_openmascotai.py tests/test_model_registrys.py tests/test_repackage_gptsovits.py → tests/runtime/`. 테스트 안의 상대 경로(`Path(__file__).parent / ".."`류)가 있으면 한 단계 더 올린다(`grep -n "__file__" <파일>`). `manual_*.py`·`wavgen.py`·`conftest.py`는 루트에 둔다. **`tests/ai/`에 남아 있는 llama.cpp 관련 4개**(`test_gpu_config.py`·`test_mmproj.py`·`test_model_autoselect.py`·`test_server_args.py` — GPU 설정·mmproj·모델 자동 선택·서버 인자 검사로 llamacpp 주제이지 ai 잔재가 아니다)도 `git mv`로 `tests/llamacpp/`에 옮긴다(Step 1의 "tests/ai에는 __init__.py만 남아야 한다" 전제를 이 네 파일이 깬다). `--co` 2481 확인.

- [x] **Step 3: 문서** — CLAUDE.md 3번: `Core/ 하위는 층 패키지(db·hardware·runtime·manager·LlamaCpp·server)와 주제 패키지(llm·speech·emotion·jarvis·observe·memory)로 나뉜다. 새 모듈은 주제가 있으면 주제 패키지에, 없으면 층 패키지에 두고, 최상위 Core/에는 __version__.py만 남긴다.` README 구조 절을 실제 `find Core -maxdepth 1 -type d` 결과로 갱신하고 `Core/ai/jarvis_tools.py` 참조를 `Core/jarvis/catalog.py`로.

- [x] **Step 4: 게이트 전부**
  1. pytest `2479 passed, 2 skipped`.
  2. pyflakes 0.
  3. 저장소 루트에서 `"$PY" -m pytest scripts/i18n -q` 통과.
  4. 실서버 기동 스모크: `cd "$SRV" && "$PY" openmascotai.py` 를 백그라운드로 띄우고(기존 실행 중인 서버가 있으면 먼저 확인 — 포트 충돌 시 이 단계는 건너뛰고 사용자에게 보고), 30초 안에 관리 서버 헬스(URL은 `grep -rn "health" Core/manager/routes/*.py | head`로 확인)가 200, 메인 서버 로그에 기동 완료 문구가 찍히는지 본 뒤 프로세스를 종료한다. 로그에 `ImportError`·`ModuleNotFoundError` 0건.

- [x] **Step 5: 스펙 상태 줄** — `- 상태: 구현 완료(2026-09-17) — pytest 2,479·pyflakes 0·i18n·기동 스모크 OK.` 커밋 `docs(server): 3차 정리 1단계 완료 — Core/ai 삭제·테스트 폴더 정리·구조 문서 갱신`.
