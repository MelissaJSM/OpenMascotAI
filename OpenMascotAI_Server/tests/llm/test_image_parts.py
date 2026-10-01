# ──────────────────────────────────────────────────────────────────────────────
# tests/llm/test_image_parts.py
# 첨부 이미지의 실제 형식 판별(Core/llm/payload.image_mime) — 바이트 머리(매직 넘버)로 JPEG·PNG만 받고 data URL에 그 MIME을
# 붙인다. GIF·WebP·알 수 없는 바이트는 붙이지 않고 모델에게 사유를 알린다(Anthropic은 표기와 실제 형식이 다르면 거부한다).
# EN: Attached-image format sniffing — JPEG/PNG by magic number get the right MIME in the data URL; anything else is
#     dropped and the model is told why (the Anthropic path rejects a media_type that does not match the bytes).
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.llm.payload as payload
from Core.llm.providers.anthropic_native import to_anthropic_messages

JPEG = b"\xff\xd8\xff\xe0" + b"\x00" * 16
PNG = b"\x89PNG\r\n\x1a\n" + b"\x00" * 16
WEBP = b"RIFF\x24\x00\x00\x00WEBPVP8 " + b"\x00" * 16
GIF = b"GIF89a" + b"\x00" * 16


@pytest.mark.parametrize("data,mime", [
    (JPEG, "image/jpeg"), (PNG, "image/png"), (b"\x89PNG", "image/png"),
    (WEBP, None), (GIF, None), (b"fake-bytes", None), (b"", None),
])
def test_image_mime_follows_the_magic_number(data, mime):
    assert payload.image_mime(data) == mime


def _write(tmp_path, name, data):
    p = tmp_path / name
    p.write_bytes(data)
    return str(p)


def test_png_is_attached_with_a_png_data_url_even_if_named_jpg(tmp_path):
    msgs = [{"role": "user", "content": "봐줘"}]
    out = payload._attach_images(msgs, [_write(tmp_path, "shot.jpg", PNG)])
    part = out[-1]["content"][0]
    assert part["type"] == "image_url" and part["image_url"]["url"].startswith("data:image/png;base64,")


def test_anthropic_block_gets_the_real_media_type(tmp_path):
    out = payload._attach_images([{"role": "user", "content": "봐줘"}], [_write(tmp_path, "a.png", PNG)])
    _, msgs = to_anthropic_messages(out, replay=None)
    assert msgs[0]["content"][0]["source"]["media_type"] == "image/png"


def test_unsupported_image_is_dropped_and_the_model_is_told(tmp_path):
    """WebP는 업로드는 받지만 모델에게는 붙이지 않는다 — 대신 사용자에게 PNG·JPG로 다시 보내 달라고 하라는 안내를 싣는다."""
    out = payload._attach_images([{"role": "user", "content": "이 사진 뭐야?"}],
                                 [_write(tmp_path, "a.webp", WEBP)])
    content = out[-1]["content"]
    assert isinstance(content, str), "붙인 이미지가 없으면 글 메시지 그대로"
    assert content.startswith("이 사진 뭐야?") and payload.UNSUPPORTED_IMAGE_NOTE.format(count=1) in content


def test_mixed_images_keep_the_good_one_and_note_the_rest(tmp_path):
    out = payload._attach_images([{"role": "user", "content": "둘 다 봐줘"}],
                                 [_write(tmp_path, "a.jpg", JPEG), _write(tmp_path, "b.gif", GIF)])
    content = out[-1]["content"]
    assert [p["type"] for p in content] == ["image_url", "text", "text"]
    assert content[0]["image_url"]["url"].startswith("data:image/jpeg;base64,")
    assert content[1]["text"] == "둘 다 봐줘"
    assert content[2]["text"] == payload.UNSUPPORTED_IMAGE_NOTE.format(count=1)
