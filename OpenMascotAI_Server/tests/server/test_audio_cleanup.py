import os
import time

import pytest

import Core.speech.audio_store as audio_store


@pytest.fixture
def audio_dir(tmp_path, monkeypatch):
    monkeypatch.setattr(audio_store, "AUDIO_SAVE_PATH", str(tmp_path))
    return tmp_path


def _make_wav(audio_dir, name, age_seconds=0):
    path = audio_dir / name
    path.write_bytes(b"RIFF")
    if age_seconds:
        old = time.time() - age_seconds
        os.utime(path, (old, old))
    return path


def test_cleanup_removes_all_wav_when_max_age_zero(audio_dir):
    """max_age_seconds=0이면(시작 시 전체 정리) 모든 .wav를 삭제한다."""
    a = _make_wav(audio_dir, "a.wav")
    b = _make_wav(audio_dir, "b.wav", age_seconds=3600)

    audio_store.cleanup_audio_files(0)

    assert not a.exists()
    assert not b.exists()


def test_cleanup_keeps_recent_wav_and_removes_old(audio_dir):
    """TTL이 지난 파일만 삭제하고 최근 파일은 남긴다."""
    recent = _make_wav(audio_dir, "recent.wav")
    old = _make_wav(audio_dir, "old.wav", age_seconds=3600)

    audio_store.cleanup_audio_files(1800)

    assert recent.exists()
    assert not old.exists()


def test_cleanup_ignores_non_wav_files(audio_dir):
    """.wav가 아닌 파일은 오래됐어도 건드리지 않는다."""
    other = _make_wav(audio_dir, "keep.txt", age_seconds=3600)

    audio_store.cleanup_audio_files(0)

    assert other.exists()


def test_cleanup_survives_missing_directory(tmp_path, monkeypatch):
    """폴더가 없어도 예외 없이 조용히 넘어간다."""
    monkeypatch.setattr(audio_store, "AUDIO_SAVE_PATH", str(tmp_path / "nope"))

    audio_store.cleanup_audio_files(0)


# ── temp_images TTL 정리 (스펙 3차 §A-6) ─────────────────────────

@pytest.fixture
def temp_image_dir(tmp_path, monkeypatch):
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    return tmp_path


def _make_image(image_dir, name, age_seconds=0):
    path = image_dir / name
    path.write_bytes(b"\xff\xd8\xff")
    if age_seconds:
        old = time.time() - age_seconds
        os.utime(path, (old, old))
    return path


def test_cleanup_temp_images_removes_old_files(temp_image_dir):
    """TTL이 지난 캡처 파일만 삭제하고 최근 파일은 남긴다."""
    recent = _make_image(temp_image_dir, "recent.jpg")
    old = _make_image(temp_image_dir, "old.png", age_seconds=3600)

    audio_store.cleanup_temp_images_dir(1800)

    assert recent.exists()
    assert not old.exists()


def test_cleanup_temp_images_removes_all_when_max_age_zero(temp_image_dir):
    """max_age_seconds=0이면(기동 시 정리) 확장자와 무관하게 전부 지운다."""
    a = _make_image(temp_image_dir, "a.jpg")
    b = _make_image(temp_image_dir, "b.png", age_seconds=10)

    audio_store.cleanup_temp_images_dir(0)

    assert not a.exists()
    assert not b.exists()


def test_cleanup_temp_images_survives_missing_directory(tmp_path, monkeypatch):
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path / "nope"))

    audio_store.cleanup_temp_images_dir(0)


# ── 임시 이미지 식별자 검증(보안 부록 S1) ─────────────────────────
# 관찰·알림·채팅·자비스 캡처가 클라가 보낸 image_id를 이 검증 하나로 임시 폴더 안의 실제 파일 경로로 바꾼다.

def test_resolve_temp_image_accepts_plain_file_name(temp_image_dir):
    _make_image(temp_image_dir, "3f2a-9c.jpg")
    assert audio_store.resolve_temp_image("3f2a-9c.jpg") == os.path.join(str(temp_image_dir), "3f2a-9c.jpg")


@pytest.mark.parametrize("bad", [None, 7, ["a.jpg"], "", ".", "..", " a.jpg", "a.jpg\x00"])
def test_resolve_temp_image_rejects_values_that_are_not_plain_names(temp_image_dir, bad):
    _make_image(temp_image_dir, "a.jpg")
    assert audio_store.resolve_temp_image(bad) is None


def test_resolve_temp_image_rejects_paths_and_keeps_outside_files(temp_image_dir, tmp_path_factory):
    """경로 성분이 섞인 값은 같은 이름의 임시 파일이 있어도 거부한다 — 폴더 밖 파일은 그대로 남는다."""
    outside_dir = tmp_path_factory.mktemp("outside")
    outside = _make_image(outside_dir, "keep.jpg")
    _make_image(temp_image_dir, "keep.jpg")
    for bad in (str(outside), os.path.join("..", outside_dir.name, "keep.jpg"),
                "sub/keep.jpg", "sub\\keep.jpg", "C:keep.jpg"):
        assert audio_store.resolve_temp_image(bad) is None, bad
    assert outside.exists()


def test_resolve_temp_image_rejects_missing_file_and_folder(temp_image_dir):
    (temp_image_dir / "folder").mkdir()
    assert audio_store.resolve_temp_image("nope.jpg") is None
    assert audio_store.resolve_temp_image("folder") is None


def test_is_temp_image_file_is_true_only_directly_inside_the_folder(temp_image_dir, tmp_path_factory):
    inside = _make_image(temp_image_dir, "in.jpg")
    outside_dir = tmp_path_factory.mktemp("outside")
    outside = _make_image(outside_dir, "out.jpg")
    (temp_image_dir / "sub").mkdir()
    nested = _make_image(temp_image_dir / "sub", "deep.jpg")
    assert audio_store.is_temp_image_file(str(inside)) is True
    assert audio_store.is_temp_image_file(str(outside)) is False
    assert audio_store.is_temp_image_file(os.path.join(str(temp_image_dir), "..", outside_dir.name, "out.jpg")) is False
    assert audio_store.is_temp_image_file(str(nested)) is False
    assert audio_store.is_temp_image_file(str(temp_image_dir)) is False
    assert audio_store.is_temp_image_file(None) is False


def test_cleanup_temp_images_deletes_only_inside_the_folder(temp_image_dir, tmp_path_factory):
    """턴 끝 정리는 임시 폴더 안쪽의 실제 파일만 지운다 — 폴더 밖 경로가 섞여도 그 파일은 남는다."""
    from Core.server.handlers.common import cleanup_temp_images
    inside = _make_image(temp_image_dir, "in.jpg")
    outside_dir = tmp_path_factory.mktemp("outside")
    outside = _make_image(outside_dir, "out.jpg")
    relative_out = os.path.join(str(temp_image_dir), "..", outside_dir.name, "out.jpg")

    cleanup_temp_images([str(inside), str(outside), relative_out, None, ""])

    assert not inside.exists()
    assert outside.exists()


def test_audio_cleanup_loop_sweeps_via_thread(tmp_path, monkeypatch):
    """오디오·temp_images 스윕은 이벤트 루프를 막지 않도록 asyncio.to_thread로 돈다."""
    import asyncio as asyncio_mod
    real_sleep = asyncio_mod.sleep   # asyncio.sleep을 패치하므로 실제 대기용 원본을 미리 붙잡아 둔다

    monkeypatch.setattr(audio_store, "AUDIO_SAVE_PATH", str(tmp_path / "audio"))
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path / "images"))
    calls = []

    async def fake_sleep(_):
        await real_sleep(0)          # 이벤트 루프에 제어를 한 번 양보(무한 바쁜 루프 방지)
        if len(calls) >= 2:
            raise asyncio_mod.CancelledError()

    async def fake_to_thread(fn, *args):
        calls.append((fn.__name__, args))
        return fn(*args)

    # audio_store.asyncio는 표준 asyncio 모듈 그 자체를 가리키므로, 아래 setattr은 이 프로세스 전체에서
    # asyncio.sleep을 바꿔친다 — monkeypatch가 테스트 종료 시 되돌려주지만, pytest-xdist 등으로
    # 병렬(다른 워커/스레드) 실행 중이면 그 사이 다른 테스트의 asyncio.sleep도 이 fake로 새 나간다.
    # 이 스위트를 직렬로만 돌리는 한 안전하다.
    monkeypatch.setattr(audio_store.asyncio, "sleep", fake_sleep)
    monkeypatch.setattr(audio_store.asyncio, "to_thread", fake_to_thread)

    async def run_bounded():
        await asyncio_mod.wait_for(audio_store.audio_cleanup_loop(), timeout=2.0)

    with pytest.raises((asyncio_mod.CancelledError, asyncio_mod.TimeoutError)):
        asyncio_mod.run(run_bounded())

    assert calls == [("cleanup_audio_files", (audio_store.AUDIO_TTL_SECONDS,)),
                      ("cleanup_temp_images_dir", (audio_store.TEMP_IMAGE_TTL_SECONDS,))]


@pytest.mark.parametrize("request_host,expected_host", [
    ("0.0.0.0", "localhost"),
    (None, "localhost"),
    ("192.168.0.7", "192.168.0.7"),
])
def test_store_wav_normalizes_host(tmp_path, monkeypatch, request_host, expected_host):
    monkeypatch.setattr(audio_store, "AUDIO_SAVE_PATH", str(tmp_path))
    fname, url = audio_store.store_wav(b"RIFFfake", request_host)
    assert (tmp_path / fname).read_bytes() == b"RIFFfake"
    assert url == f"http://{expected_host}:{audio_store.FILE_SERVER_PORT}/{fname}"


def test_ensure_dir_reports_failure_instead_of_raising(tmp_path, monkeypatch, caplog):
    """폴더를 만들 수 없어도(설치 폴더에 쓰기 권한 없음) 예외를 올리지 않는다 — 이 모듈은 메인 서버 import 때 폴더를 만들므로
    예외가 새면 서버가 사유 없이 import에서 죽는다(점검 2026-11-17 S-22). 사유는 로그 한 줄로 남긴다."""
    def refuse(path, exist_ok=False):
        raise PermissionError(13, "Access is denied", path)
    monkeypatch.setattr(audio_store.os, "makedirs", refuse)

    with caplog.at_level("ERROR", logger="server.audio"):
        assert audio_store._ensure_dir(str(tmp_path / "audio_files")) is False

    assert any("폴더를 만들지 못했습니다" in r.getMessage() and "쓰기 권한" in r.getMessage() for r in caplog.records)


def test_ensure_dir_creates_missing_folder(tmp_path):
    target = tmp_path / "a" / "audio_files"
    assert audio_store._ensure_dir(str(target)) is True and target.is_dir()
