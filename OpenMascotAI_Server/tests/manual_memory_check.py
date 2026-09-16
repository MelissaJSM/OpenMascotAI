# ──────────────────────────────────────────────────────────────────────────────
# tests/manual_memory_check.py
# 실제 llama 서버로 사실 추출 품질을 눈으로 확인하는 수동 스크립트 (pytest 수집 대상 아님).
# 사용법: llama 서버 기동 후  python tests/manual_memory_check.py
# ──────────────────────────────────────────────────────────────────────────────
import json
import os
import sys

sys.path.append(os.path.abspath(os.path.join(os.path.dirname(__file__), "..")))

import Core.llm.handler as llm_handler
import Core.memory.extract as extract
import Core.runtime.server_config as server_config

SAMPLE_PAIRS = [
    {"id": 1, "user": "나 오늘 고양이 데려왔어! 이름은 모카야.",
     "assistant": "우와, 모카라니 너무 귀여운 이름이에요! 무슨 종이에요?", "userTime": "2026-09-02 15:30:00"},
    {"id": 2, "user": "코숏이야. 회색 줄무늬. 아 그리고 다음주 화요일에 병원 예약했어.",
     "assistant": "코리안숏헤어 줄무늬라니 최고네요. 화요일 예약 잊지 않게 제가 기억해둘게요!", "userTime": "2026-09-02 15:31:00"},
    {"id": 3, "user": "고마워. 참, 요즘 회사에서 파이썬 프로젝트 하고 있는데 스트레스야.",
     "assistant": "헉, 무리하지 마세요. 파이썬 어떤 부분이 힘든지 얘기해줄래요?", "userTime": "2026-09-03 02:00:00"},
]

EXISTING = [
    {"id": 10, "content": "사용자는 서울에 산다", "category": "profile", "origin": "extracted", "sources": [1]},
    {"id": 11, "content": "사용자의 생일은 6월이다", "category": "profile", "origin": "user", "sources": []},
]


def main():
    messages = extract.build_extract_messages(EXISTING, SAMPLE_PAIRS)
    print("=== 추출 요청 프롬프트 ===")
    print(messages[1]["content"])
    print("\n=== 모델 응답 ===")
    raw = llm_handler.run_memory_request(messages)
    print(raw)
    print("\n=== 검증된 패치 ===")
    patch = extract.validate_patch(json.loads(raw), EXISTING,
                                  server_config.LLM.MEMORY_FACTS_MAX_COUNT,
                                  server_config.LLM.MEMORY_FACT_MAX_CHARS)
    print(json.dumps(patch, ensure_ascii=False, indent=2))
    print("PASS ✅" if (patch["add"] or patch["update"]) else "빈 패치 — 프롬프트를 점검하세요")


if __name__ == "__main__":
    main()
