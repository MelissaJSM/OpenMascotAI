# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/ui_text.py
# 화면에 그대로 보이는 서버 문자열 표시(스펙 2026-09-15 ui-i18n §6). 서버는 한국어를 보내고 받는 쪽(웹 i18n.js t()·
# 클라 Loc.T)이 자기 영어 표로 번역한다. scripts/i18n/i18n_scan.py가 ui_str·ui_fields·ui_text의 문구 리터럴을 번역 키로
# 모으므로 문구 인자는 반드시 문자열 리터럴이다(f-string 금지 — 값은 {0} 자리표시자 + 인자).
# ui_text는 사유·예외 메시지처럼 다른 문구의 인자로 넘어가는 문구용 — args에 중첩 {tpl, args}로 실려 웹 tMeta가 번역한다.
# exc_tech·tech_value는 예외를 웹 '▸ 자세히'(tech) 원문으로 바꾼다(HTTP 상태는 번호만 — httpx·requests·urllib) — 다운로드 잡·
# 서버 업데이트가 함께 쓴다.
# 부르는 곳: 화면에 보이는 문자열을 만드는 서버 모듈 전부(Core/hardware·LlamaCpp·manager/routes·llm/providers 등).
# 의존이 없는 말단 모듈이라 어디서든 import해도 순환이 생기지 않는다.
# EN: i18n wrappers for server-generated UI strings. The server always emits Korean; ui_fields/ui_text
#     attach a {tpl, args} template beside the text so the web panel (i18n.js) and the client (Loc.T)
#     translate on their side. scripts/i18n/i18n_scan.py harvests the literal arguments as keys.
#     exc_tech/tech_value turn an exception into the raw "Details" text (tech) — HTTP errors become the status only.
# ──────────────────────────────────────────────────────────────────────────────
import re

_PLACEHOLDER = re.compile(r"\{(\d+)\}")


def ui_str(ko: str) -> str:
    """고정 문구 표시 — 값을 그대로 돌려준다(추출기가 키로 모은다)."""
    return ko


class UiText(str):
    """번역 템플릿을 함께 든 한국어 문장(ui_text가 만든다). 값은 평범한 str과 같다 — 비교·로그·JSON 직렬화가 그대로 된다.

    예외 메시지·사유처럼 다른 문구의 인자(ui_fields·ui_text)나 필드 값(ui_value)으로 넘어가는 문구에 쓴다. 인자로 넘기면
    받는 쪽이 중첩 번역하도록 args에 {"tpl", "args"}를 싣는다. + 연결·f-string·str()을 거치면 템플릿이 사라진다."""
    i18n: dict

    def __new__(cls, text: str, i18n: dict | None = None):
        """str 서브클래스라 __init__이 아닌 __new__에서 값을 만든다. i18n이 없으면 원문 자체를 템플릿(인자 없음)으로 싣는다."""
        obj = super().__new__(cls, text)
        obj.i18n = i18n if i18n is not None else {"tpl": str.__str__(obj), "args": []}
        return obj

    # copy.copy/deepcopy·pickle은 기본적으로 str 값만 복원해 i18n 속성이 사라지므로 생성자 호출로 되살린다.
    def __reduce__(self):          # copy·pickle이 템플릿을 잃지 않게
        return (UiText, (str.__str__(self), self.i18n))


def _arg_meta(a):
    """ui_fields·ui_text 인자 → 와이어 args 원소. UiText는 중첩 {"tpl", "args"}(받는 쪽이 번역), 나머지는 str."""
    return dict(a.i18n) if isinstance(a, UiText) else str(a)


def _format(tpl: str, args: tuple) -> tuple[str, list]:
    """템플릿의 {0},{1},… 자리표시자를 인자 문자열로 채운다.

    반환: (완성 한국어 문장, 와이어 args 목록). 인자 범위를 벗어난 자리표시자는 그대로 남긴다
    (str.format과 달리 예외를 내지 않는다 — 문구 실수가 응답 실패로 번지지 않게).
    """
    texts = [str.__str__(a) if isinstance(a, UiText) else str(a) for a in args]

    def sub(m):
        """re.sub 콜백 — 자리표시자 번호가 인자 범위 안이면 인자 문자열, 아니면 원문 유지."""
        i = int(m.group(1))
        return texts[i] if i < len(texts) else m.group(0)

    return _PLACEHOLDER.sub(sub, tpl), [_arg_meta(a) for a in args]


def ui_text(tpl: str, *args) -> UiText:
    """값이 끼는(또는 고정) 문구 → 템플릿을 든 문자열. 인자가 없어도 i18n을 싣는다(인자로 넘어가면 중첩 번역되도록)."""
    text, metas = _format(tpl, args)
    return UiText(text, {"tpl": tpl, "args": metas})


def ui_value(field: str, value) -> dict:
    """이미 만들어진 문구 값 → {field: 문자열, field + "_i18n": UiText면 그 템플릿, 아니면 None}.

    사유·오류가 여러 곳을 거쳐 전달될 때(레지스트리 disabled_reason → 페이로드 reason 등) 쓴다. value는 리터럴이 아니므로
    추출기 대상이 아니다 — 문구는 만든 곳의 ui_text에서 키가 된다."""
    if isinstance(value, UiText):
        return {field: str.__str__(value), f"{field}_i18n": dict(value.i18n)}
    return {field: "" if value is None else str(value), f"{field}_i18n": None}


def ui_of(payload: dict, field: str):
    """ui_fields·ui_value로 만든 페이로드의 필드 → 템플릿이 있으면 UiText, 없으면 원래 값(다른 문구의 인자로 다시 넘길 때)."""
    value = (payload or {}).get(field)
    meta = (payload or {}).get(f"{field}_i18n")
    if isinstance(value, str) and isinstance(meta, dict) and isinstance(meta.get("tpl"), str):
        return UiText(value, meta)
    return value


def ui_join(sep: str, items) -> UiText:
    """문구 목록을 sep로 이은 UiText — 각 원소를 중첩 인자로 실어 받는 쪽이 원소별로 번역한다(평문 원소도 원문 키로 조회)."""
    items = [x if isinstance(x, UiText) else UiText(str(x)) for x in items]
    tpl = sep.join("{%d}" % i for i in range(len(items)))
    text, metas = _format(tpl, tuple(items))
    return UiText(text, {"tpl": tpl, "args": metas})


def exc_text(e: BaseException) -> str:
    """예외 메시지 — ui_text로 만든 메시지면 템플릿을 보존한 UiText(str(e)는 평범한 str로 벗긴다).

    UiText는 str(e)가 그 문장 그대로일 때만 돌려준다 — KeyError의 따옴표·인자 여러 개·__str__을 고친 예외 클래스처럼
    str(e)가 다르게 꾸미면 그 형태(str(e))를 따른다."""
    text = str(e)
    if e.args and isinstance(e.args[0], UiText) and text == str.__str__(e.args[0]):
        return e.args[0]
    return text or type(e).__name__


def exc_tech(e: BaseException) -> str | UiText:
    """예외 → 웹 '▸ 자세히'(tech)에 보일 기술 원문(스펙 2026-10-13 control-panel-ui §6-2) — 기본 화면 문장에는 넣지 않는다.

    HTTP 상태가 붙은 예외(e.response.status_code가 정수 — httpx·huggingface_hub)는 "HTTP {번호}"만 싣는다(메시지에 서명
    붙은 다운로드 주소가 들어 있다). urllib의 HTTPError(업데이트 피드 등 — 상태 번호는 e.code)도 같다 — code 속성은 다른 예외도
    가질 수 있어 HTTPError인지 isinstance로만 가른다. 나머지는 "예외 이름: 메시지" 템플릿 — 우리 문장(ui_text 메시지)은
    exc_text로 템플릿째 남아 받는 쪽이 번역하고, 남의 메시지는 원문 그대로 인자로 간다. 메시지가 비면 예외 이름만.
    부르는 곳: tech_value, download_jobs.failure_reason(DownloadError 밖의 실패)."""
    import urllib.error         # 실패를 옮길 때만 — tempfile까지 끌어오는 import를 모든 프로세스의 기동 경로에 얹지 않는다

    status = getattr(getattr(e, "response", None), "status_code", None)
    if isinstance(status, int):
        return f"HTTP {status}"
    if isinstance(e, urllib.error.HTTPError):
        return f"HTTP {e.code}"
    return ui_text("{0}: {1}", type(e).__name__, exc_text(e)) if str(e) else type(e).__name__


def tech_value(e: BaseException) -> dict:
    """예외 → {"tech", "tech_i18n"}(ui_value + exc_tech) — 응답·이벤트에 **tech_value(e)로 싣는다(서버 업데이트 잡 등)."""
    return ui_value("tech", exc_tech(e))


def ui_fields(field: str, tpl: str, *args) -> dict:
    """값이 끼는 문구 → {field: 완성 한국어 문장, field + "_i18n": {"tpl", "args"} 또는 None}.

    인자가 없으면 _i18n은 None(받는 쪽은 원문으로 번역). 같은 필드를 다시 보고할 때 이전 _i18n이 병합 상태에 남지 않도록
    (DownloadJob.report의 self.last.update) 두 키를 항상 함께 준다. 인자는 str로 싣고 번역하지 않는다 — 단 UiText 인자는
    중첩 {"tpl", "args"}로 실어 받는 쪽이 번역한다."""
    text, metas = _format(tpl, args)
    return {field: text, f"{field}_i18n": {"tpl": tpl, "args": metas} if args else None}


def ui_msgs(items: list, field: str = "msg", out_field: str = "detail") -> dict:
    """ui_fields(field, …) 목록 → {out_field: " / "로 이은 한국어, out_field + "_i18n": [각 {tpl, args}]}.

    여러 검증 메시지를 한 응답에 담을 때 쓴다(웹 api.js가 detail_i18n을 읽어 조각별로 번역). 인자 없는 조각도
    tpl=원문·args=[]로 싣는다 — 받는 쪽이 목록 길이만큼 번역해 같은 구분자로 잇는다."""
    texts, i18n = [], []
    for item in items:
        texts.append(str(item[field]))
        meta = item.get(f"{field}_i18n")
        i18n.append(meta if meta else {"tpl": item[field], "args": []})
    return {out_field: " / ".join(texts), f"{out_field}_i18n": i18n}
