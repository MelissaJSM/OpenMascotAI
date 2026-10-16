# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_tts_preview.py
# 참조 음성 미리듣기(보고서 F18) — POST /api/tts/preview가 TTS 서버에 직접 합성을 요청해(이번 기동의 TTS 키를 Bearer로) wav를
# 돌려준다. 메인 서버·TTS가 꺼져 있거나 준비 전이면 503, 대화·합성 중이면 409, 참조 파일은 허용 폴더(사용자 폴더·내장 기본
# 음성 폴더·지금 쓰는 참조 음성 폴더) 안의 .wav만(네트워크 경로·상대 경로·경로 탈출·data 폴더 거부). TTS 서버는 가짜다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import os
import wave
from types import SimpleNamespace

import httpx
import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

import Core.runtime.server_config as server_config
from Core.manager import tts_preview
from Core.manager.routes import tts as tts_routes
from Core.speech import tts_client, tts_speed

WAV = b"RIFF0000WAVEfake-audio"


def _wav(path, seconds=4.0, rate=16000):
    os.makedirs(os.path.dirname(str(path)), exist_ok=True)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(b"\x00\x00" * int(rate * seconds))
    return str(path)


@pytest.fixture(autouse=True)
def _restore_globals():
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


@pytest.fixture
def home(tmp_path, monkeypatch):
    """사용자 폴더를 tmp 아래로 — 그 밖의 폴더는 허용 폴더가 아니다. 서버 data 폴더도 실제처럼 따로 둔다(tmp/data)."""
    h = tmp_path / "home"
    h.mkdir()
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "data" / "lucia.db"))
    monkeypatch.setattr(tts_preview, "home_dir", lambda: str(h))
    server_config._apply({**server_config.snapshot(), "TTS_REF_AUDIO_OVERRIDES": {}, "TTS_MODE": 1,
                          "TTS_LANGUAGE": "ko", "TTS_SPEED": 1.0})
    return h


@pytest.fixture
def state():
    return {"main": True, "tts": True, "lamp": "running", "hb": {"ok": True, "turn_active": False, "tts_busy": False},
            "posted": [], "tts_result": (WAV, ""), "sped": []}


@pytest.fixture
def client(state, monkeypatch):
    class Procs:
        def __getitem__(self, name):
            return SimpleNamespace(alive=state["main"] if name == "main" else state["tts"])

    sup = SimpleNamespace(procs=Procs(), snapshot=lambda: {"tts": state["lamp"]}, tts_api_key=lambda: "KEY123")

    async def fake_state():
        return state["hb"]

    async def fake_post(payload, key, **kw):
        state["posted"].append((payload, key))
        return state["tts_result"]

    monkeypatch.setattr(tts_preview, "main_state", fake_state)
    monkeypatch.setattr(tts_preview, "post_tts", fake_post)
    monkeypatch.setattr(tts_speed, "apply_speed", lambda wav, speed, **kw: state["sped"].append(speed) or wav + b"-sped")
    app = FastAPI()
    app.include_router(tts_routes.build_router(SimpleNamespace(supervisor=sup)))
    return TestClient(app)


def _code(resp):
    return resp.json().get("code")


# ── 정상 경로 ─────────────────────────────────────────────────────────────────
def test_preview_returns_wav_from_the_tts_server_with_the_launch_key(client, state, home):
    ref = _wav(home / "voices" / "happy.wav")
    r = client.post("/api/tts/preview", json={"emotion": "happy", "path": ref, "text": "안녕하세요", "lang": "ko",
                                              "sentence": "미리 들어 볼게요", "text_lang": "ko", "speed": 1.2})
    assert r.status_code == 200 and r.headers["content-type"] == "audio/wav"
    assert r.headers["cache-control"] == "no-store" and r.content == WAV + b"-sped"
    payload, key = state["posted"][0]
    assert key == "KEY123"
    assert payload["text"] == "미리 들어 볼게요" and payload["text_lang"] == "ko"
    assert os.path.normcase(payload["ref_audio_path"]) == os.path.normcase(os.path.realpath(ref))
    assert payload["prompt_text"] == "안녕하세요" and payload["prompt_lang"] == "ko" and payload["media_type"] == "wav"
    assert state["sped"] == [1.2]


def test_empty_path_previews_the_built_in_voice_of_that_emotion(client, state, home):
    r = client.post("/api/tts/preview", json={"emotion": "sad"})
    assert r.status_code == 200
    payload, _ = state["posted"][0]
    default = tts_client.default_ref_audio("sad")
    assert payload["ref_audio_path"] == default["path"] and payload["prompt_text"] == default["text"]
    assert payload["prompt_lang"] == default["lang"]


def test_defaults_come_from_the_saved_settings(client, state, home):
    server_config._apply({**server_config.snapshot(), "TTS_LANGUAGE": "ja", "TTS_SPEED": 0.9})
    assert client.post("/api/tts/preview", json={"emotion": "neutral"}).status_code == 200
    payload, _ = state["posted"][0]
    assert payload["text_lang"] == "ja" and payload["text"] == tts_preview.DEFAULT_SENTENCES["ja"]
    assert state["sped"] == [0.9]


def test_folder_of_a_saved_reference_voice_is_allowed(client, state, home, tmp_path):
    saved = _wav(tmp_path / "elsewhere" / "saved.wav")
    other = _wav(tmp_path / "elsewhere" / "other.wav")
    server_config._apply({**server_config.snapshot(),
                          "TTS_REF_AUDIO_OVERRIDES": {"happy": {"path": saved, "text": "a", "lang": "ko"}}})
    r = client.post("/api/tts/preview", json={"emotion": "angry", "path": other, "text": "b", "lang": "ja"})
    assert r.status_code == 200


# ── 거절 ─────────────────────────────────────────────────────────────────────
@pytest.mark.parametrize("key, field, expect", [
    ("main", False, "server_off"), ("tts", False, "tts_not_ready"), ("lamp", "booting", "tts_not_ready"),
    ("hb", None, "server_not_ready"),
])
def test_server_or_tts_not_running_is_a_503(client, state, home, key, field, expect):
    state[key] = field
    r = client.post("/api/tts/preview", json={"emotion": "happy"})
    assert r.status_code == 503 and _code(r) == expect and r.json()["detail_i18n"]
    assert state["posted"] == []


def test_tts_turned_off_is_a_503_with_its_own_reason(client, state, home):
    state["tts"] = False
    server_config._apply({**server_config.snapshot(), "TTS_MODE": 0})
    r = client.post("/api/tts/preview", json={"emotion": "happy"})
    assert r.status_code == 503 and _code(r) == "tts_off"


@pytest.mark.parametrize("flag, code", [("turn_active", "busy_chat"), ("tts_busy", "busy_tts")])
def test_conversation_in_progress_is_a_409(client, state, home, flag, code):
    state["hb"] = {"ok": True, "turn_active": False, "tts_busy": False, flag: True}
    r = client.post("/api/tts/preview", json={"emotion": "happy"})
    assert r.status_code == 409 and _code(r) == code and state["posted"] == []


def test_tts_server_failure_is_a_502(client, state, home):
    state["tts_result"] = (None, "HTTP 500")
    r = client.post("/api/tts/preview", json={"emotion": "happy"})
    assert r.status_code == 502 and _code(r) == "tts_failed"
    # 기본 화면 문장은 쉬운 말과 할 일, 원문("HTTP 500")은 '▸ 자세히'(tech — 계획 7)
    assert "HTTP 500" not in r.json()["detail"] and r.json()["tech"] == "HTTP 500"
    assert r.json()["detail"].startswith("목소리를 만들지 못했습니다 — 잠시 뒤 다시 누르고")


@pytest.mark.parametrize("reason, file_hint", [
    ("HTTP 500", True), ("HTTP 400", True),                       # TTS 서버가 오류로 답했다 — 그 목소리 파일 탓일 수 있다
    ("ConnectError", False), ("60s timeout", False), ("ReadError", False),   # 닿지 못했거나 제때 답이 없다 — 파일 탓이 아니다
])
def test_tts_failure_advice_depends_on_whether_the_tts_server_answered(client, state, home, reason, file_hint):
    """합성 실패의 할 일(계획 7 검토 수정) — TTS 서버가 오류로 답했으면("HTTP nnn") 다른 목소리 파일로, 닿지 못했거나 제때 답이 없으면 다른 파일이
    아니라 홈의 [다시 시작]으로. 원문은 둘 다 tech."""
    state["tts_result"] = (None, reason)
    body = client.post("/api/tts/preview", json={"emotion": "happy"}).json()
    assert body["code"] == "tts_failed" and body["tech"] == reason and reason not in body["detail"]
    if file_hint:
        assert body["detail"] == "목소리를 만들지 못했습니다 — 잠시 뒤 다시 누르고, 계속되면 다른 목소리 파일로 들어 보세요"
    else:
        assert body["detail"] == "목소리를 만들지 못했습니다 — 잠시 뒤 다시 누르고, 계속되면 홈에서 [다시 시작]을 누르세요"


def test_post_tts_reports_how_it_failed():
    """라우트가 할 일을 가르는 실패 사유 꼴(post_tts 독스트링) — 오류 답은 "HTTP nnn", 시간 초과는 "60s timeout", 닿지 못함은 예외 이름."""
    def refused(request):
        raise httpx.ConnectError("connection refused")

    def slow(request):
        raise httpx.ReadTimeout("timed out")

    assert asyncio.run(tts_preview.post_tts({"text": "a"}, "K", transport=httpx.MockTransport(refused))) == (None, "ConnectError")
    assert asyncio.run(tts_preview.post_tts({"text": "a"}, "K", transport=httpx.MockTransport(slow))) == (None, "60s timeout")
    wav, reason = asyncio.run(tts_preview.post_tts(
        {"text": "a"}, "K", transport=httpx.MockTransport(lambda request: httpx.Response(503, content=b"busy"))))
    assert wav is None and reason == "HTTP 503"


@pytest.mark.parametrize("body", [
    {}, {"emotion": "excited"}, {"emotion": "happy", "lang": "fr"}, {"emotion": "happy", "text_lang": "de"},
    {"emotion": "happy", "speed": 2}, {"emotion": "happy", "speed": "fast"}, {"emotion": "happy", "speed": True},
    {"emotion": "happy", "sentence": "가" * 201}, {"emotion": "happy", "text": "가" * 301},
    {"emotion": "happy", "sentence": 12},
])
def test_bad_fields_are_a_400(client, state, home, body):
    r = client.post("/api/tts/preview", json=body)
    assert r.status_code == 400 and _code(r) == "bad_request" and state["posted"] == []


def test_paths_outside_the_allowed_folders_are_refused(client, state, home, tmp_path, monkeypatch):
    outside = _wav(tmp_path / "outside" / "x.wav")
    inside = _wav(home / "ok.wav")
    (home / "notes.txt").write_text("x", encoding="utf-8")
    for path in (outside,                                                    # 허용 폴더 밖
                 str(home / ".." / "outside" / "x.wav"),                     # .. 로 빠져나가기
                 "voices/x.wav",                                             # 상대 경로
                 str(home / "missing.wav"),                                   # 없는 파일
                 str(home / "notes.txt")):                                    # .wav가 아님
        r = client.post("/api/tts/preview", json={"emotion": "happy", "path": path})
        assert r.status_code == 400 and _code(r) == "bad_path", path
    # 서버 data 폴더(DB·비밀값이 있는 곳)는 사용자 폴더 안에 있어도 거부한다
    data_file = _wav(os.path.join(os.path.dirname(server_config.DB_PATH), "voice.wav"))
    monkeypatch.setattr(tts_preview, "home_dir", lambda: str(tmp_path))
    r = client.post("/api/tts/preview", json={"emotion": "happy", "path": data_file})
    assert r.status_code == 400 and _code(r) == "bad_path"
    assert client.post("/api/tts/preview", json={"emotion": "happy", "path": inside}).status_code == 200
    assert len(state["posted"]) == 1


def test_network_paths_are_refused_before_touching_the_disk(client, state, home, monkeypatch):
    touched = []
    real_isfile, real_realpath = os.path.isfile, os.path.realpath
    monkeypatch.setattr(os.path, "isfile", lambda p: touched.append(p) or real_isfile(p))
    monkeypatch.setattr(os.path, "realpath", lambda p, **kw: touched.append(p) or real_realpath(p, **kw))
    for path in (r"\\attacker\share\voice.wav", "//attacker/share/voice.wav"):
        r = client.post("/api/tts/preview", json={"emotion": "happy", "path": path})
        assert r.status_code == 400 and _code(r) == "bad_path"
    assert not any("attacker" in str(p) for p in touched)


B = "\\"


@pytest.fixture
def disk_calls(monkeypatch):
    """os.path.realpath·isfile·exists 호출을 적어 둔다 — 거절해야 할 경로를 디스크(네트워크)에 묻기 전에 막는지 본다."""
    touched = []
    real_realpath, real_isfile, real_exists = os.path.realpath, os.path.isfile, os.path.exists
    monkeypatch.setattr(os.path, "realpath", lambda p, **kw: touched.append(str(p)) or real_realpath(p, **kw))
    monkeypatch.setattr(os.path, "isfile", lambda p: touched.append(str(p)) or real_isfile(p))
    monkeypatch.setattr(os.path, "exists", lambda p: touched.append(str(p)) or real_exists(p))
    return touched


@pytest.mark.parametrize("path", [
    B + "/srv/share/v.wav",                                   # 역슬래시 + 슬래시로 섞은 UNC (검토 S8 #3)
    "/" + B + "srv" + B + "share" + B + "v.wav",              # 슬래시 + 역슬래시
    B + B + "?" + B + "UNC" + B + "srv" + B + "share" + B + "v.wav",      # 장치 경로 형식의 UNC
    B + B + "?" + B + "C:" + B + "Users" + B + "x" + B + "v.wav",         # 장치 경로(긴 경로 접두어)
    B + B + "." + B + "pipe" + B + "v.wav",                               # 장치 이름 공간
    B + "??" + B + "UNC" + B + "srv" + B + "share" + B + "v.wav",         # NT 개체 경로
])
def test_mixed_unc_and_device_paths_are_refused_before_touching_the_disk(client, state, home, disk_calls, path):
    r = client.post("/api/tts/preview", json={"emotion": "happy", "path": path})
    assert r.status_code == 400 and _code(r) == "bad_path"
    assert disk_calls == [], disk_calls
    assert state["posted"] == []


def test_paths_outside_the_allowed_folders_are_refused_without_resolving_them(client, state, home, disk_calls):
    """다른 드라이브(연결된 네트워크 드라이브일 수 있다)의 경로는 글자만 보고 거절한다 — 실제 경로를 풀지 않는다."""
    r = client.post("/api/tts/preview", json={"emotion": "happy", "path": r"Z:\voices\happy.wav"})
    assert r.status_code == 400 and _code(r) == "bad_path"
    assert not any("voices" in p for p in disk_calls), disk_calls


def test_unreadable_wav_header_is_refused(client, state, home):
    bad = home / "bad.wav"
    bad.write_bytes(b"not a wav at all")
    r = client.post("/api/tts/preview", json={"emotion": "happy", "path": str(bad)})
    assert r.status_code == 400 and _code(r) == "bad_path"


def test_symlink_escape_is_refused(client, state, home, tmp_path):
    target = _wav(tmp_path / "outside" / "x.wav")
    link = home / "link.wav"
    try:
        os.symlink(target, link)
    except (OSError, NotImplementedError):
        pytest.skip("심볼릭 링크를 만들 권한이 없다")
    r = client.post("/api/tts/preview", json={"emotion": "happy", "path": str(link)})
    assert r.status_code == 400 and _code(r) == "bad_path"


@pytest.mark.skipif(os.name != "nt", reason="디렉터리 정션은 윈도우 전용")
def test_junction_escape_is_refused(client, state, home, tmp_path):
    """사용자 폴더 안의 정션이 밖을 가리키면 실제 경로로 판정해 막는다(권한 없이 만들 수 있는 링크)."""
    import _winapi
    _wav(tmp_path / "outside" / "x.wav")
    junction = home / "voices_link"
    _winapi.CreateJunction(str(tmp_path / "outside"), str(junction))
    try:
        r = client.post("/api/tts/preview", json={"emotion": "happy", "path": str(junction / "x.wav")})
        assert r.status_code == 400 and _code(r) == "bad_path" and state["posted"] == []
    finally:
        os.rmdir(junction)                      # 정션만 떼어 낸다(대상 폴더는 그대로)
    assert (tmp_path / "outside" / "x.wav").is_file()


# ── TTS 서버·메인 서버 호출(진짜 함수, 가짜 전송) ──────────────────────────────────
def test_post_tts_sends_the_bearer_key_and_checks_the_answer():
    seen = {}

    def handler(request):
        seen["auth"] = request.headers.get("authorization")
        seen["url"] = str(request.url)
        return httpx.Response(200, content=WAV, headers={"content-type": "audio/wav"})

    wav, reason = asyncio.run(tts_preview.post_tts({"text": "a"}, "KEY123", transport=httpx.MockTransport(handler)))
    assert wav == WAV and reason == "" and seen["auth"] == "Bearer KEY123" and seen["url"].endswith("/tts")

    def failing(request):
        return httpx.Response(400, content=b'{"message": "bad"}', headers={"content-type": "application/json"})

    wav, reason = asyncio.run(tts_preview.post_tts({"text": "a"}, "KEY123", transport=httpx.MockTransport(failing)))
    assert wav is None and "400" in reason


def test_main_state_reads_hb_state():
    def handler(request):
        assert request.url.path == "/hb/state"
        return httpx.Response(200, json={"ok": True, "turn_active": True, "tts_busy": False})

    assert asyncio.run(tts_preview.main_state(transport=httpx.MockTransport(handler)))["turn_active"] is True
    warming = httpx.MockTransport(lambda request: httpx.Response(503, json={"ok": False}))
    assert asyncio.run(tts_preview.main_state(transport=warming)) is None


def test_refusals_speak_plainly_and_keep_the_raw_cause_in_tech(client, state, home, tmp_path):
    """계획 7 Task 5 — 미리 듣기 거절은 쉬운 말과 할 일(목소리·듣기 탭의 이름, 파일 이름만), 받은 경로·형식 이름은 tech(웹 '▸ 자세히' —
    스펙 2026-10-13 control-panel-ui §6). 예전 "참조 음성은 …"·"PCM .wav 권장"·칸 키 이름(text)은 기본 화면에 나오지 않는다."""
    outside = _wav(tmp_path / "outside" / "x.wav")
    body = client.post("/api/tts/preview", json={"emotion": "happy", "path": outside}).json()
    assert body["code"] == "bad_path" and body["tech"] == outside
    assert body["detail"] == "이 폴더의 파일은 미리 들을 수 없습니다 — 사용자 폴더(예: 문서) 안으로 옮긴 뒤 고르세요"
    missing = str(home / "missing.wav")
    body = client.post("/api/tts/preview", json={"emotion": "happy", "path": missing}).json()
    assert body["detail"] == "파일을 찾지 못했습니다(missing.wav) — 옮기거나 지웠다면 다시 고르세요" and body["tech"] == missing
    bad = home / "bad.wav"
    bad.write_bytes(b"not a wav at all")
    body = client.post("/api/tts/preview", json={"emotion": "happy", "path": str(bad)}).json()
    assert "PCM" not in body["detail"] and "PCM" in body["tech"] and body["tech_i18n"]["tpl"].startswith("WAV 헤더를")
    body = client.post("/api/tts/preview", json={"emotion": "happy", "lang": "fr"}).json()
    assert body["detail"] == "고를 수 없는 언어입니다 — 한국어·일본어·영어·중국어 중에서 고르세요" and "ko/ja/en/zh" in body["tech"]
    body = client.post("/api/tts/preview", json={"emotion": "happy", "text": "가" * 301}).json()
    # 할 일까지(계획 7 검토 수정) — 웹 칸은 같은 maxlength라 저장해 둔 긴 글을 미리 들을 때 이 거절이 나온다
    assert body["detail"] == "'그 파일에서 하는 말'은(는) 300자까지 쓸 수 있습니다 — 줄여서 다시 누르세요"
    assert state["posted"] == []


def test_preview_text_limits_match_the_web_fields():
    """웹 칸의 maxlength가 미리 듣기의 글자 수 상한과 같다(계획 7 검토 수정) — '그 파일에서 하는 말'(ref_audio.js PROMPT_TEXT_MAX)·'미리 들을
    문장'(preview.js listenHtml). 칸에서 더 넣을 수 없으니 미리 듣기가 거절할 일이 없다."""
    import re
    from pathlib import Path
    web = Path(tts_preview.__file__).resolve().parents[2] / "Ui" / "web" / "js" / "tabs" / "ttsfilter"
    ra = (web / "ref_audio.js").read_text(encoding="utf-8")
    assert re.search(r"^const PROMPT_TEXT_MAX = (\d+);", ra, re.M).group(1) == str(tts_preview.PROMPT_TEXT_MAX_CHARS)
    assert 'id="tf-ref-text-${key}" class="grow" maxlength="${PROMPT_TEXT_MAX}"' in ra
    pv = (web / "preview.js").read_text(encoding="utf-8")
    assert f'id="tf-preview-sentence" class="grow" maxlength="{tts_preview.SENTENCE_MAX_CHARS}"' in pv
