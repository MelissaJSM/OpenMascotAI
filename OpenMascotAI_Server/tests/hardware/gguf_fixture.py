# ──────────────────────────────────────────────────────────────────────────────
# tests/hardware/gguf_fixture.py
# 합성 GGUF 헬퍼(헤더+KV 메타데이터만; 텐서 0개). 테스트 모듈이 아니라 공용 유틸 —
# tests/hardware/test_vram_estimate.py와 tests/manager/test_routes_vram.py가 함께 쓴다.
# ──────────────────────────────────────────────────────────────────────────────
import struct

_T_UINT32, _T_FLOAT32, _T_BOOL, _T_STRING, _T_ARRAY, _T_UINT64 = 4, 6, 7, 8, 9, 10
_ARR_FMT = {_T_UINT32: "<I", _T_BOOL: "<?"}


def _s(text: str) -> bytes:
    b = text.encode("utf-8")
    return struct.pack("<Q", len(b)) + b


def _kv(key: str, vtype: int, value) -> bytes:
    out = _s(key) + struct.pack("<I", vtype)
    if vtype == _T_UINT32:
        out += struct.pack("<I", value)
    elif vtype == _T_FLOAT32:
        out += struct.pack("<f", value)
    elif vtype == _T_STRING:
        out += _s(value)
    elif vtype == _T_ARRAY:          # value = (elem_type, [values]) — uint32·bool·string 배열 지원
        et, vals = value
        out += struct.pack("<IQ", et, len(vals))
        out += b"".join(_s(v) if et == _T_STRING else struct.pack(_ARR_FMT[et], v) for v in vals)
    return out


def write_gguf(path, meta: dict, version: int = 3, magic: bytes = b"GGUF", pad_bytes: int = 0):
    """meta: {key: (vtype, value)} — 순서대로 쓴다. pad_bytes만큼 뒤에 0을 붙여 파일 크기를 흉내 낸다."""
    body = magic + struct.pack("<I", version) + struct.pack("<QQ", 0, len(meta))
    for k, (t, v) in meta.items():
        body += _kv(k, t, v)
    with open(path, "wb") as f:
        f.write(body + b"\0" * pad_bytes)
    return str(path)


def _meta(arch="llama", layers=32, heads=32, kv_heads=8, key_len=128, val_len=128, emb=4096, extra=None):
    m = {
        "general.architecture": (_T_STRING, arch),
        f"{arch}.block_count": (_T_UINT32, layers),
        f"{arch}.attention.head_count": (_T_UINT32, heads),
        f"{arch}.attention.head_count_kv": (_T_UINT32, kv_heads),
        f"{arch}.attention.key_length": (_T_UINT32, key_len),
        f"{arch}.attention.value_length": (_T_UINT32, val_len),
        f"{arch}.embedding_length": (_T_UINT32, emb),
    }
    m.update(extra or {})
    return m
