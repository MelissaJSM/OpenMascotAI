"""/api/llm/* (스펙 §3-2·§7-2) — 프리셋 목록, 키 삭제(스냅샷 마스킹 — 저장은 [설정 적용]의 PUT /api/config, 계획 7·8), 연결 테스트.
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


def test_api_key_delete_and_masked_in_config(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    assert c.put("/api/config", json={"API_PRESET": "openai", "API_KEY": "sk-abcdefgh"}).status_code == 200
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is True and cfg["API_KEY_HINT"] == "••••efgh"
    assert "sk-abcdefgh" not in c.get("/api/config").text
    r = c.delete("/api/llm/api-key?preset=openai")
    assert r.status_code == 200
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is False and cfg["API_KEY_HINT"] == ""


def test_api_key_delete_rejects_a_bad_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    assert c.delete("/api/llm/api-key?preset=zzz").status_code == 400


def test_config_put_rejects_a_key_with_control_chars(tmp_path, monkeypatch):
    """개행이 든 키는 requests InvalidHeader 메시지에 키가 되비쳐 /api/llm/test 오류 문자열로 새나간다 — 400(키도 설정도 그대로)."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"API_PRESET": "openai", "API_KEY": "sk-a\nb"})
    assert r.status_code == 400 and "sk-a" not in r.text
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
    """openai_responses 프리셋의 키는 openai 키와 같은 자리(스펙 §2-2) — [설정 적용]으로 저장하고 [삭제]로 지운다."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"API_PRESET": "openai_responses", "API_KEY": "sk-shared1234"})
    assert r.status_code == 200 and r.json()["api_key_saved"] is True
    assert secrets.get_api_key("openai") == "sk-shared1234"
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is True and cfg["API_KEY_HINT"] == "••••1234"
    assert c.delete("/api/llm/api-key?preset=openai_responses").status_code == 200
    assert secrets.get_api_key("openai") is None


def test_presets_listing_has_kind_and_key_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    rows = c.get("/api/llm/presets").json()["presets"]
    assert [r["key"] for r in rows] == ["openai", "openai_responses", "anthropic", "gemini", "xai", "openrouter", "custom"]
    assert rows[2]["kind"] == "anthropic" and rows[1]["key_preset"] == "openai"


# ── API 키는 [설정 적용] 때 함께(스펙 2026-10-13 control-panel-ui §5-2 — 계획 7) ─────────────────────────────────────────
def test_config_put_saves_the_typed_api_key_with_the_other_settings(tmp_path, monkeypatch):
    """[설정 적용]이 키 칸의 글을 API_KEY로 함께 보낸다 — 지금 저장하는 서비스의 키 자리(secrets.json)에 쓰고, 설정 스냅샷·응답·GET에는
    키를 싣지 않는다(힌트만). 키만 바뀌면 재시작이 필요 없다(웹은 그때 defer_restart로 보내고 서버는 바뀐 설정이 없다고 답한다)."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config?defer_restart=1", json={"API_PRESET": "openai", "API_KEY": "  sk-abcdefgh  "})
    body = r.json()
    assert r.status_code == 200 and body["api_key_saved"] is True and body["api_key_hint"] == "••••efgh"
    assert body["restart_required"] is False and body["changed_keys"] == [] and body["restart_deferred"] is False
    assert secrets.get_api_key("openai") == "sk-abcdefgh"
    assert "sk-abcdefgh" not in r.text and "sk-abcdefgh" not in c.get("/api/config").text
    assert "API_KEY" not in server_config.snapshot()
    assert c.get("/api/config").json()["config"]["API_KEY_HINT"] == "••••efgh"


def test_config_put_saves_the_key_for_the_service_it_saves(tmp_path, monkeypatch):
    """키 자리는 같은 요청이 저장하는 서비스 — 서비스를 바꾸며 넣은 키는 새 서비스의 자리로(openai_responses는 openai 자리를 같이 쓴다)."""
    c = make_client(tmp_path, monkeypatch)
    assert c.put("/api/config", json={"API_PRESET": "anthropic", "API_KEY": "sk-ant-1234"}).status_code == 200
    assert secrets.get_api_key("anthropic") == "sk-ant-1234" and secrets.get_api_key("openai") is None
    assert c.put("/api/config", json={"API_PRESET": "openai_responses", "API_KEY": "sk-resp-5678"}).status_code == 200
    assert secrets.get_api_key("openai") == "sk-resp-5678"


def test_config_put_rejects_a_key_with_spaces_and_saves_nothing(tmp_path, monkeypatch):
    """빈칸·줄바꿈이 든 키는 400 — 다른 설정도 키도 그대로(머리글에 실을 수 없는 키가 requests 오류 문장에 되비치지 않게). 사유는
    'API 설정:' 꼴이라 웹이 '외부 서비스' 카드 아래 줄에도 보인다(api_view.js showSaveProblems)."""
    c = make_client(tmp_path, monkeypatch)
    before = server_config.API.MODEL
    r = c.put("/api/config", json={"API_MODEL": "changed", "API_KEY": "sk-a b"})
    assert r.status_code == 400 and "빈칸이나 줄바꿈" in r.json()["detail"] and "sk-a b" not in r.text
    assert r.json()["detail_i18n"][0]["tpl"].startswith("API 설정: ")
    assert server_config.API.MODEL == before and secrets.has_api_key("openai") is False
    assert c.put("/api/config", json={"API_KEY": 12345}).status_code == 400      # 글이 아닌 값


def test_config_put_without_a_typed_key_keeps_the_saved_key(tmp_path, monkeypatch):
    """키 칸이 비었으면(API_KEY 없음·빈 글) 저장된 키는 그대로 — 지우기는 [삭제](DELETE /api/llm/api-key)만."""
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "sk-keep-1234")
    for body in ({"API_MODEL": "m"}, {"API_MODEL": "m", "API_KEY": ""}, {"API_MODEL": "m", "API_KEY": "   "}):
        r = c.put("/api/config", json=body)
        assert r.status_code == 200 and r.json()["api_key_saved"] is False and r.json()["api_key_hint"] == ""
    assert secrets.get_api_key("openai") == "sk-keep-1234"


def test_connection_test_uses_the_typed_key_without_saving_it(tmp_path, monkeypatch):
    """[연결 확인]은 키 칸에 넣은 키로(아직 저장 전 — 저장은 [설정 적용]) — 저장된 키가 없어도 확인되고, 넣은 키는 저장되지 않으며 응답에도
    없다. 넣은 키가 없으면 저장된 키로."""
    c = make_client(tmp_path, monkeypatch)
    seen = []

    def list_models(self):
        seen.append(self._key())
        return ["gpt-a"]

    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models", list_models)
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": "", "key": " sk-typed-1234 "})
    assert r.json()["ok"] is True and seen == ["sk-typed-1234"]
    assert secrets.has_api_key("openai") is False and "sk-typed-1234" not in r.text
    secrets.set_api_key("openai", "sk-saved-5678")
    assert c.post("/api/llm/test", json={"preset": "openai", "base_url": ""}).json()["ok"] is True
    assert seen[-1] == "sk-saved-5678", "넣은 키가 없으면 저장된 키로"


def test_connection_test_refuses_a_typed_key_with_spaces(tmp_path, monkeypatch):
    """넣은 키에 빈칸·줄바꿈이 있으면 보내지 않고 key_format(저장과 같은 모양 규칙)."""
    c = make_client(tmp_path, monkeypatch)
    called = []
    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models",
                        lambda self: called.append(1) or [])
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": "", "key": "sk-a\nb"})
    body = r.json()
    assert body["ok"] is False and body["error_code"] == "key_format" and called == []
    assert "빈칸이나 줄바꿈" in body["error"] and "sk-a" not in r.text


def test_connection_test_without_any_key_points_at_the_key_field():
    """키가 저장돼 있지 않아도 키 칸에 넣으면 확인할 수 있다 — 키가 없을 때의 문장은 '저장한 뒤'가 아니라 키 칸에 넣으라고 한다."""
    from Core.manager.routes import llm_api
    text = llm_api._TEST_FAILURES["no_key"]
    assert "API 키 칸" in text and "저장" not in text


# ── 계획 7 검토 수정 — 키는 다른 검증을 모두 지난 뒤에만, 키에 없는 글자, 키 파일에 쓰지 못할 때 ─────────────────────────────
@pytest.mark.parametrize("body", [
    {"API_KEY": "sk-valid-1234", "CONTEXT": 5},                                             # 숫자 설정 범위 밖
    {"API_KEY": "sk-valid-1234", "LLM_PROVIDER_MODE": "api", "API_MODEL": ""},              # 외부 서비스인데 모델 없음
    {"API_KEY": "sk-valid-1234", "SERVER_ACCESS_TOKEN": "x"},                               # 접속 코드는 이 경로로 쓰지 않는다
    {"API_KEY": "sk-valid-1234", "ALLOW_REMOTE": "maybe"},                                  # 다른 기기 접속 허용이 참·거짓이 아님
    {"API_KEY": "sk-valid-1234", "LLM_PROVIDER_MODE": "api", "API_MODEL": "m", "API_BASE_URL": "ftp://x"},   # 주소 규칙
    {"API_KEY": "sk-valid-1234", "TTS_REF_AUDIO_OVERRIDES": {"joy": {"path": "x.wav", "text": "", "lang": "ko"}}},   # 목소리 파일
])
def test_config_put_saves_no_key_when_another_check_rejects(tmp_path, monkeypatch, body):
    """[설정 적용]이 거부되면(400) 함께 보낸 키도 저장하지 않는다 — 키는 다른 검증을 모두 지난 뒤에만 쓴다(검토 qr7a M1·M2: 모양만 보고 바로
    저장하면 거부된 저장의 키가 남는다). 키 값은 응답에 없다."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json=body)
    assert r.status_code == 400, (body, r.text)
    assert secrets.has_api_key("openai") is False, body
    assert "sk-valid-1234" not in r.text


def test_connection_test_keeps_the_typed_key_out_of_tech(tmp_path, monkeypatch):
    """서비스 예외가 넣은 키를 되비춰도(저장된 키가 아니라 키 칸의 키) '▸ 자세히' 원문에 싣지 않는다 — 넣은 키도 저장된 키처럼 거른다
    (key_safe_tech에 넘기는 키 — 검토 qr7a M5)."""
    c = make_client(tmp_path, monkeypatch)
    typed = "typedkey0123456789abcdef"

    def boom(self):
        raise RuntimeError(f"denied for {self._key()}")

    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models", boom)
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": "", "key": typed})
    body = r.json()
    assert body["ok"] is False and typed not in r.text and body["tech"] == "RuntimeError", r.text


def test_config_put_rejects_a_key_with_characters_keys_never_contain(tmp_path, monkeypatch):
    """한글이나 보이지 않는 글자(폭 없는 빈칸 U+200B)가 든 키는 400 — 그런 글자는 키에 없고 요청 머리글에 실을 수 없다(검토 수정 — 예전에는 빈칸·
    줄바꿈만 막아 저장됐다). 다른 설정도 키도 그대로, 사유는 'API 설정:' 꼴."""
    c = make_client(tmp_path, monkeypatch)
    before = server_config.API.MODEL
    for key in ("sk-" + chr(0x200B) + "abcd1234", "sk-키abcd1234"):
        r = c.put("/api/config", json={"API_MODEL": "changed", "API_KEY": key})
        assert r.status_code == 400 and "키에 없는 글자" in r.json()["detail"] and key not in r.text, r.text
        assert r.json()["detail_i18n"][0]["tpl"].startswith("API 설정: ")
    assert server_config.API.MODEL == before and secrets.has_api_key("openai") is False


def test_connection_test_refuses_a_typed_key_with_characters_keys_never_contain(tmp_path, monkeypatch):
    """[연결 확인]도 같은 규칙 — 키에 없는 글자가 든 키는 보내지 않고 key_chars(빈칸·줄바꿈 key_format과 다른 할 일)."""
    c = make_client(tmp_path, monkeypatch)
    called = []
    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models",
                        lambda self: called.append(1) or [])
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": "", "key": "sk-" + chr(0x200B) + "abcd"})
    body = r.json()
    assert body["ok"] is False and body["error_code"] == "key_chars" and called == []
    assert "키에 없는 글자" in body["error"] and "복사해 붙여 넣으세요" in body["error"]


def test_config_put_reports_a_key_file_write_failure_plainly_and_saves_nothing(tmp_path, monkeypatch):
    """키 파일(data/secrets.json)에 쓰지 못하면(OSError — 다른 프로그램이 잡고 있음·저장 공간) 500의 쉬운 사유와 할 일, 원문은 tech에만(요청 줄
    'PUT /api/config → 500'이 기본 화면에 나오지 않게 — 검토 수정). 다른 설정도 저장하지 않고(전역·DB 그대로) 키는 응답·tech에 없다."""
    from .test_manager_app import FakeDB
    c = make_client(tmp_path, monkeypatch)

    def locked(preset, key):
        raise PermissionError(13, "Access is denied", str(tmp_path / "data" / "secrets.json.tmp"))

    monkeypatch.setattr(secrets, "set_api_key", locked)
    before_model, saved_before = server_config.API.MODEL, FakeDB.saved
    r = c.put("/api/config", json={"API_MODEL": "changed", "API_KEY": "sk-write-fails-9876"})
    body = r.json()
    assert r.status_code == 500 and body["detail"].startswith("API 설정: API 키를 저장하지 못했습니다 — ")
    assert "[설정 적용]" in body["detail"] and body["detail_i18n"][0]["tpl"] == body["detail"]
    assert body["tech"].startswith("PermissionError") and "sk-write-fails-9876" not in r.text
    assert server_config.API.MODEL == before_model and FakeDB.saved == saved_before


# ── 키 저장 길은 [설정 적용] 하나, 서비스별 키 힌트(계획 8) ─────────────────────────────────────────────────────
def test_the_old_key_save_route_is_gone(tmp_path, monkeypatch):
    """예전 [키 저장]의 길(PUT /api/llm/api-key)은 없다 — 웹은 계획 7부터 [설정 적용](PUT /api/config의 API_KEY)으로 저장하고, 캐릭터 앱·
    스크립트도 부르지 않는다. 같은 주소의 DELETE([삭제])는 그대로라 405 — 키는 저장되지 않는다."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai", "key": "sk-abcdefgh"})
    assert r.status_code == 405 and secrets.has_api_key("openai") is False
    assert c.delete("/api/llm/api-key?preset=openai").status_code == 200


def test_config_lists_the_saved_key_hint_of_every_service(tmp_path, monkeypatch):
    """GET /api/config는 서비스마다 저장된 키의 힌트를 싣는다(API_KEY_HINTS — 없으면 "") — 대화 모델 탭이 아직 저장하지 않은 서비스를 골라도
    그 서비스에 키가 있는지 바로 보인다. 키 자리를 함께 쓰는 서비스(openai_responses → openai)는 같은 힌트, 키 원문은 싣지 않는다.
    읽기 전용이라 PUT에 섞여 와도 버린다."""
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "sk-abcdefgh")
    secrets.set_api_key("anthropic", "sk-ant-9876")
    body = c.get("/api/config")
    hints = body.json()["config"]["API_KEY_HINTS"]
    assert set(hints) == set(server_config.API_PRESETS)
    assert hints["openai"] == hints["openai_responses"] == "••••efgh" and hints["anthropic"] == "••••9876"
    assert hints["gemini"] == "" and hints["custom"] == ""
    assert "sk-abcdefgh" not in body.text and "sk-ant-9876" not in body.text
    r = c.put("/api/config", json={"API_KEY_HINTS": {"gemini": "••••x"}, "API_MODEL": "m"})
    assert r.status_code == 200 and "API_KEY_HINTS" not in server_config.snapshot()
    assert c.get("/api/config").json()["config"]["API_KEY_HINTS"]["gemini"] == ""
