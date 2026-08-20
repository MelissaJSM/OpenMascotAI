# TTS 감정별 참조 음성 사용자 지정 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 서버 웹 UI에서 감정 5종(neutral/happy/sad/angry/surprise)의 GPT-SoVITS 원샷 참조 음성(.wav 경로·대사·언어)을 사용자가 바꾸고, 행마다 기본값으로 되돌릴 수 있게 한다.

**Architecture:** 기본값은 `Core/tts_client.py`의 코드 상수(`DEFAULT_REF_AUDIO`)에 남기고, 덮어쓴 감정만 `serverSettings.tts_ref_audio` JSON 컬럼 1개에 저장한다(`gpu_devices` 선례). `server_config.TTS.REF_AUDIO_OVERRIDES`(dict)가 런타임 진본이고, `tts_client.resolve_ref_audio()`가 덮어쓰기→같은 감정 기본→neutral 순으로 고른다. `PUT /api/config`는 저장 전에 `config_service.validate_ref_audio()`로 파일 존재·WAV 헤더·언어를 검사해 거부/경고한다. 웹 UI(`tabs/ttsfilter.js`)는 `GET /api/tts/ref-audio/defaults`로 기본값을 받아 행을 그리고, 사용자 지정 행만 `TTS_REF_AUDIO_OVERRIDES`로 보낸다.

**Tech Stack:** Python 3.13 · FastAPI · SQLite · pytest · 순수 JS(ES 모듈) 웹 UI(pywebview)

**Spec:** `docs/superpowers/specs/2026-08-20-tts-ref-audio-override-design.md`

**실행 환경 메모 (작업자 필독)**
- 리포 루트: `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI` (브랜치 `tts-ref-audio`). 서버 코드는 `OpenMascotAI_Server/` 아래. 아래 모든 경로는 `OpenMascotAI_Server/` 기준 상대 경로이고, 모든 명령은 `OpenMascotAI_Server/`에서 실행한다.
- 테스트 실행: `venv/Scripts/python.exe -m pytest <경로> -q` (pytest.ini가 `pythonpath = .`). 시작 기준 760개 테스트가 통과 상태다.
- 커밋은 리포 루트에서 `git add OpenMascotAI_Server/...` 로 한다. 커밋 메시지 끝에 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>` 한 줄.
- `Lib/GptSoVits/Emotions/*.wav`는 gitignore된 기본 참조 음성이다. **테스트는 이 파일의 존재에 의존하지 말 것** — tmp 폴더에 `wave`로 WAV를 만들어 쓴다.
- `server_config` 전역을 바꾸는 테스트는 `restore_config_after`(tests/conftest.py) 픽스처를 받는다. `tests/manager/test_manager_app.py`에는 autouse `restore_server_config_globals`가 이미 있다.

---

## 파일 구조

| 파일 | 역할 | 변경 |
|---|---|---|
| `Core/server_config.py` | 설정 전역·DB 컬럼 매핑·스냅샷 | `TTS.REF_AUDIO_OVERRIDES`, `TTS_EMOTION_KEYS`/`TTS_PROMPT_LANGS` 상수, `parse_ref_audio_overrides()`, `_apply`/`snapshot`/`DB_TO_APPLY` 1줄씩 |
| `Core/sql_schema.py` | SQLite 기대 스키마 | `tts_ref_audio TEXT DEFAULT '{}'` |
| `Core/sql_settings.py` | serverSettings 저장 | `SAVE_COLUMNS` + 값 튜플에 JSON 1개 |
| `Core/tts_client.py` | TTS 요청·참조 음성 결정 | `DEFAULT_REF_AUDIO`, `EMOTION_LABELS`, `normalize_emotion()`, `default_ref_audio()`, `resolve_ref_audio()`; `text_to_speech`는 이들을 쓴다 |
| `Core/manager/config_service.py` | 설정 검증 | `validate_ref_audio()`, `_wav_duration()` |
| `Core/manager/app.py` | 관리 REST | `PUT /api/config` 검증+`warnings`, `GET /api/tts/ref-audio/defaults` |
| `Ui/web/js/api.js` | REST 래퍼 | 오류 메시지에 응답 `detail` 포함 |
| `Ui/web/js/main.js` | 저장 흐름 | 저장 결과를 탭 `onSaved()`에 전달, 오류·경고를 System 로그에 |
| `Ui/web/js/tabs/ttsfilter.js` | TTS 탭 | 감정별 참조 음성 fieldset, `cn→zh` |
| `tests/test_tts_client.py` | 기존 TTS 클라 테스트 | resolve/페이로드 테스트 추가 |
| `tests/test_server_config.py` | 설정 해석 테스트 | 파서·라운드트립 테스트 추가 |
| `tests/test_sql_filter.py` | 스키마·저장 테스트 | JSON 컬럼 저장 테스트 추가 |
| `tests/manager/test_config_service.py` | 검증기 테스트 | `validate_ref_audio` 테스트 추가 |
| `tests/manager/test_manager_app.py` | REST 테스트 | PUT 거부/경고, defaults API 테스트 추가 |
| `tests/test_web_ui_static.py` (신규) | 웹 UI 정적 텍스트 검사 | `cn` 부재·`zh` 존재, 참조 음성 UI 존재 |

---

### Task 1: server_config — 덮어쓰기 설정 필드·파서·스냅샷·DB 매핑

**Files:**
- Modify: `Core/server_config.py` (class TTS 줄 99~108, `DB_TO_APPLY` 줄 146~147 부근, `_apply` 줄 229~236, `snapshot` 줄 292~294)
- Test: `tests/test_server_config.py`

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/test_server_config.py` 끝에 추가

```python
# ── TTS 감정별 참조 음성 덮어쓰기 (2026-08-20) ───────────────────────────────

def test_parse_ref_audio_overrides_accepts_dict_and_json_string():
    raw = {"happy": {"path": "C:/v/h.wav", "text": "안녕", "lang": "KO"}}
    assert server_config.parse_ref_audio_overrides(raw) == {
        "happy": {"path": "C:/v/h.wav", "text": "안녕", "lang": "ko"}}
    assert server_config.parse_ref_audio_overrides(json.dumps(raw)) == {
        "happy": {"path": "C:/v/h.wav", "text": "안녕", "lang": "ko"}}


def test_parse_ref_audio_overrides_drops_garbage():
    """빈 문자열·깨진 JSON·비dict·미지 감정·비dict 항목은 전부 버린다 (GPU_DEVICES와 같은 방어)."""
    assert server_config.parse_ref_audio_overrides("") == {}
    assert server_config.parse_ref_audio_overrides("{not json") == {}
    assert server_config.parse_ref_audio_overrides(["happy"]) == {}
    assert server_config.parse_ref_audio_overrides(None) == {}
    assert server_config.parse_ref_audio_overrides(
        {"joy": {"path": "x"}, "sad": "oops", "angry": {"path": "C:/a.wav"}}
    ) == {"angry": {"path": "C:/a.wav", "text": "", "lang": "ko"}}


def test_apply_and_snapshot_roundtrip_ref_audio_overrides(restore_config_after):
    snap = server_config.snapshot()
    snap["TTS_REF_AUDIO_OVERRIDES"] = json.dumps(
        {"sad": {"path": "C:/v/s.wav", "text": "슬퍼", "lang": "ko"}})
    server_config._apply(snap)
    assert server_config.TTS.REF_AUDIO_OVERRIDES == {
        "sad": {"path": "C:/v/s.wav", "text": "슬퍼", "lang": "ko"}}
    again = server_config.snapshot()
    assert again["TTS_REF_AUDIO_OVERRIDES"] == {
        "sad": {"path": "C:/v/s.wav", "text": "슬퍼", "lang": "ko"}}
    server_config._apply(again)            # 라운드트립 불변
    assert server_config.snapshot()["TTS_REF_AUDIO_OVERRIDES"] == again["TTS_REF_AUDIO_OVERRIDES"]


def test_apply_without_key_resets_overrides_to_empty(restore_config_after):
    server_config._apply({**server_config.snapshot(),
                          "TTS_REF_AUDIO_OVERRIDES": {"happy": {"path": "C:/h.wav"}}})
    data = server_config.snapshot()
    data.pop("TTS_REF_AUDIO_OVERRIDES")
    server_config._apply(data)
    assert server_config.TTS.REF_AUDIO_OVERRIDES == {}


def test_db_to_apply_maps_tts_ref_audio_column():
    assert server_config.DB_TO_APPLY["tts_ref_audio"] == "TTS_REF_AUDIO_OVERRIDES"


def test_reload_reads_tts_ref_audio_json_column(tmp_path, monkeypatch, restore_config_after):
    _seed_db(tmp_path, monkeypatch,
             tts_ref_audio=json.dumps({"angry": {"path": "C:/a.wav", "text": "화", "lang": "ko"}}))
    assert server_config.reload() is True
    assert server_config.TTS.REF_AUDIO_OVERRIDES == {
        "angry": {"path": "C:/a.wav", "text": "화", "lang": "ko"}}
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_server_config.py -q -k ref_audio`
Expected: FAIL — `AttributeError: module 'Core.server_config' has no attribute 'parse_ref_audio_overrides'` (마지막 테스트는 `_seed_db`가 `tts_ref_audio` 컬럼이 없어 `sqlite3.OperationalError` — Task 2에서 해결).

- [ ] **Step 3: 구현** — `Core/server_config.py`

(a) `class TTS` 끝(`TTS_GPU_INDEX` 줄 다음)에 필드 추가:

```python
    TTS_GPU_INDEX: int = -1         # 사용할 GPU(Vulkan gpu_id). -1=자동(기본 어댑터)
    # 감정별 참조 음성(원샷) 사용자 지정 — {감정키: {"path","text","lang"}}.
    # 덮어쓴 감정만 담고, 없는 키 = Core/tts_client.DEFAULT_REF_AUDIO의 내장 기본값.
    REF_AUDIO_OVERRIDES: dict = {}


# 참조 음성 감정 키·대사 언어 화이트리스트 — tts_client·config_service·UI가 공유하는 진본.
# (tts_client가 이 모듈을 import하므로 상수는 여기에 둔다 — 역방향 import 금지)
TTS_EMOTION_KEYS = ("neutral", "happy", "sad", "angry", "surprise")
TTS_PROMPT_LANGS = ("ko", "ja", "en", "zh")


def parse_ref_audio_overrides(value) -> dict:
    """dict 또는 JSON 문자열을 정규화된 덮어쓰기 dict로 만든다.

    빈 문자열·깨진 JSON·dict가 아닌 값은 {} (GPU_DEVICES와 같은 방어).
    감정 키는 TTS_EMOTION_KEYS 화이트리스트로 거르고, 항목은 path/text/lang 문자열만
    남긴다(lang은 소문자, 비면 "ko"). 파일 존재·언어 유효성 검사는 여기서 하지 않는다
    (저장 경로의 config_service.validate_ref_audio 몫).
    """
    if isinstance(value, str):
        try:
            value = json.loads(value) if value.strip() else {}
        except ValueError:
            return {}
    if not isinstance(value, dict):
        return {}
    out = {}
    for key, item in value.items():
        if key not in TTS_EMOTION_KEYS or not isinstance(item, dict):
            continue
        out[key] = {
            "path": str(item.get("path") or ""),
            "text": str(item.get("text") or ""),
            "lang": (str(item.get("lang") or "ko")).strip().lower(),
        }
    return out
```

(b) `DB_TO_APPLY`의 `"tts_gpu_index": "TTS_GPU_INDEX",` 줄 다음에:

```python
    "tts_ref_audio": "TTS_REF_AUDIO_OVERRIDES",
```

(c) `_apply`의 `TTS.TTS_GPU_INDEX = int(data.get("TTS_GPU_INDEX", -1))` 다음에:

```python
    TTS.REF_AUDIO_OVERRIDES = parse_ref_audio_overrides(data.get("TTS_REF_AUDIO_OVERRIDES", {}))
```

(d) `snapshot`의 `"TTS_GPU_INDEX": TTS.TTS_GPU_INDEX,` 다음에 (얕은 복사 — 호출부가 머지하며 전역 dict를 건드리지 않게):

```python
        "TTS_REF_AUDIO_OVERRIDES": dict(TTS.REF_AUDIO_OVERRIDES),
```

- [ ] **Step 4: 통과 확인 (마지막 1개는 Task 2까지 실패)**

Run: `venv/Scripts/python.exe -m pytest tests/test_server_config.py -q -k ref_audio`
Expected: 5 passed, 1 failed (`test_reload_reads_tts_ref_audio_json_column` — 컬럼 부재)

- [ ] **Step 5: 커밋하지 않음** — Task 2와 함께 커밋한다 (SAVE_COLUMNS↔DB_TO_APPLY 대조 가드 `tests/test_sql_filter.py::test_save_command_columns_match_db_to_apply_keys`가 이 시점엔 실패한다).

---

### Task 2: SQLite 스키마·저장 컬럼

**Files:**
- Modify: `Core/sql_schema.py` (serverSettings columns, `asr_port` 줄 90 다음)
- Modify: `Core/sql_settings.py` (`SAVE_COLUMNS` 줄 32, `save_command` 값 튜플 끝)
- Test: `tests/test_sql_filter.py`

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/test_sql_filter.py` 끝에 추가 (파일 상단 import에 `json`이 없으면 `import json` 추가; `db` 픽스처·`server_config` import는 이미 있다)

```python
def test_save_command_persists_tts_ref_audio_json(db, monkeypatch):
    """감정별 참조 음성 덮어쓰기는 tts_ref_audio 컬럼에 JSON 문자열로 저장된다."""
    monkeypatch.setattr(server_config.TTS, "REF_AUDIO_OVERRIDES",
                        {"happy": {"path": "C:/v/h.wav", "text": "기뻐", "lang": "ko"}})
    assert db.save_command() is True
    row = db.connection.execute(
        "SELECT tts_ref_audio FROM serverSettings WHERE id = 1").fetchone()
    assert json.loads(row[0]) == {"happy": {"path": "C:/v/h.wav", "text": "기뻐", "lang": "ko"}}


def test_schema_seeds_tts_ref_audio_as_empty_object(db):
    row = db.connection.execute(
        "SELECT tts_ref_audio FROM serverSettings WHERE id = 1").fetchone()
    assert row[0] == "{}"
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_sql_filter.py -q`
Expected: 3 failed (위 2개 + `test_save_command_columns_match_db_to_apply_keys` — `DB_TO_APPLY에만: ['tts_ref_audio']`)

- [ ] **Step 3: 구현**

`Core/sql_schema.py` — serverSettings `columns`의 `"asr_port": "INTEGER NOT NULL DEFAULT 3983",` 다음에:

```python
            # TTS 감정별 참조 음성 덮어쓰기 (JSON 객체 문자열, 2026-08-20) — '{}' = 전부 기본값
            "tts_ref_audio": "TEXT DEFAULT '{}'",
```

`Core/sql_settings.py` — `SAVE_COLUMNS`의 `"asr_enabled", "asr_model", "asr_gpu_index", "asr_port",` 다음에:

```python
    "tts_ref_audio",
```

`save_command`의 `values` 튜플 끝, `int(server_config.PORTS.ASR_PORT),` 다음에:

```python
            json.dumps(getattr(server_config.TTS, "REF_AUDIO_OVERRIDES", {}) or {},
                       ensure_ascii=False),
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_sql_filter.py tests/test_server_config.py tests/test_sql_register.py tests/manager/test_db_service.py -q`
Expected: 전부 passed (Task 1의 reload 테스트 포함)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/server_config.py OpenMascotAI_Server/Core/sql_schema.py OpenMascotAI_Server/Core/sql_settings.py OpenMascotAI_Server/tests/test_server_config.py OpenMascotAI_Server/tests/test_sql_filter.py
git commit -m "feat(server): TTS 참조 음성 덮어쓰기 설정 필드·JSON 컬럼(tts_ref_audio)"
```

---

### Task 3: tts_client — 기본값 상수 분리·`resolve_ref_audio`

**Files:**
- Modify: `Core/tts_client.py` (줄 24~56 `REF_AUDIO_MAP`, 줄 63~124 `text_to_speech`)
- Test: `tests/test_tts_client.py`

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/test_tts_client.py` 끝에 추가 (파일 상단에 `import os`, `import wave` 추가)

```python
# ── 참조 음성 결정 (resolve_ref_audio, 2026-08-20) ───────────────────────────

def _make_wav(path, seconds=1.0, rate=16000):
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(b"\x00\x00" * int(rate * seconds))
    return str(path)


def _fake_defaults(tmp_path, *, with_neutral=True, with_happy=True):
    """DEFAULT_REF_AUDIO 대역 — 실제 Lib/GptSoVits/Emotions 파일에 의존하지 않는다."""
    d = {}
    for key in ("neutral", "happy", "sad", "angry", "surprise"):
        p = tmp_path / f"{key}.wav"
        if (key == "neutral" and with_neutral) or (key == "happy" and with_happy) or key not in ("neutral", "happy"):
            _make_wav(p)
        d[key] = {"path": str(p), "text": f"{key}-default", "lang": "ja"}
    return d


def test_resolve_prefers_override_when_file_exists(tmp_path, monkeypatch):
    monkeypatch.setattr(tts_client, "DEFAULT_REF_AUDIO", _fake_defaults(tmp_path))
    custom = _make_wav(tmp_path / "my_happy.wav")
    monkeypatch.setattr(TTS, "REF_AUDIO_OVERRIDES",
                        {"happy": {"path": custom, "text": "내 목소리", "lang": "ko"}})
    ref = tts_client.resolve_ref_audio("happy")
    assert ref == {"path": custom, "text": "내 목소리", "lang": "ko", "is_default": False}


def test_resolve_falls_back_to_same_emotion_default_when_override_missing(tmp_path, monkeypatch):
    monkeypatch.setattr(tts_client, "DEFAULT_REF_AUDIO", _fake_defaults(tmp_path))
    monkeypatch.setattr(TTS, "REF_AUDIO_OVERRIDES",
                        {"happy": {"path": str(tmp_path / "gone.wav"), "text": "x", "lang": "ko"}})
    ref = tts_client.resolve_ref_audio("happy")
    assert ref["path"] == str(tmp_path / "happy.wav")
    assert ref["text"] == "happy-default" and ref["lang"] == "ja" and ref["is_default"] is True


def test_resolve_falls_back_to_neutral_when_own_default_missing(tmp_path, monkeypatch):
    monkeypatch.setattr(tts_client, "DEFAULT_REF_AUDIO", _fake_defaults(tmp_path, with_happy=False))
    monkeypatch.setattr(TTS, "REF_AUDIO_OVERRIDES", {})
    ref = tts_client.resolve_ref_audio("happy")
    assert ref["path"] == str(tmp_path / "neutral.wav") and ref["is_default"] is True


def test_resolve_normalizes_korean_and_unknown_emotions(tmp_path, monkeypatch):
    monkeypatch.setattr(tts_client, "DEFAULT_REF_AUDIO", _fake_defaults(tmp_path))
    monkeypatch.setattr(TTS, "REF_AUDIO_OVERRIDES", {})
    assert tts_client.normalize_emotion("기쁨") == "happy"
    assert tts_client.normalize_emotion("HAPPY") == "happy"
    assert tts_client.normalize_emotion("모르는감정") == "neutral"
    assert tts_client.normalize_emotion(None) == "neutral"
    assert tts_client.resolve_ref_audio("슬픔")["path"] == str(tmp_path / "sad.wav")


def test_default_ref_audio_returns_absolute_paths_for_all_emotions():
    for key in tts_client.EMOTION_KEYS:
        d = tts_client.default_ref_audio(key)
        assert os.path.isabs(d["path"]) and d["path"].endswith(f"{key}.wav")
        assert d["text"] and d["lang"] == "ja"
    assert set(tts_client.EMOTION_LABELS) == set(tts_client.EMOTION_KEYS)


def test_payload_uses_override_reference(tmp_path, monkeypatch):
    captured = {}

    class FakeResponse:
        status_code = 200
        headers = {"Content-Type": "audio/wav"}
        content = b"RIFFfake"

    monkeypatch.setattr(tts_client.requests, "post",
                        lambda url, json=None, timeout=None: captured.update(payload=json) or FakeResponse())
    monkeypatch.setattr(tts_client, "DEFAULT_REF_AUDIO", _fake_defaults(tmp_path))
    custom = _make_wav(tmp_path / "angry_custom.wav")
    monkeypatch.setattr(TTS, "REF_AUDIO_OVERRIDES",
                        {"angry": {"path": custom, "text": "화났어", "lang": "ko"}})

    tts_client.text_to_speech("문장", "분노")
    p = captured["payload"]
    assert p["ref_audio_path"] == custom and p["prompt_text"] == "화났어" and p["prompt_lang"] == "ko"


def test_ref_audio_map_alias_still_exists():
    """하위 호환 — 외부 코드가 REF_AUDIO_MAP 이름으로 기본값을 읽을 수 있다."""
    assert tts_client.REF_AUDIO_MAP is tts_client.DEFAULT_REF_AUDIO
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_tts_client.py -q`
Expected: 새 테스트 FAIL (`AttributeError: ... 'DEFAULT_REF_AUDIO'` 등), 기존 2개는 PASS

- [ ] **Step 3: 구현** — `Core/tts_client.py`

(a) import 블록을 다음으로 교체:

```python
import os
import threading
import requests
from typing import Optional

# 프로젝트 설정
from Core.server_config import TTS, TTS_EMOTION_KEYS, TTS_PROMPT_LANGS
```

(b) 줄 24~56의 `# 감정별 참조 오디오 및 프롬프트 설정` 주석부터 `REF_AUDIO_MAP = {...}` 닫는 `}`까지를 다음으로 교체:

```python
# 프로젝트 루트 (OpenMascotAI_Server) — 기본 참조 음성 상대 경로의 기준
PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))

# 감정 키·한국어 라벨 — UI 표시용 (키 순서는 server_config.TTS_EMOTION_KEYS가 진본)
EMOTION_KEYS = TTS_EMOTION_KEYS
PROMPT_LANGS = TTS_PROMPT_LANGS
EMOTION_LABELS = {"neutral": "보통", "happy": "기쁨", "sad": "슬픔",
                  "angry": "분노", "surprise": "당황"}
_KO_TO_EN = {label: key for key, label in EMOTION_LABELS.items()}

# 감정별 내장 참조 오디오(원샷 프롬프트) 기본값 — 경로·그 음성의 대사·대사 언어.
# 경로는 프로젝트 루트 기준 상대 경로다 (default_ref_audio가 절대 경로로 바꾼다).
# 사용자 지정은 server_config.TTS.REF_AUDIO_OVERRIDES — resolve_ref_audio가 합친다.
DEFAULT_REF_AUDIO = {
    # 1. 보통 (Neutral) - 기본값
    "neutral": {
        "path": "Lib/GptSoVits/Emotions/neutral.wav",
        "text": "ここから先は結果に応じてボイスを選んでいただきます。",
        "lang": "ja"
    },
    # 2. 기쁨 (Happy)
    "happy": {
        "path": "Lib/GptSoVits/Emotions/happy.wav",
        "text": "ふわふわしっぽの5番生あなたの心の一番星",
        "lang": "ja"
    },
    # 3. 슬픔/상처 (Sad)
    "sad": {
        "path": "Lib/GptSoVits/Emotions/sad.wav",
        "text": "今回は残念でしたね。",
        "lang": "ja"
    },
    # 4. 분노/불안 (Angry)
    "angry": {
        "path": "Lib/GptSoVits/Emotions/angry.wav",
        "text": "言ったじゃないですか",
        "lang": "ja"
    },
    # 5. 당황 (Surprise)
    "surprise": {
        "path": "Lib/GptSoVits/Emotions/surprise.wav",
        "text": "あーでも無理はダメです",
        "lang": "ja"
    },
}
REF_AUDIO_MAP = DEFAULT_REF_AUDIO   # 하위 호환 별칭 (구 이름)


def normalize_emotion(emotion) -> str:
    """감정 키 보정 — 영어 키(대소문자 무시)·한글 라벨을 받고, 모르면 neutral."""
    raw = str(emotion or "").strip()
    key = raw.lower()
    if key in DEFAULT_REF_AUDIO:
        return key
    return _KO_TO_EN.get(raw, "neutral")


def default_ref_audio(emotion_key: str) -> dict:
    """내장 기본 참조 음성 — 절대 경로로 변환한 {"path","text","lang"}."""
    cfg = DEFAULT_REF_AUDIO[emotion_key]
    path = cfg["path"]
    if not os.path.isabs(path):
        path = os.path.join(PROJECT_ROOT, path)
    return {"path": path, "text": cfg["text"], "lang": cfg["lang"]}


def resolve_ref_audio(emotion_key: str) -> dict:
    """감정에 쓸 참조 음성을 고른다 → {"path","text","lang","is_default"}.

    우선순위: 사용자 지정(파일 존재 시) → 같은 감정의 내장 기본(파일 존재 시) → neutral 내장 기본.
    사용자 지정 파일이 사라졌으면 경고 1줄 남기고 기본으로 떨어진다.
    """
    key = normalize_emotion(emotion_key)
    overrides = getattr(TTS, "REF_AUDIO_OVERRIDES", {}) or {}
    custom = overrides.get(key)
    if isinstance(custom, dict):
        path = str(custom.get("path") or "")
        if path and os.path.isfile(path):
            return {"path": path, "text": str(custom.get("text") or ""),
                    "lang": str(custom.get("lang") or "ko"), "is_default": False}
        print(f"⚠️ 경고: 사용자 지정 참조 오디오를 찾을 수 없습니다({key}): {path} — 기본값으로 대체합니다.")

    own = default_ref_audio(key)
    if os.path.isfile(own["path"]):
        return {**own, "is_default": True}
    print(f"⚠️ 경고: 참조 오디오 파일을 찾을 수 없습니다: {own['path']}")
    if key != "neutral":
        print("⚠️ 기본(neutral) 참조 오디오로 대체합니다.")
    return {**default_ref_audio("neutral"), "is_default": True}
```

(c) `text_to_speech` 본문에서 `api_url = ...` 다음부터 `payload = {` 직전까지(감정 보정·`ref_config`·절대 경로 변환·존재 확인 블록 전부)를 다음으로 교체:

```python
    emotion_key = normalize_emotion(emotion)
    print(f"🗣️ TTS 요청: '{text}' (감정: {emotion} -> {emotion_key})")

    # 감정에 맞는 참조 오디오 — 사용자 지정 → 내장 기본 → neutral 순 (resolve_ref_audio)
    ref = resolve_ref_audio(emotion_key)
    ref_path = ref["path"]
    prompt_text = ref["text"]
    prompt_lang = ref["lang"]
```

`payload` dict와 그 아래 요청 코드는 그대로 둔다(`ref_path`/`prompt_text`/`prompt_lang` 변수명이 같다).

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_tts_client.py tests/test_server_config.py -q`
Expected: 전부 passed

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/tts_client.py OpenMascotAI_Server/tests/test_tts_client.py
git commit -m "feat(server): tts_client 참조 음성 결정을 resolve_ref_audio로 분리(사용자 지정→기본→neutral)"
```

---

### Task 4: config_service — 참조 음성 검증기

**Files:**
- Modify: `Core/manager/config_service.py`
- Test: `tests/manager/test_config_service.py`

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/manager/test_config_service.py` 끝에 추가 (상단에 `import wave` 추가)

```python
# ── 참조 음성 검증 (validate_ref_audio, 2026-08-20) ──────────────────────────
from Core.manager.config_service import validate_ref_audio


def _wav(path, seconds, rate=16000):
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate)
        w.writeframes(b"\x00\x00" * int(rate * seconds))
    return str(path)


def test_validate_ref_audio_passes_good_file(tmp_path):
    ok = _wav(tmp_path / "ok.wav", 5.0)
    errors, warnings = validate_ref_audio({"happy": {"path": ok, "text": "대사", "lang": "ko"}})
    assert errors == [] and warnings == []


def test_validate_ref_audio_rejects_missing_file_and_bad_lang(tmp_path):
    errors, _ = validate_ref_audio({"happy": {"path": str(tmp_path / "no.wav"), "text": "x", "lang": "ko"}})
    assert len(errors) == 1 and "happy" in errors[0] and "파일이 없습니다" in errors[0]
    ok = _wav(tmp_path / "ok.wav", 5.0)
    errors, _ = validate_ref_audio({"sad": {"path": ok, "text": "x", "lang": "fr"}})
    assert len(errors) == 1 and "언어" in errors[0]


def test_validate_ref_audio_rejects_non_wav_and_unreadable(tmp_path):
    mp3 = tmp_path / "voice.mp3"; mp3.write_bytes(b"ID3junk")
    errors, _ = validate_ref_audio({"angry": {"path": str(mp3), "text": "x", "lang": "ko"}})
    assert len(errors) == 1 and ".wav" in errors[0]
    fake = tmp_path / "fake.wav"; fake.write_bytes(b"not a wav at all")
    errors, _ = validate_ref_audio({"angry": {"path": str(fake), "text": "x", "lang": "ko"}})
    assert len(errors) == 1 and "WAV" in errors[0]


def test_validate_ref_audio_rejects_unknown_emotion_and_empty_path(tmp_path):
    errors, _ = validate_ref_audio({"joy": {"path": "C:/x.wav", "text": "", "lang": "ko"}})
    assert len(errors) == 1 and "감정" in errors[0]
    errors, _ = validate_ref_audio({"neutral": {"path": "", "text": "", "lang": "ko"}})
    assert len(errors) == 1 and "경로" in errors[0]
    errors, _ = validate_ref_audio("nope")
    assert len(errors) == 1


def test_validate_ref_audio_warns_on_duration_and_empty_text(tmp_path):
    short = _wav(tmp_path / "short.wav", 2.0)
    long_ = _wav(tmp_path / "long.wav", 15.0)
    errors, warnings = validate_ref_audio({
        "happy": {"path": short, "text": "", "lang": "ko"},
        "sad": {"path": long_, "text": "대사", "lang": "ja"},
    })
    assert errors == []
    assert len(warnings) == 3
    assert any("happy" in w and "2.0초" in w for w in warnings)
    assert any("happy" in w and "대사" in w for w in warnings)
    assert any("sad" in w and "15.0초" in w for w in warnings)


def test_validate_ref_audio_empty_overrides_is_fine():
    assert validate_ref_audio({}) == ([], [])
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager/test_config_service.py -q`
Expected: ImportError — `cannot import name 'validate_ref_audio'`

- [ ] **Step 3: 구현** — `Core/manager/config_service.py` 끝에 추가 (상단 import에 `import os`, `import wave` 추가; `import Core.server_config as server_config` 추가)

```python
# ── TTS 감정별 참조 음성 검증 (PUT /api/config 전처리) ──────────────────────
REF_AUDIO_MIN_SEC = 3.0     # GPT-SoVITS 권장 참조 길이 하한
REF_AUDIO_MAX_SEC = 10.0    # 상한 — 벗어나면 거부가 아니라 경고


def _wav_duration(path: str):
    """WAV 길이(초). 읽지 못하면 None.

    venv에 soundfile이 있으면 그걸 쓴다(float/확장 포맷도 읽음). 없으면 표준 wave.
    """
    try:
        import soundfile  # 선택 의존 — Lib/GptSoVits 환경에는 있고 최소 설치엔 없을 수 있다
        info = soundfile.info(path)
        return float(info.duration) if info.samplerate else None
    except ImportError:
        pass
    except Exception:
        return None
    try:
        with wave.open(path, "rb") as w:
            rate = w.getframerate()
            return (w.getnframes() / rate) if rate else None
    except (wave.Error, EOFError, OSError):
        return None


def validate_ref_audio(overrides) -> tuple[list[str], list[str]]:
    """감정별 참조 음성 덮어쓰기 검증 → (errors, warnings).

    errors가 하나라도 있으면 호출부는 저장을 거부한다(400). warnings는 저장은 하되
    사용자에게 알린다. 메시지는 전부 "참조 음성[감정키]: 사유" 형식 — UI가 감정키로
    행을 찾아 옆에 표시한다.
    """
    errors, warnings = [], []
    if not isinstance(overrides, dict):
        return ["TTS_REF_AUDIO_OVERRIDES는 객체(JSON object)여야 합니다"], []
    for key, item in overrides.items():
        label = f"참조 음성[{key}]"
        if key not in server_config.TTS_EMOTION_KEYS:
            errors.append(f"{label}: 알 수 없는 감정 키입니다")
            continue
        if not isinstance(item, dict):
            errors.append(f"{label}: 항목 형식이 잘못되었습니다")
            continue
        lang = str(item.get("lang") or "").strip().lower()
        if lang not in server_config.TTS_PROMPT_LANGS:
            errors.append(f"{label}: 지원하지 않는 대사 언어 '{lang}' (ko/ja/en/zh)")
        path = str(item.get("path") or "")
        if not path:
            errors.append(f"{label}: 파일 경로가 비어 있습니다")
            continue
        if not os.path.isfile(path):
            errors.append(f"{label}: 파일이 없습니다 — {path}")
            continue
        if not path.lower().endswith(".wav"):
            errors.append(f"{label}: .wav 파일만 지원합니다 — {os.path.basename(path)}")
            continue
        duration = _wav_duration(path)
        if duration is None:
            errors.append(f"{label}: WAV 헤더를 읽을 수 없습니다 — {os.path.basename(path)}")
            continue
        if not (REF_AUDIO_MIN_SEC <= duration <= REF_AUDIO_MAX_SEC):
            warnings.append(f"{label}: 길이 {duration:.1f}초 — 권장 {REF_AUDIO_MIN_SEC:.0f}~"
                            f"{REF_AUDIO_MAX_SEC:.0f}초를 벗어나 품질이 떨어질 수 있습니다")
        if not str(item.get("text") or "").strip():
            warnings.append(f"{label}: 대사가 비어 있습니다 — 참조 음성의 대사를 넣어야 억양·품질이 좋아집니다")
    return errors, warnings
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager/test_config_service.py -q`
Expected: 전부 passed

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/config_service.py OpenMascotAI_Server/tests/manager/test_config_service.py
git commit -m "feat(server): 참조 음성 검증기 validate_ref_audio (파일·WAV 헤더·언어 거부, 길이·대사 경고)"
```

---

### Task 5: 관리 REST — PUT 검증·warnings, defaults API

**Files:**
- Modify: `Core/manager/app.py` (`put_config` 줄 255~268, 그 아래에 새 라우트)
- Test: `tests/manager/test_manager_app.py`

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/manager/test_manager_app.py`의 `test_config_gpu_valid_flag` 앞(설정 섹션 끝)에 추가 (상단에 `import wave` 추가)

```python
def _wav(path, seconds, rate=16000):
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate)
        w.writeframes(b"\x00\x00" * int(rate * seconds))
    return str(path)


def test_config_put_rejects_bad_ref_audio_without_saving(tmp_path, monkeypatch):
    before = FakeDB.saved
    with make_client(tmp_path, monkeypatch) as c:
        r = c.put("/api/config", json={"TTS_REF_AUDIO_OVERRIDES": {
            "happy": {"path": str(tmp_path / "none.wav"), "text": "x", "lang": "ko"}}})
        assert r.status_code == 400
        assert "참조 음성[happy]" in r.json()["detail"]
        assert c.get("/api/config").json()["config"]["TTS_REF_AUDIO_OVERRIDES"] == {}
    assert FakeDB.saved == before          # 거부 시 DB 저장 0


def test_config_put_saves_ref_audio_and_returns_warnings(tmp_path, monkeypatch):
    short = _wav(tmp_path / "short.wav", 2.0)
    with make_client(tmp_path, monkeypatch) as c:
        r = c.put("/api/config", json={"TTS_REF_AUDIO_OVERRIDES": {
            "sad": {"path": short, "text": "", "lang": "ko"}}})
        assert r.status_code == 200
        body = r.json()
        assert body["ok"] is True and body["db_saved"] is True
        assert len(body["warnings"]) == 2 and all("참조 음성[sad]" in w for w in body["warnings"])
        cfg = c.get("/api/config").json()["config"]
        assert cfg["TTS_REF_AUDIO_OVERRIDES"] == {"sad": {"path": short, "text": "", "lang": "ko"}}


def test_config_put_without_ref_audio_key_has_empty_warnings(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        assert c.put("/api/config", json={"LOCATION": "C:/m"}).json()["warnings"] == []


def test_config_put_empty_ref_audio_clears_overrides(tmp_path, monkeypatch):
    ok = _wav(tmp_path / "ok.wav", 5.0)
    with make_client(tmp_path, monkeypatch) as c:
        c.put("/api/config", json={"TTS_REF_AUDIO_OVERRIDES": {"angry": {"path": ok, "text": "t", "lang": "ko"}}})
        c.put("/api/config", json={"TTS_REF_AUDIO_OVERRIDES": {}})
        assert c.get("/api/config").json()["config"]["TTS_REF_AUDIO_OVERRIDES"] == {}


def test_tts_ref_audio_defaults_endpoint(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/tts/ref-audio/defaults").json()
    keys = [e["key"] for e in body["emotions"]]
    assert keys == ["neutral", "happy", "sad", "angry", "surprise"]
    first = body["emotions"][0]
    assert first["label"] == "보통" and os.path.isabs(first["path"]) and first["path"].endswith("neutral.wav")
    assert first["text"] and first["lang"] == "ja"
    assert body["langs"] == ["ko", "ja", "en", "zh"]
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager/test_manager_app.py -q -k "ref_audio"`
Expected: 5 failed (400 대신 200 / `warnings` 키 없음 / 404)

- [ ] **Step 3: 구현** — `Core/manager/app.py`

`put_config`를 다음으로 교체:

```python
    @app.put("/api/config")
    async def put_config(data: dict):
        # 참조 음성 덮어쓰기는 저장 전에 검증한다 — 원본(data) 기준으로 검사해야
        # parse가 조용히 버리는 미지 감정 키도 거부할 수 있다. 거부면 전역·DB 불변.
        warnings: list[str] = []
        if "TTS_REF_AUDIO_OVERRIDES" in data:
            errors, warnings = await asyncio.to_thread(
                config_service.validate_ref_audio, data["TTS_REF_AUDIO_OVERRIDES"])
            if errors:
                raise HTTPException(400, " / ".join(errors))
        # 현 스냅샷 위에 얕은 머지 — 프런트가 전체 스냅샷을 보내는 정상 경로에서는
        # 결과가 같고, 일부 키만 담긴 요청이 와도 무관한 기존 설정이 통째로
        # 날아가지 않는다. 저장 경로는 save_command 하나 — config.json 접근 없음.
        merged = server_config.snapshot()
        merged.update(data)
        server_config._apply(merged)
        db_saved = await asyncio.to_thread(db_service.save_command)
        restarted = False
        if supervisor.procs["main"].alive:
            _fire(supervisor.restart(), "설정 변경 후 재시작")
            restarted = True
        return {"ok": True, "restarted": restarted, "db_saved": db_saved,
                "warnings": warnings}

    @app.get("/api/tts/ref-audio/defaults")
    async def tts_ref_audio_defaults():
        """감정 5종의 내장 참조 음성 기본값 — UI가 '기본' 행을 그릴 때 쓴다.
        tts_client는 requests를 끌어오므로 지연 import (기동 지연 로딩 원칙)."""
        from Core import tts_client
        return {
            "emotions": [
                {"key": key, "label": tts_client.EMOTION_LABELS[key],
                 **tts_client.default_ref_audio(key)}
                for key in server_config.TTS_EMOTION_KEYS
            ],
            "langs": list(server_config.TTS_PROMPT_LANGS),
        }
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager -q`
Expected: 전부 passed

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/app.py OpenMascotAI_Server/tests/manager/test_manager_app.py
git commit -m "feat(server): PUT /api/config 참조 음성 검증·warnings, GET /api/tts/ref-audio/defaults"
```

---

### Task 6: 웹 UI — api.js 오류 상세, main.js 저장 결과 전달

**Files:**
- Modify: `Ui/web/js/api.js`
- Modify: `Ui/web/js/main.js` (apply-btn 핸들러)

- [ ] **Step 1: `Ui/web/js/api.js`의 `req`를 교체** — 400 거부 사유(`detail`)가 사용자에게 보이도록

```js
// 관리 서버 REST 래퍼
async function req(method, path, body) {
  const opt = { method, headers: {} };
  if (body !== undefined) {
    opt.headers["Content-Type"] = "application/json";
    opt.body = JSON.stringify(body);
  }
  const r = await fetch(path, opt);
  if (!r.ok) {
    // FastAPI는 거부 사유를 {"detail": ...}에 담는다 — 문자열이면 메시지에 붙인다
    let detail = "";
    try {
      const j = await r.json();
      if (j && typeof j.detail === "string") detail = j.detail;
    } catch (_) { /* 본문이 JSON이 아니면 상태 코드만 */ }
    throw new Error(`${method} ${path} → ${r.status}${detail ? ` (${detail})` : ""}`);
  }
  return r.json();
}
```

- [ ] **Step 2: `Ui/web/js/main.js`의 apply-btn 핸들러를 교체** — 성공 시 각 탭의 `onSaved(result)`, 경고·오류는 System 로그

```js
// 설정 적용: 모든 탭의 폼 상태를 모아 PUT /api/config (기존 ApplyButton 동작)
// 저장 결과(warnings 등)는 onSaved를 가진 탭에 넘기고, 거부(400)·실패는 System 로그에 남긴다.
document.getElementById("apply-btn").addEventListener("click", async () => {
  const data = {};
  for (const mod of Object.values(tabs)) {
    if (mod.collectConfig) Object.assign(data, mod.collectConfig());
  }
  let result;
  try {
    result = await api.put("/api/config", data);
  } catch (err) {
    monitoring.appendLog({ channel: "system", css: "log-error",
                           message: `설정 저장 실패: ${err.message}` });
    return;
  }
  for (const w of (result && result.warnings) || []) {
    monitoring.appendLog({ channel: "system", css: "log-warning", message: `설정 경고: ${w}` });
  }
  for (const mod of Object.values(tabs)) {
    if (mod.onSaved) mod.onSaved(result);
  }
});
```

- [ ] **Step 3: 문법 확인** (Node가 있으면) — 없으면 건너뛴다

Run: `node --check Ui/web/js/api.js; node --check Ui/web/js/main.js`
Expected: 출력 없음(오류 없음). (`main.js`는 ES 모듈이라 `node --check`가 import 구문에서 실패할 수 있다 — 그 경우 `node --input-type=module --check < Ui/web/js/main.js`)

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/api.js OpenMascotAI_Server/Ui/web/js/main.js
git commit -m "feat(web): 저장 응답 warnings 전달·400 사유 표시 (onSaved 훅)"
```

---

### Task 7: 웹 UI — TTS 탭 감정별 참조 음성 fieldset + `cn→zh`

**Files:**
- Modify: `Ui/web/js/tabs/ttsfilter.js`
- Test: `tests/test_web_ui_static.py` (신규)

- [ ] **Step 1: 실패하는 정적 테스트 작성** — `tests/test_web_ui_static.py` 신규

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_web_ui_static.py
# 웹 UI(JS)는 pytest로 실행할 수 없으므로 계약이 되는 문자열만 정적으로 지킨다.
# ──────────────────────────────────────────────────────────────────────────────
import os
import re

WEB = os.path.join(os.path.dirname(__file__), "..", "Ui", "web", "js")


def _read(rel):
    with open(os.path.join(WEB, rel), encoding="utf-8") as f:
        return f.read()


def test_tts_language_list_uses_zh_not_cn():
    """ONNX 프론트엔드 SUPPORTED_LANGUAGES에는 'zh'만 있다 — 'cn'을 고르면 /tts가 400."""
    src = _read("tabs/ttsfilter.js")
    m = re.search(r"const LANGUAGES = \[([^\]]*)\]", src)
    assert m, "LANGUAGES 상수를 찾을 수 없음"
    items = re.findall(r'"([a-z_]+)"', m.group(1))
    assert "zh" in items and "cn" not in items
    assert items[0] == "auto"


def test_ttsfilter_has_ref_audio_ui_contract():
    src = _read("tabs/ttsfilter.js")
    for needle in ("TTS_REF_AUDIO_OVERRIDES", "/api/tts/ref-audio/defaults",
                   "tf-ref-group", "tf-ref-reset-all", "export function onSaved",
                   'pickFile({ exts: [".wav"]'):
        assert needle in src, f"{needle} 누락"


def test_main_passes_save_result_to_tabs():
    src = _read("main.js")
    assert "mod.onSaved" in src and "result.warnings" in src
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_web_ui_static.py -q`
Expected: 2 failed (`cn` 존재, 참조 음성 계약 누락), `test_main_passes_save_result_to_tabs`는 Task 6 후라 PASS

- [ ] **Step 3: 구현** — `Ui/web/js/tabs/ttsfilter.js`

(a) 상단 import 블록에 추가:

```js
import { pickFile } from "../filepicker.js";
import { basename, dirOf } from "./llm/model_paths.js";
import { appendLog } from "./monitoring.js";
```

(b) `LANGUAGES` 상수 교체 (`cn`→`zh`, ONNX 프론트엔드 `SUPPORTED_LANGUAGES`와 일치):

```js
// 언어 콤보 항목 — ONNX 프론트엔드 SUPPORTED_LANGUAGES 기준("cn"은 없다, "zh"가 맞다 — 2026-08-20)
const LANGUAGES = ["auto", "ko", "ja", "zh", "en"];

// 참조 음성 대사 언어 — 기본은 서버(/api/tts/ref-audio/defaults의 langs)로 덮인다
let PROMPT_LANGS = ["ko", "ja", "en", "zh"];
// 감정별 참조 음성 기본값 — key → {label, path, text, lang}. 서버에서 1회 받는다.
let refDefaults = {};
let refKeys = ["neutral", "happy", "sad", "angry", "surprise"];   // 서버 응답 순서로 덮인다
```

(c) `init`의 템플릿에서 언어 설정 `</div>`(`tf-lang-group` row 닫힘) 바로 뒤, `tf-tts-gpu-group` row 앞에 삽입:

```js
      <div class="row">
        <fieldset id="tf-ref-group" class="grow" disabled><legend>감정별 참조 음성 (원샷 클로닝)</legend>
          <div class="row">
            <span class="muted grow">감정마다 참조 .wav와 그 음성의 대사·언어를 지정합니다. 비워 두면 내장 기본 음성을 씁니다.</span>
            <button id="tf-ref-reset-all">전부 기본값</button>
          </div>
          <div id="tf-ref-rows"></div>
        </fieldset>
      </div>
```

(d) `init` 본문의 `renderAuxSlots(AUX_TTS);` 앞에 추가:

```js
  renderRefRows();
  document.getElementById("tf-ref-reset-all").addEventListener("click", () => {
    refKeys.forEach((k) => resetRefRow(k));
  });
  loadRefDefaults();          // 비동기 — 도착하면 '기본' 행을 채운다
```

(e) `updateTtsUiState`에 참조 그룹 활성 규칙 추가 (언어 그룹과 같은 조건):

```js
function updateTtsUiState() {
  const mode = currentTtsMode();
  const on = (mode === 1 || mode === 2);
  document.getElementById("tf-lang-group").disabled = !on;
  document.getElementById("tf-ref-group").disabled = !on;
  document.getElementById("tf-tts-gpu-group").disabled = mode !== 1;
}
```

(f) `// ── 보조 GPU 슬롯` 섹션 앞에 새 섹션 추가:

```js
// ── 감정별 참조 음성 (원샷) ──────────────────────────────────────────────────
// 행 상태는 row.dataset.custom("1"=사용자 지정 / ""=기본). 기본 행은 기본값을 회색으로
// 보여 주고 [기본값] 버튼이 잠긴다. 저장은 사용자 지정 행만 TTS_REF_AUDIO_OVERRIDES로.
// 경로·대사·라벨은 서버 문자열이므로 innerHTML에 섞지 않고 value/textContent로만 넣는다.
function refRowHtml(key) {
  return `
          <div class="row tf-ref-row" data-key="${key}">
            <span id="tf-ref-label-${key}" style="min-width:40px"></span>
            <input type="text" id="tf-ref-path-${key}" class="grow" readonly placeholder="(.wav 파일)">
            <button id="tf-ref-browse-${key}">찾기</button>
            <input type="text" id="tf-ref-text-${key}" class="grow" placeholder="참조 음성의 대사">
            <select id="tf-ref-lang-${key}">${optionsHtml(PROMPT_LANGS)}</select>
            <span id="tf-ref-badge-${key}" class="muted">기본</span>
            <button id="tf-ref-reset-${key}" disabled>기본값</button>
            <span id="tf-ref-warn-${key}" class="log-warning"></span>
          </div>`;
}

function renderRefRows() {
  const host = document.getElementById("tf-ref-rows");
  host.innerHTML = refKeys.map(refRowHtml).join("");     // key는 화이트리스트 상수뿐
  for (const key of refKeys) {
    document.getElementById(`tf-ref-label-${key}`).textContent = refLabel(key);
    document.getElementById(`tf-ref-browse-${key}`).addEventListener("click", () => onRefBrowse(key));
    document.getElementById(`tf-ref-reset-${key}`).addEventListener("click", () => resetRefRow(key));
    document.getElementById(`tf-ref-text-${key}`).addEventListener("input", () => markRefCustom(key));
    document.getElementById(`tf-ref-lang-${key}`).addEventListener("change", () => markRefCustom(key));
    setRefRow(key, refDefaults[key] || {}, false);
  }
}

function refLabel(key) {
  const d = refDefaults[key];
  return (d && d.label) || key;
}

// 서버에서 기본값 1회 수신 — 이미 사용자 지정인 행은 건드리지 않고 기본 행만 채운다.
async function loadRefDefaults() {
  let out;
  try {
    out = await api.get("/api/tts/ref-audio/defaults");
  } catch (err) {
    appendLog({ channel: "system", css: "log-warning",
                message: `참조 음성 기본값을 불러오지 못했습니다: ${err.message}` });
    return;
  }
  const emotions = (out && out.emotions) || [];
  if (Array.isArray(out.langs) && out.langs.length) PROMPT_LANGS = out.langs.map(String);
  if (emotions.length) {
    refKeys = emotions.map((e) => e.key);
    refDefaults = {};
    for (const e of emotions) refDefaults[e.key] = e;
  }
  // 키 순서/언어 목록이 바뀌었을 수 있으므로 다시 그리되, 사용자 지정 행은 값 보존
  const keep = collectRefOverrides();
  renderRefRows();
  applyRefOverrides(keep);
}

function refRow(key) {
  return document.querySelector(`.tf-ref-row[data-key="${key}"]`);
}

function setRefRow(key, item, custom) {
  const row = refRow(key);
  if (!row) return;
  const path = item.path ? String(item.path) : "";
  const pathEl = document.getElementById(`tf-ref-path-${key}`);
  pathEl.dataset.fullPath = path;
  pathEl.value = path ? basename(path) : "";
  pathEl.title = path;
  document.getElementById(`tf-ref-text-${key}`).value = item.text ? String(item.text) : "";
  setSelect(`tf-ref-lang-${key}`, item.lang || "ko");
  row.dataset.custom = custom ? "1" : "";
  pathEl.classList.toggle("muted", !custom);
  document.getElementById(`tf-ref-text-${key}`).classList.toggle("muted", !custom);
  document.getElementById(`tf-ref-badge-${key}`).textContent = custom ? "사용자" : "기본";
  document.getElementById(`tf-ref-reset-${key}`).disabled = !custom;
  document.getElementById(`tf-ref-warn-${key}`).textContent = "";
}

function markRefCustom(key) {
  const row = refRow(key);
  if (!row || row.dataset.custom === "1") return;
  row.dataset.custom = "1";
  document.getElementById(`tf-ref-path-${key}`).classList.remove("muted");
  document.getElementById(`tf-ref-text-${key}`).classList.remove("muted");
  document.getElementById(`tf-ref-badge-${key}`).textContent = "사용자";
  document.getElementById(`tf-ref-reset-${key}`).disabled = false;
}

function resetRefRow(key) {
  setRefRow(key, refDefaults[key] || {}, false);
}

async function onRefBrowse(key) {
  const cur = document.getElementById(`tf-ref-path-${key}`).dataset.fullPath || "";
  const picked = await pickFile({ exts: [".wav"], start: cur ? dirOf(cur) : "" });
  if (!picked) return;
  const pathEl = document.getElementById(`tf-ref-path-${key}`);
  pathEl.dataset.fullPath = picked;
  pathEl.value = basename(picked);
  pathEl.title = picked;
  markRefCustom(key);
}

// 사용자 지정 행만 모은다 — 없으면 {} (= 서버의 덮어쓰기 전부 삭제)
function collectRefOverrides() {
  const out = {};
  for (const key of refKeys) {
    const row = refRow(key);
    if (!row || row.dataset.custom !== "1") continue;
    out[key] = {
      path: document.getElementById(`tf-ref-path-${key}`).dataset.fullPath || "",
      text: document.getElementById(`tf-ref-text-${key}`).value,
      lang: document.getElementById(`tf-ref-lang-${key}`).value,
    };
  }
  return out;
}

function applyRefOverrides(overrides) {
  const dict = (overrides && typeof overrides === "object") ? overrides : {};
  for (const key of refKeys) {
    const item = dict[key];
    if (item && typeof item === "object") setRefRow(key, item, true);
    else setRefRow(key, refDefaults[key] || {}, false);
  }
}

// 저장 응답의 경고를 "참조 음성[감정키]: ..." 형식에서 감정키로 찾아 행 옆에 표시한다
function showRefWarnings(warnings) {
  for (const key of refKeys) {
    const el = document.getElementById(`tf-ref-warn-${key}`);
    if (el) el.textContent = "";
  }
  for (const w of warnings || []) {
    const m = /참조 음성\[([a-z]+)\]:\s*(.*)$/.exec(String(w));
    if (!m) continue;
    const el = document.getElementById(`tf-ref-warn-${m[1]}`);
    if (el) el.textContent = el.textContent ? `${el.textContent} · ${m[2]}` : m[2];
  }
}
```

(g) `applyConfig`에 한 줄 추가 (`if (has("FILTER_GPU_INDEX")) ...` 다음):

```js
  if (has("TTS_REF_AUDIO_OVERRIDES")) applyRefOverrides(data.TTS_REF_AUDIO_OVERRIDES);
```

(h) `collectConfig` 반환 객체에 추가:

```js
    TTS_REF_AUDIO_OVERRIDES: collectRefOverrides(),
```

(i) `collectConfig` 다음에 모듈 계약 함수 추가:

```js
// 저장 응답 훅 (main.js) — 참조 음성 경고를 행 옆에 표시한다
export function onSaved(result) {
  showRefWarnings((result && result.warnings) || []);
}
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_web_ui_static.py -q`
Expected: 3 passed

(선택) `node --input-type=module --check < Ui/web/js/tabs/ttsfilter.js` — 문법 오류 없음.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js OpenMascotAI_Server/tests/test_web_ui_static.py
git commit -m "feat(web): TTS 탭 감정별 참조 음성 선택·기본값 버튼, 언어 cn→zh"
```

---

### Task 8: 전체 테스트·실앱 스모크

**Files:** 없음 (검증만)

- [ ] **Step 1: 전체 테스트**

Run: `venv/Scripts/python.exe -m pytest -q`
Expected: 시작 760개 + 신규 약 25개 전부 passed, failed 0

- [ ] **Step 2: 관리 서버 실기동 스모크** (사람이 확인 — 자동화 불가)

1. 관리 서버를 평소대로 기동(`setup.bat`/`main.py` 등 기존 방식)하고 TTS/필터/RAG 탭을 연다.
2. TTS 사용을 GPU/CPU로 바꾸면 "감정별 참조 음성" 그룹이 켜지고, 5행에 내장 기본값(파일명·일본어 대사·ja)이 회색으로 보이며 [기본값] 버튼이 잠겨 있다.
3. 기쁨 행 [찾기] → 아무 .wav 선택 → 뱃지가 "사용자"로, [기본값] 활성. 대사 입력·언어 ko 선택 → 설정 적용 → 새로고침 후에도 유지(DB `tts_ref_audio` 컬럼).
4. 2초짜리 wav를 고르고 적용 → 행 옆에 길이 경고 + System 로그 경고. 존재하지 않는 경로(파일 삭제 후 적용) → 저장 실패 로그에 "참조 음성[happy]: 파일이 없습니다".
5. [기본값] → 행이 기본으로, 적용 후 `GET /api/config`의 `TTS_REF_AUDIO_OVERRIDES`가 `{}`.
6. (TTS 서버 기동 가능하면) 기쁨 감정 발화 1회 → 고른 음성 톤으로 합성됨.

- [ ] **Step 3: 스모크 결과를 스펙 문서 끝에 "검증 기록" 절로 남기고 커밋**

```bash
git add OpenMascotAI_Server/docs/superpowers/specs/2026-08-20-tts-ref-audio-override-design.md
git commit -m "docs(server): 참조 음성 사용자 지정 검증 기록"
```
