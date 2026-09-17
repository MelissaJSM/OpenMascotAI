# ──────────────────────────────────────────────────────────────────────────────
# Core/observe/frame_gate.py
# 스크린샷 프레임의 변화 감지 게이트.
# 9x8 그레이스케일 축소 후 인접 픽셀 밝기 비교(dHash)로 64비트 지문을 만들고,
# 해밍 거리로 두 프레임의 시각적 차이를 측정한다. LLM 호출 없이 코드로만 동작.
# 자체 try/except가 없으므로 손상된 파일/없는 파일에서 PIL.UnidentifiedImageError/
# FileNotFoundError가 그대로 전파된다. 예외 처리는 호출자의 책임이다.
# compute_dhash는 handler.py의 _stage_gate가(스레드에서), hamming_distance는 gate.py의 ObserveGate가 부른다.
# EN: dHash-based frame change detector — 64-bit fingerprint from a 9x8 grayscale thumbnail, compared by
#     Hamming distance. Pure code, no LLM. Used by observe/handler.py (compute_dhash) and observe/gate.py.
# ──────────────────────────────────────────────────────────────────────────────
from PIL import Image


def _dhash_from_image(img: Image.Image) -> int:
    """열린 PIL 이미지에서 64비트 dHash를 계산한다(그레이스케일 9x8 축소 → 인접 픽셀 비교)."""
    gray = img.convert("L").resize((9, 8), Image.LANCZOS)
    pixels = gray.tobytes()

    bits = 0
    for row in range(8):
        for col in range(8):
            left = pixels[row * 9 + col]
            right = pixels[row * 9 + col + 1]
            bits = (bits << 1) | (1 if left > right else 0)
    return bits


def compute_dhash(image_path: str) -> int:
    """이미지 파일의 64비트 dHash를 계산한다."""
    with Image.open(image_path) as img:
        try:
            # JPEG DCT 스케일 디코드로 미리 축소해 그레이스케일 변환 전 픽셀 수를 줄인다.
            # 9x8까지 어차피 다시 축소하므로 해시는 실질 동일하다(임계값 10 대비 ≤2비트 편차 가능). 다른 포맷은 no-op.
            img.draft("L", (72, 64))
        except Exception:
            pass
        return _dhash_from_image(img)


def hamming_distance(a: int, b: int) -> int:
    """두 dHash 사이에 다른 비트 수 (0~64)."""
    return bin(a ^ b).count("1")
