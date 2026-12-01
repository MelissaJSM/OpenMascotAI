# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_diag_bundle.py
# 진단 묶음(보고서 F12) — GET /api/diagnostics/bundle(zip 내려받기)과 /preview(같은 내용을 JSON으로). 묶음에는 버전·OS·GPU·
# llama.cpp 빌드·백엔드·필수 파일 점검·가린 설정·최근 [진단] 줄·로그 끝 300줄이 들어가고, API 키·접속 토큰·대화 원문·개인 정보·
# 사용자 폴더 이름은 들어가지 않는다. zip은 메모리에서 만들고 디스크에 남기지 않는다. 관리 앱 전체(make_client)로 확인한다.
# ──────────────────────────────────────────────────────────────────────────────
import io
import json
import os
import re
import zipfile

import pytest

import Core.runtime.server_config as server_config
from Core.manager import diag_bundle, diag_log
from Core.runtime import secrets, ui_prefs
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401

API_KEY = "sk-test-SECRET-abcdefghijklmnop"
TOKEN = "Tok_abcdefghijklmnop1234"
MAIN = "[2026-10-01 12:00:01] [main] "


def _sys(message, level=20):
    return {"channel": "system", "level": level, "css": "log-info", "message": message}


@pytest.fixture
def seeded(tmp_path, monkeypatch):
    """비밀값·개인 설정·사용자 경로·대화가 섞인 로그를 심어 둔 관리 앱."""
    secrets.set_api_key("openai", API_KEY)
    secrets.set_access_token(TOKEN)
    client = make_client(tmp_path, monkeypatch)
    server_config._apply({**server_config.snapshot(),
                          "USER_NAME": "멜리사", "USER_BIRTH": "1993-06-02", "USER_GENDER": "", "CHARACTER_NAME": "루시아",
                          "CHARACTER_CONCEPT": "비밀 컨셉 글", "CHARACTER_PROFILE": {"traits": "비밀 특성", "speech": ""},
                          "LOCATION": r"C:\Users\Melissa\Models\mymodel",
                          "TTS_REF_AUDIO_OVERRIDES": {"happy": {"path": r"C:\Users\Melissa\voice.wav",
                                                                "text": "참조 대사", "lang": "ko"}}})
    bus = client.app.state.bus          # 루프를 묶기 전이라 publish가 곧바로 재생 버퍼에 쌓인다
    for i in range(400):
        bus.publish("log", _sys(f"[12:00:00][system][INFO] 채움 줄 {i}"))
    bus.publish("log", _sys("[12:00:01][system][INFO] " + MAIN + "🗣️ TTS 요청: '오늘 병원 가는 날' (감정: happy -> happy)"))
    bus.publish("log", _sys(f"[12:00:02][system][INFO] 키 {API_KEY} 와 token={TOKEN}"))
    bus.publish("log", _sys(r"[12:00:03][system][ERROR] [진단] 원인: 모델 파일 검증 실패 — C:\Users\Melissa\Models\mymodel"))
    bus.publish("log", {"channel": "llm", "level": 20, "css": "log-info", "message": "[12:00:04][llm][INFO] 🔹 LLM 응답: 대화 원문"})
    bus.publish("log", _sys("[12:00:05][system][INFO] 마지막 줄"))
    return client


def _zip_files(resp) -> dict:
    with zipfile.ZipFile(io.BytesIO(resp.content)) as zf:
        return {name: zf.read(name).decode("utf-8") for name in zf.namelist()}


def _all_text(files: dict) -> str:
    return "\n".join(files.values())


def test_bundle_is_a_zip_download_with_the_expected_files(seeded):
    with seeded as c:
        r = c.get("/api/diagnostics/bundle")
    assert r.status_code == 200 and r.headers["content-type"] == "application/zip"
    cd = r.headers["content-disposition"]
    assert re.search(r'attachment; filename="openmascotai-diagnostics-\d{8}-\d{6}\.zip"', cd)
    assert r.headers["cache-control"] == "no-store"
    files = _zip_files(r)
    assert set(files) == {"README.txt", "system.json", "settings.json", "essential_files.json", "diagnosis.txt",
                          "panel_log_tail.txt"}


def test_bundle_never_carries_secrets_conversation_or_personal_details(seeded):
    with seeded as c:
        files = _zip_files(c.get("/api/diagnostics/bundle"))
    text = _all_text(files)
    for leaked in (API_KEY, TOKEN, "멜리사", "1993-06-02", "비밀 컨셉", "비밀 특성", "참조 대사", "Melissa", "병원",
                   "대화 원문", "••••"):
        assert leaked not in text, leaked
    assert "<사용자>" in text and "<대화 가림>" in text and "<비밀값>" in text


def test_settings_keep_key_names_with_masked_values(seeded):
    with seeded as c:
        settings = json.loads(_zip_files(c.get("/api/diagnostics/bundle"))["settings.json"])
    cfg = settings["settings"]
    assert set(server_config.snapshot()) <= set(cfg)
    assert cfg["USER_NAME"] == "<설정됨>" and cfg["CHARACTER_CONCEPT"] == "<설정됨>" and cfg["USER_GENDER"] == ""
    assert cfg["CHARACTER_PROFILE"] == {"traits": "<설정됨>", "speech": ""}
    assert cfg["TTS_REF_AUDIO_OVERRIDES"] == {"happy": {"path": r"C:\Users\<사용자>\voice.wav", "text": "<설정됨>",
                                                       "lang": "ko"}}
    assert cfg["LOCATION"] == r"C:\Users\<사용자>\Models\mymodel" and cfg["CONTEXT"] == server_config.LLM.CONTEXT
    assert settings["secrets"]["API_KEY(openai)"] == "<설정됨>" and settings["secrets"]["API_KEY(anthropic)"] == "<없음>"
    assert settings["secrets"]["SERVER_ACCESS_TOKEN"] == "<설정됨>"
    assert settings["allow_remote"] in (True, False)


def test_log_tail_is_the_last_300_system_lines(seeded):
    with seeded as c:
        files = _zip_files(c.get("/api/diagnostics/bundle"))
    lines = files["panel_log_tail.txt"].splitlines()
    assert len(lines) == diag_bundle.LOG_TAIL_LINES == 300
    assert any(line.endswith("마지막 줄") for line in lines[-5:])          # 뒤에는 앱 기동 로그 몇 줄만 붙는다
    assert "🔹" not in files["panel_log_tail.txt"]                         # llm 채널은 싣지 않는다
    assert not any(line.endswith("채움 줄 0") for line in lines)           # 앞쪽은 잘린다
    diagnosis = files["diagnosis.txt"]
    assert "[진단] 원인: 모델 파일 검증 실패" in diagnosis and "<사용자>" in diagnosis


def test_system_info_has_version_os_gpu_builds_and_essentials(seeded):
    with seeded as c:
        c.app.state.gpu_snapshot["list"] = [{"gpu_id": 0, "gpu_name": "Test GPU", "gpu_total": 8192, "gpu_used": 100,
                                              "gpu_load": 5, "gpu_vendor_id": 4318, "gpu_device_id": 1,
                                              "gpu_driver_raw": 1, "integrated": False, "gpu_uuid": "secret-uuid",
                                              "gpu_luid": 99}]
        files = _zip_files(c.get("/api/diagnostics/bundle"))
    info = json.loads(files["system.json"])
    for key in ("app_version", "created_at", "os", "python", "cpu_count", "panel_language", "server_status",
                "llm_backend_setting", "llama_cpp", "gpus", "db_problem", "port_conflicts", "update", "diag_log_file"):
        assert key in info, key
    assert info["gpus"] == [{"gpu_id": 0, "gpu_name": "Test GPU", "gpu_total": 8192, "gpu_used": 100, "gpu_load": 5,
                             "gpu_vendor_id": 4318, "gpu_device_id": 1, "gpu_driver_raw": 1, "integrated": False}]
    assert set(info["llama_cpp"]) == {"vulkan", "cuda", "cuda_version"}
    essentials = json.loads(files["essential_files.json"])
    assert essentials and {"key", "label", "status", "detail"} <= set(essentials[0])
    assert "secret-uuid" not in _all_text(files)


def test_status_diagnosis_rides_as_text_only_with_user_folders_masked(seeded):
    """감독자 상태의 진단(status.diagnosis)은 system.json에 글자 값만 싣는다 — 번역 템플릿(*_i18n) 칸은 빼고, 사용자 폴더 이름은
    JSON으로 쓰기 전에 가린다. 파이썬 예외 원문은 경로를 repr로(구분자마다 역슬래시 두 개) 싣는데, json.dumps가 그것을 네 개로
    바꾸면 마지막 가림의 규칙이 맞지 않아 이름이 샜다(3a Task 3 검토). 자세히(detail)와 그 번역 템플릿의 인자에도 같은 원문이 실린다."""
    import dataclasses

    from Core.runtime import failure_diagnosis as fd

    err = FileNotFoundError(2, "No such file or directory", r"C:\Users\Jane Doe\Documents\x.gguf")
    line = f"FileNotFoundError: {err}"
    assert r"'C:\\Users\\Jane Doe\\Documents\\x.gguf'" in line          # 파이썬 repr — 구분자마다 역슬래시 두 개
    diagnosis = dataclasses.replace(fd.spawn_failed("Main", line), evidence=[line])
    with seeded as c:
        c.app.state.supervisor._report_diagnosis(diagnosis)
        files = _zip_files(c.get("/api/diagnostics/bundle"))
    text = files["system.json"]
    assert "Jane Doe" not in text
    diag = json.loads(text)["server_status"]["diagnosis"]
    assert set(diag) == {"code", "summary", "advice", "detail", "evidence", "action"}
    assert "_i18n" not in json.dumps(diag)
    assert diag["code"] == "spawn_failed" and diag["action"] == {"kind": "tab", "target": "library", "key": ""}
    masked = r"'C:\\Users\\<사용자>\\Documents\\x.gguf'"            # 사용자 폴더 이름만 가리고 나머지 경로는 남긴다
    assert diag["evidence"] == [f"FileNotFoundError: [Errno 2] No such file or directory: {masked}"]
    assert masked in diag["detail"]
    assert "Jane Doe" not in _all_text(files)


def test_python_repr_paths_in_any_json_value_are_masked_before_writing(seeded, monkeypatch):
    """system.json의 다른 글 칸도 파이썬 예외 원문을 싣는다 — DB 열기 실패(db_problem: Core/db/sql.py가 "예외 이름: 메시지"로
    남긴다)와 백엔드 결정 이유(llm_backend.reason: backend_select._error_reason). 둘 다 경로를 repr로(구분자마다 역슬래시 두
    개) 싣으므로, json.dumps가 그것을 네 개로 바꾸기 전에 JSON 값마다 사용자 폴더 이름을 가린다(칸마다 따로가 아니라 JSON 파일
    전부 — 3a 마무리)."""
    import Core.db.sql as sql
    from Core.LlamaCpp import backend_select

    err = PermissionError(13, "Permission denied", r"C:\Users\Jane Doe\AppData\x.db")
    line = f"{type(err).__name__}: {err}"                    # sql.py가 남기는 모양 그대로
    assert line == r"PermissionError: [Errno 13] Permission denied: 'C:\\Users\\Jane Doe\\AppData\\x.db'"

    class _DeniedDB:
        """DB 파일을 열지 못하는 DatabaseManager 대역 — 사유는 sql.py처럼 last_connect_error()에 남아 있다."""
        def connect(self):
            return False

        def close(self):
            pass

    with seeded as c:
        c.app.state.supervisor.llm_backend_decision = backend_select.select_backend(
            "auto", [], {}, "Windows", {"cuda": backend_select._error_reason(err)})
        with open(server_config.DB_PATH, "wb"):          # 파일이 있어야 연결해 본다(없으면 첫 실행 전이라 문제가 아니다)
            pass
        with monkeypatch.context() as m:
            m.setattr(sql, "DatabaseManager", _DeniedDB)
            m.setattr(sql, "_LAST_CONNECT_ERROR", line)
            files = _zip_files(c.get("/api/diagnostics/bundle"))
    assert "Jane Doe" not in _all_text(files)
    info = json.loads(files["system.json"])
    masked = r"'C:\\Users\\<사용자>\\AppData\\x.db'"          # 사용자 폴더 이름만 가리고 나머지 경로는 남긴다
    assert "PermissionError" in info["db_problem"] and masked in info["db_problem"]
    assert masked in info["server_status"]["llm_backend"]["reason"]


def test_diag_log_file_tail_is_added_when_the_file_log_is_on(seeded):
    path = diag_log.log_path()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        for i in range(350):
            f.write(f"[2026-10-01 11:00:00][system][INFO] 파일 줄 {i}\n")
        f.write(f"[2026-10-01 11:00:01][system][ERROR] [진단] 원인: 파일 쪽 진단 Bearer {TOKEN}\n")
    ui_prefs.set_diag_log_enabled(True)
    with seeded as c:
        files = _zip_files(c.get("/api/diagnostics/bundle"))
    diag_log.apply(False)
    tail = files["server_log_tail.txt"].splitlines()
    assert len(tail) == 300 and tail[-1].startswith("[2026-10-01 11:00:01]") and TOKEN not in files["server_log_tail.txt"]
    assert "파일 쪽 진단" in files["diagnosis.txt"]


def test_bundle_leaves_no_file_behind(seeded, tmp_path):
    def listing():
        return sorted(os.path.relpath(os.path.join(d, n), tmp_path) for d, _, names in os.walk(tmp_path) for n in names)

    with seeded as c:
        c.get("/api/state")
        before = listing()
        assert c.get("/api/diagnostics/bundle").status_code == 200
        after = listing()
    assert [p for p in after if p not in before and not p.endswith(("-wal", "-shm"))] == []
    assert not any(p.endswith(".zip") for p in after)


def test_tts_engine_echo_never_reaches_the_bundle(seeded):
    """TTS 엔진은 합성마다 입력 문장을 그대로 찍는다(onnx_infer/frontend.py) — 관리 패널 로그와 진단 로그 파일 어디에서도
    그 원문이 묶음에 남지 않는다(검토 S8 #1)."""
    sentence = "내일 아침 9시에 민수랑 강남역 2번 출구"
    tts = "[2026-10-01 12:00:09] [tts-proc] "
    engine = ["############ 텍스트 분할 ############", "실제 입력된 목표 텍스트:", sentence,
              "실제 입력된 목표 텍스트(문장 분리 후):", repr([sentence]), "############ 텍스트 특징 추출 ############"]
    bus = seeded.app.state.bus
    for line in engine:
        bus.publish("log", _sys("[12:00:09][system][INFO] " + tts + line))
    path = diag_log.log_path()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        for line in engine:
            f.write("[2026-10-01 12:00:09][system][INFO] " + tts + line + "\n")
    ui_prefs.set_diag_log_enabled(True)
    with seeded as c:
        files = _zip_files(c.get("/api/diagnostics/bundle"))
        preview = c.get("/api/diagnostics/bundle/preview").text
    assert set(files) >= {"panel_log_tail.txt", "server_log_tail.txt"}
    for word in ("민수", "강남역", "2번 출구"):
        assert word not in _all_text(files) and word not in preview, word
    assert "############ 텍스트 분할 ############" in files["panel_log_tail.txt"]
    assert "############ 텍스트 분할 ############" in files["server_log_tail.txt"]


def test_a_failing_section_still_gives_a_bundle(seeded, monkeypatch):
    """진단 묶음은 고장 났을 때 쓰는 것 — 한 부분을 읽다 터져도 묶음은 나오고 그 자리에 사유가 적힌다(사용자 경로는 가린다)."""
    def boom(*a, **kw):
        raise OSError(r"cannot scan C:\Users\Melissa\Lib\LlamaCpp")

    with seeded as c:
        monkeypatch.setattr(c.app.state.downloads, "llama_installed_builds", boom)
        monkeypatch.setattr(diag_bundle, "check_essential_files", boom)
        r = c.get("/api/diagnostics/bundle")
    assert r.status_code == 200
    files = _zip_files(r)
    assert "OSError" in files["system.json"] and "OSError" in files["essential_files.json"]
    assert "Melissa" not in _all_text(files) and json.loads(files["settings.json"])["settings"]


def test_preview_shows_the_same_files_as_text(seeded):
    with seeded as c:
        body = c.get("/api/diagnostics/bundle/preview").json()
        files = _zip_files(c.get("/api/diagnostics/bundle"))
    names = [f["name"] for f in body["files"]]
    assert names == list(files)
    preview = {f["name"]: f["text"] for f in body["files"]}
    assert preview["settings.json"] == files["settings.json"] and preview["README.txt"] == files["README.txt"]
    assert API_KEY not in json.dumps(body, ensure_ascii=False)


def test_readme_uses_the_panel_words_and_keeps_the_file_names():
    """README.txt는 관리 패널의 미리보기 창에서 그대로 펼쳐 보이는 안내라(계획 6 마무리) 기본 화면 용어 사전의 말을 쓴다 — 접속 코드(예전
    '접속 토큰')·데이터 상태/데이터 파일(예전 'DB 상태'·'데이터베이스')·대화 엔진 종류(예전 'llama.cpp … 백엔드')·대화 모델 로그(예전 'LLM 로그')·
    목소리 엔진(예전 '음성 합성 엔진'), 영어도 같은 말(access code·data·chat engine·chat model log·voice engine·graphics cards). 개발자가 찾는
    파일 이름은 그대로 — 묶음에 들 수 있는 파일이 모두 적혀 있다. 금지어 전체 검사는 tests/manager/test_basic_view_copy.py(다른 패널 안 창 게이트)."""
    readme = diag_bundle.README_TEXT
    for name in ("system.json", "settings.json", "essential_files.json", "diagnosis.txt", "panel_log_tail.txt", "server_log_tail.txt"):
        assert f"- {name}: " in readme, f"{name}: README에 파일 설명이 없다"
    for gone in ("접속 토큰", "DB", "데이터베이스", "llama.cpp", "LLM", "음성 합성", "GPU", "token", "database", "speech synthesis"):
        assert gone not in readme, f"README에 옛 말 {gone!r}"
    # 로그 두 카드의 이름은 '서버 기록'·'대화 모델 기록'(계획 8 — 스펙 control-panel-ui §2 표, 예전 'System 로그'·'대화 모델 로그')
    for gone in ("System 로그", "System log", "대화 모델 로그"):
        assert gone not in readme, f"README에 옛 카드 이름 {gone!r}"
    for word in ("API 키·접속 코드는 설정 여부만", "API 키·접속 코드 값", "대화 엔진 종류와 설치된 빌드", "데이터 상태", "대화 모델 기록",
                 "관리 패널 서버 기록 끝 300줄", "데이터 파일", "목소리 엔진의 기록", "graphics cards, chat engine type and installed builds",
                 "data status", "API keys / the access code only as set or not set", "the values of API keys and the access code",
                 "the chat model log", "the data file", "the control panel's server log", "Lines from the voice engine"):
        assert word in readme, f"README에 {word!r}가 없다"


def test_bundle_never_names_network_adapters(seeded, monkeypatch):
    """기기 연결 탭의 주소 목록(GET /api/config의 LAN_ADDRESSES — 주소마다 어댑터 이름)은 묶음에 넣지 않는다 — 어댑터 이름(VPN 이름 등)은
    사용자 환경을 드러낸다(관리 패널 3b 후속, 계획 8 — 진단 정보 복사는 tests/manager/test_web_ui_static.py가 본다)."""
    from Core.runtime import lan_addresses
    monkeypatch.setattr(lan_addresses, "private_ipv4_addresses",
                        lambda: [{"address": "10.77.0.5", "interface": "WireGuard-SecretTunnel", "primary": True}])
    with seeded as c:
        listed = c.get("/api/config").json()["config"]["LAN_ADDRESSES"]
        text = _all_text(_zip_files(c.get("/api/diagnostics/bundle")))
    assert listed and listed[0]["interface"] == "WireGuard-SecretTunnel"       # 화면은 받는다(표본이 실제로 쓰였다)
    assert "WireGuard-SecretTunnel" not in text and "10.77.0.5" not in text
