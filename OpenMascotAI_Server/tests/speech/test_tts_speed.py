# ──────────────────────────────────────────────────────────────────────────────
# tests/speech/test_tts_speed.py
# TTS 말 속도 후처리(보고서 F24) — 합성된 WAV를 ffmpeg atempo로 늘이거나 줄인다. 진짜 ffmpeg는 돌리지 않는다: 실행기(run)를
# 가짜로 바꿔 넘긴 인자·입력·출력 처리만 본다. 실패(ffmpeg 없음·비정상 종료·시간 초과·WAV 아님)는 원본을 쓰고 로그는 종류마다 1줄.
# ──────────────────────────────────────────────────────────────────────────────
import io
import logging
import os
import subprocess
import wave

import pytest

import Core.runtime.server_config as server_config
import Core.speech.tts_client as tts_client
from Core.speech import tts_speed


def _wav(frames=1600, rate=32000, channels=1, width=2) -> bytes:
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(channels)
        w.setsampwidth(width)
        w.setframerate(rate)
        w.writeframes(bytes(range(256)) * (frames * channels * width // 256) + b"\x01" * (frames * channels * width % 256))
    return buf.getvalue()


class FakeRun:
    """subprocess.run 대역 — 받은 인자를 적어 두고, 정해 둔 결과를 돌려주거나 예외를 낸다."""

    def __init__(self, stdout=None, returncode=0, exc=None):
        self.calls = []
        self.stdout = stdout
        self.returncode = returncode
        self.exc = exc

    def __call__(self, args, input=None, capture_output=False, timeout=None, **kw):
        self.calls.append({"args": list(args), "input": input, "timeout": timeout, "kw": kw})
        if self.exc is not None:
            raise self.exc
        out = self.stdout if self.stdout is not None else (input or b"")[: len(input or b"") * 5 // 6]
        return subprocess.CompletedProcess(args, self.returncode, stdout=out, stderr=b"ffmpeg says no")


@pytest.fixture(autouse=True)
def _fresh_warnings():
    tts_speed.reset_warnings_for_tests()
    yield
    tts_speed.reset_warnings_for_tests()


@pytest.fixture
def fake_ffmpeg(monkeypatch, tmp_path):
    exe = tmp_path / "ffmpeg.exe"
    exe.write_bytes(b"")
    monkeypatch.setattr(tts_speed, "ffmpeg_path", lambda: str(exe))
    return str(exe)


def test_normal_speed_returns_the_same_bytes_without_running_ffmpeg(fake_ffmpeg):
    run = FakeRun()
    wav = _wav()
    assert tts_speed.apply_speed(wav, 1.0, run=run) is wav
    assert tts_speed.apply_speed(wav, 1.0004, run=run) is wav      # 반올림 오차는 1.0으로 본다
    assert run.calls == []


def test_speed_runs_atempo_on_raw_pcm_and_rebuilds_a_proper_wav(fake_ffmpeg):
    pcm = b"\x10\x00" * 1000
    run = FakeRun(stdout=pcm)
    out = tts_speed.apply_speed(_wav(frames=1600, rate=32000), 1.2, run=run)
    call = run.calls[0]
    args = call["args"]
    assert args[0] == fake_ffmpeg
    assert "atempo=1.200" in args
    assert args[args.index("-f") + 1] == "wav" and "pipe:0" in args and args[-1] == "pipe:1"
    # 출력은 원본과 같은 형식의 날 PCM — 파이프로 낸 WAV 머리글의 크기 칸이 틀리는 문제를 피하려고 머리글은 여기서 다시 쓴다
    assert args[args.index("-acodec") + 1] == "pcm_s16le" and args[args.index("-ar") + 1] == "32000"
    assert args[args.index("-ac") + 1] == "1"
    assert call["timeout"] == tts_speed.FFMPEG_TIMEOUT_SEC and call["input"].startswith(b"RIFF")
    with wave.open(io.BytesIO(out), "rb") as w:
        assert (w.getnchannels(), w.getsampwidth(), w.getframerate()) == (1, 2, 32000)
        assert w.getnframes() == 1000 and w.readframes(1000) == pcm


def test_stereo_and_8bit_formats_keep_their_shape(fake_ffmpeg):
    run = FakeRun(stdout=b"\x80\x80" * 300)
    out = tts_speed.apply_speed(_wav(frames=800, rate=22050, channels=2, width=1), 0.9, run=run)
    args = run.calls[0]["args"]
    assert args[args.index("-acodec") + 1] == "pcm_u8" and args[args.index("-ac") + 1] == "2"
    assert "atempo=0.900" in args
    with wave.open(io.BytesIO(out), "rb") as w:
        assert (w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes()) == (2, 1, 22050, 300)


def test_out_of_range_speed_is_clamped_to_the_setting_limits(fake_ffmpeg):
    run = FakeRun()
    tts_speed.apply_speed(_wav(), 4.0, run=run)
    tts_speed.apply_speed(_wav(), 0.2, run=run)
    assert "atempo=1.300" in run.calls[0]["args"] and "atempo=0.800" in run.calls[1]["args"]


@pytest.mark.parametrize("case", ["missing", "exit", "timeout", "oserror", "empty", "odd"])
def test_failures_fall_back_to_the_original_and_log_once(monkeypatch, fake_ffmpeg, caplog, case):
    if case == "missing":
        monkeypatch.setattr(tts_speed, "ffmpeg_path", lambda: None)
        run = FakeRun()
    elif case == "exit":
        run = FakeRun(returncode=1)
    elif case == "timeout":
        run = FakeRun(exc=subprocess.TimeoutExpired(["ffmpeg"], 10))
    elif case == "oserror":
        run = FakeRun(exc=OSError("cannot start"))
    elif case == "empty":
        run = FakeRun(stdout=b"")
    else:                                  # 샘플 크기로 나누어떨어지지 않는 출력 — 잘린 PCM
        run = FakeRun(stdout=b"\x01\x02\x03")
    wav = _wav()
    with caplog.at_level(logging.WARNING, logger=tts_speed.logger.name):
        assert tts_speed.apply_speed(wav, 1.2, run=run) is wav
        assert tts_speed.apply_speed(wav, 1.2, run=run) is wav
    warned = [r for r in caplog.records if r.name == tts_speed.logger.name]
    assert len(warned) == 1, [r.getMessage() for r in warned]        # 홍수 방지 — 같은 종류는 한 번만


def test_non_wav_input_is_returned_untouched(fake_ffmpeg):
    run = FakeRun()
    assert tts_speed.apply_speed(b"RIFFfake", 1.2, run=run) == b"RIFFfake"
    assert tts_speed.apply_speed(b"", 1.2, run=run) == b""
    assert run.calls == []


def test_ffmpeg_path_prefers_the_bundled_essential_file(monkeypatch, tmp_path):
    lib = tmp_path / "Lib"
    monkeypatch.setattr(server_config, "LIB_DIR", str(lib))
    monkeypatch.setattr(tts_speed.shutil, "which", lambda name: "/usr/bin/ffmpeg" if name == "ffmpeg" else None)
    assert tts_speed.ffmpeg_path() == "/usr/bin/ffmpeg"            # 필수 파일이 없으면 시스템 ffmpeg
    bundled = lib / "ffmpeg" / "ffmpeg.exe"
    bundled.parent.mkdir(parents=True)
    bundled.write_bytes(b"")
    assert tts_speed.ffmpeg_path() == str(bundled)
    monkeypatch.setattr(tts_speed.shutil, "which", lambda name: None)
    os.remove(bundled)
    assert tts_speed.ffmpeg_path() is None


def test_bundled_path_matches_the_essential_file_registry(monkeypatch, tmp_path):
    """ffmpeg 위치의 진본은 필수 파일 등록부(해제 폴더)와 필수 파일 점검(키 파일) — 같은 곳을 본다."""
    from Core.manager.registry import build_essential_registry
    from Core.runtime import essential_check
    monkeypatch.setattr(server_config, "LIB_DIR", str(tmp_path / "Lib"))
    item = next(i for i in build_essential_registry(system="Windows", gpus=[]) if i.key == "Ffmpeg")
    assert item.extract_dir == os.path.join(server_config.LIB_DIR, tts_speed.FFMPEG_DIR_NAME)
    assert essential_check._KEY_FILES["Ffmpeg"] == tts_speed.FFMPEG_EXE_NAME


def test_no_console_window_flag_on_windows(fake_ffmpeg, monkeypatch):
    run = FakeRun()
    tts_speed.apply_speed(_wav(), 1.1, run=run)
    kw = run.calls[0]["kw"]
    if os.name == "nt":
        assert kw.get("creationflags", 0) & subprocess.CREATE_NO_WINDOW
    assert kw.get("stdin") is None          # input= 로 넣는다(stdin 파이프는 run이 연다)


# ── tts_client가 합성 결과에 말 속도를 적용한다 ─────────────────────────────────
class _Resp:
    status_code = 200
    headers = {"Content-Type": "audio/wav"}
    content = b"RIFF-original"


def test_text_to_speech_applies_the_saved_speed(monkeypatch):
    seen = []
    monkeypatch.setattr(tts_client.requests, "post", lambda *a, **kw: _Resp())
    monkeypatch.setattr(tts_speed, "apply_speed", lambda wav, speed, **kw: seen.append((wav, speed)) or b"RIFF-faster")
    monkeypatch.setattr(server_config.TTS, "TTS_SPEED", 1.2)
    assert tts_client.text_to_speech("문장", "happy") == b"RIFF-faster"
    assert seen == [(b"RIFF-original", 1.2)]


def test_text_to_speech_failure_skips_the_speed_step(monkeypatch):
    class Bad(_Resp):
        status_code = 500
        text = "boom"

    seen = []
    monkeypatch.setattr(tts_client.requests, "post", lambda *a, **kw: Bad())
    monkeypatch.setattr(tts_speed, "apply_speed", lambda wav, speed, **kw: seen.append(speed) or wav)
    assert tts_client.text_to_speech("문장", "happy") is None
    assert seen == []
