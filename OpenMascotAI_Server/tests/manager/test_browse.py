import ctypes
import os
from types import SimpleNamespace

import pytest

from Core.manager import browse, path_guard
from Core.manager.browse import list_dir, list_roots
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401

# UNC(네트워크 공유)·장치 이름 공간 경로 — 구분자를 섞어 쓴 모양과 앞뒤 공백까지(검토 W3 #1)
NETWORK_OR_DEVICE = [r"\\host\share", "//host/share", r"\/host/share", r"/\host\share", r"  \\host\share\voices  ",
                     r"\\?\C:\Windows", "//?/C:/Windows", r"\\?\UNC\host\share", r"\\.\pipe\x", r"\??\C:\x"]


def _remote_like(arg) -> bool:
    """테스트 쪽 독립 판정 — 역슬래시로 맞춘 글이 \\(UNC·장치) 또는 \\??\\로 시작하는가(검사 대상 모듈을 쓰지 않는다)."""
    text = str(arg).replace("/", "\\").strip()
    return text.startswith("\\\\") or text.startswith("\\??\\")


def _refuse_file_system(monkeypatch):
    """UNC·장치 경로로 들어온 파일 시스템·경로 해석 호출을 기록하고 바로 실패시킨다(그 밖의 호출은 진짜로 넘긴다 — pytest 자신도
    os.path를 쓴다). GetLongPathNameW는 가짜 windll로 모두 기록한다. 부른 이름 목록을 돌려준다."""
    calls = []

    def guarded(name, real):
        def fn(*a, **kw):
            if a and _remote_like(a[0]):
                calls.append(name)
                raise AssertionError(f"{name}을(를) 불렀다 — UNC·장치 경로는 파일 시스템을 건드리기 전에 거부해야 한다")
            return real(*a, **kw)
        return fn

    def long_name(*a):
        calls.append("GetLongPathNameW")
        raise AssertionError("GetLongPathNameW를 불렀다 — 원격 공유에 접속한다")

    monkeypatch.setattr(browse.os.path, "abspath", guarded("abspath", os.path.abspath))
    monkeypatch.setattr(browse.os.path, "isdir", guarded("isdir", os.path.isdir))
    monkeypatch.setattr(browse.os, "scandir", guarded("scandir", os.scandir))
    monkeypatch.setattr(ctypes, "windll", SimpleNamespace(kernel32=SimpleNamespace(GetLongPathNameW=long_name)),
                        raising=False)
    return calls


@pytest.mark.parametrize("bad", NETWORK_OR_DEVICE)
def test_list_dir_refuses_network_and_device_paths_before_any_file_system_call(monkeypatch, bad):
    """GET /api/browse는 쓰기가 아니라 Origin을 보지 않는다 — 패널 밖 요청이 UNC 경로를 주면 원격 SMB 접속(자격 증명 전송)이
    생길 수 있다. 경로 글자만 보고 거부한다(abspath·isdir·scandir·GetLongPathNameW 0회, 라우트는 OSError를 404로)."""
    calls = _refuse_file_system(monkeypatch)
    with pytest.raises(OSError):
        list_dir(bad, exts=[".wav"])
    assert browse.long_path(bad) == bad
    assert calls == []


@pytest.mark.parametrize("path, kind", [(r"\\host\share", "network"), ("//host/share/x", "network"),
                                        (r"\/host/share", "network"), (r"\\?\C:\x", "device"), ("//?/C:/x", "device"),
                                        (r"\\.\pipe\x", "device"), (r"\??\C:\x", "device"), (r"C:\Users\me", None),
                                        (r"Z:\shared\voices", None), ("relative\\x", None), ("/home/me", None)])
def test_path_guard_classifies_by_the_written_form_only(path, kind):
    """공용 판정(Core/manager/path_guard — 참조 음성 미리듣기와 같은 규칙): 장치·네트워크는 글자로만 가린다. 드라이브 문자 경로
    (연결한 네트워크 드라이브 Z:\\ 포함)는 그대로 허용."""
    assert path_guard.is_device_path(path) == (kind == "device")
    assert path_guard.is_remote_or_device(path) == (kind is not None)
    if kind == "network":
        assert path_guard.is_network_path(path)


def test_list_dir_still_opens_drive_letter_paths(monkeypatch):
    """드라이브 문자로 연결한 네트워크 드라이브(Z:\\)는 예전처럼 연다 — 거부는 UNC·장치 표기만이다."""
    seen = []
    monkeypatch.setattr(ctypes, "windll", SimpleNamespace(kernel32=SimpleNamespace(GetLongPathNameW=lambda *a: 0)),
                        raising=False)
    monkeypatch.setattr(browse.os.path, "isdir", lambda p: seen.append(p) or False)
    with pytest.raises(NotADirectoryError):
        list_dir(r"Z:\shared\voices", exts=None)
    assert seen and seen[0].lower().startswith("z:")


def test_browse_route_answers_404_for_a_unc_path_without_listing_it(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        listed = []
        monkeypatch.setattr(browse.os, "scandir", lambda p: listed.append(p) or iter(()))
        r = c.get("/api/browse", params={"dir": r"\\host\share"})
    assert r.status_code == 404 and listed == []


def test_list_dir_returns_dirs_and_filtered_files(tmp_path):
    (tmp_path / "sub").mkdir()
    (tmp_path / "model.gguf").write_bytes(b"x" * 10)
    (tmp_path / "readme.txt").write_text("x")
    out = list_dir(str(tmp_path), exts=[".gguf"])
    assert [d["name"] for d in out["dirs"]] == ["sub"]
    assert [f["name"] for f in out["files"]] == ["model.gguf"]
    assert out["files"][0]["size"] == 10
    assert os.path.normpath(out["path"]) == os.path.normpath(str(tmp_path))
    assert out["parent"]  # 루트가 아니면 부모가 있다


def test_list_dir_no_ext_filter_lists_all(tmp_path):
    (tmp_path / "a.bin").write_text("x")
    out = list_dir(str(tmp_path), exts=None)
    assert [f["name"] for f in out["files"]] == ["a.bin"]


def test_list_dir_nonexistent_raises():
    import pytest
    with pytest.raises(NotADirectoryError):
        list_dir(r"Z:\no\such\dir_12345", exts=None)


def test_list_roots_nonempty():
    roots = list_roots()
    assert roots and all(os.path.isdir(r) for r in roots)


@pytest.mark.skipif(os.name != "nt", reason="8.3 짧은 이름은 Windows만")
def test_list_dir_gives_long_paths_for_short_names(tmp_path):
    """참조 음성 미리듣기는 허용 폴더(사용자 폴더 등)를 글자로 먼저 비교한다(보고서 F18) — 선택기가 8.3 짧은 이름
    (C:\\Users\\RPIO_D~1\\…)을 그대로 돌려주면 사용자 폴더 안의 파일도 거부된다. 선택기는 긴 경로를 준다."""
    import ctypes
    (tmp_path / "voice.wav").write_bytes(b"RIFF")
    buf = ctypes.create_unicode_buffer(32768)
    assert ctypes.windll.kernel32.GetShortPathNameW(str(tmp_path), buf, len(buf))
    short = buf.value
    out = list_dir(short, exts=[".wav"])
    assert "~" not in out["path"] or "~" in os.path.realpath(str(tmp_path)), out["path"]
    assert os.path.normcase(out["path"]) == os.path.normcase(os.path.realpath(str(tmp_path)))
    assert os.path.normcase(out["parent"]) == os.path.normcase(os.path.dirname(os.path.realpath(str(tmp_path))))


def test_browse_route_offers_the_user_folder_as_the_starting_place(tmp_path, monkeypatch):
    """선택기는 빈 시작점이면 사용자 폴더(홈)에서 연다 — 미리 들을 수 있는 파일이 거기 있다(설명서 tts-filter-rag)."""
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/browse").json()
    assert body["home"] and os.path.isabs(body["home"]) and "~" not in os.path.basename(body["home"])
    assert os.path.normcase(body["home"]) == os.path.normcase(os.path.realpath(os.path.expanduser("~")))
