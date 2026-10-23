"""OpenMascotAI 브랜드 에셋 생성기.

docs/brand/*.svg 를 원본으로 두고, Chrome 헤드리스로 PNG를 뽑아
클라이언트(Unity 아이콘·About 배너)와 서버(창 ICO·파비콘·사이드바 마크·About 배너)에 배치한다.

    python docs/brand/generate.py               # 전체
    python docs/brand/generate.py about-en      # About 배너 영어판만(기존 PNG는 그대로)
    python docs/brand/generate.py about-server  # 서버 About 배너만(한국어·영어 — 관리 패널 정보 탭)
    python docs/brand/generate.py about-client  # 캐릭터 앱 정보 탭 배너만(한국어·영어 — 히어로·아이콘·서버 배너는 그대로)
    python docs/brand/generate.py hero          # README 히어로만(hero.svg·hero.png — 아이콘·정보 탭 배너는 그대로)

- 색: 클라이언트 UiTheme.Accent #7C5CFF, 서버 --accent #4F8CFF (각 프로젝트의 단일 출처 토큰과 일치)
- 공통 마크 = 보라→파랑 그라데이션 말풍선 + 두 눈 ("말하는 마스코트", 클라+서버가 합쳐진 하나)
- 클라이언트 아이콘 = 보라 타일 + 흰 풍선(얼굴)
- 서버 아이콘 = 어두운 타일 + 파랑 아웃라인 풍선(무대 뒤 엔진), 32px 이하는 굵은 선 변형
"""
from __future__ import annotations

import os
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
BRAND = ROOT / "docs" / "brand"
CLIENT_DIR = ROOT / "OpenMascotAI_Client" / "Assets" / "Icons" / "Brand"
# 영어판 이미지 규칙(스펙 2026-09-15 ui-i18n §4-5): Assets/Resources/Localization/<스프라이트 이름>_en.png
CLIENT_LOC_DIR = ROOT / "OpenMascotAI_Client" / "Assets" / "Resources" / "Localization"
SERVER_DIR = ROOT / "OpenMascotAI_Server" / "Ui" / "web" / "img"
CHROME = [
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
]

PURPLE = "#7C5CFF"
BLUE = "#4F8CFF"
DARK_TILE = "#1E2128"
BG = "#181A21"
TEXT = "#E8EAF2"
MUTED = "#8B93A1"

# 말풍선 경로(256 viewBox 기준). 꼬리는 좌하단.
BUBBLE = ("M72 70h112a26 26 0 0 1 26 26v52a26 26 0 0 1-26 26h-62l-34 30v-30h-16"
          "a26 26 0 0 1-26-26V96a26 26 0 0 1 26-26z")
EYES = '<circle cx="106" cy="122" r="11" fill="{c}"/><circle cx="150" cy="122" r="11" fill="{c}"/>'


def svg_mark(size: int) -> str:
    """공통 마크(투명 배경). 풍선 그라데이션 + 흰 눈."""
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 256 256">
  <defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1">
    <stop offset="0" stop-color="{PURPLE}"/><stop offset="1" stop-color="{BLUE}"/></linearGradient></defs>
  <path d="{BUBBLE}" fill="url(#g)"/>
  {EYES.format(c="#FFFFFF")}
</svg>'''


def svg_client(size: int) -> str:
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 256 256">
  <rect width="256" height="256" rx="58" fill="{PURPLE}"/>
  <path d="{BUBBLE}" fill="#FFFFFF"/>
  {EYES.format(c=PURPLE)}
</svg>'''


def svg_server(size: int) -> str:
    stroke = 20 if size <= 32 else 14
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 256 256">
  <rect width="256" height="256" rx="58" fill="{DARK_TILE}"/>
  <path d="{BUBBLE}" fill="none" stroke="{BLUE}" stroke-width="{stroke}" stroke-linejoin="round"/>
  {EYES.format(c=BLUE)}
</svg>'''


FONT = "'Segoe UI Variable Display','Segoe UI','Malgun Gothic',sans-serif"


# README 히어로(덩어리 3 — 캐릭터 앱 C4d가 넘김): 옛 슬로건 "모든 AI 추론은 로컬 GPU에서"와 칩 "Client · Unity 6 · Windows"·"Server · FastAPI · llama.cpp"는
# 외부 서비스 모드에서 거짓이고 금지어(GPU·client)·기술 이름이라, 두 정보 탭 배너와 같은 틀로 쓴다 — 슬로건 앞부분은 두 배너와 같고 뒷부분이 두 프로그램,
# 칩은 두 배너의 칩 그대로(svg_hero — 캐릭터 앱 · Windows, 서버 · 관리 패널). hero.svg·hero.png는 `generate.py hero`로 다시 뽑는다.
TAGLINE_KO = "바탕화면 위의 Live2D / VRM 캐릭터 · 캐릭터 앱과 서버"
# 영어판 슬로건: 같은 틀(1280×400, font-size 26, x=402)에 들어가야 해서 한 줄로 짧게 유지한다(지금 README는 한국어 히어로 하나라 쓰는 곳이 없다).
TAGLINE_EN = "Live2D / VRM desktop companion · a character app and its server"
# 서버 About 배너(관리 패널 정보 탭 — 기본 화면, 스펙 2026-10-13 control-panel-ui §4-8)의 슬로건과 칩: 개발 용어(GPU·FastAPI·llama.cpp)를 쓰지
# 않고, 대화는 외부 서비스로도 할 수 있으니 "모든 AI 추론은 로컬"이나 "대화와 목소리를 이 컴퓨터에서"라 하지 않는다 — 외부 서비스 모드에서도
# 참인 말("이 컴퓨터에서 돌아가는 서버", 5d 마무리). 무엇을 어디서 처리하는지는 정보 탭 소개 줄이 말한다.
TAGLINE_SERVER_KO = "바탕화면 위의 Live2D / VRM 캐릭터 · 이 컴퓨터에서 돌아가는 서버"
TAGLINE_SERVER_EN = "Live2D / VRM desktop companion · a server on your own computer"
CHIP_SERVER_KO = ("서버", "관리 패널")
CHIP_SERVER_EN = ("Server", "control panel")
# 캐릭터 앱 정보 탭 배너(스펙 2026-10-16 character-app-ui §3-8·§14-16, 캐릭터 앱 C4d): 옛 슬로건 "모든 AI 추론은 로컬 GPU에서"는 외부 서비스 모드에서 거짓이고
# 칩 "Client · Unity 6 · Windows"와 함께 금지어(GPU·client)라, 서버 배너처럼 그 앱이 무엇인지만 말한다. README 히어로도 같은 칩을 쓴다(덩어리 3).
TAGLINE_CLIENT_KO = "바탕화면 위의 Live2D / VRM 캐릭터 · 서버와 이어지는 캐릭터 앱"
TAGLINE_CLIENT_EN = "Live2D / VRM desktop companion · the character app for your server"
CHIP_CLIENT_KO = ("캐릭터 앱", "Windows")
CHIP_CLIENT_EN = ("Character app", "Windows")


def svg_banner(bg: str, chips: str, tagline: str = TAGLINE_KO) -> str:
    """1280×400 배너: 마크 + 워드마크 + 슬로건 + 칩. README 히어로와 About me 배너가 같은 틀을 공유한다."""
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="1280" height="400" viewBox="0 0 1280 400">
  <defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1">
    <stop offset="0" stop-color="{PURPLE}"/><stop offset="1" stop-color="{BLUE}"/></linearGradient></defs>
  <rect width="1280" height="400" fill="{bg}"/>
  <g transform="translate(120 88) scale(0.875)">
    <path d="{BUBBLE}" fill="url(#g)"/>
    {EYES.format(c="#FFFFFF")}
  </g>
  <text x="400" y="178" font-family="{FONT}" font-size="72" font-weight="600" fill="{TEXT}" letter-spacing="-1">OpenMascotAI</text>
  <text x="402" y="228" font-family="{FONT}" font-size="26" fill="{MUTED}">{tagline}</text>
  <g transform="translate(402 272)">{chips}</g>
</svg>'''


def svg_hero() -> str:
    """GitHub README 히어로: 어두운 배경 + 캐릭터 앱·서버 칩 둘(두 정보 탭 배너의 칩과 같다 — 기술 이름 없이)."""
    return svg_banner(BG, chip_client_about(*CHIP_CLIENT_KO) + f'<g transform="translate(400 0)">{chip_server_about(*CHIP_SERVER_KO)}</g>')


def chip_client_about(name: str, sub: str) -> str:
    """캐릭터 앱 정보 탭 배너의 칩 — 클라이언트 아이콘 + 이름(밝게) · 하는 곳(흐리게). 기술 이름(Unity 6)은 넣지 않는다."""
    return (f'<g transform="scale(0.22)"><rect width="256" height="256" rx="58" fill="{PURPLE}"/>'
            f'<path d="{BUBBLE}" fill="#FFFFFF"/>{EYES.format(c=PURPLE)}</g>'
            f'<text x="72" y="38" font-family="{FONT}" font-size="24" fill="{TEXT}">{name} <tspan fill="{MUTED}">· {sub}</tspan></text>')


def svg_about_client(tagline: str = TAGLINE_CLIENT_KO, chip: tuple = CHIP_CLIENT_KO) -> str:
    """캐릭터 앱 정보 탭 배너: 배경 = UiTheme.Surface(#262939, 정보 카드색), 캐릭터 앱 칩만(기술 이름 없이)."""
    return svg_banner("#262939", chip_client_about(*chip), tagline)


def chip_server_about(name: str, sub: str) -> str:
    """서버 About 배너의 칩 — 서버 아이콘 + 이름(밝게) · 하는 일(흐리게). 기술 이름(FastAPI·llama.cpp)은 넣지 않는다."""
    return (f'<g transform="scale(0.22)"><rect width="256" height="256" rx="58" fill="#262A33"/>'
            f'<path d="{BUBBLE}" fill="none" stroke="{BLUE}" stroke-width="14" stroke-linejoin="round"/>{EYES.format(c=BLUE)}</g>'
            f'<text x="72" y="38" font-family="{FONT}" font-size="24" fill="{TEXT}">{name} <tspan fill="{MUTED}">· {sub}</tspan></text>')


def svg_about_server(tagline: str = TAGLINE_SERVER_KO, chip: tuple = CHIP_SERVER_KO) -> str:
    """서버 About 배너(관리 패널 정보 탭): 배경 = --panel(#1E2128, .card 배경), 서버 칩만(기술 이름 없이)."""
    return svg_banner(DARK_TILE, chip_server_about(*chip), tagline)


def find_chrome() -> str:
    for p in CHROME:
        if os.path.exists(p):
            return p
    sys.exit("Chrome/Edge를 찾지 못했습니다.")


def render(svg: str, w: int, h: int, out: Path, chrome: str) -> None:
    out.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as td:
        html = Path(td) / "r.html"
        html.write_text(f'<html><body style="margin:0;background:transparent">{svg}</body></html>', encoding="utf-8")
        subprocess.run([chrome, "--headless=new", "--disable-gpu", "--hide-scrollbars",
                        "--default-background-color=00000000", f"--window-size={w},{h}",
                        f"--screenshot={out}", html.as_uri()],
                       check=True, capture_output=True, cwd=td)
    im = Image.open(out)
    assert im.size == (w, h), (out, im.size)


def dib_entry(im: Image.Image) -> bytes:
    """Windows 관례: 256 미만은 비압축 32bpp DIB(BGRA, 아래→위) + AND 마스크."""
    im = im.convert("RGBA")
    w, h = im.size
    header = struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, w * h * 4, 0, 0, 0, 0)
    px = im.load()
    rows = []
    for y in range(h - 1, -1, -1):
        row = bytearray()
        for x in range(w):
            r, g, b, a = px[x, y]
            row += bytes((b, g, r, a))
        rows.append(bytes(row))
    stride = ((w + 31) // 32) * 4
    mask = b"\x00" * (stride * h)
    return header + b"".join(rows) + mask


def write_ico(pngs: list[Path], out: Path) -> None:
    """멀티사이즈 ICO: 256은 PNG 압축, 그 외는 DIB. 각 PNG는 정사각형 32bpp."""
    entries = []
    for p in pngs:
        im = Image.open(p)
        s = im.size[0]
        entries.append((s, p.read_bytes() if s >= 256 else dib_entry(im)))
    header = struct.pack("<HHH", 0, 1, len(entries))
    offset = 6 + 16 * len(entries)
    dirs, blobs = b"", b""
    for s, data in entries:
        dim = 0 if s >= 256 else s
        dirs += struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(data), offset)
        blobs += data
        offset += len(data)
    out.write_bytes(header + dirs + blobs)


def render_about_en(chrome: str) -> None:
    """About 배너 영어판 — 클라는 Resources/Localization(언어별 스프라이트 규칙), 서버는 web/img.

    한국어판 PNG는 건드리지 않는다(`generate.py about-en`으로 이것만 다시 뽑을 수 있다).
    """
    (BRAND / "about-client-en.svg").write_text(svg_about_client(TAGLINE_CLIENT_EN, CHIP_CLIENT_EN), encoding="utf-8")
    (BRAND / "about-server-en.svg").write_text(svg_about_server(TAGLINE_SERVER_EN, CHIP_SERVER_EN), encoding="utf-8")
    render(svg_about_client(TAGLINE_CLIENT_EN, CHIP_CLIENT_EN), 1280, 400, CLIENT_LOC_DIR / "openmascotai_about_en.png", chrome)
    render(svg_about_server(TAGLINE_SERVER_EN, CHIP_SERVER_EN), 1280, 400, SERVER_DIR / "openmascotai_about_en.png", chrome)


def render_about_server(chrome: str) -> None:
    """서버 About 배너만(한국어·영어) — 관리 패널 정보 탭(web/img). 클라 배너·히어로·아이콘은 건드리지 않는다."""
    (BRAND / "about-server.svg").write_text(svg_about_server(), encoding="utf-8")
    (BRAND / "about-server-en.svg").write_text(svg_about_server(TAGLINE_SERVER_EN, CHIP_SERVER_EN), encoding="utf-8")
    render(svg_about_server(), 1280, 400, SERVER_DIR / "openmascotai_about.png", chrome)
    render(svg_about_server(TAGLINE_SERVER_EN, CHIP_SERVER_EN), 1280, 400, SERVER_DIR / "openmascotai_about_en.png", chrome)


def render_about_client(chrome: str) -> None:
    """캐릭터 앱 정보 탭 배너만(한국어 → Assets/Icons/Brand, 영어 → Assets/Resources/Localization — 언어별 스프라이트 규칙). 히어로·아이콘·서버 배너는 그대로."""
    (BRAND / "about-client.svg").write_text(svg_about_client(), encoding="utf-8")
    (BRAND / "about-client-en.svg").write_text(svg_about_client(TAGLINE_CLIENT_EN, CHIP_CLIENT_EN), encoding="utf-8")
    render(svg_about_client(), 1280, 400, CLIENT_DIR / "openmascotai_about.png", chrome)
    render(svg_about_client(TAGLINE_CLIENT_EN, CHIP_CLIENT_EN), 1280, 400, CLIENT_LOC_DIR / "openmascotai_about_en.png", chrome)


def render_hero(chrome: str) -> None:
    """README 히어로만(docs/brand/hero.svg·hero.png). 아이콘·정보 탭 배너는 건드리지 않는다."""
    (BRAND / "hero.svg").write_text(svg_hero(), encoding="utf-8")
    render(svg_hero(), 1280, 400, BRAND / "hero.png", chrome)


def main() -> None:
    if len(sys.argv) > 1:
        modes = {"about-en": render_about_en, "about-server": render_about_server, "about-client": render_about_client, "hero": render_hero}
        if sys.argv[1] not in modes:
            sys.exit("사용법: generate.py [about-en | about-server | about-client | hero]")
        modes[sys.argv[1]](find_chrome())
        print("OK")
        return
    chrome = find_chrome()
    # 1) SVG 원본 저장
    (BRAND / "openmascotai-mark.svg").write_text(svg_mark(256), encoding="utf-8")
    (BRAND / "openmascotai-client-icon.svg").write_text(svg_client(256), encoding="utf-8")
    (BRAND / "openmascotai-server-icon.svg").write_text(svg_server(256), encoding="utf-8")
    (BRAND / "hero.svg").write_text(svg_hero(), encoding="utf-8")
    (BRAND / "about-client.svg").write_text(svg_about_client(), encoding="utf-8")
    (BRAND / "about-server.svg").write_text(svg_about_server(), encoding="utf-8")

    # 2) 히어로 PNG
    render(svg_hero(), 1280, 400, BRAND / "hero.png", chrome)

    # 3) 클라이언트: 앱 아이콘 512 + About 배너(카드색 배경)
    render(svg_client(512), 512, 512, CLIENT_DIR / "openmascotai_client_icon.png", chrome)
    render(svg_about_client(), 1280, 400, CLIENT_DIR / "openmascotai_about.png", chrome)

    # 4) 서버: 파비콘·사이드바 마크·About 배너(패널색 배경)·멀티사이즈 ICO
    render(svg_server(256), 256, 256, SERVER_DIR / "openmascotai_server_icon.png", chrome)
    render(svg_mark(512), 512, 512, SERVER_DIR / "openmascotai_mark.png", chrome)
    render(svg_about_server(), 1280, 400, SERVER_DIR / "openmascotai_about.png", chrome)
    with tempfile.TemporaryDirectory() as td:
        sized = []
        for s in (16, 20, 24, 32, 40, 48, 64, 128, 256):
            p = Path(td) / f"{s}.png"
            render(svg_server(s), s, s, p, chrome)
            sized.append(p)
        write_ico(sized, SERVER_DIR / "openmascotai_server.ico")

    # 5) 미리보기(문서용): 세 아이콘 나란히
    (BRAND / "preview.svg").write_text(
        f'<svg xmlns="http://www.w3.org/2000/svg" width="720" height="240" viewBox="0 0 720 240">'
        f'<rect width="720" height="240" fill="{BG}"/>'
        f'<g transform="translate(40 40) scale(0.625)">{svg_mark(256)[svg_mark(256).index(">")+1:-6]}</g>'
        f'<g transform="translate(280 40) scale(0.625)">{svg_client(256)[svg_client(256).index(">")+1:-6]}</g>'
        f'<g transform="translate(520 40) scale(0.625)">{svg_server(256)[svg_server(256).index(">")+1:-6]}</g>'
        f'</svg>', encoding="utf-8")
    render((BRAND / "preview.svg").read_text(encoding="utf-8"), 720, 240, BRAND / "preview.png", chrome)

    # 6) About 배너 영어판(언어별 교체용)
    render_about_en(chrome)
    print("OK")


if __name__ == "__main__":
    main()
