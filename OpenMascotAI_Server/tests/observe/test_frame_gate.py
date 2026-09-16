from PIL import Image, ImageDraw

from Core.observe.frame_gate import _dhash_from_image, compute_dhash, hamming_distance


def _save_gradient(path: str, reverse: bool = False):
    """좌→우 밝기 그라데이션. reverse=True면 방향이 반대라 dHash 전 비트가 뒤집힌다."""
    img = Image.new("L", (320, 200))
    for x in range(320):
        v = 255 - int(x * 255 / 319) if reverse else int(x * 255 / 319)
        for y in range(200):
            img.putpixel((x, y), v)
    img.convert("RGB").save(path, "JPEG")


def test_identical_images_have_zero_distance(tmp_path):
    p1 = str(tmp_path / "a.jpg")
    p2 = str(tmp_path / "b.jpg")
    _save_gradient(p1)
    _save_gradient(p2)
    assert hamming_distance(compute_dhash(p1), compute_dhash(p2)) == 0


def test_small_change_stays_below_default_threshold(tmp_path):
    """구석의 작은 UI 변화(커서 깜빡임, 시계 등)는 기본 임계값(10) 미만이어야 한다."""
    p1 = str(tmp_path / "a.jpg")
    p2 = str(tmp_path / "b.jpg")
    _save_gradient(p1)
    img = Image.open(p1).convert("RGB")
    draw = ImageDraw.Draw(img)
    draw.rectangle([0, 0, 20, 20], fill=(0, 0, 0))  # 320x200 중 20x20 박스만 변경
    img.save(p2, "JPEG")
    dist = hamming_distance(compute_dhash(p1), compute_dhash(p2))
    assert 0 <= dist < 10


def test_screen_switch_exceeds_threshold(tmp_path):
    """화면 전환급 변화(그라데이션 반전 = 전 비트 반전)는 임계값을 크게 넘어야 한다."""
    p1 = str(tmp_path / "a.jpg")
    p2 = str(tmp_path / "b.jpg")
    _save_gradient(p1)
    _save_gradient(p2, reverse=True)
    dist = hamming_distance(compute_dhash(p1), compute_dhash(p2))
    assert dist >= 32


def test_dhash_is_64_bits(tmp_path):
    p1 = str(tmp_path / "a.jpg")
    _save_gradient(p1)
    h = compute_dhash(p1)
    assert isinstance(h, int)
    assert 0 <= h < (1 << 64)


def test_draft_decode_matches_full_decode_on_720p_jpeg(tmp_path):
    """JPEG draft(축소 DCT 디코드)를 써도 720p 원본에서 풀 디코드와 같은 해시가 나와야 한다."""
    p = str(tmp_path / "a.jpg")
    img = Image.new("RGB", (1280, 720))
    draw = ImageDraw.Draw(img)
    for x in range(1280):
        v = int(x * 255 / 1279)
        draw.line([(x, 0), (x, 719)], fill=(v, v, v))
    draw.rectangle([100, 100, 300, 300], fill=(0, 0, 0))
    img.save(p, "JPEG", quality=90)

    with Image.open(p) as ref_img:                          # draft를 호출하지 않은 풀 디코드 경로
        reference = _dhash_from_image(ref_img)

    assert compute_dhash(p) == reference

    with Image.open(p) as draft_img:                        # draft가 실제로 DCT 스케일 디코드를 발동시키는지 확인
        draft_img.draft("L", (72, 64))
        assert draft_img.size == (160, 90)
