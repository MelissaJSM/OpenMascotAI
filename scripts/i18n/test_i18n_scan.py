# ──────────────────────────────────────────────────────────────────────────────
# scripts/i18n/test_i18n_scan.py
# i18n_scan 추출기 단위 테스트 (스펙 2026-09-15 ui-i18n §7-1).
# ──────────────────────────────────────────────────────────────────────────────
import json

import pytest

import i18n_scan as s


def test_table_roundtrip_is_sorted_and_keeps_ctx(tmp_path):
    p = tmp_path / "en.json"
    s.save_table(str(p), {s.Key("열기", "폴더"): "Open folder", s.Key("설정"): "Settings", s.Key("열기"): "Open"})
    data = json.loads(p.read_text(encoding="utf-8"))
    assert [(e["ko"], e["ctx"]) for e in data["entries"]] == [("설정", ""), ("열기", ""), ("열기", "폴더")]
    assert s.load_table(str(p))[s.Key("열기", "폴더")] == "Open folder"


def test_load_table_missing_file_is_empty(tmp_path):
    assert s.load_table(str(tmp_path / "none.json")) == {}


def test_load_table_rejects_duplicates(tmp_path):
    p = tmp_path / "en.json"
    p.write_text(json.dumps({"entries": [{"ko": "a", "en": "x"}, {"ko": "a", "en": "y", "ctx": ""}]}),
                 encoding="utf-8")
    with pytest.raises(ValueError):
        s.load_table(str(p))


def test_placeholders_collects_indices():
    assert s.placeholders("{0}개 {1:F1}초") == {0, 1}
    assert s.placeholders("괄호 {이름}") == set()


def test_unity_texts_decode_escapes_and_folding():
    src = (
        '  m_text: "\\uC124\\uC815"\n'
        '  m_text: "\\uC124\\uC815\\uC744 \\uCC98\\uC74C\n'
        '    \\uC0C1\\uD0DC\\uB85C"\n'
        '    - m_Text: "\\uC5C6\\uC74C"\n'
        '  m_text: About me\n'
        '  m_text: "\\uC904\\n\\uBC14\\uAFC8"\n'
        '  m_text: "a\\\n'
        '    b"\n'
    )
    assert s.scan_unity_texts(src) == [
        (1, "설정"), (2, "설정을 처음 상태로"), (4, "없음"), (5, "About me"), (6, "줄\n바꿈"), (7, "ab"),
    ]


def test_html_texts_nodes_and_attributes_skip_script():
    src = ('<title>관리 패널</title><button title="이번 세션 동안 숨김">✕</button>\n'
           '<span>새 버전 <b></b></span><script>const x = "무시";</script><p>English</p>')
    assert s.scan_html_texts(src) == [(1, "관리 패널"), (1, "이번 세션 동안 숨김"), (2, "새 버전")]


# ── C# ──────────────────────────────────────────────────────────────────────
def cs(src):
    return s.scan_cs("X.cs", src)


def test_cs_loc_keys_ctx_ternary_and_format():
    r = cs('a.text = Loc.T("설정"); b = Loc.T("열기", ctx: "폴더"); '
           'c = Loc.T(on ? "켜짐" : "꺼짐"); d = Loc.F("{0}개 남음", n);')
    assert r.keys == {s.Key("설정"), s.Key("열기", "폴더"), s.Key("켜짐"), s.Key("꺼짐"), s.Key("{0}개 남음")}
    assert not r.violations and not r.errors


def test_cs_unwrapped_is_violation_with_line():
    r = cs('int x;\nlabel.text = "저장";\nAct("설정", run);')
    assert [(f.line, f.detail) for f in r.violations] == [(2, "저장"), (3, "설정")]


def test_cs_exempt_logs_attributes_exceptions():
    r = cs('[Tooltip("툴팁")] public int a;\n'
           'DebugLog.Verbose($"[Mic] 장치 {name} 없음");\n'
           'Debug.LogWarning("경고");\n'
           'throw new InvalidOperationException($"{x} 누락");\n'
           'UnityEngine.Debug.Log(Foo("안쪽"));')
    assert r.violations == [] and r.keys == set()


def test_cs_markers_key_and_ignore():
    r = cs('public const string DefaultLabel = "기본 (주 모니터)";   // loc-key\n'
           'var n = root.Find("Nav_기타"); // loc-ignore')
    assert r.keys == {s.Key("기본 (주 모니터)")} and not r.violations


def test_cs_interpolation_and_concat_in_loc_are_errors():
    r = cs('a = Loc.T($"{n}개"); b = Loc.T("저장 " + "완료");')
    assert len(r.errors) == 3 and not r.keys


def test_cs_verbatim_escapes_comments_and_chars():
    src = ('var a = @"경로 ""인용"""; // 주석 "무시"\n'
           'var b = "줄\\n바꿈\\u0021"; var c = \'"\'; /* "블록 주석" */ var d = Loc.T("확인");')
    r = cs(src)
    assert [f.detail for f in r.violations] == ['경로 "인용"', "줄⏎바꿈!"]
    assert r.keys == {s.Key("확인")}


def test_cs_interpolation_hole_is_scanned():
    r = cs('label.text = $"{Loc.T("부하")} {pct}%";')
    assert r.keys == {s.Key("부하")} and not r.violations


def test_cs_lambda_block_is_statement_boundary():
    r = cs('Loc.T(x, () => { label.text = "안쪽"; });')
    assert [f.detail for f in r.violations] == ["안쪽"]


# ── JS ──────────────────────────────────────────────────────────────────────
def js(src):
    return s.scan_js("x.js", src)


def test_js_t_calls_ctx_object_and_template_hole():
    r = js('el.innerHTML = `<b>${t("저장")}</b>`;\n'
           'msg(t("열기", { ctx: "폴더" }));\n'
           'label.textContent = t("설정 저장 실패: {0}", err.message);')
    assert r.keys == {s.Key("저장"), s.Key("열기", "폴더"), s.Key("설정 저장 실패: {0}")}
    assert not r.violations and not r.errors


def test_js_unwrapped_template_and_quotes_are_violations():
    r = js('showMessage(`불러올 수 없습니다: ${err.message}`);\nbtn.title = \'숨김\';')
    assert [(f.line, f.detail) for f in r.violations] == [(1, "불러올 수 없습니다: {…}"), (2, "숨김")]


def test_js_console_regex_division_and_markers():
    r = js('console.warn("경고");\n'
           'if (/설치 완료/.test(x)) {}\n'
           'const M = { "오류 발생": 1 }; // loc-key\n'
           'x.includes("설치 완료"); // loc-ignore\n'
           'const y = a / b / c;')
    assert not r.violations and r.keys == {s.Key("오류 발생")}


def test_js_interpolated_template_in_t_is_error():
    assert len(js('t(`${n}개`);').errors) == 1


# ── Python ──────────────────────────────────────────────────────────────────
def test_py_ui_helpers_keys_and_errors():
    src = ('from Core.runtime.ui_text import ui_str, ui_fields\n'
           'A = ui_str("상태: 대기")\n'
           'self.report(**ui_fields("status_text", "상태: 에러 ({0})", name))\n'
           'B = ui_str(f"{x} 실패")\n')
    r = s.scan_python("p.py", src, check_violations=False)
    assert r.keys == {s.Key("상태: 대기"), s.Key("상태: 에러 ({0})")}
    assert [f.line for f in r.errors] == [4]


def test_py_violations_skip_logs_docstrings_markers():
    src = ('"""모듈 설명"""\n'
           'import logging\n'
           'logger = logging.getLogger("x")\n'
           'def f(e):\n'
           '    """함수 설명"""\n'
           '    logger.warning("로그 %s", e)\n'
           '    print(f"출력 {e}")\n'
           '    STATUS = "오류 발생"  # loc-key\n'
           '    code = "non_korean"\n'
           '    x = "비교용"  # loc-ignore\n'
           '    self.log.info("속성 로거")\n'
           '    return {"error": f"DB 파일을 열 수 없습니다: {e}"}\n')
    r = s.scan_python("p.py", src, check_violations=True)
    assert r.keys == {s.Key("오류 발생")}
    assert [(f.line, f.detail) for f in r.violations] == [(12, "DB 파일을 열 수 없습니다: {…}")]


# ── 평가 ────────────────────────────────────────────────────────────────────
def _rs(files, violations=None, code_paths=()):
    return s.RepoScan(files=files, violations=violations or {}, errors=[], code_paths=set(code_paths))


def test_evaluate_pending_excludes_required_keys_but_not_known():
    rs = _rs({"a.cs": {"client": {s.Key("설정")}}, "b.cs": {"client": {s.Key("저장")}}})
    tables = {"client": {s.Key("저장"): "Save", s.Key("옛날"): "Old"}, "web": {}}
    rep = s.evaluate(rs, tables, {"a.cs": "pending"})
    assert rep.missing["client"] == [] and rep.empty["client"] == []
    assert rep.stale["client"] == [s.Key("옛날")]
    rep2 = s.evaluate(rs, tables, {})
    assert rep2.missing["client"] == [s.Key("설정")]


def test_evaluate_empty_translation_and_placeholder_mismatch():
    rs = _rs({"a.cs": {"client": {s.Key("{0}개"), s.Key("빈 값")}}})
    tables = {"client": {s.Key("{0}개"): "{1} items", s.Key("빈 값"): ""}, "web": {}}
    rep = s.evaluate(rs, tables, {})
    assert rep.empty["client"] == [s.Key("빈 값")]
    assert len(rep.placeholder) == 1


def test_evaluate_violations_respect_allowlist_and_flag_stale_entries(tmp_path, monkeypatch):
    monkeypatch.setattr(s, "ROOT", str(tmp_path))
    for name in ("a.cs", "b.cs", "c.cs"):
        (tmp_path / name).write_text("", encoding="utf-8")
    f = s.Finding("b.cs", 1, "저장")
    rs = _rs({}, {"a.cs": [s.Finding("a.cs", 1, "설정")], "b.cs": [f]}, code_paths={"a.cs", "b.cs", "c.cs"})
    rep = s.evaluate(rs, {"client": {}, "web": {}}, {"a.cs": "keep", "c.cs": "pending", "gone.cs": "pending"})
    assert rep.violations == [f]
    assert rep.stale_allow == ["c.cs (pending: 위반 없음 — 줄을 지운다)", "gone.cs (파일 없음)"]
    assert not rep.ok()


def test_allowlist_roundtrip(tmp_path):
    p = tmp_path / "allow.txt"
    s.save_allowlist({"b.cs": "keep", "a.unity": "pending"}, str(p))
    assert s.load_allowlist(str(p)) == {"a.unity": "pending", "b.cs": "keep"}
    p.write_text("maybe a.cs\n", encoding="utf-8")
    with pytest.raises(ValueError):
        s.load_allowlist(str(p))
