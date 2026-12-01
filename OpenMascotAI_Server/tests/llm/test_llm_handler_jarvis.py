# tests/ai/test_llm_handler_jarvis.py
import pytest

import Core.llm.handler as llm_handler
import Core.llm.client as llm_client
import Core.llm.payload as llm_payload


@pytest.fixture(autouse=True)
def _no_lora_probe(monkeypatch):
    """기본값: LoRA 미탑재로 본다 — 테스트가 llama-server에 GET /lora-adapters를 쏘지 않게."""
    monkeypatch.setattr(llm_payload, "_lora_off_override", [])


def test_message_text_handles_none_list_and_tool_calls():
    assert llm_handler._message_text({"role": "tool", "content": None}) == ""
    assert llm_handler._message_text({"role": "user", "content": "hi"}) == "hi"
    assert llm_handler._message_text({"role": "user", "content": [
        {"type": "image_url", "image_url": {"url": "data:..."}}, {"type": "text", "text": "look"}]}) == "look"
    m = {"role": "assistant", "content": None,
         "tool_calls": [{"function": {"name": "set_volume", "arguments": "{\"level\": 30}"}}]}
    assert "set_volume" in llm_handler._message_text(m) and "30" in llm_handler._message_text(m)


def test_jarvis_stop_tokens_drop_user_prefix_only():
    assert "user:" in llm_handler.LLM_STOP_TOKENS
    assert "user:" not in llm_handler.JARVIS_STOP_TOKENS
    assert "<|endoftext|>" in llm_handler.JARVIS_STOP_TOKENS
    assert set(llm_handler.JARVIS_STOP_TOKENS) == set(llm_handler.LLM_STOP_TOKENS) - {"user:"}


def _capture_payload(monkeypatch, reply_message):
    sent = {}

    def fake_call(payload):
        sent.update(payload)
        return {"choices": [{"message": reply_message, "finish_reason": "stop"}]}

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    return sent


def test_execute_without_tools_payload_unchanged(monkeypatch):
    sent = _capture_payload(monkeypatch, {"content": "안녕"})
    out = llm_handler._execute_llm_request([{"role": "user", "content": "hi"}])
    assert out == "안녕"
    assert "tools" not in sent and "tool_choice" not in sent
    assert sent["stop"] == llm_handler.LLM_STOP_TOKENS


def test_execute_with_tools_sets_tools_choice_and_jarvis_stop(monkeypatch):
    tools = [{"type": "function", "function": {"name": "x", "description": "d", "parameters": {"type": "object", "properties": {}}}}]
    sent = _capture_payload(monkeypatch, {"content": "", "tool_calls": [{"id": "1", "function": {"name": "x", "arguments": "{}"}}]})
    msg = llm_handler._execute_llm_request([{"role": "user", "content": "hi"}], tools=tools, raw_message=True)
    assert sent["tools"] == tools and sent["tool_choice"] == "auto"
    assert sent["stop"] == llm_handler.JARVIS_STOP_TOKENS
    assert isinstance(msg, dict) and msg["tool_calls"][0]["function"]["name"] == "x"
    assert msg["content"] == ""


def test_raw_message_keeps_content_and_trims_spaces(monkeypatch):
    """생각 내용은 llama-server가 reasoning_content로 따로 돌려준다 — content는 앞뒤 공백만 정리해 그대로 싣는다."""
    _capture_payload(monkeypatch, {"content": "  결과\n", "reasoning_content": "생각중"})
    msg = llm_handler._execute_llm_request([{"role": "user", "content": "hi"}], raw_message=True)
    assert msg["content"] == "결과"


def test_extra_prompt_tokens_reduces_max_tokens(monkeypatch):
    class Tok:
        def encode(self, text):
            return [0] * len(text)

    sent_a, sent_b = {}, {}

    def make(store):
        def fake_call(payload):
            store.update(payload)
            return {"choices": [{"message": {"content": "ok"}}]}
        return fake_call

    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", Tok())
    monkeypatch.setattr(llm_client, "_call_llama_server", make(sent_a))
    llm_handler._execute_llm_request([{"role": "user", "content": "x" * 100}])
    monkeypatch.setattr(llm_client, "_call_llama_server", make(sent_b))
    llm_handler._execute_llm_request([{"role": "user", "content": "x" * 100}], extra_prompt_tokens=500)
    assert sent_b["max_tokens"] < sent_a["max_tokens"]


def test_run_jarvis_turn_uses_chat_slot_and_returns_message(monkeypatch):
    sent = _capture_payload(monkeypatch, {"content": "done"})
    msg = llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools=[], use_think=False)
    assert msg["content"] == "done"
    assert sent["id_slot"] == llm_handler.SLOT_CHAT
    assert sent["chat_template_kwargs"] == {"enable_thinking": False}


def test_message_text_ignores_malformed_tool_calls():
    m = {"role": "assistant", "content": None,
         "tool_calls": [{"id": "x", "function": "not_a_dict"}, "junk", {"function": {"name": "ok", "arguments": {"a": 1}}}]}
    t = llm_handler._message_text(m)
    assert "ok" in t and "1" in t
    assert llm_handler._message_text({"role": "assistant", "content": "c", "tool_calls": "nope"}) == "c"


def test_run_jarvis_turn_without_tools_still_uses_jarvis_stop(monkeypatch):
    sent = _capture_payload(monkeypatch, {"content": "끝"})
    llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools=[])
    assert sent["stop"] == llm_handler.JARVIS_STOP_TOKENS
    assert "tools" not in sent


def test_fallback_with_extra_prompt_tokens_accounts_for_prompt_chars(monkeypatch):
    import Core.runtime.server_config as server_config
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    sent_small, sent_big = {}, {}

    def make(store):
        def fake_call(payload):
            store.update(payload)
            return {"choices": [{"message": {"content": "ok"}}]}
        return fake_call

    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_client, "_call_llama_server", make(sent_small))
    llm_handler._execute_llm_request([{"role": "user", "content": "x" * 300}], extra_prompt_tokens=1000)
    monkeypatch.setattr(llm_client, "_call_llama_server", make(sent_big))
    llm_handler._execute_llm_request([{"role": "user", "content": "x" * 9000}], extra_prompt_tokens=1000)
    assert sent_big["max_tokens"] < sent_small["max_tokens"], "프롬프트가 길수록 응답 한도가 줄어야 한다"
    assert sent_small["max_tokens"] == int((8192 - (100 + 1000)) * 0.8)


def test_attach_images_does_not_mutate_input(tmp_path):
    img = tmp_path / "shot.jpg"
    img.write_bytes(b"\xff\xd8\xff\xd9")
    msgs = [{"role": "system", "content": "sys"}, {"role": "user", "content": "봐줘"}]
    out = llm_handler._attach_images(msgs, [str(img)])

    assert isinstance(out[-1]["content"], list), "반환된 사본에는 이미지 파트가 붙는다"
    assert msgs[-1]["content"] == "봐줘", "호출자의 messages는 그대로여야 한다(자비스 루프 재사용)"
    assert out is not msgs


def test_attach_images_without_valid_paths_returns_copy(tmp_path):
    msgs = [{"role": "user", "content": "hi"}]
    out = llm_handler._attach_images(msgs, [str(tmp_path / "nope.jpg")])
    assert out == msgs and out is not msgs


def test_fallback_without_extra_keeps_legacy_ratio(monkeypatch):
    import Core.runtime.server_config as server_config
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    sent = _capture_payload(monkeypatch, {"content": "ok"})
    llm_handler._execute_llm_request([{"role": "user", "content": "x" * 9000}])
    assert sent["max_tokens"] == int(8192 * 0.7)


def test_jarvis_turn_payload_carries_lora_scale_zero(monkeypatch):
    """use_lora 미지정(기본 False)이면 로드된 어댑터를 전부 scale 0으로 내려 보낸다."""
    monkeypatch.setattr(llm_payload, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    sent = _capture_payload(monkeypatch, {"content": "done"})
    llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools=[])
    assert sent["lora"] == [{"id": 0, "scale": 0.0}]

    sent_false = _capture_payload(monkeypatch, {"content": "done"})
    llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools=[], use_lora=False)
    assert sent_false["lora"] == [{"id": 0, "scale": 0.0}]


def test_non_jarvis_requests_never_carry_lora(monkeypatch):
    """일반 채팅·요약은 페르소나를 유지해야 하므로 lora 키가 붙지 않는다(관찰 호출은 lora_off=True로 따로 끈다 — test_llm_handler)."""
    monkeypatch.setattr(llm_payload, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    sent = _capture_payload(monkeypatch, {"content": "안녕"})
    llm_handler._execute_llm_request([{"role": "user", "content": "hi"}])
    assert "lora" not in sent

    tools = [{"type": "function", "function": {"name": "x", "description": "d",
                                               "parameters": {"type": "object", "properties": {}}}}]
    sent2 = _capture_payload(monkeypatch, {"content": "안녕"})
    llm_handler._execute_llm_request([{"role": "user", "content": "hi"}], tools=tools)
    assert "lora" not in sent2, "tools만 붙은(jarvis_turn=False) 요청도 건드리지 않는다"


def test_jarvis_turn_without_adapter_omits_lora_key(monkeypatch):
    """LoRA가 하나도 로드되지 않았으면(순정모드 등) lora 키 자체를 넣지 않는다."""
    monkeypatch.setattr(llm_payload, "_lora_off_override", [])
    sent = _capture_payload(monkeypatch, {"content": "done"})
    llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools=[])
    assert "lora" not in sent


def test_use_lora_true_keeps_startup_scale(monkeypatch):
    """use_lora=True면 override를 보내지 않아 어댑터가 기동 스케일 그대로 유지된다."""
    monkeypatch.setattr(llm_payload, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    sent = _capture_payload(monkeypatch, {"content": "done"})
    llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools=[], use_lora=True)
    assert "lora" not in sent


def test_use_lora_true_without_adapter_also_omits_lora(monkeypatch):
    monkeypatch.setattr(llm_payload, "_lora_off_override", [])
    sent = _capture_payload(monkeypatch, {"content": "done"})
    llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools=[], use_lora=True)
    assert "lora" not in sent


def test_lora_override_probes_server_once_and_caches(monkeypatch):
    """GET /lora-adapters는 한 번만 조회하고 결과를 캐시한다."""
    calls = []

    class Resp:
        def raise_for_status(self):
            pass

        def json(self):
            return [{"id": 0, "path": "a.gguf", "scale": 8.0},
                    {"id": 1, "path": "b.gguf", "scale": 1.0}]

    def fake_get(url, headers=None, timeout=None):
        calls.append(url)
        return Resp()

    llm_handler.reset_lora_override_cache()
    monkeypatch.setattr(llm_handler.requests, "get", fake_get)
    assert llm_handler._lora_off_adapters() == [{"id": 0, "scale": 0.0}, {"id": 1, "scale": 0.0}]
    assert llm_handler._lora_off_adapters() == [{"id": 0, "scale": 0.0}, {"id": 1, "scale": 0.0}]
    assert len(calls) == 1, "조회는 1회뿐이어야 한다"
    assert calls[0].endswith("/lora-adapters")
    llm_handler.reset_lora_override_cache()


def test_lora_override_falls_back_to_configured_lora(monkeypatch):
    """조회가 실패하면 기동 설정(LORA_PATH)으로 폴백한다 — 비었으면 어댑터 없음(순정)."""
    import Core.runtime.server_config as server_config

    def boom(url, headers=None, timeout=None):
        raise OSError("connection refused")

    monkeypatch.setattr(llm_handler.requests, "get", boom)
    monkeypatch.setattr(server_config.LLM, "LORA_PATH", "C:/models/persona.lora.gguf")
    llm_handler.reset_lora_override_cache()
    assert llm_handler._lora_off_adapters() == [{"id": 0, "scale": 0.0}]

    monkeypatch.setattr(server_config.LLM, "LORA_PATH", "")
    llm_handler.reset_lora_override_cache()
    assert llm_handler._lora_off_adapters() == []
    llm_handler.reset_lora_override_cache()


# ── measured_prompt_tokens — 컨텍스트 가드 실측값으로 응답 한도 계산 (스펙 2026-09-07 §2-6) ──


def test_measured_prompt_tokens_sets_max_tokens_exactly(monkeypatch):
    """측정값이 있으면 응답 한도 = 정렬 컨텍스트 − 측정값(0.8 배율 없음, 하한 256)."""
    import Core.runtime.server_config as server_config
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    sent = _capture_payload(monkeypatch, {"content": "ok"})
    llm_handler._execute_llm_request([{"role": "user", "content": "x" * 9000}],
                                     extra_prompt_tokens=1000, measured_prompt_tokens=7000)
    assert sent["max_tokens"] == 8192 - 7000
    sent2 = _capture_payload(monkeypatch, {"content": "ok"})
    llm_handler._execute_llm_request([{"role": "user", "content": "x"}], measured_prompt_tokens=8100)
    assert sent2["max_tokens"] == 256


def test_measured_prompt_tokens_keeps_image_margin(monkeypatch, tmp_path):
    import Core.runtime.server_config as server_config
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    img = tmp_path / "a.png"
    img.write_bytes(b"\x89PNG")
    sent = _capture_payload(monkeypatch, {"content": "ok"})
    llm_handler._execute_llm_request([{"role": "user", "content": "x"}], image_paths=[str(img)],
                                     measured_prompt_tokens=3000)
    assert sent["max_tokens"] == 8192 - 3000 - 2048


def test_run_and_stream_jarvis_turn_accept_measured(monkeypatch):
    import inspect
    sent = _capture_payload(monkeypatch, {"content": "ok"})
    llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools=[], measured_prompt_tokens=4000)
    assert sent["max_tokens"] > 0
    assert "measured_prompt_tokens" in inspect.signature(llm_handler.stream_jarvis_turn).parameters



def test_jarvis_turn_passes_temperature_and_tool_choice_only_when_given(monkeypatch):
    """자비스 턴 온도(config JARVIS_TEMPERATURE)·도구 강제(가드 재시도의 tool_choice=required)는 턴이 넘길 때만 싣는다(묶음 S12) —
    안 넘기면 종전처럼 llama-server 기동 온도·tool_choice auto."""
    tools = [{"type": "function", "function": {"name": "x", "description": "d", "parameters": {"type": "object", "properties": {}}}}]
    sent = _capture_payload(monkeypatch, {"content": "ok"})
    llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools)
    assert "temperature" not in sent and sent["tool_choice"] == "auto"
    sent.clear()
    llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools, temperature=0.4, tool_choice="required")
    assert sent["temperature"] == 0.4 and sent["tool_choice"] == "required"


def test_stream_jarvis_turn_payload_carries_temperature_and_tool_choice(monkeypatch):
    captured = {}

    def fake_stream(payload, cancel=None):
        captured.update(payload)
        return iter(())

    monkeypatch.setattr(llm_handler.client, "_stream_llm_sse_deltas_with_retry", fake_stream)
    tools = [{"type": "function", "function": {"name": "x", "description": "d", "parameters": {"type": "object", "properties": {}}}}]
    list(llm_handler.stream_jarvis_turn([{"role": "user", "content": "hi"}], tools, temperature=0.4, tool_choice="required"))
    assert captured["temperature"] == 0.4 and captured["tool_choice"] == "required" and captured["stream"] is True
