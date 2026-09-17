# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/
# 프리빌드 llama.cpp 관리 — 릴리스 조회·아카이브 해제(binaries)·기동 인자(server_args)·모델 파일 자동 선택.
# 백엔드 정의(backends)·기동 백엔드 결정(backend_select)·인자 정규화(gpu_config)·mmproj 탐색(mmproj)도 여기.
# 호출처는 관리 서버(manager/supervisor_launch·downloads·concept_gen·routes/system)와 hardware/vram_estimate.
# EN: Everything about the prebuilt llama.cpp: release lookup (releases), archive install/cleanup (binaries),
#     backend definitions and launch-time backend choice (backends, backend_select), llama-server argument
#     assembly (server_args, gpu_config) and model-folder scanning (autoselect, mmproj). Used by the manager.
# ──────────────────────────────────────────────────────────────────────────────
