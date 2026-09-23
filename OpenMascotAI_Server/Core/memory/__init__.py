# ──────────────────────────────────────────────────────────────────────────────
# Core/memory — 사실 기억: 블록 조립(facts)·추출(extract)·백그라운드 워커(worker)·관리 API 동기 작업(service)·
# 자비스 도구 왕복 저장/복원(tool_turn, 스펙 2026-09-24 jarvis-history-replay)
# 진입점: 채팅 턴(handlers/chat.py·jarvis/turn.py)이 facts.fetch_chat_context로 히스토리+기억 블록을 얻고,
# 턴 종료 시 worker.schedule()로 추출을 예약한다. 관리 앱 라우트(manager/routes/memory.py)는 service를 부른다.
# EN: Long-term "fact memory" package — facts.py assembles the prompt block and trims history by token
#     budget, extract.py asks the LLM for add/update/delete patches, worker.py runs extraction in the
#     background after each turn, service.py backs the management-panel memory API, tool_turn.py
#     persists/replays a Jarvis turn's tool round-trip so later prompts see it in training shape.
# ──────────────────────────────────────────────────────────────────────────────
