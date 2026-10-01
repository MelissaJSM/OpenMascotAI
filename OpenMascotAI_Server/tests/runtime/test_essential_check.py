# Core/runtime/essential_check.py 커버: 필수 파일 상태 판정(ok/missing/damaged/skipped).
# 실제 파일시스템(tmp_path)에 키 파일·가짜 아카이브를 배치해 검증한다.
import io
import os
import tarfile
import zipfile

import pytest

import Core.runtime.essential_check as ec
from Core.runtime.essential_check import CheckResult, check_essential_files
from Core.emotion.onnx_classifier import REQUIRED_FILES


class _Item:
    """EssentialItem 대역 (덕 타이핑 — key/save_dir/extract_dir/source/enabled만 사용)."""

    def __init__(self, key, save_dir, extract_dir="",
                 source="https://example.com/x.zip", enabled=True, cuda_version=""):
        self.key = key
        self.save_dir = save_dir
        self.extract_dir = extract_dir
        self.source = source
        self.enabled = enabled
        self.cuda_version = cuda_version


def _one(items, system="Windows"):
    results = check_essential_files(items, system=system)
    assert len(results) == 1
    return results[0]


# ── LlamaCpp ─────────────────────────────────────────────────────────

WIN_ARCHIVE = "llama-b10245-bin-win-vulkan-x64.zip"
LINUX_ARCHIVE = "llama-b10245-bin-ubuntu-vulkan-x64.tar.gz"


def _llama_item(tmp_path):
    d = tmp_path / "LlamaCpp"
    d.mkdir(exist_ok=True)
    return _Item("LlamaCpp", str(d), source="")


def test_llamacpp_ok_when_extracted_exe_exists(tmp_path):
    item = _llama_item(tmp_path)
    exe = tmp_path / "LlamaCpp" / "bin" / "win-vulkan-b10245" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")

    result = _one([item])
    assert result.status == "ok"
    assert "b10245" in result.detail          # 설치 빌드 표시


def test_llamacpp_ok_when_valid_archive_exists(tmp_path):
    item = _llama_item(tmp_path)
    with zipfile.ZipFile(tmp_path / "LlamaCpp" / WIN_ARCHIVE, "w") as zf:
        zf.writestr("llama-server.exe", "exe")

    result = _one([item])
    assert result.status == "ok"
    assert "b10245" in result.detail


def test_llamacpp_uses_highest_build_for_verdict(tmp_path):
    """구버전 해제본 + 신버전 아카이브가 섞여 있으면 최고 빌드로 판정한다."""
    item = _llama_item(tmp_path)
    exe = tmp_path / "LlamaCpp" / "bin" / "win-vulkan-b10186" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")
    with zipfile.ZipFile(tmp_path / "LlamaCpp" / WIN_ARCHIVE, "w") as zf:
        zf.writestr("llama-server.exe", "exe")

    result = _one([item])
    assert result.status == "ok"
    assert "b10245" in result.detail


def test_llamacpp_ok_when_exe_exists_even_if_archive_corrupt(tmp_path):
    """같은 빌드의 exe가 있으면 아카이브가 손상돼도 ok — 기동은 해제본으로 되고
    resolve_server_binary는 재해제하지 않는다."""
    item = _llama_item(tmp_path)
    exe = tmp_path / "LlamaCpp" / "bin" / "win-vulkan-b10245" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")
    (tmp_path / "LlamaCpp" / WIN_ARCHIVE).write_bytes(b"not a zip")

    result = _one([item])
    assert result.status == "ok"


def test_llamacpp_damaged_when_newer_archive_corrupt_despite_older_exe(tmp_path):
    """상위 빌드 아카이브가 손상이면 하위 빌드 exe가 있어도 damaged —
    resolve_server_binary도 최고 빌드를 골라 실패하므로 점검·기동이 같은 답을 낸다."""
    item = _llama_item(tmp_path)
    exe = tmp_path / "LlamaCpp" / "bin" / "win-vulkan-b10186" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")
    (tmp_path / "LlamaCpp" / WIN_ARCHIVE).write_bytes(b"not a zip")   # b10245 손상

    result = _one([item])
    assert result.status == "damaged"


def test_llamacpp_linux_valid_targz_ok(tmp_path):
    d = tmp_path / "LlamaCpp"
    d.mkdir()
    item = _Item("LlamaCpp", str(d), source="")
    with tarfile.open(d / LINUX_ARCHIVE, "w:gz") as tf:
        data = b"exe"
        info = tarfile.TarInfo(name="llama-server")
        info.size = len(data)
        tf.addfile(info, io.BytesIO(data))

    assert _one([item], system="Linux").status == "ok"


def test_llamacpp_damaged_when_archive_unreadable(tmp_path):
    item = _llama_item(tmp_path)
    (tmp_path / "LlamaCpp" / WIN_ARCHIVE).write_bytes(b"not a zip")

    result = _one([item])
    assert result.status == "damaged"
    assert "열리지" in result.detail


def test_llamacpp_damaged_when_only_part_file(tmp_path):
    item = _llama_item(tmp_path)
    (tmp_path / "LlamaCpp" / (WIN_ARCHIVE + ".part")).write_bytes(b"partial")

    result = _one([item])
    assert result.status == "damaged"
    assert ".part" in result.detail


def test_llamacpp_missing_when_nothing_exists(tmp_path):
    assert _one([_llama_item(tmp_path)]).status == "missing"


def test_llamacpp_archive_ok_still_reports_part_residue(tmp_path):
    """아카이브로 정상 판정될 때도 .part 잔재가 있으면 detail로 알린다."""
    item = _llama_item(tmp_path)
    with zipfile.ZipFile(tmp_path / "LlamaCpp" / WIN_ARCHIVE, "w") as zf:
        zf.writestr("llama-server.exe", "exe")
    (tmp_path / "LlamaCpp" / (WIN_ARCHIVE + ".part")).write_bytes(b"p")

    result = _one([item])
    assert result.status == "ok"
    assert "중단된 흔적" in result.detail


def test_llamacpp_linux_unreadable_targz_damaged(tmp_path):
    """gzip 헤더부터 깨진 tar.gz는 damaged로 판정된다."""
    d = tmp_path / "LlamaCpp"
    d.mkdir()
    item = _Item("LlamaCpp", str(d), source="")
    (d / LINUX_ARCHIVE).write_bytes(b"not a tar.gz")

    result = _one([item], system="Linux")
    assert result.status == "damaged"
    assert "열리지" in result.detail


# ── LlamaCppCuda (선택 항목, 스펙 2026-09-07 §3-5) ───────────────────────────

def _cuda_item(tmp_path, enabled=True, reason=""):
    d = tmp_path / "LlamaCpp"
    d.mkdir(exist_ok=True)
    item = _Item("LlamaCppCuda", str(d), source="", enabled=enabled, cuda_version="13.3")
    item.disabled_reason = reason
    return item


def test_cuda_ok_when_exe_and_cudart_marker_exist(tmp_path):
    item = _cuda_item(tmp_path)
    d = tmp_path / "LlamaCpp" / "bin" / "win-cuda-13.3-b10830"
    d.mkdir(parents=True)
    (d / "llama-server.exe").write_text("exe")
    (d / "cudart64_13.dll").write_text("rt")
    r = _one([item])
    assert r.status == "ok" and r.label == "llama.cpp (CUDA 13.3)" and "b10830" in r.detail


def _cuda_line_item(tmp_path):
    """레지스트리가 지금 싣는 모양 — cuda_version은 줄("13")이다(계획 S5)."""
    item = _cuda_item(tmp_path)
    item.cuda_version = "13"
    return item


def test_cuda_line_item_labels_with_installed_minor_version(tmp_path):
    """줄 항목("13")은 소수 버전과 무관하게 설치본을 찾고, 라벨은 그 실제 버전(개발 PC의 13.3)이다."""
    item = _cuda_line_item(tmp_path)
    d = tmp_path / "LlamaCpp" / "bin" / "win-cuda-13.3-b10903"
    d.mkdir(parents=True)
    (d / "llama-server.exe").write_text("exe")
    (d / "cudart64_13.dll").write_text("rt")
    r = _one([item])
    assert r.status == "ok" and r.label == "llama.cpp (CUDA 13.3)" and "b10903" in r.detail


def test_cuda_line_item_without_install_uses_line_label(tmp_path):
    r = _one([_cuda_line_item(tmp_path)])
    assert r.status == "skipped" and r.label == "llama.cpp (CUDA 13.x)" and "선택" in r.detail


def test_cuda_line_item_sees_newer_minor_part_residue(tmp_path):
    """받다 만 13.4 cudart도 13 줄의 잔재다 — 옛 고정 버전(13.3)만 보면 놓친다."""
    item = _cuda_line_item(tmp_path)
    (tmp_path / "LlamaCpp" / "cudart-llama-bin-win-cuda-13.4-x64.zip.part").write_text("x")
    r = _one([item])
    assert r.status == "damaged" and ".part" in r.detail


def _pending_cuda_layout(tmp_path, with_old_install=True):
    """새 13.4 본체(b11312)만 받고 cudart 단계에서 취소·패널 종료한 모양 — 13.3 설치본·13.3 cudart는 그대로."""
    d = tmp_path / "LlamaCpp"
    if with_old_install:
        old = d / "bin" / "win-cuda-13.3-b10903"
        old.mkdir(parents=True)
        (old / "llama-server.exe").write_text("exe")
        (old / "cudart64_13.dll").write_text("rt")
    d.mkdir(exist_ok=True)
    for name, member in (("cudart-llama-bin-win-cuda-13.3-x64.zip", "cudart64_13.dll"),
                         ("llama-b11312-bin-win-cuda-13.4-x64.zip", "llama-server.exe")):
        with zipfile.ZipFile(d / name, "w") as zf:
            zf.writestr(member, "x")


def test_cuda_line_item_reports_running_install_while_cudart_pending(tmp_path):
    """13.4 본체만 받고 cudart가 없으면 기동(resolve)처럼 13.3 설치본을 보고하고 cudart 대기를 덧붙인다 —
    아카이브를 설치로 치면 "llama.cpp (CUDA 13.4) ok — 설치 빌드: b11312"로 잘못 알린다."""
    item = _cuda_line_item(tmp_path)
    _pending_cuda_layout(tmp_path)
    r = _one([item])
    assert r.status == "ok" and r.label == "llama.cpp (CUDA 13.3)"
    assert "설치 빌드: b10903" in r.detail and "cudart 대기" in r.detail
    assert "설치 빌드: b11312" not in r.detail


def test_cuda_line_item_with_only_pending_body_is_not_installed(tmp_path):
    """기댈 설치본 없이 본체만 있으면 기동도 미설치로 본다 — 선택 항목이라 skipped, 대기 안내를 단다."""
    item = _cuda_line_item(tmp_path)
    _pending_cuda_layout(tmp_path, with_old_install=False)
    r = _one([item])
    assert r.status == "skipped" and r.label == "llama.cpp (CUDA 13.x)" and "cudart 대기" in r.detail


def test_cuda_missing_is_optional_not_blocking(tmp_path):
    """미설치 CUDA는 'skipped'(선택 항목) — 기동 점검 요약의 문제 건수에 들어가지 않는다."""
    r = _one([_cuda_item(tmp_path)])
    assert r.status == "skipped" and "선택" in r.detail


def test_cuda_disabled_reports_reason(tmp_path):
    r = _one([_cuda_item(tmp_path, enabled=False, reason="NVIDIA GPU 없음")])
    assert r.status == "skipped" and r.detail == "NVIDIA GPU 없음"


def test_cuda_part_residue_detected(tmp_path):
    item = _cuda_item(tmp_path)
    (tmp_path / "LlamaCpp" / "cudart-llama-bin-win-cuda-13.3-x64.zip.part").write_text("x")
    r = _one([item])
    assert r.status == "damaged" and ".part" in r.detail


def test_vulkan_part_residue_does_not_damage_cuda_item(tmp_path):
    """두 항목이 Lib/LlamaCpp를 공유한다 — Vulkan 쪽 중단 잔재가 CUDA를 손상으로 몰면 안 된다."""
    (tmp_path / "LlamaCpp").mkdir(exist_ok=True)
    (tmp_path / "LlamaCpp" / "llama-b1-bin-win-vulkan-x64.zip.part").write_text("x")

    assert _one([_cuda_item(tmp_path)]).status == "skipped"
    assert _one([_llama_item(tmp_path)]).status == "damaged"


def test_cuda_part_residue_does_not_damage_vulkan_item(tmp_path):
    (tmp_path / "LlamaCpp").mkdir(exist_ok=True)
    (tmp_path / "LlamaCpp" / "llama-b1-bin-win-cuda-13.3-x64.zip.part").write_text("x")

    assert _one([_llama_item(tmp_path)]).status == "missing"
    assert _one([_cuda_item(tmp_path)]).status == "damaged"


def test_cuda_enabled_without_version_is_skipped_not_crash(tmp_path):
    """레지스트리 계약 위반(활성인데 버전 없음)이 점검을 터뜨리지 않는다."""
    d = tmp_path / "LlamaCpp"
    d.mkdir(exist_ok=True)
    item = _Item("LlamaCppCuda", str(d), source="", cuda_version="")
    r = _one([item])
    assert r.status == "skipped" and r.detail == "CUDA 버전 미정"
    assert r.label == "llama.cpp (CUDA)"


def test_cuda_on_linux_is_skipped_without_scanning(tmp_path):
    """이 프로그램은 리눅스에서 CUDA 빌드를 쓰지 않는다(llama.cpp 릴리스에는 우분투 CUDA 빌드도 있다 — 묶음 S10) —
    활성 항목이 흘러들어와도 스캔하지 않고 skipped, 사유는 '없다'가 아니라 '쓰지 않는다'."""
    r = _one([_cuda_item(tmp_path)], system="Linux")
    assert r.status == "skipped" and "쓰지 않습니다" in r.detail and "프리빌드가 없습니다" not in r.detail


def test_vulkan_part_regex_still_covers_cuda_body_residue(tmp_path):
    item = _llama_item(tmp_path)
    (tmp_path / "LlamaCpp" / "llama-b1-bin-win-cuda-12.4-x64.zip.part").write_text("x")
    assert ec._llama_part_exists(item.save_dir)


# ── 해제형 (GptSoVits / Ffmpeg) ───────────────────────────────────────


def test_gptsovits_ok_with_key_file_and_zip_artifacts(tmp_path):
    extract = tmp_path / "GptSoVits"
    (extract / "GPT_SoVITS" / "text").mkdir(parents=True)
    (extract / "api_v2.py").write_text("tts")
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/GptSoVits.zip")

    assert _one([item]).status == "ok"


def test_gptsovits_missing_when_dir_absent_or_empty(tmp_path):
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(tmp_path / "GptSoVits"),
                 source="https://example.com/GptSoVits.zip")
    assert _one([item]).status == "missing"

    (tmp_path / "GptSoVits").mkdir()  # 빈 폴더도 미설치
    assert _one([item]).status == "missing"


def test_gptsovits_missing_when_only_some_files_remain(tmp_path):
    """zip 해제본(GPT_SoVITS/text/)이 없고 파일 몇 개만 남은 폴더(수동 복사·옛 잔재)는 미설치 — 다운로드 안내와
    잔재 안내를 함께 담는다. Lib/는 git 추적 밖이라 '리포 기본 파일'이라는 상태는 없다."""
    extract = tmp_path / "GptSoVits"
    extract.mkdir()
    (extract / "api_v2.py").write_text("tts")
    (extract / "requirements_onnx.txt").write_text("x")
    (tmp_path / "GptSoVits.zip.part").write_bytes(b"p")
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/GptSoVits.zip")

    result = _one([item])
    assert result.status == "missing"
    assert "일부 파일만 남아 있음" in result.detail and "리포" not in result.detail
    assert "중단된 흔적" in result.detail


def test_gptsovits_installed_predicate(tmp_path):
    """downloads.py가 재사용하는 공개 판정 함수의 3케이스."""
    extract = tmp_path / "GptSoVits"
    extract.mkdir()
    assert ec.gptsovits_installed(str(extract)) is False       # 빈 폴더

    (extract / "api_v2.py").write_text("tts")
    assert ec.gptsovits_installed(str(extract)) is False       # 키 파일만(zip 해제본 아님)

    (extract / "GPT_SoVITS" / "text").mkdir(parents=True)
    assert ec.gptsovits_installed(str(extract)) is True        # 완전

    os.remove(extract / "api_v2.py")
    assert ec.gptsovits_installed(str(extract)) is False       # text만


@pytest.mark.parametrize("api,txt", [(a, t) for a in ("none", "file") for t in ("none", "dir")])
def test_check_result_ok_matches_predicate(tmp_path, api, txt):
    """상태 판정 ok ⟺ gptsovits_installed True — 프로브가 어긋나면 여기서 잡힌다."""
    extract = tmp_path / "GptSoVits"
    extract.mkdir()
    if api == "file":
        (extract / "api_v2.py").write_text("tts")
    if txt == "dir":
        (extract / "GPT_SoVITS" / "text").mkdir(parents=True)
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/GptSoVits.zip")
    assert (_one([item]).status == "ok") is ec.gptsovits_installed(str(extract))


def test_gptsovits_damaged_when_api_v2_absent_despite_zip_artifacts(tmp_path):
    extract = tmp_path / "GptSoVits"
    (extract / "GPT_SoVITS" / "text").mkdir(parents=True)
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/GptSoVits.zip")

    result = _one([item])
    assert result.status == "damaged"
    assert "api_v2.py" in result.detail


def test_residue_reported_in_detail_when_ok(tmp_path):
    """정상 설치인데 .tmp/.part 잔재가 남았으면 detail로만 알린다."""
    extract = tmp_path / "GptSoVits"
    (extract / "GPT_SoVITS" / "text").mkdir(parents=True)
    (extract / "api_v2.py").write_text("tts")
    (tmp_path / "GptSoVits.tmp").mkdir()
    (tmp_path / "GptSoVits.zip.part").write_bytes(b"p")
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/GptSoVits.zip")

    result = _one([item])
    assert result.status == "ok"
    assert "중단된 흔적" in result.detail


def test_ffmpeg_enabled_checks_exe(tmp_path):
    extract = tmp_path / "ffmpeg"
    extract.mkdir()
    (extract / "ffmpeg.exe").write_text("exe")
    item = _Item("Ffmpeg", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/ffmpeg.zip")
    assert _one([item]).status == "ok"

    os.remove(extract / "ffmpeg.exe")
    (extract / "avcodec-62.dll").write_text("dll")
    result = _one([item])
    assert result.status == "damaged"
    assert "ffmpeg.exe" in result.detail


# ── 비활성 항목 (리눅스 ffmpeg) ───────────────────────────────────────


def test_disabled_ffmpeg_skipped_when_system_ffmpeg_exists(tmp_path, monkeypatch):
    monkeypatch.setattr(ec.shutil, "which", lambda name: "/usr/bin/ffmpeg")
    item = _Item("Ffmpeg", str(tmp_path), enabled=False)

    result = _one([item], system="Linux")
    assert result.status == "skipped"
    assert result.detail == ""


def test_disabled_ffmpeg_skipped_with_apt_hint_when_absent(tmp_path, monkeypatch):
    monkeypatch.setattr(ec.shutil, "which", lambda name: None)
    item = _Item("Ffmpeg", str(tmp_path), enabled=False)

    result = _one([item], system="Linux")
    assert result.status == "skipped"
    assert "apt install ffmpeg" in result.detail


# ── HF 모델 폴더 (Emotion / Router) ───────────────────────────────────


def test_model_dir_ok_with_all_required_files(tmp_path):
    d = tmp_path / "Emotion"
    d.mkdir()
    for name in REQUIRED_FILES:
        (d / name).write_text("x")

    assert _one([_Item("Emotion", str(d))]).status == "ok"


def test_model_dir_missing_when_absent_or_empty(tmp_path):
    item = _Item("Emotion", str(tmp_path / "Emotion"))
    assert _one([item]).status == "missing"

    (tmp_path / "Emotion").mkdir()
    assert _one([item]).status == "missing"


def test_model_dir_damaged_when_partial(tmp_path):
    d = tmp_path / "Emotion"
    d.mkdir()
    (d / "model.onnx").write_text("x")  # tokenizer.json/config.json 누락

    result = _one([_Item("Emotion", str(d))])
    assert result.status == "damaged"
    assert "tokenizer.json" in result.detail


# ── 견고성 ───────────────────────────────────────────────────────────


def test_oserror_reported_as_damaged(tmp_path, monkeypatch):
    d = tmp_path / "Emotion"
    d.mkdir()

    def _boom(path):
        raise OSError("permission denied")
    monkeypatch.setattr(ec.os, "listdir", _boom)

    result = _one([_Item("Emotion", str(d))])
    assert result.status == "damaged"
    assert "오류" in result.detail


def test_non_oserror_is_also_reported_as_damaged(tmp_path):
    """한 항목의 어떤 예외도 나머지 항목 점검을 접게 두지 않는다."""
    class _Boom:
        key = "Emotion"
        save_dir = property(lambda self: (_ for _ in ()).throw(ValueError("bad item")))

    results = check_essential_files([_Boom(), _Item("Speaker", str(tmp_path))],
                                    system="Windows")
    assert results[0].status == "damaged" and "bad item" in results[0].detail
    assert results[1].key == "Speaker"      # 뒤 항목까지 계속 점검한다


def test_results_preserve_item_order(tmp_path):
    items = [_Item("Emotion", str(tmp_path / "a")), _Item("Speaker", str(tmp_path / "b"))]
    assert [r.key for r in check_essential_files(items, system="Windows")] \
        == ["Emotion", "Speaker"]
