# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/check_panel_behavior.py
# 관리 패널 동작 검사(스펙 2026-10-13 control-panel-ui §5-1·§5-2·§9-3) — 패널 안 창(확인·입력 창 dialog.js, 미리보기 창 modal.js, 파일 고르기
# filepicker.js)과 저장 모델([설정 적용]·저장하지 않은 입력)이 사람 손 입력(두 번 누르기·누르고 있는 Enter·창을 연 Enter·Esc)에 맞게 움직이는지
# playwright로 확인한다 — 6·7단계 검토에서 고친 것들의 회귀 검사. 검사 하나 = 이름 붙은 함수 하나(CHECKS), 확인 하나 = 한국어 이름표 한 줄.
# 따로 띄운 관리 서버(scripts/docs/run_manager.py)를 ?view=simple&lang=ko|en 주소로 연다(그 창에서만 — 보기·언어는 저장되지 않는다).
# 서버와 사용자 데이터는 바꾸지 않는다:
#   · GET이 아닌 /api/ 요청은 모두 브라우저 안에서 가짜로 답하고(기본 {"ok": true}, 검사가 길마다 따로 줄 수 있다) "answered"에 남긴다 —
#     관리 서버에 닿지 않는다. GET은 서버로 가되 검사가 가짜로 답하는 길은 예외이고, 파일 고르기 목록(GET /api/browse)은 늘 가짜다
#     (사용자 디스크를 나열하지 않는다).
#   · 소켓(/ws)은 수집기와 같은 중계(collect_panel._relay)로 잇는다 — 서버 → 페이지 글만 넘기고(부팅마다 하나 이상 와야 한다), 페이지 → 서버
#     글은 넘기지 않고 "answered"에 "WS /ws"로 남긴다(저장 요청으로 센다). "서버에 닿지 않는다"가 서버 ws_endpoint가 받은 글을 읽지 않는 데
#     기대지 않게(8단계 검토).
#   · 시험용 버튼·입력 칸은 지금 탭 구역 맨 앞에 잠깐 끼워 넣고(id가 pb-로 시작), 페이지를 새로 읽으면 사라진다.
#   · 브라우저 기본 창(alert·confirm·prompt)은 남기고 닫는다 — 떠날 때 경고(beforeunload) 말고는 실패다(beforeunload는 다음 페이지 읽기가
#     이어지게 받아 준다).
# 확인 앞의 기다림은 조건을 기다린다(창이 뜨거나 닫힐 때까지·답이 올 때까지 — wait_js). 정한 시간만 기다리는 곳은 '일어나지 않아야 하는 것'을
# 보는 확인뿐이다(반복 키·두 번째 누름이 아무것도 하지 않는지 — 일어날 틈을 준다). 누르고 있는 키(Enter·Esc의 반복 — playwright keyboard.down을
# 거듭하면 repeat: true)는 두 번 묻는 창·미리보기 창·파일 고르기 창에서 본다.
# 판정 도우미(요청 답하기·검사 고르기·종료 코드)는 순수 함수이고 playwright는 run_checks() 안에서만 지연 import 한다(conda pytest에는 없다).
# 종료 코드 — 0: 통과 · 1: 실패한 확인이 있다(브라우저 기본 창 포함) · 2: 검사를 못 했다(모르는 검사 이름·브라우저를 못 띄움·검사 도중 오류 —
# 부팅 뒤 소켓 글이 오지 않음 포함). 쓰고 있는 관리 패널 자리(3990~4009)를 가리키면 경고 한 줄을 먼저 찍는다.
#
#   python scripts/docs/run_manager.py --port 3986      # (conda ProjectLucia) 쓰고 있는 관리 패널과 다른 포트로 따로 띄운다
#   uv run --offline --with "playwright==1.63.0" python scripts/ui/check_panel_behavior.py --base-url http://127.0.0.1:3986 --out .superpowers/ui-audit/after-8-behavior.json
#   … --check dialog_double_click --check leave_tab_asks_for_unsaved_input      # 고른 검사만(여러 번 줄 수 있다, 기본은 전부)
# 결과 JSON(.superpowers/ 아래 — git 추적 밖) = {"checks": {이름: "ok"|"error: …"}, "passes": [...], "failures": [...], "answered": [...],
#   "native": [...], "page_errors": [...]} — page_errors는 참고용이다(종료 코드에 들어가지 않는다).
# EN: Browser behaviour checks for the control panel (in-panel dialogs, the preview window, the file picker, [Apply settings]
#     and unsaved input) against a separately started management server, opened with ?view=simple&lang=… so nothing is
#     saved. Every non-GET /api/ request is answered inside the browser (it never reaches the server) and recorded; GETs
#     pass through except faked ones (GET /api/browse is always faked — the user's disk is never listed). The socket goes
#     through the collector's relay (server-to-page only; page-to-server messages are dropped and recorded as writes).
#     Waits before assertions are condition waits; fixed pauses remain only where a check asserts that nothing happens
#     (held-key repeats). Native dialogs other than beforeunload are failures. The pure helpers are unit-tested without
#     playwright, which is imported lazily in run_checks(). Exit codes: 0 pass, 1 failed expectations, 2 could not run
#     (unknown check, no browser, a check raised — including no socket frame after boot).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
from pathlib import Path
from urllib.parse import parse_qs, urlsplit

import collect_panel      # 같은 폴더 — 검사할 패널 주소(?view=·?lang=)를 같은 함수로 만든다

DEFAULT_BASE_URL = "http://127.0.0.1:3986"
LANGS = ("ko", "en")
VIEWPORT = (1280, 860)              # 기본 창 크기
SMALL_VIEWPORT = (1024, 768)        # 좁은 창 — 두 번 누르기 검사만 두 크기에서
TIMEOUT_MS = 7000                   # 요소·창을 기다리는 한도
BOOT_TIMEOUT_MS = 30000             # 페이지 읽기·탭 구역이 다 채워지기까지의 한도(차가운 서버)
BOOT_SETTLE_MS = 900                # 탭 구역이 다 채워진 뒤 더 기다리는 시간(첫 상태 프레임·dirty.js 첫 판정)
FRAME_TIMEOUT_MS = 5000             # 부팅 뒤 서버 → 페이지 소켓 글(접속 직후 status)을 기다리는 한도 — 안 오면 그 검사는 못 한 것(2)
WAIT_MS = 4000                      # 확인 앞에서 조건(창이 뜨거나 닫힘·답이 옴)을 기다리는 한도(wait_js)
DIALOG_SETTLE_MS = 250              # 창이 뜬 뒤 나타나는 효과가 끝나기를 기다리는 시간(버튼 자리를 재기 전에)
QUIET_MS = 400                      # '일어나지 않아야 하는 것'을 보기 전에 일어날 틈을 주는 시간(반복 키·두 번째 누름 뒤)
HUMAN_GAP_MS = 120                  # 사람 손 두 번 누르기의 두 누름 사이
REPEATS = 3                         # 누르고 있는 키의 반복 수(keyboard.down을 거듭한다 — repeat: true)
DEFAULT_ANSWER = {"ok": True}       # 검사가 따로 정하지 않은 GET이 아닌 요청의 가짜 답
# 저장·동작이 아닌 GET이 아닌 요청 — 관리 서버에 미적용·입력 상태 알리기, 그래픽카드 메모리 예상(계산만). '저장 요청 없음'에서 뺀다
READ_LIKE = ("POST /api/ui/dirty", "POST /api/llm/vram-estimate")

# ── 가짜 파일 목록(GET /api/browse) — 사용자 디스크 대신. 경로는 서버 OS(윈도우) 꼴이다 ──
FAKE_ROOT = "C:\\"
FAKE_HOME = "C:\\Fake"                       # 선택기가 처음 여는 사용자 폴더(home)
FAKE_FOLDER = FAKE_HOME + "\\alpha"          # 두 번 눌러 들어갈 폴더(목록 첫 줄)
FAKE_FILE = FAKE_HOME + "\\voice.wav"        # 누르고 있는 Enter로 고를 파일(파일 첫 줄)
FAKE_TREE = {
    FAKE_HOME: {"parent": FAKE_ROOT, "dirs": ["alpha"], "files": ["voice.wav", "other.wav"]},
    FAKE_FOLDER: {"parent": FAKE_HOME, "dirs": [], "files": ["inner.wav"]},
}

# ── 패널의 id(웹 코드와 같아야 한다 — 테스트가 index.html·탭 모듈과 대조한다) ──
APPLY_ID = "apply-btn"                       # index.html — 사이드바 [설정 적용]
PROFILE_NAME_ID = "ch-profile-name"          # tabs/character/profiles.js — 프로필 이름 칸(저장하지 않은 입력)
# 시험용으로 끼워 넣는 것의 id(pb- = panel behavior)
TWO_STEP_ID = "pb-two-step"
ENTER_INPUTS = (("pb-enter-plain", False), ("pb-enter-danger", True))
OPEN_WINDOW_ID = "pb-open-window"
ASK_ID = "pb-ask"
PICK_ID = "pb-pick"
TYPED_NAME = "시험용 이름"                    # 프로필 이름 칸에 적는 글 — 저장하지 않고 다시 비운다

# 두 번 묻는 창(지우기 같은 위험한 일 — 둘째 창은 줄 맨 앞에 선다, dialog.js followUp — 실제 두 번 묻는 창들과 같다)
TWO_FIRST = {"title": "시험: 기록을 지울까요?", "items": ["되돌릴 수 없어 한 번 더 묻습니다."], "confirm": "계속하기", "danger": True}
TWO_SECOND = {"title": "시험: 정말 지울까요?", "items": ["되돌릴 수 없습니다."], "confirm": "모두 지우기", "danger": True, "followUp": True}
OVER_MODAL_TITLE = "시험: 아래 창 위의 확인 창"
STACK_TITLE = "시험: 창 안에서 연 확인 창"

# 확인에 쓰는 화면 글 — 한국어는 main.js·profiles.js의 t() 원문, 영어는 Ui/web/i18n/en.json 번역(테스트가 둘 다 원본과 대조한다)
TEXTS = {
    "ko": {
        # [설정 적용] 풍선(바뀐 것이 없을 때) — 홈에 [다시 시작]이 보이면 앞의 것, 아니면 뒤의 것(관리 서버의 지금 상태에 따라)
        "apply_clean": ("바뀐 설정이 없습니다 — 서버만 다시 시작하려면 홈에서 [다시 시작]을 누르세요",
                        "바뀐 설정이 없습니다 — 설정을 바꾸면 누를 수 있습니다"),
        "leave_title": "저장하지 않은 입력을 두고 다른 탭으로 갈까요?",
        "leave_stay": "이 탭에 머물기",
        "leave_go": "다른 탭으로 가기",
        "leave_item": "저장하지 않은 것: 캐릭터 탭에 적던 프로필 이름",
    },
    "en": {
        "apply_clean": ("Nothing has changed - to restart just the server, click [Restart] on Home",
                        "Nothing has changed - you can click this once you change a setting"),
        "leave_title": "Leave the unsaved input and go to another tab?",
        "leave_stay": "Stay on this tab",
        "leave_go": "Go to the other tab",
        "leave_item": "Not saved: the profile name you were typing on the Character tab",
    },
}


# ── 순수 함수(테스트가 playwright 없이 본다) ─────────────────────────────────────
def page_url(base_url: str, lang: str = "ko") -> str:
    """검사할 패널 주소 — 늘 기본 화면(?view=simple)에 언어(?lang=)를 붙인다. 그 창에서만 쓰고 저장하지 않는다(collect_panel.page_url)."""
    return collect_panel.page_url(base_url, lang, "simple")


def fake_browse(query: dict):
    """GET /api/browse의 가짜 답 — 사용자 디스크 대신 FAKE_TREE. dir가 없으면 루트·사용자 폴더(FAKE_HOME)만, 모르는 폴더는 404(쉬운 사유 —
    진짜 서버의 404 본문과 같은 꼴). 몸체만 돌려주면 200, (상태, 몸체)면 그 상태."""
    folder = (query or {}).get("dir", "")
    if not folder:
        return {"roots": [FAKE_ROOT], "home": FAKE_HOME, "path": "", "parent": "", "dirs": [], "files": [], "sep": "\\"}
    node = FAKE_TREE.get(folder)
    if node is None:
        return 404, {"detail": "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요", "detail_i18n": None}
    return {"path": folder, "parent": node["parent"], "sep": "\\", "roots": [FAKE_ROOT],
            "dirs": [{"name": name} for name in node["dirs"]],
            "files": [{"name": name, "size": 1024} for name in node["files"]]}


# 검사와 상관없이 늘 가짜로 답하는 길 — 파일 고르기 목록은 사용자 디스크를 나열하므로 어떤 검사에서도 서버로 보내지 않는다
DEFAULT_FAKES = {"GET /api/browse": fake_browse}


def decide(method: str, url: str, fakes=None) -> tuple:
    """요청 하나를 어떻게 할지 — ("answer", 길, 상태 코드, 몸체) 또는 ("pass", 길, None, None). 길 = "METHOD /path"(물음표 뒤는 뺀다).
    /api/ 밖은 그대로 보낸다. 가짜 답 표(DEFAULT_FAKES 위에 검사가 준 fakes — 길별 몸체, (상태, 몸체), 또는 물음표 뒤 값 dict를 받아 그중
    하나를 돌려주는 함수)에 있으면 그것, 없으면 GET이 아닌 요청은 기본 답(DEFAULT_ANSWER)으로 브라우저 안에서 답하고(서버에 닿지 않는다)
    GET은 서버로 보낸다."""
    parts = urlsplit(url)
    verb = method.upper()
    key = f"{verb} {parts.path}"
    if not parts.path.startswith("/api/"):
        return ("pass", key, None, None)
    table = {**DEFAULT_FAKES, **(fakes or {})}
    if key in table:
        answer = table[key]
        if callable(answer):
            answer = answer({name: values[0] for name, values in parse_qs(parts.query, keep_blank_values=True).items()})
        status, body = answer if isinstance(answer, tuple) else (200, answer)
        return ("answer", key, status, body)
    if verb != "GET":
        return ("answer", key, 200, dict(DEFAULT_ANSWER))
    return ("pass", key, None, None)


def new_result() -> dict:
    """결과 JSON의 빈 틀 — checks(검사별 "ok"·"error: …"), passes·failures(확인 한 줄씩), answered(브라우저 안에서 답한 GET이 아닌 요청),
    native(브라우저 기본 창), page_errors(페이지 오류 — 참고용, 종료 코드에는 들어가지 않는다)."""
    return {"checks": {}, "passes": [], "failures": [], "answered": [], "native": [], "page_errors": []}


def select_checks(requested=None) -> list:
    """--check로 고른 검사 이름 → 돌릴 이름 목록(검사 표 순서, 겹치면 한 번). 없으면 전부. 모르는 이름이 있으면 ValueError(고를 수 있는 이름과 함께)."""
    if not requested:
        return list(CHECKS)
    unknown = [name for name in requested if name not in CHECKS]
    if unknown:
        raise ValueError(f"모르는 검사 이름: {', '.join(unknown)} — 고를 수 있는 것: {', '.join(CHECKS)}")
    return [name for name in CHECKS if name in requested]


def exit_code(result: dict) -> int:
    """결과 → 종료 코드. 돈 검사가 없거나 하나라도 오류로 끝났으면 2(검사를 못 했다), 실패한 확인이 있으면 1, 아니면 0."""
    checks = result.get("checks") or {}
    if not checks or any(str(status).startswith("error") for status in checks.values()):
        return 2
    return 1 if result.get("failures") else 0


def _quietly(action) -> None:
    """playwright 동작 하나 — 페이지가 그사이 다시 읽혀 이미 끝난 요청·창이면 조용히 넘어간다."""
    try:
        action()
    except Exception:  # noqa: BLE001 — 이미 처리됐거나 닫힌 대상
        pass


# ── 한 번 실행의 상태 ─────────────────────────────────────────────────────────
class Session:
    """한 번 실행의 상태 — 브라우저 창(page), 지금 검사 이름과 그 검사의 가짜 답(fakes), 본 /api/ 요청(seen — 검사가 센다, 결과 JSON에는
    넣지 않는다), 브라우저 안에서 답한 요청의 길(answered — since()가 센다, 넘기지 않은 페이지 → 서버 소켓 글 "WS /ws" 포함), 소켓 중계의
    기록(relay — collect_panel.Collected: frames가 넘긴 서버 → 페이지 글 수), 결과 JSON(result)."""

    def __init__(self, base_url: str):
        self.base = base_url.rstrip("/")
        self.page = None
        self.check = ""
        self.fakes = {}
        self.seen = []           # [(METHOD, path, 물음표 뒤 값 dict)]
        self.answered = []       # ["METHOD /path"]
        self.relay = collect_panel.Collected()
        self.result = new_result()

    def record_answered(self, key: str) -> None:
        """서버로 보내지 않고 브라우저 안에서 처리한 쓰기 하나 — answered(since·writes_since가 센다)와 결과 JSON의 answered(검사 이름과 함께)."""
        self.answered.append(key)
        self.result["answered"].append(f"{self.check or '(검사 밖)'}: {key}")

    def handle_socket(self, ws) -> None:
        """관리 서버 /ws — 수집기와 같은 중계(collect_panel._relay, 평소 상태라 덧씌우지 않는다): 서버 → 페이지 글은 그대로 넘기며 세고(relay.frames —
        boot가 부팅마다 하나 이상을 기다린다), 페이지 → 서버 글은 넘기지 않고 쓰기(WS_WRITE)로 남긴다 — 저장 요청이 없어야 하는 확인이 함께 센다."""
        collect_panel._relay(ws, "normal", self.relay, on_page=lambda message: self.record_answered(collect_panel.WS_WRITE))

    def expect(self, label: str, cond, detail=None) -> bool:
        """확인 한 줄 — 맞으면 passes, 아니면 failures(이름표 — 실제 값)에. 맞았는지를 돌려준다."""
        tag = f"{self.check or '(검사 밖)'}: {label}"
        if cond:
            self.result["passes"].append(tag)
        else:
            self.result["failures"].append(f"{tag} — {detail!r}"[:600])
        return bool(cond)

    def since(self, mark: int) -> list:
        """mark 뒤 브라우저 안에서 답한 요청의 길."""
        return self.answered[mark:]

    def writes_since(self, mark: int) -> list:
        """mark 뒤 답한 요청 중 저장·동작인 것(READ_LIKE — 상태 알리기·메모리 예상 — 는 뺀다)."""
        return [key for key in self.since(mark) if key not in READ_LIKE]

    def handle_route(self, route) -> None:
        """/api/ 요청 하나 — decide()대로 브라우저 안에서 답하거나 서버로 보낸다. 가짜 답을 만들다 오류가 나면 서버로 보내지 않고 끊는다."""
        req = route.request
        try:
            action, key, status, body = decide(req.method, req.url, self.fakes)
        except Exception as e:  # noqa: BLE001 — 가짜 답 함수 오류: 보내지 않고 끊는다(서버에 닿지 않게)
            self.expect("가짜 답을 만들었다", False, f"{req.method} {req.url}: {type(e).__name__}: {e}")
            _quietly(route.abort)
            return
        parts = urlsplit(req.url)
        self.seen.append((req.method.upper(), parts.path,
                          {name: values[0] for name, values in parse_qs(parts.query, keep_blank_values=True).items()}))
        if action == "pass":
            _quietly(route.continue_)
            return
        if req.method.upper() != "GET":
            self.record_answered(key)
        _quietly(lambda: route.fulfill(status=status, content_type="application/json",
                                       body=json.dumps(body, ensure_ascii=False)))

    def on_dialog(self, dialog) -> None:
        """브라우저 기본 창 — 남기고 닫는다. 떠날 때 경고(beforeunload)는 다음 페이지 읽기가 이어지게 받아 주고, 그 밖의 창은 실패다."""
        self.result["native"].append(f"{self.check or '(검사 밖)'}: {dialog.type}: {dialog.message[:80]}")
        if dialog.type == "beforeunload":
            _quietly(dialog.accept)
            return
        self.expect("브라우저 기본 창이 뜨지 않는다", False, f"{dialog.type}: {dialog.message[:80]}")
        _quietly(dialog.dismiss)

    def on_page_error(self, error) -> None:
        """페이지 오류(잡히지 않은 예외) — 참고용으로 남긴다(가짜 답을 받은 탭의 곁가지 오류일 수 있어 실패로 세지 않는다)."""
        first = (str(error).splitlines() or [""])[0]
        self.result["page_errors"].append(f"{self.check or '(검사 밖)'}: {first}"[:300])

    def run(self, name: str) -> None:
        """검사 하나 — 끝까지 돌았으면 "ok", 도중에 예외가 나면 "error: …"(그 검사만 못 한 것으로 두고 다음 검사로)."""
        self.check, self.fakes = name, {}
        try:
            CHECKS[name](self)
            self.result["checks"][name] = "ok"
        except Exception as e:  # noqa: BLE001 — playwright 시간 초과·화면 구조 변화 모두 '그 검사를 못 했다'
            first = (str(e).splitlines() or [""])[0]
            self.result["checks"][name] = f"error: {type(e).__name__}: {first}"[:400]
        finally:
            self.check, self.fakes = "", {}


# ── 화면 읽기(page.evaluate) ──────────────────────────────────────────────────
WINDOWS_JS = """() => {
  const title = document.querySelector('#dialog-root #dialog-title');
  return { dialog: title ? title.textContent : null, dialogs: document.querySelectorAll('#dialog-root .dialog').length,
           modal: Boolean(document.querySelector('#modal-root .modal')) };
}"""

# 지금 뜬 확인 창 — 본문 줄 글은 화면 낭독기용 '. '(.dialog-sr)를 뺀 보이는 글
DIALOG_JS = """() => {
  const box = document.querySelector('#dialog-root .dialog');
  if (!box) return null;
  const q = (s) => box.querySelector(s);
  const a = document.activeElement;
  const sr = (n) => n.nodeType === 1 && n.classList.contains('dialog-sr');
  return {
    title: q('#dialog-title').textContent,
    items: Array.from(box.querySelectorAll('#dialog-body > li'))
      .map((li) => Array.from(li.childNodes).filter((n) => !sr(n)).map((n) => n.textContent).join('').trim()),
    cancel: q('.dialog-cancel').textContent, confirm: q('.dialog-confirm').textContent,
    danger: q('.dialog-confirm').classList.contains('danger'),
    focus: a === q('.dialog-cancel') ? 'cancel' : a === q('.dialog-confirm') ? 'confirm' : (a ? a.tagName + '#' + (a.id || '') : null),
  };
}"""

FOCUS_JS = """() => {
  const a = document.activeElement;
  if (!a) return null;
  return { tag: a.tagName, id: a.id || null, inModal: document.getElementById('modal-root').contains(a),
           inDialog: document.getElementById('dialog-root').contains(a) };
}"""

TITLE_IS_JS = "(t) => { const el = document.querySelector('#dialog-root #dialog-title'); return Boolean(el) && el.textContent === t; }"
ACTIVE_TAB_JS = "() => ((document.querySelector('#content > section.tab.active') || {}).id || '').replace('tab-', '')"
HAS_CLASS_JS = "([sel, cls]) => { const el = document.querySelector(sel); return el ? el.classList.contains(cls) : null; }"
ANSWERS_JS = "() => (window.__ans || []).slice()"

# 조건 기다리기(wait_js)의 판정 — 확인 창·아래 창(미리보기·파일 고르기)이 떠 있는가, 답·고른 파일이 몇 개 왔는가, 파일 고르기 위치 칸, 요소의 속성·클래스
NO_DIALOG_JS = "() => !document.querySelector('#dialog-root .dialog')"
MODAL_OPEN_JS = "() => Boolean(document.querySelector('#modal-root .modal'))"
NO_WINDOWS_JS = "() => !document.querySelector('#dialog-root .dialog') && !document.querySelector('#modal-root .modal')"
ANSWERS_AT_LEAST_JS = "(n) => (window.__ans || []).length >= n"
PICKS_AT_LEAST_JS = "(n) => (window.__picks || []).length >= n"
PICKER_AT_JS = "(p) => { const el = document.querySelector('#modal-root #fp-path'); return Boolean(el) && el.value === p; }"
ATTR_IS_JS = "([sel, name, value]) => { const el = document.querySelector(sel); return Boolean(el) && el.getAttribute(name) === value; }"
CLASS_IS_JS = "([sel, cls, on]) => { const el = document.querySelector(sel); return Boolean(el) && el.classList.contains(cls) === on; }"

# 파일 고르기 창 — 열렸는지·위치 칸·포커스(id 또는 태그)·연 버튼이 받은 답(__picks)과 연 횟수(__opens)
PICKER_JS = """() => {
  const root = document.getElementById('modal-root');
  const path = root.querySelector('#fp-path');
  const a = document.activeElement;
  return { open: Boolean(root.querySelector('.modal #fp-list')), path: path ? path.value : null,
           focus: a && a !== document.body ? (a.id || a.tagName) : 'BODY', picks: (window.__picks || []).slice(),
           opens: window.__opens || 0 };
}"""

# ── 시험용으로 끼워 넣는 것(지금 탭 구역 맨 앞 — 페이지를 새로 읽으면 사라진다). 패널 모듈은 같은 주소로 import해 패널과 같은 것을 쓴다 ──
TWO_STEP_JS = """async ([id, first, second]) => {
  const dialog = await import('/js/dialog.js');
  window.__ans = [];
  const btn = document.createElement('button');
  btn.type = 'button'; btn.id = id; btn.textContent = '시험: 두 번 묻는 창';
  document.querySelector('#content > section.tab.active').prepend(btn);
  btn.addEventListener('click', async () => {
    if (!(await dialog.confirmDialog(first))) { window.__ans.push('first:no'); return; }
    window.__ans.push('first:yes');
    window.__ans.push((await dialog.confirmDialog(second)) ? 'second:yes' : 'second:no');
  });
}"""

MODAL_THEN_DIALOG_JS = """async (title) => {
  const dialog = await import('/js/dialog.js');
  const modal = await import('/js/modal.js');
  window.__ans = [];
  const body = document.createElement('p');
  body.textContent = '시험용 창 본문';
  modal.openModal({ title: '시험: 아래 창', body, actions: [{ label: '닫기' }] });
  await new Promise((done) => setTimeout(done, 100));
  dialog.confirmDialog({ title, confirm: '하기' }).then((v) => window.__ans.push(v));
}"""

# 파일 고르기 창(filepicker.js — 처음 목록은 가짜 GET /api/browse) 위에 확인 창 — 누르고 있는 Esc가 아래 창까지 닫지 않는지 본다
PICKER_THEN_DIALOG_JS = """async (title) => {
  const dialog = await import('/js/dialog.js');
  const picker = await import('/js/filepicker.js');
  window.__ans = []; window.__picks = [];
  picker.pickFile({ exts: ['.wav'] }).then((v) => window.__picks.push(v));
  await new Promise((done) => setTimeout(done, 100));
  dialog.confirmDialog({ title, confirm: '하기' }).then((v) => window.__ans.push(v));
}"""

ENTER_INPUTS_JS = """async (inputs) => {
  const dialog = await import('/js/dialog.js');
  window.__ans = [];
  const host = document.querySelector('#content > section.tab.active');
  for (const [id, danger] of inputs) {
    const input = document.createElement('input');
    input.type = 'text'; input.id = id; input.setAttribute('aria-label', id);
    host.prepend(input);
    input.addEventListener('keydown', (e) => {
      if (e.key !== 'Enter') return;
      dialog.confirmDialog({ title: id, confirm: '하기', danger }).then((v) => window.__ans.push(id + ':' + v));
    });
  }
}"""

STACK_JS = """async ([openerId, askId, title]) => {
  const dialog = await import('/js/dialog.js');
  const modal = await import('/js/modal.js');
  window.__ans = [];
  const opener = document.createElement('button');
  opener.type = 'button'; opener.id = openerId; opener.textContent = '시험: 창 열기';
  document.querySelector('#content > section.tab.active').prepend(opener);
  opener.addEventListener('click', () => {
    const body = document.createElement('div');
    const ask = document.createElement('button');
    ask.type = 'button'; ask.id = askId; ask.textContent = '시험: 창 안에서 묻기';
    ask.addEventListener('click', () => { dialog.confirmDialog({ title, confirm: '하기' }).then((v) => window.__ans.push(v)); });
    body.append(ask);
    modal.openModal({ title: '시험: 겹친 창', body, actions: [{ label: '닫기' }] });
  });
}"""

PICK_OPENER_JS = """async (id) => {
  const picker = await import('/js/filepicker.js');
  window.__picks = []; window.__opens = 0;
  const btn = document.createElement('button');
  btn.type = 'button'; btn.id = id; btn.textContent = '시험: 파일 고르기';
  document.querySelector('#content > section.tab.active').prepend(btn);
  btn.addEventListener('click', () => {
    window.__opens += 1;
    picker.pickFile({ exts: ['.wav'] }).then((v) => window.__picks.push(v));
  });
}"""


# ── 브라우저 도우미 ───────────────────────────────────────────────────────────
def wait_frames(s: Session, before: int) -> None:
    """부팅 뒤 서버 → 페이지 소켓 글이 하나 이상 왔는지(서버는 접속 직후 상태 틀부터 보낸다) — FRAME_TIMEOUT_MS 안에 없으면 RuntimeError(그
    검사는 못 한 것 — 2): 중계가 이어지지 않은 페이지는 연결이 끊긴 화면이라 무엇을 보든 믿을 수 없다. 기다리는 동안에도 처리기가 돈다."""
    waited = 0
    while s.relay.frames <= before:
        if waited >= FRAME_TIMEOUT_MS:
            raise RuntimeError("부팅 뒤 서버 → 페이지 소켓 글이 오지 않았습니다 — 소켓 중계가 이어지지 않았습니다")
        s.page.wait_for_timeout(50)
        waited += 50


def wait_js(s: Session, js: str, arg=None, timeout: int = WAIT_MS) -> bool:
    """페이지 조건 js(arg)가 참이 될 때까지 기다린다 — 되면 True, 시간 안에 안 되면 False(판정은 부르는 쪽의 확인 한 줄이 실제 값으로 한다).
    확인 앞의 정해진 기다림 대신 쓴다 — 느린 컴퓨터에서 확인이 너무 이르지 않게, 빠른 컴퓨터에서 헛되이 기다리지 않게(8단계 검토)."""
    try:
        s.page.wait_for_function(js, arg=arg, timeout=timeout)
    except Exception:  # noqa: BLE001 — playwright TimeoutError(지연 import라 이름으로 잡지 않는다)
        return False
    return True


def boot(s: Session, lang: str = "ko", tab: str | None = None, viewport=VIEWPORT) -> None:
    """패널을 새로 연다(끼워 넣은 것은 사라진다) — 창 크기·기본 화면·언어를 맞추고 탭 구역이 다 채워지고 서버 → 페이지 소켓 글이 올 때까지
    기다린다(wait_frames). tab이면 그 탭으로."""
    s.page.set_viewport_size({"width": viewport[0], "height": viewport[1]})
    frames = s.relay.frames
    s.page.goto(page_url(s.base, lang), wait_until="networkidle", timeout=BOOT_TIMEOUT_MS)
    s.page.wait_for_selector("#sidebar .nav-btn.active", timeout=BOOT_TIMEOUT_MS)
    s.page.wait_for_function("() => document.querySelectorAll('#content > section.tab:empty').length === 0", timeout=BOOT_TIMEOUT_MS)
    wait_frames(s, frames)
    s.page.wait_for_timeout(BOOT_SETTLE_MS)
    if tab:
        s.page.click(nav(tab))
        s.page.wait_for_function(f"(t) => ({ACTIVE_TAB_JS})() === t", arg=tab)
        s.page.wait_for_timeout(300)


def windows(s: Session) -> dict:
    """떠 있는 창 — {dialog: 확인 창 제목|None, dialogs: 확인 창 수, modal: 미리보기·파일 고르기 창이 떠 있는가}."""
    return s.page.evaluate(WINDOWS_JS)


def dialog_state(s: Session):
    """지금 뜬 확인 창의 제목·본문 줄·버튼 글·위험 표시·포커스(cancel|confirm|그 밖) — 없으면 None."""
    return s.page.evaluate(DIALOG_JS)


def focus(s: Session):
    """지금 포커스 — {tag, id, inModal, inDialog}."""
    return s.page.evaluate(FOCUS_JS)


def not_body(f) -> bool:
    """포커스가 body·html이 아닌 요소에 있는가."""
    return bool(f) and f.get("tag") not in ("BODY", "HTML")


def answers(s: Session) -> list:
    """끼워 넣은 버튼·칸이 받은 확인 창의 답(window.__ans)."""
    return s.page.evaluate(ANSWERS_JS)


def reset_answers(s: Session) -> None:
    s.page.evaluate("() => { window.__ans = []; }")


def wait_title(s: Session, title: str, timeout: int = 4000) -> bool:
    """확인 창 제목이 title이 될 때까지 기다린다 — 떴으면 나타나는 효과가 끝나게 조금 더 기다리고 True, 시간 안에 안 뜨면 False."""
    try:
        s.page.wait_for_function(TITLE_IS_JS, arg=title, timeout=timeout)
    except Exception:  # noqa: BLE001 — playwright TimeoutError(지연 import라 이름으로 잡지 않는다)
        return False
    s.page.wait_for_timeout(DIALOG_SETTLE_MS)
    return True


def wait_any_dialog(s: Session, timeout: int = 4000) -> bool:
    """확인 창이 하나 뜰 때까지 기다린다(제목은 부르는 쪽이 따로 본다) — 떴으면 True."""
    try:
        s.page.wait_for_selector("#dialog-root .dialog", timeout=timeout)
    except Exception:  # noqa: BLE001
        return False
    s.page.wait_for_timeout(DIALOG_SETTLE_MS)
    return True


def close_windows(s: Session) -> None:
    """뒷정리 — 떠 있는 확인 창·미리보기·파일 고르기 창을 Esc로 닫는다(몇 번까지만)."""
    for _ in range(4):
        shown = windows(s)
        if not shown["dialogs"] and not shown["modal"]:
            return
        s.page.keyboard.press("Escape")
        s.page.wait_for_timeout(250)


def center(page, selector: str) -> tuple:
    """요소 가운데 화면 좌표 — 보이지 않으면 RuntimeError."""
    box = page.locator(selector).first.bounding_box()
    if not box:
        raise RuntimeError(f"{selector}: 화면에 없습니다")
    return box["x"] + box["width"] / 2, box["y"] + box["height"] / 2


def human_double_click(page, x: float, y: float, gap_ms: int = HUMAN_GAP_MS) -> None:
    """사람 손 두 번 누르기 — 누름1(click_count 1) … gap_ms … 누름2(click_count 2 — 브라우저 click.detail 2와 dblclick)."""
    page.mouse.move(x, y)
    page.mouse.down(click_count=1)
    page.mouse.up(click_count=1)
    page.wait_for_timeout(gap_ms)
    page.mouse.down(click_count=2)
    page.mouse.up(click_count=2)


def has_class(s: Session, selector: str, cls: str):
    return s.page.evaluate(HAS_CLASS_JS, [selector, cls])


def nav(tab: str) -> str:
    return f'#sidebar .nav-btn[data-tab="{tab}"]'


def picker(s: Session) -> dict:
    """파일 고르기 창과 시험용 연 버튼의 상태(PICKER_JS)."""
    return s.page.evaluate(PICKER_JS)


def reset_picks(s: Session) -> None:
    s.page.evaluate("() => { window.__picks = []; window.__opens = 0; }")


def open_picker(s: Session, opener: str) -> None:
    """연 버튼에 포커스를 두고 Enter로 파일 고르기 창을 연다 — 처음 목록(가짜 사용자 폴더)이 그려질 때까지 기다린다."""
    s.page.focus(opener)
    s.page.keyboard.press("Enter")
    s.page.wait_for_selector("#modal-root .fp-file")
    s.page.wait_for_timeout(300)


def browse_gets(s: Session, mark: int, folder: str) -> int:
    """mark 뒤 그 폴더를 읽은 GET /api/browse 수(가짜로 답한 것)."""
    return sum(1 for method, path, query in s.seen[mark:]
               if method == "GET" and path == "/api/browse" and query.get("dir") == folder)


# ── 검사 ─────────────────────────────────────────────────────────────────────
def check_dialog_double_click(s: Session) -> None:
    """두 번 묻는 창(dialog.js, 둘째 창은 followUp) — 첫 창의 하는 일 버튼을 두 번 누르면(playwright dblclick·사람 손 120ms 간격 누름1→누름2)
    둘째 누름(click.detail 2)이 막 뜬 둘째 창에 답하지 않고 Esc가 그 창을 취소한다. 한 번씩 누르기와 키보드(Enter·Space)는 두 창 모두
    답한다. 연 버튼에서 Enter를 누르고 있으면 첫 창이 뜨지만 반복(repeat)은 그 창의 버튼을 누르지 않는다(8단계 검토). 1280x860·1024x768."""
    opener = f"#{TWO_STEP_ID}"
    for width, height in (VIEWPORT, SMALL_VIEWPORT):
        size = f"{width}x{height}"
        boot(s, tab="sql", viewport=(width, height))
        s.page.evaluate(TWO_STEP_JS, [TWO_STEP_ID, TWO_FIRST, TWO_SECOND])
        for mode in ("playwright 두 번 누르기", f"사람 손 {HUMAN_GAP_MS}ms 두 번 누르기"):
            reset_answers(s)
            s.page.click(opener)
            if not s.expect(f"{size} {mode}: 첫 창이 뜬다", wait_title(s, TWO_FIRST["title"]), windows(s)):
                close_windows(s)
                continue
            x, y = center(s.page, "#dialog-root .dialog-confirm")
            if mode.startswith("playwright"):
                s.page.mouse.dblclick(x, y)
            else:
                human_double_click(s.page, x, y)
            # 둘째 창이 뜰 때까지(조건) — 둘째 누름이 그 창에 답했다면 창은 이미 닫혀(답 second:yes) 아래 확인이 실패한다
            wait_title(s, TWO_SECOND["title"])
            got, shown = answers(s), windows(s)
            s.expect(f"{size} {mode}: 둘째 누름은 막 뜬 둘째 창에 답하지 않는다(둘째 창이 떠 있다)",
                     got == ["first:yes"] and shown["dialog"] == TWO_SECOND["title"], (got, shown))
            s.page.keyboard.press("Escape")
            wait_js(s, ANSWERS_AT_LEAST_JS, 2)
            wait_js(s, NO_DIALOG_JS)
            got, shown = answers(s), windows(s)
            s.expect(f"{size} {mode}: Esc로 둘째 창을 취소한다", got == ["first:yes", "second:no"] and not shown["dialogs"], (got, shown))
            close_windows(s)
        # 한 번씩 누르기 — 누름마다 click.detail 1
        reset_answers(s)
        s.page.click(opener)
        if wait_title(s, TWO_FIRST["title"]):
            s.page.click("#dialog-root .dialog-confirm")
            if wait_title(s, TWO_SECOND["title"]):
                s.page.click("#dialog-root .dialog-confirm")
                wait_js(s, ANSWERS_AT_LEAST_JS, 2)
        s.expect(f"{size} 한 번씩 누르면 두 창 모두 답한다", answers(s) == ["first:yes", "second:yes"], (answers(s), windows(s)))
        close_windows(s)
        # 키보드 — 위험한 창이라 첫 포커스는 [취소], Tab으로 하는 일 버튼에 가서 Enter(첫 창)·Space(둘째 창). 키보드 누름은 click.detail 0
        reset_answers(s)
        s.page.focus(opener)
        s.page.keyboard.press("Enter")
        if wait_title(s, TWO_FIRST["title"]):
            s.page.keyboard.press("Tab")
            s.page.keyboard.press("Enter")
            if wait_title(s, TWO_SECOND["title"]):
                s.page.keyboard.press("Tab")
                s.page.keyboard.press(" ")
                wait_js(s, ANSWERS_AT_LEAST_JS, 2)
        s.expect(f"{size} 키보드(Enter·Space)는 두 창 모두 답한다", answers(s) == ["first:yes", "second:yes"], (answers(s), windows(s)))
        close_windows(s)
        # 연 버튼에서 Enter를 누르고 있기 — 첫 누름이 첫 창(위험한 창이라 첫 포커스는 [취소])을 열고, 그 뒤의 반복(repeat)은 그 창의 버튼을
        # 누르지 않는다. 반복이 아무것도 하지 않는지 보므로 반복 뒤에는 정해진 틈(QUIET_MS)을 준다
        reset_answers(s)
        s.page.focus(opener)
        s.page.keyboard.down("Enter")
        opened = wait_title(s, TWO_FIRST["title"])
        for _ in range(REPEATS):
            s.page.keyboard.down("Enter")        # 누르고 있는 키 — playwright는 repeat: true로 보낸다
            s.page.wait_for_timeout(80)
        s.page.keyboard.up("Enter")
        s.page.wait_for_timeout(QUIET_MS)
        got, shown = answers(s), windows(s)
        s.expect(f"{size} 누르고 있는 Enter: 첫 창이 뜨고 반복은 그 창의 버튼을 누르지 않는다(창이 남고 답이 없다)",
                 opened and got == [] and shown["dialog"] == TWO_FIRST["title"], (got, shown))
        s.page.keyboard.press("Escape")
        wait_js(s, ANSWERS_AT_LEAST_JS, 1)
        got, shown = answers(s), windows(s)
        s.expect(f"{size} 누르고 있던 Enter를 뗀 뒤 Esc는 첫 창을 취소한다(둘째 창은 뜨지 않는다)",
                 got == ["first:no"] and not shown["dialogs"], (got, shown))
        close_windows(s)


def check_dialog_esc_over_modal(s: Session) -> None:
    """미리보기 창(modal.js) 위에 뜬 확인 창(dialog.js) — Esc는 확인 창만 닫고(답 false) 아래 창은 남긴다(포커스는 아래 창 안), 둘째 Esc가
    아래 창을 닫는다. 포커스는 body로 떨어지지 않는다. Esc를 누르고 있어도 첫 누름은 확인 창만 닫고 반복(repeat)은 아래 창을 닫지 않는다 —
    미리보기 창과 파일 고르기 창(filepicker.js) 둘 다(8단계 검토 — 예전에는 반복이 아래 창까지 닫았다)."""
    boot(s)
    s.page.evaluate(MODAL_THEN_DIALOG_JS, OVER_MODAL_TITLE)
    opened = wait_title(s, OVER_MODAL_TITLE)
    shown = windows(s)
    if not s.expect("아래 창 위에 확인 창이 뜬다", opened and shown["modal"] and shown["dialogs"] == 1, shown):
        close_windows(s)
        return
    s.page.keyboard.press("Escape")
    wait_js(s, NO_DIALOG_JS)
    shown, f = windows(s), focus(s)
    s.expect("첫 Esc는 확인 창만 닫는다(답 false) — 아래 창은 남는다",
             not shown["dialogs"] and shown["modal"] and answers(s) == [False], (shown, answers(s)))
    s.expect("첫 Esc 뒤 포커스는 아래 창 안", bool(f) and f["inModal"], f)
    s.page.keyboard.press("Escape")
    wait_js(s, NO_WINDOWS_JS)
    shown, f = windows(s), focus(s)
    s.expect("둘째 Esc가 아래 창을 닫는다", not shown["modal"] and not shown["dialogs"], shown)
    s.expect("둘째 Esc 뒤 포커스가 body가 아니다", not_body(f), f)
    close_windows(s)
    # 누르고 있는 Esc — 첫 누름(keydown)이 확인 창을 닫은 뒤 오는 반복은 아래 창을 닫지 않는다. 반복이 아무것도 하지 않는지 보므로 정해진 틈을 준다
    for kind, setup in (("미리보기 창", MODAL_THEN_DIALOG_JS), ("파일 고르기 창", PICKER_THEN_DIALOG_JS)):
        s.page.evaluate(setup, OVER_MODAL_TITLE)
        opened = wait_title(s, OVER_MODAL_TITLE)
        shown = windows(s)
        if not s.expect(f"누르고 있는 Esc: {kind} 위에 확인 창이 뜬다", opened and shown["modal"] and shown["dialogs"] == 1, shown):
            close_windows(s)
            continue
        s.page.keyboard.down("Escape")
        wait_js(s, NO_DIALOG_JS)
        for _ in range(REPEATS):
            s.page.keyboard.down("Escape")       # 누르고 있는 키 — playwright는 repeat: true로 보낸다
            s.page.wait_for_timeout(80)
        s.page.keyboard.up("Escape")
        s.page.wait_for_timeout(QUIET_MS)
        shown, f = windows(s), focus(s)
        s.expect(f"누르고 있는 Esc: 확인 창만 닫히고(답 false) {kind}은 남는다 — 반복은 아래 창을 닫지 않는다",
                 answers(s) == [False] and not shown["dialogs"] and shown["modal"] and bool(f) and f["inModal"], (answers(s), shown, f))
        s.page.keyboard.press("Escape")
        wait_js(s, NO_WINDOWS_JS)
        s.expect(f"누르고 있던 Esc를 뗀 뒤 새로 누른 Esc는 {kind}을 닫는다", not windows(s)["modal"], windows(s))
        close_windows(s)


def check_dialog_opening_enter(s: Session) -> None:
    """창을 연 Enter — 입력 칸의 keydown Enter가 연 창(보통·위험)은 그 Enter를 따라오는 keypress로 버튼이 눌리지 않는다(창이 남고 답이
    없다). 창이 열린 뒤 새로 누른 Enter는 포커스 든 버튼을 누른다 — 보통 창은 하는 일 버튼(true), 위험한 창은 [취소](false)."""
    boot(s, tab="sql")
    s.page.evaluate(ENTER_INPUTS_JS, [list(pair) for pair in ENTER_INPUTS])
    for input_id, danger in ENTER_INPUTS:
        kind = "위험한 창" if danger else "보통 창"
        reset_answers(s)
        s.page.focus(f"#{input_id}")
        s.page.keyboard.press("Enter")
        # 창이 뜰 때까지(조건) — 창을 연 Enter의 keypress는 그 전에 이미 지나갔다(press가 keydown·keypress·keyup을 다 보낸 뒤 돌아온다). 그 keypress가
        # 창 버튼을 눌렀다면 창은 이미 닫혀(답이 있다) 아래 확인이 실패한다
        opened = wait_title(s, input_id)
        shown, got = windows(s), answers(s)
        s.expect(f"{kind}: 창을 연 Enter는 창 버튼을 누르지 않는다(창이 남고 답이 없다)",
                 opened and shown["dialog"] == input_id and got == [], (shown, got))
        d = dialog_state(s)
        want_focus = "cancel" if danger else "confirm"
        s.expect(f"{kind}: 첫 포커스는 {'[취소]' if danger else '하는 일 버튼'}", bool(d) and d["focus"] == want_focus, d)
        s.page.keyboard.press("Enter")
        wait_js(s, ANSWERS_AT_LEAST_JS, 1)
        wait_js(s, NO_DIALOG_JS)
        want = [f"{input_id}:{'false' if danger else 'true'}"]
        got, shown = answers(s), windows(s)
        s.expect(f"{kind}: 새로 누른 Enter는 포커스 든 버튼을 누른다", got == want and not shown["dialogs"], (got, shown))
        close_windows(s)


def check_dialog_reverse_stacking(s: Session) -> None:
    """겹친 창을 거꾸로 닫기 — 버튼 A가 연 창(modal.js) 안의 버튼 B가 연 확인 창(dialog.js): 첫 Esc는 확인 창만 닫고(답 false) 포커스는 B,
    둘째 Esc는 아래 창을 닫고 포커스는 A. 어느 단계에서도 포커스가 body로 떨어지지 않는다. A에서 Enter를 누르고 있으면 창이 뜨지만 반복(repeat)은
    그 창의 첫 버튼([닫기] — 첫 포커스)을 누르지 않는다(8단계 검토)."""
    boot(s, tab="sql")
    s.page.evaluate(STACK_JS, [OPEN_WINDOW_ID, ASK_ID, STACK_TITLE])
    reset_answers(s)
    trail = []                               # 단계마다 포커스 — body로 떨어진 적이 없어야 한다
    s.page.focus(f"#{OPEN_WINDOW_ID}")
    s.page.keyboard.press("Enter")
    s.page.wait_for_selector(f"#modal-root .modal #{ASK_ID}")
    s.page.wait_for_timeout(DIALOG_SETTLE_MS)
    f = focus(s)
    trail.append(f)
    s.expect("A로 연 창 — 포커스는 그 창 안", bool(f) and f["inModal"], f)
    s.page.focus(f"#{ASK_ID}")
    s.page.keyboard.press("Enter")
    opened = wait_title(s, STACK_TITLE)
    d = dialog_state(s)
    trail.append(focus(s))
    if not s.expect("B로 연 확인 창이 뜨고 포커스는 그 창의 하는 일 버튼", opened and bool(d) and d["focus"] == "confirm", d):
        close_windows(s)
        return
    s.page.keyboard.press("Escape")
    wait_js(s, NO_DIALOG_JS)
    shown, f = windows(s), focus(s)
    trail.append(f)
    s.expect("첫 Esc는 확인 창만 닫는다(답 false) — 아래 창은 남는다",
             not shown["dialogs"] and shown["modal"] and answers(s) == [False], (shown, answers(s)))
    s.expect("첫 Esc 뒤 포커스는 B", bool(f) and f["id"] == ASK_ID, f)
    s.page.keyboard.press("Escape")
    wait_js(s, NO_WINDOWS_JS)
    shown, f = windows(s), focus(s)
    trail.append(f)
    s.expect("둘째 Esc는 아래 창을 닫는다", not shown["modal"] and not shown["dialogs"], shown)
    s.expect("둘째 Esc 뒤 포커스는 A", bool(f) and f["id"] == OPEN_WINDOW_ID, f)
    s.expect("포커스가 body로 떨어지지 않는다", all(not_body(x) for x in trail), trail)
    close_windows(s)
    # A에서 Enter를 누르고 있기 — 첫 누름이 창을 열고(첫 포커스는 하는 일 버튼 [닫기]), 그 뒤의 반복은 그 버튼을 누르지 않는다(창이 남는다).
    # 반복이 아무것도 하지 않는지 보므로 반복 뒤에는 정해진 틈(QUIET_MS)을 준다
    s.page.focus(f"#{OPEN_WINDOW_ID}")
    s.page.keyboard.down("Enter")
    opened = wait_js(s, MODAL_OPEN_JS)
    for _ in range(REPEATS):
        s.page.keyboard.down("Enter")            # 누르고 있는 키 — playwright는 repeat: true로 보낸다
        s.page.wait_for_timeout(80)
    s.page.keyboard.up("Enter")
    s.page.wait_for_timeout(QUIET_MS)
    shown, f = windows(s), focus(s)
    s.expect("누르고 있는 Enter: A가 연 창이 뜨고 반복은 그 창의 첫 버튼을 누르지 않는다(창이 남고 포커스는 그 창 안)",
             opened and shown["modal"] and bool(f) and f["inModal"], (shown, f))
    s.page.keyboard.press("Escape")
    wait_js(s, NO_WINDOWS_JS)
    shown, f = windows(s), focus(s)
    s.expect("누르고 있던 Enter를 뗀 뒤 Esc가 창을 닫고 포커스는 A", not shown["modal"] and bool(f) and f["id"] == OPEN_WINDOW_ID, (shown, f))
    close_windows(s)


def check_filepicker_double_click_and_held_enter(s: Session) -> None:
    """파일 고르기(filepicker.js pickFile, 가짜 GET /api/browse 목록) — 창 안에서 폴더 줄을 두 번 누르면(playwright·사람 손) 그 폴더를 한 번만
    연다(그 폴더 GET 한 번, 파일은 고르지 않는다 — Esc로 닫으면 답 null·포커스는 연 버튼). 파일 줄에서 Enter를 누르고 있으면(키 반복) 그
    파일을 한 번만 고르고 창은 한 번 닫히며 포커스는 연 버튼으로 돌아온다 — 반복 Enter가 연 버튼을 다시 눌러 창을 또 열지도 않는다."""
    boot(s, tab="sql")
    s.page.evaluate(PICK_OPENER_JS, PICK_ID)
    opener = f"#{PICK_ID}"
    for mode in ("playwright 두 번 누르기", f"사람 손 {HUMAN_GAP_MS}ms 두 번 누르기"):
        reset_picks(s)
        mark = len(s.seen)
        open_picker(s, opener)
        x, y = center(s.page, "#modal-root .fp-dir")
        if mode.startswith("playwright"):
            s.page.mouse.dblclick(x, y)
        else:
            human_double_click(s.page, x, y)
        # 그 폴더 목록이 그려질 때까지(조건), 그다음 두 번째로 여는 요청이 생길 틈(QUIET_MS) — 한 번만 열어야 한다
        wait_js(s, PICKER_AT_JS, FAKE_FOLDER)
        s.page.wait_for_timeout(QUIET_MS)
        st, gets = picker(s), browse_gets(s, mark, FAKE_FOLDER)
        s.expect(f"{mode}: 폴더 줄을 두 번 누르면 그 폴더를 한 번만 연다(그 폴더 GET 한 번)",
                 gets == 1 and st["path"] == FAKE_FOLDER, {"gets": gets, "picker": st})
        s.expect(f"{mode}: 폴더를 두 번 눌러도 파일은 고르지 않는다(창이 열려 있다)", st["open"] and st["picks"] == [], st)
        s.page.keyboard.press("Escape")
        wait_js(s, PICKS_AT_LEAST_JS, 1)
        st = picker(s)
        s.expect(f"{mode}: Esc로 닫으면 답은 null, 포커스는 연 버튼",
                 not st["open"] and st["picks"] == [None] and st["focus"] == PICK_ID, st)
        close_windows(s)
    # 파일 줄에서 Enter를 누르고 있기 — 첫 keydown이 고르고 닫은 뒤에 오는 반복(repeat)들
    reset_picks(s)
    open_picker(s, opener)
    s.page.focus("#modal-root .fp-file")
    s.page.keyboard.down("Enter")
    wait_js(s, PICKS_AT_LEAST_JS, 1)          # 고른 답이 올 때까지(조건) — 포커스는 답보다 먼저 연 버튼으로 돌아온다
    st = picker(s)
    s.expect("누르고 있는 Enter: 첫 Enter가 그 파일을 고르고 창을 닫는다", not st["open"] and st["picks"] == [FAKE_FILE], st)
    s.expect("누르고 있는 Enter: 닫히면 포커스는 연 버튼", st["focus"] == PICK_ID, st)
    for _ in range(REPEATS):
        s.page.keyboard.down("Enter")        # 누르고 있는 키 — playwright는 repeat: true로 보낸다
        s.page.wait_for_timeout(80)
    s.page.keyboard.up("Enter")
    s.page.wait_for_timeout(QUIET_MS)         # 반복이 아무것도 하지 않는지 — 일어날 틈을 준다
    st = picker(s)
    s.expect("누르고 있는 Enter: 파일은 한 번만 고르고 창은 한 번만 닫힌다", st["picks"] == [FAKE_FILE], st)
    s.expect("누르고 있는 Enter: 반복이 연 버튼을 다시 눌러 창을 또 열지 않는다(닫힌 채·포커스는 연 버튼)",
             st["opens"] == 1 and not st["open"] and st["focus"] == PICK_ID, st)
    close_windows(s)


def check_apply_blocked_when_nothing_changed(s: Session) -> None:
    """[설정 적용] — 부팅 뒤 바뀐 것이 없으면 누를 수 없다(aria-disabled="true", 풍선은 바뀐 설정이 없다고 말한다). 포커스를 두고 Enter를
    누르거나 마우스로 눌러도 저장·동작 요청(PUT /api/config·다시 시작 등 — 관리 서버에 알리기·메모리 예상 말고는 하나도)을 보내지 않고 창도
    뜨지 않으며 포커스는 그 버튼에 남는다. 한국어·영어. 저장 요청은 PUT /api/config만 보지 않는다 — 다시 시작을 부르는 회귀도 잡는다(8단계 검토)."""
    apply = f"#{APPLY_ID}"
    for lang in LANGS:
        boot(s, lang=lang)
        wait_js(s, ATTR_IS_JS, [apply, "aria-disabled", "true"])     # dirty.js 첫 판정이 버튼을 막을 때까지(조건)
        aria = s.page.get_attribute(apply, "aria-disabled")
        s.expect(f'[{lang}] 바뀐 것이 없으면 aria-disabled="true"', aria == "true", aria)
        title = s.page.get_attribute(apply, "title")
        s.expect(f"[{lang}] 풍선은 바뀐 설정이 없다고 말한다", title in TEXTS[lang]["apply_clean"], title)
        mark = len(s.answered)
        s.page.focus(apply)
        s.page.keyboard.press("Enter")
        s.page.wait_for_timeout(QUIET_MS)    # 일어나지 않아야 하는 것(요청·창)을 본다 — 일어날 틈을 준다
        f, shown = focus(s), windows(s)
        s.expect(f"[{lang}] Enter — 저장·동작 요청이 없다(관리 서버에 알리기 말고는)", s.writes_since(mark) == [], s.since(mark))
        s.expect(f"[{lang}] Enter — 창이 뜨지 않고 포커스는 [설정 적용]에 남는다",
                 not shown["dialogs"] and bool(f) and f["id"] == APPLY_ID, (shown, f))
        s.page.click(apply, force=True)       # aria-disabled 버튼 — playwright의 누를 수 있는지 검사(enabled)를 건너뛰고 진짜로 누른다
        s.page.wait_for_timeout(QUIET_MS)
        f, shown = focus(s), windows(s)
        s.expect(f"[{lang}] 마우스로 눌러도 저장·동작 요청이 없다(관리 서버에 알리기 말고는)", s.writes_since(mark) == [], s.since(mark))
        s.expect(f"[{lang}] 마우스로 눌러도 창이 뜨지 않고 포커스는 [설정 적용]에 남는다",
                 not shown["dialogs"] and bool(f) and f["id"] == APPLY_ID, (shown, f))
        close_windows(s)


def check_leave_tab_asks_for_unsaved_input(s: Session) -> None:
    """저장하지 않은 입력(unsaved.js) — 캐릭터 탭 프로필 이름 칸에 적으면 그 탭 버튼에 점(.unsaved), 홈 탭 버튼을 누르면 '저장하지 않은 입력을
    두고 다른 탭으로 갈까요?' 창([이 탭에 머물기]·[다른 탭으로 가기] — 무엇을 저장하지 않았는지 말한다), 머물면 캐릭터 탭과 적던 글이
    그대로, 칸을 비우면 점이 사라진다. 저장 요청은 없다(관리 서버에 알리기 POST /api/ui/dirty만 — 브라우저 안에서 답한다). 한국어·영어."""
    field = f"#{PROFILE_NAME_ID}"
    for lang in LANGS:
        words = TEXTS[lang]
        boot(s, lang=lang, tab="character")
        mark = len(s.answered)
        s.expect(f"[{lang}] 처음에는 캐릭터 탭 버튼에 점이 없다", has_class(s, nav("character"), "unsaved") is False,
                 s.page.get_attribute(nav("character"), "class"))
        s.page.fill(field, TYPED_NAME)
        wait_js(s, CLASS_IS_JS, [nav("character"), "unsaved", True])          # 점이 붙을 때까지(조건)
        s.expect(f"[{lang}] 프로필 이름을 적으면 캐릭터 탭 버튼에 점(.unsaved)", has_class(s, nav("character"), "unsaved") is True,
                 s.page.get_attribute(nav("character"), "class"))
        s.page.click(nav("monitoring"))
        opened = wait_any_dialog(s)
        d = dialog_state(s)
        if not s.expect(f"[{lang}] 홈 탭 버튼을 누르면 묻는 창이 뜬다", opened and bool(d), {"active": s.page.evaluate(ACTIVE_TAB_JS)}):
            # 묻지 않고 떠났다 — 적은 글을 지워 다음 페이지 읽기에 떠날 때 경고가 남지 않게 한다(캐릭터 탭으로 돌아가 비운다)
            s.page.click(nav("character"))
            s.page.wait_for_timeout(300)
            s.page.fill(field, "")
            continue
        s.expect(f"[{lang}] 창 제목", d["title"] == words["leave_title"], d["title"])
        s.expect(f"[{lang}] 버튼 — [{words['leave_stay']}]·[{words['leave_go']}]",
                 d["cancel"] == words["leave_stay"] and d["confirm"] == words["leave_go"], (d["cancel"], d["confirm"]))
        s.expect(f"[{lang}] 무엇을 저장하지 않았는지 말한다", d["items"][:1] == [words["leave_item"]], d["items"])
        s.page.click("#dialog-root .dialog-cancel")
        wait_js(s, NO_DIALOG_JS)
        active, f = s.page.evaluate(ACTIVE_TAB_JS), focus(s)
        s.expect(f"[{lang}] [{words['leave_stay']}] — 캐릭터 탭에 머문다", active == "character" and not windows(s)["dialogs"], active)
        s.expect(f"[{lang}] [{words['leave_stay']}] — 적던 글이 그대로다", s.page.input_value(field) == TYPED_NAME, s.page.input_value(field))
        s.expect(f"[{lang}] 머문 뒤 포커스가 body가 아니다", not_body(f), f)
        s.page.fill(field, "")
        wait_js(s, CLASS_IS_JS, [nav("character"), "unsaved", False])         # 점이 사라질 때까지(조건)
        s.expect(f"[{lang}] 칸을 비우면 점이 사라진다", has_class(s, nav("character"), "unsaved") is False,
                 s.page.get_attribute(nav("character"), "class"))
        s.expect(f"[{lang}] 저장 요청이 없다(관리 서버에 알리기만 — 브라우저 안에서 답했다)", s.writes_since(mark) == [], s.writes_since(mark))
        close_windows(s)


# 검사 표 — 이름 → 함수(--check로 고른다). 순서대로 돈다
CHECKS = {
    "dialog_double_click": check_dialog_double_click,
    "dialog_esc_over_modal": check_dialog_esc_over_modal,
    "dialog_opening_enter": check_dialog_opening_enter,
    "dialog_reverse_stacking": check_dialog_reverse_stacking,
    "filepicker_double_click_and_held_enter": check_filepicker_double_click_and_held_enter,
    "apply_blocked_when_nothing_changed": check_apply_blocked_when_nothing_changed,
    "leave_tab_asks_for_unsaved_input": check_leave_tab_asks_for_unsaved_input,
}


# ── 실행 ─────────────────────────────────────────────────────────────────────
def run_checks(base_url: str, names) -> dict:
    """playwright 크로미움 창 하나로 고른 검사를 차례로 돌려 결과(new_result 꼴)를 돌려준다. /api/ 요청은 모두 Session.handle_route를, 소켓은
    Session.handle_socket(수집기의 중계)을 거친다. 브라우저를 띄우지 못하면 예외(main이 2로 끝낸다)."""
    from playwright.sync_api import sync_playwright

    s = Session(base_url)
    with sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            context = browser.new_context(viewport={"width": VIEWPORT[0], "height": VIEWPORT[1]})
            s.page = context.new_page()
            s.page.set_default_timeout(TIMEOUT_MS)
            s.page.on("dialog", s.on_dialog)
            s.page.on("pageerror", s.on_page_error)
            s.page.route("**/api/**", s.handle_route)
            s.page.route_web_socket("**/ws", s.handle_socket)
            for name in names:
                s.run(name)
        finally:
            browser.close()
    return s.result


def print_summary(result: dict, out: Path, code: int) -> None:
    """사람이 읽는 요약 — 실패한 확인·못 한 검사를 줄마다, 끝에 개수와 종료 코드."""
    for line in result["failures"]:
        print("  실패", line)
    for name, status in result["checks"].items():
        if status != "ok":
            print("  못 함", f"{name}: {status}")
    print(f"검사 {len(result['checks'])}개 — 확인 통과 {len(result['passes'])} · 실패 {len(result['failures'])} · "
          f"브라우저 기본 창 {len(result['native'])} · 브라우저 안에서 답한 요청 {len(result['answered'])} → {out} (종료 코드 {code})")


def main(argv=None) -> int:
    """명령줄 — 검사를 돌려 결과 JSON을 저장하고 종료 코드(0 통과·1 실패·2 못 함)를 돌려준다. 모르는 검사 이름이거나 브라우저를 못 띄우면 저장
    없이 2."""
    import check_simple_view      # 같은 폴더 — 스크립트로 실행하면 이 폴더가 sys.path 맨 앞이다
    check_simple_view._utf8_stdout()      # 윈도우 콘솔(cp949)에서 --help·한국어 출력이 멈추지 않게 — parse_args보다 먼저
    parser = argparse.ArgumentParser(description="관리 패널 동작 검사(패널 안 창·저장 모델) — 스펙 2026-10-13 control-panel-ui §9-3")
    parser.add_argument("--base-url", default=DEFAULT_BASE_URL,
                        help="관리 서버 주소 — 따로 띄운 scripts/docs/run_manager.py(쓰고 있는 관리 패널과 다른 포트)")
    parser.add_argument("--out", required=True, help="결과 JSON 파일(.superpowers/ui-audit/ 아래 권장 — git 추적 밖)")
    parser.add_argument("--check", action="append", metavar="NAME",
                        help=f"돌릴 검사(여러 번 줄 수 있다, 기본은 전부): {', '.join(CHECKS)}")
    args = parser.parse_args(argv)
    try:
        names = select_checks(args.check)
    except ValueError as e:
        print(e)
        return 2
    warning = collect_panel.live_port_warning(args.base_url)
    if warning:
        print(warning)
    try:
        result = run_checks(args.base_url, names)
    except Exception as e:  # noqa: BLE001 — playwright가 없거나 브라우저를 못 띄우면 '검사를 못 했다'
        print(f"검사를 못 했습니다 ({type(e).__name__}): {(str(e).splitlines() or [''])[0]}")
        return 2
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(result, ensure_ascii=False, indent=1), encoding="utf-8")
    code = exit_code(result)
    print_summary(result, out, code)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
