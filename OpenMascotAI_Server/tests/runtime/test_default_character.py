# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_default_character.py
# 새 설치의 기본 캐릭터 히요리(스펙 2026-12-02 release-1.0.0 §3-0·§7) — server_config의 코드 기본값.
#   · DB가 없거나(읽기 실패 포함) 칸이 NULL이면 이름 "히요리"·설명 = Core/llm/default_concept.txt
#   · 저장된 값은 빈 문자열이어도 그대로(사용자가 일부러 비운 설명을 덮지 않는다), 다른 이름도 그대로
#   · 설명 파일이 없거나 못 읽으면 ""(import 때 예외를 올리지 않는다)
#   · 설명 파일은 UTF-8·LF·BOM 없음, 부록 A 본문
# 실 DB(data/lucia.db)는 건드리지 않는다 — DB_PATH는 tmp로, 전역은 스냅샷으로 되돌린다.
# EN: Fresh-install default character (Hiyori) — code defaults when the settings row/column is missing,
#     saved values (even empty) kept, missing concept file → "" without raising, file format checks.
# ──────────────────────────────────────────────────────────────────────────────
import json
import os
import sqlite3
import subprocess
import sys

import pytest

import Core.runtime.server_config as server_config
from Core.db.sql_schema import ensure_schema

SERVER_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CONCEPT_FIRST_LINE = ("당신은 '모모세 히요리(桃瀬 ひより)'입니다. 오빠를 가족처럼 여기며, 곁에서 오빠의 컴퓨터 일을 대신 해 주는 "
                      "조수이기도 한걸. 1인칭은 항상 \"히요리\", 상대는 언제나 \"오빠\"라고 부르는 거야.")
CONCEPT_LAST_LINE = "실행하지 않은 일을 했다고 말하지 않습니다. 도구를 부르지 않았다면 \"했어\"라고 하지 마세요."


@pytest.fixture
def keep_config():
    """전역 설정과 읽기 실패·불러옴 기록을 스냅샷으로 떠 두었다가 되돌린다 — 실 DB를 다시 읽지 않는다(DB 없는 환경에서도 새지 않게)."""
    snap = server_config.snapshot()
    err, loaded = server_config.last_load_error(), server_config.ever_loaded()
    yield
    server_config._apply(snap)
    server_config._LOAD_ERROR, server_config._EVER_LOADED = err, loaded


def _seed_db(tmp_path, monkeypatch, **cols) -> None:
    """tmp에 스키마+시드 행(id=1)을 만들고(cols는 UPDATE로 심는다) DB_PATH를 그리로 돌린다."""
    db_path = str(tmp_path / "lucia.db")
    conn = sqlite3.connect(db_path)
    ensure_schema(conn)
    if cols:
        conn.execute("UPDATE serverSettings SET " + ", ".join(f"{k} = ?" for k in cols) + " WHERE id = 1",
                     tuple(cols.values()))
        conn.commit()
    conn.close()
    monkeypatch.setattr(server_config, "DB_PATH", db_path)


# ── 설명 파일 ─────────────────────────────────────────────────────────────────
def test_default_concept_file_is_utf8_lf_without_bom_and_holds_the_persona():
    with open(server_config.DEFAULT_CONCEPT_PATH, "rb") as f:
        raw = f.read()
    assert not raw.startswith(b"\xef\xbb\xbf"), "BOM 없이"
    assert b"\r" not in raw, "줄 끝은 LF"
    assert raw.endswith(b"\n")
    text = raw.decode("utf-8")
    lines = text.splitlines()
    assert lines[0] == CONCEPT_FIRST_LINE
    assert lines[-1] == CONCEPT_LAST_LINE
    for head in ("[정체성]", "[성격]", "[오빠와의 관계]", "[일을 대하는 태도]", "[말투]", "[금지]", "[절대 규칙]"):
        assert head in lines, head


def test_default_constants_are_hiyori():
    assert server_config.DEFAULT_CHARACTER_NAME == "히요리"
    with open(server_config.DEFAULT_CONCEPT_PATH, encoding="utf-8") as f:
        assert server_config.DEFAULT_CHARACTER_CONCEPT == f.read().strip()
    assert server_config.DEFAULT_CHARACTER_CONCEPT.startswith("당신은 '모모세 히요리")


def test_missing_or_unreadable_concept_file_gives_empty_text(tmp_path):
    assert server_config._read_default_concept(str(tmp_path / "없는파일.txt")) == ""
    assert server_config._read_default_concept(str(tmp_path)) == "", "폴더(못 읽음)도 예외 없이 빈 글"
    broken = tmp_path / "broken.txt"
    broken.write_bytes(b"\xff\xfe\xfa not utf-8")
    assert server_config._read_default_concept(str(broken)) == "", "UTF-8이 아니어도 예외 없이 빈 글"


def test_concept_file_with_bom_is_read_without_feff(tmp_path):
    """편집기가 BOM을 붙여 다시 저장해도 시스템 프롬프트 맨 앞에 U+FEFF가 들어가지 않는다."""
    bom_file = tmp_path / "bom.txt"
    bom_file.write_bytes(b"\xef\xbb\xbf" + "당신은 히요리입니다.\n".encode("utf-8"))
    got = server_config._read_default_concept(str(bom_file))
    assert not got.startswith("﻿")
    assert got == "당신은 히요리입니다."


# ── 새 설치(DB 없음·칸 NULL) ───────────────────────────────────────────────────
def test_fresh_install_without_a_readable_db_uses_hiyori():
    """DB를 못 읽는 새 프로세스(첫 import) — 클래스 기본값이 히요리여야 한다. 실 DB를 열지 않게 sqlite3.connect를 막고 따로 띄운다."""
    code = (
        "import json, sqlite3\n"
        "def _no_db(*a, **k):\n"
        "    raise sqlite3.OperationalError('test: no db')\n"
        "sqlite3.connect = _no_db\n"
        "import Core.runtime.server_config as s\n"
        "print(json.dumps({'loaded': s.ever_loaded(), 'name': s.LLM.LLM_CHARACTER_NAME,\n"
        "                  'concept_is_default': s.LLM.LLM_CHAT_FORMAT == s.DEFAULT_CHARACTER_CONCEPT,\n"
        "                  'concept_len': len(s.LLM.LLM_CHAT_FORMAT)}))\n"
    )
    out = subprocess.run([sys.executable, "-X", "utf8", "-c", code], cwd=SERVER_ROOT,
                         capture_output=True, text=True, encoding="utf-8", timeout=120)
    assert out.returncode == 0, out.stderr
    got = json.loads(out.stdout.strip().splitlines()[-1])
    assert got["loaded"] is False
    assert got["name"] == "히요리"
    assert got["concept_is_default"] is True and got["concept_len"] > 0


def test_null_columns_use_hiyori(tmp_path, monkeypatch, keep_config):
    _seed_db(tmp_path, monkeypatch)            # 시드 행만 — character_name·character_concept는 NULL
    assert server_config.reload() is True
    assert server_config.LLM.LLM_CHARACTER_NAME == "히요리"
    assert server_config.LLM.LLM_CHAT_FORMAT == server_config.DEFAULT_CHARACTER_CONCEPT


def test_saved_empty_strings_are_kept(tmp_path, monkeypatch, keep_config):
    """사용자가 일부러 비운 이름·설명은 기본값으로 덮지 않는다."""
    _seed_db(tmp_path, monkeypatch, character_name="", character_concept="")
    assert server_config.reload() is True
    assert server_config.LLM.LLM_CHARACTER_NAME == ""
    assert server_config.LLM.LLM_CHAT_FORMAT == ""


def test_saved_values_are_kept(tmp_path, monkeypatch, keep_config):
    _seed_db(tmp_path, monkeypatch, character_name="루시아 발렌타인", character_concept="기존 설명")
    assert server_config.reload() is True
    assert server_config.LLM.LLM_CHARACTER_NAME == "루시아 발렌타인"
    assert server_config.LLM.LLM_CHAT_FORMAT == "기존 설명"


def test_apply_without_character_keys_falls_back_to_hiyori(keep_config):
    """_apply의 키 없음 = DB 칸 NULL — 설정 저장(PUT 머지)·DB 초기화 뒤 reload와 같은 경로."""
    server_config._apply_llm_character({"CHARACTER_NAME": "다른 이름", "CHARACTER_CONCEPT": "다른 설명"})
    server_config._apply_llm_character({})
    assert server_config.LLM.LLM_CHARACTER_NAME == "히요리"
    assert server_config.LLM.LLM_CHAT_FORMAT == server_config.DEFAULT_CHARACTER_CONCEPT
    snap = server_config.snapshot()
    assert snap["CHARACTER_NAME"] == "히요리"
    assert snap["CHARACTER_CONCEPT"] == server_config.DEFAULT_CHARACTER_CONCEPT
