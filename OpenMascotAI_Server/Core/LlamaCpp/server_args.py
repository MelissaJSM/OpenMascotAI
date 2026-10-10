# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/server_args.py
# llama-server argv 조립(build_server_args)과 기동 전 모델 파일 확정(resolve_model_files), 슬롯 수 계약(LLM_N_SLOTS).
# 호출처: manager/supervisor_launch.py(LLM 기동)·manager/concept_gen.py(컨셉 생성용 임시 서버).
# hardware/vram_estimate는 LLM_N_SLOTS·llm_total_context로 같은 -c 규칙을 재현한다.
# EN: Assembles the llama-server command line and validates the model/mmproj/LoRA/MTP files before launch.
#     Owns the slot-count contract (LLM_N_SLOTS, --no-kv-unified, -c = slots × CONTEXT). Called from the
#     manager's LLM launcher and concept generator; vram_estimate reuses the -c rule.
# ──────────────────────────────────────────────────────────────────────────────
"""llama-server 기동 인자 조립과 모델 파일(mmproj/LoRA/MTP) 확정·검증 — 순수 함수."""
import os
from typing import Any, Dict, List, Tuple

from Core.LlamaCpp.mmproj import find_mmproj_file
from Core.runtime.ui_text import ui_text

# llama-server 슬롯 수 — Core/llm/payload의 SLOT_*(요청 종류별 id_slot) 계약의 상한.
# 슬롯 0 = 채팅 단독, 슬롯 1 = 관찰·요약·알림 공유.
# 실측(2026-08-21, gemma-4 31B): kv_unified(자동 기본)에서는 다른 슬롯의 요청(텍스트든
# 이미지든)이 끝나면 채팅 슬롯의 KV 캐시가 통째로 사라져(cache_n=0) 슬롯 고정이
# 무의미했다. --no-kv-unified(슬롯별 독립 KV)에서만 보존된다. 슬롯별 컨텍스트는
# -c를 슬롯 수로 균등 분할하므로 -c = LLM_N_SLOTS × CONTEXT로 넘긴다(llm_total_context).
# 실측(gemma-4 31B, f16 KV): -np 2 -c 2×10240 → VRAM 24.7GB(unified 14336의 25.4GB보다 낮음),
# -np 4 -c 4×10240 → 28.7GB. 두 점의 기울기 = 총 컨텍스트 1024토큰당 약 0.2GB.
# CONTEXT 기본값이 12288로 오른 뒤(2026-08-27) 추정: -np 2 → 약 25.5GB, -np 4 → 약 30.3GB.
# 13312로 오른 뒤(2026-09-11) 추정: -np 2 → 약 25.9GB, -np 4 → 약 31.1GB.
LLM_N_SLOTS = 2

# 런타임 LoRA 스케일(--lora-scaled FNAME:SCALE) — rslora(r=64, alpha=64) 학습의 유효 스케일(alpha/√r) 재현값.
# lora_merge(텐서 병렬용 합친 모델)도 같은 값으로 가중치에 더한다 — 두 경로의 결과가 같아야 한다.
LORA_SCALE = 8.0


def llm_total_context(context: int) -> int:
    """llama-server에 넘길 -c: 슬롯별 독립 KV(--no-kv-unified)라 -c가 슬롯 수로 균등
    분할되므로, 채팅 슬롯이 UI 컨텍스트(CONTEXT)를 온전히 갖도록 슬롯 수만큼 곱한다.

    UI의 CONTEXT·히스토리 예산·max_tokens 계산은 그대로 두고 서버 쪽 버퍼만 키운다."""
    return LLM_N_SLOTS * int(context)


def build_server_args(
    *,
    model_path: str,
    mmproj_path: str,
    host: str,
    port: int,
    n_ctx: int,
    n_gpu_layers: int,
    split_mode: str,
    n_threads: int,
    cache_type: str,
    gen_params: Dict[str, Any],
    tensor_split: str = "",
    lora_filename: str = "",
    lora_scale: float = LORA_SCALE,
    mtp_enabled: bool = False,
    mtp_path: str = "",
    swa_full: bool = False,
    api_key: str = "",
) -> List[str]:
    """llama-server CLI 인자 리스트를 조립한다.

    lora_scale=8.0은 rslora(r=64, alpha=64) 학습의 유효 스케일(alpha/√r) 재현 필수값.

    lora_filename은 콜론이 섞이지 않은 파일명(또는 상대경로)이어야 한다 — 실측 결과
    프리빌드 llama-server(b10173)는 `--lora-scaled <경로> <스케일>`처럼 두 argv로 나눠
    받는 형식을 거부하고 `FNAME:SCALE` 콜론 결합 형식만 받으며, 파서가 **첫 번째
    콜론**에서 잘라내므로 Windows 절대경로(`C:\\...`)를 그대로 넣으면 드라이브 문자에서
    깨진다. 호출자가 LoRA 파일이 있는 폴더로 작업 디렉터리를 옮기고 파일명만 넘겨야 한다.

    mtp_enabled=True면 --spec-type draft-mtp를 전달한다. mtp_path가 있으면(분리형,
    Gemma4류) --spec-draft-model로 함께 전달하고, 없으면(통합형, Qwen류) 타입만 켠다.
    --spec-draft-model은 일반 단일 인자라 --lora-scaled의 콜론 결합 문제가 없다.
    mtp_enabled=False면 mtp_path가 있어도 무시한다.

    swa_full=True면 --swa-full(SWA 레이어 KV 전체 보존) — 요청당 프리필 고정비 -0.8s·SWA 되감기 재계산 제거,
    VRAM은 컨텍스트에 비례해 크게 증가(실측 20480 ctx +11.1GB; 포화되면 생성 속도 1/4로 붕괴). 기본 False.

    -np/--no-kv-unified는 항상 명시한다 — 요청별 id_slot 고정(Core/llm/payload) 계약.
    n_ctx는 호출자가 llm_total_context(CONTEXT)로 슬롯 수만큼 곱해 넘긴다.

    split_mode는 "layer" 또는 "tensor"(텐서 병렬, 호출자가 CUDA + 2장 이상일 때만 넘긴다 — gpu_config.effective_split_mode).
    옛 row 분할이 쓰던 --main-gpu는 더 붙이지 않는다(2026-10-10 — row는 b10903 CUDA 빌드에서 즉사해 tensor로 대체).
    """
    args = [
        "-m", model_path,
        "--mmproj", mmproj_path,
        "--host", host,
        "--port", str(port),
        "-c", str(n_ctx),
        "-ngl", str(n_gpu_layers),
        "--split-mode", split_mode,
        "-t", str(n_threads),
        "--cache-type-k", cache_type,
        "--cache-type-v", cache_type,
        "--temp", str(gen_params["temperature"]),
        "--top-k", str(gen_params["top_k"]),
        "--top-p", str(gen_params["top_p"]),
        "--min-p", str(gen_params["min_p"]),
        "--repeat-penalty", str(gen_params["repetition_penalty"]),
        "--presence-penalty", str(gen_params["presence_penalty"]),
        "--frequency-penalty", str(gen_params["frequency_penalty"]),
        "--jinja",      # 모델 채팅 템플릿 + chat_template_kwargs(think 제어) 지원에 필수
        "--no-ui",      # 내장 웹 UI 비활성화 (API 전용; --no-webui는 b10173에서 deprecated)
        "-np", str(LLM_N_SLOTS),   # 요청별 id_slot 고정 계약 (Core/llm/payload.SLOT_*)
        "--no-kv-unified",         # 슬롯별 독립 KV — unified면 다른 슬롯 요청이 캐시를 지운다(실측)
    ]
    if cache_type != "f16":
        # KV 캐시 양자화(V 캐시)는 Flash Attention이 켜져 있어야 동작한다
        args.extend(["-fa", "on"])
    if tensor_split:
        args.extend(["-ts", tensor_split])
    if lora_filename:
        args.extend(["--lora-scaled", f"{lora_filename}:{lora_scale}"])
    if mtp_enabled:
        args.extend(["--spec-type", "draft-mtp"])
        if mtp_path:
            args.extend(["--spec-draft-model", mtp_path])
    if swa_full:
        args.append("--swa-full")
    if api_key:
        # 로컬 브라우저의 악성 페이지가 localhost LLM에 무단 접근하는 것을 막는다.
        # /health는 llama-server가 인증 예외로 두므로 상태 체크는 키 없이 동작한다.
        args.extend(["--api-key", api_key])
    return args


def resolve_model_files(
    model_dir: str, mmproj_override: str, lora_path: str, stock_mode: bool,
    mtp_path: str = "",
) -> Tuple[str, str, str]:
    """mmproj(필수)와 LoRA/MTP(선택) 경로를 기동 전에 확정·검증한다.

    - mmproj: UI 지정값 우선, 없으면 모델 폴더에서 자동 탐색. 최종 미확보면 ValueError.
    - LoRA: 순정모드면 무시(빈 문자열). 지정됐는데 파일이 없으면 ValueError.
    - MTP: 지정됐는데 파일이 없으면 ValueError. 순정모드와 무관하게 유지된다
      (순정모드는 LoRA만 제외한다 — 스펙 2026-08-03).

    Returns:
        (mmproj_path, lora_path, mtp_path) — lora/mtp는 미사용 시 빈 문자열.
    """
    mmproj = str(mmproj_override or "").strip() or (find_mmproj_file(model_dir) or "")
    if not mmproj or not os.path.isfile(mmproj):
        raise ValueError(ui_text(
            "mmproj GGUF를 찾을 수 없습니다 (필수): {0} — 모델 폴더에 mmproj GGUF를 두거나 경로를 지정하세요.",
            mmproj or model_dir))
    mtp = str(mtp_path or "").strip()
    if mtp and not os.path.isfile(mtp):
        raise ValueError(ui_text("MTP GGUF 파일이 존재하지 않습니다: {0}", mtp))
    if stock_mode:
        return mmproj, "", mtp
    lora = str(lora_path or "").strip()
    if lora and not os.path.isfile(lora):
        raise ValueError(ui_text("LoRA 파일이 존재하지 않습니다: {0}", lora))
    return mmproj, lora, mtp
