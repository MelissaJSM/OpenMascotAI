# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/ui_text.py
# 화면에 그대로 보이는 서버 문자열 표시(스펙 2026-09-15 ui-i18n §6). 서버는 한국어를 보내고 받는 쪽(웹 i18n.js t()·
# 클라 Loc.T)이 자기 영어 표로 번역한다. scripts/i18n/i18n_scan.py가 ui_str·ui_fields의 문구 리터럴을 번역 키로
# 모으므로 문구 인자는 반드시 문자열 리터럴이다(f-string 금지 — 값은 {0} 자리표시자 + 인자).
# ──────────────────────────────────────────────────────────────────────────────
import re

_PLACEHOLDER = re.compile(r"\{(\d+)\}")


def ui_str(ko: str) -> str:
    """고정 문구 표시 — 값을 그대로 돌려준다(추출기가 키로 모은다)."""
    return ko


def ui_fields(field: str, tpl: str, *args) -> dict:
    """값이 끼는 문구 → {field: 완성 한국어 문장, field + "_i18n": {"tpl", "args"} 또는 None}.

    인자가 없으면 _i18n은 None(받는 쪽은 원문으로 번역). 같은 필드를 다시 보고할 때 이전 _i18n이 병합 상태에 남지 않도록
    (DownloadJob.report의 self.last.update) 두 키를 항상 함께 준다. 인자는 str로 싣고 번역하지 않는다."""
    str_args = [str(a) for a in args]

    def sub(m):
        i = int(m.group(1))
        return str_args[i] if i < len(str_args) else m.group(0)

    return {field: _PLACEHOLDER.sub(sub, tpl), f"{field}_i18n": {"tpl": tpl, "args": str_args} if str_args else None}


def ui_msgs(items: list, field: str = "msg", out_field: str = "detail") -> dict:
    """ui_fields(field, …) 목록 → {out_field: " / "로 이은 한국어, out_field + "_i18n": [각 {tpl, args}]}.

    여러 검증 메시지를 한 응답에 담을 때 쓴다(웹 api.js가 detail_i18n을 읽어 조각별로 번역). 인자 없는 조각도
    tpl=원문·args=[]로 싣는다 — 받는 쪽이 목록 길이만큼 번역해 같은 구분자로 잇는다."""
    texts, i18n = [], []
    for item in items:
        texts.append(item[field])
        meta = item.get(f"{field}_i18n")
        i18n.append(meta if meta else {"tpl": item[field], "args": []})
    return {out_field: " / ".join(texts), f"{out_field}_i18n": i18n}
