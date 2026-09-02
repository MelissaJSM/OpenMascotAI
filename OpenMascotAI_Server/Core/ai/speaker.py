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
    """WAV 바이트 → float32[-1,1]. 16kHz 모노 16bit가 아니면 SpeakerFormatError.

    데이터 청크가 헤더 선언보다 짧게 잘려 온 경우(전송 중 끊김 등)도 여기서 걸러야
    한다 — np.frombuffer가 홀수 바이트에 ValueError를 던지는데, 그게 새어나가면
    호출부가 SpeakerFormatError만 잡는 계약이 깨진다.
    """
    try:
        with wave.open(io.BytesIO(wav_bytes), "rb") as w:
            ch, width, rate = w.getnchannels(), w.getsampwidth(), w.getframerate()
            if ch != 1 or width != 2 or rate != SAMPLE_RATE:
                raise SpeakerFormatError(
                    f"16kHz 모노 16bit만 허용 (받은 값: {rate}Hz {ch}ch {width * 8}bit)")
            raw = w.readframes(w.getnframes())
    except SpeakerFormatError:
        raise
    except (wave.Error, EOFError) as e:
        raise SpeakerFormatError(f"WAV 파싱 실패: {e}") from e
    raw = raw[: len(raw) - (len(raw) % 2)]  # 잘린 데이터 청크 → 짝수 바이트로 절단
    return np.frombuffer(raw, dtype="<i2").astype(np.float32) / 32768.0


def duration_seconds(samples) -> float:
    return len(samples) / SAMPLE_RATE


# ── 벡터 산술 ─────────────────────────────────────────────────────────────────
def l2_normalize(v) -> np.ndarray:
    """L2 정규화. 영벡터·NaN/inf가 섞인 벡터는 정규화가 무의미하므로 영벡터로
    fail-open한다 — 그래야 similarity()가 이런 임베딩을 0으로 취급해 닫힌다."""
    v = np.asarray(v, dtype=np.float32)
    n = float(np.linalg.norm(v))
    if not np.isfinite(n) or n <= 0:
        return np.zeros_like(v)
    return v / n


def similarity(a, b) -> float:
    """코사인 유사도. NaN/inf가 섞여 결과가 finite가 아니면 0.0(닫힘)."""
    s = float(np.dot(l2_normalize(a), l2_normalize(b)))
    return s if np.isfinite(s) else 0.0


def mean_embedding(embs) -> np.ndarray:
    if not embs:
        raise ValueError("샘플이 비어 있다")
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


def windowed_loo_similarities(sample_waves, embs, embed_fn=None,
                              win: float = WINDOW_SECONDS, hop: float = HOP_SECONDS) -> list:
    """등록 샘플을 실제 발화처럼 2초 창으로 잘라 '나머지 샘플 평균'과 비교한 유사도 전부.

    긴 낭독 임베딩끼리 비교한 loo_similarities는 0.85~0.9로 높게 나오지만, 실사용 발화는
    1~2초라 같은 사람도 0.5~0.6대다(2026-09-02 실측). 추천 임계값은 이 창 단위 분포에서 잡아야
    실제 발화가 통과한다.
    """
    embed_fn = embed_fn or embed
    out = []
    for i, wave_i in enumerate(sample_waves):
        rest = [o for j, o in enumerate(embs) if j != i]
        if not rest:
            continue
        ref = mean_embedding(rest)
        out.extend(window_similarities(wave_i, ref, embed_fn=embed_fn, win=win, hop=hop))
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
    # 로드 실패 sticky 플래그를 두지 않는다 — 미설치는 is_ready()가 싸게 거르고,
    # 라이브러리 탭에서 받은 뒤 재시작 없이 쓰이게 하려는 의도.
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
    """2초 창·1초 간격으로 잘라 ref와의 유사도 목록. 창보다 짧으면 통째 1개.
    입력은 MAX_EMBED_SECONDS(10초)까지만 본다 — embed()와 동일한 상한."""
    embed_fn = embed_fn or embed
    samples = np.asarray(samples, dtype=np.float32)[: int(MAX_EMBED_SECONDS * SAMPLE_RATE)]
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
    if not sample_embs:
        raise ValueError("샘플이 비어 있다")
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
    return (isinstance(profile, dict) and isinstance(profile.get("embedding"), list)
            and len(profile["embedding"]) > 0)


def is_stale(profile, model_file: str) -> bool:
    """등록은 있는데 다른 모델로 만든 것 — 재등록 필요."""
    return is_enrolled(profile) and profile.get("model") != model_file
