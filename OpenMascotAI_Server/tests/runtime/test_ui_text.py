"""Core.runtime.ui_text — 화면 문자열 표시 헬퍼(스펙 2026-09-15 ui-i18n §6, 계획 스펙 대비 조정 8)."""
from Core.runtime.ui_text import ui_fields, ui_msgs, ui_str


def test_ui_str_returns_value():
    assert ui_str("상태: 대기") == "상태: 대기"


def test_ui_fields_formats_and_attaches_template():
    assert ui_fields("status_text", "상태: 에러 ({0})", "TimeoutError") == {
        "status_text": "상태: 에러 (TimeoutError)",
        "status_text_i18n": {"tpl": "상태: 에러 ({0})", "args": ["TimeoutError"]},
    }


def test_ui_fields_without_args_clears_template():
    assert ui_fields("status_text", "상태: 대기") == {"status_text": "상태: 대기", "status_text_i18n": None}


def test_ui_fields_stringifies_args_and_keeps_unknown_placeholders_and_braces():
    out = ui_fields("detail", "{0}개 {1} {{json}}", 3)
    assert out["detail"] == "3개 {1} {{json}}"
    assert out["detail_i18n"] == {"tpl": "{0}개 {1} {{json}}", "args": ["3"]}


def test_ui_msgs_joins_messages_and_keeps_each_template():
    items = [ui_fields("msg", "참조 음성[{0}]: 파일이 없습니다", "joy"), ui_fields("msg", "API 설정: 모델 ID가 비어 있습니다")]
    assert ui_msgs(items) == {
        "detail": "참조 음성[joy]: 파일이 없습니다 / API 설정: 모델 ID가 비어 있습니다",
        "detail_i18n": [{"tpl": "참조 음성[{0}]: 파일이 없습니다", "args": ["joy"]},
                        {"tpl": "API 설정: 모델 ID가 비어 있습니다", "args": []}],
    }


# ── 인자로 넘기는 번역 문구(ui_text) — 예외 메시지·사유가 다른 문구의 인자·필드 값이 될 때 ─────────
from Core.runtime.ui_text import UiText, exc_text, ui_text, ui_value  # noqa: E402


def test_ui_text_is_str_with_template():
    v = ui_text("NVIDIA 드라이버 {0} 이상 필요", "580.65")
    assert isinstance(v, str) and isinstance(v, UiText)
    assert v == "NVIDIA 드라이버 580.65 이상 필요"
    assert v.i18n == {"tpl": "NVIDIA 드라이버 {0} 이상 필요", "args": ["580.65"]}
    assert ui_text("CUDA 미설치").i18n == {"tpl": "CUDA 미설치", "args": []}


def test_ui_fields_nests_ui_text_args():
    reason = ui_text("이번 릴리즈({0})에 {1} 자산이 없습니다", "b100", "cudart")
    out = ui_fields("status_text", "상태: 최신 버전 확인 실패 — {0}", reason)
    assert out["status_text"] == "상태: 최신 버전 확인 실패 — 이번 릴리즈(b100)에 cudart 자산이 없습니다"
    assert out["status_text_i18n"] == {
        "tpl": "상태: 최신 버전 확인 실패 — {0}",
        "args": [{"tpl": "이번 릴리즈({0})에 {1} 자산이 없습니다", "args": ["b100", "cudart"]}],
    }


def test_ui_text_nests_ui_text_args():
    inner = ui_text("GPU UUID 없음")
    v = ui_text("CUDA 실패로 폴백: {0}", inner)
    assert v == "CUDA 실패로 폴백: GPU UUID 없음"
    assert v.i18n == {"tpl": "CUDA 실패로 폴백: {0}", "args": [{"tpl": "GPU UUID 없음", "args": []}]}


def test_ui_value_carries_template_of_ui_text_only():
    assert ui_value("reason", ui_text("{0}개", 3)) == {"reason": "3개", "reason_i18n": {"tpl": "{0}개", "args": ["3"]}}
    assert ui_value("reason", "평문") == {"reason": "평문", "reason_i18n": None}
    assert ui_value("reason", None) == {"reason": "", "reason_i18n": None}
    assert type(ui_value("reason", ui_text("고정"))["reason"]) is str      # JSON에는 평범한 문자열로


def test_exc_text_keeps_ui_text_argument():
    e = RuntimeError(ui_text("릴리즈({0}) 없음", "b1"))
    assert isinstance(exc_text(e), UiText) and exc_text(e).i18n["args"] == ["b1"]
    assert exc_text(ValueError("plain")) == "plain" and not isinstance(exc_text(ValueError("plain")), UiText)
    assert exc_text(KeyError()) == "KeyError"


def test_exc_text_follows_custom_str():
    """예외 클래스가 __str__로 꾸민 메시지는 str(e) 그대로 — args[0]만 꺼내 따옴표·코드·나머지 인자를 잃지 않는다."""
    assert exc_text(KeyError("gpu_id")) == "'gpu_id'"
    assert exc_text(OSError(2, "No such file")) == "[Errno 2] No such file"

    class Coded(Exception):
        def __str__(self):
            return f"E42: {self.args[0]}"

    e = Coded(ui_text("고정"))
    assert exc_text(e) == "E42: 고정" and not isinstance(exc_text(e), UiText)
    assert exc_text(KeyError(ui_text("고정"))) == "'고정'"
    assert exc_text(RuntimeError(ui_text("고정"), "extra")) == str(RuntimeError("고정", "extra"))


def test_ui_msgs_keeps_nested_args():
    items = [ui_fields("msg", "{0}: 파일이 없습니다", ui_text("참조 음성[{0}]", "joy"))]
    assert ui_msgs(items)["detail_i18n"] == [
        {"tpl": "{0}: 파일이 없습니다", "args": [{"tpl": "참조 음성[{0}]", "args": ["joy"]}]}]


def test_ui_text_survives_copy_and_pickle():
    import copy
    import pickle
    v = ui_text("{0}개", 3)
    for c in (copy.deepcopy(v), pickle.loads(pickle.dumps(v)), copy.deepcopy({"x": [v]})["x"][0]):
        assert isinstance(c, UiText) and c == "3개" and c.i18n == v.i18n


def test_ui_of_restores_ui_text_from_payload():
    from Core.runtime.ui_text import ui_of
    p = {"status": "down", **ui_fields("detail", "API 키 거부(HTTP {0})", 401)}
    v = ui_of(p, "detail")
    assert isinstance(v, UiText) and v == "API 키 거부(HTTP 401)" and v.i18n["args"] == ["401"]
    assert ui_of({"detail": "raw"}, "detail") == "raw" and not isinstance(ui_of({"detail": "raw"}, "detail"), UiText)
    assert ui_of({}, "detail") is None


def test_ui_join_nests_each_item():
    from Core.runtime.ui_text import ui_join
    v = ui_join("·", ["LLM", ui_text("감정분석")])
    assert v == "LLM·감정분석"
    assert v.i18n == {"tpl": "{0}·{1}", "args": [{"tpl": "LLM", "args": []}, {"tpl": "감정분석", "args": []}]}


# ── 예외 → '▸ 자세히'(tech) 원문 — exc_tech·tech_value(스펙 2026-10-13 control-panel-ui §6-2) ─────────────────
def test_exc_tech_keeps_our_template_and_passes_foreign_messages_through():
    """우리 문장(ui_text 메시지)은 템플릿째 남아 받는 쪽이 번역하고, 남의 메시지는 원문 그대로 인자로 — 메시지가 비면 예외 이름만."""
    from Core.runtime.ui_text import exc_tech
    ours = exc_tech(RuntimeError(ui_text("이번 릴리즈({0})에 {1} 자산이 없습니다", "b1", "cudart")))
    assert ours == "RuntimeError: 이번 릴리즈(b1)에 cudart 자산이 없습니다"
    assert isinstance(ours, UiText) and ours.i18n == {"tpl": "{0}: {1}", "args": [
        "RuntimeError", {"tpl": "이번 릴리즈({0})에 {1} 자산이 없습니다", "args": ["b1", "cudart"]}]}
    foreign = exc_tech(OSError("dns"))
    assert foreign == "OSError: dns" and foreign.i18n == {"tpl": "{0}: {1}", "args": ["OSError", "dns"]}
    assert exc_tech(TimeoutError()) == "TimeoutError" and not isinstance(exc_tech(TimeoutError()), UiText)


def test_exc_tech_gives_only_the_http_status():
    """HTTP 상태가 붙은 예외(e.response.status_code)는 "HTTP {번호}"만 — 메시지에 든 서명 붙은 주소가 '▸ 자세히'로 새지 않게.
    응답이 없는 상태 오류는 예외 이름과 메시지로."""
    import httpx
    from Core.runtime.ui_text import exc_tech
    url = "https://cdn.example/a.zip?X-Amz-Signature=secret"
    req = httpx.Request("GET", url)
    e = httpx.HTTPStatusError(f"Client error '404 Not Found' for url '{url}'", request=req,
                              response=httpx.Response(404, request=req))
    assert exc_tech(e) == "HTTP 404" and not isinstance(exc_tech(e), UiText)
    assert exc_tech(httpx.HTTPStatusError("404", request=None, response=None)) == "HTTPStatusError: 404"


def test_exc_tech_gives_only_the_status_of_a_urllib_http_error():
    """urllib의 HTTPError(업데이트 피드 등 — 상태 번호는 e.code)도 "HTTP {번호}"만. code 속성은 다른 예외도 가질 수 있어
    HTTPError인지 isinstance로만 가른다 — code만 있는 다른 예외는 "예외 이름: 메시지" 그대로."""
    import urllib.error
    from Core.runtime.ui_text import exc_tech
    e = urllib.error.HTTPError("https://api.example/repos/x/releases/latest", 403, "rate limit exceeded", {}, None)
    assert exc_tech(e) == "HTTP 403" and not isinstance(exc_tech(e), UiText)

    class Coded(Exception):
        code = 403

    assert exc_tech(Coded("not http")) == "Coded: not http"
    assert exc_tech(SystemExit(2)) == "SystemExit: 2"


def test_tech_value_is_the_tech_field_pair():
    """tech_value(e) = ui_value("tech", exc_tech(e)) — 응답·이벤트에 **tech_value(e)로 싣는다(tech_i18n은 템플릿 또는 None)."""
    from Core.runtime.ui_text import tech_value
    assert tech_value(RuntimeError(ui_text("sha256 불일치"))) == {
        "tech": "RuntimeError: sha256 불일치",
        "tech_i18n": {"tpl": "{0}: {1}", "args": ["RuntimeError", {"tpl": "sha256 불일치", "args": []}]}}
    assert tech_value(TimeoutError()) == {"tech": "TimeoutError", "tech_i18n": None}
    assert type(tech_value(ValueError("x"))["tech"]) is str          # JSON에는 평범한 문자열로
