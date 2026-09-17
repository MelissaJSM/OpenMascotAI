# ──────────────────────────────────────────────────────────────────────────────
# Core/speech/speaker.py
# 화자 검증(내 목소리만 듣기) — 화자 임베딩 추출·비교·등록 프로필.
# 스펙: docs/superpowers/specs/2026-09-02-speaker-verification-design.md
#
# 입력은 클라 WavEncoder가 만든 16kHz 모노 16bit PCM WAV만 허용한다 — 이전 화자 검증이
# 44.1kHz 참조 vs 16kHz 입력 불일치로 무력화됐던 실패를 코드로 막는다(bad_format).
# 임베딩은 sherpa-onnx(kaldi fbank 내장, CPU)로 뽑고 L2 정규화해 코사인 = 내적이 되게 한다.
# 추출기는 첫 호출에 지연 로드하고 락으로 직렬화한다(app이 to_thread로 부른다).
# 호출처: app.py의 /speaker 라우트(등록·판정·보정)와 speaker_store.py(is_enrolled/is_stale/is_ready). 이 모듈은 DB를 모른다.
# EN: Speaker verification ("only listen to my voice") — WAV decode/trim, sherpa-onnx embeddings (lazy-loaded,
#     lock-serialized, CPU), cosine scoring against the enrolled reference set, threshold suggestion and
#     profile build/inspection. Pure numeric layer used by the /speaker routes in server/app.py and speaker_store.py.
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
THRESHOLD_DEFAULT = 0.45      # 2026-09-02 실측: 주인 짧은 발화 0.51~0.66, 타인(남성 아나운서) 0.06~0.10
CALIBRATE_MARGIN = 0.15       # 추천 임계값 = 유사도 최솟값 - 여유. 실측(2026-09-02): 낭독 탐침 0.67 vs 자연 짧은 발화 0.51~0.61 → 0.15
CONSISTENCY_MIN = 0.30        # 등록 샘플이 나머지와 이보다 덜 닮으면 inconsistent
WINDOW_SECONDS = 2.0
HOP_SECONDS = 1.0
# 추천·보정용 '탐침' 창 — 실제 짧은 발화(트림 후 1.1~1.5초, 2026-09-02 실측)를 흉내 낸다.
# 참조 집합은 2초 창(WINDOW_SECONDS) 그대로 두고, 임계값을 잡을 때만 1초 창으로 채점한다.
PROBE_WINDOW_SECONDS = 1.0
PROBE_HOP_SECONDS = 0.5
MIN_TRIMMED_SECONDS = 0.5     # 무음 트림 결과가 이보다 짧으면 과절단으로 보고 원본을 쓴다
TRIM_REL_DB = -30.0           # 최대 프레임 RMS 대비 이 이하면 무음 취급(×0.0316)
SCORE_TOP_K = 3               # 참조 집합 중 가장 닮은 몇 개를 평균낼지


class SpeakerFormatError(ValueError):
    """16kHz 모노 16bit PCM WAV가 아니다."""


class SpeakerModelError(RuntimeError):
    """모델 파일이 없거나 로드/추론에 실패했다 — 닫힘 실패(speaker_error)."""


# ── 경로·준비 ─────────────────────────────────────────────────────────────────
def model_path() -> str:
    """화자 임베딩 모델(.onnx) 절대 경로 — 설정의 LOCATION_SPEAKER/MODEL_FILE."""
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
    """샘플 배열의 길이(초) — 16kHz 기준."""
    return len(samples) / SAMPLE_RATE


def trim_silence(samples, frame_ms: int = 20, rel_db: float = TRIM_REL_DB,
                 pad_ms: int = 100) -> np.ndarray:
    """앞뒤 무음을 잘라낸다 — 20ms 프레임 RMS가 최대 프레임 대비 rel_db 미만이면 무음.

    클라 VAD는 발화 앞에 0.6초 프리롤, 뒤에 0.5초 무음을 붙인다. "유튜브 켜줄래?" 같은
    1초 발화에서는 이 무음이 오디오의 절반이라 임베딩이 목소리보다 방/마이크를 더 담게
    되고, 실측 유사도가 0.54·0.34까지 떨어졌다(2026-09-02). 잘라낸 뒤 양끝에 pad_ms를
    남겨 자음 앞머리·끝음이 사라지지 않게 한다.

    전부 무음(최대 RMS 0)이거나 결과가 MIN_TRIMMED_SECONDS보다 짧아지면(과절단) 원본 반환.
    """
    samples = np.asarray(samples, dtype=np.float32)
    frame = max(1, int(frame_ms * SAMPLE_RATE / 1000))
    n_frames = len(samples) // frame
    if n_frames < 1:
        return samples

    rms = np.sqrt(np.mean(np.square(samples[: n_frames * frame].reshape(n_frames, frame).astype(np.float64)), axis=1))
    peak = float(np.max(rms)) if rms.size else 0.0
    if not np.isfinite(peak) or peak <= 0.0:
        return samples
    loud = np.nonzero(rms >= peak * (10.0 ** (rel_db / 20.0)))[0]
    if loud.size == 0:
        return samples

    pad = int(pad_ms * SAMPLE_RATE / 1000)
    start = max(0, int(loud[0]) * frame - pad)
    end = min(len(samples), (int(loud[-1]) + 1) * frame + pad)
    trimmed = samples[start:end]
    return trimmed if len(trimmed) >= int(MIN_TRIMMED_SECONDS * SAMPLE_RATE) else samples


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
    """임베딩 목록의 대표 벡터 — 각각 L2 정규화한 뒤 평균내고 다시 정규화한다. 비어 있으면 ValueError."""
    if not embs:
        raise ValueError("샘플이 비어 있다")
    return l2_normalize(np.mean(np.stack([l2_normalize(e) for e in embs]), axis=0))


def score_against(emb, refs, top_k: int = SCORE_TOP_K) -> float:
    """참조 집합 중 가장 닮은 상위 top_k개의 평균 유사도(참조가 적으면 있는 만큼, 비면 0.0).

    참조 전체의 평균이나 평균 임베딩 하나와만 비교하면, 짧은 발화가 "가장 비슷한 억양·음량의
    등록 창"에서 얻는 점수가 나머지 참조들에 희석된다. 상위 몇 개만 보면 같은 사람의 1초 발화가
    자기 창 하나와 맞아떨어져 통과하고, 타인은 어느 참조와도 맞지 않아 여전히 낮게 남는다.
    """
    if not len(refs):
        return 0.0
    sims = sorted((similarity(emb, r) for r in refs), reverse=True)
    top = sims[: max(1, top_k)]
    return sum(top) / len(top)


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


def windowed_loo_scores(sample_waves, sample_embs, sample_window_embs,
                        top_k: int = SCORE_TOP_K, sample_probe_embs=None) -> list:
    """등록 샘플의 2초 창을 '나머지 샘플의 참조 집합'으로 채점한 값 전부(추천 임계값 근거).

    판정과 똑같은 채점(score_against)을 써야 추천 임계값이 실제 통과선과 같은 단위가 된다.
    자기 샘플의 창은 참조에서 반드시 빼야 한다 — 넣으면 자기 자신과의 유사도 1.0이 상위
    top_k를 채워 추천이 상한(0.80)에 붙고, 그 임계값은 실제 발화를 전부 거부한다.

    임베딩은 호출자가 이미 계산해 넘긴다(등록 경로에서 embed를 두 번 돌리지 않으려고).
    sample_waves는 샘플 순서·개수를 드러내는 호출부 계약 유지용이다.
    """
    probes = sample_probe_embs if sample_probe_embs is not None else sample_window_embs
    out = []
    for i in range(len(sample_waves)):
        refs = [e for j, e in enumerate(sample_embs) if j != i]
        for j, wins in enumerate(sample_window_embs):
            if j != i:
                refs.extend(wins)
        if not refs:
            continue
        # 채점 대상은 탐침 창(기본 = 참조 창과 동일). 등록 경로는 1초 탐침을 넘겨 짧은 발화의 통과선을 잡는다.
        out.extend(score_against(w, refs, top_k=top_k) for w in probes[i])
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
    """sherpa-onnx 화자 임베딩 추출기를 만든다(CPU, 스레드 1). 설정 검증 실패는 SpeakerModelError."""
    import sherpa_onnx  # 지연 임포트 — 미설치/미사용 환경에서 서버 기동을 막지 않는다
    cfg = sherpa_onnx.SpeakerEmbeddingExtractorConfig(
        model=model_path(), num_threads=1, debug=False, provider="cpu")
    if not cfg.validate():
        raise SpeakerModelError("화자 모델 설정 검증 실패: " + model_path())
    return sherpa_onnx.SpeakerEmbeddingExtractor(cfg)


def _get_extractor():
    """프로세스 전역 추출기를 돌려준다 — 첫 호출에 지연 로드. 미설치·로드 실패는 SpeakerModelError.
    _lock을 잡은 채로 불러야 한다(embed가 그렇게 한다)."""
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


def window_embeddings(samples, embed_fn=None,
                      win: float = WINDOW_SECONDS, hop: float = HOP_SECONDS) -> list:
    """2초 창·1초 간격으로 잘라 각 창의 임베딩 목록. 창보다 짧으면 통째 1개.
    입력은 MAX_EMBED_SECONDS(10초)까지만 본다 — embed()와 동일한 상한."""
    embed_fn = embed_fn or embed
    samples = np.asarray(samples, dtype=np.float32)[: int(MAX_EMBED_SECONDS * SAMPLE_RATE)]
    w, h = int(win * SAMPLE_RATE), int(hop * SAMPLE_RATE)
    if len(samples) <= w:
        return [embed_fn(samples)]
    return [embed_fn(samples[s:s + w]) for s in range(0, len(samples) - w + 1, h)]


def window_similarities(samples, ref, embed_fn=None,
                        win: float = WINDOW_SECONDS, hop: float = HOP_SECONDS) -> list:
    """window_embeddings의 각 창을 ref 하나와 비교한 유사도 목록."""
    return [similarity(e, ref)
            for e in window_embeddings(samples, embed_fn=embed_fn, win=win, hop=hop)]


def reset_for_tests():
    """테스트용 — 로드된 추출기를 버려 다음 embed()가 다시 로드하게 한다."""
    global _extractor
    _extractor = None


# ── 프로필 ────────────────────────────────────────────────────────────────────
def build_profile(sample_embs, model_file: str, ref_embs=None) -> dict:
    """등록 프로필. ref_embs는 판정에 쓸 참조 집합(전체 임베딩 + 2초 창 임베딩)이며,
    없으면 샘플 임베딩 자체를 참조로 둔다."""
    if not sample_embs:
        raise ValueError("샘플이 비어 있다")
    mean = mean_embedding(sample_embs)
    sims = [similarity(e, mean) for e in sample_embs]
    refs = sample_embs if ref_embs is None else ref_embs
    return {
        "model": model_file,
        "dim": int(mean.shape[0]),
        "created_at": time.strftime("%Y-%m-%d %H:%M:%S"),
        "embedding": [float(x) for x in mean],
        "samples": [[float(x) for x in l2_normalize(e)] for e in sample_embs],
        "refs": [[float(x) for x in l2_normalize(e)] for e in refs],
        "self_similarity": {"min": round(min(sims), 4), "mean": round(sum(sims) / len(sims), 4)},
    }


def profile_refs(profile) -> list:
    """판정에 쓸 참조 임베딩 목록. refs가 없는 구 프로필은 평균 임베딩 하나로 폴백한다
    (이전 버전으로 등록한 사용자에게 재등록을 강요하지 않는다)."""
    refs = profile.get("refs") if isinstance(profile, dict) else None
    if refs:
        return [np.asarray(r, dtype=np.float32) for r in refs]
    return [np.asarray(profile.get("embedding", []), dtype=np.float32)]


def is_enrolled(profile) -> bool:
    """등록 프로필인지 — dict이고 embedding 목록이 비어 있지 않을 때."""
    return (isinstance(profile, dict) and isinstance(profile.get("embedding"), list)
            and len(profile["embedding"]) > 0)


def is_stale(profile, model_file: str) -> bool:
    """등록은 있는데 다른 모델로 만든 것 — 재등록 필요."""
    return is_enrolled(profile) and profile.get("model") != model_file
