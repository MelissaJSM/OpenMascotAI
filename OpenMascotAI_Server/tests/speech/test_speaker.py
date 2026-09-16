# tests/ai/test_speaker.py
# Core/speech/speaker.py — 화자 검증 순수 함수·추출기 대역 커버.
import os

import numpy as np
import pytest

import Core.runtime.server_config as server_config
from Core.speech import speaker
from wavgen import make_wav


def test_speaker_config_constants():
    assert server_config.SPEAKER.LOCATION_SPEAKER.endswith(os.path.join("Lib", "Speaker"))
    assert server_config.SPEAKER.MODEL_FILE.endswith(".onnx")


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


def test_decode_wav_truncated_data_chunk_never_raises_other_exception():
    """데이터 청크가 헤더 선언보다 짧게 잘린 WAV(홀수 바이트 절단) — 정상 디코드되거나
    SpeakerFormatError여야 하며, np.frombuffer의 '홀수 바이트' ValueError 같은 다른
    예외가 새어나가면 안 된다(호출부는 SpeakerFormatError만 잡는 계약)."""
    truncated = make_wav(1.0)[:-1]
    try:
        samples = speaker.decode_wav(truncated)
        assert samples.dtype == np.float32
    except speaker.SpeakerFormatError:
        pass


def test_similarity_and_mean():
    a = np.array([1.0, 0.0, 0.0]); b = np.array([0.0, 1.0, 0.0]); c = np.array([2.0, 0.0, 0.0])
    assert speaker.similarity(a, b) == pytest.approx(0.0)
    assert speaker.similarity(a, c) == pytest.approx(1.0)      # 크기 무관(정규화)
    m = speaker.mean_embedding([a, c])
    assert np.linalg.norm(m) == pytest.approx(1.0)
    assert speaker.similarity(m, a) == pytest.approx(1.0)


def test_similarity_and_l2_normalize_fail_open_on_nan_or_zero():
    """비정상 임베딩(NaN/inf)·영벡터는 유사도 0으로 취급해 거부한다(닫힘) — 예외를
    던지거나 우연히 높은 유사도로 통과시키면 안 된다."""
    assert speaker.similarity(np.array([np.nan, 1.0, 0.0]), np.array([1.0, 0.0, 0.0])) == 0.0
    assert speaker.similarity(np.array([np.inf, 0.0, 0.0]), np.array([1.0, 0.0, 0.0])) == 0.0
    assert speaker.similarity(np.zeros(3), np.array([1.0, 0.0, 0.0])) == 0.0
    zero = speaker.l2_normalize(np.zeros(3))
    assert np.array_equal(zero, np.zeros(3, dtype=np.float32))
    nan_norm = speaker.l2_normalize(np.array([np.nan, 1.0, 0.0]))
    assert np.array_equal(nan_norm, np.zeros(3, dtype=np.float32))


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
    assert speaker.suggest_threshold([]) == 0.45
    assert speaker.suggest_threshold([0.70, 0.62, 0.65]) == pytest.approx(0.47)   # min - 0.15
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


def test_window_similarities_caps_input_at_10_seconds():
    """30초 입력도 MAX_EMBED_SECONDS(10초)만 본다 — 창 개수 = (160000-32000)/16000+1 = 9개."""
    calls = []
    def fake_embed(s):
        calls.append(len(s)); return np.array([1.0, 0.0])
    ref = np.array([1.0, 0.0])
    samples = np.zeros(16000 * 30, dtype=np.float32)
    sims = speaker.window_similarities(samples, ref, embed_fn=fake_embed)
    assert len(sims) == 9
    assert len(calls) == 9


def test_trim_silence_cuts_leading_and_trailing_silence():
    """앞뒤 1초 무음 + 가운데 1초 사인 → 발화 1초 + 양끝 0.1초 여유 = 1.2초.

    VAD가 붙이는 프리롤·후행 무음이 짧은 발화 임베딩의 절반을 차지해 유사도를 깎았다(2026-09-02 실측).
    """
    sr = speaker.SAMPLE_RATE
    tone = (np.sin(2 * np.pi * 220 * np.arange(sr) / sr) * 0.3).astype(np.float32)
    padded = np.concatenate([np.zeros(sr, np.float32), tone, np.zeros(sr, np.float32)])
    out = speaker.trim_silence(padded)
    assert speaker.duration_seconds(out) == pytest.approx(1.2, abs=0.03)
    assert float(np.abs(out).max()) == pytest.approx(float(np.abs(tone).max()), rel=1e-3)


def test_trim_silence_returns_original_when_all_silent_or_overtrimmed():
    """전부 무음이면 자를 근거가 없고, 0.5초 미만으로 깎이면 과절단이라 원본을 그대로 쓴다."""
    silent = np.zeros(16000, dtype=np.float32)
    assert np.array_equal(speaker.trim_silence(silent), silent)

    burst = np.zeros(16000, dtype=np.float32)
    burst[8000:8320] = 0.5                      # 20ms 순간 잡음뿐 → 트림하면 0.22초
    assert len(speaker.trim_silence(burst)) == 16000


def test_window_embeddings_counts_match_window_rule():
    calls = []
    def fake(s):
        calls.append(len(s)); return np.array([1.0, 0.0])
    assert len(speaker.window_embeddings(np.zeros(int(16000 * 4.5), np.float32), embed_fn=fake)) == 3
    assert len(speaker.window_embeddings(np.zeros(16000, np.float32), embed_fn=fake)) == 1
    assert len(speaker.window_embeddings(np.zeros(16000 * 30, np.float32), embed_fn=fake)) == 9
    assert calls[:3] == [32000, 32000, 32000]


def test_score_against_averages_top_k():
    """참조 집합 중 가장 닮은 상위 3개 평균 — 낭독 참조 전부의 평균을 쓰면 짧은 발화가 손해를 본다."""
    emb = np.array([1.0, 0.0])
    refs = [np.array([1.0, 0.0]), np.array([0.8, 0.6]), np.array([0.6, 0.8]),
            np.array([0.0, 1.0]), np.array([-1.0, 0.0])]
    assert speaker.score_against(emb, refs) == pytest.approx((1.0 + 0.8 + 0.6) / 3)
    assert speaker.score_against(emb, refs[:2]) == pytest.approx((1.0 + 0.8) / 2)   # 있는 만큼만
    assert speaker.score_against(emb, []) == 0.0


def test_build_profile_and_flags():
    embs = [np.array([1.0, 0.0]), np.array([0.9, 0.1])]
    p = speaker.build_profile(embs, "m.onnx")
    assert p["model"] == "m.onnx" and p["dim"] == 2
    assert len(p["embedding"]) == 2 and len(p["samples"]) == 2
    assert 0.0 < p["self_similarity"]["min"] <= p["self_similarity"]["mean"] <= 1.0
    assert speaker.is_enrolled(p) and not speaker.is_stale(p, "m.onnx")
    assert speaker.is_stale(p, "other.onnx")
    assert not speaker.is_enrolled({}) and not speaker.is_stale({}, "m.onnx")
    assert len(p["refs"]) == 2                       # ref_embs 미지정이면 samples와 동일


def test_build_profile_stores_ref_embeddings_and_profile_refs_falls_back():
    embs = [np.array([1.0, 0.0])]
    refs = [np.array([1.0, 0.0]), np.array([0.0, 2.0])]
    p = speaker.build_profile(embs, "m.onnx", ref_embs=refs)
    assert len(p["refs"]) == 2
    assert p["refs"][1] == pytest.approx([0.0, 1.0])          # 저장 시 L2 정규화
    assert len(speaker.profile_refs(p)) == 2
    old = {k: v for k, v in p.items() if k != "refs"}          # 구 프로필(refs 없음)
    fallback = speaker.profile_refs(old)
    assert len(fallback) == 1 and fallback[0] == pytest.approx(p["embedding"])


def test_mean_embedding_and_build_profile_reject_empty():
    with pytest.raises(ValueError):
        speaker.mean_embedding([])
    with pytest.raises(ValueError):
        speaker.build_profile([], "m.onnx")


def test_is_enrolled_rejects_non_dict():
    assert not speaker.is_enrolled(None)
    assert not speaker.is_enrolled([1, 2, 3])
    assert not speaker.is_enrolled("not a profile")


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


def test_windowed_loo_scores_counts_windows_per_sample():
    """추천 임계값 근거 — 샘플별 2초 창을 '나머지 샘플의 참조 집합'으로 채점한다(창 개수 = (len-2s)/1s+1)."""
    waves = [np.zeros(16000 * 4, np.float32), np.zeros(16000 * 3, np.float32)]
    embs = [np.array([1.0, 0.0]), np.array([1.0, 0.0])]
    win_embs = [[np.array([1.0, 0.0])] * 3, [np.array([1.0, 0.0])] * 2]
    scores = speaker.windowed_loo_scores(waves, embs, win_embs)
    assert len(scores) == 3 + 2          # 4초→3창, 3초→2창
    assert scores == pytest.approx([1.0] * 5)
    assert speaker.windowed_loo_scores([waves[0]], [embs[0]], [win_embs[0]]) == []


def test_windowed_loo_scores_excludes_own_windows_from_references():
    """자기 창이 참조에 들어가면 점수가 1.0으로 부풀어 추천 임계값이 실제 발화를 전부 거부하게 된다.

    샘플 0의 창은 자기 자신([1,0])과 완전히 같고 다른 샘플([0,1])과는 직교하도록 구성했으므로,
    제외가 제대로 되면 모든 점수가 0.0이어야 한다.
    """
    waves = [np.zeros(16000 * 3, np.float32), np.zeros(16000 * 3, np.float32)]
    embs = [np.array([1.0, 0.0]), np.array([0.0, 1.0])]
    win_embs = [[np.array([1.0, 0.0])] * 2, [np.array([0.0, 1.0])] * 2]
    scores = speaker.windowed_loo_scores(waves, embs, win_embs)
    assert len(scores) == 4
    assert scores == pytest.approx([0.0] * 4)


def test_windowed_loo_scores_uses_probe_windows_when_given():
    """등록 추천은 2초 참조 창이 아니라 1초 탐침 창을 채점한다(짧은 발화 통과선)."""
    a, b = np.array([1.0, 0.0]), np.array([0.0, 1.0])
    embs = [a, b]
    ref_wins = [[a], [b]]
    probes = [[a, a, a], [b, b, b]]           # 샘플당 탐침 3개
    scores = speaker.windowed_loo_scores([None, None], embs, ref_wins, sample_probe_embs=probes)
    assert len(scores) == 6                    # 참조 창(1개씩)이 아니라 탐침 개수만큼
    assert scores == pytest.approx([0.0] * 6)  # 자기 참조 제외 → 직교 샘플과 비교 → 0
