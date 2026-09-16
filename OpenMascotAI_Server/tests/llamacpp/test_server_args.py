"""server_args — llama-server 인자 조립과 mmproj/LoRA 검증 테스트."""
import pytest

from Core.LlamaCpp.server_args import build_server_args, resolve_model_files


def _base_kwargs(**overrides):
    kwargs = dict(
        model_path="D:/m/model.gguf",
        mmproj_path="D:/m/mmproj.gguf",
        host="127.0.0.1",
        port=8000,
        n_ctx=4096,
        n_gpu_layers=-1,
        split_mode="layer",
        n_threads=4,
        cache_type="f16",
        gen_params={
            "temperature": "0.8", "top_k": "40", "top_p": "0.9", "min_p": "0.05",
            "repetition_penalty": "1.05", "presence_penalty": "0.0", "frequency_penalty": "0.0",
        },
    )
    kwargs.update(overrides)
    return kwargs


def _is_value(token):
    """옵션 값 판별: '-'로 시작해도 음수(-1 등)면 값으로 취급한다."""
    if not token.startswith("-"):
        return True
    try:
        float(token)
        return True
    except ValueError:
        return False


def _pairs(args):
    """['-m', 'x', ...] → {'-m': 'x', ...} (플래그 단독 옵션은 값 None)"""
    result = {}
    i = 0
    while i < len(args):
        if i + 1 < len(args) and _is_value(args[i + 1]):
            result[args[i]] = args[i + 1]
            i += 2
        else:
            result[args[i]] = None
            i += 1
    return result


def test_basic_arg_mapping():
    args = build_server_args(**_base_kwargs())
    got = _pairs(args)
    assert got["-m"] == "D:/m/model.gguf"
    assert got["--mmproj"] == "D:/m/mmproj.gguf"
    assert got["--host"] == "127.0.0.1"
    assert got["--port"] == "8000"
    assert got["-c"] == "4096"
    assert got["-ngl"] == "-1"
    assert got["--split-mode"] == "layer"
    assert got["-t"] == "4"
    assert got["--cache-type-k"] == "f16"
    assert got["--cache-type-v"] == "f16"
    assert got["--temp"] == "0.8"
    assert got["--top-k"] == "40"
    assert got["--top-p"] == "0.9"
    assert got["--min-p"] == "0.05"
    assert got["--repeat-penalty"] == "1.05"
    assert got["--presence-penalty"] == "0.0"
    assert got["--frequency-penalty"] == "0.0"
    # 채팅 템플릿(chat_template_kwargs 지원)과 웹 UI 비활성화는 항상 켠다
    assert "--jinja" in args
    assert "--no-ui" in args


def test_flash_attn_forced_on_when_cache_quantized():
    """KV 캐시 양자화(q8_0/q4_0)는 Flash Attention이 필요하다 — -fa on 동반."""
    args = build_server_args(**_base_kwargs(cache_type="q8_0"))
    assert _pairs(args)["--cache-type-v"] == "q8_0"
    idx = args.index("-fa")
    assert args[idx + 1] == "on"


def test_no_flash_attn_flag_for_f16_cache():
    """f16이면 -fa를 강제하지 않는다 (llama-server 기본값 auto에 맡긴다)."""
    args = build_server_args(**_base_kwargs(cache_type="f16"))
    assert "-fa" not in args


def test_tensor_split_included_only_when_set():
    with_ts = build_server_args(**_base_kwargs(tensor_split="50,50"))
    without_ts = build_server_args(**_base_kwargs())
    assert _pairs(with_ts)["-ts"] == "50,50"
    assert "-ts" not in without_ts


def test_lora_scaled_included_with_scale():
    """실측: 프리빌드 b10173은 --lora-scaled <경로> <스케일>(두 argv)을 거부하고
    FNAME:SCALE 콜론 결합 형식(한 argv)만 받는다. 파서가 첫 콜론에서 잘라내므로
    호출자(Ui/server_control.py)가 콜론 없는 파일명만 넘겨야 한다.
    스케일 8.0은 rslora(r=64, alpha=64)의 유효 스케일(alpha/√r) 재현 필수값."""
    args = build_server_args(**_base_kwargs(lora_filename="x.lora.gguf"))
    idx = args.index("--lora-scaled")
    assert args[idx + 1] == "x.lora.gguf:8.0"


def test_lora_omitted_when_empty():
    args = build_server_args(**_base_kwargs())
    assert "--lora-scaled" not in args


def test_api_key_included_only_when_set():
    """API 키가 주어지면 --api-key로 전달, 없으면(빈 문자열) 인자 자체를 생략한다."""
    with_key = build_server_args(**_base_kwargs(api_key="secret123"))
    without_key = build_server_args(**_base_kwargs())
    idx = with_key.index("--api-key")
    assert with_key[idx + 1] == "secret123"
    assert "--api-key" not in without_key


def test_mtp_enabled_with_separate_file():
    """분리형(Gemma4류): --spec-type draft-mtp + --spec-draft-model <경로>.
    --spec-draft-model은 일반 단일 인자라 LoRA의 FNAME:SCALE 콜론 문제가 없다 —
    절대경로를 그대로 넘긴다."""
    args = build_server_args(**_base_kwargs(mtp_enabled=True, mtp_path="D:/m/model.mtp.gguf"))
    got = _pairs(args)
    assert got["--spec-type"] == "draft-mtp"
    assert got["--spec-draft-model"] == "D:/m/model.mtp.gguf"


def test_mtp_enabled_integrated_no_file():
    """통합형(Qwen류): 경로 없이 라디오만 켜면 --spec-type draft-mtp만 전달한다."""
    args = build_server_args(**_base_kwargs(mtp_enabled=True))
    assert _pairs(args)["--spec-type"] == "draft-mtp"
    assert "--spec-draft-model" not in args


def test_mtp_disabled_omits_flags_even_with_path():
    """라디오 끔이면 경로가 지정돼 있어도 MTP 인자를 전혀 넣지 않는다."""
    args = build_server_args(**_base_kwargs(mtp_path="D:/m/model.mtp.gguf"))
    assert "--spec-type" not in args
    assert "--spec-draft-model" not in args


def test_swa_full_flag_off_by_default():
    assert "--swa-full" not in build_server_args(**_base_kwargs())


def test_swa_full_flag_when_enabled():
    assert "--swa-full" in build_server_args(**_base_kwargs(swa_full=True))


# ──────────────────────────────────────────────────────────────────────────────
# resolve_model_files — mmproj(필수)/LoRA(선택) 확정·검증
# ──────────────────────────────────────────────────────────────────────────────

def _touch(path):
    path.write_bytes(b"x")
    return str(path)


def test_resolve_uses_explicit_mmproj(tmp_path):
    mmproj = _touch(tmp_path / "custom-mmproj.gguf")
    got_mmproj, got_lora, _ = resolve_model_files(str(tmp_path), mmproj, "", stock_mode=False)
    assert got_mmproj == mmproj
    assert got_lora == ""


def test_resolve_autodiscovers_mmproj_from_model_dir(tmp_path):
    """UI 미지정 시 모델 폴더에서 *mmproj*.gguf를 자동 탐색한다 (구 server.py 동작 이관)."""
    auto = _touch(tmp_path / "gemma-mmproj-f16.gguf")
    got_mmproj, _, _ = resolve_model_files(str(tmp_path), "", "", stock_mode=False)
    assert got_mmproj == auto


def test_resolve_raises_when_mmproj_unresolved(tmp_path):
    """mmproj는 필수: 자동 탐색까지 실패하면 기동 전에 막아야 한다."""
    with pytest.raises(ValueError):
        resolve_model_files(str(tmp_path), "", "", stock_mode=False)


def test_resolve_raises_when_explicit_mmproj_missing(tmp_path):
    with pytest.raises(ValueError):
        resolve_model_files(str(tmp_path), str(tmp_path / "no-such.gguf"), "", stock_mode=False)


def test_resolve_stock_mode_drops_lora(tmp_path):
    """순정모드면 저장된 LoRA 경로를 무시하고 베이스만 구동한다."""
    _touch(tmp_path / "mmproj.gguf")
    lora = _touch(tmp_path / "x.lora.gguf")
    _, got_lora, _ = resolve_model_files(str(tmp_path), "", lora, stock_mode=True)
    assert got_lora == ""


def test_resolve_raises_when_lora_missing(tmp_path):
    """LoRA가 지정됐는데 파일이 없으면 에러 (조용한 무시 금지)."""
    _touch(tmp_path / "mmproj.gguf")
    with pytest.raises(ValueError):
        resolve_model_files(str(tmp_path), "", str(tmp_path / "no-such.lora.gguf"), stock_mode=False)


def test_resolve_passes_existing_lora(tmp_path):
    _touch(tmp_path / "mmproj.gguf")
    lora = _touch(tmp_path / "x.lora.gguf")
    _, got_lora, _ = resolve_model_files(str(tmp_path), "", lora, stock_mode=False)
    assert got_lora == lora


def test_resolve_raises_when_mtp_missing(tmp_path):
    """MTP가 지정됐는데 파일이 없으면 에러 (조용한 무시 금지 — LoRA와 동일)."""
    _touch(tmp_path / "mmproj.gguf")
    with pytest.raises(ValueError):
        resolve_model_files(str(tmp_path), "", "", stock_mode=False,
                            mtp_path=str(tmp_path / "no-such.mtp.gguf"))


def test_resolve_passes_existing_mtp(tmp_path):
    _touch(tmp_path / "mmproj.gguf")
    mtp = _touch(tmp_path / "model.mtp.gguf")
    _, _, got_mtp = resolve_model_files(str(tmp_path), "", "", stock_mode=False, mtp_path=mtp)
    assert got_mtp == mtp


def test_resolve_stock_mode_keeps_mtp(tmp_path):
    """순정모드는 LoRA만 제외한다 — MTP는 서로 무관하므로 그대로 유지 (스펙 결정)."""
    _touch(tmp_path / "mmproj.gguf")
    mtp = _touch(tmp_path / "model.mtp.gguf")
    _, _, got_mtp = resolve_model_files(str(tmp_path), "", "", stock_mode=True, mtp_path=mtp)
    assert got_mtp == mtp


# ──────────────────────────────────────────────────────────────────────────────
# 슬롯 고정(id_slot) 계약 — 슬롯 수·슬롯별 독립 KV·총 컨텍스트
# ──────────────────────────────────────────────────────────────────────────────
from Core.LlamaCpp.server_args import LLM_N_SLOTS, llm_total_context


def test_parallel_slots_and_separate_kv_always_explicit():
    """요청별 id_slot 고정은 슬롯 수 계약에 의존하므로 -np를 항상 명시한다. KV는 슬롯별
    독립(--no-kv-unified) — unified면 다른 슬롯 요청이 끝날 때 채팅 캐시가 통째로
    사라진다(실측 2026-08-21)."""
    args = build_server_args(**_base_kwargs())
    got = _pairs(args)
    assert got["-np"] == str(LLM_N_SLOTS)
    assert LLM_N_SLOTS == 2
    assert "--no-kv-unified" in args
    assert "--kv-unified" not in args


def test_total_context_multiplies_by_slot_count():
    """슬롯별 독립 KV는 -c를 슬롯 수로 균등 분할하므로, 채팅 슬롯이 CONTEXT를 온전히
    갖도록 슬롯 수만큼 곱한다."""
    assert llm_total_context(12288) == 2 * 12288 == 24576
    assert llm_total_context(13312) == 2 * 13312 == 26624
    assert llm_total_context(4096) == 8192


def test_total_context_at_the_shipped_default():
    """기본 설정(슬롯당 13,312)에서 llama-server가 받는 -c — VRAM 추정의 기준값이다.
    실측 기울기(총 컨텍스트 1024토큰당 약 0.2GB, gemma-4 31B f16 KV)로 -np 2 → 약 25.9GB."""
    import Core.db.sql_schema as sql_schema
    assert llm_total_context(sql_schema.DEFAULT_SLOT_CONTEXT) == 26624


def test_main_gpu_flag_only_when_given():
    """--main-gpu는 호출자가 넘길 때만 붙는다 (row 분할에서 KV 캐시를 둘 장치 지정)."""
    base = _base_kwargs(split_mode="row")
    args = build_server_args(**base, main_gpu=0)
    assert args[args.index("--split-mode") + 1] == "row"
    assert args[args.index("--main-gpu") + 1] == "0"
    assert "--main-gpu" not in build_server_args(**base)
