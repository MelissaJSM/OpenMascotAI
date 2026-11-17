# Core/LlamaCpp/lora_merge.py 커버 — 작은 합성 GGUF(베이스·LoRA)로 병합 수치·바이트 복사·메타 표식·상태 판정·취소를 본다.
# 스펙 docs/superpowers/specs/2026-10-10-lora-merge-design.md §3.
import os

import numpy as np
import pytest

gguf = pytest.importorskip("gguf")
from gguf import GGUFReader, GGUFWriter, quants  # noqa: E402
from gguf.constants import GGMLQuantizationType as T  # noqa: E402

from Core.LlamaCpp import lora_merge  # noqa: E402
from Core.LlamaCpp.lora_merge import LoraMergeError, merge, merge_state, merged_path, plan_merge  # noqa: E402
from .gguf_tiny import ALPHA, RANK as R, write_base as _write_base, write_lora as _write_lora  # noqa: E402


def _dequant(t):
    """리더 텐서를 float32 요소 배열로."""
    name = t.tensor_type.name
    if name == "F32":
        return np.asarray(t.data, dtype=np.float32)
    if name == "F16":
        return np.asarray(t.data).astype(np.float32)
    return quants.dequantize(t.data, t.tensor_type)


def _tensors(path):
    r = GGUFReader(str(path))
    return r, {t.name: t for t in r.tensors}


@pytest.fixture
def files(tmp_path):
    rng = np.random.default_rng(7)
    base = tmp_path / "models" / "tiny" / "tiny-Q8_0.gguf"
    base.parent.mkdir(parents=True)
    _write_base(base, rng)
    lora = base.parent / "lucia-tiny.lora.gguf"
    _write_lora(lora, rng)
    return base, lora


def _expected_delta(lora_t, name, base_shape, scale_eff):
    """LoRA 리더에서 s·B·A(필요하면 전치)."""
    a = np.asarray(lora_t[f"{name}.lora_a"].data).astype(np.float32)
    b = np.asarray(lora_t[f"{name}.lora_b"].data).astype(np.float32)
    d = b @ a
    if d.shape != base_shape:
        d = d.T
    return scale_eff * d


# ── 경로·계획 ──────────────────────────────────────────────────────────────────

def test_merged_path_lives_in_merged_subfolder_of_the_model(files):
    base, lora = files
    out = merged_path(str(base), str(lora))
    assert os.path.dirname(out) == os.path.join(os.path.dirname(str(base)), "merged")
    assert os.path.basename(out) == "tiny-Q8_0+lucia-tiny.lora.merged.gguf"


def test_plan_lists_targets_rank_alpha_and_size(files):
    base, lora = files
    plan = plan_merge(str(base), str(lora), 8.0)
    assert set(plan.targets) == {"blk.0.attn_q.weight", "blk.0.ffn_up.weight", "token_embd.weight"}
    assert plan.rank == R and plan.alpha == ALPHA and plan.scale_eff == pytest.approx(16.0)
    assert plan.n_tensors == 5
    # ffn_up(Q6_K)은 Q8_0으로 올라간다(gguf-py에 K-양자 양자화가 없다) — 16×256 요소 → 16 블록×34바이트 = 4352B
    assert plan.upgraded == 1
    assert plan.out_bytes > os.path.getsize(base) - 4000


@pytest.mark.parametrize("kw,code", [
    ({"general_type": "model"}, "not_adapter"),
    ({"arch": "qwen2"}, "arch_mismatch"),
])
def test_plan_rejects_wrong_adapter(files, tmp_path, kw, code):
    base, _ = files
    bad = tmp_path / "bad.lora.gguf"
    _write_lora(bad, np.random.default_rng(1), **kw)
    with pytest.raises(LoraMergeError) as e:
        plan_merge(str(base), str(bad), 8.0)
    assert e.value.code == code


def test_plan_rejects_target_missing_in_base(files, tmp_path):
    base, _ = files
    bad = tmp_path / "bad2.lora.gguf"
    w = GGUFWriter(str(bad), "llama")
    w.add_type("adapter")
    w.add_string("adapter.type", "lora")
    w.add_float32("adapter.lora.alpha", ALPHA)
    w.add_tensor("blk.9.attn_q.weight.lora_a", np.zeros((R, 32), np.float16))
    w.add_tensor("blk.9.attn_q.weight.lora_b", np.zeros((64, R), np.float16))
    w.write_header_to_file()
    w.write_kv_data_to_file()
    w.write_tensors_to_file()
    w.close()
    with pytest.raises(LoraMergeError) as e:
        plan_merge(str(base), str(bad), 8.0)
    assert e.value.code == "target_missing"


# ── 병합 수치·복사·표식 ───────────────────────────────────────────────────────

def test_merge_adds_scaled_delta_and_copies_the_rest(files):
    base, lora = files
    progress = []
    result = merge(str(base), str(lora), scale=8.0,
                   progress=lambda done, total, i, n, name: progress.append((done, total, i, n, name)))
    assert result.path == merged_path(str(base), str(lora)) and os.path.isfile(result.path)
    assert not os.path.exists(result.path + ".part")
    assert result.targets == 3 and result.upgraded == 1

    _, base_t = _tensors(base)
    _, lora_t = _tensors(lora)
    merged_r, out_t = _tensors(result.path)
    assert [t.name for t in merged_r.tensors] == list(base_t)        # 순서·개수 보존

    # 대상: 베이스 + s·B·A (Q8_0 되묶기 오차 이내), 타입 규칙(Q8_0 유지·Q6_K→Q8_0·F16 유지)
    assert out_t["blk.0.attn_q.weight"].tensor_type == T.Q8_0
    assert out_t["blk.0.ffn_up.weight"].tensor_type == T.Q8_0
    assert out_t["token_embd.weight"].tensor_type == T.F16
    for name in ("blk.0.attn_q.weight", "blk.0.ffn_up.weight", "token_embd.weight"):
        want = _dequant(base_t[name]) + _expected_delta(lora_t, name, _dequant(base_t[name]).shape, 16.0)
        got = _dequant(out_t[name])
        tol = 0.06 * float(np.abs(want).max()) if out_t[name].tensor_type == T.Q8_0 else 2e-3 * float(np.abs(want).max())
        assert got.shape == want.shape
        assert np.abs(got - want).max() <= tol, name

    # 비대상: 바이트 그대로
    for name in ("blk.0.attn_k.weight", "output_norm.weight"):
        assert out_t[name].tensor_type == base_t[name].tensor_type
        assert bytes(np.asarray(out_t[name].data).tobytes()) == bytes(np.asarray(base_t[name].data).tobytes())

    # 메타: 베이스 KV 복사 + 표식
    fields = merged_r.fields
    assert fields["general.name"].contents() == "tiny-base"
    assert fields["tokenizer.ggml.tokens"].contents() == ["<s>", "a", "b"]
    assert fields["openmascotai.merge.base_name"].contents() == "tiny-Q8_0.gguf"
    assert fields["openmascotai.merge.lora_name"].contents() == "lucia-tiny.lora.gguf"
    assert fields["openmascotai.merge.base_size"].contents() == os.path.getsize(base)
    assert fields["openmascotai.merge.scale"].contents() == pytest.approx(8.0)
    assert fields["openmascotai.merge.targets"].contents() == 3

    # 진행 보고: 마지막은 done == total, 텐서 수만큼
    assert len(progress) == 5 and progress[-1][0] == progress[-1][1] and progress[-1][3] == 5


def test_merge_state_missing_ok_stale_broken(files, tmp_path):
    base, lora = files
    assert merge_state(str(base), str(lora), 8.0).status == "missing"
    merge(str(base), str(lora), scale=8.0)
    st = merge_state(str(base), str(lora), 8.0)
    assert st.status == "ok" and st.size_bytes > 0 and st.info.lora_name == "lucia-tiny.lora.gguf"
    # 다른 scale → stale
    assert merge_state(str(base), str(lora), 4.0).status == "stale"
    # LoRA 파일이 바뀌면(크기 다름) stale
    with open(lora, "ab") as f:
        f.write(b"\0" * 64)
    assert merge_state(str(base), str(lora), 8.0).status == "stale"
    # 표식 없는 GGUF(그냥 모델)가 그 자리에 있으면 broken
    out = merged_path(str(base), str(lora))
    os.remove(out)
    import shutil
    shutil.copyfile(base, out)
    assert merge_state(str(base), str(lora), 8.0).status == "broken"
    # 못 읽는 파일도 broken
    with open(out, "wb") as f:
        f.write(b"not a gguf")
    assert merge_state(str(base), str(lora), 8.0).status == "broken"


def test_merge_cancel_leaves_no_file(files):
    base, lora = files
    calls = {"n": 0}

    def cancelled():
        calls["n"] += 1
        return calls["n"] >= 3        # 세 번째 텐서 경계에서 취소

    with pytest.raises(InterruptedError):
        merge(str(base), str(lora), scale=8.0, cancelled=cancelled)
    out = merged_path(str(base), str(lora))
    assert not os.path.exists(out) and not os.path.exists(out + ".part")


def test_merge_refuses_when_disk_is_short(files, monkeypatch):
    base, lora = files
    monkeypatch.setattr(lora_merge, "_free_bytes", lambda path: 10)
    with pytest.raises(LoraMergeError) as e:
        merge(str(base), str(lora), scale=8.0)
    assert e.value.code == "disk_full"
    assert not os.path.exists(merged_path(str(base), str(lora)) + ".part")


def test_merge_overwrites_a_stale_merged_file(files):
    base, lora = files
    merge(str(base), str(lora), scale=8.0)
    first = os.path.getsize(merged_path(str(base), str(lora)))
    result = merge(str(base), str(lora), scale=8.0)
    assert os.path.getsize(result.path) == first
    assert merge_state(str(base), str(lora), 8.0).status == "ok"


# ── 같은 이름·크기로 바뀐 파일, 쓰는 중인 합친 모델 (점검 2026-11-17 S-16) ──────────────

def test_merge_state_is_stale_when_the_lora_changes_with_the_same_name_and_size(files):
    """같은 이름으로 다시 학습한 LoRA는 모양이 같아 파일 크기도 그대로다 — 이름·크기만 보면 옛 LoRA로 만든 합친 모델이 '맞음'이
    된다. 내용 표본 표식으로 가려 stale로 본다. 다시 만들면 ok."""
    base, lora = files
    merge(str(base), str(lora), scale=8.0)
    size = os.path.getsize(lora)
    _write_lora(lora, np.random.default_rng(99))               # 다른 가중치, 같은 이름·모양
    assert os.path.getsize(lora) == size
    assert merge_state(str(base), str(lora), 8.0).status == "stale"
    merge(str(base), str(lora), scale=8.0)
    st = merge_state(str(base), str(lora), 8.0)
    assert st.status == "ok" and len(st.info.lora_sample) == 64 and len(st.info.base_sample) == 64


def test_merge_state_is_stale_when_the_base_changes_with_the_same_name_and_size(files):
    base, lora = files
    merge(str(base), str(lora), scale=8.0)
    size = os.path.getsize(base)
    _write_base(base, np.random.default_rng(123))
    assert os.path.getsize(base) == size
    assert merge_state(str(base), str(lora), 8.0).status == "stale"


def test_merged_file_made_before_the_content_marks_is_still_ok(files, monkeypatch):
    """내용 표본 표식이 없던 때 만든 합친 파일은 예전처럼 이름·크기·scale만으로 판정한다(멀쩡한 파일을 다시 만들게 하지 않는다)."""
    base, lora = files
    real = lora_merge._add_marks

    def old_marks(writer, plan):
        real(writer, plan)
        for key in ("base_sample", "lora_sample"):
            writer.kv_data[0].pop(lora_merge.MARK + key)
    monkeypatch.setattr(lora_merge, "_add_marks", old_marks)
    merge(str(base), str(lora), scale=8.0)
    st = merge_state(str(base), str(lora), 8.0)
    assert st.status == "ok" and st.info.lora_sample == "" and st.info.base_sample == ""


def test_content_sample_reads_only_four_chunks_of_a_big_file(tmp_path, monkeypatch):
    """큰 파일은 앞·1/3·2/3·끝 조각만 읽는다 — 조각 안이 바뀌면 달라지고, 크기가 달라져도 달라진다."""
    monkeypatch.setattr(lora_merge, "_SAMPLE_CHUNK", 16)
    path = tmp_path / "big.bin"
    data = bytearray(os.urandom(1000))
    path.write_bytes(bytes(data))
    first = lora_merge._content_sample(str(path))
    assert first == lora_merge._content_sample(str(path))
    data[990] ^= 0xFF                                           # 끝 조각
    path.write_bytes(bytes(data))
    assert lora_merge._content_sample(str(path)) != first
    data[990] ^= 0xFF
    data[500] ^= 0xFF                                           # 조각 밖(표본이라 못 본다 — 가중치가 바뀌면 조각도 바뀐다)
    path.write_bytes(bytes(data))
    assert lora_merge._content_sample(str(path)) == first
    path.write_bytes(bytes(data) + b"\0")
    assert lora_merge._content_sample(str(path)) != first


def test_remerge_fails_at_once_when_the_merged_file_is_in_use(files, monkeypatch):
    """서버가 쓰는 중인 합친 모델을 [다시 만들기] 하면 몇 분 합친 뒤 끝의 교체에서 실패했다 — 시작할 때 바로 알린다(텐서를 하나도
    쓰지 않고, 쓰던 파일은 그대로)."""
    base, lora = files
    merge(str(base), str(lora), scale=8.0)
    out = merged_path(str(base), str(lora))
    before = os.path.getsize(out)
    real_rename = os.rename

    def held(src, dst):
        if os.path.abspath(src) == os.path.abspath(out):
            raise PermissionError(13, "The process cannot access the file because it is being used by another process")
        return real_rename(src, dst)
    monkeypatch.setattr(lora_merge.os, "rename", held)
    seen = []
    with pytest.raises(LoraMergeError) as e:
        merge(str(base), str(lora), scale=8.0, progress=lambda *a: seen.append(a))
    assert e.value.code == "in_use" and "[중지]" in e.value.detail
    assert seen == [] and os.path.getsize(out) == before and not os.path.exists(out + ".part")


@pytest.mark.skipif(os.name != "nt", reason="열린 파일을 못 바꾸는 것은 Windows뿐이다")
def test_remerge_detects_a_really_open_merged_file_on_windows(files):
    base, lora = files
    merge(str(base), str(lora), scale=8.0)
    out = merged_path(str(base), str(lora))
    with open(out, "rb"):                                       # 서버가 열어 둔 것처럼
        with pytest.raises(LoraMergeError) as e:
            merge(str(base), str(lora), scale=8.0)
    assert e.value.code == "in_use"
    assert merge(str(base), str(lora), scale=8.0).path == out   # 닫히면 다시 만들 수 있다


def test_replace_refused_at_the_end_is_reported_as_in_use(files, monkeypatch):
    """합치는 동안 서버가 옛 합친 모델을 열면 끝의 교체가 막힌다 — 원문(PermissionError) 대신 까닭과 할 일로 알리고 .part를 치운다."""
    base, lora = files
    merge(str(base), str(lora), scale=8.0)
    out = merged_path(str(base), str(lora))

    def refuse(src, dst):
        raise PermissionError(13, "Access is denied")
    monkeypatch.setattr(lora_merge.os, "replace", refuse)
    with pytest.raises(LoraMergeError) as e:
        merge(str(base), str(lora), scale=8.0)
    assert e.value.code == "in_use" and os.path.isfile(out) and not os.path.exists(out + ".part")
