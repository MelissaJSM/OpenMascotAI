"""OpenMascotAI 브랜드 에셋 생성기.

docs/brand/*.svg 를 원본으로 두고, Chrome 헤드리스로 PNG를 뽑아
클라이언트(Unity 아이콘·About 배너)와 서버(창 ICO·파비콘·사이드바 마크·About 배너)에 배치한다.

    python docs/brand/generate.py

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


CHIP_CLIENT = (f'<g transform="scale(0.22)"><rect width="256" height="256" rx="58" fill="{PURPLE}"/>'
               f'<path d="{BUBBLE}" fill="#FFFFFF"/>{EYES.format(c=PURPLE)}</g>'
               f'<text x="72" y="38" font-family="{FONT}" font-size="24" fill="{TEXT}">Client <tspan fill="{MUTED}">· Unity 6 · Windows</tspan></text>')
CHIP_SERVER = (f'<g transform="scale(0.22)"><rect width="256" height="256" rx="58" fill="#262A33"/>'
               f'<path d="{BUBBLE}" fill="none" stroke="{BLUE}" stroke-width="14" stroke-linejoin="round"/>{EYES.format(c=BLUE)}</g>'
               f'<text x="72" y="38" font-family="{FONT}" font-size="24" fill="{TEXT}">Server <tspan fill="{MUTED}">· FastAPI · llama.cpp</tspan></text>')


def svg_banner(bg: str, chips: str) -> str:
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
  <text x="402" y="228" font-family="{FONT}" font-size="26" fill="{MUTED}">바탕화면 위의 Live2D / VRM 컴패니언 · 모든 AI 추론은 로컬 GPU에서</text>
  <g transform="translate(402 272)">{chips}</g>
</svg>'''


def svg_hero() -> str:
    """GitHub README 히어로: 어두운 배경 + Client/Server 칩 둘."""
    return svg_banner(BG, CHIP_CLIENT + f'<g transform="translate(400 0)">{CHIP_SERVER}</g>')


def svg_about_client() -> str:
    """클라 About me 배너: 배경 = UiTheme.Surface(#262939, About 카드색), Client 칩만."""
    return svg_banner("#262939", CHIP_CLIENT)


def svg_about_server() -> str:
    """서버 About me 배너: 배경 = --panel(#1E2128, .card 배경), Server 칩만."""
    return svg_banner(DARK_TILE, CHIP_SERVER)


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


def main() -> None:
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
    print("OK")


if __name__ == "__main__":
    main()
