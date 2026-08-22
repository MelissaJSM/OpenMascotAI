# tests/ai/test_llm_handler_jarvis.py
import Core.ai.llm_handler as llm_handler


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
    assert "<|tool_response>" in llm_handler.JARVIS_STOP_TOKENS
    assert set(llm_handler.JARVIS_STOP_TOKENS) == set(llm_handler.LLM_STOP_TOKENS) - {"user:"}


def _capture_payload(monkeypatch, reply_message):
    sent = {}

    def fake_call(payload):
        sent.update(payload)
        return {"choices": [{"message": reply_message, "finish_reason": "stop"}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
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


def test_raw_message_strips_reasoning_from_content(monkeypatch):
    _capture_payload(monkeypatch, {"content": "<|channel>thought 생각중<channel|>결과"})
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

    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", Tok())
    monkeypatch.setattr(llm_handler, "_call_llama_server", make(sent_a))
    llm_handler._execute_llm_request([{"role": "user", "content": "x" * 100}])
    monkeypatch.setattr(llm_handler, "_call_llama_server", make(sent_b))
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

    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_handler, "_call_llama_server", make(sent_small))
    llm_handler._execute_llm_request([{"role": "user", "content": "x" * 300}], extra_prompt_tokens=1000)
    monkeypatch.setattr(llm_handler, "_call_llama_server", make(sent_big))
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
