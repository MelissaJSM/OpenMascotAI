# 필터 탭 + KoElectra 라우터/감정분석 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 감정분석 모델을 7클래스(중립 포함)·UI 선택 경로 로드로 교체하고, KoElectra 검색분류 라우터를 채팅 파이프라인에 도입하며, 두 모델의 경로/GPU 설정을 관리하는 "필터" 탭과 SQL 영속화를 추가한다.

**Architecture:** 접근 A — 기존 모듈 확장 + `Core/intent_router.py` 신규. 디바이스(GPU on/off + 인덱스)는 `server_config.FILTER`를 감정분석·라우터가 공유. `rag_search.py`는 카테고리를 인자로 받는 순수 ddgs 실행기로 축소(커밋 `1c3cb372` 복원 + extract 카테고리 추가). 라우팅은 모델 단독 판정(키워드 필터 없음), 이미지 입력 시 라우터 생략.

**Tech Stack:** Python, PyQt5(.ui XML), transformers/torch(KoELECTRA), FastAPI, MySQL, ddgs, pytest

**Spec:** `docs/superpowers/specs/2026-07-16-filter-tab-koelectra-design.md`

---

## ⚠️ 리포지토리 주의사항 (모든 태스크 공통)

- **홈 디렉터리 전체가 git 리포 루트다.** `git add .`/`-A`/`commit -a` **절대 금지** — 반드시 cwd(`C:\Users\USERNAME\Documents\GitHub\Lucia_backup`) 기준 상대 경로로만 `git add`.
- `git commit`은 타임아웃 300초 이상으로 실행. 타임아웃이 나도 `git log -1`로 성공 여부부터 확인(이미 성공한 경우 많음).
- `git status`는 전체 대신 경로 한정(`git status -- .`).
- `config.json`은 평문 비밀번호가 든 gitignore 파일 — 절대 커밋 금지.
- 커밋 메시지 끝에 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>` 추가.
- 테스트 실행: 프로젝트 루트에서 `python -m pytest tests/<파일> -v` (PyQt 테스트 포함 전체는 `python -m pytest tests/ -q`).

---

## 파일 구조

| 파일 | 작업 | 책임 |
|---|---|---|
| `Core/server_config.py` | 수정 | `FILTER` 설정 클래스 신설 + `_apply()` 매핑 |
| `Core/emotion_analyzer.py` | 재작성 | UI 선택 경로 로드, argmax 판정, FILTER 디바이스, neutral 폴백 |
| `Core/intent_router.py` | 신규 | IntentRouter 클래스 + 싱글턴 `get_router()`/`classify()` |
| `Core/rag_search.py` | 재작성 | 카테고리 인자 순수 ddgs 실행기 + extract 처리 |
| `Core/llm_handler.py` | 수정 | `_build_chat_messages`에서 라우터 판정 → 검색/생략 |
| `Core/sql.py` | 수정 | 필터 컬럼 6개 추가(fetch/save/default/스키마 보정) |
| `Ui/ws_server.py` | 수정 | 워밍업에 라우터 로드 추가 |
| `Ui/untitled.ui` | 수정 | "필터" 탭 신설(TTS 옆), 감정 위젯 이동, 라우터/GPU 위젯 추가 |
| `Ui/controllers.py` | 수정 | MODEL_ROUTER, 필터 GPU 셋업/토글, `_apply_filter_ui`, 저장/불러오기 |
| `tests/test_server_config.py` | 수정 | FILTER 설정 테스트 추가 |
| `tests/test_emotion_analyzer.py` | 신규 | argmax/매핑/폴백/디바이스 테스트 |
| `tests/test_intent_router.py` | 신규 | 노이즈 가드/폴백 테스트 |
| `tests/test_rag_search.py` | 신규(복원) | 카테고리 디스패치 + extract 테스트 |
| `tests/test_llm_handler.py` | 수정 | 라우터 분기 테스트 추가 |
| `tests/test_sql_filter.py` | 신규 | 필터 컬럼 fetch/스키마 보정 테스트 |
| `tests/test_controllers.py` | 수정 | `_apply_filter_ui` 테스트 + 기존 fake에 filter stub 추가 |

---

### Task 1: `server_config.FILTER` 설정 클래스

**Files:**
- Modify: `Core/server_config.py` (EMOTION 클래스 아래 ~96행, `_apply()` ~151행)
- Test: `tests/test_server_config.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_server_config.py` 끝에 추가:

```python
def test_filter_settings_defaults(restore_config_after):
    """필터(감정분석/검색분류 공통) 설정 기본값: 라우터 경로 없음, CPU 모드, GPU 0번."""
    server_config._apply({})
    assert server_config.FILTER.LOCATION_ROUTER == ""
    assert server_config.FILTER.ROUTER_NAME == ""
    assert server_config.FILTER.FILTER_USE_GPU is False
    assert server_config.FILTER.GPU_FILTER == 0


def test_filter_settings_loaded_from_config(restore_config_after):
    server_config._apply({
        "LOCATION_ROUTER": "D:/models/koelectra-router",
        "ROUTER_NAME": "model.safetensors",
        "FILTER_USE_GPU": True,
        "GPU_FILTER": 1,
    })
    assert server_config.FILTER.LOCATION_ROUTER == "D:/models/koelectra-router"
    assert server_config.FILTER.ROUTER_NAME == "model.safetensors"
    assert server_config.FILTER.FILTER_USE_GPU is True
    assert server_config.FILTER.GPU_FILTER == 1
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `python -m pytest tests/test_server_config.py -v -k filter`
Expected: FAIL — `AttributeError: module 'Core.server_config' has no attribute 'FILTER'`

- [ ] **Step 3: 구현**

`Core/server_config.py`의 `class EMOTION` 바로 아래에 추가:

```python
class FILTER:
    """필터(감정분석 + 검색분류 라우터) 공통 설정.
    두 모델은 같이 on/off 되고 같은 디바이스에서 구동된다."""
    LOCATION_ROUTER: str = ""   # 검색분류 모델 폴더 경로
    ROUTER_NAME: str = ""       # 검색분류 모델 파일명
    FILTER_USE_GPU: bool = False  # False면 CPU 모드
    GPU_FILTER: int = 0           # 사용할 GPU 인덱스
```

`_apply()`의 `# EMOTION` 블록 바로 아래에 추가:

```python
    # FILTER (감정분석/검색분류 공통 디바이스 + 라우터 모델 경로)
    FILTER.LOCATION_ROUTER = data.get("LOCATION_ROUTER", "")
    FILTER.ROUTER_NAME = data.get("ROUTER_NAME", "")
    FILTER.FILTER_USE_GPU = bool(data.get("FILTER_USE_GPU", False))
    FILTER.GPU_FILTER = int(data.get("GPU_FILTER", 0))
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_server_config.py -v`
Expected: 전체 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/server_config.py tests/test_server_config.py
git commit -m "feat: add FILTER config class for emotion/router shared device settings

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 2: `Core/sql.py` 필터 컬럼 6개

**Files:**
- Modify: `Core/sql.py` (`fetch_tts_settings` 뒤에 fetch 신설, `_fix_schema`, `save_command`, `insert_default_server_settings`)
- Test: `tests/test_sql_filter.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_sql_filter.py` 신규 생성:

```python
from types import SimpleNamespace

from Core.sql import MySQLManager

FILTER_COLUMNS = (
    "emotion_location", "emotion_model_file",
    "router_location", "router_model_file",
    "filter_use_gpu", "gpu_filter",
)


class FakeCursor:
    """실행된 쿼리를 기록하는 커서 대역."""

    def __init__(self, row=None):
        self.queries = []
        self._row = row

    def execute(self, query, params=None):
        self.queries.append(query)

    def fetchone(self):
        return self._row

    def close(self):
        pass


def _make_db(monkeypatch, cursor):
    db = MySQLManager()
    monkeypatch.setattr(db, "_cursor", lambda dictionary=True: cursor)
    monkeypatch.setattr(db, "close", lambda: None)
    db.connection = SimpleNamespace(commit=lambda: None, rollback=lambda: None)
    return db


def test_fetch_filter_settings_selects_all_filter_columns(monkeypatch):
    cursor = FakeCursor(row={c: "" for c in FILTER_COLUMNS})
    db = _make_db(monkeypatch, cursor)

    result = db.fetch_filter_settings()

    assert result is not None
    query = cursor.queries[0]
    for col in FILTER_COLUMNS:
        assert col in query, f"fetch_filter_settings가 {col} 컬럼을 조회하지 않습니다"


def test_fix_schema_adds_filter_columns(monkeypatch):
    cursor = FakeCursor()
    db = _make_db(monkeypatch, cursor)

    db._fix_schema()

    all_sql = "\n".join(cursor.queries)
    for col in FILTER_COLUMNS:
        assert f"ADD COLUMN {col}" in all_sql, f"_fix_schema가 {col} 컬럼을 추가하지 않습니다"


def test_save_command_includes_filter_columns(monkeypatch):
    """save_command의 UPSERT 쿼리에 필터 컬럼과 값이 모두 포함되어야 한다."""
    captured = {}

    class CapturingCursor(FakeCursor):
        def execute(self, query, params=None):
            captured["query"] = query
            captured["params"] = params

    cursor = CapturingCursor()
    db = _make_db(monkeypatch, cursor)

    assert db.save_command() is True
    for col in FILTER_COLUMNS:
        assert col in captured["query"]
    # 컬럼 수(id 제외)와 placeholder 수가 일치해야 한다
    n_cols = captured["query"].split("VALUES")[0].count(",")  # id 뒤의 콤마 수 == 나머지 컬럼 수
    n_placeholders = captured["query"].split("VALUES")[1].split("ON DUPLICATE")[0].count("%s")
    assert n_cols == n_placeholders
    assert len(captured["params"]) == n_placeholders
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `python -m pytest tests/test_sql_filter.py -v`
Expected: FAIL — `AttributeError: 'MySQLManager' object has no attribute 'fetch_filter_settings'`

- [ ] **Step 3: 구현**

**(a)** `Core/sql.py`의 `fetch_tts_settings` 메서드 뒤에 추가:

```python
    def fetch_filter_settings(self):
        """serverSettings 테이블에서 필터(감정분석/검색분류) 관련 설정을 가져옵니다."""
        cur = self._cursor(dictionary=True)
        if cur is None:
            print("❌ MySQL 연결 실패로 설정을 불러올 수 없습니다.")
            return None

        try:
            query = """ \
                    SELECT emotion_location, \
                           emotion_model_file, \
                           router_location, \
                           router_model_file, \
                           filter_use_gpu, \
                           gpu_filter \
                    FROM serverSettings LIMIT 1; \
            """
            cur.execute(query)
            result = cur.fetchone()
            cur.close()
            self.close()
            return result
        except Error as e:
            print(f"❌ 필터 설정 가져오기 실패: {e}")
            self.close()
            return None
```

**(b)** `_fix_schema()`의 `# 3. LLM 모델 경로 컬럼 추가` 블록 뒤( `self.connection.commit()` 앞)에 추가:

```python
            # 4. 필터(감정분석/검색분류) 관련 컬럼 추가
            for ddl in (
                "ALTER TABLE serverSettings ADD COLUMN emotion_location VARCHAR(500) DEFAULT '';",
                "ALTER TABLE serverSettings ADD COLUMN emotion_model_file VARCHAR(255) DEFAULT '';",
                "ALTER TABLE serverSettings ADD COLUMN router_location VARCHAR(500) DEFAULT '';",
                "ALTER TABLE serverSettings ADD COLUMN router_model_file VARCHAR(255) DEFAULT '';",
                "ALTER TABLE serverSettings ADD COLUMN filter_use_gpu TINYINT(1) DEFAULT 0;",
                "ALTER TABLE serverSettings ADD COLUMN gpu_filter INT DEFAULT 0;",
            ):
                try:
                    cur.execute(ddl)
                except Exception:
                    pass
```

**(c)** `save_command()`의 SQL 문자열 수정 — 3군데:

- 컬럼 목록: `tts_top_k, tts_top_p, tts_temperature, tts_repetition_penalty, tts_speed_factor, tts_language)` →
  `tts_top_k, tts_top_p, tts_temperature, tts_repetition_penalty, tts_speed_factor, tts_language, \`
  `emotion_location, emotion_model_file, router_location, router_model_file, filter_use_gpu, gpu_filter)`
- VALUES 마지막 행: `%s, %s, %s, %s, %s, %s) ON DUPLICATE KEY` →
  `%s, %s, %s, %s, %s, %s, \`
  `%s, %s, %s, %s, %s, %s) ON DUPLICATE KEY`
- ON DUPLICATE 마지막: `tts_language = VALUES(tts_language);` →

```
                  tts_language = VALUES(tts_language), \
                  emotion_location = VALUES(emotion_location), \
                  emotion_model_file = VALUES(emotion_model_file), \
                  router_location = VALUES(router_location), \
                  router_model_file = VALUES(router_model_file), \
                  filter_use_gpu = VALUES(filter_use_gpu), \
                  gpu_filter = VALUES(gpu_filter); \
```

`values` 튜플 끝(`server_config.TTS.TTS_LANGUAGE` 뒤)에 추가:

```python
            server_config.EMOTION.LOCATION_EMOTION,
            server_config.EMOTION.EMOTION_NAME,
            server_config.FILTER.LOCATION_ROUTER,
            server_config.FILTER.ROUTER_NAME,
            1 if server_config.FILTER.FILTER_USE_GPU else 0,
            int(server_config.FILTER.GPU_FILTER),
```

**(d)** `insert_default_server_settings()`도 같은 방식으로: 컬럼 목록 끝에 6개 컬럼 추가, VALUES에 `%s` 6개 추가, values 튜플 끝에 (c)와 동일한 6개 값 추가.

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_sql_filter.py -v`
Expected: 3개 모두 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/sql.py tests/test_sql_filter.py
git commit -m "feat: persist filter (emotion/router) settings in serverSettings table

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 3: 감정분석 모듈 재작성 (7클래스, UI 경로, argmax)

**Files:**
- Rewrite: `Core/emotion_analyzer.py`
- Test: `tests/test_emotion_analyzer.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_emotion_analyzer.py` 신규 생성:

```python
from types import SimpleNamespace

import pytest
import torch

import Core.emotion_analyzer as ea
import Core.server_config as server_config


class FakeEncoding(dict):
    def to(self, device):
        return self


class FakeTokenizer:
    def __call__(self, texts, **kwargs):
        return FakeEncoding()


class FakeModel:
    """지정한 logits와 id2label을 돌려주는 감정 모델 대역 (7클래스)."""

    def __init__(self, logits, id2label):
        self.config = SimpleNamespace(id2label=id2label)
        self._logits = logits

    def __call__(self, **enc):
        return SimpleNamespace(logits=torch.tensor([self._logits]))


ID2LABEL_7 = {0: "기쁨", 1: "분노", 2: "상처", 3: "불안", 4: "당황", 5: "슬픔", 6: "중립"}


@pytest.fixture
def loaded_fake_model(monkeypatch):
    def _install(logits):
        monkeypatch.setattr(ea, "emotion_model", FakeModel(logits, ID2LABEL_7))
        monkeypatch.setattr(ea, "emotion_tokenizer", FakeTokenizer())
        monkeypatch.setattr(ea, "_device", "cpu")
    return _install


def test_analyze_emotion_uses_pure_argmax(loaded_fake_model):
    """스펙: neutral_threshold 없이 최고 확률 라벨을 그대로 쓴다.
    최고 확률이 0.6 미만(7클래스 균등 근처)이어도 argmax 라벨이 나와야 한다."""
    # softmax 후 기쁨이 1등이지만 확률은 0.6에 못 미치는 logits
    loaded_fake_model([1.0, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5])
    assert ea.analyze_emotion("오늘 합격했어!") == "happy"


def test_analyze_emotion_maps_new_neutral_label(loaded_fake_model):
    """새 7클래스 모델의 '중립' 라벨이 neutral로 매핑되어야 한다."""
    loaded_fake_model([0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 5.0])
    assert ea.analyze_emotion("안녕하세요") == "neutral"


def test_analyze_emotion_threshold_parameter_removed():
    """회귀 방지: 임계값 판정 방식은 완전히 제거되어야 한다."""
    import inspect
    params = inspect.signature(ea.analyze_emotion).parameters
    assert "neutral_threshold" not in params


def test_analyze_emotion_falls_back_to_neutral_when_unconfigured(monkeypatch):
    """모델 경로 미설정이면 로드 시도 후 neutral을 돌려주고 죽지 않아야 한다."""
    monkeypatch.setattr(ea, "emotion_model", None)
    monkeypatch.setattr(ea, "emotion_tokenizer", None)
    monkeypatch.setattr(ea, "_load_failed", False)
    monkeypatch.setattr(server_config.EMOTION, "LOCATION_EMOTION", "")

    assert ea.analyze_emotion("아무 문장") == "neutral"
    assert ea._load_failed is True  # 다음 호출부터는 로드 재시도 없이 즉시 폴백


def test_analyze_emotion_return_all_scores_sorted(loaded_fake_model):
    loaded_fake_model([0.0, 0.0, 0.0, 0.0, 0.0, 3.0, 5.0])
    scores = ea.analyze_emotion("문장", return_all_scores=True)
    assert scores[0]["label"] == "중립"
    assert scores[1]["label"] == "슬픔"
    assert len(scores) == 7


def test_resolve_filter_device_cpu_when_gpu_off(monkeypatch):
    monkeypatch.setattr(server_config.FILTER, "FILTER_USE_GPU", False)
    assert ea.resolve_filter_device() == "cpu"


def test_resolve_filter_device_uses_selected_gpu_index(monkeypatch):
    monkeypatch.setattr(server_config.FILTER, "FILTER_USE_GPU", True)
    monkeypatch.setattr(server_config.FILTER, "GPU_FILTER", 1)
    monkeypatch.setattr(ea.torch.cuda, "is_available", lambda: True)
    assert ea.resolve_filter_device() == "cuda:1"


def test_resolve_filter_device_cpu_when_cuda_missing(monkeypatch):
    """GPU on이어도 CUDA가 실제로 없으면 CPU로 안전하게 내려간다."""
    monkeypatch.setattr(server_config.FILTER, "FILTER_USE_GPU", True)
    monkeypatch.setattr(ea.torch.cuda, "is_available", lambda: False)
    assert ea.resolve_filter_device() == "cpu"
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `python -m pytest tests/test_emotion_analyzer.py -v`
Expected: FAIL — `AttributeError: module ... has no attribute 'resolve_filter_device'` 및 `_device`/`_load_failed` 부재

- [ ] **Step 3: `Core/emotion_analyzer.py` 전체 재작성**

```python
# -*- coding: utf-8 -*-
# ──────────────────────────────────────────────────────────────────────────────
# Core/emotion_analyzer.py
# KoELECTRA 기반 감정 분석 모듈 (7클래스: 기쁨/분노/상처/불안/당황/슬픔/중립).
# 모델은 UI(필터 탭)에서 선택한 로컬 경로(server_config.EMOTION.LOCATION_EMOTION)에서
# 로드하고, 디바이스는 필터 탭 공통 설정(server_config.FILTER)을 따른다.
# ──────────────────────────────────────────────────────────────────────────────
import os
# ONNX Runtime 로그 레벨 설정 (3: ERROR, 경고 메시지 숨김)
os.environ["ORT_LOGGING_LEVEL"] = "3"

import logging
import threading
from typing import Dict, List, Union

import torch
import torch.nn.functional as F
from transformers import AutoTokenizer, AutoModelForSequenceClassification

import Core.server_config as server_config

logger = logging.getLogger("system.emotion_analyzer")

# ──────────────────────────────────────────────────────────────────────────────
# 전역 상태
# ──────────────────────────────────────────────────────────────────────────────
emotion_model = None
emotion_tokenizer = None
model_lock = threading.Lock()
_device = "cpu"
# 이 프로세스에서 로드가 한 번 실패하면 True — 매 호출마다 디스크/허브를 두드리지
# 않도록 즉시 폴백한다. 설정 저장 시 서버가 재시작되므로 재시도는 그때 일어난다.
_load_failed = False

# 감정 라벨 매핑 (한국어 -> 영어)
# TTS 엔진 등에서 영어 라벨을 사용하는 경우를 대비
EMOTION_MAP_KO_EN = {
    "중립": "neutral",
    "보통": "neutral",  # 구(6클래스+임계값) 모델 호환
    "기쁨": "happy",
    "슬픔": "sad",
    "상처": "sad",
    "분노": "angry",
    "불안": "angry",
    "당황": "surprise",
}


def resolve_filter_device() -> str:
    """필터 탭 설정(GPU on/off + GPU 인덱스)에 따라 torch 디바이스 문자열을 결정한다.
    감정분석과 검색분류(IntentRouter)가 같은 디바이스를 공유한다."""
    if server_config.FILTER.FILTER_USE_GPU and torch.cuda.is_available():
        return f"cuda:{int(server_config.FILTER.GPU_FILTER)}"
    return "cpu"


# ──────────────────────────────────────────────────────────────────────────────
# 모델 로드 및 유틸리티 함수
# ──────────────────────────────────────────────────────────────────────────────

def load_emotion_model():
    """UI에서 선택한 경로의 감정 분석 모델과 토크나이저를 로드합니다.
    멀티스레드 환경에서 안전하게 한 번만 로드되도록 락(Lock)을 사용합니다."""
    global emotion_model, emotion_tokenizer, _device, _load_failed

    if emotion_model is not None and emotion_tokenizer is not None:
        return

    with model_lock:
        # 락 획득 후 다시 확인 (Double-checked locking)
        if emotion_model is not None and emotion_tokenizer is not None:
            return
        if _load_failed:
            return

        model_dir = server_config.EMOTION.LOCATION_EMOTION
        if not model_dir or not os.path.isdir(model_dir):
            logger.warning(
                f"⚠️ 감정 분석 모델 경로 미설정/없음: '{model_dir}' — 감정은 neutral로 폴백합니다."
            )
            _load_failed = True
            return

        _device = resolve_filter_device()
        logger.info(f"🔹 감정 분석 모델 로드 시작 (경로: {model_dir}, Device: {_device})")
        try:
            emotion_tokenizer = AutoTokenizer.from_pretrained(model_dir)
            emotion_model = AutoModelForSequenceClassification.from_pretrained(model_dir)
            emotion_model.to(_device)
            emotion_model.eval()  # 평가 모드로 설정
            logger.info("✅ 감정 분석 모델 로드 완료!")
        except Exception as e:
            emotion_model = None
            emotion_tokenizer = None
            _load_failed = True
            logger.error(f"❌ 감정 분석 모델 로드 실패: {e} — 감정은 neutral로 폴백합니다.")


def _get_id2label() -> Dict[int, str]:
    """모델 설정(config)에서 id2label 매핑을 가져옵니다.
    키가 문자열인 경우 정수로 변환하여 반환합니다."""
    id2label_raw = getattr(emotion_model.config, "id2label", None) or {}
    id2label = {}
    for k, v in id2label_raw.items():
        try:
            id2label[int(k)] = v
        except ValueError:
            id2label[k] = v
    return id2label


# ──────────────────────────────────────────────────────────────────────────────
# 감정 분석 메인 함수
# ──────────────────────────────────────────────────────────────────────────────

def analyze_emotion(
    text: str,
    return_all_scores: bool = False,
    top_k: int = None,
    max_length: int = 128,
) -> Union[str, List[Dict]]:
    """
    입력된 텍스트의 감정을 분석합니다. 판정은 순수 argmax — 모델이 중립 클래스를
    직접 학습했으므로 별도 임계값 처리를 하지 않습니다.

    Args:
        text (str): 분석할 텍스트
        return_all_scores (bool): True일 경우 모든 감정의 점수를 반환
        top_k (int): 상위 k개의 감정만 반환
        max_length (int): 토큰화 최대 길이

    Returns:
        Union[str, List[Dict]]:
            - 기본: 가장 높은 확률의 감정 라벨 (영어 문자열)
            - return_all_scores/top_k: 감정별 점수 리스트 [{"label": str, "score": float}, ...]
    """
    if emotion_model is None or emotion_tokenizer is None:
        load_emotion_model()

    # 로드 실패/미설정 시 폴백 — 채팅 파이프라인은 계속 동작해야 한다
    if emotion_model is None or emotion_tokenizer is None:
        return [] if (return_all_scores or top_k is not None) else "neutral"

    # 1. 텍스트 토큰화
    inputs = emotion_tokenizer(
        [text],
        return_tensors="pt",
        padding=True,
        truncation=True,
        max_length=max_length
    ).to(_device)

    # 2. 모델 추론
    with torch.no_grad():
        logits = emotion_model(**inputs).logits  # [1, num_labels]
        probs = F.softmax(logits, dim=-1).squeeze(0)  # [num_labels]

    id2label = _get_id2label()

    # 3. 결과 반환 (모든 점수 요청 시)
    if return_all_scores:
        results = [
            {"label": id2label.get(i, f"LABEL_{i}"), "score": float(p)}
            for i, p in enumerate(probs.tolist())
        ]
        results.sort(key=lambda x: x["score"], reverse=True)

        if top_k is not None:
            results = results[:top_k]
        return results

    # 4. 결과 반환 (Top-K 요청 시)
    if top_k is not None:
        topk = torch.topk(probs, k=min(top_k, probs.numel()))
        results = [
            {"label": id2label.get(idx, f"LABEL_{idx}"), "score": float(score)}
            for score, idx in zip(topk.values.tolist(), topk.indices.tolist())
        ]
        return results

    # 5. 결과 반환 (기본: argmax 1개)
    pred_idx = int(torch.argmax(probs).item())
    pred_label_ko = id2label.get(pred_idx, f"LABEL_{pred_idx}")
    logger.info(f"입력: '{text}' -> 예측: {pred_label_ko} (신뢰도: {torch.max(probs).item():.4f})")

    # 최종 결과를 영어로 변환하여 반환
    return EMOTION_MAP_KO_EN.get(pred_label_ko, "neutral")


# ──────────────────────────────────────────────────────────────────────────────
# 테스트 코드 (직접 실행 시)
# ──────────────────────────────────────────────────────────────────────────────
if __name__ == "__main__":
    logging.basicConfig(level=logging.INFO)

    load_emotion_model()

    test_texts = [
        "오늘 날씨가 정말 좋네요! 기분이 상쾌해요.",  # 기쁨
        "안녕하세요? 반갑습니다.",                  # 중립
        "너무 슬픈 영화를 봐서 눈물이 났어요.",      # 슬픔
        "이게 뭐하는 짓이야! 화가 난다!",            # 분노
        "내일 발표인데 너무 떨리고 걱정돼.",          # 불안
    ]

    print("\n===== 감정 분석 테스트 (기본) =====")
    for t in test_texts:
        emo = analyze_emotion(t)
        print(f"'{t}' -> {emo}")

    print("\n===== 상세 점수 확인 =====")
    text_detail = "오늘 저한테 신기한 질문을 많이하셨네요"
    print(f"입력: '{text_detail}'")
    scores = analyze_emotion(text_detail, return_all_scores=True)
    for s in scores:
        print(f"  - {s['label']}: {s['score']:.4f}")
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_emotion_analyzer.py -v`
Expected: 9개 모두 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/emotion_analyzer.py tests/test_emotion_analyzer.py
git commit -m "feat: load 7-class emotion model from UI-selected path with pure argmax

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 4: `Core/intent_router.py` 신규

**Files:**
- Create: `Core/intent_router.py`
- Test: `tests/test_intent_router.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_intent_router.py` 신규 생성:

```python
from types import SimpleNamespace

import torch

import Core.intent_router as intent_router
import Core.server_config as server_config


def _bare_router(label_logits, id2label):
    """__init__(실제 모델 로드)을 우회하고 추론 경로만 검증하기 위한 인스턴스."""
    router = object.__new__(intent_router.IntentRouter)
    router.device = "cpu"

    class FakeEncoding(dict):
        def to(self, device):
            return self

    router.tokenizer = lambda text, **kw: FakeEncoding()
    router.model = lambda **enc: SimpleNamespace(logits=torch.tensor([label_logits]))
    router.id2label = id2label
    return router


ID2LABEL = {0: "text", 1: "images", 2: "videos", 3: "news", 4: "books", 5: "extract", 6: "chat"}


def test_route_noise_guard_returns_chat_without_model_call():
    """완성형 한글/영숫자가 전혀 없으면 모델을 태우지 않고 chat으로 폴백한다."""
    router = _bare_router([0.0] * 7, ID2LABEL)
    result = router.route("ㅋㅋㅋ!!! ...")
    assert result == {"label": "chat", "confidence": 1.0, "rule": "noise_guard"}


def test_route_returns_argmax_label():
    router = _bare_router([0.0, 0.0, 0.0, 5.0, 0.0, 0.0, 0.0], ID2LABEL)
    result = router.route("오늘 무슨 사건 터졌어?")
    assert result["label"] == "news"
    assert result["rule"] == "model"
    assert 0.0 < result["confidence"] <= 1.0


def test_classify_falls_back_to_chat_when_router_unavailable(monkeypatch):
    """라우터 미설정/로드 실패 시 모든 입력을 chat으로 처리해 검색을 생략한다."""
    monkeypatch.setattr(intent_router, "_router", None)
    monkeypatch.setattr(intent_router, "_load_failed", False)
    monkeypatch.setattr(server_config.FILTER, "LOCATION_ROUTER", "")

    result = intent_router.classify("지금 환율 얼마야")

    assert result["label"] == "chat"
    assert result["rule"] == "router_unavailable"
    assert intent_router._load_failed is True  # 이후 호출은 즉시 폴백


def test_classify_uses_loaded_router(monkeypatch):
    router = _bare_router([9.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0], ID2LABEL)
    monkeypatch.setattr(intent_router, "_router", router)

    assert intent_router.classify("서울 벚꽃 개화 시기")["label"] == "text"


def test_classify_survives_route_exception(monkeypatch):
    class BrokenRouter:
        def route(self, text):
            raise RuntimeError("CUDA OOM")

    monkeypatch.setattr(intent_router, "_router", BrokenRouter())

    result = intent_router.classify("검색해줘")
    assert result["label"] == "chat"
    assert result["rule"] == "route_error"
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `python -m pytest tests/test_intent_router.py -v`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.intent_router'`

- [ ] **Step 3: `Core/intent_router.py` 생성**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/intent_router.py
# KoELECTRA 기반 검색분류(IntentRouter) 모듈.
# 사용자 발화를 text/images/videos/news/books/extract/chat 으로 분류한다.
# 라우팅은 모델 단독 판정 — 키워드 1차 필터는 존재하지 않는다.
# 모델은 UI(필터 탭)에서 선택한 경로(server_config.FILTER.LOCATION_ROUTER)에서 로드한다.
# ──────────────────────────────────────────────────────────────────────────────
import os
import re
import logging
import threading

import torch
import torch.nn.functional as F
from transformers import AutoModelForSequenceClassification, AutoTokenizer

import Core.server_config as server_config
from Core.emotion_analyzer import resolve_filter_device

logger = logging.getLogger("llm.intent_router")

# 의미 없는 문자(노이즈) 필터링용 정규식
_CORE = re.compile(r"[가-힣a-zA-Z0-9]")


class IntentRouter:
    def __init__(self, model_dir: str, device: str | None = None):
        """프로세스 시작 시 1회만 호출하여 모델을 메모리에 로드합니다."""
        self.device = device or resolve_filter_device()
        self.tokenizer = AutoTokenizer.from_pretrained(model_dir)
        self.model = (
            AutoModelForSequenceClassification.from_pretrained(model_dir)
            .to(self.device)
            .eval()
        )
        # 모델 config에 저장된 id2label 매핑 가져오기
        self.id2label = {int(k): v for k, v in self.model.config.id2label.items()}
        self.route("워밍업")  # 첫 호출 지연(CUDA 커널 초기화 등) 방지

    @torch.no_grad()
    def route(self, text: str) -> dict:
        """사용자 발화를 입력받아 라우팅 결과를 반환합니다."""
        # 완성형 한글/영숫자가 하나도 없으면 노이즈 가드 작동 -> chat으로 폴백
        if not _CORE.search(text.strip()):
            return {"label": "chat", "confidence": 1.0, "rule": "noise_guard"}

        enc = self.tokenizer(
            text, truncation=True, max_length=64, return_tensors="pt"
        ).to(self.device)
        probs = F.softmax(self.model(**enc).logits[0], dim=-1)
        idx = int(probs.argmax())

        return {
            "label": self.id2label[idx],
            "confidence": round(float(probs[idx]), 4),
            "rule": "model",
        }


# ──────────────────────────────────────────────────────────────────────────────
# 프로세스 싱글턴 — ws_server 프로세스에서 1회만 로드한다
# ──────────────────────────────────────────────────────────────────────────────
_router: "IntentRouter | None" = None
_router_lock = threading.Lock()
# 로드가 한 번 실패하면 True — 매 턴 디스크를 두드리지 않도록 즉시 폴백한다.
# 설정 저장 시 서버가 재시작되므로 재시도는 그때 일어난다.
_load_failed = False


def get_router() -> "IntentRouter | None":
    """라우터 싱글턴을 돌려준다. 미설정/로드 실패면 None."""
    global _router, _load_failed
    if _router is not None:
        return _router

    with _router_lock:
        if _router is not None or _load_failed:
            return _router

        model_dir = server_config.FILTER.LOCATION_ROUTER
        if not model_dir or not os.path.isdir(model_dir):
            logger.warning(
                f"⚠️ 검색분류 모델 경로 미설정/없음: '{model_dir}' — 모든 입력을 chat으로 처리합니다."
            )
            _load_failed = True
            return None

        try:
            logger.info(f"🔹 검색분류 모델 로드 시작 (경로: {model_dir})")
            _router = IntentRouter(model_dir)
            logger.info(f"✅ 검색분류 모델 로드 완료 (Device: {_router.device})")
        except Exception as e:
            _load_failed = True
            logger.error(f"❌ 검색분류 모델 로드 실패: {e} — 모든 입력을 chat으로 처리합니다.")
        return _router


def classify(text: str) -> dict:
    """발화를 분류한다. 라우터 사용 불가 시 chat 폴백 — 채팅은 계속 동작해야 한다."""
    router = get_router()
    if router is None:
        return {"label": "chat", "confidence": 1.0, "rule": "router_unavailable"}
    try:
        return router.route(text)
    except Exception as e:
        logger.error(f"❌ 검색분류 추론 실패: {e} — chat으로 폴백")
        return {"label": "chat", "confidence": 1.0, "rule": "route_error"}
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_intent_router.py -v`
Expected: 5개 모두 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/intent_router.py tests/test_intent_router.py
git commit -m "feat: add KoELECTRA intent router with model-only routing and chat fallback

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 5: `Core/rag_search.py` 순수 실행기 + extract

**Files:**
- Rewrite: `Core/rag_search.py` (커밋 `1c3cb372` 버전 복원 + extract 카테고리)
- Test: `tests/test_rag_search.py` (신규 — 과거 테스트 복원 + extract 테스트)

참고: 복원 원본은 `git show 1c3cb372:Documents/GitHub/Lucia_backup/Core/rag_search.py` 로 볼 수 있다.

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_rag_search.py` 신규 생성:

```python
import Core.rag_search as rag_search


class FakeDDGS:
    """어느 카테고리 메서드가 어떤 인자로 불렸는지 기록하는 DDGS 대역."""

    def __init__(self):
        FakeDDGS.last = self
        self.calls = []

    def _record(self, method, query, kwargs, results):
        self.calls.append({"method": method, "query": query, "kwargs": kwargs})
        return results

    def text(self, query, **kwargs):
        return self._record("text", query, kwargs,
                            [{"title": "t", "href": "http://a", "body": "b"}])

    def news(self, query, **kwargs):
        return self._record("news", query, kwargs,
                            [{"title": "n", "url": "http://n", "body": "nb"}])

    def images(self, query, **kwargs):
        return self._record("images", query, kwargs,
                            [{"title": "i", "image": "http://img", "source": "src", "thumbnail": "http://th"}])

    def videos(self, query, **kwargs):
        return self._record("videos", query, kwargs,
                            [{"title": "v", "content": "http://vid", "description": "vd"}])

    def books(self, query, **kwargs):
        return self._record("books", query, kwargs,
                            [{"title": "b", "url": "http://book", "info": "bi"}])


def _patch_ddgs(monkeypatch):
    monkeypatch.setattr(rag_search, "DDGS", FakeDDGS)
    # 본문 추출은 네트워크를 타므로 항상 차단
    monkeypatch.setattr(rag_search, "fetch_full_content", lambda url: "본문내용")


def test_run_ddgs_search_dispatches_each_category(monkeypatch):
    """category 인자가 해당 ddgs 메서드로 그대로 디스패치되어야 한다."""
    _patch_ddgs(monkeypatch)
    for category, method in [("text", "text"), ("news", "news"),
                             ("images", "images"), ("videos", "videos"),
                             ("books", "books")]:
        docs = rag_search.run_ddgs_search("쿼리", category, max_results=3)
        assert FakeDDGS.last.calls[0]["method"] == method
        assert FakeDDGS.last.calls[0]["query"] == "쿼리"
        assert len(docs) == 1


def test_run_ddgs_search_unknown_category_falls_back_to_text(monkeypatch):
    """스펙: category가 유효 목록 외 값이면 text로 폴백한다."""
    _patch_ddgs(monkeypatch)
    rag_search.run_ddgs_search("쿼리", "weather", max_results=3)
    assert FakeDDGS.last.calls[0]["method"] == "text"


def test_run_ddgs_search_extracts_full_content_only_for_text_and_news(monkeypatch):
    """text/news 상위 결과만 본문 추출(full_content)하고 images 등은 하지 않는다."""
    _patch_ddgs(monkeypatch)
    text_docs = rag_search.run_ddgs_search("쿼리", "text", max_results=3)
    assert text_docs[0]["full_content"] == "본문내용"

    image_docs = rag_search.run_ddgs_search("쿼리", "images", max_results=3)
    assert image_docs[0]["full_content"] == ""


def test_run_ddgs_search_books_has_no_region(monkeypatch):
    """ddgs.books는 region 인자를 받지 않는다 (기존 동작 유지)."""
    _patch_ddgs(monkeypatch)
    rag_search.run_ddgs_search("쿼리", "books", max_results=3)
    assert "region" not in FakeDDGS.last.calls[0]["kwargs"]


def test_run_ddgs_search_returns_empty_on_exception(monkeypatch):
    class BrokenDDGS:
        def __getattr__(self, name):
            def boom(*args, **kwargs):
                raise RuntimeError("network down")
            return boom

    monkeypatch.setattr(rag_search, "DDGS", BrokenDDGS)
    assert rag_search.run_ddgs_search("쿼리", "text", max_results=3) == []


# ── extract 카테고리 ──────────────────────────────────────────────────────────

def test_extract_category_pulls_url_content(monkeypatch):
    """extract 판정 시 메시지 속 URL의 본문을 단일 문서로 돌려준다."""
    _patch_ddgs(monkeypatch)
    docs = rag_search.run_ddgs_search(
        "이 글 요약해줘 https://example.com/article?id=1", "extract", max_results=3)

    assert len(docs) == 1
    assert docs[0]["url"] == "https://example.com/article?id=1"
    assert docs[0]["full_content"] == "본문내용"
    assert FakeDDGS.last is None or all(c["method"] != "text" for c in FakeDDGS.last.calls)


def test_extract_category_without_url_falls_back_to_text_search(monkeypatch):
    """스펙: extract 판정인데 URL이 없으면 text 검색으로 폴백한다."""
    _patch_ddgs(monkeypatch)
    rag_search.run_ddgs_search("이 글 요약해줘", "extract", max_results=3)
    assert FakeDDGS.last.calls[0]["method"] == "text"


def test_extract_category_returns_empty_when_extraction_fails(monkeypatch):
    _patch_ddgs(monkeypatch)
    monkeypatch.setattr(rag_search, "fetch_full_content", lambda url: "")
    docs = rag_search.run_ddgs_search("https://example.com 봐줘", "extract", max_results=3)
    assert docs == []


# ── preprocess_webrag ────────────────────────────────────────────────────────

def test_preprocess_webrag_no_longer_gates_by_keywords(monkeypatch):
    """검색 여부 판단은 호출자(라우터) 몫 — 키워드가 전혀 없는 문장도 검색을 실행해야 한다."""
    _patch_ddgs(monkeypatch)
    result = rag_search.preprocess_webrag(
        question="오늘 기분이 좋네", search_query="서울 벚꽃 개화 시기", category="text"
    )
    assert FakeDDGS.last.calls[0]["query"] == "서울 벚꽃 개화 시기"
    assert result["docs"], "검색이 실행되어 docs가 채워져야 한다"
    assert "[문서 1" in result["best_text"]


def test_preprocess_webrag_reports_no_results(monkeypatch):
    monkeypatch.setattr(rag_search, "run_ddgs_search", lambda *a, **k: [])
    result = rag_search.preprocess_webrag(question="q", search_query="q", category="text")
    assert result["docs"] == []
    assert result["best_text"] == "검색 결과를 찾지 못했습니다."


def test_keyword_gate_functions_are_removed():
    """하드코딩 키워드 게이트는 완전히 삭제되어야 한다 (회귀 방지)."""
    assert not hasattr(rag_search, "is_search_needed")
    assert not hasattr(rag_search, "detect_search_intent")
    assert not hasattr(rag_search, "ALL_SEARCH_KEYWORDS")
```

주의: `test_extract_category_pulls_url_content`에서 `FakeDDGS.last`는 이전 테스트의 잔재가 남을 수 있으므로 `_patch_ddgs` 후 `FakeDDGS.last = None`을 셋업에 추가한다:

```python
def _patch_ddgs(monkeypatch):
    FakeDDGS.last = None
    monkeypatch.setattr(rag_search, "DDGS", FakeDDGS)
    monkeypatch.setattr(rag_search, "fetch_full_content", lambda url: "본문내용")
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `python -m pytest tests/test_rag_search.py -v`
Expected: FAIL — `AttributeError: ... has no attribute 'run_ddgs_search'` 및 키워드 게이트 잔존

- [ ] **Step 3: `Core/rag_search.py` 전체 재작성**

`1c3cb372` 버전을 기반으로 하되 아래 변경을 반영한 전체 파일:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/rag_search.py
# 통합 검색 모듈 (ddgs 실행기)
#
# 검색 여부·카테고리 판단은 여기서 하지 않는다. 호출자(llm_handler의 KoELECTRA
# 라우터 판정)가 결정한 category와 query를 받아 실행만 담당한다.
# ──────────────────────────────────────────────────────────────────────────────
import re
import sys
import time
import logging
from typing import List, Dict, Any, Optional

from ddgs import DDGS

# ──────────────────────────────────────────────────────────────────────────────
# 로거 설정
# ──────────────────────────────────────────────────────────────────────────────
logger = logging.getLogger("llm.rag_search")
logger.setLevel(logging.INFO)

if not logger.handlers:
    console_handler = logging.StreamHandler(sys.stdout)
    console_handler.setFormatter(logging.Formatter("[%(asctime)s] %(levelname)s: %(message)s"))
    logger.addHandler(console_handler)

VALID_CATEGORIES = ("text", "news", "images", "videos", "books", "extract")

_URL_RE = re.compile(r"https?://[^\s<>\"']+")


def now_utc_iso() -> str:
    return time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())


def fetch_full_content(url: str) -> str:
    try:
        logger.info(f"📄 [Extract] 본문 추출 중: {url}")
        result = DDGS().extract(url, fmt="text_markdown")
        return result.get("content", "")
    except Exception as e:
        logger.warning(f"⚠️ [Extract] 추출 실패 ({url}): {e}")
        return ""


def run_ddgs_search(query: str, category: str, max_results: int) -> List[Dict[str, Any]]:
    """category에 해당하는 ddgs 검색을 실행해 표준 doc 목록으로 변환한다."""
    if category not in VALID_CATEGORIES:
        logger.warning(f"⚠️ [DDGS Search] 알 수 없는 카테고리 '{category}' → text로 폴백")
        category = "text"

    # extract: 메시지 속 URL의 본문을 직접 가져온다. URL이 없으면 text 검색으로 폴백.
    if category == "extract":
        m = _URL_RE.search(query)
        if m:
            url = m.group(0)
            content = fetch_full_content(url)
            if not content:
                return []
            return [{
                "index": 1,
                "title": "URL 본문",
                "snippet": content[:200],
                "url": url,
                "source": "DDGS Extract",
                "full_content": content[:2000],
            }]
        logger.info("⚠️ [Extract] 메시지에 URL 없음 → text 검색으로 폴백")
        category = "text"

    docs: List[Dict[str, Any]] = []
    ddgs = DDGS()
    logger.info(f"🚀 [DDGS Search] 카테고리: {category} | 검색어: {query}")

    try:
        if category == "images":
            results = ddgs.images(query, region="kr-kr", safesearch="moderate", max_results=max_results)
        elif category == "videos":
            results = ddgs.videos(query, region="kr-kr", safesearch="moderate", max_results=max_results)
        elif category == "news":
            results = ddgs.news(query, region="kr-kr", safesearch="moderate", max_results=max_results)
        elif category == "books":
            results = ddgs.books(query, max_results=max_results)
        else:
            results = ddgs.text(query, region="kr-kr", safesearch="moderate", max_results=max_results)

        if not results:
            return docs

        for i, r in enumerate(results, 1):
            if category == "images":
                url = r.get("image") or r.get("url", "")
                title = r.get("title", "이미지")
                snippet = f"이미지 출처: {r.get('source', '알 수 없음')} | 썸네일: {r.get('thumbnail', '')}"
            elif category == "videos":
                url = r.get("content") or r.get("embed_url", "")
                title = r.get("title", "동영상")
                snippet = r.get("description", "설명 없음")
            else:
                url = r.get("href") or r.get("url", "")
                title = r.get("title", "제목 없음")
                snippet = r.get("body") or r.get("description") or r.get("info", "")

            doc = {
                "index": i,
                "title": title,
                "snippet": snippet,
                "url": url,
                "source": f"DDGS {category.capitalize()}",
                "full_content": ""
            }

            if category in ("text", "news") and i <= 2 and url:
                full_text = fetch_full_content(url)
                if full_text:
                    doc["full_content"] = full_text[:800]

            docs.append(doc)

    except Exception as e:
        logger.error(f"❌ [DDGS Search] 검색 실패 ({category}): {e}")

    return docs


def preprocess_webrag(
        question: str,
        search_query: Optional[str] = None,
        category: str = "text",
        *,
        max_results_search: int = 3,
        **kwargs
) -> Dict[str, Any]:
    """검색을 실행하고 LLM 프롬프트에 넣을 컨텍스트 텍스트를 만든다.

    검색 필요 여부는 여기서 판단하지 않는다 — 이 함수가 불렸다는 것 자체가
    호출자(라우터)가 이미 '검색 필요'라고 판단했다는 뜻이다.
    """
    q_for_search = (search_query or question).strip()

    docs = run_ddgs_search(q_for_search, category, max_results_search)
    used_engine = "DDGS" if docs else "None"

    formatted_texts = []
    if docs:
        for d in docs:
            content = d['full_content'] if d['full_content'] else d['snippet']
            formatted_texts.append(
                f"### [문서 {d['index']} | {d['source']}]\n"
                f"- 제목: {d['title']}\n"
                f"- 링크: {d['url']}\n"
                f"- 내용: {content}\n"
            )
        final_context = "\n".join(formatted_texts)
    else:
        final_context = "검색 결과를 찾지 못했습니다."

    logger.info("=" * 40)
    logger.info(f"🔎 [RAG Status] Engine: {used_engine} | Category: {category} | Docs: {len(docs)}")
    if docs:
        logger.info(f"📄 [Preview] Top 1: {docs[0]['title']}")
    else:
        logger.warning("❌ [Result] No documents found.")
    logger.info("=" * 40)

    return {
        "query": question,
        "search_query": q_for_search,
        "generated_at": now_utc_iso(),
        "docs": docs,
        "best_text": final_context,
        "debug_info": {
            "engine_used": used_engine,
            "category": category,
            "doc_count": len(docs)
        }
    }
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_rag_search.py -v`
Expected: 12개 모두 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/rag_search.py tests/test_rag_search.py
git commit -m "refactor: reduce rag_search to pure ddgs executor with extract category

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 6: `llm_handler` 라우터 연결

**Files:**
- Modify: `Core/llm_handler.py` (import ~14행, `_build_chat_messages` 내 rag 블록 81-87행)
- Test: `tests/test_llm_handler.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llm_handler.py` 끝에 추가:

```python
# ──────────────────────────────────────────────────────────────────────────────
# KoELECTRA 라우터 → RAG 분기
# ──────────────────────────────────────────────────────────────────────────────

def test_build_chat_messages_skips_search_on_chat_label(monkeypatch):
    """라우터가 chat으로 판정하면 ddgs 검색을 아예 실행하지 않아야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler.intent_router, "classify",
                        lambda text: {"label": "chat", "confidence": 0.99, "rule": "model"})
    called = []
    monkeypatch.setattr(llm_handler, "preprocess_webrag",
                        lambda **kw: called.append(kw) or {"best_text": "x"})

    messages = llm_handler._build_chat_messages("심심해", [], "", None, has_image=False)

    assert called == [], "chat 판정인데 검색이 실행되었습니다"
    assert "[실시간 네트워크 참고 정보]" not in messages[-1]["content"]


def test_build_chat_messages_searches_with_router_category(monkeypatch):
    """라우터 판정 라벨이 그대로 ddgs 카테고리로 전달되어야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(server_config.LLM, "LLM_RAG_SEARCH_FORMAT", "지시문 {userName} {characterName}")
    monkeypatch.setattr(llm_handler.intent_router, "classify",
                        lambda text: {"label": "news", "confidence": 0.98, "rule": "model"})
    captured = {}

    def fake_webrag(**kwargs):
        captured.update(kwargs)
        return {"best_text": "### [문서 1 | DDGS News]\n- 제목: 속보"}

    monkeypatch.setattr(llm_handler, "preprocess_webrag", fake_webrag)

    messages = llm_handler._build_chat_messages("오늘 사건 뭐 있어?", [], "", None, has_image=False)

    assert captured["category"] == "news"
    assert captured["question"] == "오늘 사건 뭐 있어?"
    assert "[실시간 네트워크 참고 정보]" in messages[-1]["content"]
    assert "속보" in messages[-1]["content"]


def test_build_chat_messages_skips_router_when_image_present(monkeypatch):
    """멀티모달(이미지) 입력은 텍스트 전용 라우터를 태우지 않는다."""
    _set_persona(monkeypatch)
    called = []
    monkeypatch.setattr(llm_handler.intent_router, "classify",
                        lambda text: called.append(text) or {"label": "text"})

    llm_handler._build_chat_messages("이 사진 뭐야?", [], "", None, has_image=True)

    assert called == [], "이미지 입력인데 라우터가 호출되었습니다"
```

또한 기존 `test_chat_request_does_not_include_response_format`는 실행 환경의 config.json에 라우터 경로가 있으면 실제 모델을 로드하려 들 수 있으므로, `monkeypatch.setattr(llm_handler, "preprocess_webrag", ...)` 바로 위에 다음 한 줄을 추가한다:

```python
    monkeypatch.setattr(
        llm_handler.intent_router, "classify",
        lambda text: {"label": "chat", "confidence": 1.0, "rule": "model"},
    )
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `python -m pytest tests/test_llm_handler.py -v -k router`
Expected: FAIL — `AttributeError: module 'Core.llm_handler' has no attribute 'intent_router'`

- [ ] **Step 3: 구현**

`Core/llm_handler.py` import부(`from Core.rag_search import preprocess_webrag` 아래)에 추가:

```python
from Core import intent_router
```

`_build_chat_messages`의 기존 rag 블록:

```python
    rag_context = ""
    # 💡 이미지 없을 때 백그라운드에서 조용히 검색어(RAG)를 가져옴
    if not has_image:
        # 오류 수정: max_results_search에 빈 값을 3으로 채웠습니다.
        search_result = preprocess_webrag(question=user_input, search_query=user_input, max_results_search=3,
                                          use_embedding=True, select_top=True)
        rag_context = search_result.get("best_text", "")
```

를 다음으로 교체:

```python
    rag_context = ""
    # 검색 여부/카테고리는 KoELECTRA 라우터가 단독 판정한다 (키워드 필터 없음).
    # 라우터는 텍스트 전용 모델이므로 이미지 입력 시에는 태우지 않고 검색을 생략한다.
    if not has_image:
        route = intent_router.classify(user_input)
        label = route.get("label", "chat")
        if label != "chat":
            search_result = preprocess_webrag(
                question=user_input,
                search_query=user_input,
                category=label,
                max_results_search=3,
            )
            rag_context = search_result.get("best_text", "")
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_llm_handler.py -v`
Expected: 기존 + 신규 전체 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/llm_handler.py tests/test_llm_handler.py
git commit -m "feat: wire KoELECTRA intent router into chat RAG pipeline

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 7: `ws_server` 워밍업에 라우터 로드 추가

**Files:**
- Modify: `Ui/ws_server.py` (import ~45행, `do_warmup`의 `_run` 내부 ~355행)

- [ ] **Step 1: import 추가**

`from Core.emotion_analyzer import analyze_emotion` 아래에:

```python
from Core import intent_router
```

- [ ] **Step 2: 워밍업 추가**

`_run()` 내부의 `# 2. 감정 분석기 워밍업` try 블록 바로 뒤에 추가:

```python
                    # 2-1. 검색분류 라우터 로드 (IntentRouter는 로드 시 자체 워밍업 1회 수행)
                    try:
                        intent_router.get_router()
                    except Exception:
                        pass
```

- [ ] **Step 3: 회귀 확인**

Run: `python -m pytest tests/test_ws_observe.py tests/test_vram_info.py tests/test_audio_cleanup.py -q`
Expected: PASS (import 오류 없음 확인)

- [ ] **Step 4: 커밋**

```bash
git add Ui/ws_server.py
git commit -m "feat: warm up intent router at server startup

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 8: `Ui/untitled.ui` — "필터" 탭 신설

**Files:**
- Modify: `Ui/untitled.ui`
  - 라이브러리 탭(~4445-4576행)에서 감정분석 그룹(`groupBox_54`) 제거
  - TTS 탭 종료(~4440행)와 `tab_2`(라이브러리, 4441행) 사이에 필터 탭 삽입

.ui는 Qt Designer XML이다. PyQt `uic.loadUi`가 로드하므로 XML 유효성만 지키면 된다.

- [ ] **Step 1: 검증 스크립트 먼저 작성 (실패 확인용)**

Bash에서 실행 (프로젝트 루트):

```bash
python - <<'PY'
import sys
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication
app = QApplication(sys.argv[:1])
w = uic.loadUi("Ui/untitled.ui")
names = ["RouterFindButton", "RouterLocationTextBrowser", "RouterModelTextBrowser",
         "FilterGpuEnableYes", "FilterGpuEnableNo", "FilterGPUGroupBox", "LoadCommandButtonFilter",
         "EmotionFindButton", "EmotionLocationTextBrowser", "EmotionModelTextBrowser"]
names += [f"FilterGpuImage{i}" for i in range(5)]
names += [f"FilterGpuLabel{i}" for i in range(5)]
names += [f"FilterradioButton{i}" for i in range(5)]
missing = [n for n in names if not hasattr(w, n)]
assert not missing, f"missing widgets: {missing}"
tabs = [w.MainTab.tabText(i) for i in range(w.MainTab.count())]
print("tabs:", tabs)
assert "필터" in tabs and tabs.index("필터") == tabs.index("TTS") + 1, "필터 탭이 TTS 옆에 없음"
print("OK")
PY
```

Expected(수정 전): `missing widgets: [...]` AssertionError

- [ ] **Step 2: 라이브러리 탭에서 감정분석 그룹 제거**

`Ui/untitled.ui`에서 `<layout class="QVBoxLayout" name="libraryTabLayout">` 바로 뒤의 `<item>`부터, `groupBox_2`(모델 다운로드)가 들어있는 `<item>` 직전의 `</item>`까지 — 즉 `groupBox_54`("기타 모델", 내부에 `LLMFindGroupBox_2` 감정분석 그룹 포함) 전체 `<item>` 블록(원본 4445~4576행)을 삭제한다. 삭제 후:

```xml
<layout class="QVBoxLayout" name="libraryTabLayout">
<item>
<widget class="QGroupBox" name="groupBox_2">
```

(삭제할 블록의 내용은 Step 3에서 필터 탭 안에 그대로 재사용하므로 먼저 복사해 둘 것. `LLMFindGroupBox_2` 위젯 블록은 아래 Step 3의 XML에 전문이 포함되어 있으니 유실 걱정은 없다.)

- [ ] **Step 3: 필터 탭 XML 삽입**

TTS 탭을 닫는 `</widget>` 와 `<widget class="QWidget" name="tab_2">` 사이(원본 4440/4441행 경계)에 아래 XML 전체를 삽입한다:

```xml
       <widget class="QWidget" name="FilterTab">
        <attribute name="title">
         <string>필터</string>
        </attribute>
        <layout class="QVBoxLayout" name="filterTabLayout">
         <item>
<widget class="QGroupBox" name="FilterModelGroupBox">
          <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
<property name="title">
           <string>필터 모델</string>
          </property>
          <layout class="QVBoxLayout" name="filterModelGroupLayout">
           <item>
<widget class="QGroupBox" name="LLMFindGroupBox_2">
          <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
<property name="title">
           <string>감정분석 모델</string>
          </property>
          <layout class="QHBoxLayout" name="emotionFindRowLayout"><item>
<widget class="QPushButton" name="EmotionFindButton">
           <property name="geometry">
            <rect>
             <x>20</x>
             <y>18</y>
             <width>111</width>
             <height>31</height>
            </rect>
           </property>
           <property name="toolTip">
            <string>.safetensor 파일을 찾습니다.</string>
           </property>
           <property name="text">
            <string>찾기</string>
           </property>
          </widget>
</item>

          <item>
<widget class="QGroupBox" name="LLMLocationGroupBox_2">
           <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
<property name="title">
            <string>정보</string>
           </property>
           <layout class="QHBoxLayout" name="emotionLocationLayout"><item>
<widget class="QTextBrowser" name="EmotionLocationTextBrowser">
            <property name="maximumSize"><size><width>16777215</width><height>40</height></size></property>
<property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
<property name="toolTip">
             <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;모델 파일의 경로를 나타냅니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
            </property>
            <property name="styleSheet">
             <string notr="true">QTextBrowser {
    border: none;
    background-color: transparent; /* 필요시 */
}
</string>
            </property>
           </widget>
</item>

           <item>
<widget class="QTextBrowser" name="EmotionModelTextBrowser">
            <property name="maximumSize"><size><width>16777215</width><height>40</height></size></property>
<property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
<property name="toolTip">
             <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;모델 파일의 이름을 나타냅니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
            </property>
            <property name="styleSheet">
             <string notr="true">QTextBrowser {
    border: none;
    background-color: transparent; /* 필요시 */
}
</string>
            </property>
           </widget>
</item>

          </layout>
</widget>
</item>

          </layout>
</widget>
</item>
           <item>
<widget class="QGroupBox" name="RouterFindGroupBox">
          <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
<property name="title">
           <string>검색분류 모델</string>
          </property>
          <layout class="QHBoxLayout" name="routerFindRowLayout"><item>
<widget class="QPushButton" name="RouterFindButton">
           <property name="toolTip">
            <string>.safetensor 파일을 찾습니다.</string>
           </property>
           <property name="text">
            <string>찾기</string>
           </property>
          </widget>
</item>

          <item>
<widget class="QGroupBox" name="RouterLocationGroupBox">
           <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
<property name="title">
            <string>정보</string>
           </property>
           <layout class="QHBoxLayout" name="routerLocationLayout"><item>
<widget class="QTextBrowser" name="RouterLocationTextBrowser">
            <property name="maximumSize"><size><width>16777215</width><height>40</height></size></property>
<property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
<property name="toolTip">
             <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;모델 파일의 경로를 나타냅니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
            </property>
            <property name="styleSheet">
             <string notr="true">QTextBrowser {
    border: none;
    background-color: transparent; /* 필요시 */
}
</string>
            </property>
           </widget>
</item>

           <item>
<widget class="QTextBrowser" name="RouterModelTextBrowser">
            <property name="maximumSize"><size><width>16777215</width><height>40</height></size></property>
<property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
<property name="toolTip">
             <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;모델 파일의 이름을 나타냅니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
            </property>
            <property name="styleSheet">
             <string notr="true">QTextBrowser {
    border: none;
    background-color: transparent; /* 필요시 */
}
</string>
            </property>
           </widget>
</item>

          </layout>
</widget>
</item>

          </layout>
</widget>
</item>

          </layout>
</widget>
         </item>
         <item>
<widget class="QGroupBox" name="FilterGpuEnableGroup">
          <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
<property name="toolTip">
           <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;감정분석·검색분류 모델을 GPU에서 구동할지 선택합니다.&lt;/p&gt;&lt;p&gt;두 모델은 함께 켜지고 꺼지며 같은 그래픽카드를 사용합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
          </property>
          <property name="title">
           <string>GPU 사용 (감정분석·검색분류 공통)</string>
          </property>
          <layout class="QHBoxLayout" name="filterGpuEnableLayout">
           <item>
<widget class="QRadioButton" name="FilterGpuEnableYes">
            <property name="toolTip">
             <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;GPU에서 구동합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
            </property>
            <property name="text">
             <string>GPU 사용</string>
            </property>
           </widget>
</item>
           <item>
<widget class="QRadioButton" name="FilterGpuEnableNo">
            <property name="toolTip">
             <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;CPU 모드로 구동합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
            </property>
            <property name="text">
             <string>CPU 모드</string>
            </property>
            <property name="checked">
             <bool>true</bool>
            </property>
           </widget>
</item>
          </layout>
</widget>
         </item>
         <item>
<widget class="QGroupBox" name="FilterGPUGroupBox">
          <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Expanding">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
<property name="enabled">
           <bool>false</bool>
          </property>
          <property name="toolTip">
           <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;필터 모델을 구동할 GPU를 선택합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
          </property>
          <property name="title">
           <string>gpu 선택</string>
          </property>
          <layout class="QGridLayout" name="filterGpuGridLayout">
           <item row="0" column="0" alignment="Qt::AlignHCenter">
<widget class="QLabel" name="FilterGpuImage0">
            <property name="minimumSize"><size><width>61</width><height>61</height></size></property>
            <property name="maximumSize"><size><width>61</width><height>61</height></size></property>
            <property name="text"><string/></property>
            <property name="scaledContents"><bool>true</bool></property>
           </widget>
</item>
           <item row="0" column="1" alignment="Qt::AlignHCenter">
<widget class="QLabel" name="FilterGpuImage1">
            <property name="minimumSize"><size><width>61</width><height>61</height></size></property>
            <property name="maximumSize"><size><width>61</width><height>61</height></size></property>
            <property name="text"><string/></property>
            <property name="scaledContents"><bool>true</bool></property>
           </widget>
</item>
           <item row="0" column="2" alignment="Qt::AlignHCenter">
<widget class="QLabel" name="FilterGpuImage2">
            <property name="minimumSize"><size><width>61</width><height>61</height></size></property>
            <property name="maximumSize"><size><width>61</width><height>61</height></size></property>
            <property name="text"><string/></property>
            <property name="scaledContents"><bool>true</bool></property>
           </widget>
</item>
           <item row="0" column="3" alignment="Qt::AlignHCenter">
<widget class="QLabel" name="FilterGpuImage3">
            <property name="minimumSize"><size><width>61</width><height>61</height></size></property>
            <property name="maximumSize"><size><width>61</width><height>61</height></size></property>
            <property name="text"><string/></property>
            <property name="scaledContents"><bool>true</bool></property>
           </widget>
</item>
           <item row="0" column="4" alignment="Qt::AlignHCenter">
<widget class="QLabel" name="FilterGpuImage4">
            <property name="minimumSize"><size><width>61</width><height>61</height></size></property>
            <property name="maximumSize"><size><width>61</width><height>61</height></size></property>
            <property name="text"><string/></property>
            <property name="scaledContents"><bool>true</bool></property>
           </widget>
</item>
           <item row="1" column="0" alignment="Qt::AlignHCenter">
<widget class="QLabel" name="FilterGpuLabel0">
            <property name="text"><string>No GPU</string></property>
            <property name="alignment"><set>Qt::AlignCenter</set></property>
           </widget>
</item>
           <item row="1" column="1" alignment="Qt::AlignHCenter">
<widget class="QLabel" name="FilterGpuLabel1">
            <property name="text"><string>No GPU</string></property>
            <property name="alignment"><set>Qt::AlignCenter</set></property>
           </widget>
</item>
           <item row="1" column="2" alignment="Qt::AlignHCenter">
<widget class="QLabel" name="FilterGpuLabel2">
            <property name="text"><string>No GPU</string></property>
            <property name="alignment"><set>Qt::AlignCenter</set></property>
           </widget>
</item>
           <item row="1" column="3" alignment="Qt::AlignHCenter">
<widget class="QLabel" name="FilterGpuLabel3">
            <property name="text"><string>No GPU</string></property>
            <property name="alignment"><set>Qt::AlignCenter</set></property>
           </widget>
</item>
           <item row="1" column="4" alignment="Qt::AlignHCenter">
<widget class="QLabel" name="FilterGpuLabel4">
            <property name="text"><string>No GPU</string></property>
            <property name="alignment"><set>Qt::AlignCenter</set></property>
           </widget>
</item>
           <item row="2" column="0" alignment="Qt::AlignHCenter">
<widget class="QRadioButton" name="FilterradioButton0">
            <property name="toolTip">
             <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;첫번째 그래픽카드로 선택합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
            </property>
            <property name="text"><string/></property>
           </widget>
</item>
           <item row="2" column="1" alignment="Qt::AlignHCenter">
<widget class="QRadioButton" name="FilterradioButton1">
            <property name="toolTip">
             <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;두번째 그래픽카드로 선택합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
            </property>
            <property name="text"><string/></property>
           </widget>
</item>
           <item row="2" column="2" alignment="Qt::AlignHCenter">
<widget class="QRadioButton" name="FilterradioButton2">
            <property name="toolTip">
             <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;세번째 그래픽카드로 선택합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
            </property>
            <property name="text"><string/></property>
           </widget>
</item>
           <item row="2" column="3" alignment="Qt::AlignHCenter">
<widget class="QRadioButton" name="FilterradioButton3">
            <property name="toolTip">
             <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;네번째 그래픽카드로 선택합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
            </property>
            <property name="text"><string/></property>
           </widget>
</item>
           <item row="2" column="4" alignment="Qt::AlignHCenter">
<widget class="QRadioButton" name="FilterradioButton4">
            <property name="toolTip">
             <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;다섯번째 그래픽카드로 선택합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
            </property>
            <property name="text"><string/></property>
           </widget>
</item>
          </layout>
</widget>
         </item>
         <item>
<widget class="QPushButton" name="LoadCommandButtonFilter">
          <property name="toolTip">
           <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;DB에 저장된 필터 설정을 불러옵니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
          </property>
          <property name="text">
           <string>DB에서 불러오기</string>
          </property>
         </widget>
         </item>
         <item>
          <spacer name="filterTabSpacer">
           <property name="orientation">
            <enum>Qt::Vertical</enum>
           </property>
           <property name="sizeHint" stdset="0">
            <size><width>20</width><height>40</height></size>
           </property>
          </spacer>
         </item>
        </layout>
       </widget>
```

참고: 이동한 `EmotionLocationTextBrowser`/`EmotionModelTextBrowser`에서 기존의 `geometry`/`html`(placeholder 텍스트 c:\windwos\, 작은 구형 모델 이름) 속성은 레이아웃 관리 하에서 무의미하므로 제거했다 — 위젯 이름과 스타일은 유지되어 controllers 로직에 영향 없다.

- [ ] **Step 4: 검증 스크립트 통과 확인**

Step 1의 스크립트 재실행.
Expected: `tabs: ['모니터링', 'LLM', 'TTS', '필터', '라이브러리', '캐릭터', 'SQL', 'About Me']` + `OK`

- [ ] **Step 5: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "feat: add filter tab UI with emotion/router model pickers and GPU controls

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 9: `Ui/controllers.py` — 필터 탭 로직

**Files:**
- Modify: `Ui/controllers.py`
- Test: `tests/test_controllers.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_controllers.py`의 기존 두 GPU 테스트(`test_update_gpu_info_shows_failure_reason_when_no_gpus`, `test_update_gpu_info_keeps_plain_no_gpu_when_nvml_healthy`)의 `fake_self`에 필터 셋업 스텁을 추가한다 (두 곳 모두):

```python
    fake_self = SimpleNamespace(
        w=w,
        _setup_gpu_widget=lambda *a, **k: None,
        _setup_tts_gpu_widget=lambda *a, **k: None,
        _setup_filter_gpu_widget=lambda *a, **k: None,
    )
```

파일 끝에 신규 테스트 추가:

```python
# ──────────────────────────────────────────────────────────────────────────────
# 필터 탭 (_apply_filter_ui) 테스트
# ──────────────────────────────────────────────────────────────────────────────

def _fake_controller_with_filter_widgets(qapp):
    """_apply_filter_ui가 필요로 하는 필터 탭 위젯만 갖춘 가짜 self를 만든다.

    .ui 기본값을 재현: FilterGpuEnableNo가 체크된 상태(=CPU 모드)로 시작한다.
    """
    parent = QWidget()  # autoExclusive 동작을 위해 두 라디오를 같은 부모에 둔다
    yes = QRadioButton(parent)
    no = QRadioButton(parent)
    no.setChecked(True)
    gpu_radio1 = QRadioButton()  # FilterradioButton1

    w = SimpleNamespace(
        FilterGpuEnableYes=yes,
        FilterGpuEnableNo=no,
        FilterradioButton1=gpu_radio1,
    )
    state_calls = []
    set_text_calls = []
    fake_self = SimpleNamespace(
        w=w,
        _set_text=lambda name, text: set_text_calls.append((name, text)),
        _update_filter_gpu_ui_state=lambda enabled: state_calls.append(enabled),
    )
    return fake_self, state_calls, set_text_calls, parent


def test_apply_filter_ui_syncs_gpu_state_even_without_key(qapp):
    """설정에 FILTER_USE_GPU 키가 없어도(구버전 config) 현재 라디오 상태 기준으로
    GPU 선택 그룹 활성화 상태가 동기화되어야 한다 (TTS 탭과 동일한 방어)."""
    fake_self, state_calls, _texts, _keep = _fake_controller_with_filter_widgets(qapp)

    SystemController._apply_filter_ui(fake_self, {})

    assert state_calls and state_calls[-1] is False


def test_apply_filter_ui_enables_gpu_from_db_row(qapp):
    """DB 컬럼(filter_use_gpu=1)로 GPU 모드가 켜지고 상태 동기화도 일어나야 한다."""
    fake_self, state_calls, _texts, _keep = _fake_controller_with_filter_widgets(qapp)

    SystemController._apply_filter_ui(fake_self, {"filter_use_gpu": 1})

    assert fake_self.w.FilterGpuEnableYes.isChecked()
    assert state_calls and state_calls[-1] is True


def test_apply_filter_ui_applies_db_model_paths(qapp):
    fake_self, _state, set_text_calls, _keep = _fake_controller_with_filter_widgets(qapp)

    SystemController._apply_filter_ui(fake_self, {
        "emotion_location": "D:/models/emotion", "emotion_model_file": "model.safetensors",
        "router_location": "D:/models/router", "router_model_file": "router.safetensors",
    })

    assert ("EmotionLocationTextBrowser", "D:/models/emotion") in set_text_calls
    assert ("EmotionModelTextBrowser", "model.safetensors") in set_text_calls
    assert ("RouterLocationTextBrowser", "D:/models/router") in set_text_calls
    assert ("RouterModelTextBrowser", "router.safetensors") in set_text_calls


def test_apply_filter_ui_applies_json_keys(qapp):
    """config.json 키(LOCATION_ROUTER 등)도 동일하게 반영되어야 한다."""
    fake_self, _state, set_text_calls, _keep = _fake_controller_with_filter_widgets(qapp)

    SystemController._apply_filter_ui(fake_self, {
        "LOCATION_EMOTION": "E:/emo", "EMOTION_NAME": "e.safetensors",
        "LOCATION_ROUTER": "E:/rt", "ROUTER_NAME": "r.safetensors",
    })

    assert ("EmotionLocationTextBrowser", "E:/emo") in set_text_calls
    assert ("RouterLocationTextBrowser", "E:/rt") in set_text_calls


def test_apply_filter_ui_preserves_paths_when_keys_missing(qapp):
    """경로 키가 아예 없으면 기존 UI 값을 지우지 않아야 한다 (LLM 경로와 동일 원칙)."""
    fake_self, _state, set_text_calls, _keep = _fake_controller_with_filter_widgets(qapp)

    SystemController._apply_filter_ui(fake_self, {"filter_use_gpu": 0})

    touched = [name for name, _ in set_text_calls]
    assert "EmotionLocationTextBrowser" not in touched
    assert "RouterLocationTextBrowser" not in touched


def test_apply_filter_ui_selects_saved_gpu_radio(qapp):
    fake_self, _state, _texts, _keep = _fake_controller_with_filter_widgets(qapp)

    SystemController._apply_filter_ui(fake_self, {"gpu_filter": 1, "filter_use_gpu": 1})

    assert fake_self.w.FilterradioButton1.isChecked()
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `python -m pytest tests/test_controllers.py -v -k filter`
Expected: FAIL — `AttributeError: type object 'SystemController' has no attribute '_apply_filter_ui'`

- [ ] **Step 3: `Ui/controllers.py` 구현**

**(a)** 상수(`MODEL_TTS_CKPT = 3` 아래):

```python
MODEL_ROUTER = 4    # 검색분류(IntentRouter) 모델 파일 (.safetensors)
```

**(b)** `_connect_buttons()` — `EmotionFindButton` 연결 아래에 추가:

```python
        if hasattr(self.w, "RouterFindButton"):
            self.w.RouterFindButton.clicked.connect(partial(self.on_model_find_button, MODEL_ROUTER))
```

`LoadCommandButtonTTS` 연결 아래에 추가:

```python
        if hasattr(self.w, "LoadCommandButtonFilter"):
            self.w.LoadCommandButtonFilter.clicked.connect(self.on_command_fetch_filter)
```

`TTSEnableButtonYes` 연결 아래에 추가:

```python
        # 필터(감정분석/검색분류) GPU 사용 토글
        if hasattr(self.w, "FilterGpuEnableYes"):
            self.w.FilterGpuEnableYes.toggled.connect(self.on_filter_gpu_enable_toggled)
```

**(c)** `on_tts_enable_toggled`/`_update_tts_ui_state` 아래에 추가:

```python
    def on_filter_gpu_enable_toggled(self):
        """필터 GPU 사용 여부에 따라 GPU 선택 그룹을 활성화/비활성화합니다."""
        enabled = self.w.FilterGpuEnableYes.isChecked()
        self._update_filter_gpu_ui_state(enabled)

    def _update_filter_gpu_ui_state(self, enabled):
        """CPU 모드면 필터 탭의 그래픽카드 선택 그룹 전체를 잠근다."""
        grp = getattr(self.w, "FilterGPUGroupBox", None)
        if grp:
            grp.setEnabled(enabled)
```

**(d)** `_setup_tts_gpu_widget`을 제네릭 메서드로 일반화 — 기존 메서드 본문을 위젯 이름만 매개변수화한 `_setup_radio_gpu_widget`으로 옮기고, TTS/필터용 얇은 래퍼를 둔다:

```python
    def _setup_tts_gpu_widget(self, i, exists, info, pixmap, first_set):
        """TTS 탭의 개별 GPU 위젯 설정"""
        self._setup_radio_gpu_widget(
            i, exists, info, pixmap, first_set,
            img_name=f"TTSGpuImage{i}",
            radio_name=f"TTSradioButton{i}",
            label_name=f"TTSGpuLabel{i}",
        )

    def _setup_filter_gpu_widget(self, i, exists, info, pixmap, first_set):
        """필터 탭(감정분석/검색분류 공용)의 개별 GPU 위젯 설정"""
        self._setup_radio_gpu_widget(
            i, exists, info, pixmap, first_set,
            img_name=f"FilterGpuImage{i}",
            radio_name=f"FilterradioButton{i}",
            label_name=f"FilterGpuLabel{i}",
        )

    def _setup_radio_gpu_widget(self, i, exists, info, pixmap, first_set, *,
                                img_name, radio_name, label_name):
        """라디오 선택형 GPU 슬롯(이미지/라디오/라벨) 공통 설정"""
        # 이미지
        img_widget = getattr(self.w, img_name, None)
        if img_widget:
            if pixmap:
                img_widget.setPixmap(pixmap)
                img_widget.setScaledContents(True)

            if not exists:
                effect = QGraphicsColorizeEffect()
                effect.setColor(Qt.black)
                effect.setStrength(1.0)
                img_widget.setGraphicsEffect(effect)
            else:
                img_widget.setGraphicsEffect(None)

        # 라디오 버튼
        radio_widget = getattr(self.w, radio_name, None)
        if radio_widget:
            if not exists:
                radio_widget.setChecked(False)
                radio_widget.setEnabled(False)
            else:
                radio_widget.setEnabled(True)
                # 첫 번째 유효한 GPU 자동 선택
                if not first_set:
                    radio_widget.setChecked(True)

        # 라벨
        lbl_widget = getattr(self.w, label_name, None)
        if lbl_widget:
            if exists and info:
                lbl_widget.setText(f"{info['gpu_name']}\n({info['gpu_total']}MB)")
                lbl_widget.setToolTip("")  # 이전 'GPU 감지 실패' 안내가 남지 않도록
                lbl_widget.setEnabled(True)
            else:
                lbl_widget.setText("No GPU")
                lbl_widget.setEnabled(False)
```

**(e)** `_update_gpu_info()`의 5슬롯 루프에서 TTS 셋업 호출 아래에 필터 셋업을 추가:

```python
            # 2. TTS GPU 위젯 설정
            self._setup_tts_gpu_widget(i, gpu_exists, gpu_info, pixmap, first_valid_tts_gpu_radio_set)

            # 3. 필터(감정분석/검색분류) GPU 위젯 설정 — TTS와 같은 '첫 GPU 자동 선택' 규칙
            self._setup_filter_gpu_widget(i, gpu_exists, gpu_info, pixmap, first_valid_tts_gpu_radio_set)

            if gpu_exists and not first_valid_tts_gpu_radio_set:
                first_valid_tts_gpu_radio_set = True
```

같은 메서드의 실패 사유 노출 루프를 확장:

```python
                for lbl_name in ("GpuLabel0", "TTSGpuLabel0", "FilterGpuLabel0"):
```

**(f)** `_apply_basic_config()`에서 Emotion 두 줄 삭제 (필터 apply로 이동):

```python
        # 삭제:
        self._set_text("EmotionLocationTextBrowser", data.get("LOCATION_EMOTION", ""))
        self._set_text("EmotionModelTextBrowser",    data.get("EMOTION_NAME", ""))
```

**(g)** `_apply_llm_tts_ui` 아래에 신규 메서드:

```python
    def _apply_filter_ui(self, data: dict):
        """필터 탭(감정분석/검색분류 모델 + GPU) 설정을 UI에 반영 (JSON/DB 공용).
        경로 키: config.json은 LOCATION_EMOTION/LOCATION_ROUTER, DB는 emotion_location/router_location.
        키 자체가 없으면(None) 기존 UI 값을 지우지 않도록 건드리지 않는다."""
        emo_loc = data.get("LOCATION_EMOTION", data.get("emotion_location"))
        emo_name = data.get("EMOTION_NAME", data.get("emotion_model_file"))
        if emo_loc is not None:
            self._set_text("EmotionLocationTextBrowser", emo_loc)
        if emo_name is not None:
            self._set_text("EmotionModelTextBrowser", emo_name)

        router_loc = data.get("LOCATION_ROUTER", data.get("router_location"))
        router_name = data.get("ROUTER_NAME", data.get("router_model_file"))
        if router_loc is not None:
            self._set_text("RouterLocationTextBrowser", router_loc)
        if router_name is not None:
            self._set_text("RouterModelTextBrowser", router_name)

        use_gpu = data.get("FILTER_USE_GPU", data.get("filter_use_gpu"))
        if use_gpu is not None:
            yes = getattr(self.w, "FilterGpuEnableYes", None)
            no = getattr(self.w, "FilterGpuEnableNo", None)
            if bool(int(use_gpu)) and yes:
                yes.setChecked(True)
            elif not bool(int(use_gpu)) and no:
                no.setChecked(True)

        gpu_idx = data.get("GPU_FILTER", data.get("gpu_filter"))
        if gpu_idx is not None:
            rb = getattr(self.w, f"FilterradioButton{int(gpu_idx)}", None)
            if rb and rb.isEnabled():
                rb.setChecked(True)

        # 'CPU 모드'가 .ui 기본 체크 상태라 로드 값이 False면 라디오 상태가 변하지 않아
        # toggled 시그널이 발화하지 않으므로, GPU 선택 그룹 상태를 항상 명시 동기화한다.
        yes_btn = getattr(self.w, "FilterGpuEnableYes", None)
        if yes_btn:
            self._update_filter_gpu_ui_state(yes_btn.isChecked())
```

**(h)** `load_config()`의 `_apply_llm_tts_ui` try 블록 아래에 추가:

```python
        # 필터(감정분석/검색분류) 설정 반영
        try:
            self._apply_filter_ui(data)
        except Exception:
            logger.exception("필터 설정 반영 중 오류")
```

**(i)** `on_model_find_button()`에 라우터 분기 추가 (`MODEL_EMOTION` 분기 뒤):

```python
        elif model_type == MODEL_ROUTER:
            path, _ = QFileDialog.getOpenFileName(self.w, "검색분류 모델 파일 선택", "", "Router Model Files (*.safetensors)")
            if path:
                self._set_text("RouterLocationTextBrowser", os.path.dirname(path))
                self._set_text("RouterModelTextBrowser", os.path.basename(path))
```

**(j)** `save_config()` — GPU 설정 수집부(`tts_gpu_val` 루프 뒤)에 추가:

```python
        filter_gpu_val = 0
        for i in range(5):
            rb = getattr(self.w, f"FilterradioButton{i}", None)
            if rb and rb.isChecked():
                filter_gpu_val = i
                break
```

`data` 딕셔너리의 `# EMOTION & DB` 블록에서 `EMOTION_NAME` 아래에 추가:

```python
            "LOCATION_ROUTER": get_plain("RouterLocationTextBrowser"),
            "ROUTER_NAME":     get_plain("RouterModelTextBrowser"),
            "FILTER_USE_GPU":  get_radio("FilterGpuEnableYes", "FilterGpuEnableNo"),
            "GPU_FILTER":      filter_gpu_val,
```

**(k)** DB fetch 메서드 (`on_command_fetch_tts` 아래):

```python
    def on_command_fetch_filter(self):
        """DB에서 필터(감정분석/검색분류) 설정을 불러옵니다."""
        self._fetch_and_apply(MySQLManager().fetch_filter_settings, "필터 설정", self._apply_filter_ui)
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_controllers.py -v`
Expected: 기존 + 신규 전체 PASS

- [ ] **Step 5: 커밋**

```bash
git add Ui/controllers.py tests/test_controllers.py
git commit -m "feat: wire filter tab controls (router picker, shared GPU toggle, DB fetch)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 10: 전체 검증

- [ ] **Step 1: 전체 테스트 스위트**

Run: `python -m pytest tests/ -q`
Expected: 전체 PASS (실패 시 해당 태스크로 돌아가 수정)

- [ ] **Step 2: .ui 로드 + 위젯 재검증**

Task 8 Step 1의 검증 스크립트 재실행 → `OK`

- [ ] **Step 3: 스펙 대조 확인**

`docs/superpowers/specs/2026-07-16-filter-tab-koelectra-design.md`의 각 섹션(감정 argmax·UI 경로 로드 / 라우터 7라벨·extract 폴백·chat 생략 / 필터 탭 위젯·GPU 잠금 / SQL 6컬럼·fetch)이 구현되었는지 확인.

- [ ] **Step 4: 잔여 변경 확인 및 마무리**

```bash
git status -- .
git log --oneline -12 -- .
```

작업 브랜치는 `ui-layout-rebuild` 유지. 병합/PR 여부는 사용자에게 확인.

---

## 수동 검증 (자동화 불가 항목)

구현 완료 후 사용자가 실제 환경에서 확인할 것:

1. UI 실행 → "필터" 탭이 TTS 옆에 표시되고 감정분석 모델 선택이 라이브러리 탭에서 사라졌는지
2. 필터 탭에서 두 모델의 `.safetensors` 선택 → Apply → `config.json`에 `LOCATION_ROUTER`/`ROUTER_NAME`/`FILTER_USE_GPU`/`GPU_FILTER` 저장 확인
3. GPU 사용 라디오 토글 시 GPU 선택 그룹 활성/비활성 전환
4. DB 저장 후 `LoadCommandButtonFilter`로 불러오기 왕복 확인
5. 서버 기동 → 채팅에서 "지금 원달러 환율 얼마야"(검색), "심심해"(chat 생략), URL 포함 메시지(extract) 각각 라우팅 로그 확인
6. 감정분석: 실 모델로 `중립` 문장이 neutral로 나오는지 확인
