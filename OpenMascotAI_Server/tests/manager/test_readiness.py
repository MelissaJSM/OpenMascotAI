# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_readiness.py
# 서버를 띄울 준비 점검(readiness.setup_check)의 모드별 필수 파일 판정(묶음 S10, 조사 A8 #20 API 모드 최소 설치).
#   · 로컬 모드: 필수 파일 전부(종전 그대로 — CUDA 같은 선택 항목만 건너뛴다)
#   · API 모드: 감정분석 모델 + 켠 기능의 엔진 파일만(TTS → GptSoVits, 음성인식 → llama.cpp·음성인식 모델)
#   · 패널을 켤 때의 서버 자동 시작(autostart.maybe_auto_start)이 같은 판정을 쓴다
# 필수 파일 위치는 전부 tmp로 돌린다 — 개발 PC의 실 Lib/·Models/ 설치 상태가 판정에 섞이지 않게.
# ──────────────────────────────────────────────────────────────────────────────
import types

import pytest

import Core.runtime.server_config as server_config
from Core.manager import autostart, readiness
from Core.manager.registry import build_essential_registry
from Core.runtime import secrets, ui_prefs

LOCAL_KEYS = ["LlamaCpp", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"]   # Windows·NVIDIA 없음 — CUDA는 건너뜀


@pytest.fixture
def lib(tmp_path, monkeypatch):
    """필수 파일 저장 위치를 tmp로, TTS·음성인식은 꺼진 처음 상태로."""
    lib = tmp_path / "Lib"
    monkeypatch.setattr(server_config, "LIB_DIR", str(lib))
    monkeypatch.setattr(server_config, "DOWNLOAD_DIR", str(tmp_path / "Models"))
    monkeypatch.setattr(server_config.EMOTION, "LOCATION_EMOTION", str(lib / "Emotion"))
    monkeypatch.setattr(server_config.SPEAKER, "LOCATION_SPEAKER", str(lib / "Speaker"))
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
    return lib


def _downloads():
    """DownloadManager 대역 — 기동 때 만든 필수 항목 목록(essential_items)만 있으면 된다."""
    return types.SimpleNamespace(essential_items=build_essential_registry(system="Windows", gpus=[]))


def _install_emotion(lib):
    folder = lib / "Emotion"
    folder.mkdir(parents=True)
    for name in ("model.onnx", "tokenizer.json", "config.json"):
        (folder / name).write_bytes(b"x")


def _install_gptsovits(lib):
    folder = lib / "GptSoVits"
    (folder / "GPT_SoVITS" / "text").mkdir(parents=True)
    (folder / "api_v2.py").write_text("x")


def _install_asr_model(tmp_path):
    folder = tmp_path / "Models" / "Asr" / "0.6b"
    folder.mkdir(parents=True)
    for name in ("Qwen3-ASR-0.6B-Q8_0.gguf", "mmproj-Qwen3-ASR-0.6B-Q8_0.gguf"):
        (folder / name).write_bytes(b"x")


def _local_model(monkeypatch, tmp_path):
    """로컬 모드 + 쓸 수 있는 모델 폴더(코어·mmproj GGUF) — 대화 모델 판정은 통과시킨다."""
    folder = tmp_path / "Models" / "LLM" / "MyModel"
    folder.mkdir(parents=True)
    (folder / "core.gguf").write_bytes(b"x")
    (folder / "mmproj-core.gguf").write_bytes(b"x")
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "local")
    monkeypatch.setattr(server_config.LLM, "LOCATION", str(folder))


def _api_model(monkeypatch):
    """API 모드 + 모델 ID + 저장된 키 — 대화 모델 판정은 통과시킨다."""
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api")
    monkeypatch.setattr(server_config.API, "PRESET", "openai")
    monkeypatch.setattr(server_config.API, "MODEL", "gpt-x")
    secrets.set_api_key("openai", "sk-test-123456")


# ── 캐릭터: 새 설치에는 기본 캐릭터 히요리가 들어 있다(스펙 2026-12-02 release-1.0.0 §3-0) ────────────────
def test_fresh_install_character_step_is_ready_with_the_default_hiyori(lib):
    """'처음 설정' ③ — DB 칸이 NULL인 새 설치(키 없음)는 히요리 이름·설명으로 처음부터 준비됨. 사용자가 비운 값은 그대로 준비 안 됨."""
    snap = server_config.snapshot()
    try:
        server_config._apply_llm_character({})
        assert readiness.setup_check(_downloads())["character"] == {"ok": True, "name": True, "concept": True}
        server_config._apply_llm_character({"CHARACTER_NAME": "", "CHARACTER_CONCEPT": ""})
        assert readiness.setup_check(_downloads())["character"] == {"ok": False, "name": False, "concept": False}
    finally:
        server_config._apply(snap)


# ── 로컬 모드: 켠 기능의 파일은 전부, 꺼 둔 기능만 쓰는 파일은 뺀다(점검 2026-11-17 S-7) ────────────────
def test_local_mode_with_voice_and_listening_on_needs_every_essential_file(lib, tmp_path, monkeypatch):
    """목소리·음성 인식을 켠 로컬 모드는 필수 파일 전부를 센다(CUDA 같은 선택 항목만 뺀다) — 감정분석 모델만 받은 설치는 준비가 덜 됐다."""
    _local_model(monkeypatch, tmp_path)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    _install_emotion(lib)
    body = readiness.setup_check(_downloads())
    assert body["model"]["ok"] is True and body["model"]["mode"] == "local"
    ess = body["essentials"]
    assert ess["total"] == len(LOCAL_KEYS) and ess["ok"] == 1
    assert sorted(ess["missing"]) == sorted(k for k in LOCAL_KEYS if k != "Emotion")
    assert body["ready"] is False


def test_local_mode_skips_files_only_used_by_features_that_are_off(lib, tmp_path, monkeypatch):
    """로컬 모드에서 꺼 둔 목소리·음성 인식의 파일은 필수가 아니다(점검 2026-11-17 S-7) — 대화 엔진과 감정분석 모델만 세고,
    그 둘이 있으면 '준비됨'이다([시작]마다 확인 창이 뜨지 않는다). 기능을 켜면 그 기능의 파일이 다시 들어간다."""
    _local_model(monkeypatch, tmp_path)
    _install_emotion(lib)
    ess = readiness.setup_check(_downloads())["essentials"]
    assert ess == {"ok": 1, "total": 2, "missing": ["LlamaCpp"]}        # 꺼 둔 기능의 넷은 세지 않는다

    monkeypatch.setattr(readiness, "check_essential_files", lambda items: [   # 센 항목은 모두 받은 것으로(받을 수 없는 CUDA는 건너뜀)
        types.SimpleNamespace(key=i.key, status="ok" if i.enabled else "skipped") for i in items])
    body = readiness.setup_check(_downloads())
    assert body["essentials"] == {"ok": 2, "total": 2, "missing": []} and body["ready"] is True


def test_local_mode_counts_each_feature_files_when_turned_on(lib, tmp_path, monkeypatch):
    """목소리만 켜면 목소리 엔진·소리 변환 도구가, 음성 인식만 켜면 음성 인식 모델·화자 인식이 판정에 들어간다."""
    assert readiness.unused_essentials("local") == {"GptSoVits", "Ffmpeg", "Asr", "Speaker"}
    assert readiness.unused_essentials("api") == set()                   # API 모드는 required_essentials가 고른다
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 2)
    assert readiness.unused_essentials("local") == {"Asr", "Speaker"}
    _local_model(monkeypatch, tmp_path)
    _install_emotion(lib)
    ess = readiness.setup_check(_downloads())["essentials"]
    assert ess["total"] == 4 and sorted(ess["missing"]) == ["Ffmpeg", "GptSoVits", "LlamaCpp"]
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    assert readiness.unused_essentials("local") == {"GptSoVits", "Ffmpeg"}
    ess = readiness.setup_check(_downloads())["essentials"]
    assert ess["total"] == 4 and sorted(ess["missing"]) == ["Asr", "LlamaCpp", "Speaker"]


# ── API 모드: 감정분석 + 켠 기능의 파일만 ─────────────────────────────────────
def test_api_mode_minimal_install_is_ready_with_the_emotion_model_only(lib, monkeypatch):
    """조사 A8 #20: API 모드 최소 설치(감정분석 모델만, TTS·음성인식 꺼짐)면 '처음 설정'이 준비됨이다."""
    _api_model(monkeypatch)
    _install_emotion(lib)
    body = readiness.setup_check(_downloads())
    assert body["model"]["ok"] is True and body["model"]["mode"] == "api"
    assert body["essentials"] == {"ok": 1, "total": 1, "missing": []}
    assert body["ready"] is True


def test_api_mode_without_the_emotion_model_is_not_ready(lib, monkeypatch):
    _api_model(monkeypatch)
    body = readiness.setup_check(_downloads())
    assert body["essentials"] == {"ok": 0, "total": 1, "missing": ["Emotion"]}
    assert body["ready"] is False


def test_api_mode_counts_the_engine_files_of_features_turned_on(lib, tmp_path, monkeypatch):
    """TTS를 켜면 GptSoVits, 음성인식을 켜면 llama.cpp(Vulkan)·음성인식 모델이 판정에 들어간다.
    FFmpeg(말 속도)·화자 인식(내 목소리만 듣기)은 없어도 서버가 뜨므로 API 모드에서는 세지 않는다."""
    _api_model(monkeypatch)
    _install_emotion(lib)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    body = readiness.setup_check(_downloads())
    assert body["essentials"] == {"ok": 1, "total": 2, "missing": ["GptSoVits"]} and body["ready"] is False
    _install_gptsovits(lib)
    assert readiness.setup_check(_downloads())["ready"] is True

    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    ess = readiness.setup_check(_downloads())["essentials"]
    assert ess["total"] == 4 and sorted(ess["missing"]) == ["Asr", "LlamaCpp"]
    _install_asr_model(tmp_path)
    ess = readiness.setup_check(_downloads())["essentials"]
    assert ess["missing"] == ["LlamaCpp"]
    assert "Ffmpeg" not in ess["missing"] and "Speaker" not in ess["missing"]


def test_api_mode_still_needs_the_model_id_and_key(lib, monkeypatch):
    """필수 파일이 갖춰져도 대화 모델(API 모델 ID·키)이 빠지면 준비가 덜 됐다."""
    _install_emotion(lib)
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api")
    monkeypatch.setattr(server_config.API, "MODEL", "gpt-x")
    body = readiness.setup_check(_downloads())
    assert body["essentials"]["missing"] == [] and body["model"]["ok"] is False and body["ready"] is False


def test_required_essentials_names_the_api_mode_set(lib, monkeypatch):
    """준비 판정에 넣을 키 — 로컬은 None(전부), API는 감정분석 + 켠 기능의 엔진 파일."""
    assert readiness.required_essentials("local") is None
    assert readiness.required_essentials("api") == {"Emotion"}
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 2)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    assert readiness.required_essentials("api") == {"Emotion", "GptSoVits", "LlamaCpp", "Asr"}


# ── 패널을 켤 때의 서버 자동 시작(W3 F11)도 같은 판정 ─────────────────────────
class _Proc:
    alive = False


class _Supervisor:
    def __init__(self):
        self.procs = {"main": _Proc()}

    async def start(self):
        """실제 기동 대신 아무것도 하지 않는다(코루틴만 만든다)."""


def test_auto_start_runs_with_the_api_mode_minimal_install(lib, monkeypatch):
    _api_model(monkeypatch)
    _install_emotion(lib)
    ui_prefs.set_auto_start_server(True)
    sup, scheduled = _Supervisor(), []
    assert autostart.maybe_auto_start(sup, _downloads(), scheduled.append) == "started"
    assert scheduled == [sup.start]


def test_auto_start_still_waits_in_local_mode_with_the_same_install(lib, tmp_path, monkeypatch):
    _local_model(monkeypatch, tmp_path)
    _install_emotion(lib)
    ui_prefs.set_auto_start_server(True)
    scheduled = []
    assert autostart.maybe_auto_start(_Supervisor(), _downloads(), scheduled.append) == "not_ready"
    assert scheduled == []


# ── 기동 로그 [필수 파일] 점검도 같은 기준(검토 S10 후속) ─────────────────────
def _essential_log(monkeypatch, caplog):
    """기동 점검을 돌려 [필수 파일] 줄을 (메시지, 수준)으로 — 등록부는 OS와 상관없이 Windows 구성으로(리눅스 ffmpeg 안내 제외)."""
    import logging
    from Core.manager import startup_checks
    monkeypatch.setattr(startup_checks, "build_essential_registry",
                        lambda gpus=None: build_essential_registry(system="Windows", gpus=[]))
    caplog.set_level(logging.INFO, logger=startup_checks.logger.name)
    startup_checks.log_essential_check()
    return [(r.message, r.levelno) for r in caplog.records if "[필수 파일]" in r.message]


def test_startup_log_counts_only_what_api_mode_needs(lib, monkeypatch, caplog):
    """API 모드 최소 설치에서 패널을 켤 때마다 '1/6 정상 — 문제 5건' 경고가 나오지 않는다 — 요약은 API 모드 기준(성공),
    API 모드에서 쓰지 않는 빠진 항목은 정보 줄로만 남는다."""
    import logging
    from Core.manager.log_bus import SUCCESS_LEVEL
    _api_model(monkeypatch)
    _install_emotion(lib)
    lines = _essential_log(monkeypatch, caplog)
    summary = [(m, lv) for m, lv in lines if "점검:" in m]
    assert summary == [("[필수 파일] 점검: 1/1 정상 (API 모드 기준)", SUCCESS_LEVEL)]
    assert not [m for m, lv in lines if lv >= logging.WARNING and lv != SUCCESS_LEVEL]
    unused = [m for m, lv in lines if "API 모드에서 지금은 쓰지 않습니다" in m]
    assert len(unused) == 5 and all(lv == logging.INFO for m, lv in lines if m in unused)


def test_startup_log_still_warns_in_local_mode_and_for_features_turned_on(lib, tmp_path, monkeypatch, caplog):
    """로컬 모드는 켠 기능의 파일이 빠지면 경고(목소리·음성 인식을 켜면 필수 파일 전부). API 모드라도 켠 기능의 파일이 빠지면 경고다."""
    import logging
    _local_model(monkeypatch, tmp_path)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    _install_emotion(lib)
    lines = _essential_log(monkeypatch, caplog)
    assert ("[필수 파일] 점검: 1/6 정상 — 문제 5건", logging.WARNING) in lines
    assert not [m for m, lv in lines if "API 모드" in m]

    # 로컬 모드에서 목소리·음성 인식을 꺼 두면 그 파일은 경고가 아니라 정보 줄이다(점검 2026-11-17 S-7)
    caplog.clear()
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
    lines = _essential_log(monkeypatch, caplog)
    assert ("[필수 파일] 점검: 1/2 정상 — 문제 1건", logging.WARNING) in lines
    unused = [(m, lv) for m, lv in lines if "꺼 둔 기능의 파일이라 지금은 쓰지 않습니다" in m]
    assert len(unused) == 4 and all(lv == logging.INFO for _m, lv in unused)
    assert not [m for m, lv in lines if "API 모드" in m]

    caplog.clear()
    _api_model(monkeypatch)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    lines = _essential_log(monkeypatch, caplog)
    assert ("[필수 파일] 점검: 1/2 정상 (API 모드 기준) — 문제 1건", logging.WARNING) in lines
    assert any("GptSoVits" in m and "누락" in m and lv == logging.WARNING for m, lv in lines)


# ── 준비 문구(스펙 2026-10-13 control-panel-ui §3-2·§6-2) — 쉬운 말, 모델 폴더 판정 사유는 tech로 ──────────────
def test_model_problem_is_plain_and_the_folder_reason_goes_to_tech(lib, tmp_path, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "local")
    monkeypatch.setattr(server_config.LLM, "LOCATION", "")
    m = readiness.model_readiness()
    assert m["ok"] is False and m["problem"] == "대화 모델을 고르지 않았습니다" and m["tech"] is None
    empty = tmp_path / "Models" / "LLM" / "Empty"
    empty.mkdir(parents=True)
    monkeypatch.setattr(server_config.LLM, "LOCATION", str(empty))
    m = readiness.model_readiness()
    assert m["ok"] is False and m["problem"] == "고른 대화 모델 폴더에 필요한 파일이 없습니다"
    assert m["tech"] == "코어 GGUF 없음" and m["tech_i18n"] is None      # LLM 탭 목록과 같은 autoselect 원문
    _local_model(monkeypatch, tmp_path)
    m = readiness.model_readiness()
    assert m["ok"] is True and m["problem"] == "" and m["tech"] is None


def test_api_model_problems_are_plain(lib, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api")
    monkeypatch.setattr(server_config.API, "PRESET", "openai")
    monkeypatch.setattr(server_config.API, "MODEL", "")
    assert readiness.model_readiness()["problem"] == "외부 서비스의 모델을 고르지 않았습니다"
    monkeypatch.setattr(server_config.API, "MODEL", "gpt-x")
    m = readiness.model_readiness()
    assert m["problem"] == "외부 서비스의 API 키가 저장돼 있지 않습니다" and m["tech"] is None
