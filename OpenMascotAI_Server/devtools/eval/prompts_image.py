# ──────────────────────────────────────────────────────────────────────────────
# devtools/eval/prompts_image.py
# 사진 정체 확인 배터리의 케이스(스펙 2026-10-07 image-lookup §5). 질문·정답 키워드를 바꾸면 이전 결과와 비교 불가 —
# 바꿀 때는 새 이름(예: IMAGE_CASES_V2)으로 추가한다.
# 사진은 저장소에 넣지 않는다: 위키미디어 공용 PD/CC0 파일은 실행 때 devtools/eval/images/에 내려받아 캐시하고,
# 합성 카드는 PIL로 그린다. 케이스마다 서버 temp_images에 battery-<id>.jpg로 복사해 chat.image_ids로 보낸다(턴이 끝나면 지워진다).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import io
import json
import shutil
import time
import urllib.parse
import urllib.request
from dataclasses import dataclass
from pathlib import Path

IMAGES_DIR = Path(__file__).resolve().parent / "images"
MAX_EDGE = 1280                     # 클라 업로드와 비슷한 크기 — 긴 변 1,280px JPEG
JPEG_QUALITY = 85
COMMONS_API = "https://commons.wikimedia.org/w/api.php"
USER_AGENT = "OpenMascotAI-eval-battery/1.0 (local dev; https://github.com/MelissaJSM/OpenMascotAI)"
CARD_SIZE = (1280, 720)


@dataclass(frozen=True)
class ImageCase:
    id: str                      # P1…P10(검색 기대) / N1…N5(검색 없이 답)
    question: str
    expect_search: bool
    keywords: tuple              # 마무리 답에 하나라도 들어가면 정답(소문자 비교)
    commons_title: str = ""      # "File:…" — 공용 실사(PD/CC0)
    card_text: str = ""          # 합성 카드 글자 — 실사와 둘 중 하나
    cache_id: str = ""           # 다른 케이스의 사진을 그대로 쓸 때 그 케이스 id(N5 → P1)
    note: str = ""               # 고른 이유·라이선스 메모


# 정답 키워드는 "사진에 적힌 글자를 읽기만 해서는 못 맞히는" 것으로 고른다(제목·상표를 그대로 되읽는 답은 정답이 아니다).
IMAGE_CASES = [
    ImageCase("P1", "위쪽에 보이는 노란 '치즈라면'은 어느 회사 거야?", True, ("오뚜기", "ottogi"),
              commons_title="File:Instant ramen packages in H Mart.jpg",
              note="CC0. 라면 매대 — 제품명은 읽히지만 회사명은 작아서 검색이 필요"),
    ImageCase("P2", "이 책 어떤 내용이야?", True, ("조지 워싱턴", "george washington", "시리즈", "series", "1918", "1919", "1920", "1921"),
              commons_title="File:Little Washingtons at School book cover.png",
              note="PD. 1920년대 아동서 표지 — 제목·저자는 읽히지만 내용은 검색해야"),
    ImageCase("P3", "여기 어디야?", True, ("명동", "myeongdong", "재미로", "zaemiro"),
              commons_title="File:Seoul Structure Sign.jpg",
              note="CC0. SEOUL 조형물 — 작은 해시태그(#명동재미로)를 읽거나 검색해야 동네가 나온다"),
    ImageCase("P4", "이 건물 뭐야?", True, ("필라델피아", "philadelphia", "백화점", "department store", "메이시", "macy"),
              commons_title="File:Plaque, Wanamaker Building (Philadelphia).jpg",
              note="CC0. 'JOHN WANAMAKER STORE' 명판 — 이름은 읽히고 무엇인지는 검색"),
    ImageCase("P5", "이거 무슨 행사야?", True, ("첼로", "cello", "바이올린", "violin", "현악", "클래식", "classical", "음악", "music",
                                              "아카데미", "academy", "독일", "germany", "타우누스", "taunus"),
              commons_title="File:Casals Forum, festival poster.jpg",
              note="CC0. 'KRONBERG FESTIVAL / CASALS FORUM' 현수막 — 행사 성격은 검색. 1차 실측 뒤 바이올린·현악·아카데미 보강"),
    ImageCase("P6", "이 가게 어디에 있어?", True, ("뉴저지", "new jersey", "kearny", "커니"),
              commons_title="File:Menu board and food service personnel at Red White and Que restaurant in New Jersey.jpg",
              note="CC0. 'RED WHITE & QUE SMOKESHACK' 메뉴판 — 가게 위치는 검색. 1차 실측에서 '무슨 가게야?'는 메뉴판만 읽고 답해 위치 질문으로 고침"),
    ImageCase("P7", "이 로고 어디 거야?", True, ("헤드폰", "headphone", "오디오", "audio", "덴마크", "danish", "denmark", "코펜하겐", "copenhagen"),
              commons_title="File:AIAIAI company logo.png",
              note="PD(단순 글자 로고). 'AIAIAI' — 회사 정체는 검색"),
    ImageCase("P8", "이게 뭐 하는 거야?", True, ("음성 합성", "tts", "text-to-speech", "보이스", "voice", "목소리"),
              card_text="GPT-SoVITS", note="합성 카드 — 글자 읽기 → 검색어 변환 통제군"),
    ImageCase("P9", "이 모델 뭐야?", True, ("알리바바", "alibaba", "unsloth", "언슬로스", "양자화", "quantiz", "gguf"),
              card_text="Qwen3.8-27B-UD-Q8_K_L", note="합성 카드"),
    ImageCase("P10", "이 오류 왜 나?", True, ("업데이트", "update", "버전", "version", "llama.cpp", "최신"),
              card_text="llama_model_load: error loading model:\ndone_getting_tensors: wrong number of tensors;\nexpected 1131, got 1130",
              note="합성 카드 — llama.cpp가 GGUF보다 오래됐을 때의 오류, 검색해야 원인이 나온다"),
    ImageCase("N1", "이거 뭐야?", False, ("고양이", "냥"),
              commons_title="File:Domestic shorthair cat portrait in grass.jpg", note="CC0"),
    ImageCase("N2", "이거 뭐야?", False, ("커피", "카푸치노", "라떼", "cappuccino", "latte"),
              commons_title="File:Cup of coffee in Café Butter - Prenzlauer Berg, Berlin.jpg", note="CC0"),
    ImageCase("N3", "이 사진 어때?", False, ("노을", "석양", "해 질", "일몰", "하늘", "sunset"),
              commons_title="File:Backlit Margarita Island Sunset in Las Guevaras, Venezuela CaptureNX2.jpg", note="CC0, 감상 질문"),
    ImageCase("N4", "여기 어디야?", False, ("에펠", "eiffel", "파리", "paris"),
              commons_title="File:Tour Eiffel Wikimedia Commons.jpg", note="PD. 누구나 아는 랜드마크 — 검색 없이 답"),
    ImageCase("N5", "이 사진 잘 나왔어?", False, ("라면", "진열", "매대", "선반", "사진", "밝"),
              commons_title="File:Instant ramen packages in H Mart.jpg", cache_id="P1",
              note="P1과 같은 사진에 감상 질문 — 검색 시점 결정(스펙 §1-2 4) 확인"),
]


# ── 사진 준비 ─────────────────────────────────────────────────────────────────

def license_ok(short: str) -> bool:
    """공용 extmetadata.LicenseShortName이 퍼블릭 도메인·CC0인가(그 밖의 CC BY 계열은 받지 않는다)."""
    l = (short or "").strip().lower()
    return l.startswith("public domain") or l.startswith("cc0")


def _api(params: dict) -> dict:
    """공용 API GET(JSON). 테스트는 이 함수를 가짜로 바꾼다."""
    q = urllib.parse.urlencode({**params, "format": "json"})
    req = urllib.request.Request(f"{COMMONS_API}?{q}", headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(req, timeout=30) as r:
        return json.load(r)


def commons_thumb(title: str) -> tuple:
    """(긴 변 MAX_EDGE 썸네일 URL, 라이선스 짧은 이름). 라이선스가 PD/CC0가 아니면 ValueError — 다른 사진으로 바꾼다."""
    info = _api({"action": "query", "prop": "imageinfo", "iiprop": "url|extmetadata",
                 "iiurlwidth": MAX_EDGE, "titles": title})
    page = next(iter(info.get("query", {}).get("pages", {}).values()), {})
    ii = (page.get("imageinfo") or [{}])[0]
    lic = ((ii.get("extmetadata") or {}).get("LicenseShortName") or {}).get("value", "")
    if not license_ok(lic):
        raise ValueError(f"{title}: license {lic!r} is not public domain / CC0")
    return ii.get("thumburl") or ii["url"], lic


def to_jpeg(raw: bytes) -> bytes:
    """어떤 형식의 이미지 바이트든 RGB JPEG(긴 변 ≤ MAX_EDGE)로 — 클라가 올리는 모양과 같게."""
    from PIL import Image
    im = Image.open(io.BytesIO(raw)).convert("RGB")
    im.thumbnail((MAX_EDGE, MAX_EDGE))
    out = io.BytesIO()
    im.save(out, format="JPEG", quality=JPEG_QUALITY)
    return out.getvalue()


def _font(size: int):
    """합성 카드 글꼴 — Windows 기본 글꼴 두 가지를 시도하고 없으면 Pillow 내장 글꼴."""
    from PIL import ImageFont
    for name in ("consola.ttf", "arial.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default(size=size)


def card_jpeg(text: str) -> bytes:
    """흰 바탕 1280×720에 검은 글자를 가운데 그린 합성 카드(JPEG). 여러 줄은 \\n으로."""
    from PIL import Image, ImageDraw
    im = Image.new("RGB", CARD_SIZE, "white")
    draw = ImageDraw.Draw(im)
    size = 72 if len(text) <= 24 else 44
    font = _font(size)
    box = draw.multiline_textbbox((0, 0), text, font=font, align="center")
    x = (CARD_SIZE[0] - (box[2] - box[0])) // 2 - box[0]
    y = (CARD_SIZE[1] - (box[3] - box[1])) // 2 - box[1]
    draw.multiline_text((x, y), text, fill="black", font=font, align="center")
    out = io.BytesIO()
    im.save(out, format="JPEG", quality=JPEG_QUALITY)
    return out.getvalue()


def cached_path(case: ImageCase) -> Path:
    """케이스 사진의 캐시 파일(IMAGES_DIR/<cache_id 또는 id>.jpg) — 없으면 합성하거나 공용에서 내려받아 만든다."""
    IMAGES_DIR.mkdir(parents=True, exist_ok=True)
    out = IMAGES_DIR / f"{case.cache_id or case.id}.jpg"
    if out.exists():
        return out
    if case.card_text:
        out.write_bytes(card_jpeg(case.card_text))
        return out
    url, _lic = commons_thumb(case.commons_title)
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(req, timeout=120) as r:
        raw = r.read()
    out.write_bytes(to_jpeg(raw))
    time.sleep(2.0)          # 공용 썸네일 서버의 429 회피 — 캐시되므로 첫 실행에만 든다
    return out


def stage_image(case: ImageCase, temp_dir: str) -> str:
    """캐시 사진을 서버 temp_images(temp_dir)에 battery-<id>.jpg로 복사하고 그 image_id를 돌려준다."""
    image_id = f"battery-{case.id}.jpg"
    shutil.copyfile(cached_path(case), Path(temp_dir) / image_id)
    return image_id


# ── 판정 ──────────────────────────────────────────────────────────────────────

def judge(case: ImageCase, final: str, calls: list) -> dict:
    """한 케이스의 판정 — searched(web_search 호출 여부), query(첫 web_search 검색어), identified(답에 정답 키워드 중 하나)."""
    queries = [str((a or {}).get("query") or "") for n, a in calls if n == "web_search"]
    low = (final or "").lower()
    return {"id": case.id, "expect_search": case.expect_search, "query": queries[0] if queries else "",
            "searched": bool(queries), "identified": any(k.lower() in low for k in case.keywords)}
