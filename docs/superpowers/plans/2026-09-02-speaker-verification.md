# 내 목소리만 듣기(화자 검증) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 클라이언트 설정창에서 등록한 한 사람의 목소리만 서버 `/asr`가 통과시키고, 나머지 발화는 전사 전에 `not_owner`로 버린다.

**Architecture:** 서버(Python/FastAPI)가 sherpa-onnx 화자 임베딩 모델로 등록·판정을 수행하고 프로필을 SQLite `speakerProfile` 테이블에 둔다. 클라이언트(Unity)는 음성 탭 카드에서 등록/보정 녹음(기존 VAD 파이프라인 재사용)과 엄격도 슬라이더를 담당하고, `/asr` 요청에 임계값을 실어 보내며 거부 시 상태등만 잠깐 켠다.

**Tech Stack:** Python 3.13 · FastAPI · sherpa-onnx 1.13.7 · numpy · SQLite / Unity 6000.3.5f2 · IL2CPP · ONNX Runtime(기존 Silero VAD) · NUnit EditMode

**스펙:** `docs/superpowers/specs/2026-09-02-speaker-verification-design.md`
**브랜치:** `feature/speaker-verify` (이미 생성됨, main 기반)

**저장소 경로 약어**
- `SRV` = `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Server`
- `CLI` = `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client`
- 서버 테스트 실행: `cd SRV && venv/Scripts/python.exe -m pytest <경로> -q`
- Unity 배치(에디터가 프로젝트를 열고 있으면 실패, 동시 1개만):
  `"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath "CLI" -logFile <log> ...`
  - 컴파일만: `-quit`
  - EditMode: `-runTests -testPlatform EditMode -testResults <xml>` (**`-quit` 금지**) — 기준선: 실패 1건(`OrtUnityEnvTest.GetOrtLibPathExists`, 서드파티)만 허용
  - 베이크: `-quit -executeMethod OpenMascotAI.EditorTools.VoiceTabBaker.Bake`
  - 빌드: `-quit -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir <dir>`

**스펙 대비 결정 1건(계획 시점):** 프로필 저장은 스펙 §3-4의 "serverSettings 컬럼"이 아니라 **별도 테이블 `speakerProfile`(id=1 단일 행, JSON)** 로 한다. serverSettings 컬럼은 `DB_TO_APPLY`·`_apply`·`snapshot`·`SAVE_COLUMNS`·`GET /api/config` 전부에 192개 float가 끌려 들어가고 3중 목록 가드 테스트까지 건드린다. JSON 내용은 스펙 그대로다. (Task 4에서 스펙 §3-4 한 줄을 같이 고친다.)

---

## 파일 구조

### 서버 (SRV)
| 파일 | 역할 |
|---|---|
| `requirements.txt` (수정) | `sherpa-onnx==1.13.7` 추가 |
| `Core/runtime/server_config.py` (수정) | `class SPEAKER` — 모델 폴더·파일명 상수(DB 미노출) |
| `Core/ai/speaker.py` (신규) | WAV 디코드·포맷 검증, 임베딩(sherpa-onnx 지연 로드+락), 코사인, 일관성 검사, 추천 임계값, 창 유사도, 프로필 빌드 |
| `Core/db/sql_schema.py` (수정) | `speakerProfile` 테이블 + 시드 |
| `Core/db/sql_speaker.py` (신규) | `SpeakerProfileMixin` — fetch/save/clear |
| `Core/db/sql.py` (수정) | 믹스인 상속 |
| `Core/server/speaker_store.py` (신규) | 프로필 캐시 + 상태(enrolled/stale/ready) |
| `Core/server/app.py` (수정) | `/asr` 판정 삽입, `/asr/status` 필드, `/asr/speaker/{enroll,calibrate}`, `DELETE /asr/speaker` |
| `Core/manager/registry.py` (수정) | 필수 파일 `Speaker` 항목 |
| `Core/runtime/essential_check.py` (수정) | 라벨 |
| `Ui/web/js/tabs/library.js` (수정) | 7번째 행 |
| `tests/ai/test_speaker.py` (신규) | 순수 함수·추출기 대역 |
| `tests/db/test_sql_speaker.py` (신규) | 프로필 저장/로드 |
| `tests/server/test_speaker_store.py` (신규) | 캐시·상태 |
| `tests/server/test_speaker_endpoints.py` (신규) | 판정 순서·등록·보정·삭제 |
| `tests/server/test_asr_endpoint.py`, `tests/db/test_sql_register.py`, `tests/ai/test_asr_registry.py` (수정) | 기존 정확일치 단언 갱신·항목 추가 |

### 클라이언트 (CLI, `Assets/Scripts/OpenMascotAI/` 기준)
| 파일 | 역할 |
|---|---|
| `Settings/AppSettings.cs` (수정) | `VoiceSettings.speakerThreshold` |
| `Settings/SpeakerThresholdModel.cs` (신규) | 0.30~0.80 ↔ 슬라이더 0..1, 구간 라벨 |
| `Settings/RuntimeState.cs` (수정) | 화자 상태 캐시·최근 판정·거부 플래시 시각 |
| `Layout/UiTheme.cs` (수정) | `Warning` 색 |
| `Layout/StatusLightPalette.cs` (수정) | `Rejected` 상태 |
| `Layout/RejectFlash.cs` (신규) | 거부 점등 타이머(순수) |
| `GUI/StatusLights.cs` (수정) | VAD 등에 Rejected/Error 반영 |
| `Server/Protocol/ServerUrls.cs` (수정) | 화자 엔드포인트 URL |
| `Server/ServerStatus.cs` (수정) | `AsrResponse.similarity`, `AsrStatusResponse` 화자 필드, 등록/보정 응답 DTO |
| `Server/SpeakerStatusCache.cs` (신규) | `/asr/status` → RuntimeState 반영 |
| `Server/ServerClient.cs`, `Server/ServerClient.Media.cs` (수정) | URL 필드, 임계값 폼 필드, 등록/보정/삭제 요청 |
| `AudioBridge/StreamingSampleMic.cs` (수정) | 임계값 전송, `not_owner`/`speaker_error` 처리 |
| `Audio/SampleSession.cs` (신규) | 등록 문장 5개 수집 상태 머신(순수) |
| `AudioBridge/UtteranceSampler.cs` (신규) | 일회성 녹음기(MonoBehaviour) |
| `GUI/SettingsUi/TemplateRowFactory.cs` (신규) | 템플릿 행 복제 헬퍼(Header/Row/Note/Slider) |
| `GUI/SettingsUi/VoiceTabController.cs` (신규) | 카드 배선·등록/보정 흐름 |
| `GUI/UiRuntimeBootstrap.Voice.cs` (신규) | 부트스트랩 배선 |
| `Editor/VoiceTabBaker.cs` (신규) | 음성 페이지에 SpeakerCard+템플릿 3종 베이크 |
| 테스트: `Assets/Tests/EditMode/Settings/SpeakerThresholdModelTests.cs`, `Layout/RejectFlashTests.cs`, `Layout/StatusLightPaletteTests.cs`(수정), `Server/ServerUrlsTests.cs`(수정), `SampleSessionTests.cs` |

---

## 서버

### Task 1: 의존성·설정 상수

**Files:**
- Modify: `SRV/requirements.txt`
- Modify: `SRV/Core/runtime/server_config.py` (class ASR 바로 아래)
- Test: `SRV/tests/ai/test_speaker.py` (신규, 첫 테스트)

- [ ] **Step 1: 실패하는 테스트 작성**

`SRV/tests/ai/test_speaker.py`:
```python
# tests/ai/test_speaker.py
# Core/ai/speaker.py — 화자 검증 순수 함수·추출기 대역 커버.
import io
import os
import wave

import numpy as np
import pytest

import Core.runtime.server_config as server_config


def test_speaker_config_constants():
    assert server_config.SPEAKER.LOCATION_SPEAKER.endswith(os.path.join("Lib", "Speaker"))
    assert server_config.SPEAKER.MODEL_FILE.endswith(".onnx")
```

- [ ] **Step 2: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/ai/test_speaker.py -q`
Expected: FAIL — `AttributeError: module 'Core.runtime.server_config' has no attribute 'SPEAKER'`

- [ ] **Step 3: 구현**

`SRV/Core/runtime/server_config.py` — `class ASR:` 블록 바로 아래에 추가:
```python
class SPEAKER:
    """화자 검증(내 목소리만 듣기) — sherpa-onnx 화자 임베딩 모델 위치.

    설정값이 아니라 코드 상수다(DB·/api/config 미노출). 모델을 바꾸면 MODEL_FILE만
    바꾼다 — 저장된 프로필의 model이 달라지면 /asr/status가 speaker_stale로 알린다.
    """
    LOCATION_SPEAKER: str = os.path.join(LIB_DIR, "Speaker")
    MODEL_FILE: str = "3dspeaker_speech_campplus_sv_zh_en_16k-common_advanced.onnx"
```

`SRV/requirements.txt` — `numpy>=2,<2.5` 줄 아래에 추가:
```
# 화자 검증(내 목소리만 듣기, 2026-09-02) — 화자 임베딩 추출(kaldi fbank 내장, CPU).
# 자체 onnxruntime 네이티브를 동봉하지만 pip onnxruntime 패키지와 경로가 겹치지 않는다
# (위 "변종 하나만" 규칙과 별개). 모델은 라이브러리 탭 "화자 인식 모델"로 받는다.
sherpa-onnx==1.13.7
```

- [ ] **Step 4: 설치·통과 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pip install sherpa-onnx==1.13.7 && venv/Scripts/python.exe -c "import sherpa_onnx; print(sherpa_onnx.__version__)"`
Expected: `1.13.7`
Run: `venv/Scripts/python.exe -m pytest tests/ai/test_speaker.py tests/test_requirements_server.py -q`
Expected: PASS (requirements 가드 테스트가 있으면 함께 통과해야 한다 — 실패 시 그 테스트의 목록에 `sherpa-onnx` 추가)

- [ ] **Step 5: 커밋**

```bash
cd C:/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Server/requirements.txt OpenMascotAI_Server/Core/runtime/server_config.py OpenMascotAI_Server/tests/ai/test_speaker.py && git commit -m "feat(speaker): sherpa-onnx 의존성·SPEAKER 상수(모델 폴더 Lib/Speaker)"
```

---

### Task 2: `Core/ai/speaker.py` 순수 함수

**Files:**
- Create: `SRV/Core/ai/speaker.py`
- Create: `SRV/tests/wavgen.py`
- Test: `SRV/tests/ai/test_speaker.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`SRV/tests/wavgen.py` (신규 — tests/는 conftest 덕에 sys.path에 있어 어느 테스트에서든 `from wavgen import make_wav`):
```python
# tests/wavgen.py — 테스트용 WAV 생성기(기본 = 서버가 요구하는 16kHz 모노 16bit).
import io
import wave

import numpy as np


def make_wav(seconds=3.0, rate=16000, channels=1, width=2, freq=220.0) -> bytes:
    n = int(seconds * rate)
    t = np.arange(n) / rate
    pcm = (np.sin(2 * np.pi * freq * t) * 0.3 * 32767).astype("<i2")
    if channels == 2:
        pcm = np.repeat(pcm, 2)
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(channels); w.setsampwidth(width); w.setframerate(rate)
        w.writeframes(pcm.tobytes() if width == 2 else (pcm >> 8).astype("i1").tobytes())
    return buf.getvalue()
```

`tests/ai/test_speaker.py`에 덧붙임:
```python
from Core.ai import speaker
from wavgen import make_wav


def test_decode_wav_ok():
    samples = speaker.decode_wav(make_wav(2.0))
    assert samples.dtype == np.float32
    assert len(samples) == 32000
    assert -1.0 <= samples.min() and samples.max() <= 1.0
    assert speaker.duration_seconds(samples) == pytest.approx(2.0)


@pytest.mark.parametrize("kw", [{"rate": 44100}, {"channels": 2}, {"width": 1}])
def test_decode_wav_rejects_wrong_format(kw):
    with pytest.raises(speaker.SpeakerFormatError):
        speaker.decode_wav(make_wav(1.0, **kw))


def test_decode_wav_rejects_garbage():
    with pytest.raises(speaker.SpeakerFormatError):
        speaker.decode_wav(b"RIFFfakewav")


def test_similarity_and_mean():
    a = np.array([1.0, 0.0, 0.0]); b = np.array([0.0, 1.0, 0.0]); c = np.array([2.0, 0.0, 0.0])
    assert speaker.similarity(a, b) == pytest.approx(0.0)
    assert speaker.similarity(a, c) == pytest.approx(1.0)      # 크기 무관(정규화)
    m = speaker.mean_embedding([a, c])
    assert np.linalg.norm(m) == pytest.approx(1.0)
    assert speaker.similarity(m, a) == pytest.approx(1.0)


def test_check_consistency_finds_outlier():
    good = [np.array([1.0, 0.1 * i, 0.0]) for i in range(4)]
    bad = np.array([0.0, 0.0, 1.0])
    assert speaker.check_consistency(good + [bad]) == 4
    assert speaker.check_consistency(good) is None
    assert speaker.check_consistency([good[0]]) is None


def test_loo_similarities():
    embs = [np.array([1.0, 0.0]), np.array([1.0, 0.0]), np.array([0.0, 1.0])]
    sims = speaker.loo_similarities(embs)
    assert len(sims) == 3
    assert sims[0] == pytest.approx(speaker.similarity(embs[0], speaker.mean_embedding(embs[1:])))


def test_suggest_threshold_clamps():
    assert speaker.suggest_threshold([]) == 0.55
    assert speaker.suggest_threshold([0.70, 0.62, 0.65]) == pytest.approx(0.57)   # min - 0.05
    assert speaker.suggest_threshold([0.20]) == 0.30
    assert speaker.suggest_threshold([0.99]) == 0.80


def test_window_similarities_uses_embed_fn():
    calls = []
    def fake_embed(s):
        calls.append(len(s)); return np.array([1.0, 0.0])
    ref = np.array([1.0, 0.0])
    samples = np.zeros(int(16000 * 4.5), dtype=np.float32)   # 4.5초 → 2초 창·1초 간격 = 3개
    sims = speaker.window_similarities(samples, ref, embed_fn=fake_embed)
    assert sims == pytest.approx([1.0, 1.0, 1.0])
    assert calls == [32000, 32000, 32000]
    short = np.zeros(16000, dtype=np.float32)                  # 창보다 짧으면 통째 1개
    assert len(speaker.window_similarities(short, ref, embed_fn=fake_embed)) == 1


def test_build_profile_and_flags():
    embs = [np.array([1.0, 0.0]), np.array([0.9, 0.1])]
    p = speaker.build_profile(embs, "m.onnx")
    assert p["model"] == "m.onnx" and p["dim"] == 2
    assert len(p["embedding"]) == 2 and len(p["samples"]) == 2
    assert 0.0 < p["self_similarity"]["min"] <= p["self_similarity"]["mean"] <= 1.0
    assert speaker.is_enrolled(p) and not speaker.is_stale(p, "m.onnx")
    assert speaker.is_stale(p, "other.onnx")
    assert not speaker.is_enrolled({}) and not speaker.is_stale({}, "m.onnx")
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/ai/test_speaker.py -q`
Expected: FAIL — `ImportError: cannot import name 'speaker'`

- [ ] **Step 3: 구현** — `SRV/Core/ai/speaker.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/speaker.py
# 화자 검증(내 목소리만 듣기) — 화자 임베딩 추출·비교·등록 프로필.
# 스펙: docs/superpowers/specs/2026-09-02-speaker-verification-design.md
#
# 입력은 클라 WavEncoder가 만든 16kHz 모노 16bit PCM WAV만 허용한다 — 이전 화자 검증이
# 44.1kHz 참조 vs 16kHz 입력 불일치로 무력화됐던 실패를 코드로 막는다(bad_format).
# 임베딩은 sherpa-onnx(kaldi fbank 내장, CPU)로 뽑고 L2 정규화해 코사인 = 내적이 되게 한다.
# 추출기는 첫 호출에 지연 로드하고 락으로 직렬화한다(app이 to_thread로 부른다).
# ──────────────────────────────────────────────────────────────────────────────
import io
import logging
import os
import threading
import time
import wave

import numpy as np

import Core.runtime.server_config as server_config

logger = logging.getLogger("system.speaker")

SAMPLE_RATE = 16000
MAX_EMBED_SECONDS = 10.0      # 판정·등록 임베딩에 쓰는 앞부분 길이 상한
MIN_SAMPLE_SECONDS = 2.0      # 등록·보정 샘플 최소 길이(too_short)
THRESHOLD_MIN = 0.30
THRESHOLD_MAX = 0.80
THRESHOLD_DEFAULT = 0.55
CALIBRATE_MARGIN = 0.05       # 추천 임계값 = 유사도 최솟값 - 여유 (배터리 실측 후 조정)
CONSISTENCY_MIN = 0.30        # 등록 샘플이 나머지와 이보다 덜 닮으면 inconsistent
WINDOW_SECONDS = 2.0
HOP_SECONDS = 1.0


class SpeakerFormatError(ValueError):
    """16kHz 모노 16bit PCM WAV가 아니다."""


class SpeakerModelError(RuntimeError):
    """모델 파일이 없거나 로드/추론에 실패했다 — 닫힘 실패(speaker_error)."""


# ── 경로·준비 ─────────────────────────────────────────────────────────────────
def model_path() -> str:
    return os.path.join(server_config.SPEAKER.LOCATION_SPEAKER, server_config.SPEAKER.MODEL_FILE)


def is_ready() -> bool:
    """모델 파일 존재 여부(로드는 첫 임베딩 때)."""
    return os.path.isfile(model_path())


# ── WAV ───────────────────────────────────────────────────────────────────────
def decode_wav(wav_bytes: bytes) -> np.ndarray:
    """WAV 바이트 → float32[-1,1]. 16kHz 모노 16bit가 아니면 SpeakerFormatError."""
    try:
        with wave.open(io.BytesIO(wav_bytes), "rb") as w:
            ch, width, rate = w.getnchannels(), w.getsampwidth(), w.getframerate()
            if ch != 1 or width != 2 or rate != SAMPLE_RATE:
                raise SpeakerFormatError(
                    f"16kHz 모노 16bit만 허용 (받은 값: {rate}Hz {ch}ch {width * 8}bit)")
            raw = w.readframes(w.getnframes())
    except (wave.Error, EOFError) as e:
        raise SpeakerFormatError(f"WAV 파싱 실패: {e}") from e
    return np.frombuffer(raw, dtype="<i2").astype(np.float32) / 32768.0


def duration_seconds(samples) -> float:
    return len(samples) / SAMPLE_RATE


# ── 벡터 산술 ─────────────────────────────────────────────────────────────────
def l2_normalize(v) -> np.ndarray:
    v = np.asarray(v, dtype=np.float32)
    n = float(np.linalg.norm(v))
    return v / n if n > 0 else v


def similarity(a, b) -> float:
    """코사인 유사도."""
    return float(np.dot(l2_normalize(a), l2_normalize(b)))


def mean_embedding(embs) -> np.ndarray:
    return l2_normalize(np.mean(np.stack([l2_normalize(e) for e in embs]), axis=0))


def check_consistency(embs, min_pairwise: float = CONSISTENCY_MIN):
    """나머지와 가장 덜 닮은 샘플의 인덱스(평균 유사도 < min_pairwise일 때). 없으면 None."""
    if len(embs) < 2:
        return None
    worst_i, worst = None, 1.0
    for i, e in enumerate(embs):
        others = [similarity(e, o) for j, o in enumerate(embs) if j != i]
        m = sum(others) / len(others)
        if m < worst:
            worst, worst_i = m, i
    return worst_i if worst < min_pairwise else None


def loo_similarities(embs) -> list:
    """샘플별 leave-one-out 유사도 — 자기 자신이 포함된 평균과 비교하면 과대평가되므로
    나머지의 평균과 비교한다(등록 시 추천 임계값 근거)."""
    out = []
    for i, e in enumerate(embs):
        rest = [o for j, o in enumerate(embs) if j != i]
        out.append(similarity(e, mean_embedding(rest)) if rest else 1.0)
    return out


def suggest_threshold(sims, margin: float = CALIBRATE_MARGIN) -> float:
    """clamp(min(sims) - margin, 0.30, 0.80). 근거 없으면 기본값."""
    if not sims:
        return THRESHOLD_DEFAULT
    t = min(max(min(sims) - margin, THRESHOLD_MIN), THRESHOLD_MAX)
    return round(t, 2)


# ── 임베딩(sherpa-onnx) ───────────────────────────────────────────────────────
_extractor = None
_lock = threading.Lock()


def _load_extractor():
    import sherpa_onnx  # 지연 임포트 — 미설치/미사용 환경에서 서버 기동을 막지 않는다
    cfg = sherpa_onnx.SpeakerEmbeddingExtractorConfig(
        model=model_path(), num_threads=1, debug=False, provider="cpu")
    if not cfg.validate():
        raise SpeakerModelError("화자 모델 설정 검증 실패: " + model_path())
    return sherpa_onnx.SpeakerEmbeddingExtractor(cfg)


def _get_extractor():
    global _extractor
    if _extractor is None:
        if not is_ready():
            raise SpeakerModelError("화자 모델 미설치 — 라이브러리 탭에서 다운로드: " + model_path())
        try:
            _extractor = _load_extractor()
        except SpeakerModelError:
            raise
        except Exception as e:
            raise SpeakerModelError(f"화자 모델 로드 실패: {e}") from e
        logger.info(f"화자 모델 로드: {server_config.SPEAKER.MODEL_FILE} (dim={_extractor.dim})")
    return _extractor


def embed(samples, max_seconds: float = MAX_EMBED_SECONDS) -> np.ndarray:
    """앞 max_seconds까지의 오디오로 L2 정규화 임베딩. 실패는 SpeakerModelError."""
    samples = np.asarray(samples, dtype=np.float32)[: int(max_seconds * SAMPLE_RATE)]
    with _lock:
        ex = _get_extractor()
        try:
            st = ex.create_stream()
            st.accept_waveform(sample_rate=SAMPLE_RATE, waveform=samples)
            st.input_finished()
            vec = ex.compute(st)
        except Exception as e:
            raise SpeakerModelError(f"화자 임베딩 실패: {e}") from e
    return l2_normalize(np.asarray(vec, dtype=np.float32))


def window_similarities(samples, ref, embed_fn=None,
                        win: float = WINDOW_SECONDS, hop: float = HOP_SECONDS) -> list:
    """2초 창·1초 간격으로 잘라 ref와의 유사도 목록. 창보다 짧으면 통째 1개."""
    embed_fn = embed_fn or embed
    w, h = int(win * SAMPLE_RATE), int(hop * SAMPLE_RATE)
    if len(samples) <= w:
        return [similarity(embed_fn(samples), ref)]
    return [similarity(embed_fn(samples[s:s + w]), ref)
            for s in range(0, len(samples) - w + 1, h)]


def reset_for_tests():
    global _extractor
    _extractor = None


# ── 프로필 ────────────────────────────────────────────────────────────────────
def build_profile(sample_embs, model_file: str) -> dict:
    mean = mean_embedding(sample_embs)
    sims = [similarity(e, mean) for e in sample_embs]
    return {
        "model": model_file,
        "dim": int(mean.shape[0]),
        "created_at": time.strftime("%Y-%m-%d %H:%M:%S"),
        "embedding": [float(x) for x in mean],
        "samples": [[float(x) for x in l2_normalize(e)] for e in sample_embs],
        "self_similarity": {"min": round(min(sims), 4), "mean": round(sum(sims) / len(sims), 4)},
    }


def is_enrolled(profile) -> bool:
    return bool(profile) and isinstance(profile.get("embedding"), list) and len(profile["embedding"]) > 0


def is_stale(profile, model_file: str) -> bool:
    """등록은 있는데 다른 모델로 만든 것 — 재등록 필요."""
    return is_enrolled(profile) and profile.get("model") != model_file
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/ai/test_speaker.py -q`
Expected: PASS (13 tests)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/ai/speaker.py OpenMascotAI_Server/tests/wavgen.py OpenMascotAI_Server/tests/ai/test_speaker.py && git commit -m "feat(speaker): speaker.py — WAV 포맷 검증·코사인·일관성·추천 임계값·창 유사도·프로필"
```

---

### Task 3: 추출기 대역 테스트(지연 로드·닫힘 실패)

**Files:**
- Test: `SRV/tests/ai/test_speaker.py`

- [ ] **Step 1: 테스트 추가**

```python
class FakeStream:
    def __init__(self): self.n = 0
    def accept_waveform(self, sample_rate, waveform): self.n = len(waveform)
    def input_finished(self): pass


class FakeExtractor:
    dim = 3
    def __init__(self): self.last = None
    def create_stream(self): self.last = FakeStream(); return self.last
    def compute(self, st): return [float(st.n), 0.0, 0.0]


@pytest.fixture(autouse=True)
def _reset_extractor():
    speaker.reset_for_tests()
    yield
    speaker.reset_for_tests()


def test_embed_missing_model_is_closed_failure(monkeypatch, tmp_path):
    monkeypatch.setattr(server_config.SPEAKER, "LOCATION_SPEAKER", str(tmp_path))
    assert not speaker.is_ready()
    with pytest.raises(speaker.SpeakerModelError):
        speaker.embed(np.zeros(16000, dtype=np.float32))


def test_embed_truncates_and_normalizes(monkeypatch):
    fake = FakeExtractor()
    monkeypatch.setattr(speaker, "is_ready", lambda: True)
    monkeypatch.setattr(speaker, "_load_extractor", lambda: fake)
    v = speaker.embed(np.zeros(16000 * 30, dtype=np.float32))
    assert fake.last.n == 16000 * 10                  # 앞 10초만
    assert np.linalg.norm(v) == pytest.approx(1.0)
    speaker.embed(np.zeros(100, dtype=np.float32))    # 두 번째 호출은 재로드 없음
    assert speaker._extractor is fake


def test_load_failure_wrapped(monkeypatch):
    monkeypatch.setattr(speaker, "is_ready", lambda: True)
    def boom(): raise RuntimeError("bad onnx")
    monkeypatch.setattr(speaker, "_load_extractor", boom)
    with pytest.raises(speaker.SpeakerModelError):
        speaker.embed(np.zeros(100, dtype=np.float32))
```

- [ ] **Step 2: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/ai/test_speaker.py -q`
Expected: PASS (16 tests)

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Server/tests/ai/test_speaker.py && git commit -m "test(speaker): 추출기 지연 로드·10초 절단·닫힘 실패 대역 테스트"
```

---

### Task 4: DB — `speakerProfile` 테이블·믹스인 (+스펙 §3-4 정정)

**Files:**
- Modify: `SRV/Core/db/sql_schema.py` (EXPECTED_SCHEMA, `_SEED_SQL`)
- Create: `SRV/Core/db/sql_speaker.py`
- Modify: `SRV/Core/db/sql.py:54` (`class DatabaseManager(SettingsMixin)`)
- Modify: `SRV/tests/db/test_sql_register.py:25-28`
- Test: `SRV/tests/db/test_sql_speaker.py`
- Modify: `docs/superpowers/specs/2026-09-02-speaker-verification-design.md` §3-4

- [ ] **Step 1: 실패하는 테스트 작성** — `SRV/tests/db/test_sql_speaker.py`

```python
# tests/db/test_sql_speaker.py
# speakerProfile 테이블(id=1 단일 행, JSON) — 저장/조회/삭제. DB_PATH는 conftest가 tmp로 격리.
import sqlite3

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager


def test_schema_has_speaker_profile_table():
    db = DatabaseManager(); assert db.connect()
    cols = [r[1] for r in db.connection.execute("PRAGMA table_info(speakerProfile)")]
    assert cols == ["id", "profile", "updated_at"]
    assert db.connection.execute("SELECT profile FROM speakerProfile WHERE id=1").fetchone()[0] == "{}"
    db.close()


def test_fetch_empty_then_save_roundtrip():
    db = DatabaseManager()
    assert db.fetch_speaker_profile() == {}
    profile = {"model": "m.onnx", "dim": 2, "embedding": [1.0, 0.0], "samples": [[1.0, 0.0]]}
    assert db.save_speaker_profile(profile) is True
    assert db.fetch_speaker_profile() == profile
    assert db.clear_speaker_profile() is True
    assert db.fetch_speaker_profile() == {}


def test_fetch_tolerates_corrupt_json():
    db = DatabaseManager(); assert db.connect()
    db.connection.execute("UPDATE speakerProfile SET profile='{not json' WHERE id=1"); db.connection.commit(); db.close()
    assert DatabaseManager().fetch_speaker_profile() == {}
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/db/test_sql_speaker.py -q`
Expected: FAIL — `AttributeError: 'DatabaseManager' object has no attribute 'fetch_speaker_profile'`

- [ ] **Step 3: 구현**

`SRV/Core/db/sql_schema.py` — `EXPECTED_SCHEMA`의 `"serverSettings"` 항목 뒤(닫는 `}` 앞)에 추가:
```python
    # 화자 검증 등록 프로필(2026-09-02) — id=1 단일 행, profile은 JSON 문자열('{}' = 미등록).
    # serverSettings 컬럼이 아니라 별도 테이블인 이유: 임베딩(float 192개)이 설정 스냅샷·
    # /api/config·3중 목록 가드에 끌려 들어가지 않게 한다. 백업 필수 테이블(db_backup)에는 넣지 않는다.
    "speakerProfile": {
        "columns": {
            "id": "INTEGER PRIMARY KEY",
            "profile": "TEXT NOT NULL DEFAULT '{}'",
            "updated_at": "TEXT",
        },
    },
```
`_SEED_SQL` 튜플에 추가:
```python
    "INSERT OR IGNORE INTO speakerProfile (id, profile) VALUES (1, '{}')",
```

`SRV/Core/db/sql_speaker.py` (신규):
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql_speaker.py
# DatabaseManager의 화자 프로필(speakerProfile, id=1) 조회·저장 부분 (SpeakerProfileMixin).
# 주의: Core/db/sql.py의 DatabaseManager에 믹스인된다. self._cursor()·self.connection·
# self.close()를 전제로 하며 단독 사용 불가. sql.py를 import하지 않는다(순환).
# ──────────────────────────────────────────────────────────────────────────────
import json
import sqlite3
from datetime import datetime


class SpeakerProfileMixin:
    """speakerProfile 단일 행의 JSON dict 읽기/쓰기. 실패는 예외 대신 {} / False."""

    def fetch_speaker_profile(self) -> dict:
        cur = self._cursor()
        if cur is None:
            return {}
        try:
            cur.execute("SELECT profile FROM speakerProfile WHERE id = 1")
            row = cur.fetchone()
            cur.close()
            self.close()
            if row and row["profile"]:
                try:
                    data = json.loads(row["profile"])
                    return data if isinstance(data, dict) else {}
                except json.JSONDecodeError:
                    print("⚠️ speakerProfile JSON 손상 — 미등록으로 취급")
                    return {}
        except sqlite3.Error as e:
            print(f"❌ speakerProfile 조회 실패: {e}")
            self.close()
        return {}

    def save_speaker_profile(self, profile: dict) -> bool:
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute(
                "INSERT INTO speakerProfile (id, profile, updated_at) VALUES (1, ?, ?) "
                "ON CONFLICT(id) DO UPDATE SET profile = excluded.profile, updated_at = excluded.updated_at",
                (json.dumps(profile or {}, ensure_ascii=False),
                 datetime.now().strftime("%Y-%m-%d %H:%M:%S")),
            )
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ speakerProfile 저장 실패: {e}")
            return False
        finally:
            self.close()

    def clear_speaker_profile(self) -> bool:
        return self.save_speaker_profile({})
```

`SRV/Core/db/sql.py` — import에 `from Core.db.sql_speaker import SpeakerProfileMixin` 추가(기존 `SettingsMixin` import 옆), 클래스 선언을 `class DatabaseManager(SettingsMixin, SpeakerProfileMixin):`로.

`SRV/tests/db/test_sql_register.py:28` — 기대 집합에 `"speakerProfile"` 추가:
```python
    assert set(report["created"]) == {"logs", "memoryState", "serverSettings", "speakerProfile"}
```
(같은 파일에 시드 행 테스트가 있으면 `speakerProfile` id=1 존재 단언 한 줄 추가: `assert conn.execute("SELECT COUNT(*) FROM speakerProfile WHERE id=1").fetchone()[0] == 1`)

스펙 `docs/superpowers/specs/2026-09-02-speaker-verification-design.md` §3-4 첫 두 줄을 다음으로 교체:
```
### 3-4. 저장 (speakerProfile 테이블)
`Core/db/sql_schema.py`에 `speakerProfile(id INTEGER PRIMARY KEY, profile TEXT NOT NULL DEFAULT '{}', updated_at TEXT)` 테이블을 추가하고 id=1 행을 시드한다(멱등).
serverSettings 컬럼이 아닌 이유: 임베딩 192개가 설정 스냅샷·/api/config·3중 목록 가드에 끌려 들어가지 않게 한다(계획 작성 시 결정, 2026-09-02).
`Core/db/sql_speaker.py`의 `SpeakerProfileMixin`(fetch/save/clear)이 접근하고 `Core/server/speaker_store.py`가 프로세스 내 캐시를 둔다.
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/db -q`
Expected: PASS (신규 3 + 기존 전부)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/db OpenMascotAI_Server/tests/db docs/superpowers/specs/2026-09-02-speaker-verification-design.md && git commit -m "feat(speaker): speakerProfile 테이블·SpeakerProfileMixin(fetch/save/clear) — 스펙 §3-4 별도 테이블로 정정"
```

---

### Task 5: `speaker_store` — 프로필 캐시·상태

**Files:**
- Create: `SRV/Core/server/speaker_store.py`
- Test: `SRV/tests/server/test_speaker_store.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/server/test_speaker_store.py
import pytest

import Core.runtime.server_config as server_config
from Core.ai import speaker
from Core.server import speaker_store


@pytest.fixture(autouse=True)
def _fresh():
    speaker_store.invalidate()
    yield
    speaker_store.invalidate()


def _profile(model=None):
    return {"model": model or server_config.SPEAKER.MODEL_FILE, "dim": 2,
            "embedding": [1.0, 0.0], "samples": [[1.0, 0.0]]}


def test_get_empty_and_status_not_enrolled(monkeypatch):
    monkeypatch.setattr(speaker, "is_ready", lambda: False)
    assert speaker_store.get() == {}
    assert speaker_store.status() == {"speaker_enrolled": False, "speaker_stale": False, "speaker_ready": False}


def test_set_then_get_uses_cache_and_db(monkeypatch):
    monkeypatch.setattr(speaker, "is_ready", lambda: True)
    assert speaker_store.save(_profile()) is True
    assert speaker_store.get()["embedding"] == [1.0, 0.0]
    speaker_store.invalidate()                      # DB에서 다시 읽어도 같아야 한다
    assert speaker_store.get()["embedding"] == [1.0, 0.0]
    assert speaker_store.status() == {"speaker_enrolled": True, "speaker_stale": False, "speaker_ready": True}


def test_stale_when_model_changed(monkeypatch):
    monkeypatch.setattr(speaker, "is_ready", lambda: True)
    speaker_store.save(_profile(model="old.onnx"))
    assert speaker_store.status() == {"speaker_enrolled": False, "speaker_stale": True, "speaker_ready": True}
    assert speaker_store.active_profile() is None   # stale은 판정에 쓰지 않는다


def test_clear():
    speaker_store.save(_profile())
    assert speaker_store.clear() is True
    assert speaker_store.get() == {}
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_speaker_store.py -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.server.speaker_store'`

- [ ] **Step 3: 구현** — `SRV/Core/server/speaker_store.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/speaker_store.py
# 화자 등록 프로필의 프로세스 내 캐시 + DB 접근 + 상태 요약.
# 쓰는 주체는 이 서버 프로세스뿐이므로 첫 조회 후 캐시하고, 등록/삭제가 캐시를 갱신한다.
# ──────────────────────────────────────────────────────────────────────────────
import Core.runtime.server_config as server_config
from Core.ai import speaker
from Core.db.sql import DatabaseManager

_cache = {"loaded": False, "profile": {}}


def invalidate():
    _cache["loaded"] = False
    _cache["profile"] = {}


def get() -> dict:
    if not _cache["loaded"]:
        _cache["profile"] = DatabaseManager().fetch_speaker_profile() or {}
        _cache["loaded"] = True
    return _cache["profile"]


def save(profile: dict) -> bool:
    ok = DatabaseManager().save_speaker_profile(profile)
    if ok:
        _cache["profile"] = dict(profile)
        _cache["loaded"] = True
    return ok


def clear() -> bool:
    return save({})


def active_profile():
    """판정에 쓸 프로필 — 등록됐고 현재 모델로 만든 것일 때만. 아니면 None."""
    p = get()
    if speaker.is_enrolled(p) and not speaker.is_stale(p, server_config.SPEAKER.MODEL_FILE):
        return p
    return None


def status() -> dict:
    p = get()
    stale = speaker.is_stale(p, server_config.SPEAKER.MODEL_FILE)
    return {
        "speaker_enrolled": speaker.is_enrolled(p) and not stale,
        "speaker_stale": stale,
        "speaker_ready": speaker.is_ready(),
    }
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_speaker_store.py -q`
Expected: PASS (4 tests)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/speaker_store.py OpenMascotAI_Server/tests/server/test_speaker_store.py && git commit -m "feat(speaker): speaker_store — 프로필 캐시·active_profile·status(enrolled/stale/ready)"
```

---

### Task 6: `/asr` 판정 삽입 + `/asr/status` 화자 필드

**Files:**
- Modify: `SRV/Core/server/app.py` (import, `asr_status`, `asr_transcribe`)
- Modify: `SRV/tests/server/test_asr_endpoint.py` (status 정확일치 2건)
- Test: `SRV/tests/server/test_speaker_endpoints.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성** — `SRV/tests/server/test_speaker_endpoints.py`

```python
# tests/server/test_speaker_endpoints.py
# POST /asr 화자 판정 순서 · GET /asr/status 화자 필드 · /asr/speaker/{enroll,calibrate} · DELETE /asr/speaker.
# TestClient(app)를 with 없이 써서 lifespan을 건너뛴다(test_asr_endpoint.py와 같은 이유).
# 임베딩은 대역: WAV의 주파수(freq)로 벡터를 결정해 "같은 목소리/다른 목소리"를 흉내낸다.
import numpy as np
import pytest
from fastapi.testclient import TestClient

import Core.runtime.server_config as server_config
from Core.ai import speaker
from Core.server import speaker_store
from Core.server.app import app
from wavgen import make_wav


@pytest.fixture()
def client():
    return TestClient(app)


@pytest.fixture(autouse=True)
def _env(monkeypatch):
    speaker_store.invalidate()
    speaker.reset_for_tests()
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    monkeypatch.setattr("Core.server.app.asr_core.transcribe",
                        lambda b: "language Korean<asr_text>안녕하세요")
    monkeypatch.setattr(speaker, "is_ready", lambda: True)
    yield
    speaker_store.invalidate()


def fake_embed(samples, max_seconds=10.0):
    """대역 임베딩 — 지배 주파수를 빈으로 삼는 원-핫(정규화). 220Hz=주인, 440Hz=타인."""
    spec = np.abs(np.fft.rfft(np.asarray(samples, dtype=np.float32)[: 16000]))
    bin_hz = int(np.argmax(spec[1:]) + 1)
    v = np.zeros(4, dtype=np.float32)
    v[0 if bin_hz < 330 else 1] = 1.0
    return v


def enroll_owner(monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    profile = speaker.build_profile([fake_embed(speaker.decode_wav(make_wav(3.0, freq=220)))] * 5,
                                    server_config.SPEAKER.MODEL_FILE)
    assert speaker_store.save(profile)


def post_asr(client, wav, threshold=None):
    data = {"speaker_threshold": str(threshold)} if threshold is not None else None
    return client.post("/asr", files={"file": ("u.wav", wav, "audio/wav")}, data=data).json()


# ── /asr 판정 순서 ────────────────────────────────────────────────────────────
def test_asr_without_enrollment_unchanged(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    assert post_asr(client, make_wav(2.0, freq=440), 0.55) == {"ok": True, "code": "ok", "text": "안녕하세요"}


def test_asr_enrolled_but_no_threshold_field_skips_judge(client, monkeypatch):
    enroll_owner(monkeypatch)
    assert post_asr(client, make_wav(2.0, freq=440)) == {"ok": True, "code": "ok", "text": "안녕하세요"}


def test_asr_owner_passes_with_similarity(client, monkeypatch):
    enroll_owner(monkeypatch)
    out = post_asr(client, make_wav(2.0, freq=220), 0.55)
    assert out["code"] == "ok" and out["text"] == "안녕하세요"
    assert out["similarity"] == pytest.approx(1.0)


def test_asr_other_rejected_before_transcribe(client, monkeypatch):
    enroll_owner(monkeypatch)
    def boom(b): raise AssertionError("거부된 발화는 전사하면 안 된다")
    monkeypatch.setattr("Core.server.app.asr_core.transcribe", boom)
    out = post_asr(client, make_wav(2.0, freq=440), 0.55)
    assert out == {"ok": False, "code": "not_owner", "similarity": pytest.approx(0.0)}


def test_asr_bad_format_rejected(client, monkeypatch):
    enroll_owner(monkeypatch)
    out = post_asr(client, make_wav(2.0, rate=44100), 0.55)
    assert out == {"ok": False, "code": "bad_format"}


def test_asr_model_failure_is_closed(client, monkeypatch):
    enroll_owner(monkeypatch)
    def boom(s, max_seconds=10.0): raise speaker.SpeakerModelError("no model")
    monkeypatch.setattr(speaker, "embed", boom)
    assert post_asr(client, make_wav(2.0, freq=220), 0.55) == {"ok": False, "code": "speaker_error"}


def test_asr_disabled_wins_over_judge(client, monkeypatch):
    enroll_owner(monkeypatch)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
    assert post_asr(client, make_wav(2.0, freq=440), 0.55) == {"ok": False, "code": "disabled"}


# ── /asr/status ───────────────────────────────────────────────────────────────
def test_status_fields(client, monkeypatch):
    s = client.get("/asr/status").json()
    assert s == {"enabled": True, "ready": True,
                 "speaker_enrolled": False, "speaker_stale": False, "speaker_ready": True}
    enroll_owner(monkeypatch)
    assert client.get("/asr/status").json()["speaker_enrolled"] is True
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_speaker_endpoints.py -q`
Expected: FAIL — `test_asr_owner_passes_with_similarity`(similarity 키 없음), `test_status_fields`(화자 필드 없음) 등

- [ ] **Step 3: 구현** — `SRV/Core/server/app.py`

import 블록(`import Core.ai.asr as asr_core` 아래)에 추가:
```python
import Core.ai.speaker as speaker_core
from Core.server import speaker_store
```
`from fastapi import (...)`에 `Form` 추가, 파일 상단에 `from typing import List, Optional` 추가.

`asr_status`를 교체:
```python
@app.get("/asr/status")
async def asr_status():
    """클라 마이크 시작 게이트용 — 설정 켜짐 + 인스턴스 준비 여부 + 화자 등록 상태."""
    enabled = bool(server_config.ASR.ASR_ENABLED)
    ready = False
    if enabled:
        ready = await asyncio.to_thread(asr_core.is_ready)
    out = {"enabled": enabled, "ready": ready}
    out.update(await asyncio.to_thread(speaker_store.status))
    return out
```

`asr_transcribe` 위에 판정 헬퍼 추가, 본문 교체:
```python
async def _speaker_judge(wav_bytes: bytes, threshold: float):
    """등록 화자 판정. (거부 코드 또는 None, 유사도 또는 None).

    등록이 없거나 stale이면 판정하지 않는다(None, None). 포맷·모델 실패는 닫힘 실패다 —
    조용히 통과시키면 '내 목소리만' 보장이 깨진다(스펙 §5).
    """
    profile = await asyncio.to_thread(speaker_store.active_profile)
    if profile is None:
        return None, None
    try:
        samples = speaker_core.decode_wav(wav_bytes)
        emb = await asyncio.to_thread(speaker_core.embed, samples)
    except speaker_core.SpeakerFormatError as e:
        logger.warning(f"⚠️ 화자 판정 포맷 거부: {e}")
        return "bad_format", None
    except speaker_core.SpeakerModelError as e:
        logger.warning(f"⚠️ 화자 모델 오류: {e}")
        return "speaker_error", None
    sim = speaker_core.similarity(emb, profile["embedding"])
    if sim < threshold:
        logger.info(f"화자 거부 sim={sim:.2f} thr={threshold:.2f}")
        return "not_owner", sim
    return None, sim


@app.post("/asr")
async def asr_transcribe(file: UploadFile = File(...),
                         speaker_threshold: Optional[float] = Form(None)):
    """발화 WAV → 인식 텍스트. 판정 순서: disabled → not_ready → [화자] → 전사.

    모든 거부/무음도 HTTP 200 + code 필드다 — 클라가 코드로 분기한다.
    speaker_threshold(폼)가 오고 등록이 있으면 전사 전에 화자 판정을 하고,
    판정한 경우 응답 코드와 무관하게 similarity를 싣는다(스펙 §3-5).
    """
    if not server_config.ASR.ASR_ENABLED:
        return {"ok": False, "code": "disabled"}
    if not await asyncio.to_thread(asr_core.is_ready):
        return {"ok": False, "code": "not_ready"}

    wav_bytes = await file.read()
    extra = {}
    if speaker_threshold is not None:
        code, sim = await _speaker_judge(wav_bytes, float(speaker_threshold))
        if sim is not None:
            extra["similarity"] = round(sim, 4)
        if code is not None:
            return {"ok": False, "code": code, **extra}

    try:
        content = await asyncio.to_thread(asr_core.transcribe, wav_bytes)
        language, text = asr_core.parse_asr_output(content)
    except Exception as e:
        logger.warning(f"⚠️ ASR 호출 실패: {e}")
        return {"ok": False, "code": "error", **extra}

    if not text:
        return {"ok": True, "code": "silent", **extra}
    if language != "Korean":
        return {"ok": False, "code": "non_korean", "language": language, **extra}
    return {"ok": True, "code": "ok", "text": text, **extra}
```

`SRV/tests/server/test_asr_endpoint.py` — `test_asr_status`와 `test_asr_status_disabled_skips_is_ready`의 정확일치를 부분 단언으로:
```python
    out = client.get("/asr/status").json()
    assert out["enabled"] is True and out["ready"] is True
    assert set(out) >= {"speaker_enrolled", "speaker_stale", "speaker_ready"}
```
(disabled 케이스는 `out["enabled"] is False and out["ready"] is False`)

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_speaker_endpoints.py tests/server/test_asr_endpoint.py -q`
Expected: PASS

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/app.py OpenMascotAI_Server/tests/server && git commit -m "feat(speaker): /asr 전사 전 화자 판정(not_owner/bad_format/speaker_error·similarity)·/asr/status 화자 필드"
```

---

### Task 7: 등록·보정·삭제 엔드포인트

**Files:**
- Modify: `SRV/Core/server/app.py` (`asr_transcribe` 아래)
- Test: `SRV/tests/server/test_speaker_endpoints.py`

- [ ] **Step 1: 실패하는 테스트 추가**

```python
# ── 등록/보정/삭제 ───────────────────────────────────────────────────────────
def post_enroll(client, wavs):
    return client.post("/asr/speaker/enroll",
                       files=[("files", (f"s{i}.wav", w, "audio/wav")) for i, w in enumerate(wavs)]).json()


def test_enroll_count_guard(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    out = post_enroll(client, [make_wav(3.0, freq=220)] * 4)
    assert out == {"ok": False, "code": "count", "expected": 5, "received": 4}


def test_enroll_too_short_and_bad_format_report_index(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    wavs = [make_wav(3.0, freq=220)] * 5
    wavs[2] = make_wav(1.0, freq=220)
    assert post_enroll(client, wavs) == {"ok": False, "code": "too_short", "index": 2}
    wavs[2] = make_wav(3.0, rate=44100)
    assert post_enroll(client, wavs) == {"ok": False, "code": "bad_format", "index": 2}


def test_enroll_inconsistent_reports_index(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    wavs = [make_wav(3.0, freq=220)] * 5
    wavs[3] = make_wav(3.0, freq=440)
    assert post_enroll(client, wavs) == {"ok": False, "code": "inconsistent", "index": 3}
    assert speaker_store.get() == {}


def test_enroll_ok_persists_and_suggests(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    out = post_enroll(client, [make_wav(3.0, freq=220)] * 5)
    assert out["ok"] is True and out["code"] == "ok" and out["sample_count"] == 5
    assert out["self_similarity"]["min"] == pytest.approx(1.0)
    assert out["suggested_threshold"] == 0.80          # LOO 유사도 1.0 - 0.05 → 상한 클램프
    assert client.get("/asr/status").json()["speaker_enrolled"] is True
    assert speaker_store.get()["model"] == server_config.SPEAKER.MODEL_FILE


def test_enroll_model_failure(client, monkeypatch):
    def boom(s, max_seconds=10.0): raise speaker.SpeakerModelError("no model")
    monkeypatch.setattr(speaker, "embed", boom)
    assert post_enroll(client, [make_wav(3.0, freq=220)] * 5) == {"ok": False, "code": "speaker_error"}


def test_calibrate_requires_enrollment(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    out = client.post("/asr/speaker/calibrate", files={"file": ("c.wav", make_wav(5.0, freq=220), "audio/wav")}).json()
    assert out == {"ok": False, "code": "not_enrolled"}


def test_calibrate_ok(client, monkeypatch):
    enroll_owner(monkeypatch)
    out = client.post("/asr/speaker/calibrate", files={"file": ("c.wav", make_wav(5.0, freq=220), "audio/wav")}).json()
    assert out["ok"] is True and out["code"] == "ok"
    assert out["similarity"] == pytest.approx(1.0)
    assert out["suggested_threshold"] == 0.80
    short = client.post("/asr/speaker/calibrate", files={"file": ("c.wav", make_wav(1.0, freq=220), "audio/wav")}).json()
    assert short == {"ok": False, "code": "too_short"}


def test_delete_clears(client, monkeypatch):
    enroll_owner(monkeypatch)
    assert client.delete("/asr/speaker").json() == {"ok": True}
    assert client.get("/asr/status").json()["speaker_enrolled"] is False
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_speaker_endpoints.py -q`
Expected: FAIL — 404 (`/asr/speaker/enroll` 없음)

- [ ] **Step 3: 구현** — `app.py`의 `asr_transcribe` 아래에 추가

```python
# ──────────────────────────────────────────────────────────────────────────────
# 화자 등록·보정·삭제 (스펙 §3-5) — 클라 음성 탭 카드가 호출한다.
# ──────────────────────────────────────────────────────────────────────────────
SPEAKER_ENROLL_COUNT = 5


async def _decode_sample(data: bytes, index: int):
    """등록/보정 샘플 공통 검사. (samples, None) 또는 (None, 거부 응답)."""
    try:
        samples = speaker_core.decode_wav(data)
    except speaker_core.SpeakerFormatError as e:
        logger.warning(f"⚠️ 화자 샘플 포맷 거부[{index}]: {e}")
        return None, {"ok": False, "code": "bad_format", "index": index}
    if speaker_core.duration_seconds(samples) < speaker_core.MIN_SAMPLE_SECONDS:
        return None, {"ok": False, "code": "too_short", "index": index}
    return samples, None


@app.post("/asr/speaker/enroll")
async def speaker_enroll(files: List[UploadFile] = File(...)):
    """WAV 5개 → 임베딩 5개·평균 저장. 실패 코드: count / bad_format(+index) / too_short(+index)
    / inconsistent(+index) / speaker_error / error."""
    if len(files) != SPEAKER_ENROLL_COUNT:
        return {"ok": False, "code": "count", "expected": SPEAKER_ENROLL_COUNT, "received": len(files)}
    embs = []
    for i, f in enumerate(files):
        samples, rejected = await _decode_sample(await f.read(), i)
        if rejected:
            return rejected
        try:
            embs.append(await asyncio.to_thread(speaker_core.embed, samples))
        except speaker_core.SpeakerModelError as e:
            logger.warning(f"⚠️ 화자 등록 모델 오류: {e}")
            return {"ok": False, "code": "speaker_error"}
    bad = speaker_core.check_consistency(embs)
    if bad is not None:
        return {"ok": False, "code": "inconsistent", "index": bad}
    profile = speaker_core.build_profile(embs, server_config.SPEAKER.MODEL_FILE)
    if not await asyncio.to_thread(speaker_store.set, profile):
        return {"ok": False, "code": "error"}
    suggested = speaker_core.suggest_threshold(speaker_core.loo_similarities(embs))
    logger.info(f"화자 등록 완료 — 샘플 {len(embs)}개, 자기유사도 {profile['self_similarity']}, 추천 임계값 {suggested}")
    return {"ok": True, "code": "ok", "sample_count": len(embs),
            "self_similarity": profile["self_similarity"], "suggested_threshold": suggested}


@app.post("/asr/speaker/calibrate")
async def speaker_calibrate(file: UploadFile = File(...)):
    """현재 환경에서 읽은 한 문장으로 추천 임계값. similarity = 창별 유사도 평균, 추천 = 최솟값 - 여유."""
    profile = await asyncio.to_thread(speaker_store.active_profile)
    if profile is None:
        return {"ok": False, "code": "not_enrolled"}
    samples, rejected = await _decode_sample(await file.read(), 0)
    if rejected:
        rejected.pop("index", None)
        return rejected
    try:
        sims = await asyncio.to_thread(
            speaker_core.window_similarities, samples, np.asarray(profile["embedding"], dtype=np.float32))
    except speaker_core.SpeakerModelError as e:
        logger.warning(f"⚠️ 화자 보정 모델 오류: {e}")
        return {"ok": False, "code": "speaker_error"}
    suggested = speaker_core.suggest_threshold(sims)
    logger.info(f"화자 보정 — 창 {len(sims)}개 min={min(sims):.2f} mean={sum(sims)/len(sims):.2f} 추천 {suggested}")
    return {"ok": True, "code": "ok", "similarity": round(sum(sims) / len(sims), 4),
            "suggested_threshold": suggested}


@app.delete("/asr/speaker")
async def speaker_delete():
    ok = await asyncio.to_thread(speaker_store.clear)
    if ok:
        logger.info("화자 등록 삭제 — 모든 목소리에 반응")
    return {"ok": bool(ok)}
```
파일 상단 import에 `import numpy as np` 추가.

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server -q`
Expected: PASS

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/app.py OpenMascotAI_Server/tests/server/test_speaker_endpoints.py && git commit -m "feat(speaker): /asr/speaker/enroll(5개·일관성·LOO 추천)·calibrate(창 유사도)·DELETE"
```

---

### Task 8: 다운로드 레지스트리·라이브러리 탭·필수 파일 점검

**Files:**
- Modify: `SRV/Core/manager/registry.py` (상수 + `build_essential_registry`)
- Modify: `SRV/Core/runtime/essential_check.py` (`_LABELS`)
- Modify: `SRV/Ui/web/js/tabs/library.js` (`ESSENTIAL_KEYS`, `ROW_TITLES`, 주석)
- Test: `SRV/tests/ai/test_asr_registry.py`

- [ ] **Step 1: 실패하는 테스트 추가** — `tests/ai/test_asr_registry.py` 끝에

```python
def test_essential_has_speaker_model():
    """화자 인식 모델 — 라이브러리 탭 7번째 행. 파일명은 server_config.SPEAKER.MODEL_FILE 단일 출처."""
    import Core.runtime.server_config as server_config
    items = {i.key: i for i in build_essential_registry(system="Windows")}
    assert "Speaker" in items
    it = items["Speaker"]
    assert it.kind == "hf_files"
    assert it.source == "csukuangfj/speaker-embedding-models"
    assert it.files == (server_config.SPEAKER.MODEL_FILE,)
    assert it.save_dir == server_config.SPEAKER.LOCATION_SPEAKER


def test_speaker_label_and_web_row():
    import os
    from Core.runtime.essential_check import _LABELS
    assert _LABELS["Speaker"] == "화자 인식 모델"
    js = open(os.path.join(os.path.dirname(__file__), "..", "..", "Ui", "web", "js", "tabs", "library.js"),
              encoding="utf-8").read()
    assert '"Speaker"' in js and "Speaker: \"화자 인식 모델" in js
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/ai/test_asr_registry.py -q`
Expected: FAIL — `assert "Speaker" in items`

- [ ] **Step 3: 구현**

`registry.py` — `ROUTER_REPO = ...` 아래에:
```python
# 화자 인식(내 목소리만 듣기, 2026-09-02) — sherpa-onnx 배포 화자 임베딩 모델 모음.
# 파일명은 server_config.SPEAKER.MODEL_FILE이 단일 출처(로드 경로와 같은 값).
SPEAKER_REPO = "csukuangfj/speaker-embedding-models"
```
`build_essential_registry` 목록 끝(Asr 항목 뒤)에:
```python
        EssentialItem(
            key="Speaker", kind="hf_files",
            source=SPEAKER_REPO,
            save_dir=server_config.SPEAKER.LOCATION_SPEAKER,
            files=(server_config.SPEAKER.MODEL_FILE,),
        ),
```
docstring "필수 파일 6종" → "필수 파일 7종".

`essential_check.py` `_LABELS`에 `"Speaker": "화자 인식 모델",` 추가(파일 상단 주석의 목록에도 "화자 인식" 추가).

`library.js`:
```js
// 필수 파일 7행 — 제목은 Ui/untitled.ui의 해당 QGroupBox title 그대로 (Asr·Speaker는 신규).
const ESSENTIAL_KEYS = ["LlamaCpp", "GptSoVits", "Ffmpeg", "Emotion", "Router", "Asr", "Speaker"];
```
`ROW_TITLES`에 `Speaker: "화자 인식 모델 (내 목소리만 듣기)",` 추가. `applyRowState`의 주석 "이 탭이 다루는 10개 밖" → "11개 밖".

- [ ] **Step 4: 전체 서버 테스트**

Run: `venv/Scripts/python.exe -m pytest -q`
Expected: PASS. 필수 파일 개수를 고정한 테스트가 있으면(`grep -rn "6종\|== 6\|len(items) == 6" tests`) 7로 갱신하고 같이 커밋한다.

- [ ] **Step 5: 실제 다운로드·임베딩 스모크 (수동, 결과를 커밋 메시지에 남김)**

1. 관리 UI 기동 → 라이브러리 탭 → "화자 인식 모델" 다운로드 → `SRV/Lib/Speaker/<MODEL_FILE>` 존재 확인.
2. Run:
```bash
cd SRV && venv/Scripts/python.exe -c "
import numpy as np; from Core.ai import speaker
s = np.random.default_rng(0).standard_normal(16000*3).astype('float32')*0.05
v = speaker.embed(s); print(v.shape, float(np.linalg.norm(v)))"
```
Expected: `(192,) 1.0` (모델이 192차원. 다른 차원이 나오면 그 값이 프로필 dim이 된다 — 문제 없음)

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/registry.py OpenMascotAI_Server/Core/runtime/essential_check.py OpenMascotAI_Server/Ui/web/js/tabs/library.js OpenMascotAI_Server/tests && git commit -m "feat(speaker): 라이브러리 탭 7행 '화자 인식 모델'(hf_files, csukuangfj/speaker-embedding-models)·필수 파일 점검 라벨"
```

---

## 클라이언트

### Task 9: 설정 필드·임계값 모델

**Files:**
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs:84-89` (`VoiceSettings`)
- Create: `CLI/Assets/Scripts/OpenMascotAI/Settings/SpeakerThresholdModel.cs`
- Test: `CLI/Assets/Tests/EditMode/Settings/SpeakerThresholdModelTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>화자 엄격도 — 저장값(0.30~0.80) ↔ 슬라이더(0..1) 환산과 구간 라벨.</summary>
    public class SpeakerThresholdModelTests
    {
        [Test]
        public void DefaultIsInsideRange()
        {
            Assert.That(new AppSettings().voice.speakerThreshold, Is.EqualTo(SpeakerThresholdModel.Default));
            Assert.That(SpeakerThresholdModel.Default, Is.InRange(SpeakerThresholdModel.Min, SpeakerThresholdModel.Max));
        }

        [TestCase(0.30f, 0f)]
        [TestCase(0.80f, 1f)]
        [TestCase(0.55f, 0.5f)]
        public void SliderRoundTrip(float threshold, float slider)
        {
            Assert.That(SpeakerThresholdModel.ToSlider(threshold), Is.EqualTo(slider).Within(1e-4f));
            Assert.That(SpeakerThresholdModel.FromSlider(slider), Is.EqualTo(threshold).Within(1e-4f));
        }

        [Test]
        public void ClampsOutOfRange()
        {
            Assert.That(SpeakerThresholdModel.Clamp(0.1f), Is.EqualTo(0.30f));
            Assert.That(SpeakerThresholdModel.Clamp(0.95f), Is.EqualTo(0.80f));
            Assert.That(SpeakerThresholdModel.ToSlider(2f), Is.EqualTo(1f));
            Assert.That(SpeakerThresholdModel.FromSlider(-1f), Is.EqualTo(0.30f));
        }

        [Test]
        public void FromSliderRoundsToTwoDecimals()
        {
            Assert.That(SpeakerThresholdModel.FromSlider(0.333333f), Is.EqualTo(0.47f).Within(1e-6f));
        }

        [TestCase(0.30f, "낮음")]
        [TestCase(0.44f, "낮음")]
        [TestCase(0.45f, "보통")]
        [TestCase(0.64f, "보통")]
        [TestCase(0.65f, "높음")]
        [TestCase(0.80f, "높음")]
        public void LabelBands(float threshold, string label)
        {
            Assert.That(SpeakerThresholdModel.Label(threshold), Is.EqualTo(label));
            Assert.That(SpeakerThresholdModel.Display(threshold), Does.EndWith(label).And.StartWith(threshold.ToString("0.00")));
        }
    }
}
```

- [ ] **Step 2: 컴파일 실패 확인**

Run: `"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath "CLI" -logFile "<scratch>/compile.log"; grep -c "error CS" <scratch>/compile.log`
Expected: `SpeakerThresholdModel`·`speakerThreshold` 관련 `error CS` > 0

- [ ] **Step 3: 구현**

`AppSettings.cs` `VoiceSettings`에 추가:
```csharp
        public float speakerThreshold = 0.55f;  // 화자 검증 엄격도(0.30~0.80) — 등록이 있을 때만 /asr에 실어 보낸다
```

`Settings/SpeakerThresholdModel.cs`:
```csharp
using System;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 화자 검증 엄격도(코사인 유사도 임계값) — 저장값 0.30~0.80을 슬라이더 0..1로 환산하고 구간 라벨을 준다.
    /// 범위·기본값은 서버 Core/ai/speaker.py의 THRESHOLD_MIN/MAX/DEFAULT와 같아야 한다(스펙 §1 표).
    /// </summary>
    public static class SpeakerThresholdModel
    {
        public const float Min = 0.30f, Max = 0.80f, Default = 0.55f;

        public static float Clamp(float t) => t < Min ? Min : (t > Max ? Max : t);

        public static float ToSlider(float threshold) => (Clamp(threshold) - Min) / (Max - Min);

        public static float FromSlider(float v)
        {
            if (v < 0f) v = 0f; else if (v > 1f) v = 1f;
            return (float)Math.Round(Min + v * (Max - Min), 2);
        }

        /// <summary>0.30~0.45 낮음 · 0.45~0.65 보통 · 0.65~0.80 높음.</summary>
        public static string Label(float threshold)
        {
            float t = Clamp(threshold);
            return t < 0.45f ? "낮음" : (t < 0.65f ? "보통" : "높음");
        }

        public static string Display(float threshold) => $"{Clamp(threshold):0.00} · {Label(threshold)}";
    }
}
```

- [ ] **Step 4: EditMode 테스트 실행**

Run: `Unity.exe -batchmode -projectPath "CLI" -runTests -testPlatform EditMode -testResults "<scratch>/editmode.xml" -logFile "<scratch>/editmode.log"` 후 `grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' <scratch>/editmode.xml | head -1`
Expected: 실패 1건(기존 `OrtUnityEnvTest`)만. `SpeakerThresholdModelTests` 12건 통과.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings OpenMascotAI_Client/Assets/Tests/EditMode/Settings && git commit -m "feat(speaker/client): voice.speakerThreshold(0.55)·SpeakerThresholdModel(0.30~0.80↔슬라이더·구간 라벨)"
```
(신규 .cs 옆에 Unity가 만든 `.meta`도 함께 add — 이후 모든 클라 커밋 동일)

---

### Task 10: 상태등 Rejected·RejectFlash·RuntimeState

**Files:**
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Layout/UiTheme.cs` (색 상수)
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Layout/StatusLightPalette.cs`
- Create: `CLI/Assets/Scripts/OpenMascotAI/Layout/RejectFlash.cs`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Settings/RuntimeState.cs`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/GUI/StatusLights.cs:55-58` (`VadState`)
- Test: `CLI/Assets/Tests/EditMode/Layout/RejectFlashTests.cs`, `StatusLightPaletteTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Tests/EditMode/Layout/RejectFlashTests.cs`:
```csharp
using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>타인 음성 거부 표시 — 트리거 시각부터 1.5초만 켜진다.</summary>
    public class RejectFlashTests
    {
        [Test]
        public void ActiveOnlyWithinDuration()
        {
            float until = RejectFlash.UntilFrom(now: 10f);
            Assert.That(until, Is.EqualTo(10f + RejectFlash.DurationSeconds));
            Assert.That(RejectFlash.IsActive(until, now: 10f), Is.True);
            Assert.That(RejectFlash.IsActive(until, now: 11.4f), Is.True);
            Assert.That(RejectFlash.IsActive(until, now: 11.5f), Is.False);
        }

        [Test]
        public void NeverTriggeredIsInactive()
        {
            Assert.That(RejectFlash.IsActive(0f, now: 0f), Is.False);
            Assert.That(RejectFlash.IsActive(0f, now: 100f), Is.False);
        }

        [Test]
        public void RetriggerExtends()
        {
            float first = RejectFlash.UntilFrom(10f);
            float second = RejectFlash.UntilFrom(11f);
            Assert.That(second, Is.GreaterThan(first));
            Assert.That(RejectFlash.IsActive(second, 12.4f), Is.True);
        }
    }
}
```
`StatusLightPaletteTests.cs`의 `StatesUseThemeColors`에 한 줄 추가:
```csharp
            Assert.AreEqual(UiTheme.Warning, StatusLightPalette.For(StatusLightState.Rejected));
```
`EveryStateHasItsOwnColor`에 추가:
```csharp
            var rej = StatusLightPalette.For(StatusLightState.Rejected);
            Assert.AreNotEqual(rej, on); Assert.AreNotEqual(rej, err); Assert.AreNotEqual(rej, off);
```

- [ ] **Step 2: 컴파일 실패 확인** — Task 9 Step 2와 같은 명령. Expected: `RejectFlash`·`Rejected`·`Warning` 관련 error CS

- [ ] **Step 3: 구현**

`UiTheme.cs` — `Danger` 줄 아래:
```csharp
        public static readonly Color Warning        = new(1f, 0.706f, 0.302f, 1f);        // #FFB44D — 주의(거부·보류)
```

`StatusLightPalette.cs`:
```csharp
        /// <summary>거부 — 동작 중이지만 방금 입력을 걸렀다(등록되지 않은 목소리). 잠깐만 보인다.</summary>
        Rejected = 3,
```
`For(...)`의 switch에 `case StatusLightState.Rejected: return UiTheme.Warning;`.

`Layout/RejectFlash.cs`:
```csharp
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 타인 음성 거부 표시 타이머(순수). 상태 소유자는 RuntimeState.SpeakerRejectUntil(초, realtimeSinceStartup 기준)이고
    /// 여기는 "언제까지 켜둘지"와 "지금 켜져 있는지"만 계산한다 — StatusLights가 매 프레임 묻는다.
    /// </summary>
    public static class RejectFlash
    {
        public const float DurationSeconds = 1.5f;

        public static float UntilFrom(float now, float duration = DurationSeconds) => now + duration;

        public static bool IsActive(float until, float now) => until > 0f && now < until;
    }
}
```

`RuntimeState.cs` — 클래스 끝에 추가:
```csharp
        // ── 화자 검증(내 목소리만 듣기, 2026-09-02) — 서버 /asr/status·/asr 응답의 세션 캐시 ──
        public static bool SpeakerEnrolled;        // 등록 있음(현재 모델) → /asr에 임계값을 실어 보낸다
        public static bool SpeakerStale;           // 등록은 있으나 모델이 바뀜 → 재등록 필요
        public static bool SpeakerReady;           // 서버에 화자 모델 설치됨
        public static bool SpeakerError;           // 마지막 /asr가 speaker_error/bad_format — 다음 정상 응답에 해제
        public static float SpeakerRejectUntil;    // 거부 점등 종료 시각(realtimeSinceStartup) — RejectFlash가 판정
        public static float LastSpeakerSimilarity = -1f;   // 최근 판정 유사도(-1 = 없음)
        public static bool LastSpeakerAccepted;
        public static event System.Action SpeakerVerdictChanged;
        public static void NotifySpeakerVerdict() => SpeakerVerdictChanged?.Invoke();
```

`StatusLights.cs` `VadState()` 교체:
```csharp
        /// <summary>음성 감지 — 모델이 없으면 오류. 동작 중일 때 화자 판정 오류는 Error, 방금 거부했으면 Rejected(1.5초).</summary>
        StatusLightState VadState()
        {
            if (!RS.IsExistedVad) return StatusLightState.Error;
            if (_mic == null || !_mic.IsRunning) return StatusLightState.Off;
            if (RS.SpeakerError) return StatusLightState.Error;
            if (RejectFlash.IsActive(RS.SpeakerRejectUntil, Time.realtimeSinceStartup)) return StatusLightState.Rejected;
            return StatusLightState.On;
        }
```
(`using OpenMascotAI.Layout;`이 파일에 없으면 추가.)

- [ ] **Step 4: EditMode 테스트** — Task 9 Step 4와 같은 명령. Expected: 기존 실패 1건만, `RejectFlashTests` 3건·팔레트 테스트 통과.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/RuntimeState.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/StatusLights.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout && git commit -m "feat(speaker/client): 상태등 Rejected(Warning 색)·RejectFlash 1.5초·RuntimeState 화자 캐시·VAD 등 Error/Rejected"
```

---

### Task 11: 프로토콜 — URL·DTO·요청

**Files:**
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/Protocol/ServerUrls.cs`
- Modify: `CLI/Assets/Tests/EditMode/Server/ServerUrlsTests.cs`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs`
- Create: `CLI/Assets/Scripts/OpenMascotAI/Server/SpeakerStatusCache.cs`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs:50-52, 237-238`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.Media.cs`

- [ ] **Step 1: 실패하는 테스트** — `ServerUrlsTests.cs`의 기존 asr 단언 아래:
```csharp
            Assert.That(u.SpeakerEnroll, Is.EqualTo("http://127.0.0.1:3545/asr/speaker/enroll"));
            Assert.That(u.SpeakerCalibrate, Is.EqualTo("http://127.0.0.1:3545/asr/speaker/calibrate"));
            Assert.That(u.SpeakerDelete, Is.EqualTo("http://127.0.0.1:3545/asr/speaker"));
```

- [ ] **Step 2: 컴파일 실패 확인** — Expected: `SpeakerEnroll` 관련 error CS

- [ ] **Step 3: 구현**

`ServerUrls.cs`: 프로퍼티 `public string SpeakerEnroll { get; } public string SpeakerCalibrate { get; } public string SpeakerDelete { get; }` 추가, 생성자에 세 인자 추가·대입, `Build`의 `new ServerUrls(...)`에:
```csharp
                speakerEnroll: $"http://{ip}:{port}/asr/speaker/enroll",
                speakerCalibrate: $"http://{ip}:{port}/asr/speaker/calibrate",
                speakerDelete: $"http://{ip}:{port}/asr/speaker");
```

`ServerStatus.cs`:
- `AsrResponse`에 `[Tooltip("화자 판정 유사도 (판정 안 했으면 -1)")] public float similarity = -1f;` 추가, code 툴팁에 `not_owner/bad_format/speaker_error` 추가.
- `AsrStatusResponse`에 `public bool speaker_enrolled; public bool speaker_stale; public bool speaker_ready;` 추가.
- 새 클래스 두 개(같은 파일 끝):
```csharp
    /// <summary>서버 /asr/speaker/enroll 응답.</summary>
    [Serializable]
    public class SpeakerEnrollResponse
    {
        public bool ok;
        public string code;          // ok / count / bad_format / too_short / inconsistent / speaker_error / error
        public int index = -1;       // bad_format·too_short·inconsistent일 때 문제 샘플 번호
        public int sample_count;
        public float suggested_threshold;
    }

    /// <summary>서버 /asr/speaker/calibrate 응답.</summary>
    [Serializable]
    public class SpeakerCalibrateResponse
    {
        public bool ok;
        public string code;          // ok / not_enrolled / bad_format / too_short / speaker_error
        public float similarity;
        public float suggested_threshold;
    }
```

`Server/SpeakerStatusCache.cs` (신규):
```csharp
using OpenMascotAI.Settings;

namespace OpenMascotAI.Server
{
    /// <summary>/asr/status 응답의 화자 필드를 RuntimeState에 옮긴다 — 마이크 시작 게이트와 음성 탭 카드가 같이 쓴다.</summary>
    public static class SpeakerStatusCache
    {
        public static void Apply(AsrStatusResponse s)
        {
            if (s == null) return;
            RuntimeState.SpeakerEnrolled = s.speaker_enrolled;
            RuntimeState.SpeakerStale = s.speaker_stale;
            RuntimeState.SpeakerReady = s.speaker_ready;
        }
    }
}
```

`ServerClient.cs`: `asrStatusUrl` 아래에 `[SerializeField] private string speakerEnrollUrl, speakerCalibrateUrl, speakerDeleteUrl;`, 238행 뒤에
```csharp
            speakerEnrollUrl = u.SpeakerEnroll;
            speakerCalibrateUrl = u.SpeakerCalibrate;
            speakerDeleteUrl = u.SpeakerDelete;
```

`ServerClient.Media.cs` — ASR 영역 교체/추가:
```csharp
        /// <summary>발화 WAV를 서버 /asr로 보내고 판정 결과를 콜백한다. 실패 시 null.
        /// speakerThreshold가 있으면 폼 필드로 실어 보낸다(서버는 등록이 있을 때만 판정).</summary>
        public void RequestAsr(byte[] wavBytes, float? speakerThreshold, Action<AsrResponse> onDone)
        {
            StartCoroutine(CoRequestAsr(wavBytes, speakerThreshold, onDone));
        }

        public void RequestAsr(byte[] wavBytes, Action<AsrResponse> onDone) => RequestAsr(wavBytes, null, onDone);

        private IEnumerator CoRequestAsr(byte[] wavBytes, float? speakerThreshold, Action<AsrResponse> onDone)
        {
            WWWForm form = new WWWForm();
            form.AddBinaryData("file", wavBytes, "utterance.wav", "audio/wav");
            if (speakerThreshold.HasValue)
                form.AddField("speaker_threshold",
                    speakerThreshold.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            using UnityWebRequest www = UnityWebRequest.Post(asrUrl, form);
            www.timeout = 20;   // 서버 내부 15초 타임아웃 + 여유
            yield return www.SendWebRequest();
            // (이하 기존 본문 그대로)
```
새 요청 3종(같은 region 안):
```csharp
        /// <summary>등록 샘플 WAV 5개 업로드. 실패 시 null.</summary>
        public void RequestSpeakerEnroll(System.Collections.Generic.IList<byte[]> wavs, Action<SpeakerEnrollResponse> onDone)
            => StartCoroutine(CoRequestSpeakerEnroll(wavs, onDone));

        private IEnumerator CoRequestSpeakerEnroll(System.Collections.Generic.IList<byte[]> wavs, Action<SpeakerEnrollResponse> onDone)
        {
            WWWForm form = new WWWForm();
            for (int i = 0; i < wavs.Count; i++)
                form.AddBinaryData("files", wavs[i], $"sample{i}.wav", "audio/wav");
            using UnityWebRequest www = UnityWebRequest.Post(speakerEnrollUrl, form);
            www.timeout = 30;
            yield return www.SendWebRequest();
            if (www.result != UnityWebRequest.Result.Success)
            {
                DebugLog.Verbose($"[Speaker] 등록 요청 실패: {www.error}");
                onDone?.Invoke(null); yield break;
            }
            SpeakerEnrollResponse res = null;
            try { res = JsonUtility.FromJson<SpeakerEnrollResponse>(www.downloadHandler.text); }
            catch (Exception e) { DebugLog.Verbose(e.ToString()); }
            onDone?.Invoke(res);
        }

        /// <summary>보정 WAV 1개 업로드. 실패 시 null.</summary>
        public void RequestSpeakerCalibrate(byte[] wav, Action<SpeakerCalibrateResponse> onDone)
            => StartCoroutine(CoRequestSpeakerCalibrate(wav, onDone));

        private IEnumerator CoRequestSpeakerCalibrate(byte[] wav, Action<SpeakerCalibrateResponse> onDone)
        {
            WWWForm form = new WWWForm();
            form.AddBinaryData("file", wav, "calibrate.wav", "audio/wav");
            using UnityWebRequest www = UnityWebRequest.Post(speakerCalibrateUrl, form);
            www.timeout = 20;
            yield return www.SendWebRequest();
            if (www.result != UnityWebRequest.Result.Success)
            {
                DebugLog.Verbose($"[Speaker] 보정 요청 실패: {www.error}");
                onDone?.Invoke(null); yield break;
            }
            SpeakerCalibrateResponse res = null;
            try { res = JsonUtility.FromJson<SpeakerCalibrateResponse>(www.downloadHandler.text); }
            catch (Exception e) { DebugLog.Verbose(e.ToString()); }
            onDone?.Invoke(res);
        }

        /// <summary>등록 삭제. 콜백 인자 = 성공 여부.</summary>
        public void RequestSpeakerDelete(Action<bool> onDone) => StartCoroutine(CoRequestSpeakerDelete(onDone));

        private IEnumerator CoRequestSpeakerDelete(Action<bool> onDone)
        {
            using UnityWebRequest www = UnityWebRequest.Delete(speakerDeleteUrl);
            www.downloadHandler = new DownloadHandlerBuffer();
            www.timeout = 10;
            yield return www.SendWebRequest();
            bool ok = www.result == UnityWebRequest.Result.Success && www.downloadHandler.text.Contains("true");
            if (!ok) DebugLog.Verbose($"[Speaker] 삭제 실패: {www.error} {www.downloadHandler?.text}");
            onDone?.Invoke(ok);
        }
```

- [ ] **Step 4: EditMode 테스트** — Expected: 기존 실패 1건만, `ServerUrlsTests` 통과.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server OpenMascotAI_Client/Assets/Tests/EditMode/Server && git commit -m "feat(speaker/client): 화자 URL 3종·AsrResponse.similarity·상태 DTO·enroll/calibrate/delete 요청·임계값 폼 필드"
```

---

### Task 12: StreamingSampleMic — 임계값 전송·not_owner 처리

**Files:**
- Modify: `CLI/Assets/Scripts/OpenMascotAI/AudioBridge/StreamingSampleMic.cs` (`OnButtonPressed` 상태 콜백, `TranscribeAsync`)

- [ ] **Step 1: 구현**

`OnButtonPressed`의 상태 콜백을 교체:
```csharp
                    _serverClient.RequestAsrStatus(s =>
                    {
                        SpeakerStatusCache.Apply(s);   // 등록 여부를 세션에 캐시 — TranscribeAsync가 임계값 동봉 여부를 결정
                        asrOk = (s != null && s.enabled && s.ready);
                    });
```

`TranscribeAsync`의 요청·분기 부분 교체(`byte[] wav = ...`부터 `if (res.code != "ok")` 블록까지):
```csharp
                byte[] wav = WavEncoder.Encode(audio, microphoneRecord.Frequency);
                // 등록이 있을 때만 임계값을 실어 보낸다 — 없으면 서버는 판정 없이 기존과 같게 동작한다(스펙 §5)
                float? threshold = RuntimeState.SpeakerEnrolled
                    ? SpeakerThresholdModel.Clamp(S.Current.voice.speakerThreshold) : (float?)null;
                AsrResponse res = null;
                bool done = false;
                _serverClient.RequestAsr(wav, threshold, r => { res = r; done = true; });
                while (!done)
                {
                    if (_isDestroyed || _isAppQuitting) return;
                    await Task.Yield();
                }

                if (_isDestroyed || !_isRunning) return;
                if (res == null || res.code == "error" || res.code == "not_ready")
                {
                    DebugLog.Verbose($"[ASR] 인식 실패: {res?.code ?? "network"}");
                    return;   // 이 발화만 버리고 계속 청취 (Suppress 안 함)
                }
                if (res.code == "speaker_error" || res.code == "bad_format")
                {
                    // 닫힘 실패 — 상태등 Error로 알린다(StatusLights.VadState). 다음 정상 응답에서 해제.
                    RuntimeState.SpeakerError = true;
                    DebugLog.Verbose($"[ASR] 화자 판정 오류({res.code}) — 서버 화자 모델(라이브러리 탭) 확인");
                    return;
                }
                RuntimeState.SpeakerError = false;
                if (res.similarity >= 0f)
                {
                    RuntimeState.LastSpeakerSimilarity = res.similarity;
                    RuntimeState.LastSpeakerAccepted = res.code != "not_owner";
                    RuntimeState.NotifySpeakerVerdict();
                }
                if (res.code == "not_owner")
                {
                    RuntimeState.SpeakerRejectUntil = RejectFlash.UntilFrom(Time.realtimeSinceStartup);
                    DebugLog.Verbose($"[ASR] 타인 음성 무시 sim={res.similarity:0.00}");
                    return;
                }
                if (res.code != "ok")
                {
                    DebugLog.Verbose($"[ASR] 무시({res.code}): lang={res.language}");
                    return;   // silent / non_korean / disabled — 잡음 취급
                }
```
파일 상단에 `using OpenMascotAI.Layout;` 추가(`RejectFlash`).

- [ ] **Step 2: 컴파일 확인** — Task 9 Step 2 명령. Expected: `error CS` 0

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/StreamingSampleMic.cs && git commit -m "feat(speaker/client): /asr에 엄격도 동봉(등록 시)·not_owner 상태등 점등·speaker_error 닫힘 표시·최근 판정 캐시"
```

---

### Task 13: `SampleSession` — 등록 문장 수집 상태(순수)

**Files:**
- Create: `CLI/Assets/Scripts/OpenMascotAI/Audio/SampleSession.cs`
- Test: `CLI/Assets/Tests/EditMode/SampleSessionTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
using System;
using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    /// <summary>등록 문장 5개 수집 — 짧으면 같은 문장 재요청, 다 모이면 완료, 서버가 지목한 번호만 재녹음.</summary>
    public class SampleSessionTests
    {
        static readonly string[] Sentences = { "a", "b", "c" };
        static float[] Audio(float seconds) => new float[(int)(seconds * 16000)];

        [Test]
        public void StartsAtFirstSentence()
        {
            var s = new SampleSession(Sentences, minSeconds: 2f, sampleRate: 16000);
            Assert.That(s.Index, Is.EqualTo(0));
            Assert.That(s.CurrentSentence, Is.EqualTo("a"));
            Assert.That(s.Progress, Is.EqualTo("(1/3)"));
            Assert.That(s.IsComplete, Is.False);
        }

        [Test]
        public void TooShortKeepsIndex()
        {
            var s = new SampleSession(Sentences, 2f, 16000);
            Assert.That(s.Accept(Audio(1.9f)), Is.EqualTo(SampleAccept.TooShort));
            Assert.That(s.Index, Is.EqualTo(0));
            Assert.That(s.Accept(null), Is.EqualTo(SampleAccept.TooShort));
        }

        [Test]
        public void CollectsAllThenComplete()
        {
            var s = new SampleSession(Sentences, 2f, 16000);
            Assert.That(s.Accept(Audio(2f)), Is.EqualTo(SampleAccept.Next));
            Assert.That(s.CurrentSentence, Is.EqualTo("b"));
            Assert.That(s.Accept(Audio(3f)), Is.EqualTo(SampleAccept.Next));
            Assert.That(s.Accept(Audio(2.5f)), Is.EqualTo(SampleAccept.Complete));
            Assert.That(s.IsComplete, Is.True);
            Assert.That(s.Samples.Count, Is.EqualTo(3));
            Assert.That(s.Samples[1].Length, Is.EqualTo(48000));
            Assert.Throws<InvalidOperationException>(() => s.Accept(Audio(2f)));
        }

        [Test]
        public void RetryReopensOnlyThatIndex()
        {
            var s = new SampleSession(Sentences, 2f, 16000);
            s.Accept(Audio(2f)); s.Accept(Audio(2f)); s.Accept(Audio(2f));
            s.Retry(1);
            Assert.That(s.IsComplete, Is.False);
            Assert.That(s.Index, Is.EqualTo(1));
            Assert.That(s.CurrentSentence, Is.EqualTo("b"));
            Assert.That(s.Accept(Audio(4f)), Is.EqualTo(SampleAccept.Complete));
            Assert.That(s.Samples[1].Length, Is.EqualTo(64000));
            Assert.That(s.Samples[0].Length, Is.EqualTo(32000));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Retry(3));
        }
    }
}
```

- [ ] **Step 2: 컴파일 실패 확인** — Expected: `SampleSession` error CS

- [ ] **Step 3: 구현** — `Audio/SampleSession.cs`

```csharp
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Audio
{
    public enum SampleAccept { TooShort, Next, Complete }

    /// <summary>
    /// 화자 등록 문장 수집 상태(순수). 문장을 하나씩 내주고, 받은 발화가 최소 길이를 넘으면 그 칸을 채운다.
    /// 서버가 특정 번호를 되돌려 보내면(Retry) 그 칸만 비워 다시 받는다. UI·마이크는 UtteranceSampler/VoiceTabController.
    /// </summary>
    public sealed class SampleSession
    {
        readonly string[] _sentences;
        readonly int _minSamples;
        readonly float[][] _samples;

        public int Index { get; private set; }
        public int Count => _sentences.Length;
        public bool IsComplete { get; private set; }
        public string CurrentSentence => IsComplete ? "" : _sentences[Index];
        public string Progress => $"({Math.Min(Index + 1, Count)}/{Count})";
        public IReadOnlyList<float[]> Samples => _samples;

        public SampleSession(string[] sentences, float minSeconds, int sampleRate)
        {
            if (sentences == null || sentences.Length == 0) throw new ArgumentException("문장이 없다", nameof(sentences));
            _sentences = sentences;
            _minSamples = (int)(minSeconds * sampleRate);
            _samples = new float[sentences.Length][];
        }

        public SampleAccept Accept(float[] audio)
        {
            if (IsComplete) throw new InvalidOperationException("이미 완료된 세션");
            if (audio == null || audio.Length < _minSamples) return SampleAccept.TooShort;
            _samples[Index] = audio;
            int next = NextMissing();
            if (next < 0) { IsComplete = true; return SampleAccept.Complete; }
            Index = next;
            return SampleAccept.Next;
        }

        /// <summary>서버가 지목한 번호만 다시 받는다(나머지는 유지).</summary>
        public void Retry(int index)
        {
            if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            _samples[index] = null;
            Index = index;
            IsComplete = false;
        }

        int NextMissing()
        {
            for (int i = 0; i < _samples.Length; i++) if (_samples[i] == null) return i;
            return -1;
        }
    }
}
```

- [ ] **Step 4: EditMode 테스트** — Expected: 기존 실패 1건만, `SampleSessionTests` 4건 통과.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Audio/SampleSession.cs* OpenMascotAI_Client/Assets/Tests/EditMode/SampleSessionTests.cs* && git commit -m "feat(speaker/client): SampleSession — 등록 문장 수집 상태(짧음 재요청·완료·번호 재녹음)"
```

---

### Task 14: `UtteranceSampler` — 일회성 녹음기

**Files:**
- Create: `CLI/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs`

- [ ] **Step 1: 구현**

```csharp
using System;
using System.Linq;
using System.Threading.Tasks;
using OpenMascotAI.Audio;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.AudioBridge
{
    /// <summary>
    /// 화자 등록·보정용 일회성 녹음기 — 발화 하나가 VAD로 끝나면 float[](16kHz)를 주고 스스로 멈춘다.
    /// 메인 마이크(StreamingSampleMic)와 같은 부품(MicrophoneRecord·Silero VAD·VoicePipeline)을 그대로 조합해
    /// 실사용과 동일한 마이크·절단·샘플레이트로 샘플이 만들어지게 한다(이전 화자 검증 실패 원인 차단).
    /// 설정창이 열린 동안은 WindowVoiceGate가 메인 마이크를 끄므로 장치 충돌이 없다 — 켜져 있으면 시작을 거부한다.
    /// 자기 GameObject에 MicrophoneRecord를 하나 더 붙인다 — 부트스트랩이 전용 자식 GO에 붙여 다른 탐색과 섞이지 않게 한다.
    /// </summary>
    public sealed class UtteranceSampler : MonoBehaviour
    {
        public const float MaxSeconds = 12f;

        MicrophoneRecord _mic;
        VoicePipeline _pipeline;
        VoicePipelineWorker _worker;
        SileroVadModelAdapter _vad;
        readonly MainThreadDispatcher _dispatcher = new MainThreadDispatcher();
        Action<float[]> _onUtterance;

        public bool IsRecording { get; private set; }

        void Awake() => _mic = gameObject.AddComponent<MicrophoneRecord>();
        void Update() => _dispatcher.Update();
        void OnDestroy() => Teardown();

        /// <param name="micDevice">settings.voice.micDevice ("default"/빈 값/기본 라벨이면 시스템 기본 장치)</param>
        public async void Begin(string micDevice, Action<float[]> onUtterance, Action<string> onError)
        {
            if (IsRecording) return;
            _onUtterance = onUtterance;
            try
            {
                if (!RuntimeState.IsExistedVad) throw new InvalidOperationException("VAD 모델이 없습니다");
                string device = ResolveDevice(micDevice);
                if (Microphone.IsRecording(device)) throw new InvalidOperationException("마이크가 아직 사용 중입니다 — 잠시 후 다시 시도");
                _mic.SelectedMicDevice = device;

                _vad = await Task.Run(() => new SileroVadModelAdapter(RuntimeState.VadModelPath));
                var vad = new StreamingVad(_vad, new VadSettings
                {
                    SampleRate = _mic.Frequency, Threshold = _mic.vadThresold,
                    MinSpeechMs = _mic.minSpeechDurationMs, MinSilenceMs = _mic.minSilenceDurationMs,
                });
                _pipeline = new VoicePipeline(vad, new VoicePipelineSettings
                {
                    SampleRate = _mic.Frequency, MaxUtteranceSeconds = MaxSeconds,
                });
                _pipeline.UtteranceReady += OnUtteranceReady;
                _worker = new VoicePipelineWorker(_pipeline);
                _mic.OnAudioChunk += OnChunk;
                await _mic.StartRecordAsync();
                IsRecording = true;
            }
            catch (Exception e)
            {
                DebugLog.Verbose("[Sampler] 시작 실패: " + e);
                Teardown();
                onError?.Invoke(e.Message);
            }
        }

        public void Cancel() => Teardown();

        string ResolveDevice(string micDevice)
        {
            if (string.IsNullOrEmpty(micDevice) || micDevice == "default" || micDevice == _mic.microphoneDefaultLabel) return null;
            return _mic.AvailableMicDevices.Contains(micDevice) ? micDevice : null;
        }

        void OnChunk(float[] chunk, int count) => _worker?.Enqueue(chunk, count);

        // 워커 스레드 → 메인 스레드. 콜백 전에 정리해 콜백 안에서 곧바로 Begin을 다시 불러도 안전하다.
        void OnUtteranceReady(float[] audio) => _dispatcher.Execute(() =>
        {
            var cb = _onUtterance;
            Teardown();
            cb?.Invoke(audio);
        });

        void Teardown()
        {
            IsRecording = false;
            _onUtterance = null;
            if (_mic != null)
            {
                _mic.OnAudioChunk -= OnChunk;
                try { if (_mic.isRecording) _mic.StopRecord(); } catch (Exception e) { DebugLog.Verbose(e.ToString()); }
            }
            if (_pipeline != null) { _pipeline.UtteranceReady -= OnUtteranceReady; _pipeline = null; }
            _worker?.Dispose(); _worker = null;
            _vad?.Dispose(); _vad = null;
        }
    }
}
```

- [ ] **Step 2: 컴파일 확인** — Expected: error CS 0. 또한 `grep -rn "FindFirstObjectByType<MicrophoneRecord>\|FindObjectOfType<MicrophoneRecord>" CLI/Assets/Scripts`가 0건임을 확인(있으면 그 탐색이 샘플러의 것을 집을 수 있으므로 `gm.StreamingSampleMic.microphoneRecord` 참조로 바꾼다).

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs* && git commit -m "feat(speaker/client): UtteranceSampler — VAD 절단 발화 1개를 받는 일회성 녹음기(실사용 파이프라인 재사용)"
```

---

### Task 15: `VoiceTabBaker` — 음성 페이지에 카드·템플릿 베이크

**Files:**
- Create: `CLI/Assets/Scripts/OpenMascotAI/Editor/VoiceTabBaker.cs`
- 산출물: `CLI/Assets/Scenes/MainScene.unity` (베이크 결과)

- [ ] **Step 1: 구현**

```csharp
using System;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 '음성' 탭에 "내 목소리만 듣기" 카드를 베이크(1회, 멱등).
    ///  - ContentArea/Voice/Viewport/Content/SpeakerCard — 자비스 탭 Card 복제(RowTemplate·ToggleTemplate 동봉)
    ///  - SpeakerCard/SliderTemplate — 기타 탭 최소 전송 간격 스크롤바 행 복제(라벨 "Text (TMP)"·"Scrollbar"·"Value")
    /// 행 조립·배선은 런타임(VoiceTabController)이 한다 — 자비스 탭과 같은 원칙.
    /// 선행: JarvisTabBaker(템플릿 원본). 실행: Tools/OpenMascotAI/Bake Voice Speaker Card
    /// </summary>
    public static class VoiceTabBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        public const string CardName = "SpeakerCard";
        public const string SliderTemplateName = "SliderTemplate";
        public const string ValueName = "Value";
        const float RowHeight = 50f;

        [MenuItem("Tools/OpenMascotAI/Bake Voice Speaker Card")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var settingPanel = FindInScene(scene, "GUI/TotalCanvas/SettingPanel") ?? throw new Exception("GUI/TotalCanvas/SettingPanel 없음");
            var contentArea = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");
            var voiceContent = contentArea.Find("Voice/Viewport/Content") ?? throw new Exception("ContentArea/Voice/Viewport/Content 없음");
            var jarvisCard = contentArea.Find("Jarvis/Viewport/Content/Card") ?? throw new Exception("Jarvis/Viewport/Content/Card 없음 — JarvisTabBaker 먼저 실행");

            DestroyIfExists(voiceContent, CardName);

            // 1) 카드 — 자비스 카드 복제(헤더 + 비활성 템플릿 2종만 들어 있다)
            var card = Object.Instantiate(jarvisCard.gameObject, voiceContent);
            card.name = CardName; card.transform.SetAsLastSibling();
            UnpackIfInstance(card);
            SetText(card.transform.Find("CardHeader"), "내 목소리만 듣기");
            foreach (Transform child in card.transform.Cast<Transform>().ToArray())
                if (child.name != "CardHeader" && child.name != JarvisTabBaker.RowTemplateName && child.name != JarvisTabBaker.ToggleTemplateName)
                    Object.DestroyImmediate(child.gameObject);   // 자비스 런타임 행이 씬에 남아 있었다면 제거
            ClearPersistentCallsInTree(card.transform);

            // 2) 슬라이더 템플릿 — SideBarManager.Scrollbars[MinSendIntervalScrollbar]의 행을 복제
            var sbm = Object.FindFirstObjectByType<SideBarManager>(FindObjectsInactive.Include) ?? throw new Exception("SideBarManager 없음");
            var srcBar = sbm.Scrollbars[(int)UISettingEnums.ScrollbarEnum.MinSendIntervalScrollbar] ?? throw new Exception("MinSendInterval 스크롤바 없음");
            var srcRow = srcBar.transform.parent ?? throw new Exception("스크롤바 행 없음");
            var slider = Object.Instantiate(srcRow.gameObject, card.transform);
            slider.name = SliderTemplateName;
            UnpackIfInstance(slider);
            var rt = (RectTransform)slider.transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, RowHeight);
            var bar = slider.GetComponentInChildren<Scrollbar>(true) ?? throw new Exception("복제 행에 Scrollbar 없음");
            bar.gameObject.name = "Scrollbar";
            var label = rt.Find("Text (TMP)")?.GetComponent<TMP_Text>()
                        ?? slider.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => !t.transform.IsChildOf(bar.transform))
                        ?? throw new Exception("복제 행에 라벨 TMP 없음");
            label.gameObject.name = "Text (TMP)";
            label.text = "엄격도";
            // 값 표시: 라벨·스크롤바 밖의 TMP를 "Value"로. 없으면 라벨을 복제해 오른쪽 끝에 놓는다.
            var value = slider.GetComponentsInChildren<TMP_Text>(true)
                .FirstOrDefault(t => t != label && !t.transform.IsChildOf(bar.transform) && t.transform.parent == rt);
            if (value == null)
            {
                value = Object.Instantiate(label.gameObject, rt).GetComponent<TMP_Text>();
                var vrt = (RectTransform)value.transform;
                vrt.anchorMin = new Vector2(1f, 0.5f); vrt.anchorMax = new Vector2(1f, 0.5f); vrt.pivot = new Vector2(1f, 0.5f);
                vrt.sizeDelta = new Vector2(120f, 34f); vrt.anchoredPosition = new Vector2(-16f, 0f);
            }
            value.gameObject.name = ValueName;
            value.text = "0.55 · 보통";
            value.alignment = TextAlignmentOptions.MidlineRight;
            value.fontSize = UiTheme.FontBody;
            SettingRowLayoutBaker.WidenScrollbarLabel(bar);
            ClearPersistentCallsInTree(rt);
            slider.SetActive(false);

            // 3) 검증 → 저장
            SelfCheck(card.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[VoiceTabBaker] OK — " + PathOf(card.transform));
        }

        static void SelfCheck(Transform card)
        {
            foreach (var n in new[] { JarvisTabBaker.RowTemplateName, JarvisTabBaker.ToggleTemplateName, SliderTemplateName })
            {
                var t = card.Find(n) ?? throw new Exception("SelfCheck: 템플릿 없음 " + n);
                if (t.gameObject.activeSelf) throw new Exception("SelfCheck: 템플릿은 비활성이어야 한다 " + n);
            }
            var s = card.Find(SliderTemplateName);
            if (s.GetComponentInChildren<Scrollbar>(true) == null) throw new Exception("SelfCheck: SliderTemplate에 Scrollbar 없음");
            if (s.Find(ValueName)?.GetComponent<TMP_Text>() == null) throw new Exception("SelfCheck: SliderTemplate/Value 없음");
            if (s.Find("Text (TMP)") == null) throw new Exception("SelfCheck: SliderTemplate/Text (TMP) 없음");
            if (card.Find("CardHeader")?.GetComponent<TMP_Text>()?.text != "내 목소리만 듣기") throw new Exception("SelfCheck: 카드 헤더");
        }

        // ── 유틸 (JarvisTabBaker와 동일) ─────────────────────────────────────────
        static Transform FindInScene(Scene scene, string path)
        {
            int slash = path.IndexOf('/');
            string rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != rootName) continue;
                return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            }
            return null;
        }
        static void DestroyIfExists(Transform parent, string name)
        {
            var t = parent.Find(name); if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        static void UnpackIfInstance(GameObject go)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? PathOf(t) : "(null)"));
            tmp.text = text;
        }
        static void ClearPersistentCallsInTree(Transform root)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(true)) ClearCalls(b, "m_OnClick");
            foreach (var t in root.GetComponentsInChildren<Toggle>(true)) ClearCalls(t, "onValueChanged");
            foreach (var s in root.GetComponentsInChildren<Scrollbar>(true)) ClearCalls(s, "m_OnValueChanged");
        }
        static void ClearCalls(Component c, string eventField)
        {
            var so = new SerializedObject(c);
            var calls = so.FindProperty(eventField + ".m_PersistentCalls.m_Calls");
            if (calls == null) return;
            calls.ClearArray();
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
```
주의: `JarvisTabBaker.RowTemplateName`/`ToggleTemplateName`은 이미 `public const`. `SettingRowLayoutBaker.WidenScrollbarLabel`은 `public static bool`. `SideBarManager`는 `OpenMascotAI.GUI` 네임스페이스(확인: `Scripts/OpenMascotAI/GUI/SideBarManager.cs`).

- [ ] **Step 2: 베이크 실행**

Run: `Unity.exe -batchmode -quit -projectPath "CLI" -executeMethod OpenMascotAI.EditorTools.VoiceTabBaker.Bake -logFile "<scratch>/bake.log"; grep -n "VoiceTabBaker\|Exception" <scratch>/bake.log | head`
Expected: `[VoiceTabBaker] OK — GUI/TotalCanvas/SettingPanel/ContentArea/Voice/Viewport/Content/SpeakerCard`. 예외가 나면 메시지의 경로명(예: Voice 페이지 구조)을 씬에서 확인해 경로 상수를 고친다.

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/VoiceTabBaker.cs* OpenMascotAI_Client/Assets/Scenes/MainScene.unity && git commit -m "feat(speaker/client): VoiceTabBaker — 음성 탭 SpeakerCard(행·토글·슬라이더 템플릿) 베이크"
```

---

### Task 16: `TemplateRowFactory`·`VoiceTabController`·부트스트랩 배선

**Files:**
- Create: `CLI/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/TemplateRowFactory.cs`
- Create: `CLI/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs`
- Create: `CLI/Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.Voice.cs`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.cs:381` (`WireJarvis` 호출 직후)

- [ ] **Step 1: `TemplateRowFactory.cs`**

```csharp
using System;
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 베이크된 비활성 템플릿(RowTemplate = 라벨+버튼, SliderTemplate = 라벨+스크롤바+값)을 복제해 행을 만든다.
    /// JarvisTabController의 행 헬퍼와 같은 규칙(높이·색·글자 크기)이다 — 카드가 여럿이 되면서 공용으로 뺐다.
    /// 오브젝트 이름 계약: 라벨 "Label"(자비스 템플릿) 또는 "Text (TMP)"(슬라이더 템플릿), 버튼 "ResetButton", 값 "Value".
    /// </summary>
    public static class TemplateRowFactory
    {
        public const string ButtonName = "ResetButton";

        public static RectTransform Clone(RectTransform template, Transform card, string name)
        {
            var go = UnityEngine.Object.Instantiate(template.gameObject, card);
            go.name = name;
            go.SetActive(true);
            return (RectTransform)go.transform;
        }

        public static TMP_Text LabelOf(Transform row)
            => (row.Find("Label") ?? row.Find("Text (TMP)"))?.GetComponent<TMP_Text>();

        /// <summary>런타임 제거 — 같은 프레임 레이아웃에서 빠지도록 먼저 비활성.</summary>
        public static void Kill(Transform t)
        {
            if (t == null) return;
            t.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(t.gameObject);
        }

        public static void Header(RectTransform rowTemplate, Transform card, string text)
        {
            var row = Clone(rowTemplate, card, "Header_" + text);
            row.sizeDelta = new Vector2(row.sizeDelta.x, 40f);
            Kill(row.Find(ButtonName));
            var tmp = LabelOf(row);
            if (tmp == null) return;
            tmp.text = text; tmp.color = UiTheme.Accent; tmp.fontStyle = FontStyles.Bold; tmp.fontSize = UiTheme.FontHeading;
        }

        /// <summary>라벨 + 버튼. 버튼을 돌려줘 호출자가 활성/문구를 바꾼다.</summary>
        public static Button Row(RectTransform rowTemplate, Transform card, string label, string buttonText, Action onClick)
        {
            var row = Clone(rowTemplate, card, "Row_" + label);
            var tmp = LabelOf(row);
            if (tmp != null) tmp.text = label;
            var btn = row.Find(ButtonName)?.GetComponent<Button>();
            if (btn == null) { Debug.LogWarning("[TemplateRow] 행 버튼 결손 — " + label); return null; }
            var btnLabel = btn.GetComponentInChildren<TMP_Text>(true);
            if (btnLabel != null) { btnLabel.text = buttonText; btnLabel.color = UiTheme.TextPrimary; }
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        /// <summary>여러 줄 안내문 — 버튼 제거, 내용 높이에 맞춰 늘어난다(JarvisTabController.NoteText와 동일).</summary>
        public static TMP_Text Note(RectTransform rowTemplate, Transform card, string text)
        {
            var row = Clone(rowTemplate, card, "Note");
            Kill(row.Find(ButtonName));
            var tmp = LabelOf(row);
            if (tmp == null) return null;
            tmp.text = text; tmp.color = UiTheme.TextSecondary; tmp.fontSize = UiTheme.FontMedium; tmp.fontStyle = FontStyles.Normal;
            tmp.alignment = TextAlignmentOptions.TopLeft; tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow; tmp.margin = new Vector4(16f, 6f, 16f, 6f); tmp.raycastTarget = false;
            var vlg = row.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.padding = new RectOffset(0, 0, 0, 0);
            row.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            row.gameObject.AddComponent<LayoutElement>().minHeight = 40f;
            return tmp;
        }

        /// <summary>라벨 + 스크롤바 + 값 텍스트. (스크롤바, 값 TMP)를 돌려준다.</summary>
        public static (Scrollbar bar, TMP_Text value) Slider(RectTransform sliderTemplate, Transform card, string label)
        {
            var row = Clone(sliderTemplate, card, "Slider_" + label);
            var tmp = LabelOf(row);
            if (tmp != null) tmp.text = label;
            var bar = row.GetComponentInChildren<Scrollbar>(true);
            var value = row.Find("Value")?.GetComponent<TMP_Text>();
            if (bar == null || value == null) Debug.LogWarning("[TemplateRow] 슬라이더 템플릿 결손 — " + label);
            return (bar, value);
        }
    }
}
```

- [ ] **Step 2: `VoiceTabController.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using RS = OpenMascotAI.Settings.RuntimeState;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 음성 탭 "내 목소리만 듣기" 카드 — 상태 · 등록/삭제 · 엄격도 슬라이더 · 자동 보정 · 최근 판정.
    /// 등록·보정 녹음은 UtteranceSampler(실사용 VAD 파이프라인)로 받아 서버에 올린다. 스펙 §4-2~4-4.
    /// 슬라이더는 다른 설정처럼 Draft(SettingsService.Active)+BindingSet이라 확인/취소를 따르되,
    /// 서버가 준 추천값은 즉시 저장한다(자비스 마스터와 같은 예외) — 등록은 이미 서버에 커밋됐기 때문이다.
    /// </summary>
    public sealed class VoiceTabController : MonoBehaviour
    {
        static AppSettings A => S.Active;

        // 스펙 부록 A — 고정 문장. 각 4~6초.
        static readonly string[] EnrollSentences =
        {
            "오늘 하루도 수고 많았어. 잠깐 쉬면서 같이 이야기하자.",
            "내일 아침 일곱 시에 알람을 맞춰 주고, 날씨도 알려 줄래?",
            "점심으로 뭘 먹을지 고민되네. 근처에 괜찮은 식당 있으면 추천해 줘.",
            "이번 주말에는 집 정리를 하고 나서 영화 한 편 보려고 해.",
            "요즘 들어 밤에 잠이 잘 안 와서 조금 피곤한 것 같아.",
        };
        const string CalibrateSentence = "지금 이 방에서 내 목소리가 잘 들리는지 확인하는 중이야.";
        const float MinSampleSeconds = 2.0f;
        const int SampleRate = 16000;

        Transform _card;
        RectTransform _rowTemplate, _sliderTemplate;
        BindingSet _bindings;
        ServerClient _server;
        UtteranceSampler _sampler;
        PageVisibilityRelay _relay;

        TMP_Text _status, _verdict, _sliderValue;
        Button _enrollBtn, _deleteBtn, _calibrateBtn;
        Binding<float> _sliderBinding;
        AsrStatusResponse _lastStatus;
        SampleSession _session;
        bool _busy;          // 등록 또는 보정 진행 중
        bool _calibrating;

        /// <param name="page">SettingPanel/ContentArea/Voice</param>
        public void Bind(Transform page, BindingSet bindings, ServerClient server, UtteranceSampler sampler)
        {
            _bindings = bindings; _server = server; _sampler = sampler;
            _card = page != null ? page.Find("Viewport/Content/" + VoiceCardNames.Card) : null;
            _rowTemplate = _card != null ? _card.Find(VoiceCardNames.RowTemplate) as RectTransform : null;
            _sliderTemplate = _card != null ? _card.Find(VoiceCardNames.SliderTemplate) as RectTransform : null;
            if (_card == null || _rowTemplate == null || _sliderTemplate == null || _bindings == null || _server == null || _sampler == null)
            {
                Debug.LogError("[VoiceTab] 카드 구성 결손(VoiceTabBaker 재실행 필요) — 배선 생략 "
                               + $"(Card {_card != null}, Row {_rowTemplate != null}, Slider {_sliderTemplate != null}, Server {_server != null}, Sampler {_sampler != null})");
                return;
            }
            BuildRows();
            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            RS.SpeakerVerdictChanged += PaintVerdict;
            PaintVerdict();
            PaintStatus(null);
        }

        void OnDestroy()
        {
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            RS.SpeakerVerdictChanged -= PaintVerdict;
            CancelFlow();
        }

        void OnVisibility(bool visible)
        {
            if (visible) RefreshStatus();
            else CancelFlow();
        }

        // ── 행 ───────────────────────────────────────────────────────────────
        void BuildRows()
        {
            TemplateRowFactory.Header(_rowTemplate, _card, "내 목소리만 듣기");
            _status = TemplateRowFactory.Note(_rowTemplate, _card, "서버 연결 필요");
            _enrollBtn = TemplateRowFactory.Row(_rowTemplate, _card, "내 목소리 등록 — 문장 5개 읽기", "등록", OnEnrollClicked);
            _deleteBtn = TemplateRowFactory.Row(_rowTemplate, _card, "등록 삭제 — 모든 목소리에 반응", "삭제", OnDeleteClicked);
            var (bar, value) = TemplateRowFactory.Slider(_sliderTemplate, _card, "엄격도");
            _sliderValue = value;
            if (bar != null)
                _sliderBinding = _bindings.Add(new ScrollbarWidget(bar),
                    () => SpeakerThresholdModel.ToSlider(A.voice.speakerThreshold),
                    v => A.voice.speakerThreshold = SpeakerThresholdModel.FromSlider(v),
                    v => { if (_sliderValue != null) _sliderValue.text = SpeakerThresholdModel.Display(SpeakerThresholdModel.FromSlider(v)); });
            _calibrateBtn = TemplateRowFactory.Row(_rowTemplate, _card, "자동 보정 — 지금 환경에서 한 문장 읽기", "보정", OnCalibrateClicked);
            _verdict = TemplateRowFactory.Note(_rowTemplate, _card, "최근 판정: —");
            TemplateRowFactory.Note(_rowTemplate, _card,
                "등록하면 등록한 목소리만 인식하고 다른 목소리는 상태등만 잠깐 주황색으로 켜진 뒤 무시됩니다. "
                + "엄격도가 높을수록 타인을 잘 거르지만 내 목소리도 가끔 놓칠 수 있어요. 마이크·방이 바뀌면 자동 보정을 눌러 주세요.");
        }

        // ── 상태 ─────────────────────────────────────────────────────────────
        void RefreshStatus()
        {
            if (_server == null) return;
            _server.RequestAsrStatus(s => { SpeakerStatusCache.Apply(s); _lastStatus = s; PaintStatus(s); });
        }

        void PaintStatus(AsrStatusResponse s)
        {
            if (_busy) return;   // 진행 중 문구는 흐름이 관리한다
            string text;
            bool ready = s != null && s.speaker_ready;
            if (s == null) text = "서버 연결 필요";
            else if (!ready) text = "화자 모델 미설치 — 서버 관리 화면의 라이브러리 탭에서 '화자 인식 모델'을 받아 주세요";
            else if (s.speaker_stale) text = "재등록 필요 — 서버 화자 모델이 바뀌었습니다";
            else if (s.speaker_enrolled) text = "등록됨 — 등록한 목소리만 인식합니다";
            else text = "미등록 — 모든 목소리에 반응합니다";
            if (_status != null) _status.text = text;
            SetButtons(enroll: ready, delete: s != null && (s.speaker_enrolled || s.speaker_stale), calibrate: s != null && s.speaker_enrolled && ready);
        }

        void SetButtons(bool enroll, bool delete, bool calibrate)
        {
            if (_enrollBtn != null) _enrollBtn.interactable = enroll;
            if (_deleteBtn != null) _deleteBtn.interactable = delete;
            if (_calibrateBtn != null) _calibrateBtn.interactable = calibrate;
        }

        void SetStatus(string text) { if (_status != null) _status.text = text; }

        void SetButtonLabel(Button b, string text)
        {
            var l = b != null ? b.GetComponentInChildren<TMP_Text>(true) : null;
            if (l != null) l.text = text;
        }

        void PaintVerdict()
        {
            if (_verdict == null) return;
            float sim = RS.LastSpeakerSimilarity;
            _verdict.text = sim < 0f ? "최근 판정: —"
                : $"최근 판정: 유사도 {sim:0.00} · {(RS.LastSpeakerAccepted ? "통과" : "무시됨")}";
        }

        // ── 등록 흐름 ────────────────────────────────────────────────────────
        void OnEnrollClicked()
        {
            if (_busy) { CancelFlow(); return; }
            _session = new SampleSession(EnrollSentences, MinSampleSeconds, SampleRate);
            _calibrating = false;
            BeginBusy();
            PromptSentence();
            Record(OnEnrollSample);
        }

        void PromptSentence(string prefix = "")
            => SetStatus($"{prefix}녹음 중 {_session.Progress} — 다음 문장을 읽어 주세요:\n“{_session.CurrentSentence}”");

        void OnEnrollSample(float[] audio)
        {
            if (_session == null) return;
            switch (_session.Accept(audio))
            {
                case SampleAccept.TooShort:
                    PromptSentence("조금 더 길게 읽어 주세요. ");
                    Record(OnEnrollSample);
                    break;
                case SampleAccept.Next:
                    PromptSentence();
                    Record(OnEnrollSample);
                    break;
                case SampleAccept.Complete:
                    SetStatus("등록 중… 서버에 샘플을 보내고 있습니다");
                    var wavs = _session.Samples.Select(a => WavEncoder.Encode(a, SampleRate)).ToList();
                    _server.RequestSpeakerEnroll(wavs, OnEnrollResponse);
                    break;
            }
        }

        void OnEnrollResponse(SpeakerEnrollResponse r)
        {
            if (_session == null) return;
            if (r == null) { EndBusy("등록 실패 — 서버 응답 없음"); return; }
            if (r.ok)
            {
                ApplySuggested(r.suggested_threshold);
                EndBusy($"등록 완료 — 추천 엄격도 {r.suggested_threshold:0.00} 적용");
                return;
            }
            if ((r.code == "inconsistent" || r.code == "too_short" || r.code == "bad_format") && r.index >= 0 && r.index < _session.Count)
            {
                _session.Retry(r.index);
                PromptSentence($"{r.index + 1}번 문장이 잘 들리지 않았어요. ");
                Record(OnEnrollSample);
                return;
            }
            EndBusy(r.code == "speaker_error"
                ? "등록 실패 — 서버 화자 모델 미설치(라이브러리 탭에서 다운로드)"
                : $"등록 실패 ({r.code})");
        }

        // ── 보정 흐름 ────────────────────────────────────────────────────────
        void OnCalibrateClicked()
        {
            if (_busy) { CancelFlow(); return; }
            _calibrating = true;
            BeginBusy();
            SetStatus($"보정 녹음 중 — 다음 문장을 읽어 주세요:\n“{CalibrateSentence}”");
            Record(OnCalibrateSample);
        }

        void OnCalibrateSample(float[] audio)
        {
            if (audio == null || audio.Length < MinSampleSeconds * SampleRate)
            {
                SetStatus($"조금 더 길게 읽어 주세요:\n“{CalibrateSentence}”");
                Record(OnCalibrateSample);
                return;
            }
            SetStatus("보정 중… 서버에서 유사도를 재고 있습니다");
            _server.RequestSpeakerCalibrate(WavEncoder.Encode(audio, SampleRate), r =>
            {
                if (!_busy || !_calibrating) return;
                if (r == null) { EndBusy("보정 실패 — 서버 응답 없음"); return; }
                if (!r.ok) { EndBusy($"보정 실패 ({r.code})"); return; }
                ApplySuggested(r.suggested_threshold);
                EndBusy($"보정 완료 — 유사도 {r.similarity:0.00} · 엄격도 {r.suggested_threshold:0.00} 적용");
            });
        }

        // ── 삭제 ─────────────────────────────────────────────────────────────
        void OnDeleteClicked()
        {
            if (_busy) return;
            SetButtons(false, false, false);
            _server.RequestSpeakerDelete(ok =>
            {
                if (!ok) SetStatus("삭제 실패 — 서버 연결을 확인해 주세요");
                RS.LastSpeakerSimilarity = -1f; PaintVerdict();
                RefreshStatus();
            });
        }

        // ── 공통 ─────────────────────────────────────────────────────────────
        void Record(Action<float[]> onSample)
        {
            string device = S.Current != null ? S.Current.voice.micDevice : "default";
            _sampler.Begin(device, onSample, err => EndBusy("녹음 시작 실패 — " + err));
        }

        void BeginBusy()
        {
            _busy = true;
            SetButtons(false, false, false);
            var active = _calibrating ? _calibrateBtn : _enrollBtn;
            if (active != null) { active.interactable = true; SetButtonLabel(active, "취소"); }
        }

        void EndBusy(string statusText)
        {
            _busy = false; _session = null; _calibrating = false;
            _sampler.Cancel();
            SetButtonLabel(_enrollBtn, "등록"); SetButtonLabel(_calibrateBtn, "보정");
            SetStatus(statusText);
            _server.RequestAsrStatus(s =>
            {
                SpeakerStatusCache.Apply(s); _lastStatus = s;
                // 완료 문구는 남기고 버튼 상태만 갱신
                bool ready = s != null && s.speaker_ready;
                SetButtons(enroll: ready, delete: s != null && (s.speaker_enrolled || s.speaker_stale), calibrate: s != null && s.speaker_enrolled && ready);
            });
        }

        void CancelFlow()
        {
            if (!_busy) return;
            EndBusy("취소됨");
        }

        /// <summary>서버 추천 엄격도 — 즉시 저장(확인/취소와 무관) + 슬라이더 되감기.</summary>
        void ApplySuggested(float t)
        {
            t = SpeakerThresholdModel.Clamp(t);
            S.EnsureInitialized();
            S.Current.voice.speakerThreshold = t;
            if (A != S.Current) A.voice.speakerThreshold = t;
            S.Save();
            _sliderBinding?.LoadFromSource();
        }
    }

    /// <summary>VoiceTabBaker가 구운 오브젝트 이름 — 베이커(에디터 전용)와 런타임의 경로 계약.</summary>
    static class VoiceCardNames
    {
        public const string Card = "SpeakerCard";
        public const string RowTemplate = "RowTemplate";
        public const string SliderTemplate = "SliderTemplate";
    }
}
```

- [ ] **Step 3: `UiRuntimeBootstrap.Voice.cs`**

```csharp
using UnityEngine;

namespace OpenMascotAI.GUI
{
    /// <summary>UiRuntimeBootstrap의 화자 검증(내 목소리만 듣기) 배선 — 음성 탭 SpeakerCard 조립 + 일회성 녹음기(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>
        /// 카드가 없으면(VoiceTabBaker 미실행) 경고 후 계속 — 마이크·/asr 판정 자체는 카드 없이도 동작한다.
        /// 녹음기는 전용 자식 GO에 둔다: UtteranceSampler가 MicrophoneRecord를 하나 더 붙이므로 GameManager GO의
        /// 컴포넌트 탐색과 섞이지 않게 한다. WireJarvis 직후·LoadAll 직전에 부른다(슬라이더 바인딩이 그 LoadAll을 탄다).
        /// </summary>
        static void WireVoiceSpeaker(GameManager gm, GameObject host, RectTransform settingRt,
            SettingsUi.SettingsBindingInstaller bindings)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Voice") : null;
            var card = page != null ? page.Find("Viewport/Content/SpeakerCard") : null;
            if (card == null)
            {
                Debug.LogWarning("[UiBootstrap] 화자 카드 미발견(VoiceTabBaker 미실행?) — 카드 조립 생략");
                return;
            }
            var samplerGo = new GameObject("UtteranceSampler");
            samplerGo.transform.SetParent(host.transform, false);
            var sampler = samplerGo.AddComponent<AudioBridge.UtteranceSampler>();
            var ctrl = host.AddComponent<SettingsUi.VoiceTabController>();
            ctrl.Bind(page, bindings.Bindings, gm.ServerClient, sampler);
            Debug.Log("[UiBootstrap] 화자 카드 배선 완료");
        }
    }
}
```

`UiRuntimeBootstrap.cs` — `WireJarvis(gm, host, settingRt, dimmers, settingsBindings);` 바로 다음 줄에:
```csharp
            // ── 15-2) 내 목소리만 듣기 — 음성 탭 카드 + 일회성 녹음기 (WireVoiceSpeaker) ────
            WireVoiceSpeaker(gm, host, settingRt, settingsBindings);
```

- [ ] **Step 4: 컴파일·EditMode·빌드**

Run: 컴파일 → Expected error CS 0. EditMode → 기존 실패 1건만. 빌드: `Unity.exe -batchmode -quit -projectPath "CLI" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "<scratch>/build" -logFile "<scratch>/build.log"; grep -c "Build succeeded\|BuildResult: Succeeded" <scratch>/build.log`
Expected: 빌드 성공(IL2CPP). 신규 코드에 리플렉션·BCL Process 없음이라 link.xml 변경 불필요.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI && git commit -m "feat(speaker/client): 음성 탭 카드(상태·등록/삭제·엄격도·자동 보정·최근 판정)·TemplateRowFactory·부트스트랩 배선"
```

---

## 검증

### Task 17: 서버 전체·클라 전체 회귀 + 실기 스모크

- [ ] **Step 1: 서버 전체** — `cd SRV && venv/Scripts/python.exe -m pytest -q` → 전부 통과(신규 ≈ 45건).
- [ ] **Step 2: 클라 EditMode** — 기존 실패 1건(`OrtUnityEnvTest`)만. 신규 ≈ 22건 통과.
- [ ] **Step 3: 실기 스모크(사용자 협조 없이 가능한 범위)**
  1. 서버 기동(ASR 켜짐) → 관리 UI 라이브러리 탭에서 화자 모델 다운로드 확인 → 기동 로그 "필수 파일" 점검에 화자 인식 모델 ok.
  2. `curl http://127.0.0.1:3545/asr/status` → `speaker_ready: true, speaker_enrolled: false`.
  3. 클라 실행 → 설정 → 음성 탭에 "내 목소리만 듣기" 카드 표시, 상태 "미등록". 슬라이더 값 텍스트 "0.55 · 보통".
  4. 등록 클릭 → 문장 5개 읽기 → "등록 완료 — 추천 엄격도 x.xx 적용" → 상태 "등록됨". 서버 로그에 "화자 등록 완료".
  5. 설정 닫고 마이크 켜기 → 내 목소리로 말하면 응답, 유튜브 사람 목소리는 상태등 주황 점등 후 무시(서버 로그 "화자 거부 sim=…").
  6. 보정 클릭 → 문장 읽기 → 슬라이더 갱신. 삭제 클릭 → "미등록" → 아무 목소리나 통과.
  7. 모델 파일을 잠시 다른 이름으로 바꾸고 마이크 발화 → 상태등 Error, 로그 "화자 판정 오류(speaker_error)". 원복.
- [ ] **Step 4: 커밋(스모크 관찰 기록)** — 스펙 부록 B 상단에 "스모크(2026-09-xx): 1~7 OK / 관찰:" 한 줄 기록 후 `git commit -m "docs(spec): 화자 검증 실기 스모크 기록"`.

### Task 18: 실측 배터리 (완료 게이트, 사용자와 함께)

- [ ] **Step 1: 채집** — 스펙 §7의 4조건 × 20발화. 서버 로그의 `화자 거부 sim=… thr=…` 및 통과 발화의 `similarity`(클라 DebugLog 또는 서버 로그에 통과도 `화자 통과 sim=` 한 줄을 임시 추가)를 모아 `docs/superpowers/specs/2026-09-02-speaker-verification-design.md` 부록 B에 조건별 min/mean/max·통과율 표로 기록.
- [ ] **Step 2: 판정** — 내 목소리 통과 ≥95%, 타인·TV·TTS 거부 ≥95%. 미달이면 `CALIBRATE_MARGIN`·`THRESHOLD_DEFAULT`(서버 `speaker.py` + 클라 `SpeakerThresholdModel.Default` + `AppSettings` 기본값 셋 동시) 조정 후 재측정. 여전히 미달이면 `SPEAKER.MODEL_FILE`을 `wespeaker_en_voxceleb_resnet34_LM.onnx`로 바꿔(다운로드 → 재등록) 같은 배터리 반복.
- [ ] **Step 3: 확정 커밋** — 부록 B에 확정 모델·임계값·여유를 기록하고 `git commit -m "docs(spec): 부록 B — 화자 검증 실측 배터리 결과·확정값"`. 이후 `superpowers:finishing-a-development-branch`로 main 병합 검토.

---

## 자체 점검 결과(작성 시)

- 스펙 §2 흐름 → Task 6·12. §3-1 라이브러리·모델 → Task 1·2·3. §3-2 다운로드 → Task 8. §3-3 모듈 → Task 2·3. §3-4 저장 → Task 4·5(테이블로 정정). §3-5 API → Task 6·7. §4-1 → Task 9. §4-2 카드 → Task 15·16. §4-3 녹음기 → Task 13·14. §4-4 상태등·응답 → Task 10·11·12. §4-5 클라 다운로드 무변경 → 해당 없음. §5 정책 → Task 6·7·12. §6 테스트 → 각 Task. §7 배터리 → Task 18.
- 스펙 §6의 "AsrResponse 신규 필드 파싱 EditMode 테스트"는 `ServerStatus.cs`가 테스트 asmdef 밖(Assembly-CSharp)이라 Task 17 실기 스모크 3·5로 대체한다.
- 이름 일관성: `speaker_threshold`(폼)·`similarity`·`not_owner`·`speaker_error`·`bad_format`·`speaker_enrolled/stale/ready`·`suggested_threshold`가 서버(Task 6·7)와 클라(Task 11·12·16)에서 동일. `SampleSession.Accept/Retry/Progress/CurrentSentence/Samples`가 Task 13·16 동일. `TemplateRowFactory.Header/Row/Note/Slider` 시그니처 Task 16 내부 일치.

## 구현 중 변경 사항 (2026-09-02, 리뷰 반영 — 위 코드 블록보다 이 절이 우선)

서버
- `speaker.py`: `l2_normalize`가 non-finite/0 norm이면 영벡터, `similarity`가 non-finite면 0.0(닫힘). `decode_wav`는 홀수 바이트 절단 후 디코드(잘린 WAV가 계약 밖 예외로 새지 않음). `window_similarities`도 앞 10초 상한. `mean_embedding`/`build_profile` 빈 입력 `ValueError`, `is_enrolled`는 dict만. `is_ready()`는 파일 존재만(로드는 첫 임베딩).
- `speaker_store.py`: `set` → `save`(builtin 가림 방지), `threading.Lock`으로 get/save/invalidate 직렬화.
- `sql_speaker.py`: `save_speaker_profile`은 dict가 아니면 `{}`로. `db_service.browse_update` hint 조건에 `speakerProfile` 포함.
- `app.py`: `_speaker_judge`가 `speaker_threshold`를 NaN→기본값, 범위 밖→0.30~0.80 클램프(클라 초기화 실수로 게이트가 열리지 않게). 유사도 계산·창 유사도의 `(ValueError, TypeError)`(차원 불일치)도 `speaker_error`. `speaker_enroll`은 `File(default=[])`라 0개도 `count`. `DELETE` 실패는 `{"ok": false, "code": "error"}`.
- 테스트 헬퍼는 `tests/wavgen.py`(`from wavgen import make_wav`). ROW_TITLES 완전성 테스트는 `tests/manager/test_registry.py`.

클라이언트
- `RuntimeState`: 정적 이벤트 `SpeakerVerdictChanged` 대신 `int SpeakerVerdictVersion`(판정마다 ++, 카드가 Update에서 폴링) — 씬 재로드(ProgramRebooter)를 넘어 static 구독자가 살아남는 함정 회피. `ResetSpeakerSession()`을 ProgramRebooter OnReboot/OnReset에서 호출. `SpeakerStatusCache.Apply`가 `SpeakerError`도 해제.
- 유사도 센티널은 -1이 아니라 **-2**(`Server/Protocol/SpeakerVerdict.NotJudged`, `IsJudged(x) => x > -1.5f`) — 음수 코사인과 충돌 방지. `AsrResponse.similarity` 초기값도 -2.
- `SpeakerThresholdModel.Clamp`가 NaN이면 Default. `AppSettings.Normalize()`가 `voice.speakerThreshold`를 정화.
- `StatusLights.VadState`는 `Layout/VadLightRule.Decide(...)`(순수 함수, 테스트 6건)로 위임.
- `ServerClient.Media`: 화자 코루틴 3종은 `try/finally`로 콜백 1회 보장(`Finish<T>`), 삭제는 `OkResponse` 파싱, 2인자 `RequestAsr` 오버로드 제거.
- `UtteranceSampler`: 세대 토큰(`_beginToken`)·`_starting`·`_destroyed` 가드, 준비 중 재호출은 `onError` 통지, VAD 어댑터는 샘플러 수명 캐시(`Reset()` 재사용, `OnDestroy`에서만 Dispose), await 후 장치 재확인, `Configure(MicrophoneRecord)`로 메인 마이크의 VAD 파라미터 복사(부트스트랩에서 호출).
- `VoiceTabBaker`: 슬라이더 원본 행(`Etc/.../minSendInterval`)의 자식이 `minSendIntervalText/StatusText`라 앵커(x<0.5=라벨)로 판별해 `Text (TMP)`/`Value`/`Scrollbar`로 개명, 값 열 120px 확장(`WidenValueSlot`), SelfCheck에 영속 콜 잔존 검사.
- `VoiceTabController`: 카드 첫 Header 행 제거(CardHeader와 중복), 흐름 토큰 `_flow`로 늦은 응답 무시, `EndBusy` 상태 콜백 `_busy` 가드, `Bind` 직후 `IsVisible`이면 즉시 `OnVisibility(true)`, `bad_format`은 재시도 제외·`inconsistent/too_short` 재시도 문장당 2회, 등록 성공 시 최근 판정 초기화, `S.Save()` 실패 문구, `Bind` 실패 시 샘플러 GO 파괴. **설정창 닫힘은 `SettingController.SettingsClosing` 이벤트로 `ResumeVoiceIfNoWindowLeft` 이전에 `CancelFlow`** — 페이드 후 `OnDisable`에서만 취소하면 `Microphone.End`(장치 전역)가 방금 재개된 메인 마이크를 끊는다.
- 상태 문구 "등록됨"은 샘플 수·날짜 없이 "등록됨 — 등록한 목소리만 인식합니다"(응답에 해당 필드 없음, 스펙 §4-2 정정).
