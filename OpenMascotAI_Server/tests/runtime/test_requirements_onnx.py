# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_requirements_onnx.py
# TTS 의존성 목록의 플랫폼 분기 정합성과 두 목록의 일치.
#  - 서버에 함께 싣는 requirements-voice.txt(git 추적)와 GptSoVits.zip이 공급하는 Lib/GptSoVits/requirements_onnx.txt
#    두 파일에 같은 검사를 건다. 한국어 g2p mecab 백엔드: 윈도우=eunjeon, 리눅스=python-mecab-ko (sys_platform 마커).
#  - 문자열 검사가 아니라 packaging으로 마커를 실제 평가한다
#    (마커가 주석 속으로 밀리는 회귀까지 잡기 위함 — PEP 508 문법 검증 겸용).
#  - Lib/ 목록이 있으면 두 파일의 꾸러미 줄(주석·빈 줄 제외)이 같아야 한다 — zip을 다시 묶고 서버 목록을 안 맞춘 회귀를 잡는다.
# Platform-branch checks for both voice-engine requirement lists, and that the server copy matches the zip's list.
# ──────────────────────────────────────────────────────────────────────────────
import pathlib

import pytest
from packaging.requirements import Requirement

_SERVER = pathlib.Path(__file__).resolve().parents[2]
VOICE_REQ = _SERVER / "requirements-voice.txt"
LIB_REQ = _SERVER / "Lib" / "GptSoVits" / "requirements_onnx.txt"

# Lib/는 git 추적 밖이다 — 새 클론에는 없고 GptSoVits.zip이 이 파일까지 공급한다. 없으면 그 파일 검사만 건너뛴다(보고서 R11).
_LIB_MISSING = pytest.mark.skipif(not LIB_REQ.is_file(),
                                  reason="Lib/GptSoVits/requirements_onnx.txt 없음 — git 추적 밖(GptSoVits.zip이 공급)")

_LISTS = [pytest.param(VOICE_REQ, id="requirements-voice"),
          pytest.param(LIB_REQ, id="lib-requirements_onnx", marks=_LIB_MISSING)]


def _lines(path):
    """주석·빈 줄을 뺀 꾸러미 줄(순서 유지)."""
    out = []
    for ln in path.read_text(encoding="utf-8").splitlines():
        ln = ln.split("#")[0].strip()  # 인라인 주석 제거 (Requirement는 주석 불허)
        if ln:
            out.append(ln)
    return out


def _requirements(path):
    return [Requirement(ln) for ln in _lines(path)]


def _selected(path, platform):
    """해당 플랫폼에서 pip이 설치하게 될 패키지 이름 집합."""
    return {r.name for r in _requirements(path)
            if r.marker is None or r.marker.evaluate({"sys_platform": platform})}


def test_voice_list_is_shipped_with_the_server():
    assert VOICE_REQ.is_file()


@pytest.mark.parametrize("path", _LISTS)
def test_windows_selects_eunjeon_only(path):
    sel = _selected(path, "win32")
    assert "eunjeon" in sel
    assert "python-mecab-ko" not in sel


@pytest.mark.parametrize("path", _LISTS)
def test_linux_selects_mecab_ko_only(path):
    sel = _selected(path, "linux")
    assert "python-mecab-ko" in sel
    assert "eunjeon" not in sel


@pytest.mark.parametrize("path", _LISTS)
def test_all_lines_are_valid_pep508(path):
    assert len(_requirements(path)) >= 20  # 파싱 실패 시 Requirement()가 예외를 던진다


@_LIB_MISSING
def test_voice_list_matches_the_engine_zip_list():
    """서버에 싣는 목록은 GptSoVits.zip 안 목록과 꾸러미 줄이 같아야 한다(zip을 다시 묶으면 함께 맞춘다)."""
    assert _lines(VOICE_REQ) == _lines(LIB_REQ)
