# ──────────────────────────────────────────────────────────────────────────────
# Core/llm — LLM 호출·프롬프트·프로바이더·사용량 원장·웹 검색 도구
# 패키지 표식만 — 하위 모듈은 쓰는 쪽에서 직접 import한다(client↔providers, handler↔context_guard의 순환을 피하려고
# 여기서 아무것도 재수출하지 않는다). 공개 진입점은 handler.py, 전송은 client.py, 요청 조립은 payload.py.
# EN: Package marker for the LLM layer — handler (public API), client (HTTP/SSE), payload (request dict),
#     prompts, providers/, usage_ledger, web_tools + rag_search, sentence_splitter, context_guard.
#     Nothing is re-exported here; submodules are imported directly to avoid import cycles.
# ──────────────────────────────────────────────────────────────────────────────
