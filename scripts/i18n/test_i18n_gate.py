# ──────────────────────────────────────────────────────────────────────────────
# scripts/i18n/test_i18n_gate.py
# 저장소 게이트 — 번역 표·감싸기 규칙(스펙 2026-09-15 ui-i18n §7-2, 계획 스펙 대비 조정 2·3).
# 실패하면 메시지의 명령으로 고친다: python scripts/i18n/i18n_scan.py report | sync | missing | fill
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import i18n_scan as s


@pytest.fixture(scope="module")
def report():
    rs = s.scan_repo()
    tables = {t: s.load_table(p) for t, p in s.TABLE_PATHS.items()}
    return s.evaluate(rs, tables, s.load_allowlist())


def _fmt(items, limit=40):
    items = [str(i) for i in items]
    more = f"\n… 외 {len(items) - limit}" if len(items) > limit else ""
    return "\n".join(items[:limit]) + more


def test_no_usage_errors(report):
    assert not report.errors, "보간·연결·비리터럴 인자:\n" + _fmt(report.errors)


@pytest.mark.parametrize("table", sorted(s.TABLE_PATHS))
def test_required_keys_are_translated(report, table):
    todo = report.missing[table] + report.empty[table]
    assert not todo, f"{table} 번역 누락 — sync → missing {table} → fill:\n" + _fmt(k.ko for k in todo)


@pytest.mark.parametrize("table", sorted(s.TABLE_PATHS))
def test_no_stale_entries(report, table):
    assert not report.stale[table], f"{table} 코드에 없는 항목 — sync:\n" + _fmt(k.ko for k in report.stale[table])


def test_placeholders_match(report):
    assert not report.placeholder, "자리표시자 불일치:\n" + _fmt(report.placeholder)


def test_no_unwrapped_korean_outside_allowlist(report):
    assert not report.violations, "Loc.T/t()/ui_str로 감싸거나 // loc-key·loc-ignore:\n" + _fmt(report.violations)


def test_allowlist_is_current(report):
    assert not report.stale_allow, "scripts/i18n/allowlist.txt 정리:\n" + _fmt(report.stale_allow)


def test_no_pending_files():
    """영어화 1단계 완료 조건(계획 Task 23) — 남은 한국어는 keep(의도적)뿐이다."""
    pending = sorted(p for p, st in s.load_allowlist().items() if st == "pending")
    assert not pending, "영어화 전 파일이 남음:\n" + _fmt(pending)
