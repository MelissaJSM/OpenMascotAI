# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/collect_panel.py
# 관리 패널 기본 화면 글 모으기 — 사용자 중심 UI 덩어리 1 검증(스펙 2026-10-13 control-panel-ui §9-1).
# 관리 서버(scripts/docs/run_manager.py)를 playwright 창으로 ?view=simple&lang=ko|en 주소로 열고, 상태 다섯(STATES 표 — 평소·처음 설치·
# 문제 발생·외부 서비스·받는 중)마다 정한 탭과 하위 화면(SUB_VIEWS — 다운로드 탭의 'Qwen3.8 27B'·'캐릭터 말투(LoRA)')을 돌며 화면에 보이는
# 글·입력칸 안내 글·선택지 글을 모아 check_simple_view.py 형식([{"lang", "where", "text"}])으로 저장한 뒤 검사한다. 평소는 사이드바와 보이는
# 탭 전부(where = sidebar·tab/<탭>·tab/library/<하위>), 가짜 상태는 그 상태의 탭만(where 앞에 '<상태>/').
# 서버는 바꾸지 않는다(읽기 전용): /api/ 아래 GET이 아닌 요청은 서버로 보내지 않고 브라우저 안에서 답하고({"ok": true} — 예상 메모리
# 계산만 WRITE_ANSWERS의 답), 소켓은 서버 → 페이지 쪽만 잇는다. 가짜 상태는 서버를 바꾸지 않고 진짜 GET 응답·소켓 status 틀 위에 그 상태의
# 값만 덧씌운다(나머지 칸은 진짜 그대로). 누르는 것은 사이드바 탭 버튼과 하위 탭 버튼뿐 — [설정 적용]·동작 버튼은 누르지 않는다.
# 덧씌우기가 빗나가 평소 화면을 그 상태로 모으는 조용한 통과를 막는다(8단계 검토): 가짜 상태마다 그 상태가 그려졌다는 표시(STATES의 marker —
# 문제 카드·처음 설정 카드·요금 줄·받는 중 막대)가 보여야 하고, 부팅 뒤 서버 → 페이지 소켓 글이 하나 이상 와야 한다(상태 틀 덧씌우기가 소켓을
# 거친다) — 아니면 2.
# 기본 접기(<details> — '▸ 더 알려 주기' 등)는 펼쳐서 모으고, '▸ 자세히'(data-detail)·사용자 데이터 칸(data-user-text)·글 상자 내용·숨은
# 요소(checkVisibility로 가른다)·숨은 선택지는 모으지 않는다. 마우스를 올려야 보이는 풍선 도움말(title)도 모으지 않는다 — 기본 화면 조각의
# 풍선은 정적 게이트(OpenMascotAI_Server/tests/manager/test_basic_view_copy.py)가 본다.
# 상태·언어마다 새 브라우저 문맥이다(세션 저장소의 '처음 설정' 기억이 상태끼리 섞이지 않게).
# 판정 로직은 순수 함수로 두고 playwright는 collect() 안에서만 지연 import 한다(conda 환경의 pytest에는 playwright가 없다).
# 종료 코드 — 0: 통과 · 1: 금지어 위반 · 2: 검사를 못 했다(수집 실패·시간 초과·한 자리에서 0개 수집·가짜 상태가 그려지지 않음·소켓 글이 오지
# 않음·브라우저 기본 창이 뜸·검사 파일 오류). 쓰고 있는 관리 패널 자리(3990~4009)를 가리키면 경고 한 줄을 먼저 찍는다(그래도 쓰지는 않는다).
#
# 모은 글에는 로그 줄 같은 사용자 데이터가 섞일 수 있어 git 추적에서 빠진 .superpowers/ 아래에 저장한다.
#   uv run --offline --with "playwright==1.63.0" python scripts/ui/collect_panel.py --base-url http://127.0.0.1:3986 --out .superpowers/ui-audit/after-8.json
#   (위 명령에 --state problem --lang ko 처럼 붙이면 그 상태·언어만 — 둘 다 여러 번 줄 수 있다)
#   python scripts/ui/check_simple_view.py .superpowers/ui-audit/after-8.json      # 모은 파일만 다시 검사
# EN: Collects the control panel's simple-view text with playwright into the check_simple_view.py input format, then runs
#     the checker. Five states (normal, first run, problem, external service, downloading) are faked on top of the real GET
#     responses and the socket's status frames without touching the server: every non-GET /api request is answered inside
#     the browser and page-to-server socket messages are dropped. Per state it visits a fixed list of tabs plus the Downloads
#     sub-tabs, opens the plain folds (never the "Details" folds) and also gathers every option of non-user-data selects.
#     Each faked state must show its marker (problem card, first-run card, cost line, download bar) and at least one
#     server-to-page socket frame must arrive after boot, so a fake that misses cannot pass quietly.
#     Exit codes: 0 pass, 1 banned-term violations, 2 could not check (collection failed, a spot gathered nothing, a faked
#     state did not render, no socket frame, a native browser dialog appeared, timed out). Warns when pointed at 3990-4009.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import copy
import json
from collections import Counter
from dataclasses import dataclass, field
from pathlib import Path
from urllib.parse import urlencode, urlsplit

# 기본 주소 — 따로 띄운 확인용 관리 서버(scripts/docs/run_manager.py --port 3986). 쓰고 있는 관리 패널(3990)을 기본으로 두지 않는다
# (check_panel_behavior.py와 같다 — 계획 8)
DEFAULT_BASE_URL = "http://127.0.0.1:3986"
# 쓰고 있는 관리 패널이 앉는 포트 자리(3990부터 비어 있는 곳) — 이 자리를 가리키면 경고 한 줄(live_port_warning). 쓰기는 브라우저가 답하므로
# 막지는 않는다(check_panel_behavior.py도 같은 경고)
LIVE_PORTS = range(3990, 4010)
LANGS = ("ko", "en")
VIEWS = ("simple", "advanced")
STATE_NAMES = ("normal", "first_run", "problem", "external", "downloading")

# 화면에 보이는 글을 모으는 스크립트(인자: CSS 선택자). 숨은 요소(display:none·visibility:hidden·opacity 0·접힌 details 안)는
# checkVisibility()로 가려 뺀다 — getClientRects()는 접힌 details 안 글에도 영역이 있다고 답해 숨김 판정에 못 쓴다.
# 사용자 데이터(data-user-text)·'▸ 자세히'(data-detail)·글 상자는 뺀다. select 안 글은 걷기에서 빼고 따로 — 사용자 데이터·'▸ 자세히' 밖의
# 보이는 select는 숨지 않은 선택지(option.hidden·display:none이 아닌 것) 글을 모두 넣는다(펼쳐야 보이는 목록도 기본 화면 글이다).
# 입력칸 안내 글(placeholder)도 넣고, 글 안의 연속 공백·줄바꿈은 한 칸으로 접는다.
# 마우스를 올려야 보이는 풍선 도움말(title)은 모으지 않는다 — 정적 게이트가 본다(스펙 §9-1, 계획 8).
# 아래는 파이썬 일반(raw 아닌) 문자열이다 — 공백 정규식의 역슬래시는 소스에 두 개를 써야 실행되는 JS에 하나로 들어간다.
VISIBLE_TEXTS_JS = """(selector) => {
  const root = document.querySelector(selector);
  if (!root) return [];
  const SKIP = '[data-user-text], [data-detail], script, style, template, textarea, select';
  const QUIET = '[data-user-text], [data-detail]';
  const shown = (el) => el.checkVisibility({ checkVisibilityCSS: true, checkOpacity: true });
  const fold = (s) => (s || '').replace(/\\s+/g, ' ').trim();
  const out = [];
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    const node = walker.currentNode;
    const el = node.parentElement;
    const text = fold(node.nodeValue);
    if (!text || !el || el.closest(SKIP) || !shown(el)) continue;
    out.push(text);
  }
  for (const el of root.querySelectorAll('input[placeholder], textarea[placeholder]')) {
    if (el.closest(QUIET) || !shown(el)) continue;
    if (fold(el.placeholder)) out.push(fold(el.placeholder));
  }
  for (const el of root.querySelectorAll('select')) {
    if (el.closest(QUIET) || !shown(el)) continue;
    for (const opt of el.options) {
      if (opt.hidden || getComputedStyle(opt).display === 'none') continue;
      if (fold(opt.text)) out.push(fold(opt.text));
    }
  }
  return out;
}"""

# 지금 보이는 사이드바 탭 이름 — 고급 전용 탭은 기본 화면에서 숨어 있어 빠진다.
VISIBLE_TABS_JS = """() => Array.from(document.querySelectorAll('#sidebar .nav-btn'))
  .filter((b) => getComputedStyle(b).display !== 'none' && b.getClientRects().length > 0)
  .map((b) => b.dataset.tab)"""

# 기본 접기 펼치기(인자: CSS 선택자) — 보이는 닫힌 <details> 중 '▸ 자세히'(data-detail — 공용 details.js의 details.more와 정보 탭의
# '사용한 라이브러리와 모델')·사용자 데이터 안의 것을 뺀 것(캐릭터 탭 '더 알려 주기'·'더 자세히 적기', 목소리 탭 '캐릭터 목소리 바꾸기' —
# details.fold). 접기 안의 접기는 바깥이 펼쳐져야 보이므로 바뀌는 것이 없을 때까지 몇 번 되풀이한다. 요약줄을 누르는 대신 open을 켠다 —
# 같은 펼침이고(toggle 이벤트도 같다) 누르기가 탭의 위임 클릭 처리기에 닿지 않는다. 펼친 수를 돌려준다.
OPEN_FOLDS_JS = """(selector) => {
  const root = document.querySelector(selector);
  if (!root) return 0;
  const shown = (el) => el.checkVisibility({ checkVisibilityCSS: true, checkOpacity: true });
  let opened = 0;
  for (let round = 0; round < 5; round += 1) {
    const closed = Array.from(root.querySelectorAll('details:not([open])'))
      .filter((d) => !d.closest('[data-detail], [data-user-text]') && shown(d));
    if (!closed.length) break;
    for (const d of closed) d.open = true;
    opened += closed.length;
  }
  return opened;
}"""

# 부팅이 끝났는가 — 탭 구역은 부팅이 끝나야 채워진다(정보 탭만 정적). 비어 있는 구역이 하나도 없을 때까지 기다린다.
BOOTED_JS = "() => document.querySelectorAll('#content > section.tab:empty').length === 0"

# 가짜 상태가 그려졌다는 표시인가(인자: [[CSS 선택자, 없어야 할 클래스 또는 null], …]) — 모든 요소가 있고 보이며(checkVisibility) 그 클래스가
# 없으면 참. STATES의 marker가 쓴다.
MARKER_JS = """(conditions) => conditions.every(([selector, absent]) => {
  const el = document.querySelector(selector);
  if (!el || !el.checkVisibility({ checkVisibilityCSS: true, checkOpacity: true })) return false;
  return !absent || !el.classList.contains(absent);
})"""
MARKER_WAIT_MS = 5000     # 표시 탭을 연 뒤 표시가 보이기까지 기다리는 한도(늦은 응답·첫 상태 프레임)
FRAME_WAIT_MS = 5000      # 부팅 뒤 서버 → 페이지 소켓 글(접속 직후 status — Core/manager/app.py ws_endpoint)을 기다리는 한도
FRAME_POLL_MS = 100

# 하위 화면(누르는 것은 이 버튼들뿐 — 화면만 바꾸고 아무것도 저장하지 않는다) — 탭 → ((이름, 버튼 선택자), …). 그 탭을 모은 뒤 차례로 눌러
# 따로 모으고(where = tab/<탭>/<이름>), 끝나면 SUB_VIEW_HOME으로 되돌린다. 다운로드 탭 하위 탭 버튼 id는 tabs/library.js(lib-subtab-<이름>).
SUB_VIEWS = {"library": (("qwen", "#lib-subtab-qwen"), ("lora", "#lib-subtab-lora"))}
SUB_VIEW_HOME = {"library": "#lib-subtab-essential"}

# 클릭·부팅 뒤 기다리기 — 응답을 기다리는 /api 요청이 남아 있으면 이만큼씩, 모두 합해 이만큼까지 더 기다린다(늦은 응답은 다음 자리의 몫).
SETTLE_STEP_MS = 100
SETTLE_MAX_MS = 3000


# ── 읽기 전용 지킴이 ─────────────────────────────────────────────────────────
# /api/ 아래 GET이 아닌 요청(페이지가 스스로 보내는 POST /api/ui/dirty — 진짜 패널의 '저장하지 않은 입력' 표시를 지운다 — 등)은 서버로
# 보내지 않고 브라우저 안에서 200으로 답한다.
OK_ANSWER = {"ok": True}
# 대화 모델 탭 '그래픽카드 메모리' 예상(POST /api/llm/vram-estimate — 계산만 하지만 POST라 서버로 보내지 않는다). {"ok": true}로 답하면
# '그래픽카드를 찾지 못해 예상할 수 없습니다'만 보여 평소 문장(예상 a / bGB — 여유 있음·부품별 합계·대략적인 값)이 검사에서 빠진다 —
# 카드 한 장의 예상(Core/hardware/vram_estimate.estimate_per_gpu 모양)으로 답한다.
VRAM_ESTIMATE = {
    "gpus": [{"gpu_id": 0, "gpu_name": "", "capacity_mb": 24576, "total_mb": 19374.1, "ratio": 0.788, "level": "ok",
              "items": {"llm": 16793.6, "tts": 1986.6, "emotion": 593.9, "asr": None}}],
    "notes": [], "notes_i18n": [],
}
WRITE_ANSWERS = {"/api/llm/vram-estimate": VRAM_ESTIMATE}


def api_path(url: str) -> str:
    """요청 주소 → 관리 서버 API 경로('/api/…' — 물음표 뒤는 뺀다). API가 아니면 ''."""
    path = urlsplit(url).path
    return path if path.startswith("/api/") else ""


def write_answer(method: str, url: str):
    """브라우저가 대신 줄 답 — /api/ 아래 GET이 아닌 요청이면 JSON 본문(WRITE_ANSWERS에 있으면 그 답, 아니면 {"ok": true}의 사본),
    아니면 None(GET·정적 파일은 그대로 보낸다)."""
    path = api_path(url)
    if not path or method.upper() == "GET":
        return None
    return copy.deepcopy(WRITE_ANSWERS.get(path, OK_ANSWER))


def deep_merge(base, patch):
    """base에 patch를 덧씌운 새 값 — 둘 다 dict면 키마다 재귀, 아니면 patch(목록·None 포함)가 이긴다. 입력은 바꾸지 않는다(깊은 복사)."""
    if isinstance(base, dict) and isinstance(patch, dict):
        out = copy.deepcopy(base)
        for key, value in patch.items():
            out[key] = deep_merge(out.get(key), value)
        return out
    return copy.deepcopy(patch)


# ── 가짜 상태(스펙 §9-1 — 서버를 바꾸지 않고 응답만 덧씌운다) ─────────────────
def _ui(name: str, text: str) -> dict:
    """서버 ui_value(name, ui_text(text))와 같은 두 칸 — 인자 없는 우리 문장(웹 tMsg가 번역 표에서 찾는다)."""
    return {name: text, f"{name}_i18n": {"tpl": text, "args": []}}


# 다운로드 줄 키 — tabs/library.js의 ESSENTIAL_KEYS·QWEN_KEYS와 같은 순서(테스트가 대조한다)
ESSENTIAL_KEYS = ("LlamaCpp", "LlamaCppCuda", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker")
MODEL_KEYS = ("Qwen38_27b_q1", "Qwen38_27b_q2", "Qwen38_27b_q3", "Qwen38_27b_q4", "Qwen38_27b_q5",
              "Qwen38_27b_q6", "Qwen38_27b_q8", "Qwen38_27b_bf16")
DOWNLOADING_KEY = "Emotion"     # 받는 중 상태의 줄 — 감정 분석 모델(허깅페이스 저장소 — 파일마다 "받는 중 (i/n번째 파일)")

# 꺼진 서버(감독자 Core/manager/supervisor.py snapshot — 처음 켠 패널, 이 컴퓨터 모드라 llm_backend는 결정 전)
FIRST_RUN_STATUS = {"running": False, "overall": "stopped", "in": "stopped", "out": "stopped", "llm": "stopped",
                    "tts": "stopped", "asr": "stopped", "audio": "stopped", "error_hint": False, "diagnosis": None,
                    "provider_mode": "local", "llm_backend": {"active": None, "label": "", "reason": "", "reason_i18n": None}}
# 켜지지 못한 서버의 진단 — failure_diagnosis._FALLBACK(원인을 못 찾은 규칙 — 해결은 _ASK_FOR_HELP)의 Diagnosis.to_payload() + 보고 번호
# seq(supervisor._report_diagnosis). 문장은 서버 원문 그대로다(테스트가 대조한다 — 영어 화면은 같은 원문 키로 번역된다).
PROBLEM_DIAGNOSIS = {
    "code": "unknown",
    **_ui("summary", "원인을 자동으로 찾지 못했습니다"),
    **_ui("advice", "서버를 다시 켜 보세요. 계속되면 [진단 묶음 저장]으로 자료를 모아 문의하세요"),
    **_ui("detail", "'고급 설정 보기'를 켜고 기록·진단 탭의 서버 기록에서 마지막 오류 줄을 확인하세요"),
    "action": {"kind": "tab", "target": "logs", "key": ""},
    "evidence": [],
    "seq": 1,
}
# 오류 정리 뒤 상태 틀(supervisor._error_teardown_locked — 목소리·음성 인식을 켠 설정의 값)
PROBLEM_STATUS = {"running": False, "overall": "오류 발생", "in": "stopped", "out": "stopped", "llm": "error", "tts": "error",
                  "asr": "error", "audio": "error", "error_hint": True, "diagnosis": PROBLEM_DIAGNOSIS}
# 메인 서버가 꺼져 있을 때의 실행 정보(routes/system.py GET /api/server/runtime — 연결된 캐릭터 앱 없음)
STOPPED_RUNTIME = {"running": False, "clients": None, "client_list": [], "model": None, "context": None}

# 받지 않은 줄(download_jobs BaseJob.last의 첫 상태 + 설치 안 됨) — 받을 수 있는지(available·disabled)·크기(size_bytes)는 진짜 그대로
IDLE_ROW = {"running": False, "done": False, "error": None, "error_code": None, "tech": None, "tech_i18n": None, "pct": 0,
            "received": 0, "total": 0, "speed_bps": None, "eta_s": None, "status_text": "상태: 대기", "status_text_i18n": None,
            "installed": False}
# 받는 중인 줄(HfRepoJob._fetch_entries의 보고 — 상태 글은 서버 ui_fields 모양, 원문 tech는 받는 파일 이름)
DOWNLOADING_ROW = {"key": DOWNLOADING_KEY, "running": True, "done": False, "error": None, "error_code": None,
                   "tech": "model.onnx", "tech_i18n": None, "pct": 42, "received": 189792256, "total": 451936256,
                   "speed_bps": 12582912.0, "eta_s": 20.6, "status_text": "상태: 받는 중 (2/5번째 파일)",
                   "status_text_i18n": {"tpl": "상태: 받는 중 ({0}/{1}번째 파일)", "args": ["2", "5"]}, "installed": False}

# 처음 설치의 준비 점검(Core/manager/readiness.setup_check — NVIDIA 전용 엔진은 건너뛴 컴퓨터: 6개 중 0개)
FIRST_RUN_SETUP = {
    "essentials": {"ok": 0, "total": 6, "missing": ["LlamaCpp", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"]},
    "model": {"ok": False, "mode": "local", "name": None, "problem": "대화 모델을 고르지 않았습니다", "problem_i18n": None,
              "tech": None, "tech_i18n": None},
    "character": {"ok": False, "name": False, "concept": False},
    "ready": False,
}
# 처음 설치의 저장된 설정(GET /api/config의 config — 대화 모델·캐릭터 이름·컨셉이 비어 있다)
FIRST_RUN_CONFIG = {"config": {"LLM_PROVIDER_MODE": "local", "LOCATION": "", "LOCATION_MODEL": "", "MMPROJ_PATH": "",
                               "LORA_PATH": "", "CHARACTER_NAME": "", "CHARACTER_CONCEPT": ""}}

# 외부 서비스(API) 모드 — 서비스·모델·키 힌트(서버 secrets.mask 모양 '••••' + 끝 4자). 대화 모델 탭의 키 칸은 서비스별 힌트 표
# (API_KEY_HINTS — 계획 8)를 먼저 본다 — 그 서비스 칸도 덧씌운다(다른 서비스 칸은 진짜 그대로)
API_PRESET = "openai"
API_MODEL = "gpt-4.1-mini"
API_KEY_HINT = "••••abcd"
API_CONFIG = {"config": {"LLM_PROVIDER_MODE": "api", "API_PRESET": API_PRESET, "API_MODEL": API_MODEL,
                         "API_KEY_SET": True, "API_KEY_HINT": API_KEY_HINT, "API_KEY_HINTS": {API_PRESET: API_KEY_HINT}}}
# 상태 틀의 API 모드 칸(supervisor.snapshot provider_mode·_llm_backend_payload — 키가 있어 이유는 비어 있다)
API_STATUS = {"provider_mode": "api",
              "llm_backend": {"active": "api", "label": f"API · {API_PRESET} · {API_MODEL}",
                              "label_i18n": {"tpl": "API · {0} · {1}", "args": [API_PRESET, API_MODEL]},
                              "reason": "", "reason_i18n": None}}
# 준비 점검의 대화 모델 칸(readiness.model_readiness — 모델 ID와 키가 있는 API 모드)
API_SETUP = {"model": {"ok": True, "mode": "api", "name": API_MODEL, "problem": "", "problem_i18n": None,
                       "tech": None, "tech_i18n": None}}
# 사용량(routes/usage.py GET /api/usage — 단가가 있어 추정 금액이 있다: 홈 "외부 서비스 요금: 오늘 약 $0.42 · …")
API_USAGE = {"totals": {"calls": 120, "prompt_tokens": 900000, "completion_tokens": 40000},
             "cost": {"input_per_m": 0.4, "output_per_m": 1.6, "estimated_usd": 0.424}}


def _first_run_rows(real: dict) -> dict:
    """처음 설치의 /api/state 덧씌움 — 필수 파일·대화 모델 줄과 진짜 응답의 줄(캐릭터 말투 포함)을 모두 받지 않은 줄로."""
    keys = dict.fromkeys(ESSENTIAL_KEYS + MODEL_KEYS + tuple((real.get("downloads") or {}).keys()))
    return {"downloads": {key: {"key": key, **IDLE_ROW} for key in keys}}


def _downloading_setup(real: dict) -> dict:
    """받는 중의 준비 점검 덧씌움 — 받는 중인 파일은 아직 없으니 빠진 필수 파일에 더한다(진짜 점검의 수에 맞춘다)."""
    ess = real.get("essentials") or {}
    missing = list(dict.fromkeys(list(ess.get("missing") or []) + [DOWNLOADING_KEY]))
    total = max(int(ess.get("total") or 0), len(missing))
    return {"essentials": {"ok": total - len(missing), "total": total, "missing": missing}, "ready": False}


# 상태 표 — tabs: 돌 탭(None = 보이는 탭 전부), sidebar: 사이드바도 모으는가, status: 상태 틀에 덧씌울 값(GET /api/state의 status와
# 소켓 {"type": "status"} 틀 — None이면 그대로), get: GET 경로 → 덧씌울 dict 또는 함수(진짜 응답 → dict), marker: 그 상태가 정말 그려졌다는
# 표시 (탭, ((선택자, 없어야 할 클래스 또는 None), …)) — 그 탭을 열고 모으기 전에 MARKER_JS로 본다(보이지 않으면 CollectError — 덧씌우기가
# 빗나가 평소 화면을 그 상태로 모으는 조용한 통과를 막는다, 8단계 검토). 평소는 덧씌우는 것이 없어 None. 선택자는 웹 코드의 id다(테스트가 대조):
# 홈 '문제' 카드(tabs/monitoring/problem_card.js — 진단이 있을 때만), '처음 설정' 카드와 그 ①(setup_card.js — 필수 파일이 빠졌으면 .done 없음),
# 외부 서비스 요금 줄(resources.js — 저장 모드가 API일 때만), 받는 중 줄의 진행 막대(tabs/library/rows.js — 받는 동안만).
STATES = {
    "normal": {"tabs": None, "sidebar": True, "status": None, "get": {}, "marker": None},
    "first_run": {"tabs": ("monitoring", "llm", "library", "character"), "sidebar": False, "status": FIRST_RUN_STATUS,
                  "get": {"/api/state": _first_run_rows, "/api/setup-check": FIRST_RUN_SETUP, "/api/config": FIRST_RUN_CONFIG,
                          "/api/server/runtime": STOPPED_RUNTIME},
                  "marker": ("monitoring", (("#mon-setup", None), ("#mon-step-files", "done")))},
    "problem": {"tabs": ("monitoring",), "sidebar": False, "status": PROBLEM_STATUS,
                "get": {"/api/server/runtime": STOPPED_RUNTIME},
                "marker": ("monitoring", (("#mon-problem", None),))},
    "external": {"tabs": ("monitoring", "llm"), "sidebar": False, "status": API_STATUS,
                 "get": {"/api/config": API_CONFIG, "/api/setup-check": API_SETUP, "/api/usage": API_USAGE},
                 "marker": ("monitoring", (("#mon-api-cost-row", None),))},
    "downloading": {"tabs": ("library", "monitoring"), "sidebar": False, "status": None,
                    "get": {"/api/state": {"downloads": {DOWNLOADING_KEY: DOWNLOADING_ROW}},
                            "/api/setup-check": _downloading_setup},
                    "marker": ("library", ((f"#lib-bar-{DOWNLOADING_KEY}", None),))},
}


def fakes(state: str, path: str) -> bool:
    """그 상태가 GET 응답 path에 덧씌울 것이 있는가 — 있으면 진짜 응답을 받아(route.fetch) 덧씌우고, 없으면 그대로 보낸다."""
    spec = STATES[state]
    return path in spec["get"] or (path == "/api/state" and spec["status"] is not None)


def get_patch(state: str, path: str, real=None):
    """그 상태가 GET 응답 path에 덧씌울 dict(없으면 None) — 표의 값이 함수면 진짜 응답으로 만든다. /api/state에는 상태 틀(status)도 넣는다."""
    spec = STATES[state]
    patch = spec["get"].get(path)
    if callable(patch):
        patch = patch(real if isinstance(real, dict) else {})
    if path == "/api/state" and spec["status"] is not None:
        patch = deep_merge(patch or {}, {"status": spec["status"]})
    return copy.deepcopy(patch)


def fake_json(state: str, path: str, real: dict) -> dict:
    """진짜 GET 응답 위에 그 상태의 값을 덧씌운 새 응답 — 덧씌우지 않은 칸은 진짜 그대로(입력은 바꾸지 않는다)."""
    patch = get_patch(state, path, real)
    return deep_merge(real, patch) if patch is not None else copy.deepcopy(real)


def ws_frame(state: str, message):
    """서버 → 페이지 소켓 글 하나 — 상태 틀을 바꾸는 상태면 {"type": "status"} 글의 payload에 그 상태의 status를 덧씌운 JSON, 나머지
    (다른 종류·JSON이 아닌 글·바이트)는 그대로."""
    status = STATES[state]["status"]
    if status is None or not isinstance(message, str):
        return message
    try:
        frame = json.loads(message)
    except ValueError:
        return message
    if not isinstance(frame, dict) or frame.get("type") != "status":
        return message
    payload = frame.get("payload") if isinstance(frame.get("payload"), dict) else {}
    return json.dumps({**frame, "payload": deep_merge(payload, status)}, ensure_ascii=False)


def where_name(state: str, tab: str | None = None, sub: str | None = None) -> str:
    """모은 자리 이름 — 'sidebar'·'tab/<탭>'·'tab/<탭>/<하위>', 가짜 상태면 앞에 '<상태>/'."""
    where = "sidebar" if tab is None else f"tab/{tab}" + (f"/{sub}" if sub else "")
    return where if state == "normal" else f"{state}/{where}"


# ── 모은 글 ──────────────────────────────────────────────────────────────────
def page_url(base_url: str, lang: str, view: str = "simple") -> str:
    """검사할 관리 패널 주소 — 그 창에서만 쓰는 보기·언어 옵션을 붙인다(저장되지 않는다)."""
    if lang not in LANGS:
        raise ValueError(f"lang must be one of {LANGS}: {lang!r}")
    if view not in VIEWS:
        raise ValueError(f"view must be one of {VIEWS}: {view!r}")
    return base_url.rstrip("/") + "/?" + urlencode({"view": view, "lang": lang})


def live_port_warning(base_url: str) -> str:
    """주소가 쓰고 있는 관리 패널 자리(LIVE_PORTS)면 경고 한 줄, 아니면 "". 쓰기 요청은 어차피 브라우저가 답하지만, 확인은 따로 띄운
    확인용 서버(새 데이터)로 해야 사용자 데이터가 모은 글에 섞이지 않는다."""
    try:
        port = urlsplit(base_url).port
    except ValueError:
        return ""
    if port is None or port not in LIVE_PORTS:
        return ""
    return (f"경고: {port}번은 쓰고 있는 관리 패널 자리일 수 있습니다 — 따로 띄운 확인용 서버(scripts/docs/run_manager.py --port 3986)를 "
            f"가리키세요(서버에는 쓰지 않습니다)")


def to_items(where: str, lang: str, texts) -> list:
    """모은 글 목록 → 검사기 입력 항목. 같은 자리의 같은 글은 한 번만(처음 순서 유지), 빈 글은 뺀다."""
    seen = set()
    items = []
    for text in texts:
        text = (text or "").strip()
        if not text or text in seen:
            continue
        seen.add(text)
        items.append({"lang": lang, "where": where, "text": text})
    return items


class CollectError(RuntimeError):
    """수집 자체를 믿을 수 없을 때 — 검사 결과(1)와 섞이지 않게 종료 코드 2로 끝낸다."""


def _gathered(where: str, lang: str, texts) -> list:
    """to_items + 한 자리에서 한 글자도 못 모았으면 실패(선택자가 빗나갔거나 탭이 열리지 않은 것 — 조용한 통과 방지)."""
    items = to_items(where, lang, texts)
    if not items:
        raise CollectError(f"[{lang}] {where}: 모은 글이 0개 — 선택자가 빗나갔거나 탭이 열리지 않았습니다")
    return items


@dataclass
class Collected:
    """collect() 결과 — 모은 글(검사기 입력), 서버로 보내지 않고 브라우저가 답한 쓰기 요청("메서드 경로" — 페이지 → 서버 소켓 글은 WS_WRITE),
    뜬 브라우저 기본 창("종류: 글"), 중계가 넘긴 서버 → 페이지 소켓 글 수(frames — _relay가 센다)."""
    items: list = field(default_factory=list)
    writes: list = field(default_factory=list)
    dialogs: list = field(default_factory=list)
    frames: int = 0


WS_WRITE = "WS /ws"     # 페이지 → 서버 소켓 글(넘기지 않는다) — 쓰기 요청 목록에 이 이름으로 센다


def write_kinds(writes) -> str:
    """쓰기 요청 목록 → "POST /api/ui/dirty 3 · POST /api/llm/vram-estimate 2"(많은 것부터, 같으면 이름 순). 없으면 ""."""
    counts = Counter(writes)
    return " · ".join(f"{name} {n}" for name, n in sorted(counts.items(), key=lambda kv: (-kv[1], kv[0])))


def summary_line(got: Collected, out) -> str:
    """명령줄 한 줄 요약 — 모은 글 수·저장한 곳, 브라우저가 대신 답한 쓰기 요청 수(종류별), 브라우저 기본 창 수(0이어야 한다)."""
    kinds = write_kinds(got.writes)
    return (f"모은 글 {len(got.items)}개 → {out} · 서버로 보내지 않고 브라우저가 답한 쓰기 요청 {len(got.writes)}건"
            + (f"({kinds})" if kinds else "") + f" · 브라우저 기본 창 {len(got.dialogs)}개")


# ── 브라우저 ─────────────────────────────────────────────────────────────────
def _on_dialog(dialog, got: Collected) -> None:
    """브라우저 기본 창 — 종류(confirm·alert·prompt·beforeunload)와 상관없이 하나라도 뜨면 센다: main이 저장 없이 2로 끝낸다(패널은 기본 창을
    쓰지 않는다 — 패널 안 창 dialog.js). 창은 페이지가 멈춰 있지 않게 닫기만 한다 — 떠날 때 경고(beforeunload)는 받아들이고(떠나도 저장하는
    일은 없다) 그 밖은 닫는다. 수집은 상태·언어마다 새 문맥에서 한 번 열고 문맥째 닫으므로(문맥 닫기는 beforeunload를 부르지 않는다) 떠날 때
    경고가 뜰 일도 없다 — 떴다면 수집 실패로 센다(8단계 검토 — 예전 설명은 떠날 때 경고만은 받아들여도 되는 것처럼 읽혔다)."""
    got.dialogs.append(f"{dialog.type}: {dialog.message[:80]}")
    if dialog.type == "beforeunload":
        dialog.accept()
    else:
        dialog.dismiss()


def _answer(route, state: str, got: Collected) -> None:
    """/api 요청 하나 — 쓰기는 브라우저 안에서 답하고(write_answer, 서버에 닿지 않는다), 가짜 상태가 덧씌울 GET은 진짜 응답을 받아
    덧씌워 답하고(fake_json — 실패 응답·JSON 아닌 응답은 그대로, 받지 못하면 끊는다), 나머지는 그대로 서버로."""
    request = route.request
    answer = write_answer(request.method, request.url)
    if answer is not None:
        got.writes.append(f"{request.method} {api_path(request.url)}")
        route.fulfill(status=200, content_type="application/json", body=json.dumps(answer, ensure_ascii=False))
        return
    path = api_path(request.url)
    if not path or not fakes(state, path):
        route.continue_()
        return
    try:
        response = route.fetch()
    except Exception:  # noqa: BLE001 — 서버에 닿지 못했다: 페이지가 연결 실패로 보게 끊는다(수집은 부팅 실패·0개 수집으로 드러난다)
        route.abort()
        return
    try:
        real = response.json()
    except ValueError:
        real = None
    if response.status != 200 or not isinstance(real, dict):
        route.fulfill(response=response)
        return
    route.fulfill(status=200, content_type="application/json",
                  body=json.dumps(fake_json(state, path, real), ensure_ascii=False))


def _relay(ws, state: str, got: Collected, on_page=None) -> None:
    """관리 서버 /ws — 진짜 서버에 이어 서버 → 페이지 글은 ws_frame을 거쳐 넘기며 센다(got.frames — 부팅 뒤 0이면 수집 실패), 페이지 → 서버
    글은 넘기지 않는다: on_page(글)가 있으면 그것을 부르고(동작 검사 check_panel_behavior.py가 '브라우저 안에서 답한 요청'으로 센다), 없으면
    got.writes에 WS_WRITE로 센다. 그 서버는 받은 글을 읽지 않지만(Core/manager/app.py ws_endpoint) 거기에 기대지 않는다."""
    server = ws.connect_to_server()

    def to_page(message):
        got.frames += 1
        ws.send(ws_frame(state, message))

    server.on_message(to_page)
    ws.on_message(on_page if on_page is not None else (lambda message: got.writes.append(WS_WRITE)))


def _settle(page, pending: set, wait_ms: int) -> None:
    """클릭·부팅 뒤 — wait_ms 기다리고, 아직 답을 기다리는 /api 요청이 있으면 끝날 때까지(최대 SETTLE_MAX_MS) 조금씩 더 기다린다."""
    page.wait_for_timeout(wait_ms)
    waited = 0
    while pending and waited < SETTLE_MAX_MS:
        page.wait_for_timeout(SETTLE_STEP_MS)
        waited += SETTLE_STEP_MS


def _gather_view(page, state: str, lang: str, tab: str, sub: str | None = None) -> list:
    """지금 보이는 탭 구역 하나 — 기본 접기를 펼친 뒤 글을 모은다(where_name)."""
    section = f"#tab-{tab}"
    page.evaluate(OPEN_FOLDS_JS, section)
    return _gathered(where_name(state, tab, sub), lang, page.evaluate(VISIBLE_TEXTS_JS, section))


def _wait_frames(page, got: Collected, before: int, where: str) -> None:
    """부팅 뒤 서버 → 페이지 소켓 글이 하나 이상 왔는지 — 서버는 접속 직후 상태 틀(status)부터 보낸다. FRAME_WAIT_MS 안에 하나도 없으면
    CollectError(소켓 중계가 이어지지 않으면 상태 틀 덧씌우기가 화면에 닿지 않고, 화면은 연결 끊김으로 모인다). 기다리는 동안에도 playwright가
    처리기를 돌린다(page.wait_for_timeout)."""
    waited = 0
    while got.frames <= before:
        if waited >= FRAME_WAIT_MS:
            raise CollectError(f"{where}: 부팅 뒤 서버 → 페이지 소켓 글이 0개 — 소켓 중계가 이어지지 않았습니다")
        page.wait_for_timeout(FRAME_POLL_MS)
        waited += FRAME_POLL_MS


def _check_marker(page, state: str, lang: str) -> None:
    """그 상태가 정말 그려졌는지(STATES의 marker — 표시 탭이 보이는 지금) — MARKER_WAIT_MS 안에 표시가 보이지 않으면 CollectError(덧씌우기가
    빗나갔다 — 평소 화면을 그 상태의 글로 모으지 않게)."""
    marker = STATES[state]["marker"]
    if marker is None:
        return
    conditions = [[selector, absent] for selector, absent in marker[1]]
    try:
        page.wait_for_function(MARKER_JS, arg=conditions, timeout=MARKER_WAIT_MS)
    except Exception as e:  # noqa: BLE001 — playwright TimeoutError(지연 import라 이름으로 잡지 않는다)
        shown = " · ".join(sel + (f"(.{absent} 없이)" if absent else "") for sel, absent in conditions)
        raise CollectError(f"[{lang}] {state}: 가짜 상태가 화면에 그려지지 않았습니다 — {marker[0]} 탭에서 {shown}가 보이지 않습니다") from e


def _collect_spot(browser, base_url: str, state: str, lang: str, wait_ms: int, got: Collected) -> list:
    """한 상태·한 언어 — 새 브라우저 문맥에서 지킴이(읽기 전용·가짜 상태·기본 창 세기)를 건 뒤 열고, 그 상태의 자리를 돌며 모은다. 부팅 뒤
    서버 → 페이지 소켓 글을 기다리고(_wait_frames), 가짜 상태면 표시 탭에서 그 상태가 그려졌는지 본다(_check_marker) — 어느 쪽이든 아니면 2."""
    spec = STATES[state]
    context = browser.new_context(viewport={"width": 1440, "height": 960})
    try:
        page = context.new_page()
        pending = set()    # 답을 기다리는 /api 요청
        page.on("dialog", lambda dialog: _on_dialog(dialog, got))
        page.on("request", lambda request: pending.add(request) if api_path(request.url) else None)
        page.on("requestfinished", lambda request: pending.discard(request))
        page.on("requestfailed", lambda request: pending.discard(request))
        page.route("**/api/**", lambda route: _answer(route, state, got))
        page.route_web_socket("**/ws", lambda ws: _relay(ws, state, got))
        frames = got.frames
        page.goto(page_url(base_url, lang), wait_until="networkidle")
        page.wait_for_function(BOOTED_JS)
        _settle(page, pending, wait_ms)
        _wait_frames(page, got, frames, f"[{lang}] {state}")
        items = []
        if spec["sidebar"]:
            items += _gathered(where_name(state), lang, page.evaluate(VISIBLE_TEXTS_JS, "#sidebar"))
        visible = page.evaluate(VISIBLE_TABS_JS)
        tabs = list(visible) if spec["tabs"] is None else list(spec["tabs"])
        missing = [tab for tab in tabs if tab not in visible]
        if not tabs or missing:
            raise CollectError(f"[{lang}] {state}: 보이는 사이드바 탭이 없거나 빠졌습니다 — {missing or '0개'}")
        for tab in tabs:
            page.click(f'#sidebar .nav-btn[data-tab="{tab}"]')
            _settle(page, pending, wait_ms)
            if spec["marker"] is not None and spec["marker"][0] == tab:
                _check_marker(page, state, lang)
            items += _gather_view(page, state, lang, tab)
            for sub, button in SUB_VIEWS.get(tab, ()):
                page.click(button)
                _settle(page, pending, wait_ms)
                items += _gather_view(page, state, lang, tab, sub)
            if tab in SUB_VIEW_HOME:
                page.click(SUB_VIEW_HOME[tab])     # 첫 하위 화면으로 되돌려 둔다
        return items
    finally:
        context.close()


def collect(base_url: str, langs=LANGS, states=STATE_NAMES, wait_ms: int = 700) -> Collected:
    """playwright로 상태·언어마다 기본 화면을 돌며 글을 모은다 — 서버는 바꾸지 않는다(쓰기 요청은 브라우저가 답하고 센다, 기본 창도 센다)."""
    unknown = [s for s in states if s not in STATES]
    if unknown:
        raise ValueError(f"state must be one of {STATE_NAMES}: {unknown}")
    from playwright.sync_api import sync_playwright

    got = Collected()
    with sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            for state in states:
                for lang in langs:
                    got.items += _collect_spot(browser, base_url, state, lang, wait_ms, got)
        finally:
            browser.close()
    return got


def main(argv=None) -> int:
    """명령줄 — 모아서 저장하고(--no-check가 아니면) 검사한다. 검사기의 종료 코드(0/1/2)를 그대로 돌려주고, 수집 자체가 실패했거나 브라우저
    기본 창이 떴으면 저장 없이 2."""
    import check_simple_view      # 같은 폴더 — 스크립트로 실행하면 이 폴더가 sys.path 맨 앞이다
    check_simple_view._utf8_stdout()      # 윈도우 콘솔(cp949)에서 --help·한국어 출력이 멈추지 않게 — parse_args보다 먼저
    parser = argparse.ArgumentParser(description="관리 패널 기본 화면 글 모으기 + 금지어 검사 — 스펙 2026-10-13 control-panel-ui §9-1")
    parser.add_argument("--base-url", default=DEFAULT_BASE_URL,
                        help="관리 서버 주소 — 따로 띄운 scripts/docs/run_manager.py(쓰고 있는 관리 패널(3990)과 다른 포트)")
    parser.add_argument("--lang", choices=LANGS, action="append", help="모을 언어(여러 번 줄 수 있다, 기본 ko·en 둘 다)")
    parser.add_argument("--state", choices=STATE_NAMES, action="append",
                        help="모을 상태(여러 번 줄 수 있다, 기본 다섯 모두 — normal·first_run·problem·external·downloading)")
    parser.add_argument("--out", required=True, help="모은 글을 저장할 JSON 파일")
    parser.add_argument("--no-check", action="store_true", help="모으기만 하고 검사는 하지 않는다")
    args = parser.parse_args(argv)
    langs = tuple(dict.fromkeys(args.lang or LANGS))
    states = tuple(dict.fromkeys(args.state or STATE_NAMES))
    warning = live_port_warning(args.base_url)
    if warning:
        print(warning)
    try:
        got = collect(args.base_url, langs, states)
    except Exception as e:  # noqa: BLE001 — playwright 오류·시간 초과·수집 가드 모두 '검사 못 함'
        print(f"수집 실패 ({type(e).__name__}): {(str(e).splitlines() or [''])[0]}")
        return 2
    if got.dialogs:
        print(f"수집 실패 — 브라우저 기본 창 {len(got.dialogs)}개가 떴습니다(서버로 보내지 않고 브라우저가 답한 쓰기 요청 "
              f"{len(got.writes)}건): {got.dialogs[0]}")
        return 2
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(got.items, ensure_ascii=False, indent=1), encoding="utf-8")
    print(summary_line(got, out))
    if args.no_check:
        return 0
    return check_simple_view.main([str(out)])


if __name__ == "__main__":
    raise SystemExit(main())
