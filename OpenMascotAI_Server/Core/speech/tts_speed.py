# ──────────────────────────────────────────────────────────────────────────────
# Core/speech/tts_speed.py
# TTS 말 속도 후처리(보고서 F24) — ONNX TTS 서버는 속도 인자를 무시하므로 합성된 WAV를 ffmpeg atempo로 늘이거나 줄인다
# (음높이는 그대로). 1.0이면 아무것도 하지 않는다. ffmpeg는 필수 파일(Lib/ffmpeg/ffmpeg.exe, 등록부 Core/manager/registry)을
# 먼저 쓰고 없으면 시스템 ffmpeg(리눅스). 출력은 원본과 같은 형식의 날 PCM으로 받아 WAV 머리글을 여기서 다시 쓴다 — 파이프로
# 낸 WAV는 머리글의 크기 칸을 되돌아가 고칠 수 없어 재생기마다 다르게 읽힌다. 실패(ffmpeg 없음·비정상 종료·시간 초과·WAV가
# 아님·잘린 출력)는 원본을 그대로 쓰고 경고는 종류마다 한 번만 남긴다(문장마다 반복되는 홍수 방지).
# 부르는 곳: Core/speech/tts_client.text_to_speech(채팅·관찰·알림·스트리밍 문장 — 모든 합성 경로가 여기를 지난다)와
# 관리 패널 미리듣기(Core/manager/tts_preview).
# EN: Post-processes synthesized WAV bytes with ffmpeg's atempo filter to apply the speaking-speed setting (the ONNX
#     TTS server ignores speed). Uses the bundled Lib/ffmpeg/ffmpeg.exe, else ffmpeg on PATH; asks for raw PCM in the
#     source format and rebuilds the WAV header. Any failure returns the original bytes and logs once per failure kind.
# ──────────────────────────────────────────────────────────────────────────────
import io
import logging
import os
import shutil
import subprocess
import threading
import wave

import Core.runtime.server_config as server_config

logger = logging.getLogger("system.tts_speed")

FFMPEG_DIR_NAME = "ffmpeg"          # Lib/ 아래 필수 파일 해제 폴더 — Core/manager/registry의 Ffmpeg extract_dir와 같다
FFMPEG_EXE_NAME = "ffmpeg.exe"      # 필수 파일 판정 키 파일(Core/runtime/essential_check._KEY_FILES["Ffmpeg"])과 같다
FFMPEG_TIMEOUT_SEC = 10             # 한 문장 변환 상한 — 넘으면 원본으로(문장 하나가 수 초를 넘는 일은 없다)
_IDENTITY_TOLERANCE = 0.005         # 1.0과 이만큼 이내면 손대지 않는다(슬라이더 반올림 오차)
# WAV 표본 크기(바이트) → ffmpeg 날 PCM 형식·코덱 — 원본과 같은 형식으로 받아 그대로 다시 싼다
_PCM_FORMATS = {1: ("u8", "pcm_u8"), 2: ("s16le", "pcm_s16le"), 3: ("s24le", "pcm_s24le"), 4: ("s32le", "pcm_s32le")}

_warned: set = set()
_warn_lock = threading.Lock()


def reset_warnings_for_tests() -> None:
    """테스트용 — '한 번만 경고' 기록을 비운다."""
    with _warn_lock:
        _warned.clear()


def _warn_once(kind: str, message: str) -> None:
    """같은 종류의 실패는 프로세스당 한 번만 경고한다 — 문장마다 같은 줄이 쌓이지 않게."""
    with _warn_lock:
        if kind in _warned:
            return
        _warned.add(kind)
    logger.warning(message)


def ffmpeg_path():
    """쓸 ffmpeg 실행 파일 경로 — 필수 파일(Lib/ffmpeg/ffmpeg.exe)이 있으면 그것, 없으면 PATH의 ffmpeg, 둘 다 없으면 None."""
    bundled = os.path.join(server_config.LIB_DIR, FFMPEG_DIR_NAME, FFMPEG_EXE_NAME)
    if os.path.isfile(bundled):
        return bundled
    return shutil.which("ffmpeg")


def is_identity(speed) -> bool:
    """이 배율이면 손댈 필요가 없는가(1.0 근처)."""
    return abs(float(speed) - 1.0) < _IDENTITY_TOLERANCE


def _wav_params(wav: bytes):
    """WAV 바이트 → (채널 수, 표본 크기, 표본율). PCM WAV가 아니거나 읽을 수 없으면 None(그대로 쓴다)."""
    if not wav or not wav.startswith(b"RIFF"):
        return None
    try:
        with wave.open(io.BytesIO(wav), "rb") as w:
            params = (w.getnchannels(), w.getsampwidth(), w.getframerate())
    except (wave.Error, EOFError, OSError):
        return None
    channels, width, rate = params
    if channels < 1 or rate < 1 or width not in _PCM_FORMATS:
        return None
    return params


def _ffmpeg_args(exe: str, speed: float, channels: int, width: int, rate: int) -> list:
    """WAV를 표준 입력으로 받아 atempo를 건 뒤 같은 형식의 날 PCM을 표준 출력으로 내는 명령줄."""
    fmt, codec = _PCM_FORMATS[width]
    return [exe, "-hide_banner", "-loglevel", "error", "-nostdin",
            "-f", "wav", "-i", "pipe:0",
            "-filter:a", f"atempo={speed:.3f}",
            "-f", fmt, "-acodec", codec, "-ar", str(rate), "-ac", str(channels), "pipe:1"]


def _pack_wav(pcm: bytes, channels: int, width: int, rate: int) -> bytes:
    """날 PCM → 크기 칸이 맞는 WAV 바이트."""
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(channels)
        w.setsampwidth(width)
        w.setframerate(rate)
        w.writeframes(pcm)
    return buf.getvalue()


def apply_speed(wav: bytes, speed, *, run=subprocess.run) -> bytes:
    """합성된 WAV에 말 속도를 적용한 WAV를 돌려준다 — 1.0이거나 처리할 수 없으면 받은 바이트 그대로.

    speed는 설정 범위(0.8~1.3)로 다시 붙인다(미리듣기처럼 저장 검증을 안 거친 값 방어). run은 테스트가 바꿔 끼우는
    subprocess.run 자리다. 블로킹(프로세스 하나) — 이벤트 루프에서는 스레드로 부른다."""
    speed = server_config.normalize_tts_speed(speed)
    if is_identity(speed):
        return wav
    params = _wav_params(wav)
    if params is None:
        _warn_once("not_wav", "⚠️ [말 속도] 합성 결과가 PCM WAV가 아니라 원래 속도로 둡니다")   # loc-ignore — 로그
        return wav
    exe = ffmpeg_path()
    if not exe:
        _warn_once("missing", "⚠️ [말 속도] ffmpeg를 찾지 못해 원래 속도로 재생합니다 — 다운로드 탭에서 '소리 변환 도구'를 받으세요")   # loc-ignore — 로그
        return wav
    channels, width, rate = params
    kwargs = {"input": wav, "capture_output": True, "timeout": FFMPEG_TIMEOUT_SEC}
    if os.name == "nt":
        kwargs["creationflags"] = subprocess.CREATE_NO_WINDOW     # 메인 서버(창 없음)에서 콘솔 창이 번쩍이지 않게
    try:
        done = run(_ffmpeg_args(exe, speed, channels, width, rate), **kwargs)
    except subprocess.TimeoutExpired:
        _warn_once("timeout", f"⚠️ [말 속도] ffmpeg가 {FFMPEG_TIMEOUT_SEC}초 안에 끝나지 않아 원래 속도로 둡니다")   # loc-ignore — 로그
        return wav
    except OSError as e:
        _warn_once("start", f"⚠️ [말 속도] ffmpeg를 실행하지 못해 원래 속도로 둡니다: {e}")   # loc-ignore — 로그
        return wav
    pcm = done.stdout or b""
    if done.returncode != 0:
        detail = (done.stderr or b"").decode("utf-8", "replace").strip()[:200]
        _warn_once("exit", f"⚠️ [말 속도] ffmpeg 오류(종료 코드 {done.returncode})로 원래 속도로 둡니다: {detail}")   # loc-ignore — 로그
        return wav
    frame = channels * width
    if not pcm or len(pcm) % frame:
        _warn_once("output", "⚠️ [말 속도] ffmpeg 출력이 비었거나 잘려 원래 속도로 둡니다")   # loc-ignore — 로그
        return wav
    return _pack_wav(pcm, channels, width, rate)
