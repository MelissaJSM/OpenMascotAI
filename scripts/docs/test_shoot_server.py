# 스크린샷 하네스의 순수 로직 테스트 — Playwright 없이 돈다(촬영부는 지연 import).
# import 방식은 scripts/i18n의 기존 관례를 따른다(같은 디렉터리 모듈을 이름으로 직접 읽는다).
# 실제 윈도우 계정명은 쓰지 않는다 — 히스토리 치환 도구가 테스트까지 바꿔 놓는다.
import shoot_server as s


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
    terms = s.build_terms("ko", "acct", "1993-06-02")
    assert [len(src) for src, _ in terms] == sorted((len(src) for src, _ in terms), reverse=True)


def test_build_terms_skips_empty_values():
    assert s.build_terms("ko", "", "") == []


def test_build_terms_uses_english_replacement():
    terms = s.build_terms("en", "testaccount", "")
    assert ("testaccount", "user") in terms


def test_leftover_terms_reports_only_what_remains():
    terms = [("김철수", "홍길동"), ("1993-06-02", "1990-01-01")]
    assert s.leftover_terms("홍길동님 1990-01-01", terms) == []
    assert s.leftover_terms("김철수님 1990-01-01", terms) == ["김철수"]


def test_tabs_match_admin_ui():
    assert s.TABS == [
        "monitoring", "llm", "ttsfilter", "asr", "library",
        "character", "memory", "sql", "update", "about",
    ]
