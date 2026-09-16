"""수동 확인 — 히스토리·기억이 가득 찬 DB에서 자비스 프롬프트 실측 토큰(스펙 2026-09-07 §6).

실행: "<conda projectLucia>/python.exe" tests/manual_context_budget_check.py
      (HF 캐시에 unsloth/Qwen3.8-27B 토크나이저 필요 — transformers만 있으면 된다, torch 불필요)
기대: A·C 적용 후 '실측' ≤ CONTEXT − 512 이면 가드 없이도 이내, 가드 시뮬레이션 후에는 항상 OK.
      'DB 경계'는 일반 채팅 예산 기준으로만 움직인다(자비스 예약과 무관).
pytest 수집 대상이 아니다(파일명이 test_로 시작하지 않는다 — manual_memory_check.py와 같은 관례).
"""
import os
import shutil
import sqlite3
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
sys.path.insert(0, ROOT)
os.chdir(ROOT)

import Core.runtime.server_config as sc  # noqa: E402

sc.reload()
CONTEXT = int(sc.LLM.CONTEXT)
repro_db = os.path.join(ROOT, "temp_images", "context_check.db")
os.makedirs(os.path.dirname(repro_db), exist_ok=True)
shutil.copy(os.path.join(ROOT, "data", "lucia.db"), repro_db)
sc.DB_PATH = repro_db

from Core.db.sql import DatabaseManager  # noqa: E402
import Core.memory.facts as memory  # noqa: E402
import Core.ai.jarvis_tools as jarvis_tools  # noqa: E402
import Core.llm.prompts as llm_prompts  # noqa: E402
import Core.llm.context_guard as guard  # noqa: E402
from transformers import AutoTokenizer  # noqa: E402

tok = AutoTokenizer.from_pretrained("unsloth/Qwen3.8-27B")

c = sqlite3.connect(repro_db)
base = c.execute("select user, assistant from logs order by id").fetchall() or [("질문", "답")]
c.execute("update memoryState set window_start_log_id = 0")
for i in range(120):
    u, a = base[i % len(base)]
    c.execute("insert into logs(user, assistant, emotion, userTime, assistantTime) values(?,?,?,?,?)",
              (f"{u} ({i})", f"{a} ({i})", "Neutral", "2026-09-07 10:00:00", "2026-09-07 10:00:05"))
c.execute("delete from memoryFacts")
for k in range(30):
    c.execute("insert into memoryFacts(content, category, origin, created_at, updated_at) values(?,?,?,?,?)",
              (f"사용자는 {k}번째로 방울토마토를 좋아하고 주말마다 CUDA 백엔드를 손본다.", "other", "extracted",
               "2026-09-07 10:00:00", "2026-09-07 10:00:00"))
c.commit()
c.close()

tools = jarvis_tools.build_tools({"allow_shell": False})
tools_tokens = jarvis_tools.estimate_tools_tokens(tools, None)
db = DatabaseManager()
try:
    logs, block = memory.fetch_chat_context(db, None, CONTEXT, view_reserve_tokens=tools_tokens)
    boundary = db.fetch_memory_state()["window_start_log_id"]
finally:
    db.close()
messages = llm_prompts.build_jarvis_chat_messages("메모장 열어줘", logs, "Neutral", memory_block=block)


def measure(msgs, tls, think):
    return len(tok.encode(tok.apply_chat_template(msgs, tools=tls, tokenize=False,
                                                  add_generation_prompt=True, enable_thinking=think)))


before = measure(messages, tools, False)
fitted, pairs, after = guard.fit_messages_to_context(messages, len(logs) // 2, tools=tools, use_think=False,
                                                     context_tokens=CONTEXT, measure=measure)
ok = after + guard.RESPONSE_RESERVE_TOKENS <= CONTEXT
print(f"CONTEXT={CONTEXT} tools={len(tools)}개(추정 {tools_tokens}) 기억 블록 {len(block)}자 DB 경계={boundary}")
print(f"뷰 히스토리 {len(logs) // 2}쌍 → 가드 후 {pairs}쌍 | 실측 {before} → {after} / n_ctx {CONTEXT} "
      f"(예약 {guard.RESPONSE_RESERVE_TOKENS}) → {'OK' if ok else 'FAIL'}")
os.remove(repro_db)
sys.exit(0 if ok else 1)
