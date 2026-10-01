import threading
from types import SimpleNamespace

import pytest

import Core.llm.handler as llm_handler
import Core.llm.client as llm_client
import Core.llm.payload as llm_payload
import Core.llm.prompts as llm_prompts
import Core.runtime.server_config as server_config


def test_init_tokenizer_uses_gguf_file_argument(monkeypatch):
    """LOCATION_MODEL은 HF 토크나이저 디렉토리가 아니라 단일 .gguf 파일이므로,
    AutoTokenizer.from_pretrained에 모델 폴더와 gguf_file=파일명을 분리해서
    넘겨야 GGUF에 내장된 토크나이저를 실제로 찾아낼 수 있다.

    회귀 재현: 폴더+파일명을 이어붙인 하나의 경로만 넘기면 transformers가
    그 경로를 설정 디렉토리로 취급하다가 "not a valid JSON file" 오류로 실패한다.
    """
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(server_config.LLM, "LOCATION", "/models/gemma-4-12b")
    monkeypatch.setattr(server_config.LLM, "LOCATION_MODEL", "gemma-4-12b-it-qat-q4_0.gguf")

    captured = {}

    def fake_from_pretrained(path, *args, **kwargs):
        captured["path"] = path
        captured["gguf_file"] = kwargs.get("gguf_file")
        return object()

    monkeypatch.setattr(llm_payload, "_auto_tokenizer_cls",
                        lambda: SimpleNamespace(from_pretrained=fake_from_pretrained))

    llm_handler.init_tokenizer()

    assert captured["gguf_file"] == "gemma-4-12b-it-qat-q4_0.gguf", (
        "gguf_file 인자로 GGUF 파일명을 넘기지 않으면 GGUF 내장 토크나이저를 찾지 못한다."
    )
    assert captured["path"] == "/models/gemma-4-12b", (
        "from_pretrained의 첫 인자는 폴더+파일명을 이어붙인 경로가 아니라 모델 폴더여야 한다."
    )
    assert llm_payload.GLOBAL_TOKENIZER is not None


def test_init_tokenizer_falls_back_gracefully_on_unsupported_gguf_architecture(monkeypatch, capsys):
    """transformers가 아직 지원하지 않는 GGUF 아키텍처(예: gemma4)를 만나도
    서버가 죽지 않고 GLOBAL_TOKENIZER가 None으로 남아 기존 폴백 경로를 타야 한다."""
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(server_config.LLM, "LOCATION", "/models/gemma-4-12b")
    monkeypatch.setattr(server_config.LLM, "LOCATION_MODEL", "gemma-4-12b-it-qat-q4_0.gguf")

    def raise_unsupported(path, *args, **kwargs):
        raise ValueError("GGUF model with architecture gemma4 is not supported yet.")

    monkeypatch.setattr(llm_payload, "_auto_tokenizer_cls",
                        lambda: SimpleNamespace(from_pretrained=raise_unsupported))

    llm_handler.init_tokenizer()

    assert llm_payload.GLOBAL_TOKENIZER is None


def test_init_tokenizer_skips_when_transformers_missing(monkeypatch, capsys):
    """transformers는 선택 의존(requirements 미포함, 2026-09-11)이다. 미설치 환경에서도
    init_tokenizer가 죽지 않고 GLOBAL_TOKENIZER=None(휴리스틱 폴백)으로 조용히 넘어가야 한다."""
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)

    def missing():
        raise ImportError("No module named 'transformers'")

    monkeypatch.setattr(llm_payload, "_auto_tokenizer_cls", missing)

    llm_handler.init_tokenizer()

    assert llm_payload.GLOBAL_TOKENIZER is None
    assert "transformers 미설치" in capsys.readouterr().out


def test_strip_reasoning_tags_removes_entire_thought_block_content():
    """think 모드가 켜지면 Gemma-4는 실제로 <|channel>thought ... <channel|> 블록 안에
    사고 과정 전체를 생성한다. 태그 문자열만 지우면 그 안의 사고 내용(초안, 페르소나 분석
    등)이 최종 답변 앞에 그대로 남아 사용자에게 노출된다.

    회귀 재현: 기존 코드는 "<|channel>thought"/"<channel|>" 문자열만 치환하고, 그 사이의
    실제 사고 내용은 지우지 않는다.
    """
    raw = (
        "<|channel>thought\n"
        "The user is checking if the AI persona is active.\n"
        "*Drafting the content:* ...\n"
        "<channel|>"
        "서버 테스트? 멜리사니이임~! 지금 저를 무슨 기계 부품 취급하는 거예요?"
    )

    cleaned = llm_handler._strip_reasoning_tags(raw)

    assert "Drafting the content" not in cleaned
    assert "checking if the AI persona" not in cleaned
    assert cleaned == "서버 테스트? 멜리사니이임~! 지금 저를 무슨 기계 부품 취급하는 거예요?"


def test_strip_reasoning_tags_still_strips_standalone_legacy_tags():
    raw = "<bos>안녕<end_of_turn><eos>"
    cleaned = llm_handler._strip_reasoning_tags(raw)
    assert cleaned == "안녕"


def test_strip_reasoning_tags_noop_when_no_thinking_present():
    raw = "그냥 평범한 답변이에요."
    assert llm_handler._strip_reasoning_tags(raw) == raw


def test_build_chat_messages_injects_memory_block_into_system(monkeypatch):
    """사실 기억 블록은 시스템 메시지 끝에 그대로 붙는다.
    (노출 집합은 트리밍 턴에만 바뀌므로 system에 넣어도 평상시 KV 캐시가 유지된다)"""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")
    block = "[기억하고 있는 사실]\n- (관계) 사용자는 고양이를 키운다"
    messages = llm_prompts._build_chat_messages("안녕", [], "", has_image=True, memory_block=block)
    system = messages[0]
    assert system["role"] == "system"
    assert system["content"].rstrip().endswith(block)
    assert "[과거 대화 요약]" not in system["content"]


def test_build_chat_messages_no_memory_block_when_empty(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    messages = llm_prompts._build_chat_messages("안녕", [], "", has_image=True, memory_block="")
    assert "[기억하고 있는 사실]" not in messages[0]["content"]


def test_run_memory_request_forces_json_schema_no_think_low_temperature(monkeypatch):
    """추출 요청은 JSON 스키마 강제 + think 끔 + temperature 0.2 + 응답 상한 + 기억 슬롯으로 나가야 한다."""
    captured = {}

    def fake_call(payload):
        captured.update(payload)
        return {"choices": [{"message": {"content": '{"add":[],"update":[],"delete":[]}'}}]}

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)
    monkeypatch.setattr(server_config.LLM, "MEMORY_EXTRACT_MAX_TOKENS", 1024)
    result = llm_handler.run_memory_request(
        [{"role": "system", "content": "s"}, {"role": "user", "content": "u"}])
    assert result == '{"add":[],"update":[],"delete":[]}'
    assert captured["chat_template_kwargs"] == {"enable_thinking": False}
    assert captured["temperature"] == 0.2
    assert captured["json_schema"] is llm_handler.extract.EXTRACT_JSON_SCHEMA
    assert captured["max_tokens"] <= 1024
    assert captured["id_slot"] == llm_handler.SLOT_MEMORY
    assert captured["stream"] is False


def test_notification_request_caps_max_tokens(monkeypatch):
    """알림 응답은 짧아야 한다 — 동적 한도가 수천이어도 NOTIFY_MAX_TOKENS로 강제.
    (2026-08-28 실측: stock 모드가 프롬프트의 "짧게"를 무시하고 2천+ 토큰을 수 분간 생성)"""
    _set_persona(monkeypatch)
    captured = {}

    def fake_call(payload):
        captured.update(payload)
        return {"choices": [{"message": {"content": "알림 봤어요!"}}]}

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)

    out = llm_handler.generate_llm_response(
        "카톡 알림: 회의 10분 전", [], llm_handler.InputTypeValue.NOTIFICATION, "중립")

    assert out == "알림 봤어요!"
    assert captured["max_tokens"] == server_config.LLM.NOTIFY_MAX_TOKENS
    assert captured["max_tokens"] <= 512


def _set_persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")


def test_observe_request_includes_json_schema_and_disables_lora(monkeypatch):
    """OBSERVE 모드는 새 스키마를 json_schema로 보내고, 페르소나 LoRA를 요청 단위로 끈다(스펙 2026-09-08 §4-2)."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_payload, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    captured = _capture_payload(monkeypatch, '{"evidence": "e", "app": "a", "activity": "coding", '
                                             '"subject": "s", "confidence": "high", "same_as_previous": true}')
    llm_handler.generate_llm_response(
        user_input="관찰해줘", recent_conversation=[], inputType=llm_handler.InputTypeValue.OBSERVE,
        emotion="", image_paths=None)
    req = captured["req"]
    assert req["json_schema"]["required"] == ["evidence", "app", "activity", "subject", "confidence",
                                              "same_as_previous", "lookup"]
    assert req["lora"] == [{"id": 0, "scale": 0.0}]
    assert req["id_slot"] == llm_handler.SLOT_OBSERVE
    assert req["temperature"] == server_config.LLM.OBSERVE_TEMPERATURE
    assert [m["role"] for m in req["messages"]] == ["system", "user"]     # 히스토리는 무시된다


def test_observe_request_caps_response_tokens(monkeypatch):
    """관찰 JSON 응답은 OBSERVE_MAX_TOKENS(768)로 자른다(보고서 P6) — 동적 한도(수천)대로 두면 버려질 틱도
    끝까지 생성한다. 512는 evidence가 길면 JSON이 잘려 error:json이 될 수 있어 768로 둔다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_payload, "_lora_off_override", [])     # /lora-adapters 조회(네트워크)를 타지 않게
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 13312)      # 동적 한도가 상한보다 훨씬 큰 상황
    captured = _capture_payload(monkeypatch, "{}")
    llm_handler.generate_llm_response("관찰", [], llm_handler.InputTypeValue.OBSERVE, "")
    assert server_config.LLM.OBSERVE_MAX_TOKENS == 768
    assert captured["req"]["max_tokens"] == server_config.LLM.OBSERVE_MAX_TOKENS


def test_observe_request_without_adapters_has_no_lora_key(monkeypatch):
    """어댑터가 없으면(순정) lora 키를 넣지 않는다 — 슬롯 기본 LoRA와 동일해 KV 캐시도 안 깨진다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_payload, "_lora_off_override", [])
    captured = _capture_payload(monkeypatch, "{}")
    llm_handler.generate_llm_response("관찰", [], llm_handler.InputTypeValue.OBSERVE, "")
    assert "lora" not in captured["req"]


def test_observe_speak_request_keeps_lora_uses_grammar_and_history(monkeypatch):
    """OBSERVE_SPEAK(단발 경로)는 페르소나 LoRA를 유지하고, JSON 스키마 대신 평문+<pass> 문법·관찰 슬롯·
    서버 기본 온도를 쓴다(스펙 2026-09-10 §3-4)."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_payload, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    captured = _capture_payload(monkeypatch, "안녕")
    out = llm_handler.generate_llm_response(
        "[지금 활동]\n…", [{"role": "assistant", "content": "예전 말"}],
        llm_handler.InputTypeValue.OBSERVE_SPEAK, "")
    req = captured["req"]
    assert out == "안녕"
    assert "lora" not in req
    assert "json_schema" not in req
    assert req["grammar"] == llm_prompts.SPEAK_GRAMMAR
    assert req["stop"] == llm_handler.JARVIS_STOP_TOKENS   # 문법 강제 응답엔 "user:" 가드 불필요
    assert req["id_slot"] == llm_handler.SLOT_OBSERVE
    assert "temperature" not in req
    assert req["messages"][1] == {"role": "assistant", "content": "예전 말"}
    assert all(isinstance(m["content"], str) for m in req["messages"])   # 이미지 없음(텍스트 전용)
    assert "chat_template_kwargs" in req and req["chat_template_kwargs"]["enable_thinking"] is False
    assert req["max_tokens"] <= server_config.LLM.OBSERVE_SPEAK_MAX_TOKENS


def test_stream_plain_response_payload_and_pieces(monkeypatch):
    """stream_plain_response(스펙 2026-09-10 §3-4) — stream:true·grammar·슬롯·토큰 상한·think 끔, content 델타만 yield."""
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    captured = {}

    def fake_deltas(payload, meta=None, cancel=None):
        captured["req"] = payload
        captured["cancel"] = cancel
        yield {"content": "안녕"}
        yield {"role": "assistant"}          # content 없는 델타는 건너뛴다
        yield {"content": "하세요."}

    monkeypatch.setattr(llm_client, "_stream_llm_sse_deltas", fake_deltas)
    ev = threading.Event()
    pieces = list(llm_handler.stream_plain_response(
        [{"role": "system", "content": "s"}, {"role": "user", "content": "u"}],
        id_slot=llm_handler.SLOT_MISC, max_response_tokens=64, cancel=ev, grammar="root ::= \"x\""))
    req = captured["req"]
    assert pieces == ["안녕", "하세요."]
    assert req["stream"] is True and req["grammar"] == 'root ::= "x"'
    assert req["id_slot"] == llm_handler.SLOT_MISC and req["max_tokens"] <= 64
    assert req["chat_template_kwargs"]["enable_thinking"] is False
    assert "json_schema" not in req and "lora" not in req
    assert captured["cancel"] is ev        # 프롬프트 평가 중 취소도 SSE 리더가 본다


def test_stream_plain_response_stops_at_cancel(monkeypatch):
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    ev = threading.Event()

    def fake_deltas(payload, meta=None, cancel=None):
        yield {"content": "하나. "}
        ev.set()
        yield {"content": "둘."}

    monkeypatch.setattr(llm_client, "_stream_llm_sse_deltas", fake_deltas)
    gen = llm_handler.stream_plain_response(
        [{"role": "user", "content": "u"}], id_slot=llm_handler.SLOT_OBSERVE,
        max_response_tokens=64, cancel=ev)
    assert list(gen) == ["하나. "]


def test_stream_plain_response_skips_request_when_cancelled_before_start(monkeypatch):
    """호출 전에 cancel이 세트돼 있으면 llama-server 요청 자체를 보내지 않고 빈 스트림으로 끝난다."""
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    ev = threading.Event()
    ev.set()

    def fake_deltas(payload, meta=None, cancel=None):
        pytest.fail("cancel이 이미 세트된 상태에서는 _stream_llm_sse_deltas를 부르면 안 된다")
        yield  # pragma: no cover — 제너레이터 형태 유지

    monkeypatch.setattr(llm_client, "_stream_llm_sse_deltas", fake_deltas)
    gen = llm_handler.stream_plain_response(
        [{"role": "user", "content": "u"}], id_slot=llm_handler.SLOT_OBSERVE,
        max_response_tokens=64, cancel=ev)
    assert list(gen) == []


# ── grammar 400 폴백(스펙 2026-09-10 §3-5): llama-server가 grammar 포함 요청을 400으로 거부하면
#    문법 없이 1회 재시도하고 모듈 플래그를 세워 이후 요청은 grammar를 싣지 않는다(<pass> 홀드백만).

def _http_error(status: int):
    return llm_handler.requests.HTTPError(f"HTTP {status}", response=SimpleNamespace(status_code=status))


@pytest.fixture
def grammar_support():
    llm_handler.reset_grammar_support()
    yield
    llm_handler.reset_grammar_support()


def test_grammar_400_retries_once_without_grammar_and_sets_flag(grammar_support, monkeypatch, capsys):
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    seen = []

    def fake_call(payload):
        seen.append(payload)
        if "grammar" in payload:
            raise _http_error(400)
        return {"choices": [{"message": {"content": "재시도 응답"}}]}

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)
    msgs = [{"role": "user", "content": "u"}]
    out = llm_handler._execute_llm_request(msgs, grammar='root ::= "x"')
    assert out == "재시도 응답"
    assert len(seen) == 2 and "grammar" in seen[0] and "grammar" not in seen[1]
    assert llm_client._grammar_unsupported is True
    assert "llama-server가 grammar를 거부" in capsys.readouterr().out
    # 이후 요청은 grammar를 아예 싣지 않는다(재시도 없이 1회 호출)
    seen.clear()
    llm_handler._execute_llm_request(msgs, grammar='root ::= "x"')
    assert len(seen) == 1 and "grammar" not in seen[0]


def test_grammar_400_retry_covers_streaming_path(grammar_support, monkeypatch):
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    seen = []

    def fake_deltas(payload, meta=None, cancel=None):
        seen.append(payload)
        if "grammar" in payload:
            raise _http_error(400)
        yield {"content": "안녕"}
        yield {"content": "하세요."}

    monkeypatch.setattr(llm_client, "_stream_llm_sse_deltas", fake_deltas)
    msgs = [{"role": "user", "content": "u"}]
    pieces = list(llm_handler.stream_plain_response(
        msgs, id_slot=llm_handler.SLOT_OBSERVE, max_response_tokens=64, grammar='root ::= "x"'))
    assert pieces == ["안녕", "하세요."]
    assert len(seen) == 2 and "grammar" in seen[0] and "grammar" not in seen[1]
    assert seen[1]["stream"] is True
    assert llm_client._grammar_unsupported is True
    seen.clear()
    list(llm_handler.stream_plain_response(
        msgs, id_slot=llm_handler.SLOT_OBSERVE, max_response_tokens=64, grammar='root ::= "x"'))
    assert len(seen) == 1 and "grammar" not in seen[0]


def test_http_400_without_grammar_is_not_retried(grammar_support, monkeypatch):
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    calls = []

    def fake_call(payload):
        calls.append(payload)
        raise _http_error(400)

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)
    with pytest.raises(llm_handler.requests.HTTPError):
        llm_handler._execute_llm_request([{"role": "user", "content": "u"}])
    assert len(calls) == 1
    assert llm_client._grammar_unsupported is False


def test_grammar_non_400_error_is_not_retried(grammar_support, monkeypatch):
    """grammar가 있어도 400이 아닌 오류(500 등)는 문법 거부가 아니다 — 재시도·플래그 없이 그대로 던진다."""
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    calls = []

    def fake_call(payload):
        calls.append(payload)
        raise _http_error(500)

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)
    with pytest.raises(llm_handler.requests.HTTPError):
        llm_handler._execute_llm_request([{"role": "user", "content": "u"}], grammar='root ::= "x"')
    assert len(calls) == 1
    assert llm_client._grammar_unsupported is False


def test_observe_speak_request_passes_speak_level(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_payload, "_lora_off_override", [])
    captured = _capture_payload(monkeypatch, '{"utterance": ""}')
    llm_handler.generate_llm_response("[지금 활동]\n…", [], llm_handler.InputTypeValue.OBSERVE_SPEAK, "",
                                      speak_level="quiet")
    assert "조용한 모드" in captured["req"]["messages"][0]["content"]


def test_observe_lookup_request_is_neutral_lora_off_and_capped(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_payload, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    captured = _capture_payload(monkeypatch, '{"note": "캡콤의 액션 게임"}')
    out = llm_handler.generate_llm_response("[검색 결과]\n…", [], llm_handler.InputTypeValue.OBSERVE_LOOKUP, "",
                                            lookup_query="ONIMUSHA", lookup_context="게임")
    req = captured["req"]
    assert out == '{"note": "캡콤의 액션 게임"}'
    assert req["json_schema"] == llm_prompts.LOOKUP_JSON_SCHEMA
    assert req["lora"] == [{"id": 0, "scale": 0.0}]
    assert req["id_slot"] == llm_handler.SLOT_OBSERVE
    assert req["max_tokens"] <= server_config.LLM.OBSERVE_LOOKUP_MAX_TOKENS
    assert req["temperature"] == server_config.LLM.OBSERVE_TEMPERATURE
    assert "ONIMUSHA" in req["messages"][0]["content"] and "게임 화면에서 본" in req["messages"][0]["content"]


def test_chat_request_ignores_speak_level(monkeypatch):
    """speak_level은 OBSERVE_SPEAK 전용이다 — CHAT 타입에 줘도 system에 단계 문구가 섞이지 않는다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_payload, "_lora_off_override", [])
    captured = _capture_payload(monkeypatch, "응답")
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "",
                                      speak_level="quiet")
    assert "조용한 모드" not in captured["req"]["messages"][0]["content"]


def test_chat_request_carries_activity_block(monkeypatch):
    """activity_block(스펙 2026-09-08 quiet-observe §3-2)이 마지막 user 메시지까지 실려 간다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    captured = _capture_payload(monkeypatch, "응답")
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "",
                                      activity_block="14:02~ 코딩 (지금)")
    assert "[최근 화면 활동]\n14:02~ 코딩 (지금)" in captured["req"]["messages"][-1]["content"]


def test_lora_off_flag_applies_outside_jarvis_turn(monkeypatch):
    monkeypatch.setattr(llm_payload, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    sent = _capture_payload(monkeypatch, "응답")
    llm_handler._execute_llm_request([{"role": "user", "content": "hi"}], lora_off=True)
    assert sent["req"]["lora"] == [{"id": 0, "scale": 0.0}]


def test_chat_request_does_not_include_json_schema(monkeypatch):
    """일반 채팅은 자유 텍스트여야 하므로 json_schema가 없어야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)

    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": "응답"}}]}

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)

    llm_handler.generate_llm_response(
        user_input="안녕",
        recent_conversation=[],
        inputType=llm_handler.InputTypeValue.CHAT,
        emotion="",
    )

    assert "json_schema" not in captured["req"]
    assert captured["req"]["chat_template_kwargs"] == {"enable_thinking": False}


# ──────────────────────────────────────────────────────────────────────────────
# OpenAI 표준 계약 (프리빌드 llama-server 전환)
# ──────────────────────────────────────────────────────────────────────────────

def test_images_inlined_as_base64_data_uri(monkeypatch, tmp_path):
    """이미지는 multipart 첨부가 아니라, 마지막 user 메시지 content parts에
    base64 data URI(image_url)로 인라인되어야 한다 (llama-server 멀티모달 계약)."""
    import base64
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)

    img = tmp_path / "shot.jpg"
    jpeg = b"\xff\xd8\xff" + b"fake-jpeg-bytes"      # MIME은 바이트 머리로 판별한다(payload.image_mime) — JPEG 머리를 붙인다
    img.write_bytes(jpeg)

    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": "이미지 봤어요"}}]}

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)

    llm_handler.generate_llm_response(
        user_input="이 사진 뭐야?",
        recent_conversation=[],
        inputType=llm_handler.InputTypeValue.CHAT,
        emotion="",
        image_paths=[str(img)],
    )

    last_user = captured["req"]["messages"][-1]
    assert last_user["role"] == "user"
    parts = last_user["content"]
    assert isinstance(parts, list)
    expected_b64 = base64.b64encode(jpeg).decode("utf-8")
    assert parts[0]["type"] == "image_url"
    assert parts[0]["image_url"]["url"] == f"data:image/jpeg;base64,{expected_b64}"
    assert parts[-1]["type"] == "text"
    assert "이 사진 뭐야?" in parts[-1]["text"]


def test_missing_image_file_is_skipped_and_content_stays_text(monkeypatch):
    """이미지 경로가 전부 무효면 메시지는 문자열 content 그대로여야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)

    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": "응답"}}]}

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)

    llm_handler.generate_llm_response(
        user_input="안녕",
        recent_conversation=[],
        inputType=llm_handler.InputTypeValue.CHAT,
        emotion="",
        image_paths=["Z:/no/such/file.jpg"],
    )

    assert isinstance(captured["req"]["messages"][-1]["content"], str)


def test_response_with_separate_reasoning_content(monkeypatch):
    """--jinja 환경에서 reasoning이 message.reasoning_content로 분리되어 와도
    content만 취해야 한다 (사고 내용이 사용자에게 노출되면 안 됨)."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)

    def fake_call(payload):
        return {"choices": [{
            "message": {
                "content": "최종 답변이에요.",
                "reasoning_content": "사용자가 인사를 했으니...",
            },
            "finish_reason": "stop",
        }]}

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)

    out = llm_handler.generate_llm_response(
        user_input="안녕", recent_conversation=[],
        inputType=llm_handler.InputTypeValue.NOTIFICATION, emotion="",
    )
    assert out == "최종 답변이에요."


def test_none_content_with_length_finish_reason_returns_empty_string(monkeypatch):
    """reasoning이 max_tokens를 전부 소진하면 content가 None으로 올 수 있다.
    이 경우 예외 없이 빈 문자열을 반환해야 한다 (KeyError/TypeError로 죽으면 안 됨)."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)

    def fake_call(payload):
        return {"choices": [{
            "message": {"content": None},
            "finish_reason": "length",
        }]}

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)

    out = llm_handler.generate_llm_response(
        user_input="안녕", recent_conversation=[],
        inputType=llm_handler.InputTypeValue.NOTIFICATION, emotion="",
    )
    assert out == ""


def test_check_llm_backend_status_uses_health_endpoint(monkeypatch):
    """상태 체크는 1토큰 생성 핑이 아니라 GET /health로 한다.
    llama-server는 로딩 중 503을 반환하므로 ok/loading/down을 구분할 수 있다."""
    class _FakeResp:
        def __init__(self, code):
            self.status_code = code

    monkeypatch.setattr(llm_handler.requests, "get", lambda url, timeout: _FakeResp(200))
    assert llm_handler.check_llm_backend_status()["status"] == "ok"

    monkeypatch.setattr(llm_handler.requests, "get", lambda url, timeout: _FakeResp(503))
    assert llm_handler.check_llm_backend_status()["status"] == "loading"

    def raise_conn(url, timeout):
        raise llm_handler.requests.exceptions.ConnectionError("refused")

    monkeypatch.setattr(llm_handler.requests, "get", raise_conn)
    assert llm_handler.check_llm_backend_status()["status"] == "down"


def test_call_llama_server_sends_bearer_header_when_api_key_set(monkeypatch):
    """서버가 --api-key로 기동되면 llm_handler는 LLAMA_API_KEY 환경변수의 키를
    Authorization: Bearer 헤더로 보내야 한다. 키가 없으면 헤더도 없어야 한다."""
    captured = {}

    class _FakeResp:
        status_code = 200

        def raise_for_status(self):
            pass

        def close(self):
            pass

        def json(self):
            return {"choices": []}

    def fake_post(url, json=None, headers=None, timeout=None):
        captured["headers"] = headers or {}
        return _FakeResp()

    monkeypatch.setattr(llm_handler.requests, "post", fake_post)

    monkeypatch.setenv("LLAMA_API_KEY", "k123")
    llm_handler._call_llama_server({"messages": []})
    assert captured["headers"].get("Authorization") == "Bearer k123"

    monkeypatch.delenv("LLAMA_API_KEY")
    llm_handler._call_llama_server({"messages": []})
    assert "Authorization" not in captured["headers"]


# ──────────────────────────────────────────────────────────────────────────────
# 요청 종류별 KV 슬롯 고정(id_slot) — 관찰/기억 추출/알림이 채팅 캐시를 덮지 않게
# ──────────────────────────────────────────────────────────────────────────────
from Core.LlamaCpp.server_args import LLM_N_SLOTS


def _capture_payload(monkeypatch, content="응답"):
    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": content}}]}

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)
    return captured


def test_chat_slot_is_exclusive_and_all_slots_within_server_slots():
    """채팅은 슬롯 0 단독(다른 종류가 덮지 않음), 나머지는 슬롯 범위 안에서 공유."""
    others = [llm_handler.SLOT_OBSERVE, llm_handler.SLOT_MEMORY, llm_handler.SLOT_MISC]
    assert llm_handler.SLOT_CHAT == 0   # 채팅이 슬롯 0 — 가장 긴 프롬프트, 캐시 가치 최대
    assert all(s != llm_handler.SLOT_CHAT for s in others)
    assert all(0 <= s < LLM_N_SLOTS for s in [llm_handler.SLOT_CHAT] + others)


def test_chat_request_pins_chat_slot(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    captured = _capture_payload(monkeypatch)
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "")
    assert captured["req"]["id_slot"] == llm_handler.SLOT_CHAT


def test_observe_request_pins_observe_slot(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_payload, "_lora_off_override", [])
    captured = _capture_payload(monkeypatch, '{"observation": "x", "speak": false}')
    llm_handler.generate_llm_response("관찰", [], llm_handler.InputTypeValue.OBSERVE, "")
    assert captured["req"]["id_slot"] == llm_handler.SLOT_OBSERVE


def test_notification_pins_misc_slot(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    captured = _capture_payload(monkeypatch)

    llm_handler.generate_llm_response("알림", [], llm_handler.InputTypeValue.NOTIFICATION, "Neutral")
    assert captured["req"]["id_slot"] == llm_handler.SLOT_MISC


def test_memory_request_pins_memory_slot(monkeypatch):
    captured = _capture_payload(monkeypatch, "{}")
    llm_handler.run_memory_request([{"role": "user", "content": "u"}])
    assert captured["req"]["id_slot"] == llm_handler.SLOT_MEMORY


# ──────────────────────────────────────────────────────────────────────────────
# stop 토큰 — 문법 강제 JSON(json_schema) 응답은 "user:" 역할극 가드에 잘리면 안 된다
# ──────────────────────────────────────────────────────────────────────────────
def test_json_schema_request_uses_jarvis_stop_tokens(monkeypatch):
    """기억 추출(JSON 스키마)은 값 문자열에 "user:"가 섞여도 끊기지 않도록 자비스 stop을 쓴다."""
    captured = _capture_payload(monkeypatch, "{}")
    llm_handler.run_memory_request([{"role": "user", "content": "u"}])
    assert "json_schema" in captured["req"]
    assert "user:" not in captured["req"]["stop"]
    assert captured["req"]["stop"] == llm_handler.JARVIS_STOP_TOKENS


def test_plain_chat_request_keeps_user_stop_token(monkeypatch):
    """일반 채팅(자유 텍스트)은 역할극 가드 "user:"를 포함한 기본 stop을 그대로 쓴다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    captured = _capture_payload(monkeypatch)
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "")
    assert "user:" in captured["req"]["stop"]
    assert captured["req"]["stop"] == llm_handler.LLM_STOP_TOKENS


def test_build_warmup_payload_text_pins_chat_slot():
    p = llm_handler.build_warmup_payload(with_image=False)
    assert p["id_slot"] == llm_handler.SLOT_CHAT and p["max_tokens"] == 1
    assert p["messages"][-1]["role"] == "user" and isinstance(p["messages"][-1]["content"], str)


def test_build_warmup_payload_image_pins_observe_slot_and_attaches_jpeg():
    p = llm_handler.build_warmup_payload(with_image=True)
    assert p["id_slot"] == llm_handler.SLOT_OBSERVE and p["max_tokens"] == 1
    parts = p["messages"][-1]["content"]
    assert parts[0]["type"] == "image_url"
    assert parts[0]["image_url"]["url"].startswith("data:image/jpeg;base64,")
    assert parts[-1]["type"] == "text"


def test_warmup_llm_posts_text_then_image_and_swallows_errors(monkeypatch):
    seen = []
    def fake_call(payload):
        seen.append(payload["id_slot"])
        if len(seen) == 2:
            raise RuntimeError("mmproj 없음")
        return {"choices": [{"message": {"content": "ok"}}]}
    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)
    llm_handler.warmup_llm()            # 예외가 밖으로 새면 안 된다
    assert seen == [llm_handler.SLOT_CHAT, llm_handler.SLOT_OBSERVE]
