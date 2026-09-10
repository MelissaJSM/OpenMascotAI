# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_oneshot.py
# Core/ai/providers/oneshot.complete_once — 활성 프로바이더로 비스트리밍 1회(스펙 4차 §4-1).
# HTTP 경로·retry_payload 사다리(최대 RETRY_MAX)·포기·401/403·키 없음·own_transport·전송 전환·llm_handler 미의존.
# ──────────────────────────────────────────────────────────────────────────────
import dataclasses

import pytest
import requests

import Core.runtime.server_config as sc
from Core.ai.providers import base, oneshot, registry


@pytest.fixture
def api_mode(monkeypatch):
    snap = sc.snapshot()
    sc._apply({**snap, "LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "gpt-x", "API_CONTEXT_TOKENS": 32000})
    registry.reset()
    monkeypatch.setattr("Core.runtime.secrets.get_api_key", lambda preset: "sk-test")
    yield
    sc._apply(snap)
    registry.reset()


class _Resp:
    def __init__(self, status, body):
        self.status_code = status
        self._body = body
        self.text = str(body)

    def json(self):
        return self._body

    def raise_for_status(self):
        if self.status_code >= 400:
            err = requests.HTTPError(f"HTTP {self.status_code}")
            err.response = self
            raise err

    def close(self):
        pass


def _ok(text="컨셉 본문"):
    return _Resp(200, {"choices": [{"message": {"role": "assistant", "content": text}, "finish_reason": "stop"}]})


def test_complete_once_http_path_sends_transformed_payload(api_mode, monkeypatch):
    sent = []
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: sent.append((url, kw)) or _ok())
    out = oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=1024, timeout=30)
    assert out == "컨셉 본문"
    url, kw = sent[0]
    assert url.endswith("/chat/completions") and kw["headers"]["Authorization"] == "Bearer sk-test"
    body = kw["json"]
    assert body["model"] == "gpt-x" and body["stream"] is False and "_purpose" not in body
    assert body["max_tokens"] <= 1024 and kw["timeout"] == 30


def test_complete_once_retries_with_retry_payload_up_to_three(api_mode, monkeypatch):
    p = registry.active()
    calls = []
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: calls.append(kw["json"]) or (_Resp(400, {"error": {"message": "x"}}) if len(calls) < 3 else _ok("ok")))
    monkeypatch.setattr(type(p), "retry_payload", lambda self, err, payload: {**payload, "retried": len(calls)})
    assert oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5) == "ok"
    assert len(calls) == 3 and calls[2]["retried"] == 2


def test_complete_once_gives_up_after_retry_max(api_mode, monkeypatch):
    p = registry.active()
    calls = []
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: calls.append(1) or _Resp(400, {"error": {"message": "x"}}))
    monkeypatch.setattr(type(p), "retry_payload", lambda self, err, payload: dict(payload))
    with pytest.raises(RuntimeError, match="재시도"):
        oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)
    assert len(calls) == oneshot.RETRY_MAX + 1


def test_complete_once_no_retry_when_provider_returns_none(api_mode, monkeypatch):
    calls = []
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: calls.append(1) or _Resp(400, {"error": {"message": "context too long"}}))
    with pytest.raises(RuntimeError, match="HTTP 400"):
        oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)
    assert len(calls) == 1


def test_complete_once_5xx_raises_without_retry(api_mode, monkeypatch):
    calls = []
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: calls.append(1) or _Resp(500, {"error": {"message": "boom"}}))
    with pytest.raises(RuntimeError, match="HTTP 500"):
        oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)
    assert len(calls) == 1


@pytest.mark.parametrize("status", [401, 403])
def test_complete_once_unauthorized(api_mode, monkeypatch, status):
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: _Resp(status, {"error": "bad key"}))
    with pytest.raises(base.LLMUnauthorized):
        oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)


def test_complete_once_non_json_200_raises(api_mode, monkeypatch):
    class _Html(_Resp):
        def json(self):
            raise ValueError("not json")
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: _Html(200, "<html>login</html>"))
    with pytest.raises(RuntimeError, match="JSON"):
        oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)


def test_complete_once_strips_unclosed_think_on_http_path(api_mode, monkeypatch):
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: _ok("앞말 <think>생각이 잘림"))
    assert oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5) == "앞말"


def test_complete_once_passes_temperature(api_mode, monkeypatch):
    sent = []
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: sent.append(kw["json"]) or _ok())
    oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5, temperature=0.3)
    assert sent[0]["temperature"] == 0.3


def test_complete_once_calls_secrets_once(api_mode, monkeypatch):
    lookups = []
    monkeypatch.setattr("Core.runtime.secrets.get_api_key", lambda preset: lookups.append(preset) or "sk-test")
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: _ok())
    oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)
    assert len(lookups) == 1


def test_complete_once_anthropic_real_instance_uses_complete(monkeypatch):
    # 회귀: Anthropic CAPS는 http_retry=False·own_transport=True — 로컬 가드가 이를 막으면 안 된다(실제 AnthropicProvider 경로)
    snap = sc.snapshot()
    sc._apply({**snap, "LLM_PROVIDER_MODE": "api", "API_PRESET": "anthropic", "API_MODEL": "claude-x", "API_CONTEXT_TOKENS": 32000})
    registry.reset()
    try:
        monkeypatch.setattr("Core.runtime.secrets.get_api_key", lambda preset: "sk-ant-test")
        p = registry.active()
        assert type(p).__name__ == "AnthropicProvider" and p.capabilities.own_transport and not p.capabilities.http_retry
        seen = {}

        def fake_complete(self, payload, purpose, cancel=None, timeout=None):
            seen["purpose"] = purpose; seen["payload"] = payload; seen["timeout"] = timeout
            return {"choices": [{"message": {"content": "클로드 본문"}, "finish_reason": "stop"}]}
        monkeypatch.setattr(type(p), "complete", fake_complete)
        monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: pytest.fail("Anthropic은 own_transport — HTTP 없음"))
        assert oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5) == "클로드 본문"
        assert seen["purpose"] == base.PURPOSE_CONCEPT and "_purpose" not in seen["payload"]
        assert seen["timeout"] == 5          # own_transport에도 타임아웃 전달(SDK 재전송·중복 과금 방지)
    finally:
        sc._apply(snap)
        registry.reset()


def test_complete_once_rejects_local_mode(monkeypatch):
    # conftest autouse 픽스처가 로컬 모드로 강제한 상태 그대로 — HTTP도, llm_handler 지연 import도 없어야 한다
    import sys
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: pytest.fail("로컬 모드에서 HTTP가 나가면 안 된다"))
    already_loaded = "Core.ai.llm_handler" in sys.modules
    with pytest.raises(RuntimeError, match="API 모드 전용"):
        oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)
    if not already_loaded:
        assert "Core.ai.llm_handler" not in sys.modules


def test_complete_once_missing_key_raises_before_http(api_mode, monkeypatch):
    monkeypatch.setattr("Core.runtime.secrets.get_api_key", lambda preset: None)
    registry.reset()
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: pytest.fail("HTTP가 나가면 안 된다"))
    with pytest.raises(base.LLMUnauthorized):
        oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)


def test_complete_once_own_transport_uses_complete(api_mode, monkeypatch):
    p = registry.active()
    seen = {}

    def fake_complete(self, payload, purpose, cancel=None, timeout=None):
        seen["purpose"] = purpose; seen["payload"] = payload; seen["timeout"] = timeout
        return {"choices": [{"message": {"content": "<think>x</think>본문"}}]}
    monkeypatch.setattr(type(p), "complete", fake_complete)
    monkeypatch.setattr(p, "capabilities", dataclasses.replace(p.capabilities, own_transport=True))
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: pytest.fail("own_transport면 HTTP 없음"))
    assert oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=7) == "본문"
    assert seen["purpose"] == base.PURPOSE_CONCEPT and "_purpose" not in seen["payload"]
    assert seen["timeout"] == 7


def test_complete_once_switch_transport_falls_back_to_complete(api_mode, monkeypatch):
    p = registry.active()
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: _Resp(400, {"error": {"message": "use /v1/responses"}}))

    def switch(self, err, payload):
        self.capabilities = dataclasses.replace(self.capabilities, own_transport=True)
        raise base.LLMSwitchTransport()
    monkeypatch.setattr(type(p), "retry_payload", switch)
    monkeypatch.setattr(type(p), "complete",
                        lambda self, payload, purpose, cancel=None, timeout=None: {"choices": [{"message": {"content": "via responses"}}]})
    assert oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5) == "via responses"


def test_purpose_concept_registered():
    from Core.ai.providers.openai_compat import API_MAX_TOKENS
    assert base.PURPOSE_CONCEPT == "concept" and API_MAX_TOKENS[base.PURPOSE_CONCEPT] == 2048


def test_oneshot_does_not_import_llm_handler():
    import subprocess, sys
    code = ("import sys; from Core.ai.providers import oneshot; "
            "assert 'Core.ai.llm_handler' not in sys.modules; print('ok')")
    out = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True, cwd=".")
    assert out.returncode == 0 and "ok" in out.stdout, out.stderr[-500:]
