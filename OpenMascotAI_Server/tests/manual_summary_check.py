# ──────────────────────────────────────────────────────────────────────────────
# tests/manual_summary_check.py
# 실제 llama 서버로 롤링 요약 품질을 눈으로 확인하는 수동 스크립트.
# 사용법: llama 서버 기동 후  python tests/manual_summary_check.py
# ──────────────────────────────────────────────────────────────────────────────
import os
import sys

sys.path.append(os.path.abspath(os.path.join(os.path.dirname(__file__), "..")))

import Core.ai.memory as memory
import Core.ai.llm_handler as llm_handler
import Core.runtime.server_config as server_config

SAMPLE_PAIRS = [
    {"id": 1, "user": "나 오늘 고양이 데려왔어! 이름은 모카야.",
     "assistant": "우와, 모카라니 너무 귀여운 이름이에요! 무슨 종이에요?"},
    {"id": 2, "user": "코숏이야. 회색 줄무늬. 아 그리고 다음주 화요일에 병원 예약했어.",
     "assistant": "코리안숏헤어 줄무늬라니 최고네요. 화요일 예약 잊지 않게 제가 기억해둘게요!"},
    {"id": 3, "user": "고마워. 참, 요즘 회사에서 파이썬 프로젝트 하고 있는데 스트레스야.",
     "assistant": "헉, 무리하지 마세요. 파이썬 어떤 부분이 힘든지 얘기해줄래요?"},
]

OLD_SUMMARY = "- 사용자는 서울에 산다\n- 사용자의 생일은 6월이다"


def main():
    messages = memory.build_summary_messages(OLD_SUMMARY, SAMPLE_PAIRS)
    print("=== 요약 요청 프롬프트 ===")
    print(messages[1]["content"])
    print("\n=== 모델 응답 ===")
    result = llm_handler.run_summary_request(messages, server_config.LLM.SUMMARY_MAX_TOKENS)
    print(result)
    print("\n=== 검증 결과 ===")
    ok = memory.validate_summary(result, server_config.LLM.SUMMARY_MAX_TOKENS, llm_handler.GLOBAL_TOKENIZER)
    print("PASS ✅" if ok else "FAIL ❌ (기존 요약이 유지되는 케이스)")


if __name__ == "__main__":
    main()
