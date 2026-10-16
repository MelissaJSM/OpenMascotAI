# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/shoot_server.py
# 서버 관리 UI 스크린샷 자동 촬영 — 사용설명서(docs/manual)용.
#
# 왜 이 구조인가: 저장소 pytest는 conda ProjectLucia 환경에서 도는데 거기에 playwright가
# 없다. 그래서 판정 로직은 모듈 최상위에 순수 함수로 두고, Playwright는 shoot() 안에서만
# 지연 import 한다. 촬영 자체는 `uv run --with playwright python scripts/docs/shoot_server.py`
# 로 돌린다.
#
# 마스킹 원칙: 개인정보는 어떤 그림에도 남기지 않는다. 덧칠이 아니라 캡처 직전에 DOM 글을 바꾼 뒤 찍는다 — 빠뜨릴 여지가
# 없고 그림도 자연스럽다. 두 겹이다(_MASK_JS).
#   · 칸 — 사용자 데이터 칸을 예시로 갈아 끼운다: 기억 목록 '내용' 열(머리글 글자로 찾는다 — 번호로 찾으면 열이 바뀔 때 다른 칸을
#     바꾸고 내용이 그대로 찍힌다), '직접 남기는 기억' 글, 대화 목록 제목·데이터 탭 대화 고르기, 기기 연결 탭의 넣을 주소·어댑터
#     이름·연결된 기기 이름, 홈 '연결된 캐릭터 앱' 줄, 기록 창(서버 기록은 예시 줄, 대화 모델 기록·기억 처리 기록은 비운다).
#   · 글 모양 — 페이지 전체 글·입력값·풍선(title·aria-label)에서 계정명·생년월일·컴퓨터 이름, 경로 속 사용자 폴더 이름(redact.js와
#     같은 규칙), 사설·링크 로컬·CGNAT IPv4와 IPv6 주소(예시 주소로 — 같은 주소는 어느 화면에서나 같은 예시), 키·접속 코드의
#     끝 네 글자 힌트.
#   MutationObserver가 페이지가 다시 그린 칸·새 기록 줄도 화면에 그려지기 전에 다시 가린다. 찍기 직전에 알려진 개인정보 모양
#   (find_leaks)이 하나라도 보이면 그 장면에서 멈춘다 — 신상이 담긴 그림을 만들고 나중에 찾느니 촬영을 실패시키는 편이 안전하다.
# 실제 데이터 막기: 관리 패널이 쓰는 데이터 폴더(GET /api/db/status의 DB 경로)가 --repo 스크래치 복사본의 것이 아니면 찍지
# 않는다(--allow-real-data로만 넘긴다). 시작할 때 SHOTLIST.md '촬영 전 확인' 절을 출력한다.
# EN: Screenshot harness for the manual's control-panel images. Pure helpers (masking config, leak check, target guard) live
#     at module level for pytest; Playwright is imported lazily inside shoot(). Private data is masked in the DOM before each
#     shot — user-data cells by selector, text patterns everywhere, kept masked by a MutationObserver — and a shot fails if a
#     known-private pattern is still visible. Refuses a panel that is not running on a --repo scratch copy unless
#     --allow-real-data, and prints the SHOTLIST pre-shoot checklist first.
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
    {"name": "library-qat", "tab": "library", "click": "#lib-subtab-qat"},
    {"name": "library-lora", "tab": "library", "click": "#lib-subtab-lora"},
    {"name": "llm-api", "tab": "llm",
     "js": "async () => { const m = await import('/js/tabs/llm.js'); m.setProviderMode('api'); }",
     "undo": "async () => { const m = await import('/js/tabs/llm.js'); m.setProviderMode('local'); }"},
]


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
MEMORY_SAMPLES = {
    "ko": [
        "사용자가 기르는 고양이 이름은 복실이다.",
        "사용자는 다음 달 3일에 이사할 예정이다.",
        "사용자는 매운 음식을 좋아하지 않는다.",
    ],
    "en": [
        "The user's cat is named Mochi.",
        "The user is moving house on the 3rd of next month.",
        "The user does not like spicy food.",
    ],
}
# 기억 목록에서 내용 열을 찾는 머리글 — memory.js renderGrid의 t("내용")과 en.json의 그 번역(test_shoot_server가 대조한다)
CONTENT_HEADERS = {"ko": "내용", "en": "Content"}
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
MIN_NAME_LEN = 6          # 서버가 알려 준 이름(어댑터·기기)은 이 길이부터 남았는지 본다 — 짧은 이름("VPN")은 화면 문구와 겹친다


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


def find_leaks(text: str, terms, placeholder: str, addresses=()) -> list:
    """화면 글(text)에 남은 알려진 개인정보 — 빈 목록이면 통과. terms는 (원본, 대체) 쌍(원본이 남았나 — 계정명·생년월일·컴퓨터
    이름·서버가 알려 준 이름), 경로 속 사용자 폴더 이름은 placeholder가 아니면, IPv4는 가리는 대역이거나 서버가 알려 준 주소
    (addresses)면, IPv6는 모든 주소·루프백·예시가 아니면, 키 힌트는 끝 글자가 보이면."""
    found = leftover_terms(text, terms)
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


# ── 촬영부 ────────────────────────────────────────────────────────────────────
# Playwright는 여기서만 쓴다 — 최상위 import 하면 conda 환경의 pytest가 깨진다.

# 가리기(칸 + 글 모양)와 다시 가리기(MutationObserver). cfg는 mask_config의 결과이고, 같은 창에서 다시 부르면 같은 표를 이어 쓴다.
# 돌려주는 값: {misses(가리지 못한 칸 — 있으면 촬영 중단), memory·sessions(바꾼 행 수), note, addresses, devices, logs}.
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
      const report = { misses: [], memory: 0, sessions: 0, note: false, addresses: 0, devices: 0, logs: 0 };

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

      // 7) 글 모양 — 페이지 전체 글, 입력값·자리 글, 풍선(title)·화면 낭독 이름(aria-label)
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


def mask_and_check(page, cfg: dict, watch: list, placeholder: str, addresses: list, where: str) -> dict:
    """가린 뒤(_MASK_JS) 화면 글에 알려진 개인정보(find_leaks)가 남았는지 본다 — 가리지 못한 칸이나 남은 것이 있으면 RuntimeError."""
    report = page.evaluate(_MASK_JS, cfg)
    if report.get("misses"):
        raise RuntimeError(f"{where}: 가리지 못한 칸이 있다 {report['misses']} — 촬영 중단")
    leaks = find_leaks(page.evaluate(_VISIBLE_JS), watch, placeholder, addresses)
    if leaks:
        raise RuntimeError(f"{where}에 개인정보가 남아 있다 {leaks} — 촬영 중단")
    return report


def shoot(base_url: str, lang: str, out_dir: str, account: str = DEFAULT_ACCOUNT, computer: str = DEFAULT_COMPUTER) -> list:
    """사이드바 탭(TABS)을 모두 찍어 out_dir에 <tab>.png로 저장하고 경로 목록을 돌려준다. 고급 전용 탭은 그 장면에서만 보인다.

    장면마다 가린 뒤 알려진 개인정보가 남았으면 그 장면에서 RuntimeError로 멈춘다 — 신상이 담긴
    그림을 만들고 나중에 찾느니 촬영을 실패시키는 편이 안전하다. 찍어도 되는 대상인지는 main()이 먼저 본다(target_problem).
    """
    from pathlib import Path

    from playwright.sync_api import sync_playwright

    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    saved = []
    placeholder = replacement_for(lang)

    with sync_playwright() as p:
        browser = p.chromium.launch()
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
            watch = terms + [(name, "") for name in known_names(config, runtime)]
            print(f"[마스킹] 글자 치환 {len(terms)}개 · 서버가 알려 준 주소 {len(addresses)}개 · 확인할 이름 {len(watch) - len(terms)}개")

            for tab in TABS:
                if tab in ADVANCED_TABS:
                    page.evaluate(_SHOW_ADVANCED_JS, True)
                page.click(f'button.nav-btn[data-tab="{tab}"]')
                page.wait_for_timeout(700)
                report = mask_and_check(page, cfg, watch, placeholder, addresses, f"{tab} 탭")
                if tab == "memory":
                    print(f"[마스킹] 기억 목록 {report['memory']}행 · 대화 제목 {report['sessions']}개를 예시로 교체")
                path = out / f"{tab}.png"
                page.screenshot(path=str(path))
                saved.append(str(path))
                if tab in ADVANCED_TABS:
                    page.evaluate(_SHOW_ADVANCED_JS, False)

            for shot in EXTRA_SHOTS:
                page.click(f'button.nav-btn[data-tab="{shot["tab"]}"]')
                page.wait_for_timeout(500)
                if shot.get("click"):
                    page.click(shot["click"])
                if shot.get("js"):
                    page.evaluate(shot["js"])
                page.wait_for_timeout(700)
                mask_and_check(page, cfg, watch, placeholder, addresses, f"{shot['name']} 장면")
                path = out / f"{shot['name']}.png"
                page.screenshot(path=str(path))
                saved.append(str(path))
                if shot.get("undo"):
                    page.evaluate(shot["undo"])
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
    parser.add_argument("--base-url", default="http://127.0.0.1:3990")
    parser.add_argument("--lang", choices=("ko", "en"), required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--account", default=DEFAULT_ACCOUNT)
    parser.add_argument("--repo", help="관리 패널을 띄운 스크래치 복사본(OpenMascotAI_Server/·scripts/docs/를 복사한 폴더) — "
                                       "관리 패널이 이 복사본의 data/를 쓰는지 확인한다")
    parser.add_argument("--allow-real-data", action="store_true",
                        help="스크래치 복사본이 아닌 데이터(실제 OpenMascotAI_Server/data 등)로도 찍는다 — 그림을 한 장씩 확인할 것")
    args = parser.parse_args()

    print(reminder_text())
    print()
    problem = target_problem(served_db_path(args.base_url), args.repo, args.allow_real_data)
    if problem:
        raise SystemExit(f"[촬영 거부] {problem}")
    if args.allow_real_data:
        print("[주의] --allow-real-data — 스크래치 복사본인지 확인하지 않고 찍습니다. 그림을 한 장씩 확인하세요.")

    saved = shoot(args.base_url, args.lang, args.out, args.account)
    for path in saved:
        print(path)


if __name__ == "__main__":
    main()
