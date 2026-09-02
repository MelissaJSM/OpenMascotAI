# tests/wavgen.py — 테스트용 WAV 생성기(기본 = 서버가 요구하는 16kHz 모노 16bit).
import io
import wave

import numpy as np


def make_wav(seconds=3.0, rate=16000, channels=1, width=2, freq=220.0) -> bytes:
    n = int(seconds * rate)
    t = np.arange(n) / rate
    pcm = (np.sin(2 * np.pi * freq * t) * 0.3 * 32767).astype("<i2")
    if channels == 2:
        pcm = np.repeat(pcm, 2)
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(channels); w.setsampwidth(width); w.setframerate(rate)
        # WAV의 8bit PCM은 부호 없는(unsigned) 표준 — signed로 쓰면 다른 도구가 못 읽는다.
        w.writeframes(pcm.tobytes() if width == 2 else ((pcm >> 8) + 128).astype("u1").tobytes())
    return buf.getvalue()
