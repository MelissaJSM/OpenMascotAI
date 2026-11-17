# ──────────────────────────────────────────────────────────────────
# devtools/eval/launch_llm.py
# 대화 모델(llama-server)만 관리 패널과 같은 인자로 단독 기동한다 — 실측 배터리(catalog_battery 등)를 서버 전체 없이 돌릴 때 쓴다.
# 사용(아무 데서나): python -X utf8 devtools/eval/launch_llm.py <서버 루트> <로그 파일>
#   "pid: N" 줄이 찍히고 모델이 뜰 때까지(약 20초) 기다린 뒤 배터리를 돌린다. 끝나면 그 pid를 끈다(taskkill /PID N /F).
# 관리 패널·서버가 이미 떠 있으면 쓰지 않는다(같은 포트·같은 GPU를 쓴다). API 모드에서는 띄우지 않는다.
# ──────────────────────────────────────────────────────────────────
import os
import platform
import subprocess
import sys
import time
from types import SimpleNamespace

root = os.path.abspath(sys.argv[1])
log_path = os.path.abspath(sys.argv[2])
os.chdir(root)
sys.path.insert(0, root)

import Core.hardware.gpu_info as gpu_info
import Core.runtime.server_config as sc
from Core.LlamaCpp import backend_select
from Core.LlamaCpp.binaries import resolve_server_binary
from Core.LlamaCpp.server_args import resolve_model_files
from Core.manager.supervisor_launch import SupervisorLaunchMixin

assert not sc.is_api_mode(), "API 모드에서는 로컬 모델을 띄우지 않는다"
gpus = gpu_info.get_all_vram_info()
gpu_csv = str(sc.LLM.GPU_INDEX)
decision = backend_select.decide(os.path.join(root, "Lib", "LlamaCpp"), platform.system(),
                                 str(getattr(sc.LLM, "BACKEND", "auto")), gpu_csv, gpus, resolve_server_binary)
assert not decision.error, decision.error
mtp_enabled = bool(getattr(sc.LLM, "MTP_ENABLED", False))
mmproj, lora, mtp = resolve_model_files(
    sc.LLM.LOCATION, getattr(sc.LLM, "MMPROJ_PATH", ""), str(getattr(sc.LLM, "LORA_PATH", "") or "").strip(),
    stock_mode=False, mtp_path=getattr(sc.LLM, "MTP_PATH", "") if mtp_enabled else "")
args, cwd = SupervisorLaunchMixin._build_llm_invocation(
    SimpleNamespace(), server_bin=decision.binary, mmproj_path=mmproj, lora_path=lora, mtp_path=mtp,
    mtp_enabled=mtp_enabled, llm_api_key="", backend_name=decision.backend.name,
    active_gpu_count=len(decision.gpus))
env = backend_select.apply_backend_env(dict(os.environ), decision, gpu_csv, gpus, decision.binary)
print("backend:", decision.backend.label, "| exe:", decision.binary.exe_path, flush=True)
print("args:", " ".join(args), flush=True)
with open(log_path, "wb") as log:
    proc = subprocess.Popen([decision.binary.exe_path] + list(args), cwd=cwd, env=env,
                            stdout=log, stderr=subprocess.STDOUT)
    print("pid:", proc.pid, flush=True)
    try:
        while proc.poll() is None:
            time.sleep(1.0)
    except KeyboardInterrupt:
        proc.terminate()
print("exit:", proc.returncode, flush=True)
