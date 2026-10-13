# 사용자 중심 UI 덩어리 0 — 기본 화면 용어 검사 도구 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 공통 설계 §5의 용어 사전·기본 화면 금지어를 기계가 읽는 단일 출처 `scripts/ui/terms.json`으로 옮기고, 화면에서 모은 글 묶음을 그 규칙과 대조하는 공용 검사기 `scripts/ui/check_simple_view.py`를 만든다.

**Architecture:** `terms.json`은 세 부분이다 — `glossary`(사람용 용어 사전, 검사에는 안 씀), `banned`(기본 화면 금지 규칙, 정규식), `allow`(금지 규칙보다 먼저 지우는 허용 문구, 예: "캐릭터 말투(LoRA)"). 검사기는 순수 함수 `validate_terms`·`load_terms`·`find_violations`·`check_items`와 CLI `main`으로 이뤄진다. 화면 글을 모으는 수집기(관리 패널 playwright, 캐릭터 앱 글 쏟기)는 덩어리 1·2에서 만들고, 이 검사기에 `[{"lang", "where", "text"}]` JSON을 넘긴다. 스펙: `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §5·§7·§8.

**Tech Stack:** Python 3.13 표준 라이브러리(`re`·`json`·`argparse`·`dataclasses`·`pathlib`), pytest.

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`(이미 있고 스펙 커밋 5d73c092가 있다).
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다.
- 테스트는 `scripts/docs`처럼 모듈을 이름으로 import한다(`import check_simple_view as c`) — pytest가 테스트 파일 폴더를 sys.path 앞에 넣으므로 `__init__.py`는 만들지 않는다. 실행은 저장소 루트에서 `$PY -m pytest scripts/ui -q`.
- 한국어가 든 파일은 heredoc 대신 Write/Edit 도구로 쓴다. 이 환경의 Write/Edit는 `\uXXXX` 같은 이스케이프를 실제 문자로 풀어 저장한 사고가 있었다 — `terms.json`을 쓴 뒤 Task 1의 "제어 문자 없음" 테스트로 확인한다(정규식의 `\\b`·`\\s`가 백스페이스 등으로 바뀌면 이 테스트와 경계 테스트가 실패한다).
- 번역 게이트(`scripts/i18n`)는 클라이언트 C#·웹 JS·CSS·서버 `Core`만 검사하므로 `scripts/ui`의 한국어는 번역 표에 넣지 않는다.
- 커밋 메시지 끝에 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` 한 줄.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `scripts/ui/terms.json` (새) | 용어 사전(`glossary`) + 기본 화면 금지 규칙(`banned`) + 허용 문구(`allow`)의 단일 출처 |
| `scripts/ui/check_simple_view.py` (새) | 검사기 — `validate_terms`·`load_terms`(Task 1), `find_violations`(Task 2), `check_items`·`format_violation`·`main`(Task 3) |
| `scripts/ui/test_check_simple_view.py` (새) | 단위 테스트 — 파일 형식, 규칙별 걸림·안 걸림, 언어 구분, CLI 종료 코드 |
| `README.md` | "저장소 구성" 표의 `scripts/` 설명에 "기본 화면 용어 검사" 추가 |

규칙 이름(`id`)은 테스트가 직접 쓰므로 Task 1의 `terms.json`과 Task 2·3의 테스트가 같아야 한다: `acronym`, `vsync`, `context-ko`, `token-ko`, `quant-ko`, `context-en`, `token-en`, `quant-en`, `base-url`, `sampling`, `engine-names`, `data-terms`, `local-address`, `dev-tools`, `http-status`, `exception-name`, `log-tag`, `dev-file`, `about-me`, `lora`, `g-character-app-ko`, `g-character-app-en`, `g-server-names-ko`, `g-server-names-en`, `g-memory-ko`, `g-asr-ko`, `g-emotion-ko`, `g-tts-ko`, `g-restart-ko`, `g-debug-ko`, `g-debug-en`, `g-monitoring-ko`, `g-mapping-ko`, `g-preset-names-ko`, `g-preset-names-en`. 허용 문구: `allow-lora-ko`, `allow-lora-en`.

---

### Task 1: `terms.json`과 읽기·형식 검사

**Files:**
- Create: `scripts/ui/terms.json`
- Create: `scripts/ui/check_simple_view.py`
- Create: `scripts/ui/test_check_simple_view.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`scripts/ui/test_check_simple_view.py`를 아래 내용으로 만든다(Write 도구).

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_check_simple_view.py
# 기본 화면 용어 검사기 테스트 — terms.json 형식과 규칙별 걸림·안 걸림, CLI 종료 코드.
# 실행: (저장소 루트) C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q
# EN: Tests for the simple-view vocabulary gate (terms.json schema, per-rule hits and misses, CLI exit codes).
# ──────────────────────────────────────────────────────────────────────────────
import json
import re

import pytest

import check_simple_view as c


@pytest.fixture(scope="module")
def terms():
    return c.load_terms()


def test_terms_file_is_valid():
    raw = json.loads(c.TERMS_PATH.read_text(encoding="utf-8"))
    assert c.validate_terms(raw) == []


def test_terms_file_has_no_control_characters():
    # Write 도구가 이스케이프를 풀어 \b(백스페이스) 같은 제어 문자를 심은 사고를 막는다
    text = c.TERMS_PATH.read_text(encoding="utf-8")
    bad = sorted({hex(ord(ch)) for ch in text if ord(ch) < 0x20 and ch not in "\n\r\t"})
    assert bad == []


def test_validate_terms_reports_problems():
    raw = {
        "version": 1,
        "glossary": [{"ko": "서버"}],
        "banned": [
            {"id": "x", "langs": ["ko"], "pattern": "("},
            {"id": "x", "langs": ["jp"], "pattern": "a", "flags": "m"},
        ],
        "allow": [],
    }
    problems = c.validate_terms(raw)
    assert any("정규식 오류" in p for p in problems)
    assert any("id 중복 x" in p for p in problems)
    assert any("langs" in p for p in problems)
    assert any("flags" in p for p in problems)
    assert any("ko·en" in p for p in problems)


def test_load_terms_compiles_rules(terms):
    assert terms.banned and terms.allow and terms.glossary
    assert all(isinstance(rule.regex, re.Pattern) for rule in terms.banned + terms.allow)


def test_load_terms_rejects_broken_file(tmp_path):
    bad = tmp_path / "terms.json"
    bad.write_text(json.dumps({"version": 1, "glossary": [], "banned": [{"id": "x", "langs": ["ko"], "pattern": "("}],
                               "allow": []}), encoding="utf-8")
    with pytest.raises(ValueError, match="정규식 오류"):
        c.load_terms(bad)


def test_glossary_records_user_decisions(terms):
    # 사용자 결정(2026-10-13) — 이름이 바뀌면 스펙과 함께 바꿔야 한다
    pairs = {(g["ko"], g["en"]) for g in terms.glossary}
    assert ("캐릭터 말투(LoRA)", "character style (LoRA)") in pairs
    assert ("캐릭터 앱", "character app") in pairs
    assert ("관리 패널", "control panel") in pairs
    assert ("대화 기록", "chat history") in pairs
    assert ("접속 코드", "access code") in pairs
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'check_simple_view'`

- [ ] **Step 3: `terms.json` 작성**

`scripts/ui/terms.json`을 아래 내용 그대로 만든다(Write 도구). 정규식의 역슬래시는 JSON 안에서 두 번 쓴다(`\\b`).

```json
{
  "version": 1,
  "_doc": "기본 화면(고급 끔) 용어 검사의 단일 출처 — 스펙 docs/superpowers/specs/2026-10-13-user-centered-ui-design.md §5. glossary = 사람용 용어 사전(설명서·번역 기준, 검사에는 안 씀), banned = 기본 화면 금지 규칙(파이썬 정규식), allow = 금지 규칙보다 먼저 지우는 허용 문구. flags는 'i'(대소문자 무시)만. 새 허용 문구는 덩어리 설계에서 근거와 함께 추가한다.",
  "glossary": [
    {"ko": "서버", "en": "server", "replaces_ko": ["메인 서버", "수신"], "replaces_en": ["main server"]},
    {"ko": "관리 패널", "en": "control panel", "replaces_ko": ["서버 관리 창", "서버 관리 패널"], "replaces_en": ["admin panel"]},
    {"ko": "캐릭터 앱", "en": "character app", "replaces_ko": ["클라이언트", "클라"], "replaces_en": ["client"]},
    {"ko": "대화 모델", "en": "chat model", "replaces_ko": ["LLM"], "replaces_en": ["LLM"]},
    {"ko": "캐릭터 말투(LoRA)", "en": "character style (LoRA)", "replaces_ko": ["LoRA 단독 표기"], "replaces_en": ["LoRA alone"]},
    {"ko": "목소리", "en": "voice", "replaces_ko": ["TTS", "음성 합성"], "replaces_en": ["TTS"]},
    {"ko": "음성 인식", "en": "speech recognition", "replaces_ko": ["ASR", "음성인식"], "replaces_en": ["ASR"]},
    {"ko": "감정 분석", "en": "emotion analysis", "replaces_ko": ["감정분석", "필터"], "replaces_en": ["filter"]},
    {"ko": "웹 검색", "en": "web search", "replaces_ko": ["RAG", "ddgs"], "replaces_en": ["RAG", "ddgs"]},
    {"ko": "기억", "en": "memory", "replaces_ko": ["장기기억", "사실 기억"], "replaces_en": ["long-term memory"]},
    {"ko": "대화 기록", "en": "chat history", "replaces_ko": ["로그(캐릭터 앱의 대화 창)"], "replaces_en": ["Log"], "note": "'로그'는 '로그인'과 겹쳐 금지 규칙으로 만들지 않는다 — 사람 검토로 본다"},
    {"ko": "서버 기록", "en": "server log", "replaces_ko": ["System 로그", "LLM 로그"], "replaces_en": ["System log", "LLM log"], "note": "고급 화면"},
    {"ko": "그래픽카드", "en": "graphics card", "replaces_ko": ["GPU"], "replaces_en": ["GPU"]},
    {"ko": "그래픽카드 메모리", "en": "graphics memory", "replaces_ko": ["VRAM"], "replaces_en": ["VRAM"]},
    {"ko": "접속 코드", "en": "access code", "replaces_ko": ["접속 토큰", "토큰"], "replaces_en": ["access token", "token"]},
    {"ko": "다시 시작", "en": "restart", "replaces_ko": ["재부팅", "재기동"], "replaces_en": ["reboot"]},
    {"ko": "홈", "en": "Home", "replaces_ko": ["모니터링"], "replaces_en": ["Monitoring"]},
    {"ko": "다운로드", "en": "Downloads", "replaces_ko": ["라이브러리"], "replaces_en": ["Library"], "note": "'사용한 라이브러리'(소프트웨어 목록)와 겹쳐 금지 규칙으로 만들지 않는다"},
    {"ko": "데이터", "en": "Data", "replaces_ko": ["DB"], "replaces_en": ["DB"]},
    {"ko": "정보", "en": "About", "replaces_ko": ["About Me", "About me"], "replaces_en": ["About Me", "About me"]},
    {"ko": "도움말", "en": "Help", "replaces_ko": ["가이드"], "replaces_en": ["Guide"]},
    {"ko": "개발자 도구", "en": "developer tools", "replaces_ko": ["디버그"], "replaces_en": ["Debug"]},
    {"ko": "표정·모션 설정", "en": "expressions & motions", "replaces_ko": ["매핑", "슬롯"], "replaces_en": ["mapping", "slot"]},
    {"ko": "화면 품질: 최저·낮음·보통·높음·매우 높음·최고·직접 설정", "en": "display quality: Lowest·Low·Medium·High·Very high·Highest·Custom", "replaces_ko": ["프리셋 VeryLow…Ultra·Custom"], "replaces_en": ["preset VeryLow…Ultra"]},
    {"ko": "리얼톡", "en": "RealTalk", "replaces_ko": ["관찰", "화면 관찰"], "replaces_en": ["observe"], "note": "처음 나오는 곳에 '화면을 보고 먼저 말 걸기' 설명을 붙인다"},
    {"ko": "자비스 모드", "en": "Jarvis mode", "replaces_ko": [], "replaces_en": [], "note": "처음 나오는 곳에 '컴퓨터 일 시키기' 설명을 붙인다"},
    {"ko": "말 시작·끝 감지", "en": "voice detection", "replaces_ko": ["VAD"], "replaces_en": ["VAD"]}
  ],
  "banned": [
    {"id": "acronym", "langs": ["ko", "en"], "pattern": "(?<![A-Za-z0-9])(?:LLM|TTS|ASR|RAG|VAD|VRAM|GPU|MTP|SWA|KV|QAT|MSAA|FXAA|SMAA|TAA|PK|PID)s?(?![A-Za-z0-9])", "note": "용어 사전의 쉬운 말로 바꾸거나 고급 화면으로 옮긴다"},
    {"id": "vsync", "langs": ["ko", "en"], "pattern": "(?<![A-Za-z0-9])V-?Sync(?![A-Za-z0-9])", "flags": "i", "note": "그래픽 세부 설정은 고급 화면으로"},
    {"id": "context-ko", "langs": ["ko"], "pattern": "컨텍스트", "note": "고급 화면으로"},
    {"id": "token-ko", "langs": ["ko"], "pattern": "토큰", "note": "접속 토큰 → 접속 코드, 사용량 토큰은 고급 화면으로"},
    {"id": "quant-ko", "langs": ["ko"], "pattern": "양자화", "note": "고급 화면으로"},
    {"id": "context-en", "langs": ["en"], "pattern": "\\bcontext\\b(?!\\s+menu)", "flags": "i", "note": "advanced view"},
    {"id": "token-en", "langs": ["en"], "pattern": "\\btokens?\\b", "flags": "i", "note": "access token → access code; usage tokens go to the advanced view"},
    {"id": "quant-en", "langs": ["en"], "pattern": "\\bquantiz\\w*", "flags": "i", "note": "advanced view"},
    {"id": "base-url", "langs": ["ko", "en"], "pattern": "base_url", "flags": "i", "note": "고급 화면으로"},
    {"id": "sampling", "langs": ["ko", "en"], "pattern": "(?<![A-Za-z])(?:Temperature|Top[ -]?K|Top[ -]?P|Min[ -]?P|Penalty)(?![A-Za-z])", "flags": "i", "note": "샘플링은 고급 화면으로"},
    {"id": "engine-names", "langs": ["ko", "en"], "pattern": "(?<![A-Za-z0-9])(?:llama\\.cpp|Vulkan|CUDA|GPT-?SoVITS|FFmpeg|ONNX|SQLite|ddgs)(?![A-Za-z0-9])", "flags": "i", "note": "부품 이름 대신 하는 일(대화 엔진·목소리 엔진…)로"},
    {"id": "data-terms", "langs": ["ko", "en"], "pattern": "(?<![A-Za-z0-9])(?:DB|NULL)(?![A-Za-z0-9])", "note": "DB → 데이터"},
    {"id": "local-address", "langs": ["ko", "en"], "pattern": "localhost|(?<![0-9.])127\\.0\\.0\\.1(?![0-9])|(?<![0-9.])0\\.0\\.0\\.0(?![0-9])", "flags": "i", "note": "'이 컴퓨터'로"},
    {"id": "dev-tools", "langs": ["ko", "en"], "pattern": "(?<![A-Za-z0-9])(?:pip|python)(?![A-Za-z0-9])|exit code", "flags": "i", "note": "명령어 대신 할 일을 말로"},
    {"id": "http-status", "langs": ["ko", "en"], "pattern": "HTTP\\s*(?:Error\\s*)?[1-5][0-9]{2}|(?<![0-9])[45][0-9]{2}\\s+(?:Forbidden|Not Found|Bad Request|Unauthorized|Internal(?: Server)? Error|Service Unavailable|Bad Gateway|Gateway Timeout)", "flags": "i", "note": "원문은 ▸ 자세히 안으로"},
    {"id": "exception-name", "langs": ["ko", "en"], "pattern": "(?<![A-Za-z0-9])[A-Z][A-Za-z]*(?:Error|Exception)(?![A-Za-z0-9])", "note": "원문은 ▸ 자세히 안으로"},
    {"id": "log-tag", "langs": ["ko", "en"], "pattern": "\\[(?:INFO|WARNING|WARN|ERROR|DEBUG|SUCCESS|CRITICAL|TRACE)\\]", "note": "로그는 고급 화면(기록·진단)으로"},
    {"id": "dev-file", "langs": ["ko", "en"], "pattern": "\\.(?:json|gguf|exp3|motion3)(?![A-Za-z0-9])|(?<![A-Za-z0-9])(?:mmproj|gguf)(?![A-Za-z0-9])", "flags": "i", "note": "파일 경로 대신 표시 이름(경로는 풍선)으로"},
    {"id": "about-me", "langs": ["ko", "en"], "pattern": "About\\s+[Mm]e(?![A-Za-z])", "note": "→ 정보 / About"},
    {"id": "lora", "langs": ["ko", "en"], "pattern": "(?<![A-Za-z])lora(?![A-Za-z])", "flags": "i", "note": "→ 캐릭터 말투(LoRA) / character style (LoRA)"},
    {"id": "g-character-app-ko", "langs": ["ko"], "pattern": "클라이언트|클라(?!우드)", "note": "→ 캐릭터 앱"},
    {"id": "g-character-app-en", "langs": ["en"], "pattern": "(?<![A-Za-z])clients?(?![A-Za-z])", "flags": "i", "note": "→ character app"},
    {"id": "g-server-names-ko", "langs": ["ko"], "pattern": "메인\\s*서버|서버\\s*관리\\s*창|서버\\s*관리\\s*패널", "note": "→ 서버 / 관리 패널"},
    {"id": "g-server-names-en", "langs": ["en"], "pattern": "main server|admin panel", "flags": "i", "note": "→ server / control panel"},
    {"id": "g-memory-ko", "langs": ["ko"], "pattern": "장기\\s*기억|사실\\s*기억", "note": "→ 기억"},
    {"id": "g-asr-ko", "langs": ["ko"], "pattern": "음성인식", "note": "→ 음성 인식(띄어 씀)"},
    {"id": "g-emotion-ko", "langs": ["ko"], "pattern": "감정분석", "note": "→ 감정 분석(띄어 씀)"},
    {"id": "g-tts-ko", "langs": ["ko"], "pattern": "음성\\s*합성", "note": "→ 목소리"},
    {"id": "g-restart-ko", "langs": ["ko"], "pattern": "재부팅|재기동", "note": "→ 다시 시작"},
    {"id": "g-debug-ko", "langs": ["ko"], "pattern": "디버그", "note": "→ 개발자 도구"},
    {"id": "g-debug-en", "langs": ["en"], "pattern": "(?<![A-Za-z])debug(?![A-Za-z])", "flags": "i", "note": "→ developer tools"},
    {"id": "g-monitoring-ko", "langs": ["ko"], "pattern": "모니터링", "note": "→ 홈"},
    {"id": "g-mapping-ko", "langs": ["ko"], "pattern": "매핑|슬롯", "note": "→ 표정·모션 설정"},
    {"id": "g-preset-names-ko", "langs": ["ko"], "pattern": "(?<![A-Za-z])(?:VeryLow|Low|Medium|High|VeryHigh|Ultra|Custom|None)(?![A-Za-z])", "note": "→ 최저·낮음·보통·높음·매우 높음·최고·직접 설정·없음"},
    {"id": "g-preset-names-en", "langs": ["en"], "pattern": "VeryLow|VeryHigh", "note": "→ Lowest·Very high"}
  ],
  "allow": [
    {"id": "allow-lora-ko", "langs": ["ko"], "pattern": "캐릭터\\s*말투\\s*\\(LoRA\\)", "flags": "i", "note": "사용자 결정 2026-10-13 — LoRA는 이 형태로만"},
    {"id": "allow-lora-en", "langs": ["en"], "pattern": "character\\s+style\\s*\\(LoRA\\)", "flags": "i", "note": "user decision 2026-10-13"}
  ]
}
```

- [ ] **Step 4: 검사기의 읽기·형식 검사 부분 작성**

`scripts/ui/check_simple_view.py`를 아래 내용으로 만든다(Write 도구). Task 2·3에서 같은 파일에 함수를 덧붙인다.

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/check_simple_view.py
# 기본 화면(고급 끔) 용어 검사기 — 화면에서 모은 글에 개발 용어(금지어)가 있는지 찾는다.
# 단일 출처는 같은 폴더의 terms.json(용어 사전·금지 규칙·허용 문구). 스펙 2026-10-13 user-centered-ui §5·§7·§8.
# 수집은 각 프로그램 쪽 수집기(관리 패널 playwright, 캐릭터 앱 글 쏟기)가 하고, 이 파일은 대조만 한다.
#
#   python scripts/ui/check_simple_view.py collected.json   # 위반이 있으면 1, 없으면 0, 파일 오류면 2
#   python scripts/ui/check_simple_view.py --self-check      # terms.json만 검사
#
# collected.json = [{"lang": "ko"|"en", "where": "panel/home", "text": "화면에 보이는 글"}, ...]
# EN: Simple-view vocabulary gate. Matches collected on-screen text against the banned rules in terms.json
#     (after blanking allowed phrases such as "캐릭터 말투(LoRA)") and reports where/lang/rule/snippet.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
import re
import sys
from dataclasses import dataclass
from pathlib import Path

TERMS_PATH = Path(__file__).with_name("terms.json")
LANGS = ("ko", "en")
# 위반 앞뒤로 보여 줄 글자 수 — 어디서 나왔는지 알아볼 만큼만
SNIPPET_RADIUS = 15


@dataclass(frozen=True)
class Rule:
    """금지 규칙 또는 허용 문구 하나 — terms.json의 banned/allow 항목을 컴파일한 것."""
    id: str
    langs: tuple
    regex: re.Pattern
    note: str = ""


@dataclass(frozen=True)
class Terms:
    """terms.json 전체 — glossary는 사람용 표(검사에는 안 씀), banned·allow는 검사 규칙."""
    glossary: tuple
    banned: tuple
    allow: tuple


def validate_terms(raw: dict) -> list:
    """terms.json 내용의 문제 목록(빈 목록이면 정상). 판본·id 중복·언어·플래그·정규식·용어 사전 칸을 본다."""
    problems = []
    if raw.get("version") != 1:
        problems.append("version은 1이어야 합니다")
    seen = set()
    for section in ("banned", "allow"):
        for entry in raw.get(section, []):
            rid = entry.get("id")
            if not rid:
                problems.append(f"{section}: id 없음 — {entry}")
                continue
            if rid in seen:
                problems.append(f"{section}: id 중복 {rid}")
            seen.add(rid)
            langs = entry.get("langs") or []
            if not langs or any(lang not in LANGS for lang in langs):
                problems.append(f"{rid}: langs는 ko·en 중 하나 이상이어야 합니다")
            if set(entry.get("flags", "")) - {"i"}:
                problems.append(f"{rid}: flags는 'i'만 쓸 수 있습니다")
            pattern = entry.get("pattern")
            if not pattern:
                problems.append(f"{rid}: pattern 없음")
                continue
            try:
                re.compile(pattern)
            except re.error as e:
                problems.append(f"{rid}: 정규식 오류 {e}")
    for entry in raw.get("glossary", []):
        if not entry.get("ko") or not entry.get("en"):
            problems.append(f"용어 사전 항목에 ko·en 없음: {entry}")
    return problems


def _compile(entry: dict) -> Rule:
    flags = re.IGNORECASE if "i" in entry.get("flags", "") else 0
    return Rule(entry["id"], tuple(entry["langs"]), re.compile(entry["pattern"], flags), entry.get("note", ""))


def load_terms(path: Path = TERMS_PATH) -> Terms:
    """terms.json을 읽어 검사 규칙으로 만든다. 문제가 있으면 ValueError(문제 목록)."""
    raw = json.loads(Path(path).read_text(encoding="utf-8"))
    problems = validate_terms(raw)
    if problems:
        raise ValueError("terms.json 오류:\n" + "\n".join(problems))
    return Terms(
        glossary=tuple(raw.get("glossary", [])),
        banned=tuple(_compile(e) for e in raw.get("banned", [])),
        allow=tuple(_compile(e) for e in raw.get("allow", [])),
    )
```

- [ ] **Step 5: 테스트가 통과하는지 확인**

Run: `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q`
Expected: PASS — `6 passed`

- [ ] **Step 6: 커밋**

```bash
git add scripts/ui/terms.json scripts/ui/check_simple_view.py scripts/ui/test_check_simple_view.py
git commit -m "feat(ui-gate): 기본 화면 용어 사전·금지 규칙 단일 출처 scripts/ui/terms.json + 읽기·형식 검사(스펙 2026-10-13 §5·§8)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: 글 하나에서 금지어 찾기 `find_violations`

**Files:**
- Modify: `scripts/ui/check_simple_view.py` (파일 끝에 덧붙임)
- Modify: `scripts/ui/test_check_simple_view.py` (파일 끝에 덧붙임)

- [ ] **Step 1: 실패하는 테스트 작성**

`scripts/ui/test_check_simple_view.py` 끝에 덧붙인다(Edit 도구).

```python
def rule_ids(text, lang, terms):
    return [v.rule_id for v in c.find_violations(text, lang, terms)]


@pytest.mark.parametrize("text, rule", [
    ("LLM 로그", "acronym"),
    ("TTS 사용", "acronym"),
    ("GPU 선택", "acronym"),
    ("VRAM 부족", "acronym"),
    ("컨텍스트 13312", "context-ko"),
    ("접속 토큰", "token-ko"),
    ("캐시 양자화 f16", "quant-ko"),
    ("Temperature 0.8", "sampling"),
    ("Top K 40", "sampling"),
    ("llama.cpp (Vulkan) — b10903 설치됨", "engine-names"),
    ("DB 파일 경로", "data-terms"),
    ("서버 IP localhost", "local-address"),
    ("python -m pip install", "dev-tools"),
    ("확인 실패 — HTTPError: HTTP Error 404: Not Found", "exception-name"),
    ("확인 실패 — HTTPError: HTTP Error 404: Not Found", "http-status"),
    ("[16:54:22][system][INFO] 관리 서버 초기화", "log-tag"),
    ("oma_happy.exp3.json", "dev-file"),
    ("About me", "about-me"),
    ("LoRA 파일", "lora"),
    ("클라이언트 연결 (1)", "g-character-app-ko"),
    ("서버 {0} ≠ 클라 {1}", "g-character-app-ko"),
    ("서버 관리 창에서 확인", "g-server-names-ko"),
    ("장기기억 사용", "g-memory-ko"),
    ("음성인식 사용", "g-asr-ko"),
    ("서버 재부팅", "g-restart-ko"),
    ("디버그", "g-debug-ko"),
    ("매핑 편집", "g-mapping-ko"),
    ("VSync 끄기", "vsync"),
    ("분석 해상도 High", "g-preset-names-ko"),
    ("안티앨리어싱 None", "g-preset-names-ko"),
])
def test_korean_banned_terms_are_reported(terms, text, rule):
    assert rule in rule_ids(text, "ko", terms)


@pytest.mark.parametrize("text", [
    "캐릭터 말투(LoRA)",
    "캐릭터 말투 (LoRA): 루시아",
    "NVIDIA RTX A6000 (48GB)",
    "Windows에 로그인하면 관리 패널 실행",
    "Live2D · VRM 모델 가져오기",
    "참조 음성 파일(wav)",
    "로그인할 때 자동 실행",
    "클라우드 저장",
    "서버 주소 192.168.0.10",
    "음성 인식 사용",
    "대화 모델을 불러오는 중… 보통 30초 안팎",
    "그래픽카드 메모리 36.6 / 47.4GB",
    "볼륨 100%",
    "사용한 라이브러리",
])
def test_plain_korean_passes(terms, text):
    assert rule_ids(text, "ko", terms) == []


@pytest.mark.parametrize("text, rule", [
    ("Access token", "token-en"),
    ("Context size 32000", "context-en"),
    ("Quantization", "quant-en"),
    ("Client connection", "g-character-app-en"),
    ("Open the admin panel", "g-server-names-en"),
    ("Debug", "g-debug-en"),
    ("LLM log", "acronym"),
    ("lucia.lora.gguf", "lora"),
    ("lucia.lora.gguf", "dev-file"),
    ("Preset VeryHigh", "g-preset-names-en"),
])
def test_english_banned_terms_are_reported(terms, text, rule):
    assert rule in rule_ids(text, "en", terms)


@pytest.mark.parametrize("text", [
    "Character style (LoRA)",
    "Right-click opens the context menu",
    "Explorations of the floral garden",
    "Volume 3 dB",
    "Chat model",
    "Control panel",
    "Error",
])
def test_plain_english_passes(terms, text):
    assert rule_ids(text, "en", terms) == []


def test_rules_only_apply_to_their_language(terms):
    # 한국어 전용 규칙(컨텍스트)은 영어 글에서 찾지 않는다
    assert "context-ko" not in rule_ids("컨텍스트", "en", terms)


def test_glossary_acronyms_are_banned_in_both_languages(terms):
    # 용어 사전이 대신하는 약어(LLM·TTS·GPU·DB …)는 두 언어 모두 기본 화면에서 걸려야 한다
    acronyms = {r for g in terms.glossary for r in g.get("replaces_en", []) if re.fullmatch(r"[A-Z]{2,5}", r)}
    assert acronyms >= {"LLM", "TTS", "ASR", "RAG", "GPU", "VRAM", "DB", "VAD"}
    for word in sorted(acronyms):
        assert rule_ids(word, "ko", terms), word
        assert rule_ids(word, "en", terms), word


def test_violation_carries_where_match_snippet_and_note(terms):
    v = c.find_violations("왼쪽 메뉴 맨 아래 LLM 로그 창을 엽니다", "ko", terms, where="panel/home")[0]
    assert (v.where, v.lang, v.rule_id, v.match) == ("panel/home", "ko", "acronym", "LLM")
    assert "LLM 로그" in v.snippet
    assert v.note


def test_unknown_language_is_rejected(terms):
    with pytest.raises(ValueError):
        c.find_violations("텍스트", "jp", terms)
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q`
Expected: FAIL — `AttributeError: module 'check_simple_view' has no attribute 'find_violations'`

- [ ] **Step 3: 구현**

`scripts/ui/check_simple_view.py` 끝(`load_terms` 아래)에 덧붙인다(Edit 도구).

```python
@dataclass(frozen=True)
class Violation:
    """기본 화면에서 찾은 금지어 하나 — 어디서(where)·어느 언어·무슨 규칙·찾은 말·앞뒤 글·고치는 방향(note)."""
    where: str
    lang: str
    rule_id: str
    match: str
    snippet: str
    note: str = ""


def _blank_allowed(text: str, lang: str, terms: Terms) -> str:
    """허용 문구를 같은 길이의 공백으로 바꾼다 — 위치(앞뒤 글)는 그대로 두고 금지 규칙만 피하게."""
    for rule in terms.allow:
        if lang in rule.langs:
            text = rule.regex.sub(lambda m: " " * len(m.group(0)), text)
    return text


def find_violations(text: str, lang: str, terms: Terms, where: str = "") -> list:
    """글 하나에서 그 언어에 걸리는 금지어를 모두 찾는다(규칙 순서 → 글 안 위치 순서)."""
    if lang not in LANGS:
        raise ValueError(f"lang은 ko·en 중 하나여야 합니다: {lang!r}")
    scan = _blank_allowed(text, lang, terms)
    found = []
    for rule in terms.banned:
        if lang not in rule.langs:
            continue
        for m in rule.regex.finditer(scan):
            start, end = m.start(), m.end()
            snippet = text[max(0, start - SNIPPET_RADIUS):end + SNIPPET_RADIUS].replace("\n", " ")
            found.append(Violation(where, lang, rule.id, text[start:end], snippet, rule.note))
    return found
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

Run: `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q`
Expected: PASS — `71 passed`(Task 1의 6 + 매개변수화 30 + 14 + 10 + 7 + 단일 4)

- [ ] **Step 5: 커밋**

```bash
git add scripts/ui/check_simple_view.py scripts/ui/test_check_simple_view.py
git commit -m "feat(ui-gate): find_violations — 허용 문구(캐릭터 말투(LoRA))를 먼저 지우고 언어별 금지 규칙 대조, 위치·앞뒤 글·고치는 방향

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: 글 묶음 검사와 명령줄 `check_items`·`main`

**Files:**
- Modify: `scripts/ui/check_simple_view.py` (파일 끝에 덧붙임)
- Modify: `scripts/ui/test_check_simple_view.py` (파일 끝에 덧붙임)

- [ ] **Step 1: 실패하는 테스트 작성**

`scripts/ui/test_check_simple_view.py` 끝에 덧붙인다(Edit 도구).

```python
def test_check_items_collects_all(terms):
    items = [
        {"lang": "ko", "where": "a", "text": "LLM"},
        {"lang": "en", "where": "b", "text": "Chat model"},
        {"lang": "en", "where": "c", "text": "Access token"},
    ]
    got = [(v.where, v.rule_id) for v in c.check_items(items, terms)]
    assert got == [("a", "acronym"), ("c", "token-en")]


def test_check_items_names_items_without_where(terms):
    got = c.check_items([{"lang": "ko", "text": "디버그"}], terms)
    assert got[0].where == "#0"


@pytest.mark.parametrize("item", [{"lang": "ko"}, {"lang": "jp", "text": "x"}, "LLM"])
def test_check_items_rejects_bad_items(terms, item):
    with pytest.raises(ValueError, match="0번 항목"):
        c.check_items([item], terms)


def test_format_violation_shows_note(terms):
    v = c.find_violations("클라이언트 연결", "ko", terms, where="panel/home")[0]
    line = c.format_violation(v)
    assert line.startswith("panel/home [ko] g-character-app-ko: '클라이언트'")
    assert line.endswith("(→ 캐릭터 앱)")


def _write(tmp_path, items):
    path = tmp_path / "collected.json"
    path.write_text(json.dumps(items, ensure_ascii=False), encoding="utf-8")
    return str(path)


def test_cli_returns_1_and_prints_violations(tmp_path, capsys):
    path = _write(tmp_path, [{"lang": "ko", "where": "panel/llm", "text": "컨텍스트 13312"}])
    assert c.main([path]) == 1
    out = capsys.readouterr().out
    assert "panel/llm [ko] context-ko" in out
    assert "검사 1개 · 위반 1건" in out


def test_cli_returns_0_when_clean(tmp_path, capsys):
    path = _write(tmp_path, [{"lang": "ko", "where": "panel/home", "text": "준비됨"}])
    assert c.main([path]) == 0
    assert "검사 1개 · 위반 0건" in capsys.readouterr().out


def test_cli_self_check(capsys):
    assert c.main(["--self-check"]) == 0
    assert "terms.json 정상" in capsys.readouterr().out


def test_cli_reports_broken_terms_file(tmp_path, capsys):
    bad = tmp_path / "terms.json"
    bad.write_text(json.dumps({"version": 1, "glossary": [], "banned": [{"id": "x", "langs": ["ko"], "pattern": "("}],
                               "allow": []}), encoding="utf-8")
    assert c.main(["--terms", str(bad), "--self-check"]) == 2
    assert "정규식 오류" in capsys.readouterr().out


def test_cli_reports_bad_collected_file(tmp_path, capsys):
    path = _write(tmp_path, [{"lang": "ko"}])
    assert c.main([path]) == 2
    assert "0번 항목" in capsys.readouterr().out
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q`
Expected: FAIL — `AttributeError: module 'check_simple_view' has no attribute 'check_items'`

- [ ] **Step 3: 구현**

`scripts/ui/check_simple_view.py` 끝(`find_violations` 아래)에 덧붙인다(Edit 도구).

```python
def check_items(items, terms: Terms) -> list:
    """수집기 결과(글 묶음) 전체를 검사한다. 형식이 틀린 항목이 있으면 ValueError(몇 번 항목인지)."""
    found = []
    for index, item in enumerate(items):
        if not isinstance(item, dict) or not isinstance(item.get("text"), str) or item.get("lang") not in LANGS:
            raise ValueError(f"{index}번 항목 형식 오류 — "
                             f"{{\"lang\": \"ko\"|\"en\", \"where\": \"…\", \"text\": \"…\"}} 이어야 합니다: {item!r}")
        found.extend(find_violations(item["text"], item["lang"], terms, item.get("where") or f"#{index}"))
    return found


def format_violation(v: Violation) -> str:
    """사람이 읽는 한 줄 — 어디서·어느 언어·무슨 규칙·찾은 말·앞뒤 글·(고치는 방향)."""
    line = f"{v.where} [{v.lang}] {v.rule_id}: '{v.match}' — …{v.snippet}…"
    return f"{line} ({v.note})" if v.note else line


def _utf8_stdout() -> None:
    # 윈도우 콘솔(cp949)에서 '—'·'…'·한국어 출력이 예외로 멈추지 않게 — 바꾸지 못해도 검사는 계속한다
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except (AttributeError, ValueError, OSError):
        pass


def main(argv=None) -> int:
    """명령줄 진입점 — 위반이 있으면 1, 없으면 0, 용어 파일·수집 파일이 잘못됐으면 2."""
    parser = argparse.ArgumentParser(description="기본 화면(고급 끔) 금지어 검사 — 스펙 2026-10-13 user-centered-ui §5-3")
    parser.add_argument("collected", nargs="?",
                        help='수집기가 만든 JSON — [{"lang": "ko", "where": "panel/home", "text": "…"}]')
    parser.add_argument("--terms", default=str(TERMS_PATH), help="용어 파일(기본: 같은 폴더의 terms.json)")
    parser.add_argument("--self-check", action="store_true", help="terms.json만 검사한다")
    args = parser.parse_args(argv)
    _utf8_stdout()
    try:
        terms = load_terms(Path(args.terms))
    except (ValueError, OSError) as e:
        print(e)
        return 2
    if args.self_check:
        print(f"terms.json 정상 — 금지 규칙 {len(terms.banned)}개 · 허용 문구 {len(terms.allow)}개 · "
              f"용어 {len(terms.glossary)}개")
        return 0
    if not args.collected:
        parser.error("검사할 JSON 파일이 필요합니다(또는 --self-check)")
    try:
        items = json.loads(Path(args.collected).read_text(encoding="utf-8"))
        violations = check_items(items, terms)
    except (ValueError, OSError) as e:
        print(e)
        return 2
    for v in violations:
        print(format_violation(v))
    print(f"검사 {len(items)}개 · 위반 {len(violations)}건")
    return 1 if violations else 0


if __name__ == "__main__":
    sys.exit(main())
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

Run: `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q`
Expected: PASS — `82 passed`(Task 2까지 71 + 이번 11)

- [ ] **Step 5: 명령줄을 직접 돌려 본다**

Run: `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe scripts/ui/check_simple_view.py --self-check`
Expected: `terms.json 정상 — 금지 규칙 35개 · 허용 문구 2개 · 용어 27개`, 종료 코드 0

- [ ] **Step 6: 커밋**

```bash
git add scripts/ui/check_simple_view.py scripts/ui/test_check_simple_view.py
git commit -m "feat(ui-gate): check_items·명령줄 — 수집기 JSON을 받아 위반 줄과 요약 출력, 종료 코드 0/1/2·--self-check

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: README 도구 설명과 전체 확인

**Files:**
- Modify: `README.md` ("저장소 구성" 표의 `scripts/` 줄)

- [ ] **Step 1: README 한 줄 고치기**

`README.md`의 아래 줄을 Edit 도구로 바꾼다.

바꾸기 전:
```markdown
| 도구 | [`scripts/`](scripts/) | 릴리스 패키징, 설명서 검사·촬영, 번역 게이트 |
```

바꾼 뒤:
```markdown
| 도구 | [`scripts/`](scripts/) | 릴리스 패키징, 설명서 검사·촬영, 번역 게이트, 기본 화면 용어 검사(`scripts/ui`) |
```

- [ ] **Step 2: 전체 확인**

Run: `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui scripts/docs -q`
Expected: PASS — `104 passed`(scripts/ui 82 + scripts/docs 22)

Run: `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe scripts/ui/check_simple_view.py --self-check`
Expected: `terms.json 정상 — 금지 규칙 35개 · 허용 문구 2개 · 용어 27개`

- [ ] **Step 3: 커밋**

```bash
git add README.md
git commit -m "docs: README 저장소 구성 표에 기본 화면 용어 검사(scripts/ui) 추가

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

## 이 계획이 하지 않는 것(다음 덩어리)
- 관리 패널의 화면 글 수집기(playwright, 고급 끔 상태 탭별)와 '고급 설정 보기' 스위치 — 덩어리 1 설계에서.
- 캐릭터 앱의 화면 글 쏟기(`-settingstab` 확장)와 분류 표시 — 덩어리 2 설계에서.
- 지금 화면을 이 검사기로 돌리면 위반이 많이 나오는 것이 정상이다. 각 덩어리가 끝날 때 0건이 되어야 한다(스펙 §2-4).
