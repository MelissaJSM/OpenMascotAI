# tests/ai/test_speaker.py
# Core/ai/speaker.py — 화자 검증 순수 함수·추출기 대역 커버.
import io
import os
import wave

import numpy as np
import pytest

import Core.runtime.server_config as server_config


def test_speaker_config_constants():
    assert server_config.SPEAKER.LOCATION_SPEAKER.endswith(os.path.join("Lib", "Speaker"))
    assert server_config.SPEAKER.MODEL_FILE.endswith(".onnx")
