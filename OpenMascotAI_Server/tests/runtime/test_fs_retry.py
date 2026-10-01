# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_fs_retry.py
# Core/runtime/fs_retry — 압축 해제 뒤 교체(rename·replace·rmtree)의 잠금 오류 재시도(보고서 D3).
# 전체 테스트에서 방금 푼 폴더의 이름 바꾸기가 WinError 5로 간헐 실패했다(백신 검사로 추정, 단독 실행은 통과).
# 대기는 가짜 sleep으로 기록만 한다 — 테스트가 백오프만큼 느려지지 않게.
# ──────────────────────────────────────────────────────────────────────────────
import os

import pytest

from Core.runtime import fs_retry


class _WinLockError(OSError):
    """PermissionError가 아닌 OSError에 윈도우 오류 번호만 단 대역 — 어느 OS에서도 winerror 판정을 시험한다."""
    winerror = 32      # ERROR_SHARING_VIOLATION


class _WinOtherError(OSError):
    """재시도 대상이 아닌 윈도우 오류 번호(2 = 파일 없음)를 단 대역."""
    winerror = 2


def _no_wait(monkeypatch) -> list:
    """재시도 대기를 기록만 하고 건너뛴다."""
    slept: list = []
    monkeypatch.setattr(fs_retry.time, "sleep", lambda s: slept.append(s))
    return slept


def _flaky(failures: list):
    """failures의 예외를 차례로 던진 뒤 성공하는 가짜 파일 함수 — (함수, 호출 기록)."""
    calls: list = []

    def fn(*args):
        calls.append(args)
        if failures:
            raise failures.pop(0)
        return "done"
    return fn, calls


def test_retry_succeeds_after_two_permission_errors(monkeypatch):
    slept = _no_wait(monkeypatch)
    fn, calls = _flaky([PermissionError("잠김"), PermissionError("잠김")])

    assert fs_retry.retry_fs(fn, "a", "b") == "done"
    assert calls == [("a", "b")] * 3
    assert slept == [0.2, 0.5]


def test_retry_gives_up_and_raises_the_last_error(monkeypatch):
    slept = _no_wait(monkeypatch)
    errors = [PermissionError(f"잠김 {i}") for i in range(5)]
    fn, calls = _flaky(list(errors))

    with pytest.raises(PermissionError) as info:
        fs_retry.retry_fs(fn, "a")
    assert info.value is errors[-1]                 # 마지막 예외를 그대로 올린다
    assert len(calls) == 1 + len(fs_retry.BACKOFF_S)
    assert slept == list(fs_retry.BACKOFF_S) == [0.2, 0.5, 1.0, 2.0]


@pytest.mark.parametrize("exc", [FileNotFoundError("없음"), _WinOtherError("없음"), ValueError("값")])
def test_non_lock_errors_propagate_immediately(monkeypatch, exc):
    slept = _no_wait(monkeypatch)
    fn, calls = _flaky([exc])

    with pytest.raises(type(exc)):
        fs_retry.retry_fs(fn, "a")
    assert len(calls) == 1 and slept == []


def test_winerror_sharing_violation_is_retried_even_as_plain_oserror(monkeypatch):
    slept = _no_wait(monkeypatch)
    fn, calls = _flaky([_WinLockError("다른 프로세스가 사용 중")])

    assert fs_retry.retry_fs(fn) == "done"
    assert len(calls) == 2 and slept == [0.2]


def test_rename_wrapper_retries_a_locked_rename(monkeypatch, tmp_path):
    """rename은 os.rename을 재시도로 감싼다 — 첫 시도가 잠김이어도 실제로 옮겨진다."""
    slept = _no_wait(monkeypatch)
    src, dst = tmp_path / "out.tmp", tmp_path / "out"
    src.mkdir()
    real_rename = os.rename
    attempts = []

    def locked_once(a, b):
        attempts.append(a)
        if len(attempts) == 1:
            raise PermissionError(13, "액세스가 거부되었습니다", str(a))
        real_rename(a, b)

    monkeypatch.setattr(fs_retry.os, "rename", locked_once)
    fs_retry.rename(str(src), str(dst))

    assert dst.is_dir() and not src.exists()
    assert len(attempts) == 2 and slept == [0.2]


def test_replace_and_rmtree_wrappers_work_on_real_files(tmp_path):
    a, b = tmp_path / "a.txt", tmp_path / "b.txt"
    a.write_text("new", encoding="utf-8")
    b.write_text("old", encoding="utf-8")
    fs_retry.replace(str(a), str(b))
    assert b.read_text(encoding="utf-8") == "new" and not a.exists()

    tree = tmp_path / "tree" / "sub"
    tree.mkdir(parents=True)
    (tree / "f.bin").write_bytes(b"x")
    fs_retry.rmtree(str(tmp_path / "tree"))
    assert not (tmp_path / "tree").exists()


def test_remove_wrapper_retries_a_locked_file(monkeypatch, tmp_path):
    """remove는 os.remove를 재시도로 감싼다 — 받은 zip을 백신이 잠깐 잡아도 지워진다(S1 검토 후속)."""
    slept = _no_wait(monkeypatch)
    z = tmp_path / "pkg.zip"
    z.write_bytes(b"zip")
    real_remove = os.remove
    attempts = []

    def locked_once(p):
        attempts.append(p)
        if len(attempts) == 1:
            raise PermissionError(13, "다른 프로세스가 파일을 사용 중입니다", str(p))
        real_remove(p)

    monkeypatch.setattr(fs_retry.os, "remove", locked_once)
    fs_retry.remove(str(z))
    assert not z.exists() and len(attempts) == 2 and slept == [0.2]
