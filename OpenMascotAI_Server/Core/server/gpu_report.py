# ──────────────────────────────────────────────────────────────────────────────
# Core/server/gpu_report.py
# monitoring op·/hb/state가 함께 쓰는 GPU 보고 조립(스펙 2026-09-09 서버 그래픽카드 §3-3):
# gpu_info(이름·VRAM·부하) + gpu_roles(용도 태그). 기존 필드는 그대로 두고
# gpu_roles/auto_roles만 덧붙이므로 구 클라이언트와 호환된다.
# ──────────────────────────────────────────────────────────────────────────────
from typing import Any, Dict, List

import Core.runtime.server_config as server_config
from Core.hardware import gpu_roles
from Core.hardware.gpu_info import get_all_vram_info


def build_report(gpus: List[Dict[str, Any]], requests: List[gpu_roles.Request]) -> Dict[str, Any]:
    by_gpu, auto = gpu_roles.assign_roles(requests, [int(g["gpu_id"]) for g in gpus])
    out = [dict(g, gpu_roles=by_gpu.get(int(g["gpu_id"]), [])) for g in gpus]
    return {"gpus": out, "auto_roles": auto}


def gpu_report() -> Dict[str, Any]:
    return build_report(get_all_vram_info(), gpu_roles.requests_from_config(server_config))
