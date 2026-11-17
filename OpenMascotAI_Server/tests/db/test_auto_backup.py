# ──────────────────────────────────────────────────────────────────────────────
# tests/db/test_auto_backup.py
# Core/db/auto_backup.py — DB 자동 백업(보고서 D19/F4): 관리 패널 기동 때 하루 1회 스냅샷·최근 N개 보관,
# 되돌릴 수 없는 작업(대화 로그 전체 삭제·서버 설정 초기화·대화 하나 삭제) 직전 1회 스냅샷. 메인 서버 WS 경로도 같은 지점을 지난다.
# 자동 백업이 켜져 있는데 그 스냅샷을 만들지 못하면 작업을 하지 않는다(관리 패널 확인 창의 '백업에서 되돌릴 수 있다'는 약속) — 쉬운 거절
# 문구와 원문 tech, 성공하면 응답에 백업 파일 이름.
# DB_PATH는 tests/conftest.py가 tmp로 격리한다 — 백업 폴더(data/backups)와 ui_prefs.json도 tmp에 생긴다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import sqlite3
from datetime import datetime, timedelta

import pytest

import Core.runtime.server_config as server_config
from Core.db import auto_backup
from Core.db.sql import DatabaseManager
from Core.runtime import ui_prefs


@pytest.fixture
def db_with_log(tmp_path, monkeypatch):
    """대화 한 줄이 든 실제 SQLite DB(tmp)."""
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "data" / "lucia.db"))
    assert DatabaseManager().insert_log("안녕", "반가워", "joy") is not None   # loc-ignore — 테스트 데이터
    return tmp_path


def _backups():
    folder = auto_backup.backups_dir()
    return sorted(os.listdir(folder)) if os.path.isdir(folder) else []


def _count_logs(path):
    conn = sqlite3.connect(path)
    try:
        return conn.execute("SELECT COUNT(*) FROM logs").fetchone()[0]
    finally:
        conn.close()


def test_backups_live_next_to_the_db(db_with_log):
    assert auto_backup.backups_dir() == os.path.join(os.path.dirname(server_config.DB_PATH), "backups")


def test_daily_snapshot_once_per_day(db_with_log):
    day1 = datetime(2026, 10, 1, 9, 30, 0)
    first = auto_backup.daily_snapshot(now=day1)
    assert first and os.path.basename(first) == "lucia-auto-20261001-093000.db"
    assert _count_logs(first) == 1                                  # 내용까지 담긴 스냅샷
    assert auto_backup.daily_snapshot(now=day1 + timedelta(hours=6)) is None      # 같은 날 두 번째 기동
    second = auto_backup.daily_snapshot(now=day1 + timedelta(days=1))
    assert second and _backups() == ["lucia-auto-20261001-093000.db", "lucia-auto-20261002-093000.db"]


def test_rotation_keeps_the_newest_seven(db_with_log):
    start = datetime(2026, 10, 1, 8, 0, 0)
    for i in range(8):
        assert auto_backup.daily_snapshot(now=start + timedelta(days=i))
    names = _backups()
    assert len(names) == 7
    assert "lucia-auto-20261001-080000.db" not in names            # 8번째에 가장 오래된 것이 지워졌다
    assert names[-1] == "lucia-auto-20261008-080000.db"


def test_rotation_follows_saved_keep_count(db_with_log):
    ui_prefs.set_auto_backup(keep=2)
    start = datetime(2026, 10, 1, 8, 0, 0)
    for i in range(4):
        auto_backup.daily_snapshot(now=start + timedelta(days=i))
    assert _backups() == ["lucia-auto-20261003-080000.db", "lucia-auto-20261004-080000.db"]


def test_rotation_never_touches_other_files(db_with_log):
    """보관 회전은 자동 백업 이름만 센다 — 사용자가 넣어 둔 파일·수동 내보내기·복원 전 백업은 그대로."""
    folder = auto_backup.backups_dir()
    os.makedirs(folder, exist_ok=True)
    for name in ("my-copy.db", "lucia-backup-20200101-000000.db"):
        with open(os.path.join(folder, name), "wb") as f:
            f.write(b"x")
    ui_prefs.set_auto_backup(keep=1)
    start = datetime(2026, 10, 1, 8, 0, 0)
    for i in range(3):
        auto_backup.daily_snapshot(now=start + timedelta(days=i))
    assert _backups() == ["lucia-auto-20261003-080000.db", "lucia-backup-20200101-000000.db", "my-copy.db"]


def test_disabled_makes_no_backups(db_with_log):
    ui_prefs.set_auto_backup(enabled=False)
    assert auto_backup.daily_snapshot() is None
    assert auto_backup.before_destructive("clear-logs") is None
    assert DatabaseManager().delete_all_logs() is True
    assert _backups() == []


def test_no_db_file_means_nothing_to_back_up(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "none" / "lucia.db"))
    assert auto_backup.daily_snapshot() is None and auto_backup.before_destructive("clear-logs") is None
    assert not os.path.exists(auto_backup.backups_dir())


def test_delete_all_logs_snapshots_first(db_with_log):
    """대화 로그 전체 삭제 직전에 1회 — 백업에는 지우기 전 대화가 들어 있다(공용 지점: DatabaseManager.delete_all_logs)."""
    assert DatabaseManager().delete_all_logs() is True
    names = _backups()
    assert len(names) == 1 and names[0].endswith("-clear-logs.db")
    assert _count_logs(os.path.join(auto_backup.backups_dir(), names[0])) == 1
    assert _count_logs(server_config.DB_PATH) == 0


def test_main_server_ws_delete_all_path_snapshots_too(db_with_log):
    """클라 로그창의 [전체 삭제](메인 서버 WS log_delete_all)도 같은 지점을 지난다."""
    from Core.server.handlers.logs import handle_log_delete_all

    class _WS:
        def __init__(self): self.sent = []
        async def send_json(self, obj): self.sent.append(obj)

    ws = _WS()
    asyncio.run(handle_log_delete_all(ws, {"request_id": "r1"}))
    assert ws.sent == [{"op": "log_delete_all_result", "request_id": "r1", "ok": True}]
    names = _backups()
    assert len(names) == 1 and _count_logs(os.path.join(auto_backup.backups_dir(), names[0])) == 1


def test_manager_clear_logs_and_reset_settings_snapshot_first(db_with_log):
    """관리 패널 [대화 기록 모두 지우기]·[서버 설정 처음으로]도 지우기 전 1회 — 성공 응답의 backup은 그 파일 이름(웹 결과 줄 "지우기 전
    백업: …"), 그 파일이 백업 폴더에 있다."""
    from Core.manager import db_service
    cleared = db_service.clear_logs()
    assert cleared["ok"] is True and cleared["backup"].endswith("-clear-logs.db")
    reset = db_service.reset_settings()
    assert reset["ok"] is True and reset["backup"].endswith("-reset-settings.db")
    names = _backups()
    assert cleared["backup"] in names and reset["backup"] in names
    assert _count_logs(os.path.join(auto_backup.backups_dir(), cleared["backup"])) == 1     # 지우기 전 대화가 든 파일


def test_with_auto_backup_off_nothing_is_backed_up_and_the_answer_says_so(db_with_log):
    """자동 백업이 꺼져 있으면 예전 그대로 백업 없이 지운다 — 응답의 backup은 None(웹은 백업 줄을 붙이지 않는다)."""
    from Core.manager import db_service
    ui_prefs.set_auto_backup(enabled=False)
    cleared = db_service.clear_logs()
    assert cleared["ok"] is True and cleared["backup"] is None
    assert db_service.reset_settings()["backup"] is None
    assert _count_logs(server_config.DB_PATH) == 0 and _backups() == []


def _capture_backup_log():
    """system.db.backup 로거의 (레벨, 글) 목록과 떼어 낼 처리기."""
    seen = []

    class _H(logging.Handler):
        def emit(self, record): seen.append((record.levelno, record.getMessage()))

    h = _H()
    logging.getLogger("system.db.backup").addHandler(h)
    return seen, h


@pytest.mark.parametrize("how", ["raises", "returns_false"])
def test_snapshot_failure_with_auto_backup_on_refuses_and_deletes_nothing(db_with_log, monkeypatch, how):
    """자동 백업이 켜져 있는데(기본) 지우기 전 스냅샷을 만들지 못하면 지우지 않는다 — 관리 패널 확인 창이 "자동 백업이 켜져 있어 그 전
    데이터가 백업으로 남습니다"라고 약속한다. DatabaseManager는 BackupFailed를 올리고(원문은 경고 로그), 임시 파일도 남기지 않는다.
    snapshot_to가 False로만 알리는 실패(스냅샷 도중·연결)도 같다 — 그 사유가 원문이 된다."""
    import Core.db.sql as sql_module
    if how == "raises":
        def broken(self, dest_path):
            raise OSError("disk full")
    else:
        def broken(self, dest_path):
            sql_module._LAST_SNAPSHOT_ERROR = "DatabaseError: database disk image is malformed"
            return False
    monkeypatch.setattr(DatabaseManager, "snapshot_to", broken)
    seen, h = _capture_backup_log()
    try:
        with pytest.raises(auto_backup.BackupFailed) as caught:
            DatabaseManager().delete_all_logs()
    finally:
        logging.getLogger("system.db.backup").removeHandler(h)
    raw = "OSError: disk full" if how == "raises" else "OSError: DatabaseError: database disk image is malformed"
    assert str(caught.value) == raw
    assert _count_logs(server_config.DB_PATH) == 1                     # 아무것도 지우지 않았다
    assert _backups() == []                                            # 임시 파일(.tmp)도 남기지 않는다
    assert any(level == logging.WARNING and "작업을 하지 않습니다" in msg for level, msg in seen)


def test_backup_refusal_is_a_plain_line_with_the_raw_reason_in_tech(db_with_log, monkeypatch):
    """서비스는 BackupFailed를 쉬운 거절로 바꾼다 — 데이터 탭 두 버튼(db_service)·대화 하나 삭제(session_service — 기억 탭·캐릭터 앱)·
    클라 로그창 [전체 삭제](WS log_delete_all — ok false). 다음 할 일이 있는 한 문장, 원문은 tech, 데이터는 그대로."""
    from Core.manager import db_service
    from Core.memory import session_service
    from Core.server.handlers.logs import handle_log_delete_all

    def settings_rows():
        conn = sqlite3.connect(server_config.DB_PATH)
        try:
            return conn.execute("SELECT * FROM serverSettings").fetchall()
        finally:
            conn.close()

    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        conn.execute("UPDATE serverSettings SET character_name = 'Lucia', main_server_host = '0.0.0.0' WHERE id = 1")
        conn.commit()
    finally:
        conn.close()
    before_settings = settings_rows()

    def boom(self, dest_path):
        raise OSError("disk full")
    monkeypatch.setattr(DatabaseManager, "snapshot_to", boom)

    cleared = db_service.clear_logs()
    assert cleared["ok"] is False and cleared["code"] == "backup_failed"
    assert cleared["error"] == "지우기 전 백업을 만들지 못해 대화 기록을 지우지 않았습니다 — 저장 공간을 확인한 뒤 다시 해 보세요"
    assert cleared["tech"] == "OSError: disk full" and "backup" not in cleared
    reset = db_service.reset_settings()
    assert reset["ok"] is False and reset["code"] == "backup_failed"
    assert reset["error"] == "처음으로 되돌리기 전 백업을 만들지 못해 서버 설정을 그대로 두었습니다 — 저장 공간을 확인한 뒤 다시 해 보세요"
    assert reset["tech"] == "OSError: disk full"
    assert settings_rows() == before_settings                          # 설정은 그대로(다른 기기 접속 허용 포함)
    gone = session_service.delete_session(1)
    assert gone["ok"] is False and gone["code"] == "backup_failed" and gone["tech"] == "OSError: disk full"
    assert gone["error"] == "지우기 전 백업을 만들지 못해 대화를 지우지 않았습니다 — 저장 공간을 확인한 뒤 다시 해 보세요"
    assert DatabaseManager().session_exists(1)

    class _WS:
        def __init__(self): self.sent = []
        async def send_json(self, obj): self.sent.append(obj)

    ws = _WS()
    asyncio.run(handle_log_delete_all(ws, {"request_id": "r2"}))
    assert ws.sent == [{"op": "log_delete_all_result", "request_id": "r2", "ok": False}]
    assert _count_logs(server_config.DB_PATH) == 1 and _backups() == []


def test_restore_keeps_its_own_pre_restore_backup_without_an_extra_auto_snapshot(db_with_log):
    """DB 복원은 기존 복원 전 백업(lucia-pre-restore-*.db)이 같은 역할이라 자동 백업을 따로 만들지 않는다."""
    from Core.manager import db_backup
    with open(server_config.DB_PATH, "rb") as f:
        data = f.read()
    out = db_backup.import_db(data)
    assert out["ok"] is True and out["backup"].startswith("lucia-pre-restore-")
    assert _backups() == []


# ── 지우기 전 백업의 보관은 하루 백업과 따로 센다(점검 2026-11-17 S-2) ─────────────────────────
def test_pre_delete_backups_are_not_pushed_out_by_later_deletes_or_daily_backups(db_with_log):
    """대화를 8개 넘게 연달아 지워도 먼저 지운 것의 지우기 전 백업이 남는다 — 예전에는 하루 백업과 한 줄로 세어(보관 7개)
    여덟 번째 백업이 첫 백업을 밀어냈다(확인 창은 "지우기 전 데이터가 백업으로 남습니다"라고 약속한다). 하루 백업은 지금처럼
    보관 개수만큼만 남는다."""
    start = datetime(2026, 10, 1, 8, 0, 0)
    for i in range(10):
        assert auto_backup._take(reason="delete-session", now=start + timedelta(minutes=i))
    for i in range(9):
        assert auto_backup.daily_snapshot(now=start + timedelta(days=1 + i))
    names = _backups()
    assert len([n for n in names if n.endswith("-delete-session.db")]) == 10
    assert "lucia-auto-20261001-080000-delete-session.db" in names           # 맨 처음 지운 대화의 백업
    daily = [n for n in names if not n.endswith("-delete-session.db")]
    assert len(daily) == 7 and daily[0] == "lucia-auto-20261004-080000.db"   # 하루 백업 9개 중 최근 7개


def test_pre_delete_backups_keep_thirty_days_and_a_count_cap(db_with_log, monkeypatch):
    """지우기 전 백업은 최근 30일 안의 것을 30개까지 남긴다 — 저장 공간이 끝없이 늘지 않게 날짜와 개수 둘 다 상한이 있다."""
    assert (auto_backup.DESTRUCTIVE_KEEP_DAYS, auto_backup.DESTRUCTIVE_KEEP_MAX) == (30, 30)
    folder = auto_backup.backups_dir()
    os.makedirs(folder, exist_ok=True)
    now = datetime(2026, 11, 17, 12, 0, 0)

    def touch(when, reason):
        name = f"lucia-auto-{when:%Y%m%d-%H%M%S}-{reason}.db"
        with open(os.path.join(folder, name), "wb") as f:
            f.write(b"x")
        return name

    old = touch(now - timedelta(days=31), "clear-logs")                     # 30일이 지났다
    edge = touch(now - timedelta(days=29), "reset-settings")                # 아직 30일 안
    assert auto_backup.rotate(7, now=now) == [old]
    assert edge in _backups()

    monkeypatch.setattr(auto_backup, "DESTRUCTIVE_KEEP_MAX", 3)
    recent = [touch(now - timedelta(minutes=10 - i), "delete-session") for i in range(4)]
    removed = auto_backup.rotate(7, now=now)
    assert removed == [edge, recent[0]]                                     # 상한 3개 — 오래된 것부터 지운다
    assert _backups() == recent[1:]


def test_two_pre_delete_backups_in_the_same_second_do_not_overwrite_each_other(db_with_log):
    """같은 초에 같은 이유로 두 번(대화를 연달아 지움) — 뒤 백업이 앞 백업을 덮어쓰지 않고 -2로 따로 남는다. 보관 회전도 그 이름을 센다."""
    at = datetime(2026, 10, 1, 8, 0, 0)
    first = auto_backup._take(reason="delete-session", now=at)
    assert DatabaseManager().insert_log("둘째", "응", "joy") is not None   # loc-ignore — 테스트 데이터
    second = auto_backup._take(reason="delete-session", now=at)
    third = auto_backup._take(reason="delete-session", now=at)
    assert [os.path.basename(p) for p in (first, second, third)] == [
        "lucia-auto-20261001-080000-delete-session.db", "lucia-auto-20261001-080000-delete-session-2.db",
        "lucia-auto-20261001-080000-delete-session-3.db"]
    assert _count_logs(first) == 1 and _count_logs(second) == 2             # 앞 백업의 내용이 그대로다
    assert sorted(auto_backup.list_auto_backups()) == sorted(os.path.basename(p) for p in (first, second, third))


# ── 쓰다 만 임시 파일(점검 2026-11-17 S-18) ────────────────────────────────────────────────
def test_stale_snapshot_tmp_files_are_removed_at_panel_start(db_with_log):
    """스냅샷을 쓰다가 프로세스가 꺼지면 backups/lucia-auto-*.db.tmp가 남는다(대화가 든 쓰다 만 사본) — 관리 패널 기동 때
    (daily_snapshot) 오래된 것만 치운다. 막 만든 것(다른 프로세스가 쓰는 중일 수 있다)과 우리 이름이 아닌 파일은 그대로."""
    folder = auto_backup.backups_dir()
    os.makedirs(folder, exist_ok=True)

    def make(name, age_s):
        path = os.path.join(folder, name)
        with open(path, "wb") as f:
            f.write(b"x")
        past = os.path.getmtime(path) - age_s
        os.utime(path, (past, past))

    make("lucia-auto-20261001-080000.db.tmp", 3600)
    make("lucia-auto-20261001-080001-delete-session.db.tmp", 3600)
    make("lucia-auto-20261117-080000.db.tmp", 5)                 # 방금 만든 것 — 쓰는 중일 수 있다
    make("my-notes.db.tmp", 3600)                                # 사용자 파일
    ui_prefs.set_auto_backup(enabled=False)                      # 자동 백업을 꺼 두어도 치운다
    assert auto_backup.daily_snapshot() is None
    assert _backups() == ["lucia-auto-20261117-080000.db.tmp", "my-notes.db.tmp"]
