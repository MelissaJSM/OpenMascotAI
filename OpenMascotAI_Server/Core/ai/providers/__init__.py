# Core/ai/providers — LLM 프로바이더(로컬 llama-server / OpenAI 호환 API) 인터페이스와 등록부.
# llm_handler가 유일한 소비자다. 이 패키지는 Core.ai.llm_handler를 모듈 톱레벨에서 import하지 않는다
# (관리 프로세스가 registry를 쓰므로 transformers가 딸려오면 안 된다).
