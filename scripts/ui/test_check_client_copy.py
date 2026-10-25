# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_check_client_copy.py
# 캐릭터 앱 문구 정적 게이트(check_client_copy.py, 스펙 2026-10-16 character-app-ui §10-1 다) — 판정 함수와 저장소 게이트(기준치 모드).
# 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q
# 게이트가 실패하면 메시지의 할 일대로 — 새 위반은 문구를 고치고(고급 전용·사용자 데이터 틀이면 client_copy_gate.json exceptions에 근거와 함께),
# 고쳐진 항목은 python scripts/ui/check_client_copy.py --prune.
# EN: Unit tests for the client copy gate helpers plus the repository gate in baseline mode.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import check_client_copy as g
import check_simple_view as simple


@pytest.fixture(scope="module")
def terms():
    return simple.load_terms()


def test_old_names_are_found_once_each():
    assert g.old_name_rules("설정의 기타 탭 '단축키'와 로그창, 로그 창") == ["old-etc-tab", "old-log-window"]
    assert g.old_name_rules("서버 관리 창에서 · 서버 관리 화면 · 서버관리패널") == ["old-server-admin"]
    assert g.old_name_rules("30분 조용히 · 1시간 조용히") == ["old-snooze"]
    assert g.old_name_rules("About me / About Me") == ["old-about-me"]
    assert g.old_name_rules("대화 기록 · 일반 탭 · 접속 코드") == []


@pytest.mark.parametrize("text, hit", [
    ("서버에 연결할 수 없습니다.", True),
    ("시작합니다…", True),
    ("확인했습니다\n다음 줄", True),
    ("\"설정을 바꿨습니다\"", True),
    ("종료 하시겠습니까?", True),       # C1 검토 후속 I1 — 합니다체 물음
    ("확인했습니까", True),
    ("서버를 켜는 중이에요…", False),
    ("다니다가 멈췄어요", False),
    ("서버가 꺼져 있으니까 켜 주세요", False),   # 이어지는 말의 '…니까'(까닭)는 물음이 아니다
    ("켜 두었으니까, 기다려 주세요", False),
    ("", False),
])
def test_hamnida_style(text, hit):
    assert g.is_hamnida(text) is hit


def test_write_baseline_needs_force_once_a_baseline_exists():
    """C1 검토 후속 M1 — 기준치가 있으면 --write-baseline만으로는 덮어쓰지 않는다(그사이 생긴 새 위반이 기준치에 묻힌다)."""
    assert g.baseline_writable({"baseline": [], "exceptions": []}, force=False)
    assert g.baseline_writable({}, force=False)
    assert not g.baseline_writable({"baseline": ["haeyo|ko|hamnida||a"], "exceptions": []}, force=False)
    assert g.baseline_writable({"baseline": ["haeyo|ko|hamnida||a"], "exceptions": []}, force=True)


def test_dev_name_rules_catch_the_honorific_but_not_the_developer_credit():
    """⑤(점검 R7) — 말풍선 대사가 모든 사용자를 개발자 이름으로 불렀다. 정보 탭의 개발자 표기는 걸리지 않는다."""
    assert g.dev_name_rules("멜리사님! 서버가 꺼졌어요", "Melissa! The server is off") == [("dev-name-ko", "ko"), ("dev-name-en", "en")]
    assert g.dev_name_rules("멜리사 님, 안녕", "") == [("dev-name-ko", "ko")]
    assert g.dev_name_rules("개발: 멜리사J (MelissaJSM)", "Developer: MelissaJ (MelissaJSM)") == []
    assert g.dev_name_rules("서버와 연결이 끊겼어요.", "Lost the connection to the server.") == []


def test_check_texts_kinds(terms):
    texts = [
        g.Text("VAD 모델이 없습니다.", "", "No VAD model.", frozenset({g.CLIENT + "Intro/Model/IntroFlowModel.cs"})),
        g.Text("VAD 켜짐! 멜리사님", "", "VAD on!", frozenset({g.CLIENT + "Live2D/ActionManager.cs"})),   # 말풍선 대사도 검사한다(2026-10-25)
        g.Text("서버 관리 패널의 모니터링 탭에서 '시작'을 누릅니다.", "", "", frozenset({g.GUIDE_FILE}), "guide"),
        g.Text("로그 창을 열었어요", "", "", frozenset({g.JARVIS_TOOLS_FILE}), "jarvis"),
    ]
    got = [(f.check, f.lang, f.rule, f.ko[:8]) for f in g.check_texts(texts, terms)]
    assert ("banned", "ko", "acronym", "VAD 모델이 ") in got
    assert ("banned", "en", "acronym", "VAD 모델이 ") in got
    assert ("haeyo", "ko", "hamnida", "VAD 모델이 ") in got
    assert ("banned", "ko", "acronym", "VAD 켜짐! ") in got
    assert ("banned", "en", "acronym", "VAD 켜짐! ") in got
    assert ("dev-name", "ko", "dev-name-ko", "VAD 켜짐! ") in got
    assert ("old-name", "ko", "old-server-admin", "서버 관리 패널") in got
    assert ("old-name", "ko", "old-monitoring-tab", "서버 관리 패널") in got
    assert not [x for x in got if x[0] == "haeyo" and x[3].startswith("서버 관리")], "도움말 요약본은 설명서 말투(③ 밖)"
    assert ("old-name", "ko", "old-log-window", "로그 창을 열었") in got
    assert not [x for x in got if x[0] == "banned" and x[3].startswith("로그 창")], "자비스 도구 결과는 ②만"


def test_joined_literals_glue_plus_chains():
    src = 'var a = "앞 문장 " +\n    "뒷 문장";   // 주석\nvar b = "따로";\n'
    values = [v for v, _line, _c in g.joined_literals("x.cs", src)]
    assert values == ["앞 문장 뒷 문장", "따로"]


def test_finding_id_is_stable():
    f = g.Finding("banned", "en", "acronym", "", "음성 입력: 음성 감지 모델 없음")
    assert f.id == "banned|en|acronym||음성 입력: 음성 감지 모델 없음"


def test_compare_reports_new_and_fixed():
    found = [g.Finding("haeyo", "ko", "hamnida", "", "a"), g.Finding("haeyo", "ko", "hamnida", "", "b")]
    gate = {"baseline": ["haeyo|ko|hamnida||a", "haeyo|ko|hamnida||gone"], "exceptions": [{"id": "x|y|z||old", "reason": "r"}]}
    assert g.compare(found, gate) == (["haeyo|ko|hamnida||b"], ["haeyo|ko|hamnida||gone"], ["x|y|z||old"])


def test_gate_file_is_sorted_and_unique():
    data = g.load_gate()
    assert data["baseline"] == sorted(set(data["baseline"])), "기준치는 정렬·중복 없이(save_gate로 쓴다)"
    ids = [e["id"] for e in data["exceptions"]]
    assert ids == sorted(set(ids))
    assert all(e.get("reason") for e in data["exceptions"]), "예외에는 근거가 있어야 한다"


def test_panel_screen_names_are_read_with_the_panel_context():
    src = ('public static string Home => Loc.T("홈", ctx: "관리 패널 화면");\n'
           'public static string Downloads => Loc.T("다운로드", ctx: "관리 패널 화면");   // 관리 패널 문맥: 사이드바 탭\n'
           'var other = Loc.T("홈");\n')
    assert g.panel_screen_names(src) == [("홈", ""), ("다운로드", "사이드바 탭")]


def test_panel_screen_findings_compare_with_the_panel_table():
    key = g.i18n_scan.Key
    client = {key("홈", g.PANEL_SCREEN_CTX): "Home", key("다운로드", g.PANEL_SCREEN_CTX): "Download"}
    panel = {key("홈", ""): "Home", key("다운로드", "사이드바 탭"): "Downloads"}
    got = [(f.rule, f.ko) for f in g.panel_screen_findings(client, panel, [("홈", ""), ("다운로드", "사이드바 탭"), ("없는 이름", "")])]
    assert got == [("differs-from-panel", "다운로드"), ("missing-in-panel", "없는 이름")]


def test_repository_panel_screen_names_match_the_panel_table():
    """저장소 ④ — 캐릭터 앱이 부르는 관리 패널 화면 이름(PanelScreens.cs)의 영어가 관리 패널 번역표와 같다."""
    found = g.check_panel_screens()
    assert not found, "관리 패널 화면 이름의 영어가 관리 패널과 다르다 — 캐릭터 앱 번역표(문맥 '관리 패널 화면')를 맞춘다:\n" + "\n".join(f.id for f in found)


def test_repository_matches_the_baseline(terms):
    """저장소 게이트(기준치 모드) — 새 위반 0, 고쳐졌는데 기준치에 남은 항목 0."""
    texts = g.collect_texts()
    assert len(texts) > 800, "화면 문구를 거의 못 모았다 — 번역표·원문 경로 확인"
    findings = g.check_texts(texts, terms)
    new, gone_base, gone_exc = g.compare(findings, g.load_gate())
    assert not new, ("새 위반 — 문구를 고치거나(용어 사전 terms.json glossary) 근거와 함께 예외로:\n" + "\n".join(new[:40]))
    assert not gone_base and not gone_exc, ("고쳐진 항목이 기준치·예외에 남았다 — python scripts/ui/check_client_copy.py --prune:\n"
                                            + "\n".join((gone_base + gone_exc)[:40]))
