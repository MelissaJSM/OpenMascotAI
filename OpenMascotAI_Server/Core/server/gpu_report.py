# ──────────────────────────────────────────────────────────────────────────────
# Core/server/gpu_report.py
# monitoring op·/hb/state가 함께 쓰는 GPU 보고 조립(스펙 2026-09-09 서버 그래픽카드 §3-3):
# gpu_info(이름·VRAM·부하) + gpu_roles(용도 태그). 기존 필드는 그대로 두고
# gpu_roles/auto_roles만 덧붙이고 None→-1만 바꾸므로 구 클라이언트와 호환된다.
# 호출자: ws_loop._reader(monitoring op 즉답)·app.hb_state(?gpu=1). 둘 다 asyncio.to_thread로 이벤트 루프 밖에서 부른다
# (gpu_info가 조회를 _LOCK으로 직렬화한다). 즉답 경로라 빠르게 끝나야 한다.
# EN: Builds the GPU report (name/VRAM/load + role tags) shared by the WS "monitoring" op and
#     /hb/state?gpu=1. build_report() is pure so tests can feed fake GPU lists.
# ──────────────────────────────────────────────────────────────────────────────
from typing import Any, Dict, List

import Core.runtime.server_config as server_config
from Core.hardware import gpu_roles
from Core.hardware.gpu_info import get_all_vram_info


# wire 계약: 측정 불가(None)는 -1로 보낸다. Unity JsonUtility는 JSON null을 int 필드에 0으로
# 써 버려(필드 누락만 기본값 유지 — EditMode 실측 2026-09-09) null이면 "부하 0%"·"0.0 GB"로 오인된다.
_NEG_ON_NONE = ("gpu_used", "gpu_load")


def build_report(gpus: List[Dict[str, Any]], requests: List[gpu_roles.Request]) -> Dict[str, Any]:
    """GPU 목록에 용도 태그를 붙이고 wire 계약(None→-1)을 적용한 {"gpus": [...], "auto_roles": ...}를 만든다.

    gpus: get_all_vram_info() 형태의 행(gpu_id·gpu_used·gpu_load …). requests: 설정에서 뽑은 용도 요청.
    순수 함수 — 하드웨어를 읽지 않는다(테스트가 가짜 목록을 넣는다).
    """
    by_gpu, auto =gpu_roles.assign_roles(requests, [int(g["gpu_id"]) for g in gpus])
    out = []
    for g in gpus:
        row = dict(g, gpu_roles=by_gpu.get(int(g["gpu_id"]), []))
        for k in _NEG_ON_NONE:
            if row.get(k) is None:
                row[k] = -1
        out.append(row)
    return {"gpus": out, "auto_roles": auto}


def gpu_report() -> Dict[str, Any]:
    """실제 GPU 정보와 현재 server_config의 용도 요청으로 보고를 조립한다(NVML/PDH 조회 — 이벤트 루프에서는 스레드로)."""
    return build_report(get_all_vram_info(), gpu_roles.requests_from_config(server_config))
