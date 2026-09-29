# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_requirements_onnx.py
# TTS 의존성 목록(Lib/GptSoVits/requirements_onnx.txt)의 플랫폼 분기 정합성.
# 한국어 g2p mecab 백엔드: 윈도우=eunjeon, 리눅스=python-mecab-ko (sys_platform 마커)
# 문자열 검사가 아니라 packaging으로 마커를 실제 평가한다
# (마커가 주석 속으로 밀리는 회귀까지 잡기 위함 — PEP 508 문법 검증 겸용).
# ──────────────────────────────────────────────────────────────────────────────
import pathlib

import pytest
from packaging.requirements import Requirement

REQ = (pathlib.Path(__file__).resolve().parents[2]
       / "Lib" / "GptSoVits" / "requirements_onnx.txt")

# Lib/는 git 추적 밖이다 — 새 클론에는 없고 GptSoVits.zip이 이 파일까지 공급한다. 없으면 모듈 전체를 건너뛴다(보고서 R11).
pytestmark = pytest.mark.skipif(not REQ.is_file(),
                                reason="Lib/GptSoVits/requirements_onnx.txt 없음 — git 추적 밖(GptSoVits.zip이 공급)")


def _requirements():
    text = REQ.read_text(encoding="utf-8")
    reqs = []
    for ln in text.splitlines():
        ln = ln.split("#")[0].strip()  # 인라인 주석 제거 (Requirement는 주석 불허)
        if ln:
            reqs.append(Requirement(ln))
    return reqs


def _selected(platform):
    """해당 플랫폼에서 pip이 설치하게 될 패키지 이름 집합."""
    return {r.name for r in _requirements()
            if r.marker is None or r.marker.evaluate({"sys_platform": platform})}


def test_windows_selects_eunjeon_only():
    sel = _selected("win32")
    assert "eunjeon" in sel
    assert "python-mecab-ko" not in sel


def test_linux_selects_mecab_ko_only():
    sel = _selected("linux")
    assert "python-mecab-ko" in sel
    assert "eunjeon" not in sel


def test_all_lines_are_valid_pep508():
    assert len(_requirements()) >= 20  # 파싱 실패 시 Requirement()가 예외를 던진다
