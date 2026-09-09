# ──────────────────────────────────────────────────────────────────────────────
# Core/server/gpu_report.py
# monitoring op·/hb/state가 함께 쓰는 GPU 보고 조립(스펙 2026-09-09 서버 그래픽카드 §3-3):
# gpu_info(이름·VRAM·부하) + gpu_roles(용도 태그). 기존 필드는 그대로 두고
# gpu_roles/auto_roles만 덧붙이고 None→-1만 바꾸므로 구 클라이언트와 호환된다.
# ──────────────────────────────────────────────────────────────────────────────
from typing import Any, Dict, List

import Core.runtime.server_config as server_config
from Core.hardware import gpu_roles
from Core.hardware.gpu_info import get_all_vram_info


# wire 계약: 측정 불가(None)는 -1로 보낸다. Unity JsonUtility는 JSON null을 int 필드에 0으로
# 써 버려(필드 누락만 기본값 유지 — EditMode 실측 2026-09-09) null이면 "부하 0%"·"0.0 GB"로 오인된다.
_NEG_ON_NONE = ("gpu_used", "gpu_load")


def build_report(gpus: List[Dict[str, Any]], requests: List[gpu_roles.Request]) -> Dict[str, Any]:
    by_gpu, auto = gpu_roles.assign_roles(requests, [int(g["gpu_id"]) for g in gpus])
    out = []
    for g in gpus:
        row = dict(g, gpu_roles=by_gpu.get(int(g["gpu_id"]), []))
        for k in _NEG_ON_NONE:
            if row.get(k) is None:
                row[k] = -1
        out.append(row)
    return {"gpus": out, "auto_roles": auto}


def gpu_report() -> Dict[str, Any]:
    return build_report(get_all_vram_info(), gpu_roles.requests_from_config(server_config))
