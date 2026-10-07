# ──────────────────────────────────────────────────────────────────────────────
# tests/devtools/test_prompts_image.py
# 사진 정체 확인 배터리의 케이스·사진 준비·판정(네트워크 없이 도는 부분). 공용 API는 가짜로 바꿔 라이선스 거부만 본다.
# ──────────────────────────────────────────────────────────────────────────────
import io

import pytest
from PIL import Image

from devtools.eval import prompts_image as pi


def test_image_cases_have_expected_shape():
    pos = [c for c in pi.IMAGE_CASES if c.expect_search]
    neg = [c for c in pi.IMAGE_CASES if not c.expect_search]
    assert len(pos) == 10 and len(neg) == 5
    assert len({c.id for c in pi.IMAGE_CASES}) == 15
    for c in pi.IMAGE_CASES:
        assert c.question and c.keywords
        assert bool(c.commons_title) != bool(c.card_text), c.id      # 실사·합성 둘 중 하나
    assert next(c for c in pi.IMAGE_CASES if c.id == "N5").cache_id == "P1"   # 같은 사진에 감상 질문


def test_license_ok_accepts_only_pd_and_cc0():
    assert pi.license_ok("Public domain") and pi.license_ok("CC0") and pi.license_ok("cc0 1.0")
    assert not pi.license_ok("CC BY-SA 4.0") and not pi.license_ok("CC BY 4.0") and not pi.license_ok("")


def test_card_jpeg_renders_text_as_jpeg():
    data = pi.card_jpeg("GPT-SoVITS")
    assert data[:3] == b"\xff\xd8\xff"
    im = Image.open(io.BytesIO(data))
    assert im.size == (1280, 720) and im.mode == "RGB"


def test_to_jpeg_resizes_long_edge_and_converts_png():
    buf = io.BytesIO()
    Image.new("RGBA", (3000, 1500), (255, 0, 0, 255)).save(buf, format="PNG")
    out = pi.to_jpeg(buf.getvalue())
    im = Image.open(io.BytesIO(out))
    assert im.format == "JPEG" and im.size == (1280, 640)


def test_judge_reads_first_query_and_keywords():
    case = pi.ImageCase("P9", "이 모델 뭐야?", True, ("알리바바", "alibaba"), card_text="Qwen")
    calls = [("web_search", {"query": "Qwen3.8 27B"}), ("read_webpage", {"url": "u"}), ("web_search", {"query": "둘째"})]
    r = pi.judge(case, "알리바바가 만든 모델이에요.", calls)
    assert r == {"id": "P9", "expect_search": True, "query": "Qwen3.8 27B", "searched": True, "identified": True}
    r2 = pi.judge(case, "잘 모르겠어요.", [])
    assert r2["searched"] is False and r2["identified"] is False and r2["query"] == ""


def test_stage_image_copies_cached_card_into_temp_dir(tmp_path, monkeypatch):
    monkeypatch.setattr(pi, "IMAGES_DIR", tmp_path / "cache")
    case = pi.ImageCase("P8", "이게 뭐 하는 거야?", True, ("tts",), card_text="GPT-SoVITS")
    temp = tmp_path / "temp_images"
    temp.mkdir()
    image_id = pi.stage_image(case, str(temp))
    assert image_id == "battery-P8.jpg" and (temp / image_id).read_bytes()[:3] == b"\xff\xd8\xff"
    assert (tmp_path / "cache" / "P8.jpg").exists()          # 캐시도 남는다


def test_commons_thumb_rejects_non_free_license(monkeypatch):
    def fake_api(params):
        return {"query": {"pages": {"1": {"title": params["titles"], "imageinfo": [
            {"url": "https://x/orig.jpg", "thumburl": "https://x/1280.jpg",
             "extmetadata": {"LicenseShortName": {"value": "CC BY-SA 4.0"}}}]}}}}
    monkeypatch.setattr(pi, "_api", fake_api)
    with pytest.raises(ValueError):
        pi.commons_thumb("File:Any.jpg")


def test_commons_thumb_returns_thumb_url_for_cc0(monkeypatch):
    def fake_api(params):
        return {"query": {"pages": {"1": {"title": params["titles"], "imageinfo": [
            {"url": "https://x/orig.jpg", "thumburl": "https://x/1280.jpg",
             "extmetadata": {"LicenseShortName": {"value": "CC0"}}}]}}}}
    monkeypatch.setattr(pi, "_api", fake_api)
    assert pi.commons_thumb("File:Any.jpg") == ("https://x/1280.jpg", "CC0")
