"""/api/llm/* (스펙 §3-2·§7-2) — 프리셋 목록, 키 저장/삭제(스냅샷 마스킹), 연결 테스트.
(컨셉 생성은 4차부터 API 모드도 허용 — tests/manager/test_routes_character.py)"""

import pytest

import Core.runtime.server_config as server_config
from Core.llm import url_guard
from Core.runtime import secrets
from Core.runtime.ui_text import ui_text
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401


@pytest.fixture
def names(monkeypatch):
    """base_url 이름 풀이를 표로 바꾼다 — 실제 네트워크를 타지 않는다."""
    table = {"api.example.com": ["93.184.216.34"], "gpu-box": ["192.168.0.20"]}

    def fake_resolve(host, port):
        if host not in table:
            raise OSError("name not found")
        return list(table[host])

    monkeypatch.setattr(url_guard, "resolve_host", fake_resolve)
    return table


def test_presets_listing(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    rows = c.get("/api/llm/presets").json()["presets"]
    assert rows[0]["key"] == "openai" and rows[-1]["key"] == "custom"


def test_api_key_put_delete_and_masked_in_config(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai", "key": "sk-abcdefgh"})
    assert r.status_code == 200 and r.json() == {"ok": True, "preset": "openai", "hint": "••••efgh"}
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is True and cfg["API_KEY_HINT"] == "••••efgh"
    assert "sk-abcdefgh" not in c.get("/api/config").text
    r = c.delete("/api/llm/api-key?preset=openai")
    assert r.status_code == 200
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is False and cfg["API_KEY_HINT"] == ""


def test_api_key_put_rejects_empty_and_bad_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    assert c.put("/api/llm/api-key", json={"preset": "openai", "key": "  "}).status_code == 400
    assert c.put("/api/llm/api-key", json={"preset": "zzz", "key": "k"}).status_code == 400


def test_api_key_put_rejects_control_chars(tmp_path, monkeypatch):
    """개행이 든 키는 requests InvalidHeader 메시지에 키가 되비쳐 /api/llm/test 오류 문자열로 새나간다 — 400."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai", "key": "sk-a\nb"})
    assert r.status_code == 400 and "제어문자" in r.json()["detail"]
    assert secrets.has_api_key("openai") is False


def test_config_put_ignores_api_key_fields(tmp_path, monkeypatch):
    """스냅샷에 실린 마스킹 필드가 PUT으로 되돌아와도 저장 배관에 섞이지 않는다."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"API_KEY_SET": True, "API_KEY_HINT": "••••x", "API_MODEL": "m"})
    assert r.status_code == 200
    assert server_config.API.MODEL == "m"


def test_connection_test_success(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "k")
    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models",
                        lambda self: ["gpt-a", "gpt-b"])
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""})
    assert r.json() == {"ok": True, "models": ["gpt-a", "gpt-b"], "error": None, "error_i18n": None}


def test_connection_test_rejects_unknown_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.post("/api/llm/test", json={"preset": "zzz", "base_url": ""})
    assert r.status_code == 400 and "zzz" in r.json()["detail"]
    # 웹 tErr가 번역할 템플릿(스펙 2026-09-15 ui-i18n §6-3)
    assert r.json()["detail_i18n"] == [{"tpl": "알 수 없는 프리셋: {0}", "args": ["zzz"]}]


def test_connection_test_without_key(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""})
    assert r.json()["ok"] is False and "키" in r.json()["error"]
    assert r.json()["error_i18n"] is None      # 고정 문구 — 웹 tMsg가 error 원문으로 번역
    assert r.json()["error_code"] == "no_key" and r.json()["tech"] == ""


def test_connection_test_unauthorized(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "bad")
    def boom(self): raise PermissionError("API 키 거부(HTTP 401)")
    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models", boom)
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""})
    body = r.json()
    assert body["ok"] is False and body["error_code"] == "key_rejected"
    assert "401" not in body["error"] and "401" in body["tech"]          # 상태 번호는 '▸ 자세히' 원문에만


def test_config_put_rejects_custom_without_base_url(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom", "API_BASE_URL": "", "API_MODEL": "m"})
    assert r.status_code == 400 and "base_url" in r.json()["detail"]
    assert server_config.LLM.PROVIDER_MODE == "local"      # 거부면 전역 불변


def test_config_put_rejects_base_url_of_another_service(tmp_path, monkeypatch, names):
    """사용자 정의가 아닌 프리셋은 기본 호스트로만 — 다른 주소면 저장 거부(400, 전역 불변)."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai",
                                   "API_BASE_URL": "https://api.example.com/v1", "API_MODEL": "m"})
    assert r.status_code == 400 and "api.openai.com" in r.json()["detail"]
    assert r.json()["detail_i18n"][0]["args"][1] == "api.openai.com"
    assert server_config.LLM.PROVIDER_MODE == "local"


def test_config_put_rejects_plain_http_to_public_address(tmp_path, monkeypatch, names):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom",
                                   "API_BASE_URL": "http://api.example.com/v1", "API_MODEL": "m"})
    assert r.status_code == 400 and "https://" in r.json()["detail"]
    ok = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom",
                                    "API_BASE_URL": "http://gpu-box:8000/v1", "API_MODEL": "m"})
    assert ok.status_code == 200


def test_config_put_keeps_existing_base_url_that_now_breaks_the_rule(tmp_path, monkeypatch, names):
    """기존 저장값과 같은 base_url이 규칙에 걸리면 경고만 남기고 저장은 진행한다 — 무관한 설정(TTS 등)까지 막지 않는다
    (계획 §1.1 '기존 동작 유지'). 저장된 preset·base_url이 그대로일 때만. (보안 부록 S10 검토 4)"""
    c = make_client(tmp_path, monkeypatch)
    # 규칙 도입 전에 저장돼 있던 상태를 흉내 낸다(openai 프리셋에 다른 호스트).
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "api", "API_PRESET": "openai",
                          "API_BASE_URL": "https://api.example.com/v1", "API_MODEL": "m"})
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai",
                                   "API_BASE_URL": "https://api.example.com/v1", "API_MODEL": "m",
                                   "TTS_LANGUAGE": "en"})
    assert r.status_code == 200
    assert any("api.openai.com" in w for w in r.json()["warnings"])
    assert server_config.LLM.PROVIDER_MODE == "api"
    assert server_config.TTS.TTS_LANGUAGE == "en", "무관한 설정은 저장된다"


def test_config_put_still_rejects_a_changed_base_url_even_from_a_bad_saved_value(tmp_path, monkeypatch, names):
    """바뀐 base_url은 거부한다(기존 보호는 '같은 값'일 때만)."""
    c = make_client(tmp_path, monkeypatch)
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "api", "API_PRESET": "openai",
                          "API_BASE_URL": "https://api.example.com/v1", "API_MODEL": "m"})
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai",
                                   "API_BASE_URL": "https://other.example/v1", "API_MODEL": "m"})
    assert r.status_code == 400 and "api.openai.com" in r.json()["detail"]
    assert server_config.API.BASE_URL == "https://api.example.com/v1", "거부면 전역 불변"


def test_config_put_switching_to_api_does_not_keep_a_base_url_saved_in_local_mode(tmp_path, monkeypatch, names):
    """로컬 모드에서는 base_url을 검사하지 않고 저장한다 — API 모드로 바꾸는 저장에서는 그 값을 '기존값'으로 보지 않고 거부한다."""
    c = make_client(tmp_path, monkeypatch)
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "local", "API_PRESET": "openai",
                          "API_BASE_URL": "https://api.example.com/v1", "API_MODEL": "m"})
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai",
                                   "API_BASE_URL": "https://api.example.com/v1", "API_MODEL": "m"})
    assert r.status_code == 400 and "api.openai.com" in r.json()["detail"]
    assert server_config.LLM.PROVIDER_MODE == "local", "거부면 전역 불변"


def test_config_put_does_not_rewrite_an_unchanged_saved_base_url(tmp_path, monkeypatch, names):
    """바뀌지 않은 저장값은 정규화 문자열로 덮어쓰지 않는다(계획 §1.1 '기존 저장값 불변') — 무관한 설정만 저장된다."""
    c = make_client(tmp_path, monkeypatch)
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "api", "API_PRESET": "custom",
                          "API_BASE_URL": "HTTPS://Api.Example.com/v1", "API_MODEL": "m"})
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom",
                                   "API_BASE_URL": "HTTPS://Api.Example.com/v1", "API_MODEL": "m",
                                   "TTS_LANGUAGE": "en"})
    assert r.status_code == 200
    assert server_config.API.BASE_URL == "HTTPS://Api.Example.com/v1"
    assert server_config.TTS.TTS_LANGUAGE == "en"


def test_config_put_stores_the_normalized_base_url(tmp_path, monkeypatch, names):
    """통과한 새 base_url은 정규화한 문자열로 저장한다(requests가 보는 호스트와 일치)."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom",
                                   "API_BASE_URL": "HTTPS://Api.Example.com/v1#x", "API_MODEL": "m"})
    assert r.status_code == 200
    assert server_config.API.BASE_URL == "https://api.example.com/v1"


@pytest.mark.parametrize("preset,base_url,key_preset", [
    ("openai", "https://api.example.com/v1", "openai"),
    ("anthropic", "https://api.example.com", "anthropic"),
    ("custom", "http://api.example.com/v1", "custom"),
])
def test_connection_test_refuses_unsafe_base_url_without_sending_the_key(tmp_path, monkeypatch, names,
                                                                          preset, base_url, key_preset):
    """연결 테스트도 저장과 같은 base_url 검사를 먼저 한다 — 걸리면 저장된 키로 요청하지 않는다."""
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key(key_preset, "sk-secret")
    called = []
    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models",
                        lambda self: called.append(self.base_url) or ["m"])
    monkeypatch.setattr("Core.llm.providers.anthropic_native.AnthropicProvider.list_models",
                        lambda self: called.append("anthropic") or ["m"])
    r = c.post("/api/llm/test", json={"preset": preset, "base_url": base_url}).json()
    assert r["ok"] is False and r["models"] == [] and r["error"]
    assert r["error_code"] == "address" and r["tech"].startswith("API 설정")    # 저장 검사 문구는 원문으로
    assert called == []


@pytest.mark.parametrize("exc_name,code", [
    ("timeout", "timeout"), ("connection", "network"), ("http", "service_error"), ("json", "bad_response"),
])
def test_connection_test_classifies_failures_plainly(tmp_path, monkeypatch, exc_name, code):
    """연결 확인 실패는 서비스 예외 원문 대신 쉬운 분류(error_code·error) — 원문은 tech로(스펙 2026-10-13 control-panel-ui §6-2)."""
    import requests
    exc = {"timeout": requests.exceptions.ReadTimeout("read timed out"),
           "connection": ConnectionError("refused"),
           "http": RuntimeError("HTTP 500"),
           "json": RuntimeError(ui_text("응답이 JSON이 아닙니다 — base_url을 확인하세요"))}[exc_name]   # 프로바이더처럼 템플릿째
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "k")

    def boom(self):
        raise exc
    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models", boom)
    body = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""}).json()
    assert body["ok"] is False and body["models"] == [] and body["error_code"] == code
    assert str(exc) in body["tech"] and str(exc) not in body["error"]


@pytest.mark.parametrize("failure,code", [
    ("HTTP 400", "key_rejected"),          # Gemini·xAI는 틀린 키를 400으로 답한다 — GET /models에는 키 말고 보내는 값이 없다
    ("HTTP 404", "address"),               # 주소의 경로가 틀렸다(예: 끝의 /v1이 빠짐)
    ("HTTP 402", "quota"), ("HTTP 429", "quota"),
    ("HTTP 503", "service_error"),
    ("unencodable key", "key_rejected"),   # 헤더에 실을 수 없는 글자(한글 등)가 든 키
    ("missing schema", "address"), ("invalid url", "address"), ("invalid schema", "address"),   # 주소 형식 오류
    ("JSON in another message", "service_error"),   # 'JSON이 아닌 응답'은 프로바이더 템플릿으로만 가린다(부분 문자열 아님)
])
def test_connection_test_picks_advice_by_failure_kind(tmp_path, monkeypatch, failure, code):
    """HTTP 상태 번호·키 모양·주소 형식 오류로 할 일이 맞는 쉬운 사유를 고른다 — 번호·예외 원문은 tech에만(스펙 2026-10-13 §6-2)."""
    import requests
    exc = {"unencodable key": UnicodeEncodeError("latin-1", "sk-키", 3, 4, "ordinal not in range(256)"),
           "missing schema": requests.exceptions.MissingSchema("Invalid URL 'api.example.com/v1/models': No scheme supplied."),
           "invalid url": requests.exceptions.InvalidURL("Failed to parse: https://[::1/v1/models"),
           "invalid schema": requests.exceptions.InvalidSchema("No connection adapters were found for 'htps://x/v1/models'"),
           "JSON in another message": RuntimeError("upstream JSON gateway failed"),
           }.get(failure) or RuntimeError(failure)      # 프로바이더 list_models는 비200을 RuntimeError("HTTP nnn")로 올린다
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "k")

    def boom(self):
        raise exc
    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models", boom)
    body = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""}).json()
    assert body["ok"] is False and body["models"] == [] and body["error_code"] == code
    assert str(exc) in body["tech"] and str(exc) not in body["error"]


@pytest.mark.parametrize("failure,code", [
    ("header", "key_rejected"),     # 예전에 저장된 공백 섞인 키 — requests InvalidHeader가 헤더 값(Bearer 키)을 되비춘다
    ("query", "network"),           # 주소 쿼리에 넣은 키 — 연결 오류가 요청 경로·쿼리를 되비춘다
    ("echo", "service_error"),      # 모양을 모르는 키라도 저장된 키가 그대로 보이면 가린다
    ("masked", "service_error"),    # 서비스가 가린 키를 되비추는 문구(xAI "Incorrect API key provided: xa***Ab")
])
def test_connection_test_never_puts_a_key_into_tech(tmp_path, monkeypatch, failure, code):
    """키나 그 조각이 보이는 예외 메시지는 '▸ 자세히'(tech)에도 싣지 않는다 — 예외 이름만 남긴다(Core/llm/key_safety)."""
    import requests
    key = "zzPLAINsecret42"
    exc = {"header": requests.exceptions.InvalidHeader(
               "Invalid leading whitespace, reserved character(s), or return character(s) in header value: "
               f"'Bearer {key}'"),
           "query": requests.exceptions.ConnectionError(
               "HTTPSConnectionPool(host='api.openai.com', port=443): Max retries exceeded with url: "
               "/v1?key=AIzaOTHERsecret77/models"),
           "echo": RuntimeError(f"upstream refused {key}"),
           "masked": RuntimeError(f"Incorrect API key provided: {key[:2]}***{key[-2:]}. You can obtain an API key "
                                  "from the console.")}[failure]
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", key)

    def boom(self):
        raise exc
    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models", boom)
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""})
    body = r.json()
    assert body["ok"] is False and body["error_code"] == code
    assert body["tech"] == type(exc).__name__ and body["tech_i18n"] is None
    assert "secret" not in r.text.lower()


@pytest.mark.parametrize("module_name,cls_name,preset", [
    ("Core.llm.providers.openai_compat", "OpenAICompatProvider", "openai"),
    ("Core.llm.providers.anthropic_native", "AnthropicProvider", "anthropic"),
])
def test_connection_test_recognizes_the_providers_non_json_error(monkeypatch, module_name, cls_name, preset):
    """프로바이더가 JSON이 아닌 200 응답에 올리는 예외를 bad_response로 본다 — llm_api의 대조 열쇠(_NOT_JSON_TPL)가
    프로바이더 문구(ui_text 템플릿)와 어긋나면 여기서 잡힌다."""
    import importlib

    from Core.manager.routes import llm_api
    module = importlib.import_module(module_name)

    class NotJson:
        status_code = 200

        def json(self):
            raise ValueError("Expecting value: line 1 column 1 (char 0)")
    monkeypatch.setattr(module.requests, "get", lambda *a, **k: NotJson())
    provider = getattr(module, cls_name)(preset=preset, base_url="", model="", context_tokens=1)
    with pytest.raises(RuntimeError) as info:
        provider.list_models()
    assert llm_api._failure_code(info.value) == "bad_response"


def test_connection_failures_that_point_at_the_address_field_say_how_to_reach_it():
    """주소 칸(base_url)은 고급 전용(web levels.js API_BASE_URL) — 주소 칸을 가리키는 사유는 '고급 설정 보기'를 켜는 길까지
    말한다. 키 거부는 앞뒤 빈칸 없이 다시 넣으라고 안내한다(스펙 2026-10-13 control-panel-ui §4-1·§7)."""
    from Core.manager.routes import llm_api
    for code in ("address", "network", "bad_response"):
        assert "'고급 설정 보기'를 켜고" in llm_api._TEST_FAILURES[code], code
    assert "앞뒤 빈칸 없이" in llm_api._TEST_FAILURES["key_rejected"]


def test_config_put_rejects_api_mode_without_model(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": ""})
    assert r.status_code == 400 and "모델" in r.json()["detail"]


def test_config_put_local_mode_never_validates_api_fields(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "local", "API_PRESET": "custom", "API_BASE_URL": "", "API_MODEL": ""})
    assert r.status_code == 200


def test_config_put_publishes_status_when_server_stopped(tmp_path, monkeypatch):
    """서버가 꺼져 있어 재시작이 없어도 저장 직후 status를 발행한다 — UI 토글은 저장된 status를 따른다."""
    c = make_client(tmp_path, monkeypatch)
    published = []
    sup = c.app.state.supervisor
    monkeypatch.setattr(sup.bus, "publish", lambda type_, payload: published.append((type_, payload)))
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    assert r.status_code == 200 and r.json()["restarted"] is False
    statuses = [p for t, p in published if t == "status"]
    assert statuses and statuses[-1]["provider_mode"] == "api"
    assert statuses[-1]["llm_backend"]["label"].startswith("API")


# (API 모드 컨셉 생성 409 테스트는 4차에서 폐기 — API 모드 허용은 tests/manager/test_routes_character.py)


def test_api_key_routes_map_to_key_preset(tmp_path, monkeypatch):
    """openai_responses 프리셋의 키는 openai 키와 같은 자리(스펙 §2-2)."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai_responses", "key": "sk-shared1234"})
    assert r.status_code == 200 and r.json()["preset"] == "openai_responses"
    assert secrets.get_api_key("openai") == "sk-shared1234"
    server_config._apply({**server_config.snapshot(), "API_PRESET": "openai_responses"})
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is True and cfg["API_KEY_HINT"] == "••••1234"
    assert c.delete("/api/llm/api-key?preset=openai_responses").status_code == 200
    assert secrets.get_api_key("openai") is None


def test_presets_listing_has_kind_and_key_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    rows = c.get("/api/llm/presets").json()["presets"]
    assert [r["key"] for r in rows] == ["openai", "openai_responses", "anthropic", "gemini", "xai", "openrouter", "custom"]
    assert rows[2]["kind"] == "anthropic" and rows[1]["key_preset"] == "openai"
