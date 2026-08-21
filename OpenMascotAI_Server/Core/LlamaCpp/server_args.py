"""llama-server 기동 인자 조립과 모델 파일(mmproj/LoRA/MTP) 확정·검증 — 순수 함수."""
import os
from typing import Any, Dict, List, Tuple

from Core.LlamaCpp.mmproj import find_mmproj_file

# llama-server 슬롯 수 — Core/llm_handler의 SLOT_*(요청 종류별 id_slot) 계약의 상한.
# 채팅(0)·관찰(1)·요약(2)·알림/피드백(3). 자동값(-np -1)도 현재 4이지만, 슬롯 번호
# 계약이 llama.cpp 기본값 변화에 휘둘리지 않도록 항상 명시한다.
LLM_N_SLOTS = 4

# 공유(unified) KV에서 채팅 외 슬롯(관찰 ≈1.9k, 요약 ≈1.5k, 알림)이 쓸 예비분.
# 실측(2026-08-21, gemma-4 31B): -c 10240→16384에 VRAM +0.5GB.
SLOT_RESERVE_TOKENS = 4096


def llm_context_with_reserve(context: int) -> int:
    """llama-server에 넘길 -c: UI 컨텍스트(채팅 예산의 기준) + 다른 슬롯용 예비분.

    UI의 CONTEXT·히스토리 예산·max_tokens 계산은 그대로 두고 서버 쪽 버퍼만 키운다."""
    return int(context) + SLOT_RESERVE_TOKENS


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
    lora_scale: float = 8.0,
    mtp_enabled: bool = False,
    mtp_path: str = "",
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

    -np/--kv-unified는 항상 명시한다 — 요청별 id_slot 고정(Core/llm_handler) 계약.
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
        "-np", str(LLM_N_SLOTS),   # 요청별 id_slot 고정 계약 (Core/llm_handler.SLOT_*)
        "--kv-unified",            # 슬롯들이 KV 버퍼를 공유 — 슬롯 수만큼 VRAM이 늘지 않는다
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
        raise ValueError(
            f"mmproj GGUF를 찾을 수 없습니다 (필수): "
            f"{mmproj or model_dir} — 모델 폴더에 mmproj GGUF를 두거나 경로를 지정하세요."
        )
    mtp = str(mtp_path or "").strip()
    if mtp and not os.path.isfile(mtp):
        raise ValueError(f"MTP GGUF 파일이 존재하지 않습니다: {mtp}")
    if stock_mode:
        return mmproj, "", mtp
    lora = str(lora_path or "").strip()
    if lora and not os.path.isfile(lora):
        raise ValueError(f"LoRA 파일이 존재하지 않습니다: {lora}")
    return mmproj, lora, mtp
