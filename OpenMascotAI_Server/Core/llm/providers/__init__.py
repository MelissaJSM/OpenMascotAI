# Core/llm/providers — LLM 프로바이더(로컬 llama-server / OpenAI 호환 API) 인터페이스와 등록부.
# llm_handler가 유일한 소비자다. 이 패키지는 Core.llm.handler를 모듈 톱레벨에서 import하지 않는다
# (관리 프로세스가 registry를 쓰므로 transformers가 딸려오면 안 된다).
# 진입점: Core/llm/client.py의 _provider()·관리 서버(supervisor_health·concept_gen→oneshot)가 registry.active()를 부른다.
# EN: LLM provider package — base interface, local llama-server / OpenAI-compatible / OpenAI Responses / Anthropic
#     adapters, preset table and the registry that maps server_config to one active provider instance.
#     Consumed by Core/llm/client.py and the manager process; never imports Core.llm.handler at module top level.
