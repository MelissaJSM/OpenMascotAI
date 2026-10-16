# 스크린샷 하네스의 순수 로직 테스트 — Playwright 없이 돈다(촬영부는 지연 import).
# import 방식은 scripts/i18n의 기존 관례를 따른다(같은 디렉터리 모듈을 이름으로 직접 읽는다).
# 실제 윈도우 계정명은 쓰지 않는다 — 히스토리 치환 도구가 테스트까지 바꿔 놓는다. 주소·이름도 지어낸 값이다.
# 브라우저 쪽 가림(_MASK_JS)은 여기서 돌릴 수 없어 글자로 지킨다 — 규칙은 파이썬 짝(mask_text)으로, 셀렉터는 관리 패널 파일과 대조한다.
import json
import re
from pathlib import Path

import shoot_server as s

ROOT = Path(__file__).resolve().parents[2]
WEB = ROOT / "OpenMascotAI_Server" / "Ui" / "web"
# 관리 패널 사이드바(촬영 순서의 기준) — 저장소 루트 기준 경로
INDEX_HTML = WEB / "index.html"
BS = "\\"                  # 윈도우 경로 구분자(역슬래시) — 글자로 이어 붙인다


def _web(rel: str) -> str:
    return (WEB / "js" / rel).read_text(encoding="utf-8")


def test_contains_account_detects_leftover():
    assert s.contains_account("C:/Users/testaccount/x", "testaccount") is True
    assert s.contains_account("C:/Users/사용자/x", "testaccount") is False


def test_contains_account_is_false_when_account_unknown():
    # 계정명을 못 읽은 환경에서 모든 촬영이 실패하면 안 된다.
    assert s.contains_account("아무 문자열", "") is False


def test_replacement_is_localized():
    assert s.replacement_for("ko") == "사용자"
    assert s.replacement_for("en") == "user"


def test_build_terms_includes_account_and_birth():
    terms = s.build_terms("ko", "testaccount", "1993-06-02")
    assert ("testaccount", "사용자") in terms
    assert ("1993-06-02", "1990-01-01") in terms


def test_build_terms_leaves_user_name_alone():
    # 사용자 이름은 공개 개발자명이라 가리지 않는다 — 가리면 클라 로그 스크린샷과 어긋난다.
    terms = s.build_terms("ko", "testaccount", "1993-06-02")
    assert len(terms) == 2


def test_build_terms_orders_longest_first():
    # 짧은 문자열이 긴 문자열의 일부를 먼저 깨뜨리면 안 된다.
    terms = s.build_terms("ko", "acct", "1993-06-02", computer="DESKTOP-TEST123")
    assert [len(src) for src, _ in terms] == sorted((len(src) for src, _ in terms), reverse=True)


def test_build_terms_skips_empty_values():
    assert s.build_terms("ko", "", "") == []


def test_build_terms_uses_english_replacement():
    terms = s.build_terms("en", "testaccount", "")
    assert ("testaccount", "user") in terms


def test_build_terms_masks_the_computer_name():
    # 캐릭터 앱은 컴퓨터 이름을 기기 이름으로 보낸다 — 화면 어디에 나와도 예시 이름으로 바꾼다
    assert ("DESKTOP-TEST123", s.SAMPLE_COMPUTER) in s.build_terms("ko", "testaccount", "", computer="DESKTOP-TEST123")
    # 짧은 이름("PC")은 화면 낱말(기기 종류 'PC')과 겹친다 — 글 전체에서 바꾸지 않는다
    assert s.build_terms("ko", "testaccount", "", computer="PC") == [("testaccount", "사용자")]


def test_leftover_terms_reports_only_what_remains():
    terms = [("김철수", "홍길동"), ("1993-06-02", "1990-01-01")]
    assert s.leftover_terms("홍길동님 1990-01-01", terms) == []
    assert s.leftover_terms("김철수님 1990-01-01", terms) == ["김철수"]


def test_tabs_follow_the_sidebar():
    # 촬영 순서 = 관리 패널 사이드바 순서(index.html의 button.nav-btn[data-tab]) — 탭을 옮기거나 더하면 함께 고친다.
    html = INDEX_HTML.read_text(encoding="utf-8")
    assert s.TABS == re.findall(r'class="nav-btn[^"]*" data-tab="([a-z0-9_]+)"', html)


def test_advanced_tabs_are_the_hidden_sidebar_tabs():
    # 고급 전용 탭 = 사이드바에서 data-level="advanced"인 버튼 — 그 탭만 찍는 동안 '고급 설정 보기'를 켠다(view.js setAdvanced, 저장 안 함).
    html = INDEX_HTML.read_text(encoding="utf-8")
    advanced = set(re.findall(r'class="nav-btn[^"]*" data-tab="([a-z0-9_]+)" data-level="advanced"', html))
    assert advanced and s.ADVANCED_TABS == advanced and advanced <= set(s.TABS), \
        f"index.html의 고급 전용 탭 {sorted(advanced)} vs ADVANCED_TABS {sorted(s.ADVANCED_TABS)} — 같아야 하고 모두 TABS 안에 있어야 한다"


def test_shot_url_pins_the_simple_view():
    # 주소창 ?view=simple — 그 창에서만 기본 화면(저장 안 함, js/view.js). 끝 빗금은 있어도 없어도 같다.
    assert s.shot_url("http://127.0.0.1:3990/") == "http://127.0.0.1:3990/?view=simple"
    assert s.shot_url("http://127.0.0.1:3990") == "http://127.0.0.1:3990/?view=simple"


# ── 기억 목록·칸 셀렉터(브라우저 쪽 가림) ─────────────────────────────────────────
def test_memory_mask_finds_the_content_column_by_header():
    """기억 목록의 '내용' 열은 번호가 아니라 머리글 글자로 찾는다 — 열 순서가 바뀌어(2026-10: # · 내용 · 분류 · 날짜 …) cells[2]가
    '분류'가 되자 실제 기억 내용이 그대로 찍혔다. 머리글은 memory.js renderGrid의 t("내용")과 en.json의 그 번역이고, 못 찾으면
    기억 줄이 있을 때 촬영을 멈춘다(misses)."""
    assert "cells[2]" not in s._MASK_JS and "c.contentHeaders" in s._MASK_JS and "report.misses.push" in s._MASK_JS
    memory = _web("tabs/memory.js")
    grid = memory[memory.index("function renderGrid("):memory.index("function viewRow(")]
    assert '[t("내용"), false]' in grid, "memory.js 기억 표 머리글에 t(\"내용\")이 없다 — CONTENT_HEADERS를 함께 고친다"
    assert "cell(tr, f.content, f.content).dataset.userText" in memory, "내용 칸은 사용자 데이터(data-user-text) — 가림의 확인 기준"
    entries = json.loads((WEB / "i18n" / "en.json").read_text(encoding="utf-8"))["entries"]
    english = next(e["en"] for e in entries if e["ko"] == s.CONTENT_HEADERS["ko"] and not e.get("ctx"))
    assert s.CONTENT_HEADERS == {"ko": "내용", "en": english}


# _MASK_JS가 가리는 칸 — (가림 쪽 셀렉터 글자, 관리 패널 파일, 그 칸을 만드는 글자). 패널이 id·클래스·글 모양을 바꾸면 가림이 조용히
# 빠지므로 여기서 깨진다(그때는 _MASK_JS와 이 표를 함께 고친다).
MASKED_CELLS = [
    ("#mem-grid table", "tabs/memory.js", '<div id="mem-grid"'),
    ("#mem-session-grid tbody tr", "tabs/memory.js", '<div id="mem-session-grid"'),
    ("#mem-session-grid tbody tr", "tabs/memory.js", 'if (ownTitle(s)) name.dataset.userText = "";'),
    ("getElementById('mem-note')", "tabs/memory.js", '<textarea id="mem-note"'),
    ("getElementById('mem-note-count')", "tabs/memory.js", '<span id="mem-note-count"'),
    ("replace(/^\\d+/", "tabs/memory.js", "count.textContent = `${note.value.length} / ${noteMax}`"),
    ("#sql-chat-session option", "tabs/sql/chat_export.js", '<select id="sql-chat-session" data-user-text>'),
    ("( · \\d+)$/", "tabs/sql/chat_export.js", 'opt.textContent = `#${id} ${title || t("새 대화")} · ${count}`'),
    ("#dev-addresses .dev-address", "tabs/devices/remote.js", '<div id="dev-addresses"'),
    ("#dev-addresses .dev-address", "tabs/devices/remote.js", 'row.className = "row dev-address";'),
    ("code[data-user-text]", "tabs/devices/remote.js", 'const addr = document.createElement("code");'),
    ("span[data-user-text]", "tabs/devices/remote.js", 'iface.dataset.userText = "";'),
    ("#dev-clients .dev-client > [data-user-text]", "tabs/devices.js", '<div id="dev-clients"></div>'),
    ("#dev-clients .dev-client > [data-user-text]", "tabs/devices.js", 'row.className = "row dev-client";'),
    ("#dev-clients .dev-client > [data-user-text]", "tabs/devices.js", "row.append(name, here, kind, ago);"),
    ("#mon-clients .mon-client[data-user-text]", "tabs/monitoring.js", '<span id="mon-clients"'),
    ("#mon-clients .mon-client[data-user-text]", "tabs/monitoring.js", 'item.className = "mon-client";'),
]


def test_masked_cells_exist_in_the_panel():
    """칸 가림의 셀렉터가 가리킬 칸이 관리 패널에 그대로 있다 — 이름이 바뀌어 가림이 조용히 빠지는 일이 없게."""
    problems = []
    for selector, rel, needle in MASKED_CELLS:
        if selector not in s._MASK_JS:
            problems.append(f"_MASK_JS에 {selector!r}가 없다")
        if needle not in _web(rel):
            problems.append(f"{rel}에 {needle!r}가 없다 — {selector} 가림을 함께 고친다")
    assert not problems, "\n".join(problems)


def test_log_samples_name_the_log_panes():
    """기록 창 가림(LOG_SAMPLES)의 창 id가 관리 패널의 기록 창이다 — 서버 기록·대화 모델 기록(기록·진단 탭)·기억 '처리 기록'."""
    assert "Object.entries(c.logSamples)" in s._MASK_JS
    panes = {"log-system": "tabs/logs.js", "log-llm": "tabs/logs.js", "mem-log": "tabs/memory.js"}
    assert set(s.LOG_SAMPLES) == set(panes)
    for pane, rel in panes.items():
        assert re.search(rf'id="{pane}" class="log-pane', _web(rel)), f"{rel}: #{pane} 기록 창"


def test_mask_js_reads_only_the_config_it_gets():
    """_MASK_JS가 읽는 설정 키(c.… / cfg.…)는 모두 mask_config가 준다 — 없는 키를 읽으면 그 가림이 조용히 빈다."""
    used = set(re.findall(r"\b(?:c|cfg)\.([A-Za-z0-9]+)", s._MASK_JS))
    cfg = s.mask_config("ko", [])
    assert used and used <= set(cfg), f"mask_config에 없는 키: {sorted(used - set(cfg))}"


def test_user_dir_patterns_match_redact_js():
    """경로 속 사용자 폴더 규칙은 관리 패널의 [진단 정보 복사](js/redact.js)와 같은 글자다."""
    js = _web("redact.js")
    patterns = tuple(re.findall(r'source: String\.raw`([^`]*)`, flags: "([a-z]*)"', js))
    assert patterns and patterns == s.USER_DIR_PATTERNS


def test_quiet_edits_turns_off_both_change_trackers():
    """가림이 바꾼 칸 값이 미적용 변경·저장하지 않은 입력으로 잡히면 탭 점·[변경 취소]가 찍히고 탭을 옮길 때 묻는 창이 뜬다 —
    촬영 창에서 두 판정을 끈다(dirty.js·unsaved.js의 release — 페이지를 떠날 때 쓰는 함수, 저장하지 않는다)."""
    for rel in ("dirty.js", "unsaved.js"):
        assert f"import('/js/{rel}')" in s._QUIET_EDITS_JS
        assert "export function release()" in _web(rel)


# ── 글 모양 규칙(파이썬 짝 mask_text와 확인 find_leaks) ────────────────────────────
def _cfg(lang="ko", addresses=()):
    return s.mask_config(lang, s.build_terms(lang, "testaccount", "1993-06-02", computer="DESKTOP-TEST123"), addresses)


PRIVATE_TEXT = (
    "C:" + BS + "Users" + BS + "testaccount" + BS + "Documents · C:/Users/Jane Doe/x · C:" + BS + "Users" + BS + "TESTAC~1" + BS + "Temp"
    " · /home/carol/z · DESKTOP-TEST123 · 1993-06-02 · 192.168.77.7 · 10.8.0.2:3545 · 172.20.0.9 · 100.101.102.103"
    " · 169.254.3.4 · fe80::1c2d:3e4f:5a6b:7c8d%12 · ::ffff:192.168.77.20 · 저장됨 ••••ab_c · 켜짐 (••••x9Zq)"
)


def test_mask_text_hides_private_patterns():
    cfg = _cfg(addresses=["192.168.77.7"])
    out = s.mask_text(PRIVATE_TEXT, cfg)
    assert s.find_leaks(out, cfg["terms"], "사용자", ["192.168.77.7"]) == []
    assert "C:" + BS + "Users" + BS + "사용자" + BS + "Documents" in out and "C:/Users/사용자/x" in out and "/home/사용자/z" in out
    assert "MY-PC" in out and "1990-01-01" in out
    assert "192.168.0.10" in out, "서버가 알려 준 주소가 첫 예시를 받는다"
    assert "2001:db8::" in out and "fe80::" not in out
    assert "저장됨 ••••••••" in out and "(••••••••)" in out


def test_mask_text_keeps_what_is_not_private():
    # 화면 문구의 예(0.0.0.0·192.168.0.10)·루프백·모든 주소·시각·버전·공인 주소는 그대로 — 가리면 그림이 틀린 말을 한다
    cfg = _cfg()
    text = "예: 0.0.0.0, 192.168.0.10 · http://127.0.0.1:3545 · ::1 · [::]:3545 · 12:34:56 · 10.0.26200.6584 · 8.8.8.8 · •••• · ••••••••"
    assert s.mask_text(text, cfg) == text
    assert s.find_leaks(text, cfg["terms"], "사용자") == []


def test_mask_text_is_stable_and_keeps_one_example_per_address():
    # 다시 가려도 같다(MutationObserver가 멈춘다), 같은 주소는 어느 글에서나 같은 예시
    cfg = _cfg()
    state = s.new_mask_state(cfg)
    first = s.mask_text("주소 10.8.0.2 와 10.8.0.3", cfg, state)
    assert s.mask_text(first, cfg, state) == first
    assert s.mask_text("다시 10.8.0.2", cfg, state) == "다시 " + first.split()[1]
    assert first.split()[1] != first.split()[3]


def test_find_leaks_reports_what_remains():
    terms = s.build_terms("ko", "testaccount", "1993-06-02", computer="DESKTOP-TEST123") + [("Tailscale VPN", "")]
    leaks = s.find_leaks(PRIVATE_TEXT + " · Tailscale VPN · 25.1.2.3", terms, "사용자", ["25.1.2.3"])
    for expected in ("testaccount", "1993-06-02", "DESKTOP-TEST123", "Tailscale VPN", "C:/Users/Jane Doe", "/home/carol",
                     "C:" + BS + "Users" + BS + "TESTAC~1", "192.168.77.7", "10.8.0.2", "172.20.0.9", "100.101.102.103",
                     "169.254.3.4", "fe80::1c2d:3e4f:5a6b:7c8d%12", "::ffff:192.168.77.20", "••••ab_c", "••••x9Zq", "25.1.2.3"):
        assert expected in leaks, f"{expected!r}를 놓쳤다 — {leaks}"


def test_masked_hint_next_to_text_is_not_a_leak():
    # 가린 힌트(••••••••)에 다음 칸 글이 바로 붙어 보여도(인라인 칸 둘) 힌트로 다시 잡지 않는다
    assert s.find_leaks("저장됨 ••••••••켜짐 (••••••••)", [], "사용자") == []


def test_samples_are_not_leaks():
    """가림이 넣는 예시(기억·대화 제목·메모·어댑터·기기 이름·기록 줄)는 확인에 걸리지 않는다 — 걸리면 촬영이 늘 멈춘다."""
    terms = s.build_terms("ko", "testaccount", "1993-06-02", computer="DESKTOP-TEST123")
    for lang in ("ko", "en"):
        cfg = s.mask_config(lang, terms)
        texts = [*cfg["memorySamples"], *cfg["sessionSamples"], cfg["noteSample"], *cfg["adapterSamples"], *cfg["deviceSamples"],
                 *(text for lines in cfg["logSamples"].values() for _, text in lines)]
        for text in texts:
            assert s.find_leaks(text, terms, s.replacement_for(lang)) == [], text
            assert s.mask_text(text, cfg) == text, text


def test_known_addresses_and_names_from_the_server():
    config = {"LAN_ADDRESSES": [{"address": "192.168.77.7", "interface": "Tailscale VPN"},
                                {"address": "10.8.0.2", "interface": "Wi-Fi"}, {"address": "192.168.77.7", "interface": "VPN"}]}
    runtime = {"client_list": [{"name": "DESKTOP-TEST123", "host": "127.0.0.1", "local": True},
                               {"name": "", "host": "192.168.77.9"}, {"name": "LAPTOP", "host": "::1"}]}
    # 이 컴퓨터에서 붙은 기기의 루프백·같은 주소는 뺀다
    assert s.known_addresses(config, runtime) == ["192.168.77.7", "10.8.0.2", "192.168.77.9"]
    # 짧은 이름(VPN·LAPTOP)·기본 이름(Wi-Fi)은 화면 문구·예시와 겹친다 — 칸 가림에만 맡긴다
    assert s.known_names(config, runtime) == ["DESKTOP-TEST123", "Tailscale VPN"]


def test_assign_samples_skips_examples_and_loopback():
    pairs, n4, n6 = s.assign_samples(["10.8.0.2", "127.0.0.1", "192.168.0.10", "fe80::1", "10.8.0.2", "::1", ""])
    assert pairs == [["10.8.0.2", s.SAMPLE_IPV4[0]], ["fe80::1", s.SAMPLE_IPV6[0]]] and (n4, n6) == (1, 1)


# ── 찍어도 되는 대상인가 ────────────────────────────────────────────────────────
def test_shotlist_reminder_comes_from_the_shotlist():
    """시작할 때 출력하는 '촬영 전 확인'은 SHOTLIST.md의 그 절이다 — 다음 절(3차 목록)은 넣지 않는다."""
    reminder = s.shotlist_reminder(s.SHOTLIST.read_text(encoding="utf-8"))
    assert reminder.startswith("### ") and s.REMINDER_HEADING in reminder.splitlines()[0]
    assert "3차 목록" not in reminder and "--repo" in reminder
    assert s.reminder_text() == reminder


def test_shotlist_reminder_stops_at_the_next_heading():
    md = "# 목록\n\n## 관리 패널\n\n### 촬영 전 확인 (개인정보)\n\n* 하나\n* 둘\n\n## 다음 절\n\n* 셋\n"
    assert s.shotlist_reminder(md) == "### 촬영 전 확인 (개인정보)\n\n* 하나\n* 둘"
    assert s.shotlist_reminder("# 다른 문서\n\n본문") == ""


def _repo(root: Path) -> Path:
    (root / "OpenMascotAI_Server" / "data").mkdir(parents=True)
    return root


def test_target_problem_refuses_the_real_data(tmp_path):
    real, scratch = _repo(tmp_path / "real"), _repo(tmp_path / "scratch")
    real_db = str(real / "OpenMascotAI_Server" / "data" / "lucia.db")
    scratch_db = str(scratch / "OpenMascotAI_Server" / "data" / "lucia.db")
    # 실제 데이터 — 플래그 없이도, 스크래치를 주어도 막는다(관리 패널이 실제 데이터로 떠 있다)
    assert "--allow-real-data" in s.target_problem(real_db, None, False, real)
    assert "실제 데이터" in s.target_problem(real_db, str(scratch), False, real)
    assert s.target_problem(real_db, None, True, real) is None
    # 스크래치 복사본에서 띄운 관리 패널 — --repo로 그 복사본을 줘야 찍는다
    assert s.target_problem(scratch_db, str(scratch), False, real) is None
    assert "--repo" in s.target_problem(scratch_db, None, False, real)


def test_target_problem_checks_the_repo_is_where_the_panel_runs(tmp_path):
    real, scratch, other = _repo(tmp_path / "real"), _repo(tmp_path / "scratch"), _repo(tmp_path / "other")
    other_db = str(other / "OpenMascotAI_Server" / "data" / "lucia.db")
    assert "쓰지 않습니다" in s.target_problem(other_db, str(scratch), False, real)
    assert "이 저장소" in s.target_problem(other_db, str(real), False, real)
    # 어느 데이터인지 모르면(관리 패널에 닿지 못했다) 찍지 않는다
    assert "/api/db/status" in s.target_problem("", str(scratch), False, real)
