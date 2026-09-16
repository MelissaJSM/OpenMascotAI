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
