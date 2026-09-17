# ──────────────────────────────────────────────────────────────────────────────
# Core/hardware/
# GPU 열거·총 VRAM(Vulkan, gpu_info)과 사용량(PDH/NVML/sysfs, vram_usage).
# 그 위에 역할 배정(gpu_roles)·CUDA 드라이버 판정(nvidia_driver)·기동 전 예상 VRAM(vram_estimate)이 얹힌다.
# 관리 서버(manager)·메인 서버(server/gpu_report)·감정 분석(onnx_device)이 공용으로 부른다.
# EN: Hardware layer — Vulkan GPU enumeration (gpu_info), live VRAM/load metrics (vram_usage),
#     role-to-GPU assignment (gpu_roles), NVIDIA driver → CUDA build check (nvidia_driver) and the
#     pre-launch VRAM estimate (vram_estimate). Shared by the manager, main server and emotion filter.
# ──────────────────────────────────────────────────────────────────────────────
