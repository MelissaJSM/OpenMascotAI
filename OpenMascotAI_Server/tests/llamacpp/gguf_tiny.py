# 테스트용 작은 합성 GGUF 생성기 — tests/llamacpp/test_lora_merge.py(병합 수치)·tests/manager/test_routes_lora_merge.py(라우트)가 같이 쓴다.
# gguf-py GGUFWriter로 베이스(F16·Q8_0·Q6_K·F32 혼합)와 LoRA(F16 lora_a/lora_b 쌍)를 만든다. Q6_K는 gguf-py에 양자화가 없어
# 무작위 바이트 블록(d=1.0)으로 만든다 — 값은 유한하기만 하면 된다.
import numpy as np
from gguf import GGUFWriter, quants
from gguf.constants import GGMLQuantizationType as T

RANK = 4
ALPHA = 8.0      # adapter.lora.alpha → 유효 스케일 = scale·alpha/rank = scale·2
SHAPES = {"blk.0.attn_q.weight": (64, 32), "blk.0.ffn_up.weight": (16, 256), "token_embd.weight": (8, 16)}


def q6k_bytes(rng, rows, cols):
    """Q6_K 바이트 블록(256요소/210바이트) — 무작위 ql/qh/scales + d=1.0(f16 0x3C00)."""
    blocks = cols // 256
    raw = rng.integers(0, 256, size=(rows, blocks, 210), dtype=np.uint8)
    raw[:, :, 208] = 0x00
    raw[:, :, 209] = 0x3C
    return raw.reshape(rows, blocks * 210)


def write_base(path, rng):
    """베이스: token_embd F16 (8×16), attn_q Q8_0 (64×32), attn_k Q8_0 (64×32, LoRA 비대상), ffn_up Q6_K (16×256), output_norm F32."""
    w = GGUFWriter(str(path), "llama")
    w.add_name("tiny-base")
    w.add_uint32("llama.block_count", 1)
    w.add_file_type(7)
    w.add_array("tokenizer.ggml.tokens", ["<s>", "a", "b"])
    w.add_tensor("token_embd.weight", rng.standard_normal((8, 16)).astype(np.float16))
    w.add_tensor("blk.0.attn_q.weight", quants.quantize(rng.standard_normal((64, 32)).astype(np.float32), T.Q8_0),
                 raw_dtype=T.Q8_0)
    w.add_tensor("blk.0.attn_k.weight", quants.quantize(rng.standard_normal((64, 32)).astype(np.float32), T.Q8_0),
                 raw_dtype=T.Q8_0)
    w.add_tensor("blk.0.ffn_up.weight", q6k_bytes(rng, 16, 256), raw_dtype=T.Q6_K)
    w.add_tensor("output_norm.weight", rng.standard_normal((16,)).astype(np.float32))
    w.write_header_to_file()
    w.write_kv_data_to_file()
    w.write_tensors_to_file()
    w.close()


def write_lora(path, rng, *, targets=("blk.0.attn_q.weight", "blk.0.ffn_up.weight", "token_embd.weight"),
               arch="llama", alpha=ALPHA, dtype=np.float16, general_type="adapter"):
    """LoRA: 대상마다 lora_a (r, n_in)·lora_b (n_out, r). token_embd는 전치 방향(a (r, n_out)·b (n_in, r))으로 저장한다."""
    w = GGUFWriter(str(path), arch)
    w.add_type(general_type)
    w.add_string("adapter.type", "lora")
    w.add_float32("adapter.lora.alpha", alpha)
    for name in targets:
        n_out, n_in = SHAPES[name]
        if name == "token_embd.weight":
            a = rng.standard_normal((RANK, n_out)).astype(np.float32) * 0.1
            b = rng.standard_normal((n_in, RANK)).astype(np.float32) * 0.1
        else:
            a = rng.standard_normal((RANK, n_in)).astype(np.float32) * 0.1
            b = rng.standard_normal((n_out, RANK)).astype(np.float32) * 0.1
        w.add_tensor(f"{name}.lora_a", a.astype(dtype))
        w.add_tensor(f"{name}.lora_b", b.astype(dtype))
    w.write_header_to_file()
    w.write_kv_data_to_file()
    w.write_tensors_to_file()
    w.close()
