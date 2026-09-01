import pytest

import Core.ai.llm_handler as llm_handler
import Core.ai.llm_prompts as llm_prompts
import Core.runtime.server_config as server_config


@pytest.fixture(autouse=True)
def _autosearch_on(monkeypatch):
    """이 파일은 자동 RAG 주입 경로 자체를 검증한다 — 2026-09-02부터 기본 off라 명시적으로 켠다."""
    monkeypatch.setenv("AUTOSEARCH", "on")


def test_init_tokenizer_uses_gguf_file_argument(monkeypatch):
    """LOCATION_MODEL은 HF 토크나이저 디렉토리가 아니라 단일 .gguf 파일이므로,
    AutoTokenizer.from_pretrained에 모델 폴더와 gguf_file=파일명을 분리해서
    넘겨야 GGUF에 내장된 토크나이저를 실제로 찾아낼 수 있다.

    회귀 재현: 폴더+파일명을 이어붙인 하나의 경로만 넘기면 transformers가
    그 경로를 설정 디렉토리로 취급하다가 "not a valid JSON file" 오류로 실패한다.
    """
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(server_config.LLM, "LOCATION", "/models/gemma-4-12b")
    monkeypatch.setattr(server_config.LLM, "LOCATION_MODEL", "gemma-4-12b-it-qat-q4_0.gguf")

    captured = {}

    def fake_from_pretrained(path, *args, **kwargs):
        captured["path"] = path
        captured["gguf_file"] = kwargs.get("gguf_file")
        return object()

    monkeypatch.setattr(llm_handler.AutoTokenizer, "from_pretrained", fake_from_pretrained)

    llm_handler.init_tokenizer()

    assert captured["gguf_file"] == "gemma-4-12b-it-qat-q4_0.gguf", (
        "gguf_file 인자로 GGUF 파일명을 넘기지 않으면 GGUF 내장 토크나이저를 찾지 못한다."
    )
    assert captured["path"] == "/models/gemma-4-12b", (
        "from_pretrained의 첫 인자는 폴더+파일명을 이어붙인 경로가 아니라 모델 폴더여야 한다."
    )
    assert llm_handler.GLOBAL_TOKENIZER is not None


def test_init_tokenizer_falls_back_gracefully_on_unsupported_gguf_architecture(monkeypatch, capsys):
    """transformers가 아직 지원하지 않는 GGUF 아키텍처(예: gemma4)를 만나도
    서버가 죽지 않고 GLOBAL_TOKENIZER가 None으로 남아 기존 폴백 경로를 타야 한다."""
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(server_config.LLM, "LOCATION", "/models/gemma-4-12b")
    monkeypatch.setattr(server_config.LLM, "LOCATION_MODEL", "gemma-4-12b-it-qat-q4_0.gguf")

    def raise_unsupported(path, *args, **kwargs):
        raise ValueError("GGUF model with architecture gemma4 is not supported yet.")

    monkeypatch.setattr(llm_handler.AutoTokenizer, "from_pretrained", raise_unsupported)

    llm_handler.init_tokenizer()

    assert llm_handler.GLOBAL_TOKENIZER is None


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


def test_build_chat_messages_injects_summary_into_system(monkeypatch):
    """롤링 요약은 시스템 메시지 끝에 [과거 대화 요약] 블록으로 붙어야 한다.
    (요약은 트리밍 턴에만 바뀌므로 system에 넣어도 평상시 KV 캐시가 유지된다)"""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")

    # has_image=True 로 RAG(웹 검색) 경로를 우회한다
    messages = llm_prompts._build_chat_messages(
        "안녕", [], "", has_image=True, summary="- 사용자는 고양이를 키운다"
    )

    system = messages[0]
    assert system["role"] == "system"
    assert "[과거 대화 요약]" in system["content"]
    assert system["content"].rstrip().endswith("- 사용자는 고양이를 키운다")


def test_build_chat_messages_no_summary_block_when_empty(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    messages = llm_prompts._build_chat_messages("안녕", [], "", has_image=True, summary="")
    assert "[과거 대화 요약]" not in messages[0]["content"]


def test_run_summary_request_uses_no_think_and_low_temperature(monkeypatch):
    """요약 요청은 think 끔(chat_template_kwargs) + 낮은 temperature + 토큰 상한으로 나가야 한다."""
    captured = {}

    def fake_call(payload):
        captured.update(payload)
        return {"choices": [{"message": {"content": "- 요약 결과"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    result = llm_handler.run_summary_request(
        [{"role": "system", "content": "s"}, {"role": "user", "content": "u"}], 600
    )

    assert result == "- 요약 결과"
    assert captured["chat_template_kwargs"] == {"enable_thinking": False}
    assert captured["temperature"] == 0.2
    assert captured["max_tokens"] == 600
    assert captured["stream"] is False


def test_notification_request_caps_max_tokens(monkeypatch):
    """알림 응답은 짧아야 한다 — 동적 한도가 수천이어도 NOTIFY_MAX_TOKENS로 강제.
    (2026-08-28 실측: stock 모드가 프롬프트의 "짧게"를 무시하고 2천+ 토큰을 수 분간 생성)"""
    _set_persona(monkeypatch)
    captured = {}

    def fake_call(payload):
        captured.update(payload)
        return {"choices": [{"message": {"content": "알림 봤어요!"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    out = llm_handler.generate_llm_response(
        "카톡 알림: 회의 10분 전", [], llm_handler.InputTypeValue.NOTIFICATION, "중립")

    assert out == "알림 봤어요!"
    assert captured["max_tokens"] == server_config.LLM.NOTIFY_MAX_TOKENS
    assert captured["max_tokens"] <= 512


def _set_persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")


def test_build_observe_messages_layout(monkeypatch):
    """관찰 메시지는 [페르소나+관찰 지침 system] → [최근 발화 assistant 턴들] → [user] 순서."""
    _set_persona(monkeypatch)
    history = [
        {"role": "assistant", "content": "첫 번째 발화"},
        {"role": "assistant", "content": "두 번째 발화"},
    ]
    msgs = llm_prompts._build_observe_messages("[지금까지의 관찰 메모]\n없음", history)

    assert msgs[0]["role"] == "system"
    assert "페르소나" in msgs[0]["content"]  # 컨셉은 치환 없이 원문 그대로(변수 체계 폐기)
    assert "멜리사" in msgs[0]["content"]    # 관찰 지침 문구에 설정 기반 이름이 들어간다
    assert "[관찰 모드 지침]" in msgs[0]["content"]
    assert msgs[1] == {"role": "assistant", "content": "첫 번째 발화"}
    assert msgs[2] == {"role": "assistant", "content": "두 번째 발화"}
    assert msgs[-1]["role"] == "user"
    assert "[지금까지의 관찰 메모]" in msgs[-1]["content"]


def test_build_observe_messages_without_history(monkeypatch):
    _set_persona(monkeypatch)
    msgs = llm_prompts._build_observe_messages("메모 없음", None)
    assert [m["role"] for m in msgs] == ["system", "user"]


def test_observe_request_includes_json_schema(monkeypatch):
    """OBSERVE 모드는 문법 수준 출력 강제를 위해 json_schema를 서버로 보내야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)

    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": '{"observation": "x", "speak": false}'}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    out = llm_handler.generate_llm_response(
        user_input="관찰해줘",
        recent_conversation=[],
        inputType=llm_handler.InputTypeValue.OBSERVE,
        emotion="",
        image_paths=None,
    )

    schema = captured["req"]["json_schema"]
    assert schema["required"] == ["observation", "speak"]
    assert set(schema["properties"].keys()) == {"observation", "speak", "utterance"}
    assert out == '{"observation": "x", "speak": false}'


def test_chat_request_does_not_include_json_schema(monkeypatch):
    """일반 채팅은 자유 텍스트여야 하므로 json_schema가 없어야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(
        llm_prompts.intent_router, "classify",
        lambda text: {"label": "chat", "confidence": 1.0, "rule": "model"},
    )
    monkeypatch.setattr(
        llm_prompts, "preprocess_webrag",
        lambda **kwargs: {"best_text": ""},
    )

    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": "응답"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    llm_handler.generate_llm_response(
        user_input="안녕",
        recent_conversation=[],
        inputType=llm_handler.InputTypeValue.CHAT,
        emotion="",
    )

    assert "json_schema" not in captured["req"]
    assert captured["req"]["chat_template_kwargs"] == {"enable_thinking": False}


# ──────────────────────────────────────────────────────────────────────────────
# KoELECTRA 라우터 → RAG 분기
# ──────────────────────────────────────────────────────────────────────────────

def test_build_chat_messages_skips_search_on_chat_label(monkeypatch):
    """라우터가 chat으로 판정하면 ddgs 검색을 아예 실행하지 않아야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "chat", "confidence": 0.99, "rule": "model"})
    called = []
    monkeypatch.setattr(llm_prompts, "preprocess_webrag",
                        lambda **kw: called.append(kw) or {"best_text": "x"})

    messages = llm_prompts._build_chat_messages("심심해", [], "", has_image=False)

    assert called == [], "chat 판정인데 검색이 실행되었습니다"
    assert "[실시간 네트워크 참고 정보]" not in messages[-1]["content"]


def test_build_chat_messages_searches_with_router_category(monkeypatch):
    """라우터 판정 라벨이 그대로 ddgs 카테고리로 전달되어야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(server_config.LLM, "LLM_RAG_SEARCH_FORMAT", "지시문")
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "news", "confidence": 0.98, "rule": "model"})
    captured = {}

    def fake_webrag(**kwargs):
        captured.update(kwargs)
        return {"best_text": "### [문서 1 | DDGS News]\n- 제목: 속보"}

    monkeypatch.setattr(llm_prompts, "preprocess_webrag", fake_webrag)

    messages = llm_prompts._build_chat_messages("오늘 사건 뭐 있어?", [], "", has_image=False)

    assert captured["category"] == "news"
    assert captured["question"] == "오늘 사건 뭐 있어?"
    assert "[실시간 네트워크 참고 정보]" in messages[-1]["content"]
    assert "속보" in messages[-1]["content"]


def test_build_chat_messages_skips_router_when_image_present(monkeypatch):
    """멀티모달(이미지) 입력은 텍스트 전용 라우터를 태우지 않는다."""
    _set_persona(monkeypatch)
    called = []
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: called.append(text) or {"label": "text"})

    llm_prompts._build_chat_messages("이 사진 뭐야?", [], "", has_image=True)

    assert called == [], "이미지 입력인데 라우터가 호출되었습니다"


# ──────────────────────────────────────────────────────────────────────────────
# OpenAI 표준 계약 (프리빌드 llama-server 전환)
# ──────────────────────────────────────────────────────────────────────────────

def test_images_inlined_as_base64_data_uri(monkeypatch, tmp_path):
    """이미지는 multipart 첨부가 아니라, 마지막 user 메시지 content parts에
    base64 data URI(image_url)로 인라인되어야 한다 (llama-server 멀티모달 계약)."""
    import base64
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)

    img = tmp_path / "shot.jpg"
    img.write_bytes(b"fake-jpeg-bytes")

    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": "이미지 봤어요"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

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
    expected_b64 = base64.b64encode(b"fake-jpeg-bytes").decode("utf-8")
    assert parts[0]["type"] == "image_url"
    assert parts[0]["image_url"]["url"] == f"data:image/jpeg;base64,{expected_b64}"
    assert parts[-1]["type"] == "text"
    assert "이 사진 뭐야?" in parts[-1]["text"]


def test_missing_image_file_is_skipped_and_content_stays_text(monkeypatch):
    """이미지 경로가 전부 무효면 메시지는 문자열 content 그대로여야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)

    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": "응답"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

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
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)

    def fake_call(payload):
        return {"choices": [{
            "message": {
                "content": "최종 답변이에요.",
                "reasoning_content": "사용자가 인사를 했으니...",
            },
            "finish_reason": "stop",
        }]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    out = llm_handler.generate_llm_response(
        user_input="안녕", recent_conversation=[],
        inputType=llm_handler.InputTypeValue.NOTIFICATION, emotion="",
    )
    assert out == "최종 답변이에요."


def test_none_content_with_length_finish_reason_returns_empty_string(monkeypatch):
    """reasoning이 max_tokens를 전부 소진하면 content가 None으로 올 수 있다.
    이 경우 예외 없이 빈 문자열을 반환해야 한다 (KeyError/TypeError로 죽으면 안 됨)."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)

    def fake_call(payload):
        return {"choices": [{
            "message": {"content": None},
            "finish_reason": "length",
        }]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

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
        def raise_for_status(self):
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
# 요청 종류별 KV 슬롯 고정(id_slot) — 관찰/요약/알림이 채팅 캐시를 덮지 않게
# ──────────────────────────────────────────────────────────────────────────────
from Core.LlamaCpp.server_args import LLM_N_SLOTS


def _capture_payload(monkeypatch, content="응답"):
    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": content}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)
    return captured


def _no_rag(monkeypatch):
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "chat", "confidence": 1.0, "rule": "model"})
    monkeypatch.setattr(llm_prompts, "preprocess_webrag", lambda **kwargs: {"best_text": ""})


def test_chat_slot_is_exclusive_and_all_slots_within_server_slots():
    """채팅은 슬롯 0 단독(다른 종류가 덮지 않음), 나머지는 슬롯 범위 안에서 공유."""
    others = [llm_handler.SLOT_OBSERVE, llm_handler.SLOT_SUMMARY, llm_handler.SLOT_MISC]
    assert llm_handler.SLOT_CHAT == 0   # 채팅이 슬롯 0 — 가장 긴 프롬프트, 캐시 가치 최대
    assert all(s != llm_handler.SLOT_CHAT for s in others)
    assert all(0 <= s < LLM_N_SLOTS for s in [llm_handler.SLOT_CHAT] + others)


def test_chat_request_pins_chat_slot(monkeypatch):
    _set_persona(monkeypatch); _no_rag(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    captured = _capture_payload(monkeypatch)
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "")
    assert captured["req"]["id_slot"] == llm_handler.SLOT_CHAT


def test_observe_request_pins_observe_slot(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    captured = _capture_payload(monkeypatch, '{"observation": "x", "speak": false}')
    llm_handler.generate_llm_response("관찰", [], llm_handler.InputTypeValue.OBSERVE, "")
    assert captured["req"]["id_slot"] == llm_handler.SLOT_OBSERVE


def test_notification_pins_misc_slot(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    captured = _capture_payload(monkeypatch)

    llm_handler.generate_llm_response("알림", [], llm_handler.InputTypeValue.NOTIFICATION, "Neutral")
    assert captured["req"]["id_slot"] == llm_handler.SLOT_MISC


def test_summary_request_pins_summary_slot(monkeypatch):
    captured = _capture_payload(monkeypatch, "- 요약")
    llm_handler.run_summary_request([{"role": "user", "content": "u"}], 600)
    assert captured["req"]["id_slot"] == llm_handler.SLOT_SUMMARY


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
    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)
    llm_handler.warmup_llm()            # 예외가 밖으로 새면 안 된다
    assert seen == [llm_handler.SLOT_CHAT, llm_handler.SLOT_OBSERVE]
