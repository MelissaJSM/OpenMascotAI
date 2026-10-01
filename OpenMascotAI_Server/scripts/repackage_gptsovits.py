# ──────────────────────────────────────────────────────────────────────────────
# scripts/repackage_gptsovits.py
# Lib/GptSoVits(완전한 로컬 상태)에서 배포용 GptSoVits.zip을 만든다.
#
# 목적: 배포 zip에 코드 파일(api_v2.py, requirements_onnx.txt 등)의 최신본까지 포함해
# 자기완결로 만든다 — Lib/는 git 추적 밖이라 새 클론에는 이 폴더가 없고 zip이 전부 공급하며,
# 다운로드 해제가 폴더를 통째로 교체해도 손실이 없다 (스펙: 2026-08-05-gptsovits-install-detection).
#
# 업로드 전 검증 2단계를 통과해야만 성공 종료한다:
#  1) 현재 릴리즈 zip과 파일 목록 비교 — 빠지는 파일이 있으면 중단
#  2) 새 zip을 임시 해제해 설치 판정(gptsovits_installed) 통과 확인
#
# 사용: 프로젝트 루트에서  python scripts/repackage_gptsovits.py [--out 경로]
# 업로드는 사용자가 직접 수행한다 (GitHub Release 자산 교체).
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import os
import shutil
import socket
import sys
import tempfile
import urllib.request
import zipfile

_PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, _PROJECT_ROOT)

from Core.runtime.essential_check import gptsovits_installed          # noqa: E402
from Core.manager.registry import GPTSOVITS_URL               # noqa: E402

SRC_DIR = os.path.join(_PROJECT_ROOT, "Lib", "GptSoVits")

# 런타임 잡파일 — 배포 zip에서 제외
_EXCLUDE_DIRS = {"__pycache__", "TEMP"}
_EXCLUDE_SUFFIXES = (".pyc", ".part")


def is_excluded(arcname):
    """배포 제외 대상인지 — 로컬 수집과 릴리즈 목록 비교가 같은 규칙을 쓴다."""
    parts = arcname.split("/")
    return (any(p in _EXCLUDE_DIRS for p in parts[:-1])
            or parts[-1].endswith(_EXCLUDE_SUFFIXES))


def iter_package_files(src_dir):
    """(절대경로, zip 내 경로) 목록 — 잡파일 제외, zip 루트 = src_dir 내용."""
    out = []
    for base, dirs, files in os.walk(src_dir):
        dirs[:] = [d for d in dirs if d not in _EXCLUDE_DIRS]
        for name in files:
            abs_path = os.path.join(base, name)
            arcname = os.path.relpath(abs_path, src_dir).replace(os.sep, "/")
            if is_excluded(arcname):
                continue
            out.append((abs_path, arcname))
    return out


def missing_from_new(old_names, new_names):
    """현재 릴리즈에는 있는데 새 zip에는 없는 파일 목록 (있으면 업로드 금지)."""
    return sorted(set(old_names) - set(new_names))


def build_zip(src_dir, out_path):
    """out_path에 원자적으로 쓴다 (out_path + '.part'에 쓰고 완료 시 교체)."""
    files = iter_package_files(src_dir)
    part_path = out_path + ".part"
    with zipfile.ZipFile(part_path, "w", zipfile.ZIP_DEFLATED) as zf:
        for i, (abs_path, arcname) in enumerate(files):
            zf.write(abs_path, arcname)
            if i % 50 == 0:
                print(f"  압축 중... ({i + 1}/{len(files)})", flush=True)
    os.replace(part_path, out_path)
    return len(files)


def verify_extracted_dir(extracted_dir):
    """해제 결과가 설치 판정을 통과하는지 (업로드 전 최종 확인)."""
    return gptsovits_installed(extracted_dir)


def fetch_release_namelist(url, tmp_dir):
    """현재 릴리즈 zip을 임시로 받아 파일 목록을 돌려준다. 실패 시 예외 전파."""
    socket.setdefaulttimeout(60)
    tmp_zip = os.path.join(tmp_dir, "release_current.zip")
    print(f"현재 릴리즈 zip 다운로드 중 (목록 비교용): {url}", flush=True)

    def _hook(blocks, block_size, total):
        received = blocks * block_size
        if total > 0 and blocks % 2000 == 0:
            print(f"  {received / 1e6:.0f}/{total / 1e6:.0f} MB", flush=True)

    urllib.request.urlretrieve(url, tmp_zip, reporthook=_hook)
    with zipfile.ZipFile(tmp_zip) as zf:
        return [n for n in zf.namelist() if not n.endswith("/")]


def main():
    parser = argparse.ArgumentParser(description="GptSoVits 배포 zip 재패키징")
    parser.add_argument(
        "--out", default=os.path.join(tempfile.gettempdir(), "GptSoVits.zip"),
        help="출력 zip 경로 (기본: 시스템 임시 폴더)")
    args = parser.parse_args()

    if not gptsovits_installed(SRC_DIR):
        print(f"[오류] {SRC_DIR} 가 완전한 상태가 아닙니다 — "
              "관리 UI에서 GptSoVits를 먼저 설치하세요.")
        return 1

    print(f"zip 생성: {args.out}", flush=True)
    count = build_zip(SRC_DIR, args.out)
    print(f"파일 {count}개 압축 완료", flush=True)

    tmp_dir = tempfile.mkdtemp(prefix="gptsovits_repack_")
    try:
        try:
            old_names = fetch_release_namelist(GPTSOVITS_URL, tmp_dir)
        except Exception as e:
            print(f"[오류] 현재 릴리즈 zip을 받지 못했습니다 ({e}) — "
                  "검증 없이 업로드하지 않습니다. 네트워크 확인 후 재실행하세요.")
            return 1

        old_names = [n for n in old_names if not is_excluded(n)]
        with zipfile.ZipFile(args.out) as zf:
            new_names = [n for n in zf.namelist() if not n.endswith("/")]
        missing = missing_from_new(old_names, new_names)
        if missing:
            print(f"[오류] 새 zip에서 빠진 파일 {len(missing)}개 — 업로드 금지:")
            for n in missing[:50]:
                print(f"  - {n}")
            return 1
        added = sorted(set(new_names) - set(old_names))
        print(f"목록 비교 통과 — 빠진 파일 0, 추가된 파일 {len(added)}개:")
        for n in added[:50]:
            print(f"  + {n}")

        extract_dir = os.path.join(tmp_dir, "extracted")
        with zipfile.ZipFile(args.out) as zf:
            zf.extractall(extract_dir)
        if not verify_extracted_dir(extract_dir):
            print("[오류] 해제 검증 실패 — 새 zip이 설치 판정을 통과하지 못합니다.")
            return 1
        print("해제 검증 통과 (gptsovits_installed = True)")
    finally:
        shutil.rmtree(tmp_dir, ignore_errors=True)

    print(f"\n완료! 업로드할 파일: {args.out}")
    print("GitHub Release(gptsovits 태그)의 GptSoVits.zip 자산을 이 파일로 교체하세요.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
