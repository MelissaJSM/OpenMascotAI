# ──────────────────────────────────────────────────────────────────────────────
# tests/test_setup_env.py
# 환경 세팅 본체(scripts/setup_env.py)의 점검/설치 로직 테스트.
# scripts/는 패키지가 아니므로 importlib로 직접 로드한다.
# ──────────────────────────────────────────────────────────────────────────────
import importlib.util
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[1]

_spec = importlib.util.spec_from_file_location(
    "setup_env", ROOT / "scripts" / "setup_env.py")
setup_env = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(setup_env)


# ── Python 버전 ──────────────────────────────────────────────
def test_check_python_in_range():
    assert setup_env.check_python((3, 13)).status == setup_env.OK


def test_check_python_out_of_range():
    item = setup_env.check_python((3, 10))
    assert item.status == setup_env.FAIL
    assert "3.11" in item.advice


# ── MySQL 점검 부재 가드 (SQLite 전환) ───────────────────────
def test_check_mysql_is_removed():
    """SQLite 전환(2026-08-06)으로 MySQL 서버 점검은 소멸했다 — 부활 방지."""
    assert not hasattr(setup_env, "check_mysql")


# ── Vulkan ──────────────────────────────────────────────────
def test_check_vulkan_present():
    assert setup_env.check_vulkan(system="Linux", present=True).status == setup_env.OK


def test_check_vulkan_missing_linux():
    item = setup_env.check_vulkan(system="Linux", present=False)
    assert item.status == setup_env.WARN
    assert "libvulkan1" in item.advice


def test_check_vulkan_missing_windows():
    item = setup_env.check_vulkan(system="Windows", present=False)
    assert item.status == setup_env.WARN
    assert "드라이버" in item.advice


# ── ffmpeg / webkit (리눅스 전용) ────────────────────────────
def test_check_ffmpeg_found():
    item = setup_env.check_ffmpeg_linux(which=lambda _: "/usr/bin/ffmpeg")
    assert item.status == setup_env.OK


def test_check_ffmpeg_missing():
    item = setup_env.check_ffmpeg_linux(which=lambda _: None)
    assert item.status == setup_env.WARN
    assert "apt install ffmpeg" in item.advice


def test_check_webkit_missing():
    item = setup_env.check_webkit_linux(call=lambda cmd, **kw: 1,
                                        which=lambda _: "/usr/bin/dpkg")
    assert item.status == setup_env.WARN
    assert "[선택]" in item.advice


def test_check_webkit_ok():
    item = setup_env.check_webkit_linux(call=lambda cmd, **kw: 0,
                                        which=lambda _: "/usr/bin/dpkg")
    assert item.status == setup_env.OK


def test_check_webkit_no_dpkg():
    """데비안 계열이 아니면(dpkg 부재) 점검을 생략하고 안내만 한다 (FileNotFoundError 방지)."""
    item = setup_env.check_webkit_linux(which=lambda _: None)
    assert item.status == setup_env.INFO
    assert "dpkg" in item.advice


# ── 빌드 도구 (리눅스 전용, 설치 전 게이트) ───────────────────
def test_check_build_tools_windows_returns_none():
    """윈도우는 프리빌드 휠을 쓰므로 점검 자체를 생략한다."""
    assert setup_env.check_build_tools_linux(system="Windows") is None


def test_check_build_tools_ok():
    item = setup_env.check_build_tools_linux(
        system="Linux", header_present=True,
        which=lambda _: "/usr/bin/g++", find_spec=lambda _: None)
    assert item.status == setup_env.OK


def test_check_build_tools_missing_header():
    """Python.h 부재 → 버전 맞는 python3.X-dev 안내와 함께 FAIL."""
    item = setup_env.check_build_tools_linux(
        system="Linux", header_present=False,
        which=lambda _: "/usr/bin/g++", find_spec=lambda _: None,
        version_info=(3, 13))
    assert item.status == setup_env.FAIL
    assert "python3.13-dev" in item.advice
    assert "[필수]" in item.advice


def test_check_build_tools_missing_gxx():
    item = setup_env.check_build_tools_linux(
        system="Linux", header_present=True,
        which=lambda _: None, find_spec=lambda _: None)
    assert item.status == setup_env.FAIL
    assert "build-essential" in item.advice


def test_check_build_tools_deps_already_installed():
    """mecab·jieba_fast가 이미 venv에 있으면 컴파일이 없으므로 헤더가 없어도 OK."""
    item = setup_env.check_build_tools_linux(
        system="Linux", header_present=False,
        which=lambda _: None, find_spec=lambda name: object())
    assert item.status == setup_env.OK


def test_main_blocks_on_missing_build_tools(monkeypatch, capsys):
    """리눅스에서 빌드 도구 FAIL이면 pip 설치를 시작하지 않고 즉시 1로 종료."""
    monkeypatch.setattr(setup_env.sys, "prefix", "/venv")
    monkeypatch.setattr(setup_env.sys, "base_prefix", "/usr")
    monkeypatch.setattr(setup_env.platform, "system", lambda: "Linux")
    monkeypatch.setattr(
        setup_env, "check_build_tools_linux",
        lambda: setup_env.CheckItem("빌드 도구 (python3-dev)", setup_env.FAIL,
                                    "sudo apt install python3.13-dev [필수]"))
    called = []
    monkeypatch.setattr(setup_env, "run_install",
                        lambda *a, **kw: called.append(1) or None)
    assert setup_env.main() == 1
    assert not called
    assert "python3.13-dev" in capsys.readouterr().out


# ── 필수 파일(관리 UI 다운로드 대상) ─────────────────────────
def test_check_essentials_empty_tree(tmp_path):
    items = setup_env.check_essentials(str(tmp_path), system="Windows")
    assert len(items) == 4  # llama.cpp/TTS/ffmpeg/감정 (검색분류 라우터 퇴역 2026-09-02)
    assert all(it.status == setup_env.INFO for it in items)


def test_check_essentials_linux_has_no_ffmpeg_item(tmp_path):
    items = setup_env.check_essentials(str(tmp_path), system="Linux")
    assert len(items) == 3
    assert not any("FFmpeg" in it.name for it in items)


def test_check_essentials_full_tree(tmp_path):
    lib = tmp_path / "Lib"
    exe = lib / "LlamaCpp" / "bin" / "win-vulkan-b10250" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("")
    (lib / "GptSoVits").mkdir()
    (lib / "GptSoVits" / "api_v2.py").write_text("")
    (lib / "GptSoVits" / "GPT_SoVITS" / "text").mkdir(parents=True)
    (lib / "ffmpeg").mkdir()
    (lib / "ffmpeg" / "ffmpeg.exe").write_text("")
    for key in ("Emotion",):
        d = lib / key
        d.mkdir()
        for f in ("model.onnx", "tokenizer.json", "config.json"):
            (d / f).write_text("")
    items = setup_env.check_essentials(str(tmp_path), system="Windows")
    assert all(it.status == setup_env.OK for it in items)


def test_check_essentials_archive_counts_as_installed(tmp_path):
    """해제 전이라도 llama.cpp 아카이브가 있으면 OK (기동 시 자동 해제됨)."""
    d = tmp_path / "Lib" / "LlamaCpp"
    d.mkdir(parents=True)
    (d / "llama-b10250-bin-win-vulkan-x64.zip").write_text("")
    items = setup_env.check_essentials(str(tmp_path), system="Windows")
    llama = next(it for it in items if "llama.cpp" in it.name)
    assert llama.status == setup_env.OK


def test_check_essentials_part_file_not_installed(tmp_path):
    """받다 만 아카이브(.zip.part)는 설치로 치지 않는다."""
    d = tmp_path / "Lib" / "LlamaCpp"
    d.mkdir(parents=True)
    (d / "llama-b10250-bin-win-vulkan-x64.zip.part").write_text("")
    items = setup_env.check_essentials(str(tmp_path), system="Windows")
    llama = next(it for it in items if "llama.cpp" in it.name)
    assert llama.status == setup_env.INFO


def test_check_essentials_tts_tracked_files_only(tmp_path):
    """api_v2.py는 리포 추적 파일 — 그것만 있으면 미설치(INFO)로 본다."""
    d = tmp_path / "Lib" / "GptSoVits"
    d.mkdir(parents=True)
    (d / "api_v2.py").write_text("")
    items = setup_env.check_essentials(str(tmp_path), system="Windows")
    tts = next(it for it in items if "GptSoVits" in it.name)
    assert tts.status == setup_env.INFO


def test_check_essentials_extracted_bin_os_mismatch(tmp_path):
    """윈도우 해제본만 있는 트리는 리눅스 점검에서 미설치로 본다."""
    exe = tmp_path / "Lib" / "LlamaCpp" / "bin" / "win-vulkan-b10250" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("")
    items = setup_env.check_essentials(str(tmp_path), system="Linux")
    llama = next(it for it in items if "llama.cpp" in it.name)
    assert llama.status == setup_env.INFO


# ── run_checks 조립 (OS별 구성, 개별 점검 주입) ───────────────
def test_run_checks_windows_composition(tmp_path):
    ok = lambda *a, **kw: setup_env.CheckItem("stub", setup_env.OK)
    items = setup_env.run_checks(str(tmp_path), system="Windows",
                                 vulkan=ok, ffmpeg=ok, webkit=ok)
    # vulkan(stub 1) + essentials 4 = 5, ffmpeg/webkit 스텁 미호출
    assert len(items) == 5


def test_run_checks_linux_composition(tmp_path):
    ok = lambda *a, **kw: setup_env.CheckItem("stub", setup_env.OK)
    items = setup_env.run_checks(str(tmp_path), system="Linux",
                                 vulkan=ok, ffmpeg=ok, webkit=ok)
    # stub 3 + essentials 3(리눅스는 FFmpeg 항목 없음) = 6
    assert len(items) == 6


# ── 설치 단계 ────────────────────────────────────────────────
def test_run_install_reports_failed_stage(tmp_path):
    (tmp_path / "requirements.txt").write_text("")
    d = tmp_path / "Lib" / "GptSoVits"
    d.mkdir(parents=True)
    (d / "requirements_onnx.txt").write_text("")
    def fake_call(cmd, **kw):
        return 1 if " ".join(cmd).endswith("requirements.txt") else 0
    failed = setup_env.run_install("py", str(tmp_path), call=fake_call)
    assert failed == "requirements.txt 설치"


def test_run_install_success():
    assert setup_env.run_install("py", ".", call=lambda cmd, **kw: 0) is None


def test_run_install_missing_requirements_file(tmp_path):
    """requirements 파일이 없으면 pip을 부르지 않고 한국어 안내 후 해당 단계 실패."""
    calls = []
    failed = setup_env.run_install("py", str(tmp_path),
                                   call=lambda cmd, **kw: calls.append(cmd) or 0)
    assert failed == "requirements.txt 설치"
    assert len(calls) == 1  # pip 업그레이드만 실행됨


def test_install_stages_order_and_paths(tmp_path):
    stages = setup_env.install_stages("py", str(tmp_path))
    names = [name for name, _, _ in stages]
    assert names == ["pip 업그레이드", "requirements.txt 설치",
                     "TTS 의존성(requirements_onnx.txt) 설치"]
    assert stages[2][1][-1].endswith("requirements_onnx.txt")


def test_prefetch_nltk_failure_is_nonfatal(capsys):
    setup_env.prefetch_nltk("py", call=lambda cmd, **kw: 1)
    out = capsys.readouterr().out
    assert "[주의]" in out  # 실패해도 예외 없이 경고만


# ── 요약 출력 ────────────────────────────────────────────────
def test_summary_mentions_rerun_on_warn():
    items = [setup_env.CheckItem("Vulkan 로더", setup_env.WARN, "x [필수]")]
    text = "\n".join(setup_env.summary_lines(items))
    assert "다시 실행" in text
    assert "[주의]" in text


def test_summary_success_message():
    items = [setup_env.CheckItem("Vulkan 로더", setup_env.OK)]
    text = "\n".join(setup_env.summary_lines(items))
    assert "openmascotai.py" in text


def test_run_install_nonfatal_pip_upgrade_continues():
    """pip 업그레이드(1단계) 실패는 경고만 하고 나머지 단계를 계속 진행한다."""
    calls = []
    def fake_call(cmd, **kw):
        calls.append(cmd)
        return 1 if "--upgrade" in cmd else 0
    assert setup_env.run_install("py", ".", call=fake_call) is None
    assert len(calls) == 3  # 실패에도 3단계 전부 실행


def test_run_install_fatal_stage_short_circuits():
    """치명 단계 실패 시 다음 단계는 실행하지 않는다."""
    calls = []
    def fake_call(cmd, **kw):
        calls.append(cmd)
        return 0 if "--upgrade" in cmd else 1
    assert setup_env.run_install("py", ".", call=fake_call) == "requirements.txt 설치"
    assert len(calls) == 2  # 3단계(onnx) 미실행


def test_summary_info_only_message():
    items = [setup_env.CheckItem("llama.cpp (Vulkan)", setup_env.INFO, "x [안내]")]
    text = "\n".join(setup_env.summary_lines(items))
    assert "필수 파일 탭" in text
    assert "환경 세팅 완료" not in text


def test_main_blocks_outside_venv(monkeypatch, capsys):
    """venv 밖(sys.prefix == sys.base_prefix)에서는 설치 없이 즉시 1로 종료."""
    monkeypatch.setattr(setup_env.sys, "prefix", "/usr")
    monkeypatch.setattr(setup_env.sys, "base_prefix", "/usr")
    called = []
    monkeypatch.setattr(setup_env, "run_install",
                        lambda *a, **kw: called.append(1) or None)
    assert setup_env.main() == 1
    assert not called
    assert "venv" in capsys.readouterr().out


def test_main_success_flow(monkeypatch, capsys, tmp_path):
    """설치 성공 → 프리페치 → 요약 출력 → 0 (실제 pip 호출 없음)."""
    monkeypatch.setattr(setup_env.sys, "prefix", "/venv")
    monkeypatch.setattr(setup_env.sys, "base_prefix", "/usr")
    monkeypatch.setattr(setup_env, "run_install", lambda *a, **kw: None)
    monkeypatch.setattr(setup_env, "prefetch_nltk", lambda *a, **kw: None)
    monkeypatch.setattr(setup_env, "run_checks",
                        lambda root: [setup_env.CheckItem("x", setup_env.OK)])
    assert setup_env.main() == 0
    assert "환경 점검 요약" in capsys.readouterr().out


def test_main_install_failure_skips_prefetch(monkeypatch, capsys):
    monkeypatch.setattr(setup_env.sys, "prefix", "/venv")
    monkeypatch.setattr(setup_env.sys, "base_prefix", "/usr")
    monkeypatch.setattr(setup_env, "run_install",
                        lambda *a, **kw: "requirements.txt 설치")
    prefetched = []
    monkeypatch.setattr(setup_env, "prefetch_nltk",
                        lambda *a, **kw: prefetched.append(1))
    assert setup_env.main() == 1
    assert not prefetched
    assert "다시 실행" in capsys.readouterr().out


# ── 드리프트 가드 (setup_env ↔ essential_check 정합) ───────────
def test_tts_marker_matches_essential_check(tmp_path):
    """setup_env의 TTS 판정과 Core/runtime/essential_check.gptsovits_installed가 어긋나면 안 된다."""
    from Core.runtime.essential_check import gptsovits_installed
    lib = tmp_path / "Lib" / "GptSoVits"

    for build_tree, expected in zip((
        lambda: None,                                                  # 빈 트리
        lambda: (lib.mkdir(parents=True), (lib / "api_v2.py").write_text("")),  # 추적 파일만
        lambda: (lib / "GPT_SoVITS" / "text").mkdir(parents=True),     # 완전
    ), (False, False, True)):
        build_tree()
        assert gptsovits_installed(str(lib)) is expected
        items = setup_env.check_essentials(str(tmp_path), system="Windows")
        tts = next(it for it in items if "GptSoVits" in it.name)
        assert (tts.status == setup_env.OK) == gptsovits_installed(str(lib))
