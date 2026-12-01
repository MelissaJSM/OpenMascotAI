# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/shoot_server.py
# 서버 관리 UI 스크린샷 자동 촬영 — 사용설명서(docs/manual)용.
#
# 왜 이 구조인가: 저장소 pytest는 conda ProjectLucia 환경에서 도는데 거기에 playwright가
# 없다. 그래서 판정 로직은 모듈 최상위에 순수 함수로 두고, Playwright는 shoot() 안에서만
# 지연 import 한다. 촬영 자체는 `uv run --with "playwright==1.63.0" python scripts/docs/shoot_server.py`
# 로 돌린다(이 PC에 깔린 크로미움 빌드 1243에 맞춘 판).
#
# 마스킹 원칙: 개인정보는 어떤 그림에도 남기지 않는다. 덧칠이 아니라 캡처 직전에 DOM 글을 바꾼 뒤 찍는다 — 빠뜨릴 여지가
# 없고 그림도 자연스럽다. 두 겹이다(_MASK_JS).
#   · 칸 — 사용자 데이터 칸을 예시로 갈아 끼운다: 기억 목록 '내용' 열(머리글 글자로 찾는다 — 번호로 찾으면 열이 바뀔 때 다른 칸을
#     바꾸고 내용이 그대로 찍힌다), '직접 남기는 기억' 글, 대화 목록 제목·데이터 탭 대화 고르기, 기기 연결 탭의 넣을 주소·어댑터
#     이름·연결된 기기 이름·[만들기] 직후 한 번 보이는 새 접속 코드, 홈 '연결된 캐릭터 앱' 줄, 기록 창(서버 기록은 예시 줄, 대화 모델
#     기록·기억 처리 기록은 비운다).
#   · 글 모양 — 페이지 전체 글·입력값·풍선(title·aria-label)에서 계정명·생년월일·컴퓨터 이름, 경로 속 사용자 폴더 이름(redact.js와
#     같은 규칙), 사설·링크 로컬·CGNAT IPv4와 IPv6 주소(예시 주소로 — 같은 주소는 어느 화면에서나 같은 예시), 키·접속 코드의
#     끝 네 글자 힌트.
#   MutationObserver가 페이지가 다시 그린 칸·새 기록 줄도 화면에 그려지기 전에 다시 가린다. 찍기 직전에 알려진 개인정보 모양
#   (find_leaks)이 하나라도 보이면 그 장면에서 멈춘다 — 신상이 담긴 그림을 만들고 나중에 찾느니 촬영을 실패시키는 편이 안전하다.
#   계정명의 밑줄을 '-'로 바꾼 꼴(account_variants)은 가리지 않고 보이면 멈춘다 — 스크래치 폴더 이름이 그 꼴로 계정명을 담으므로, 보이면
#   스크래치 경로가 그림에 들어온 것이다.
# 실제 데이터 막기: 관리 패널이 쓰는 데이터 폴더(GET /api/db/status의 DB 경로)가 --repo 스크래치 복사본의 것이 아니면 찍지
# 않는다(--allow-real-data로만 넘긴다). 시작할 때 SHOTLIST.md '촬영 전 확인' 절을 출력한다.
# 장면(SHOTLIST.md '3차 목록'): 탭 그림만으로는 안 보이는 카드·창을 --shots 이름으로 찍는다(SCENES — 그 칸만 자른다, 둘레 CROP_PAD).
# 장면에 필요한 상태는 먼저 만든다 — 예시 데이터는 seed_shots.py, '문제가 생겼습니다' 카드는 run_manager.py --problem. 미리 듣기 장면은
# TTS 엔진 없이 응답을 무음 WAV로 대신한다(preview_wav — 재생기와 상태 줄은 실제 화면 그대로). 기본 주소는 run_manager.py와 같은
# 포트 3973이다(실제 관리 패널의 3990~4009와 겹치지 않는다).
# EN: Screenshot harness for the manual's control-panel images. Pure helpers (masking config, leak check, target guard) live
#     at module level for pytest; Playwright is imported lazily inside shoot(). Private data is masked in the DOM before each
#     shot — user-data cells by selector, text patterns everywhere, kept masked by a MutationObserver — and a shot fails if a
#     known-private pattern (or the account name in its dashed scratch-folder form) is still visible. Refuses a panel that
#     is not running on a --repo scratch copy unless --allow-real-data, and prints the SHOTLIST pre-shoot checklist first.
#     Scenes (--shots) crop single cards and dialogs; their state comes from seed_shots.py (example data) and
#     run_manager.py --problem (the problem card), and the voice preview is answered with a silent WAV, so no TTS engine
#     is needed.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import functools
import json
import os
import platform
import re
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]          # 이 스크립트가 든 저장소(실제 데이터가 있는 곳)
SHOTLIST = REPO_ROOT / "docs" / "manual" / "SHOTLIST.md"
REMINDER_HEADING = "촬영 전 확인"                         # SHOTLIST.md에서 출력할 절 제목

# 관리 UI 왼쪽 네비게이션 순서(Ui/web/index.html의 button.nav-btn[data-tab] — test_shoot_server가 대조한다)
TABS = [
    "monitoring", "character", "memory", "llm", "ttsfilter",
    "library", "devices", "sql", "update", "about", "logs",
]

# 고급 전용 탭(사이드바 버튼에 data-level="advanced") — '고급 설정 보기'가 꺼진 기본 화면에서는 버튼이 숨어 누를 수 없다.
# 그 탭을 찍는 동안만 '고급 설정 보기'를 켠다(_SHOW_ADVANCED_JS — js/view.js를 ?view= 지정 창에서 불러 스위치 표시까지 켜지고, 저장하지 않는다).
ADVANCED_TABS = {"logs"}

DEFAULT_ACCOUNT = os.environ.get("USERNAME") or os.environ.get("USER") or ""
DEFAULT_COMPUTER = os.environ.get("COMPUTERNAME") or platform.node() or ""

# 탭 기본 화면만으로는 안 보이는 장면 — 하위 탭·모드 전환 뒤에 한 장 더 찍는다.
#   name: 저장 파일 이름 / tab: 먼저 누를 탭 / click: 누를 셀렉터 / js: 실행할 스크립트
# LLM 탭의 API 화면은 저장 없이 폼만 바꾼다(llm.setProviderMode) — 설정 적용을 누르지 않으니
# 사용자 설정은 그대로다. 촬영 뒤 로컬로 되돌린다. 저장된 키의 끝 4자리 힌트(••••xxxx)는 _MASK_JS가 가린다.
EXTRA_SHOTS = [
    {"name": "library-qwen", "tab": "library", "click": "#lib-subtab-qwen"},
    {"name": "library-lora", "tab": "library", "click": "#lib-subtab-lora"},
    {"name": "llm-api", "tab": "llm",
     "js": "async () => { const m = await import('/js/tabs/llm.js'); m.setProviderMode('api'); }",
     "undo": "async () => { const m = await import('/js/tabs/llm.js'); m.setProviderMode('local'); }"},
]

# 촬영 주소 기본값 — 문서 촬영용 관리 서버(run_manager.py DOCS_PORT)의 포트. 실제 관리 패널(3990~4009)·서버 포트(3545·3546·3982·3983·
# 4595)와 겹치지 않는다(test_seed_shots가 대조한다).
DEFAULT_BASE_URL = "http://127.0.0.1:3973"

# 3차 목록 장면(SHOTLIST.md '3차 목록' — 번호 차례, test_shoot_server가 대조한다). 탭 그림만으로는 안 보이는 카드·창이라 그 칸만 자른다.
#   name: 저장 파일 이름 / tab: 먼저 누를 탭(기본 화면 ?view=simple 그대로) / state: 이 장면에 필요한 관리 패널 상태(needs가 없을 때 알린다)
#   needs: 찍기 전에 있어야 하는 칸(셀렉터 — 문서에 붙어 있으면 된다) / steps: 차례로 밟을 걸음 (종류, 셀렉터[, 들어 있어야 할 글]) —
#     click 누르기 · wait 보일 때까지 기다리기 · center 굴려서 칸 가운데로 / settle_ms: 마지막 걸음 뒤 기다림(없으면 700)
#   crop: 자를 칸(여럿이면 모두를 담는 사각형) / fake_wav: 이 주소의 응답을 무음 WAV로 대신한다(preview_wav)
#   viewport_height: 이 장면만 이 높이(CSS 픽셀 — 기본 창은 960)의 창에서 찍고 끝나면 되돌린다(shoot_scene). 대화 상자는 높이가 창의 82%로
#     막혀 본문이 굴러가고, center 걸음이 그 본문까지 굴려 위쪽 안내가 잘린다 — 창이 충분히 크면 본문이 넘치지 않아 칸 안쪽(pre)만 굴러 간다
# 누르는 것은 장면을 여는 버튼뿐이다 — 진단 묶음 미리보기(저장하지 않는다), 접속 코드 [만들기](스크래치 복사본의 data/secrets.json에만 —
# 실제 데이터는 target_problem이 막는다), [미리 듣기](응답을 가로챈다 — 서버에 닿지 않는다). [시작]·[폴더 열기]·다운로드·'켜는 방법'
# 칸은 누르지 않는다(서버를 켜거나 탐색기를 열거나 Windows 시작 프로그램을 바꾼다).
SCENES = [
    {"name": "server-home-setup", "tab": "monitoring",
     "state": "새 데이터 — 필수 파일·대화 모델·캐릭터가 없는 복사본(Lib·Models를 잇지 않는다)에서 띄운 관리 패널",
     "needs": ["#mon-setup:not([hidden])"], "crop": ["#mon-setup"]},
    {"name": "server-home-problem", "tab": "monitoring",
     "state": "run_manager.py --problem out_of_memory 로 띄운 관리 패널",
     "needs": ["#mon-problem:not([hidden])"], "crop": ["#mon-problem"]},
    {"name": "server-diag-bundle", "tab": "monitoring",
     "state": "예시 데이터(seed_shots.py — 개인 설정이 있어야 <설정됨> 가림이 보인다)를 넣고 run_manager.py --problem out_of_memory 로 띄운 관리 패널",
     "needs": ["#mon-problem:not([hidden])"],
     "steps": [("click", "#mon-diag-bundle"), ("wait", "#modal-root .modal"),
               ("click", "#modal-root .bundle-file > summary", "settings.json"),
               ("center", "#modal-root .bundle-file[open] mark", "<설정됨>")],
     "viewport_height": 1300,       # 960에서는 본문이 47~65px 넘쳐 안내 첫 줄이 잘린다(측정) — 1300이면 넘치지 않는다
     "crop": ["#modal-root .modal"]},
    {"name": "server-home-start", "tab": "monitoring", "state": "", "crop": ["#mon-startup"]},
    {"name": "server-devices-code", "tab": "devices",
     "state": "'다른 기기에서 접속 허용'이 저장돼 있고 접속 코드가 꺼진 예시 데이터(seed_shots.py)",
     "needs": ["#mon-allow-remote:checked", "#mon-token-off[hidden]"],
     "steps": [("click", "#mon-token-create"), ("wait", "#mon-token-reveal")],
     "crop": ["#mon-remote"]},
    {"name": "server-auto-backup-export", "tab": "sql", "state": "", "crop": ["#sql-auto-card", "#sql-chat-card"]},
    {"name": "server-character-profiles", "tab": "character",
     "state": "프로필 둘 이상과 '사용 중' 하나가 있는 예시 데이터(seed_shots.py)",
     "needs": ["#ch-profiles .profile-current"], "crop": ["#ch-profiles"]},
    {"name": "server-tts-preview", "tab": "ttsfilter", "state": "", "fake_wav": "**/api/tts/preview",
     "steps": [("click", "#tf-preview-play"), ("wait", "#tf-preview-audio"), ("wait", "#tf-preview-status.log-success")],
     "settle_ms": 1500, "crop": ["#tf-voice-card"]},
    {"name": "server-conversations", "tab": "memory",
     "state": "대화 셋과 '지금 대화'가 있는 예시 데이터(seed_shots.py)",
     "needs": ["#mem-session-grid tbody tr:nth-child(3)"], "crop": ["#mem-sessions-card"]},
]
STEP_KINDS = ("click", "wait", "center")
CROP_PAD = 8          # 장면 그림의 둘레(CSS 픽셀) — 칸 테두리가 그림 끝에 붙지 않게


def replacement_for(lang: str) -> str:
    """그림에 남길 대체 문자열(계정명·경로 속 사용자 폴더 이름) — 문서 언어를 따른다."""
    return "user" if lang == "en" else "사용자"


def contains_account(text: str, account: str) -> bool:
    """account가 남아 있으면 True. account가 비면 검사할 것이 없으므로 False."""
    if not account:
        return False
    return account in text


# 생년월일·컴퓨터 이름 대체값. 사용자 이름은 **가리지 않는다** — 이 프로젝트의 사용자 이름은 공개 개발자명이라
# 신상 노출이 아니고, 가리면 클라이언트 로그 스크린샷(캐릭터가 이름을 부른다)과 어긋난다(사용자 결정 2026-09-16 — 그때 가린 것은
# 계정명·생년월일). 컴퓨터 이름은 캐릭터 앱이 기기 이름으로 보내 홈·기기 연결 탭에 나오므로 함께 가린다(2026-10 관리 패널 개편 뒤).
SAMPLE_BIRTH = "1990-01-01"
SAMPLE_COMPUTER = "MY-PC"
MIN_COMPUTER_LEN = 4      # 이보다 짧은 컴퓨터 이름("PC")은 화면 낱말과 겹쳐 글 전체에서 바꾸지 않는다


def build_terms(lang: str, account: str, user_birth: str, computer: str = "") -> list:
    """페이지 전역에서 바꿀 (원본, 대체) 쌍. 빈 값과 너무 짧은 값은 제외한다.

    긴 문자열부터 바꿔야 짧은 문자열이 긴 문자열의 일부를 먼저 깨뜨리지 않는다.
    """
    terms = []
    if account:
        terms.append((account, replacement_for(lang)))
    if user_birth and len(user_birth) >= 4:
        terms.append((user_birth, SAMPLE_BIRTH))
    if computer and len(computer) >= MIN_COMPUTER_LEN and computer not in (account, SAMPLE_COMPUTER):
        terms.append((computer, SAMPLE_COMPUTER))
    terms.sort(key=lambda pair: len(pair[0]), reverse=True)
    return terms


def leftover_terms(text: str, terms: list) -> list:
    """치환 뒤에도 원본이 남아 있는 항목. 비어 있으면 통과."""
    return [src for src, _ in terms if src and src in text]


# ── 글 모양 규칙 ──────────────────────────────────────────────────────────────
# 규칙은 (source, flags) 쌍이다 — 같은 글자를 파이썬 re(find_leaks·mask_text)와 브라우저 RegExp(_MASK_JS)가 함께 쓴다.
# 그래서 두 엔진이 같게 읽는 문법만 쓴다(이름 묶음·\w 없음, 뒤보기는 한 글자 폭). flags의 g는 브라우저 몫(파이썬 sub는 늘 전부 바꾼다).
_OCTET = r"(?:25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)"
# 점 네 마디 IPv4 — 앞뒤가 숫자·점이면 아니다(버전 10.0.26200.1 같은 긴 점 숫자는 주소로 보지 않는다)
IPV4_PATTERN = (r"(?<![0-9.])(?:" + _OCTET + r"\.){3}" + _OCTET + r"(?![0-9]|\.\d)", "g")
# 가리는 IPv4 — 사설(10/8·172.16/12·192.168/16)·링크 로컬(169.254/16)·CGNAT(100.64/10 — Tailscale 같은 VPN). 공인·루프백은 두되,
# 서버가 알려 준 실제 주소(넣을 주소·연결된 기기)는 대역과 상관없이 가린다(mask_config의 addrMap)
PRIVATE_IPV4_PATTERN = (r"^(?:10\.|172\.(?:1[6-9]|2\d|3[01])\.|192\.168\.|169\.254\.|100\.(?:6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.)", "")
_HEX = r"[0-9A-Fa-f]{1,4}"
# IPv6 — 여덟 마디 전체 또는 ::로 줄인 꼴(끝의 IPv4 표기·%영역 포함). 시각(12:34:56)·MAC(aa:bb:…)은 ::도 여덟 마디도 아니라 아니다
IPV6_PATTERN = (r"(?<![0-9A-Za-z:])(?:" + _HEX + r"(?::" + _HEX + r"){7}|(?:" + _HEX + r"(?::" + _HEX + r"){0,6})?::(?:"
                + _HEX + r"(?::" + _HEX + r"){0,6})?)(?::" + _OCTET + r"(?:\." + _OCTET + r"){3})?(?:%[0-9A-Za-z_.-]+)?"
                r"(?![0-9A-Za-z:]|\.\d)", "g")
IPV6_KEEP = ("::", "::1", "0:0:0:0:0:0:0:0", "0:0:0:0:0:0:0:1")     # 모든 주소·루프백 — 개인정보가 아니라 둔다
# 키·접속 코드 힌트(서버 secrets.mask — ••••와 끝 네 글자) → 끝 글자도 •로. 앞이 •면 아니다 — 가린 ••••••••에 글이 바로 붙어
# 보여도(인라인 칸 둘이 이어진 화면 글) 힌트로 다시 잡지 않는다
HINT_PATTERN = (r"(?<!•)(••••)[^\s•()]{1,4}", "g")
HINT_MASK = "••••"
# 경로 속 사용자 폴더 이름 — OpenMascotAI_Server/Ui/web/js/redact.js USER_DIR_PATTERNS와 같은 글자(첫 묶음은 남길 앞부분, \x5c는
# 역슬래시 — test_shoot_server가 대조한다). 이름 자리는 replacement_for(lang)로 바꾼다
USER_DIR_PATTERNS = (
    (r"""([A-Za-z]:[\x5c/]{1,2}Users[\x5c/]{1,2})(?:[^\x5c/:*?"<>|\r\n]{1,64}(?=[\x5c/])|[^\x5c/\s:*?"'<>|]+)""", "gi"),
    (r"""(/(?:home|Users)/)[^/\s:*?"'<>|]+""", "g"),
)

# 예시 주소 — 첫 값은 화면 문구와 설명서가 예로 드는 주소(192.168.0.10)다. 예시와 같은 실제 주소는 그대로 둔다(가려도 같은 글자)
SAMPLE_IPV4 = tuple(f"192.168.0.{n}" for n in range(10, 18))
SAMPLE_IPV6 = tuple(f"2001:db8::{n}" for n in range(10, 18))   # 문서용 대역(RFC 3849)


@functools.lru_cache(maxsize=None)
def _rx(source: str, flags: str = "") -> re.Pattern:
    """(source, flags) 규칙을 파이썬 re로 — flags의 i만 뜻이 있다."""
    return re.compile(source, re.IGNORECASE if "i" in flags else 0)


def is_private_ipv4(address: str) -> bool:
    """가리는 대역(PRIVATE_IPV4_PATTERN)의 IPv4인가 — 점 네 마디 모양인지는 부르는 쪽(IPV4_PATTERN)이 본다."""
    return bool(_rx(*PRIVATE_IPV4_PATTERN).search(str(address)))


def _kept_address(address: str) -> bool:
    """가리지 않는 주소 — 예시 주소, 모든 주소·루프백(0.0.0.0·127.x·::·::1), localhost."""
    a = str(address or "").strip()
    return (a in SAMPLE_IPV4 or a in SAMPLE_IPV6 or a.lower() in IPV6_KEEP or a.lower() == "localhost"
            or a == "0.0.0.0" or a.startswith("127."))


# ── 칸별 예시 ──────────────────────────────────────────────────────────────────
# 기억 목록 '내용' 칸 예시 — 차례는 목록의 분류 차례(취향 → 관계 → 약속·일정 — Core/memory/facts.FACT_CATEGORIES)와 같다. 예시 데이터
# (seed_shots.py)가 이 글을 그 분류로 넣으므로 가린 뒤에도 글과 분류 칸이 맞는다(실제 데이터로 찍을 때는 분류와 상관없이 덮는다).
MEMORY_SAMPLES = {
    "ko": [
        "사용자는 매운 음식을 좋아하지 않는다.",
        "사용자가 기르는 고양이 이름은 복실이다.",
        "사용자는 다음 달 3일에 이사할 예정이다.",
    ],
    "en": [
        "The user does not like spicy food.",
        "The user's cat is named Mochi.",
        "The user is moving house on the 3rd of next month.",
    ],
}
# 기억 목록에서 내용 열을 찾는 머리글 — memory.js renderGrid의 t("내용")과 en.json의 그 번역(test_shoot_server가 대조한다)
CONTENT_HEADERS = {"ko": "내용", "en": "Content"}
# 대화 목록 제목 예시 — 목록 차례(최근 것부터). 예시 데이터(seed_shots.py)는 첫째를 '지금 대화'로 넣는다
SESSION_SAMPLES = {
    "ko": ["주말 계획", "저녁 메뉴 고르기", "여행 준비"],
    "en": ["Weekend plans", "Picking dinner", "Getting ready for a trip"],
}
NOTE_SAMPLES = {
    "ko": "고양이 이름은 복실이다. 매운 음식은 잘 못 먹는다.",
    "en": "My cat is called Mochi. I can't handle spicy food.",
}
# 넣을 주소 줄의 어댑터 이름 — 윈도우 기본 이름(VPN 이름 같은 고유 이름 대신)
ADAPTER_SAMPLES = {"ko": ["Wi-Fi", "이더넷", "이더넷 2"], "en": ["Wi-Fi", "Ethernet", "Ethernet 2"]}
# 연결된 기기 이름(캐릭터 앱이 보내는 컴퓨터 이름) — 첫 값은 이 컴퓨터 이름의 대체값과 같다
DEVICE_SAMPLES = (SAMPLE_COMPUTER, "MY-LAPTOP", "LIVING-ROOM-PC")
# 기록 창(창 id → (색 클래스, 줄)) — 서버 기록은 서버가 실제로 찍는 꼴의 예시 줄. 서버 기록은 화면 언어와 상관없이 한국어로 찍힌다.
# 대화 모델 기록(대화)·기억 '처리 기록'(뽑은 기억)은 비운다
LOG_SAMPLES = {
    "log-system": [
        ("log-info", "[12:00:01][system][INFO] llama-server 바이너리 준비 중... (수동으로 아카이브만 둔 경우 첫 기동 시 해제로 수십 초 걸릴 수 있습니다)"),
        ("log-info", "[12:00:02][system][INFO] [LLM] 프로세스 시작됨 (Vulkan)"),
        ("log-info", "[12:00:02][system][INFO] TTS 끄기 설정: TTS 서버 기동을 건너뜁니다."),
        ("log-info", "[12:00:02][system][INFO] 음성인식 끄기 설정: ASR 서버 기동을 건너뜁니다."),
        ("log-info", "[12:00:03][system][INFO] [Main] 프로세스 시작됨"),
        ("log-info", "[12:00:05][system][INFO] [2026-01-01 12:00:05] [main] INFO:     Uvicorn running on http://127.0.0.1:3545 (Press CTRL+C to quit)"),
    ],
    "log-llm": [],
    "mem-log": [],
}
# [만들기] 직후 한 번 보이는 새 접속 코드(기기 연결 탭 #mon-token-value) 자리에 넣을 예시 — 실제 코드와 같은 32자(영문·숫자·-)
CODE_SAMPLE = "example-code-for-the-manual-0001"
MIN_NAME_LEN = 6         # 서버가 알려 준 이름(어댑터·기기)은 이 길이부터 남았는지 본다 — 짧은 이름("VPN")은 화면 문구와 겹친다


def assign_samples(addresses) -> tuple:
    """실제 주소 → 예시 주소 [[실제, 예시], …]와 IPv4·IPv6 예시를 몇 개 썼는지 (쌍, n4, n6). 나온 순서대로, 같은 주소는 한 번.
    가리지 않는 주소(_kept_address)는 뺀다."""
    pairs, n4, n6, seen = [], 0, 0, set()
    for raw in addresses:
        address = str(raw or "").strip()
        if not address or address in seen or _kept_address(address):
            continue
        seen.add(address)
        if ":" in address:
            pairs.append([address, SAMPLE_IPV6[n6 % len(SAMPLE_IPV6)]])
            n6 += 1
        else:
            pairs.append([address, SAMPLE_IPV4[n4 % len(SAMPLE_IPV4)]])
            n4 += 1
    return pairs, n4, n6


def known_addresses(config: dict, runtime: dict) -> list:
    """서버가 알려 준 실제 주소 — GET /api/config의 LAN_ADDRESSES(넣을 주소)와 GET /api/server/runtime의 client_list host(연결된 기기).
    가리지 않는 주소(이 컴퓨터에서 붙은 기기의 루프백 등 — _kept_address)는 뺀다. 나온 순서대로, 같은 주소는 한 번."""
    out = []
    for item in (config or {}).get("LAN_ADDRESSES") or []:
        if isinstance(item, dict) and item.get("address"):
            out.append(str(item["address"]).strip())
    for client in (runtime or {}).get("client_list") or []:
        if isinstance(client, dict) and client.get("host"):
            out.append(str(client["host"]).strip())
    return [a for a in dict.fromkeys(out) if a and not _kept_address(a)]


def known_names(config: dict, runtime: dict) -> list:
    """서버가 알려 준 이름(어댑터 이름·기기 이름) 가운데 남았는지 볼 것 — MIN_NAME_LEN보다 짧거나 예시 이름 안에 드는 것(Wi-Fi·
    Ethernet 2 같은 기본 이름 — 가려도 같은 글자)은 뺀다. 이름은 칸 단위로 가리고, 이 목록은 찍기 전 확인에만 쓴다."""
    names = [str(item.get("interface") or "") for item in (config or {}).get("LAN_ADDRESSES") or [] if isinstance(item, dict)]
    names += [str(c.get("name") or "") for c in (runtime or {}).get("client_list") or [] if isinstance(c, dict)]
    vocab = [*DEVICE_SAMPLES, *(name for names_ in ADAPTER_SAMPLES.values() for name in names_)]
    return sorted({n for n in names if len(n) >= MIN_NAME_LEN and not any(n in v for v in vocab)})


def mask_config(lang: str, terms: list, addresses=()) -> dict:
    """_MASK_JS에 넘길 설정 — 바꿀 글(terms — build_terms), 글 모양 규칙, 칸별 예시, 서버가 알려 준 실제 주소의 예시(addrMap —
    나온 순서대로 미리 정해 두어 같은 주소는 어느 화면에서나 같은 예시가 된다)."""
    addr_map, n4, n6 = assign_samples(addresses)
    return {
        "terms": [[src, dst] for src, dst in terms],
        "userName": replacement_for(lang),
        "userDirs": [list(p) for p in USER_DIR_PATTERNS],
        "ipv4": list(IPV4_PATTERN), "private4": list(PRIVATE_IPV4_PATTERN), "ipv6": list(IPV6_PATTERN),
        "ipv4Samples": list(SAMPLE_IPV4), "ipv6Samples": list(SAMPLE_IPV6), "ipv6Keep": list(IPV6_KEEP),
        "addrMap": addr_map, "addrSeed4": n4, "addrSeed6": n6,
        "hint": list(HINT_PATTERN), "hintMask": HINT_MASK,
        "contentHeaders": sorted(set(CONTENT_HEADERS.values())),
        "memorySamples": MEMORY_SAMPLES.get(lang, MEMORY_SAMPLES["ko"]),
        "sessionSamples": SESSION_SAMPLES.get(lang, SESSION_SAMPLES["ko"]),
        "noteSample": NOTE_SAMPLES.get(lang, NOTE_SAMPLES["ko"]),
        "adapterSamples": ADAPTER_SAMPLES.get(lang, ADAPTER_SAMPLES["ko"]),
        "deviceSamples": list(DEVICE_SAMPLES),
        "codeSample": CODE_SAMPLE,
        "logSamples": {pane: [list(line) for line in lines] for pane, lines in LOG_SAMPLES.items()},
    }


def new_mask_state(cfg: dict) -> dict:
    """mask_text가 여러 글에 걸쳐 쓰는 주소 표 — _MASK_JS가 창(window.__omaShotMask)에 두는 것과 같다."""
    return {"map": dict(cfg["addrMap"]), "n4": cfg["addrSeed4"], "n6": cfg["addrSeed6"]}


def _sample_address(state: dict, cfg: dict, real: str, six: bool) -> str:
    """실제 주소의 예시 — 처음 보는 주소는 다음 예시를 받는다(예시가 모자라면 처음부터 다시)."""
    if real not in state["map"]:
        key, samples = ("n6", cfg["ipv6Samples"]) if six else ("n4", cfg["ipv4Samples"])
        state["map"][real] = samples[state[key] % len(samples)]
        state[key] += 1
    return state["map"][real]


def mask_text(text: str, cfg: dict, state: dict | None = None) -> str:
    """_MASK_JS의 swap()과 같은 순서·규칙으로 글 하나를 바꾼다(브라우저 없이 규칙을 시험하는 test_shoot_server가 쓴다).
    순서: 바꿀 글(긴 것부터) → 경로 속 사용자 폴더 → IPv6(끝의 IPv4 표기를 먼저 먹는다) → IPv4 → 키 힌트."""
    if state is None:
        state = new_mask_state(cfg)
    out = str(text or "")
    for src, dst in cfg["terms"]:
        if src and src in out:
            out = out.replace(src, dst)
    for source, flags in cfg["userDirs"]:
        out = _rx(source, flags).sub(lambda m: m.group(1) + cfg["userName"], out)
    keep6 = {a.lower() for a in cfg["ipv6Keep"]}
    out = _rx(*cfg["ipv6"]).sub(
        lambda m: m.group(0) if m.group(0).lower() in keep6 or m.group(0) in cfg["ipv6Samples"]
        else _sample_address(state, cfg, m.group(0), True), out)
    private = _rx(*cfg["private4"])
    out = _rx(*cfg["ipv4"]).sub(
        lambda m: m.group(0) if m.group(0) in cfg["ipv4Samples"] or not (private.search(m.group(0)) or m.group(0) in state["map"])
        else _sample_address(state, cfg, m.group(0), False), out)
    return _rx(*cfg["hint"]).sub(lambda m: m.group(1) + cfg["hintMask"], out)


def find_leaks(text: str, terms, placeholder: str, addresses=(), names=()) -> list:
    """화면 글(text)에 남은 알려진 개인정보 — 빈 목록이면 통과. terms는 (원본, 대체) 쌍(원본이 글자 그대로 남았나 — 계정명·생년월일·
    컴퓨터 이름 — 경로 속에도 들어간다), names는 서버가 알려 준 이름(어댑터·기기 — known_names)으로 낱말 전체로만 찾는다(다른 낱말 안에 든
    같은 글자 — 예: 정보 탭의 개발자 이름 안 — 는 그 이름이 아니다), 경로 속 사용자 폴더 이름은 placeholder가 아니면, IPv4는 가리는 대역이거나
    서버가 알려 준 주소(addresses)면, IPv6는 모든 주소·루프백·예시가 아니면, 키 힌트는 끝 글자가 보이면."""
    found = leftover_terms(text, terms)
    found += [name for name in names
              if name and re.search(r"(?<![0-9A-Za-z])" + re.escape(name) + r"(?![0-9A-Za-z])", text)]
    for source, flags in USER_DIR_PATTERNS:
        for m in _rx(source, flags).finditer(text):
            if m.group(0)[len(m.group(1)):] != placeholder:
                found.append(m.group(0))
    known = {str(a) for a in addresses}
    for m in _rx(*IPV4_PATTERN).finditer(text):
        address = m.group(0)
        if not _kept_address(address) and (is_private_ipv4(address) or address in known):
            found.append(address)
    for m in _rx(*IPV6_PATTERN).finditer(text):
        address = m.group(0)
        if not _kept_address(address):
            found.append(address)
    found += [m.group(0) for m in _rx(*HINT_PATTERN).finditer(text)]
    return list(dict.fromkeys(found))


# ── 찍어도 되는 대상인가 ────────────────────────────────────────────────────────
def shotlist_reminder(markdown: str) -> str:
    """SHOTLIST.md의 '촬영 전 확인' 절 — 그 제목 줄부터 다음 제목 앞까지. 없으면 ""."""
    out = []
    for line in str(markdown).splitlines():
        if line.startswith("#"):
            if out:
                break
            if REMINDER_HEADING in line:
                out.append(line)
            continue
        if out:
            out.append(line)
    return "\n".join(out).strip()


def reminder_text(path: Path = SHOTLIST) -> str:
    """촬영 전에 출력할 글 — SHOTLIST.md '촬영 전 확인' 절. 읽지 못하면 그 파일을 보라는 한 줄."""
    try:
        section = shotlist_reminder(path.read_text(encoding="utf-8"))
    except OSError:
        section = ""
    return section or f"[{REMINDER_HEADING}] {path} 의 '{REMINDER_HEADING}' 절을 먼저 읽으세요."


def _norm(path) -> str:
    """경로 비교용 — 절대·실제 경로(정션 풀기), 윈도우는 대소문자·구분자 무시."""
    return os.path.normcase(os.path.realpath(str(path)))


def target_problem(db_path: str, repo: str | None, allow_real_data: bool, real_root: Path = REPO_ROOT) -> str | None:
    """이 관리 패널을 찍어도 되는가 — 문제면 사유 한 줄, 괜찮으면 None. db_path는 관리 패널이 쓰는 DB 파일(GET /api/db/status의
    path — 서버 폴더/data/lucia.db). 실제 데이터(real_root의 OpenMascotAI_Server/data)는 --allow-real-data 없이는 찍지 않고,
    그 밖의 데이터도 --repo로 준 스크래치 복사본의 data 폴더일 때만 찍는다(어느 데이터인지 모르면 찍지 않는다)."""
    if allow_real_data:
        return None
    if not db_path:
        return "관리 패널에 닿지 못했거나 데이터 경로를 알려 주지 않았습니다(GET /api/db/status) — 어느 데이터인지 몰라 찍지 않습니다"
    served = _norm(Path(db_path).parent)
    if served == _norm(Path(real_root) / "OpenMascotAI_Server" / "data"):
        return ("이 저장소의 실제 데이터(OpenMascotAI_Server/data)로 띄운 관리 패널입니다 — 스크래치 복사본에서 띄우고 --repo를 주세요"
                " (실제 데이터로 찍으려면 --allow-real-data)")
    if not repo:
        return ("--repo <스크래치 복사본>을 주세요 — 그 복사본에서 띄운 관리 패널인지 확인합니다"
                " (실제 데이터로 찍으려면 --allow-real-data)")
    if _norm(repo) == _norm(real_root):
        return "--repo가 이 저장소입니다 — OpenMascotAI_Server/와 scripts/docs/를 복사한 스크래치 폴더를 주세요"
    if served != _norm(Path(repo) / "OpenMascotAI_Server" / "data"):
        return f"관리 패널이 --repo 복사본의 데이터를 쓰지 않습니다(쓰는 곳: {Path(db_path).parent}) — 복사본의 scripts/docs/run_manager.py로 띄우세요"
    return None


def served_db_path(base_url: str) -> str:
    """관리 패널이 쓰는 DB 파일 경로(GET /api/db/status의 path) — 닿지 못하면 "". 프록시 설정을 타지 않는다(루프백)."""
    import urllib.request
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
    try:
        with opener.open(base_url.rstrip("/") + "/api/db/status", timeout=10) as resp:
            data = json.loads(resp.read().decode("utf-8"))
    except Exception:       # 연결 실패·JSON 아님 — 어느 데이터인지 모른다(target_problem이 막는다)
        return ""
    return str(data.get("path") or "") if isinstance(data, dict) else ""


# ── 장면(3차 목록) ─────────────────────────────────────────────────────────────
def select_shots(names) -> tuple:
    """--shots 이름들 → (탭 그림을 찍는가, 찍을 장면 — SCENES 차례). tabs는 사이드바 탭(TABS)과 EXTRA_SHOTS 묶음이다(비면 tabs).
    모르는 이름이면 ValueError(찍을 수 있는 이름을 함께 알린다)."""
    wanted = list(names or ["tabs"])
    known = [scene["name"] for scene in SCENES]
    unknown = [name for name in wanted if name != "tabs" and name not in known]
    if unknown:
        raise ValueError(f"모르는 그림 이름 {unknown} — tabs 또는 {known}")
    return "tabs" in wanted, [scene for scene in SCENES if scene["name"] in wanted]


def account_variants(account: str) -> list:
    """계정명의 다른 꼴 — 가리지 않고, 화면에 보이면 찍지 않는다(find_leaks가 잡는다). 밑줄을 '-'로 바꾼 꼴: 스크래치 폴더 이름
    (…-Users-<계정>-Documents-…)이 계정명을 이 꼴로 담으므로, 보이면 스크래치 경로가 그림에 들어온 것이다. 꼴이 같으면 빈 목록."""
    dashed = str(account or "").replace("_", "-")
    return [dashed] if dashed and dashed != account else []


def union_box(boxes, viewport: dict, pad: int = CROP_PAD) -> dict:
    """자를 사각형 — 칸 사각형들(bounding_box — 창 기준 CSS 픽셀 {x, y, width, height})을 모두 담고 둘레 pad를 더한다. 둘레는 창 끝에서
    자르고, 칸이 없거나(None) 창 밖에 걸치면 ValueError — 굴린 뒤에도 다 보이지 않는 장면을 그대로 찍으면 잘린 그림이 된다."""
    if not boxes or any(box is None for box in boxes):
        raise ValueError("자를 칸이 화면에 없다")
    left = min(box["x"] for box in boxes)
    top = min(box["y"] for box in boxes)
    right = max(box["x"] + box["width"] for box in boxes)
    bottom = max(box["y"] + box["height"] for box in boxes)
    if left < 0 or top < 0 or right > viewport["width"] or bottom > viewport["height"]:
        raise ValueError(f"자를 칸이 창 밖에 걸친다 — ({left:.0f}, {top:.0f})~({right:.0f}, {bottom:.0f}), "
                         f"창 {viewport['width']}x{viewport['height']}")
    x0, y0 = max(0, left - pad), max(0, top - pad)
    x1, y1 = min(viewport["width"], right + pad), min(viewport["height"], bottom + pad)
    return {"x": x0, "y": y0, "width": x1 - x0, "height": y1 - y0}


def preview_wav(seconds: float = 6.0, rate: int = 16000) -> bytes:
    """미리 듣기 장면의 응답 — 무음 WAV(16비트 모노). TTS 엔진 없이 재생기가 '재생 중'으로 보이게 하는 대역이다(소리는 그림에 남지
    않는다). 찍는 동안 끝나지 않게 몇 초로 둔다."""
    import io
    import wave
    buf = io.BytesIO()
    with wave.open(buf, "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(rate)
        out.writeframes(bytes(2 * int(seconds * rate)))
    return buf.getvalue()


# ── 촬영부 ────────────────────────────────────────────────────────────────────
# Playwright는 여기서만 쓴다 — 최상위 import 하면 conda 환경의 pytest가 깨진다.

# 가리기(칸 + 글 모양)와 다시 가리기(MutationObserver). cfg는 mask_config의 결과이고, 같은 창에서 다시 부르면 같은 표를 이어 쓴다.
# 돌려주는 값: {misses(가리지 못한 칸 — 있으면 촬영 중단), memory·sessions(바꾼 행 수), note, addresses, devices, logs, code}.
# 모든 쓰기는 값이 다를 때만 한다 — 다시 가려도 바뀌는 것이 없어 MutationObserver가 멈춘다.
_MASK_JS = r"""(cfg) => {
  const st = window.__omaShotMask || (window.__omaShotMask = { map: new Map(cfg.addrMap), n4: cfg.addrSeed4, n6: cfg.addrSeed6 });
  st.cfg = cfg;
  if (!st.run) {
    st.run = () => {
      const c = st.cfg;
      const rx = ([source, flags]) => new RegExp(source, flags);
      const userDirs = c.userDirs.map(rx);
      const v6 = rx(c.ipv6), v4 = rx(c.ipv4), private4 = rx(c.private4), hint = rx(c.hint);
      const keep6 = new Set(c.ipv6Keep.map((a) => a.toLowerCase()));
      const kept = (a) => c.ipv4Samples.includes(a) || c.ipv6Samples.includes(a) || keep6.has(a.toLowerCase());
      const sample = (real, six) => {
        if (!st.map.has(real)) {
          const list = six ? c.ipv6Samples : c.ipv4Samples;
          st.map.set(real, list[(six ? st.n6++ : st.n4++) % list.length]);
        }
        return st.map.get(real);
      };
      // 글 모양 — mask_text(파이썬)와 같은 순서·규칙
      const swap = (s) => {
        let out = s;
        for (const [src, dst] of c.terms) if (src && out.includes(src)) out = out.split(src).join(dst);
        for (const r of userDirs) out = out.replace(r, (m, head) => head + c.userName);
        out = out.replace(v6, (m) => (kept(m) ? m : sample(m, true)));
        out = out.replace(v4, (m) => (kept(m) || !(private4.test(m) || st.map.has(m)) ? m : sample(m, false)));
        return out.replace(hint, (m, dots) => dots + c.hintMask);
      };
      const setText = (el, text) => { if (el.textContent !== text) el.textContent = text; };
      const setAttr = (el, name, text) => { if (el.getAttribute(name) !== text) el.setAttribute(name, text); };
      const pick = (list, i) => list[i % list.length];
      const report = { misses: [], memory: 0, sessions: 0, note: false, addresses: 0, devices: 0, logs: 0, code: false };

      // 1) 기억 목록 — '내용' 열을 머리글 글자로 찾는다. 못 찾았는데 기억 줄이 있으면 찍지 않는다(misses)
      for (const table of document.querySelectorAll('#mem-grid table')) {
        const heads = [...table.querySelectorAll('thead th')].map((th) => th.textContent.trim());
        const col = heads.findIndex((h) => c.contentHeaders.includes(h));
        for (const tr of table.querySelectorAll('tbody tr')) {
          if (tr.cells.length < 2) continue;                       // "아직 기억이 없습니다" 한 칸 줄
          const cell = col >= 0 ? tr.cells[col] : null;
          if (!cell) { report.misses.push('#mem-grid: no content column in ' + JSON.stringify(heads)); break; }
          const text = pick(c.memorySamples, report.memory++);
          const input = cell.querySelector('input, textarea');       // 고치는 줄
          const old = input ? input.value : cell.textContent;
          if (input) { if (input.value !== text) input.value = text; } else setText(cell, text);
          if (cell.hasAttribute('title')) setAttr(cell, 'title', text);
          // [수정]·[삭제]의 화면 낭독 이름("'내용 앞 40자' 수정")에도 내용이 들어 있다
          const oldHead = old.slice(0, 40), newHead = text.slice(0, 40);
          if (!oldHead || oldHead === newHead) continue;
          for (const el of tr.querySelectorAll('[aria-label]')) {
            const v = el.getAttribute('aria-label');
            if (v.includes(oldHead)) setAttr(el, 'aria-label', v.split(oldHead).join(newHead));
          }
        }
        // 내용 열 밖에 사용자 데이터 칸이 생겼다(열을 더했는데 여기를 고치지 않았다) — 찍지 않는다
        for (const td of table.querySelectorAll('td[data-user-text]')) {
          if (!c.memorySamples.includes(td.textContent)) report.misses.push('#mem-grid: user-data cell outside the content column');
        }
      }

      // 2) 대화 목록 제목(손으로 붙인 제목 칸 — data-user-text). 줄의 풍선·버튼 이름에도 제목이 들어 있다
      for (const tr of document.querySelectorAll('#mem-session-grid tbody tr')) {
        const name = tr.querySelector('[data-user-text]');
        if (!name) continue;
        const text = pick(c.sessionSamples, report.sessions++);
        const old = name.textContent;
        if (old === text) continue;
        setText(name, text);
        for (const el of tr.querySelectorAll('[title], [aria-label]')) {
          for (const attr of ['title', 'aria-label']) {
            const v = el.getAttribute(attr);
            if (v && old && v.includes(old)) setAttr(el, attr, v.split(old).join(text));
          }
        }
      }
      // 데이터 탭 '대화 내보내기'의 대화 고르기 — "#번호 제목 · 기록 수"에서 제목만(chat_export.js)
      let picked = 0;
      for (const opt of document.querySelectorAll('#sql-chat-session option')) {
        if (!opt.value) continue;                                  // '전체'
        const text = pick(c.sessionSamples, picked++);
        const m = opt.textContent.match(/^(#\S+ )(.*)( · \d+)$/);
        setText(opt, m ? m[1] + text + m[3] : text);
      }

      // 3) '직접 남기는 기억' 글 상자(사용자가 적은 글)와 글자 수
      const note = document.getElementById('mem-note');
      if (note && note.value) {
        if (note.value !== c.noteSample) note.value = c.noteSample;
        const count = document.getElementById('mem-note-count');
        if (count) setText(count, count.textContent.replace(/^\d+/, String(c.noteSample.length)));
        report.note = true;
      }

      // 4) 기기 연결 — 캐릭터 앱에 넣을 주소(이 PC의 주소 — 정해 둔 받을 주소면 이름일 수도 있다)와 어댑터 이름(VPN 이름 포함)
      for (const row of document.querySelectorAll('#dev-addresses .dev-address')) {
        const addr = row.querySelector('code[data-user-text]');
        if (addr && addr.textContent && !kept(addr.textContent)) setText(addr, sample(addr.textContent, addr.textContent.includes(':')));
        const iface = row.querySelector('span[data-user-text]');
        if (iface && iface.textContent) setText(iface, pick(c.adapterSamples, report.addresses));
        report.addresses++;
      }

      // 5) 연결된 기기(기기 연결 탭)·'연결된 캐릭터 앱:' 줄(홈) — 기기가 보낸 이름(대개 컴퓨터 이름)이나 접속 주소
      for (const name of document.querySelectorAll('#dev-clients .dev-client > [data-user-text]')) {
        setText(name, pick(c.deviceSamples, report.devices++));
      }
      let homeItem = 0;
      for (const item of document.querySelectorAll('#mon-clients .mon-client[data-user-text]')) {
        const tail = (item.textContent.match(/ \([^()]*\)$/) || [''])[0];   // " (이 컴퓨터)"는 우리 글 — 남긴다
        setText(item, pick(c.deviceSamples, homeItem++) + tail);
      }

      // 6) 기록 창 — 서버 기록은 예시 줄로, 대화 모델 기록·기억 처리 기록은 비운다(대화·만든 문장·경로·기기 이름이 실린다)
      for (const [id, lines] of Object.entries(c.logSamples)) {
        const pane = document.getElementById(id);
        if (!pane || !pane.childNodes.length) continue;              // 빈 창은 그대로
        const same = pane.childNodes.length === lines.length && pane.children.length === lines.length
          && lines.every(([css, text], i) => pane.children[i].className === css && pane.children[i].textContent === text);
        if (same) continue;
        pane.replaceChildren(...lines.map(([css, text]) => {
          const div = document.createElement('div');
          div.className = css;
          div.textContent = text;
          return div;
        }));
        report.logs++;
      }

      // 7) 기기 연결 — [만들기] 직후 한 번 보이는 새 접속 코드(입력 칸 값 — 글 모양 규칙이 모르는 모양이라 칸째 예시로)
      const code = document.getElementById('mon-token-value');
      if (code && code.value && code.value !== c.codeSample) { code.value = c.codeSample; report.code = true; }

      // 8) 글 모양 — 페이지 전체 글, 입력값·자리 글, 풍선(title)·화면 낭독 이름(aria-label)
      const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
      const nodes = [];
      while (walker.nextNode()) nodes.push(walker.currentNode);
      for (const n of nodes) {
        const v = n.nodeValue;
        if (!v) continue;
        const w = swap(v);
        if (w !== v) n.nodeValue = w;
      }
      for (const el of document.querySelectorAll('input, textarea')) {
        if (el.value) { const w = swap(el.value); if (w !== el.value) el.value = w; }
        if (el.placeholder) { const w = swap(el.placeholder); if (w !== el.placeholder) el.placeholder = w; }
      }
      for (const attr of ['title', 'aria-label']) {
        for (const el of document.querySelectorAll(`[${attr}]`)) {
          const v = el.getAttribute(attr);
          const w = swap(v);
          if (w !== v) el.setAttribute(attr, w);
        }
      }
      return report;
    };
    // 페이지가 칸을 다시 그리거나 기록 줄을 붙이면 화면에 그려지기 전(마이크로태스크)에 다시 가린다
    new MutationObserver(() => {
      try { st.run(); } catch (err) { console.warn('[shoot] mask failed', err); }
    }).observe(document.body, { subtree: true, childList: true, characterData: true,
                                attributes: true, attributeFilter: ['title', 'aria-label', 'placeholder'] });
  }
  return st.run();
}"""

# 캐릭터 탭에 들어 있는 실제 사용자 정보를 읽어 온다 — 이 값들을 페이지 전역 치환 대상으로 삼는다.
_READ_USER_JS = """() => ({
  name: document.getElementById('ch-user-name')?.value || '',
  birth: document.getElementById('ch-user-birth')?.value || '',
})"""

# 가림이 칸 값을 바꾸면 미적용 설정(dirty.js — [설정 적용]의 '변경 있음'·[변경 취소]·탭 점)과 저장하지 않은 입력(unsaved.js — 탭 점,
# 다른 탭으로 갈 때 묻는 창)으로 잡힌다. 설명서 그림에 그 표시가 찍히거나 묻는 창이 탭 이동을 막으면 안 되므로, 이 촬영 창에서만 두
# 판정을 끈다(release — 페이지를 떠날 때 쓰는 그 함수. 아무것도 저장하지 않으니 사용자 설정·데이터는 그대로다).
_QUIET_EDITS_JS = """async () => {
  const dirty = await import('/js/dirty.js');
  const unsaved = await import('/js/unsaved.js');
  dirty.release();
  unsaved.release();
}"""

# 고급 전용 탭을 찍는 동안만 '고급 설정 보기'를 켜고 끈다(ADVANCED_TABS) — 관리 패널이 쓰는 js/view.js의 setAdvanced를 그대로 불러
# <body>.show-advanced뿐 아니라 사이드바 스위치(#view-btn)도 켜진 모습으로 찍힌다. set_language가 연 ?view= 지정 창에서는 view.js가
# 저장하지 않으므로 사용자 설정은 그대로다 — 지정 창이 아니면 저장될 테니 던져서 촬영을 멈춘다. 끄면 oma:view-changed로 main.js가
# 고급 전용 탭을 보던 화면을 모니터링으로 옮긴다(다음 장면이 탭 버튼을 누르므로 상관없다).
_SHOW_ADVANCED_JS = """async (on) => {
  if (!['simple', 'advanced'].includes(new URLSearchParams(location.search).get('view'))) throw new Error('not a ?view= pinned window - would be saved');
  const v = await import('/js/view.js');
  await v.setAdvanced(on);
}"""

# 화면에 실제로 보이는(또는 풍선·화면 낭독기로 읽히는) 문자열을 한 덩어리로 모은다 — page.content()는 input의 value
# 프로퍼티 변경을 반영하지 않아서 그것만으로는 검사가 샌다. 드롭다운 항목 글도 넣는다.
_VISIBLE_JS = r"""() => {
  const parts = [document.body.innerText];
  for (const el of document.querySelectorAll('input, textarea')) parts.push(el.value || '', el.placeholder || '');
  for (const el of document.querySelectorAll('option')) parts.push(el.textContent || '');
  for (const attr of ['title', 'aria-label']) {
    for (const el of document.querySelectorAll(`[${attr}]`)) parts.push(el.getAttribute(attr) || '');
  }
  return parts.join('\n');
}"""


def shot_url(base_url: str) -> str:
    """촬영 주소 — 주소창 ?view=simple로 이 창에서만 기본 화면(고급 항목 숨김)을 고정한다. 저장되지 않는다(js/view.js)."""
    return base_url.rstrip("/") + "/?view=simple"


def set_language(page, base_url: str, lang: str) -> None:
    """관리 패널 UI 언어를 바꾸고 기본 화면 주소로 다시 읽는다. 언어는 data/ui_prefs.json에 저장된다(촬영 뒤 되돌린다)."""
    page.request.put(f"{base_url}/api/ui-language", data={"language": lang})
    page.goto(shot_url(base_url), wait_until="networkidle")


def read_language(page, base_url: str) -> str:
    return page.request.get(f"{base_url}/api/ui-language").json().get("language", "")


def read_json(page, url: str) -> dict:
    """GET url의 JSON — 실패하면 {}(가림은 글 모양 규칙으로 계속한다)."""
    try:
        resp = page.request.get(url)
        data = resp.json() if resp.ok else {}
    except Exception:
        return {}
    return data if isinstance(data, dict) else {}


def mask_and_check(page, cfg: dict, watch: list, placeholder: str, addresses: list, where: str, names=()) -> dict:
    """가린 뒤(_MASK_JS) 화면 글에 알려진 개인정보(find_leaks — names는 낱말 전체로)가 남았는지 본다 — 가리지 못한 칸이나 남은 것이
    있으면 RuntimeError."""
    report = page.evaluate(_MASK_JS, cfg)
    if report.get("misses"):
        raise RuntimeError(f"{where}: 가리지 못한 칸이 있다 {report['misses']} — 촬영 중단")
    leaks = find_leaks(page.evaluate(_VISIBLE_JS), watch, placeholder, addresses, names)
    if leaks:
        raise RuntimeError(f"{where}에 개인정보가 남아 있다 {leaks} — 촬영 중단")
    return report


# 장면의 자를 첫 칸을 그 탭 영역(.tab.active — 본문은 그 안에서만 굴러가고 창 밖은 찍히지 않는다) 위쪽에서 24px 아래로 굴린다.
# 탭 밖(떠 있는 대화 상자)이면 그대로 둔다.
_SCROLL_TO_TOP_JS = """(el) => {
  const box = el.closest('.tab.active');
  if (box) box.scrollTop += el.getBoundingClientRect().top - box.getBoundingClientRect().top - 24;
}"""
# 장면 걸음 center — 그 칸이 보이는 칸(굴러가는 칸이 겹쳐 있으면 모두) 가운데 오게 굴린다(진단 묶음 미리보기의 가림 표시)
_CENTER_JS = "(el) => el.scrollIntoView({ block: 'center' })"


def _shoot_scene(page, scene: dict, out, check) -> str:
    """장면 하나(SCENES) — 탭을 누르고, 필요한 칸(needs)이 있는지 보고, 걸음(steps)을 밟은 뒤 가리고 확인해(check(where) — mask_and_check)
    자를 칸(crop)만 찍는다. 저장 경로를 돌려준다. 필요한 칸이 없거나 걸음이 실패하면 RuntimeError(먼저 만들 상태를 함께 알린다)."""
    name = scene["name"]
    page.click(f'button.nav-btn[data-tab="{scene["tab"]}"]')
    page.wait_for_timeout(700)
    for selector in scene.get("needs", ()):
        try:
            page.wait_for_selector(selector, state="attached", timeout=8000)
        except Exception:
            raise RuntimeError(f"{name} 장면: {selector} 이(가) 없다 — 먼저 만들 상태: {scene['state']}") from None
    fake = scene.get("fake_wav")
    if fake:
        wav = preview_wav()
        page.route(fake, lambda route: route.fulfill(status=200, content_type="audio/wav", body=wav))
    try:
        for kind, selector, *text in scene.get("steps", ()):
            target = page.locator(selector)
            if text:
                target = target.filter(has_text=text[0])
            target = target.first
            try:
                if kind == "click":
                    target.click()
                elif kind == "wait":
                    target.wait_for(state="visible", timeout=10000)
                else:                                          # center
                    target.evaluate(_CENTER_JS)
            except Exception as e:
                raise RuntimeError(f"{name} 장면: {kind} {selector} 실패 — {e}") from None
        page.wait_for_timeout(scene.get("settle_ms", 700))
        check(f"{name} 장면")
        page.locator(scene["crop"][0]).first.evaluate(_SCROLL_TO_TOP_JS)
        page.wait_for_timeout(300)
        boxes = [page.locator(selector).first.bounding_box() for selector in scene["crop"]]
        try:
            clip = union_box(boxes, page.viewport_size)
        except ValueError as e:
            raise RuntimeError(f"{name} 장면: {e}") from None
        path = out / f"{name}.png"
        page.screenshot(path=str(path), clip=clip)
        return str(path)
    finally:
        if fake:
            page.unroute(fake)


def shoot_scene(page, scene: dict, out, check) -> str:
    """장면 하나를 찍는다(_shoot_scene) — 장면에 viewport_height가 있으면 그 높이의 창에서 찍고, 끝나면(중간에 멈춰도) 원래 창 크기로 되돌린다.
    다음 장면·탭이 같은 창에서 이어 찍히므로 되돌리기는 finally가 맡는다."""
    normal = page.viewport_size
    tall = scene.get("viewport_height")
    if tall:
        page.set_viewport_size({"width": normal["width"], "height": tall})
    try:
        return _shoot_scene(page, scene, out, check)
    finally:
        if tall:
            page.set_viewport_size(normal)


def shoot(base_url: str, lang: str, out_dir: str, account: str = DEFAULT_ACCOUNT, computer: str = DEFAULT_COMPUTER,
          shots=("tabs",)) -> list:
    """shots(select_shots)대로 찍어 out_dir에 저장하고 경로 목록을 돌려준다 — tabs면 사이드바 탭(TABS)을 <tab>.png로(고급 전용 탭은 그
    장면에서만 보인다)와 EXTRA_SHOTS, 장면 이름이면 그 장면(shoot_scene — 그 칸만 자른다).

    장면마다 가린 뒤 알려진 개인정보가 남았으면 그 장면에서 RuntimeError로 멈춘다 — 신상이 담긴
    그림을 만들고 나중에 찾느니 촬영을 실패시키는 편이 안전하다. 찍어도 되는 대상인지는 main()이 먼저 본다(target_problem).
    """
    from pathlib import Path

    from playwright.sync_api import sync_playwright

    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    saved = []
    placeholder = replacement_for(lang)
    take_tabs, scenes = select_shots(shots)

    with sync_playwright() as p:
        # 미리 듣기 장면의 재생이 누름 없이도 시작되게 — 이 촬영 창에서만(브라우저의 자동 재생 규칙)
        browser = p.chromium.launch(args=["--autoplay-policy=no-user-gesture-required"])
        page = browser.new_page(viewport={"width": 1440, "height": 960}, device_scale_factor=2)
        original = read_language(page, base_url)
        try:
            set_language(page, base_url, lang)
            page.evaluate(_QUIET_EDITS_JS)
            # 캐릭터 탭을 먼저 들러 실제 사용자 정보를 읽는다 — 이 값이 전역 치환 대상이 된다.
            page.click('button.nav-btn[data-tab="character"]')
            page.wait_for_timeout(700)
            user = page.evaluate(_READ_USER_JS)
            terms = build_terms(lang, account, user.get("birth", ""), computer=computer)
            # 서버가 아는 실제 주소·이름(넣을 주소·어댑터·연결된 기기) — 주소는 예시를 미리 정하고, 이름은 남았는지 확인에 쓴다
            config = read_json(page, f"{base_url}/api/config").get("config") or {}
            runtime = read_json(page, f"{base_url}/api/server/runtime")
            addresses = known_addresses(config, runtime)
            cfg = mask_config(lang, terms, addresses)
            watch = terms + [(variant, "") for variant in account_variants(account)]
            names = known_names(config, runtime)
            print(f"[마스킹] 글자 치환 {len(terms)}개 · 서버가 알려 준 주소 {len(addresses)}개 · 확인할 이름 {len(names)}개")

            for tab in (TABS if take_tabs else ()):
                if tab in ADVANCED_TABS:
                    page.evaluate(_SHOW_ADVANCED_JS, True)
                page.click(f'button.nav-btn[data-tab="{tab}"]')
                page.wait_for_timeout(700)
                report = mask_and_check(page, cfg, watch, placeholder, addresses, f"{tab} 탭", names)
                if tab == "memory":
                    print(f"[마스킹] 기억 목록 {report['memory']}행 · 대화 제목 {report['sessions']}개를 예시로 교체")
                path = out / f"{tab}.png"
                page.screenshot(path=str(path))
                saved.append(str(path))
                if tab in ADVANCED_TABS:
                    page.evaluate(_SHOW_ADVANCED_JS, False)

            for shot in (EXTRA_SHOTS if take_tabs else ()):
                page.click(f'button.nav-btn[data-tab="{shot["tab"]}"]')
                page.wait_for_timeout(500)
                if shot.get("click"):
                    page.click(shot["click"])
                if shot.get("js"):
                    page.evaluate(shot["js"])
                page.wait_for_timeout(700)
                mask_and_check(page, cfg, watch, placeholder, addresses, f"{shot['name']} 장면", names)
                path = out / f"{shot['name']}.png"
                page.screenshot(path=str(path))
                saved.append(str(path))
                if shot.get("undo"):
                    page.evaluate(shot["undo"])

            for scene in scenes:
                saved.append(shoot_scene(page, scene, out,
                                         lambda where: mask_and_check(page, cfg, watch, placeholder, addresses, where, names)))
        finally:
            if original in ("ko", "en"):
                page.request.put(f"{base_url}/api/ui-language", data={"language": original})
            browser.close()
    return saved


def _utf8_stdout() -> None:
    """표준 출력·오류를 UTF-8로(못 쓰는 글자는 바꿔 찍는다) — cp949 콘솔·파이프에서 '•'를 찍다 죽지 않게(scripts/i18n과 같은 규칙)."""
    import sys
    for stream in (sys.stdout, sys.stderr):
        try:
            stream.reconfigure(encoding="utf-8", errors="replace")
        except (AttributeError, ValueError, OSError):
            pass


def main() -> None:
    import argparse

    _utf8_stdout()
    parser = argparse.ArgumentParser(description="서버 관리 UI 스크린샷 촬영 — 스크래치 복사본에서 띄운 관리 패널만 찍는다")
    parser.add_argument("--base-url", default=DEFAULT_BASE_URL)
    parser.add_argument("--lang", choices=("ko", "en"), required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--account", default=DEFAULT_ACCOUNT)
    parser.add_argument("--shots", nargs="+", default=["tabs"], metavar="NAME",
                        help="찍을 그림 — tabs(사이드바 탭 11장 + 하위 탭·외부 서비스 화면 3장)나 장면 이름(SCENES — SHOTLIST.md "
                             "'3차 목록'), 여럿을 줄 수 있다. 장면마다 필요한 상태는 먼저 만든다(seed_shots.py·run_manager.py --problem)")
    parser.add_argument("--repo", help="관리 패널을 띄운 스크래치 복사본(OpenMascotAI_Server/·scripts/docs/를 복사한 폴더) — "
                                       "관리 패널이 이 복사본의 data/를 쓰는지 확인한다")
    parser.add_argument("--allow-real-data", action="store_true",
                        help="스크래치 복사본이 아닌 데이터(실제 OpenMascotAI_Server/data 등)로도 찍는다 — 그림을 한 장씩 확인할 것")
    args = parser.parse_args()
    try:
        select_shots(args.shots)
    except ValueError as e:
        raise SystemExit(f"[촬영 거부] {e}")

    print(reminder_text())
    print()
    problem = target_problem(served_db_path(args.base_url), args.repo, args.allow_real_data)
    if problem:
        raise SystemExit(f"[촬영 거부] {problem}")
    if args.allow_real_data:
        print("[주의] --allow-real-data — 스크래치 복사본인지 확인하지 않고 찍습니다. 그림을 한 장씩 확인하세요.")

    saved = shoot(args.base_url, args.lang, args.out, args.account, shots=args.shots)
    for path in saved:
        print(path)


if __name__ == "__main__":
    main()
