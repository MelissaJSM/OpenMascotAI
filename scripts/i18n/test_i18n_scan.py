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


def test_unity_texts_prefab_instance_overrides():
    src = (
        '    - target: {fileID: 123, guid: abc, type: 3}\n'
        '      propertyPath: m_text\n'
        '      value: "\\uD3EC\\uD2B8 \\uBC88\\uD638 \\uC785\\uB825"\n'
        '      objectReference: {fileID: 0}\n'
        '    - target: {fileID: 124, guid: abc, type: 3}\n'
        '      propertyPath: m_fontSize\n'
        '      value: 18\n'
        '      objectReference: {fileID: 0}\n'
        '    - target: {fileID: 125, guid: abc, type: 3}\n'
        '      propertyPath: m_Text\n'
        '      value: "\\uC124\\uC815\\uC744 \\uCC98\\uC74C\n'
        '        \\uC0C1\\uD0DC\\uB85C"\n'
        '      objectReference: {fileID: 0}\n'
        '    - target: {fileID: 126, guid: abc, type: 3}\n'
        '      propertyPath: m_Options.m_Options.Array.data[2].m_Text\n'
        '      value: "\\uC808\\uBC18"\n'
        '    - target: {fileID: 127, guid: abc, type: 3}\n'
        "      propertyPath: m_Options.m_Options.Array.data[10].m_Text\n"
        "      value: 'it''s'\n"
        '    - target: {fileID: 128, guid: abc, type: 3}\n'
        '      propertyPath: m_Options.m_Options.Array.data[0].m_Text\n'
        '      value: Low\n'
    )
    assert s.scan_unity_texts(src) == [
        (3, "포트 번호 입력"), (11, "설정을 처음 상태로"), (16, "절반"), (19, "it's"), (22, "Low"),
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


def test_cs_attribute_names_exempt_only_as_attributes():
    r = cs('Header("모드");\n'
           'card.Tooltip("툴팁");\n'
           '[Tooltip("속성 툴팁")] public int a;\n'
           '[Header("헤더"), Tooltip("목록 툴팁")] public int b;\n'
           '[field: Tooltip("대상 지정")] public int C { get; set; }')
    assert [(f.line, f.detail) for f in r.violations] == [(1, "모드"), (2, "툴팁")]


def test_cs_exception_exempt_only_for_constructor():
    r = cs('throw new InvalidOperationException($"{x} 누락");\n'
           'Show(CreateException("사용자 메시지"));')
    assert [(f.line, f.detail) for f in r.violations] == [(2, "사용자 메시지")]


def test_cs_format_args_of_loc_are_not_keys():
    r = cs('a = Loc.F("{0} 실패", "모델"); b = Loc.F("{0} 완료", Loc.T("저장"));\n'
           'c = Loc.F("{0}/{1} 진행", Foo(1, 2), "뒤 인자"); d = Loc.T(on ? "켜짐" : "꺼짐", ctx: "스위치");')
    assert r.keys == {s.Key("{0} 실패"), s.Key("{0} 완료"), s.Key("저장"), s.Key("{0}/{1} 진행"),
                      s.Key("켜짐", "스위치"), s.Key("꺼짐", "스위치")}
    assert [(f.line, f.detail) for f in r.violations] == [(1, "모델"), (2, "뒤 인자")]
    assert not r.errors


def test_cs_format_arg_interpolation_is_violation_not_error():
    r = cs('a = Loc.F("{0} 남음", $"{n}개");')
    assert r.keys == {s.Key("{0} 남음")} and not r.errors
    assert [f.detail for f in r.violations] == ["{…}개"]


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


def test_js_format_args_of_t_are_not_keys():
    r = js('a.textContent = t("{0} 실패", "모델");\n'
           'b.textContent = t("{0} {1} 진행", [x, y].join(","), "뒤 인자");\n'
           'c.textContent = t("열기", { ctx: "폴더" });')
    assert r.keys == {s.Key("{0} 실패"), s.Key("{0} {1} 진행"), s.Key("열기", "폴더")}
    assert [(f.line, f.detail) for f in r.violations] == [(1, "모델"), (2, "뒤 인자")]
    assert not r.errors


def test_js_division_after_increment_is_not_regex():
    r = js('x = a++ / 2; el.textContent = "나눗셈 뒤";\ny = b-- / 2; el.title = "감소 뒤";')
    assert [f.detail for f in r.violations] == ["나눗셈 뒤", "감소 뒤"]


# ── CSS ─────────────────────────────────────────────────────────────────────
def test_css_content_strings_are_violations():
    src = ('.dirty::after { content: " (미적용)"; }\n'
           '/* 주석 "무시" */ .a::before { content: \'\\BBF8\\C801\\C6A9\'; }\n'
           '.b::after { content: "영어 only"; } /* loc-ignore */\n'
           '.c { font-family: "Segoe UI"; }\n'
           '.d::after { content: "이스케이프 \\"따옴표\\""; }')
    r = s.scan_css("style.css", src)
    assert [(f.line, f.detail) for f in r.violations] == [
        (1, " (미적용)"), (2, "미적용"), (5, '이스케이프 "따옴표"')]
    assert not r.keys and not r.errors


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


def test_py_only_phrase_arg_of_ui_helpers_is_wrapped():
    src = ('A = ui_str("상태: 대기")\n'
           'self.report(**ui_fields("status_text", "{0} 실패", "모델"))\n'
           'B = ui_str("{0} 남음", f"{n}개")\n')
    r = s.scan_python("p.py", src, check_violations=True)
    assert r.keys == {s.Key("상태: 대기"), s.Key("{0} 실패"), s.Key("{0} 남음")}
    assert sorted((f.line, f.detail) for f in r.violations) == [(2, "모델"), (3, "{…}개")]
    assert not r.errors


def test_py_ui_text_is_a_helper():
    src = ('raise RuntimeError(ui_text("릴리즈({0})에 자산이 없습니다", tag))\n'
           'r = ui_text(name)\n')
    r = s.scan_python("p.py", src, check_violations=True)
    assert r.keys == {s.Key("릴리즈({0})에 자산이 없습니다")}
    assert not r.violations
    assert [f.line for f in r.errors] == [2]


def test_server_checks_violations_scope():
    assert s.server_checks_violations("OpenMascotAI_Server/Core/manager/downloads.py")
    assert s.server_checks_violations("OpenMascotAI_Server/Core/manager/routes/system.py")
    assert s.server_checks_violations("OpenMascotAI_Server/Core/manager/update/service.py")
    assert s.server_checks_violations("OpenMascotAI_Server/Core/runtime/essential_check.py")
    assert s.server_checks_violations("OpenMascotAI_Server/Core/ai/providers/openai_compat.py")
    assert s.server_checks_violations("OpenMascotAI_Server/Core/hardware/gpu_roles.py")
    # Core/** 전체 — manager 밖에서도 웹 화면으로 가는 문구가 있다(vram_estimate notes·backend_select 사유 등)
    assert s.server_checks_violations("OpenMascotAI_Server/Core/hardware/vram_estimate.py")
    assert s.server_checks_violations("OpenMascotAI_Server/Core/LlamaCpp/backend_select.py")
    assert s.server_checks_violations("OpenMascotAI_Server/Core/ai/llm_prompts.py")
    assert s.server_checks_violations("OpenMascotAI_Server/Core/managers.py")
    assert not s.server_checks_violations("OpenMascotAI_Server/Core/manager/notes.txt")
    assert not s.server_checks_violations("OpenMascotAI_Server/openmascotai.py")
    assert not s.server_checks_violations("OpenMascotAI_Server/tests/manager/test_download_jobs.py")
    assert not hasattr(s, "SERVER_UI_EXTRA_FILES")


def test_gpu_role_names_go_to_the_web_table_only():
    # 캐릭터 앱은 서버의 GPU 용도 값('감정분석')을 Layout/GpuCardFormat.RoleName으로 쉬운 이름으로 바꿔 보인다 — 그 서버 키는 관리 패널 표에만
    # (캐릭터 앱 C9 — C4cd 검토 후속 M4: 클라 표에 죽은 키로 남아 정적 게이트 기준치를 지우지 못하게 했다)
    assert s.SERVER_TABLES.get("OpenMascotAI_Server/Core/hardware/gpu_roles.py", ("web",)) == ("web",)
    assert all("client" not in tables for tables in s.SERVER_TABLES.values()), "서버 파일의 키를 캐릭터 앱 표에 넣지 않는다"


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


def test_main_switches_a_cp949_console_to_utf8_first(monkeypatch):
    """한국어 Windows 콘솔(cp949)에서 sync가 '−'(빼기 기호)를 찍다 UnicodeEncodeError로 죽던 것 — 클라 표만 저장하고 웹 표는 남기지
    못했다(관리 패널 5a 구현자 메모, 그동안 PYTHONIOENCODING=utf-8로 비켜 갔다). main은 저장소를 읽기 전에 표준 출력을 UTF-8로 바꾼다."""
    import io
    import sys

    console = io.TextIOWrapper(io.BytesIO(), encoding="cp949")
    monkeypatch.setattr(sys, "stdout", console)

    class Stop(Exception):
        pass

    def stop():
        raise Stop

    monkeypatch.setattr(s, "scan_repo", stop)     # 바꾸는 때만 본다 — 저장소를 읽거나 표를 쓰지 않는다
    with pytest.raises(Stop):
        s.main(["sync"])
    assert console.encoding.replace("-", "").lower() == "utf8"
    print("web: +1 −2 → 3개")                     # cp949로는 '−'를 쓸 수 없다 — 바꾼 뒤에는 그대로 찍힌다
