# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_chat_export.py
# 대화 내보내기(보고서 F9) — GET /api/logs/export?format=md|txt|json&from=&to=(날짜 YYYY-MM-DD 또는 로그 번호)와 그 순수 규칙.
# 서버 표식은 사람 말로 바꾼다: 관찰·알림 행(System:BackgroundEvent) → "화면이나 알림을 보고 먼저 말함", 끝의 도구 요약 줄
# ([도구] …) → "도구 실행: … 성공", 중단 표식([중단됨] …) → "(응답 중단)". 파일 다운로드 응답(파일명에 날짜)이고 DB를 쪽 단위로
# 읽어 흘려보낸다. 실DB(tmp)에 로그를 넣어 확인한다.
# ──────────────────────────────────────────────────────────────────────────────
import json
import re
from types import SimpleNamespace

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.manager import chat_export
from Core.manager.routes import export
from Core.memory.facts import BACKGROUND_EVENT_USER
from Core.runtime import ui_prefs

CANCEL = "[중단됨] 재생 중단 — 이후 내용은 전달되지 않았어요"
TOOLS = "[도구] set_volume(level=30) ok; open_app(name=메모장) 실패(not found)"


@pytest.fixture(autouse=True)
def _names():
    snap = server_config.snapshot()
    server_config._apply({**snap, "CHARACTER_NAME": "루시아", "USER_NAME": "멜리사"})
    yield
    server_config._apply(snap)


@pytest.fixture
def client():
    app = FastAPI()
    app.include_router(export.build_router(SimpleNamespace()))
    return TestClient(app)


def _log(user, assistant, user_time, assistant_time=None, emotion="neutral"):
    return DatabaseManager().insert_log(user, assistant, emotion, user_time, assistant_time or user_time)


@pytest.fixture
def logs():
    ids = [
        _log("안녕", "안녕하세요!\n오늘 기분 어때요?", "2026-09-01 09:12:03", "2026-09-01 09:12:05", "happy"),
        _log("볼륨 30으로", f"볼륨을 맞췄어요.\n{TOOLS}", "2026-09-01 09:13:00"),
        _log(BACKGROUND_EVENT_USER, "그 영상 재밌어 보여요!", "2026-09-02 21:00:00"),
        _log("긴 얘기 해 줘", f"옛날 옛적에\n{CANCEL}", "2026-09-03 10:00:00"),
    ]
    return ids


# ── 순수 규칙 ─────────────────────────────────────────────────────────────────
def test_split_assistant_takes_trailing_markers_only():
    body, tools, interrupted = chat_export.split_assistant(f"본문 첫 줄\n본문 둘째 줄\n{TOOLS}\n{CANCEL}")
    assert body == "본문 첫 줄\n본문 둘째 줄" and tools == [TOOLS] and interrupted is True
    # 문장 중간이나 들여 쓴 같은 글자는 그대로 둔다(사용자가 인용한 경우)
    body, tools, interrupted = chat_export.split_assistant("[도구] 라는 글자를 말했어\n  [중단됨] 인용\n끝")
    assert body == "[도구] 라는 글자를 말했어\n  [중단됨] 인용\n끝" and tools == [] and interrupted is False
    assert chat_export.split_assistant("") == ("", [], False)
    assert chat_export.split_assistant(None) == ("", [], False)


def test_tool_line_becomes_plain_words():
    assert chat_export.humanize_tools(TOOLS, "ko") == ["set_volume(level=30) 성공", "open_app(name=메모장) 실패(not found)"]
    assert chat_export.humanize_tools(TOOLS, "en") == ["set_volume(level=30) done", "open_app(name=메모장) failed(not found)"]


@pytest.mark.parametrize("raw, kind, value", [
    ("2026-09-01", "date", "2026-09-01"), (" 120 ", "id", 120), ("0", "id", 0),
])
def test_parse_bound_accepts_dates_and_log_ids(raw, kind, value):
    assert chat_export.parse_bound(raw) == (kind, value)


@pytest.mark.parametrize("raw", ["2026-13-01", "2026-02-30", "abc", "-5", "1.5", "2026/09/01", "9" * 30])
def test_parse_bound_rejects_other_text(raw):
    with pytest.raises(chat_export.RangeError):
        chat_export.parse_bound(raw)


def test_parse_range_turns_an_inclusive_end_date_into_an_exclusive_time():
    rng = chat_export.parse_range("2026-09-01", "2026-09-30")
    assert (rng.time_from, rng.time_to, rng.id_from, rng.id_to) == ("2026-09-01 00:00:00", "2026-10-01 00:00:00", None, None)
    rng = chat_export.parse_range("12", "40")
    assert (rng.id_from, rng.id_to, rng.time_from, rng.time_to) == (12, 40, None, None)
    rng = chat_export.parse_range(None, "")
    assert (rng.id_from, rng.id_to, rng.time_from, rng.time_to) == (None, None, None, None)
    with pytest.raises(chat_export.RangeError):
        chat_export.parse_range("2026-09-30", "2026-09-01")
    with pytest.raises(chat_export.RangeError):
        chat_export.parse_range("50", "10")


# ── 라우트 ───────────────────────────────────────────────────────────────────
def _filename(resp):
    cd = resp.headers["content-disposition"]
    assert cd.startswith("attachment;")
    return re.search(r'filename="([^"]+)"', cd).group(1)


def test_markdown_export_rewrites_markers_in_plain_words(client, logs):
    r = client.get("/api/logs/export", params={"format": "md", "lang": "ko"})
    assert r.status_code == 200 and r.headers["content-type"].startswith("text/markdown")
    assert re.fullmatch(r"openmascotai-chat-\d{8}-\d{6}\.md", _filename(r))
    assert r.headers["cache-control"] == "no-store"
    text = r.text
    for raw in (BACKGROUND_EVENT_USER, "[도구]", "[중단됨]", "재생 중단"):
        assert raw not in text
    assert "# 대화 기록 — 루시아" in text
    assert "## 2026-09-01 (화)" in text and "## 2026-09-02 (수)" in text
    assert "**멜리사** · 09:12:03" in text and "**루시아** · 09:12:05" in text
    assert "안녕하세요!  \n오늘 기분 어때요?" in text
    assert "> 도구 실행: set_volume(level=30) 성공; open_app(name=메모장) 실패(not found)" in text
    assert "*화면이나 알림을 보고 먼저 말함*" in text and "*(응답 중단)*" in text
    assert text.index("안녕하세요") < text.index("볼륨을 맞췄어요") < text.index("그 영상") < text.index("옛날 옛적에")
    assert "모두 4건" in text


def test_text_export(client, logs):
    r = client.get("/api/logs/export", params={"format": "txt", "lang": "ko"})
    assert r.status_code == 200 and r.headers["content-type"].startswith("text/plain")
    assert _filename(r).endswith(".txt")
    text = r.text
    assert "===== 2026-09-01 (화) =====" in text
    assert "[09:12:03] 멜리사: 안녕" in text
    assert "[09:12:05] 루시아: 안녕하세요!\n    오늘 기분 어때요?" in text
    assert "    (도구 실행: set_volume(level=30) 성공; open_app(name=메모장) 실패(not found))" in text
    assert "(화면이나 알림을 보고 먼저 말함)" in text and "    (응답 중단)" in text
    assert BACKGROUND_EVENT_USER not in text and "[도구]" not in text and "[중단됨]" not in text


def test_json_export_is_valid_and_structured(client, logs):
    r = client.get("/api/logs/export", params={"format": "json", "lang": "ko"})
    assert r.status_code == 200 and r.headers["content-type"].startswith("application/json")
    assert _filename(r).endswith(".json")
    data = json.loads(r.text)
    assert data["format"] == "openmascotai-chat-log" and data["version"] == 1 and data["count"] == 4
    assert data["character_name"] == "루시아" and data["user_name"] == "멜리사"
    assert data["range"] == {"from": None, "to": None}
    first, tool, bg, cut = data["entries"]
    assert first == {"id": logs[0], "kind": "chat", "user_time": "2026-09-01 09:12:03",
                     "assistant_time": "2026-09-01 09:12:05", "user": "안녕",
                     "assistant": "안녕하세요!\n오늘 기분 어때요?", "note": None, "tools": [], "interrupted": False,
                     "session_id": 1, "emotion": "happy"}
    assert tool["assistant"] == "볼륨을 맞췄어요." and tool["tools"] == [
        "set_volume(level=30) 성공", "open_app(name=메모장) 실패(not found)"]
    assert bg["kind"] == "background" and bg["user"] is None and bg["note"] == "화면이나 알림을 보고 먼저 말함"
    assert cut["assistant"] == "옛날 옛적에" and cut["interrupted"] is True
    assert BACKGROUND_EVENT_USER not in r.text


def test_date_range_is_inclusive(client, logs):
    data = json.loads(client.get("/api/logs/export", params={"format": "json", "from": "2026-09-02",
                                                            "to": "2026-09-02"}).text)
    assert [e["id"] for e in data["entries"]] == [logs[2]] and data["range"] == {"from": "2026-09-02", "to": "2026-09-02"}
    data = json.loads(client.get("/api/logs/export", params={"format": "json", "to": "2026-09-01"}).text)
    assert [e["id"] for e in data["entries"]] == logs[:2]


def test_log_id_range(client, logs):
    data = json.loads(client.get("/api/logs/export", params={"format": "json", "from": str(logs[1]),
                                                            "to": str(logs[2])}).text)
    assert [e["id"] for e in data["entries"]] == logs[1:3]
    data = json.loads(client.get("/api/logs/export", params={"format": "json", "from": str(logs[3])}).text)
    assert [e["id"] for e in data["entries"]] == logs[3:]


def test_export_streams_page_by_page(client, logs, monkeypatch):
    monkeypatch.setattr(chat_export, "PAGE_SIZE", 1)
    data = json.loads(client.get("/api/logs/export", params={"format": "json"}).text)
    assert [e["id"] for e in data["entries"]] == logs and data["count"] == 4


def test_english_labels(client, logs):
    text = client.get("/api/logs/export", params={"format": "md", "lang": "en"}).text
    assert "# Conversation log — 루시아" in text and "## 2026-09-01 (Tue)" in text
    assert "*Spoke first after seeing the screen or a notification*" in text
    assert "> Tools run: set_volume(level=30) done" in text and "*(reply interrupted)*" in text and "4 entries" in text


def test_language_follows_the_panel_by_default(client, logs):
    ui_prefs.set_language("en")
    assert "# Conversation log" in client.get("/api/logs/export", params={"format": "md"}).text
    ui_prefs.set_language("ko")
    assert "# 대화 기록" in client.get("/api/logs/export", params={"format": "md"}).text


def test_unset_panel_language_falls_back_to_korean(client, logs, monkeypatch):
    monkeypatch.setattr(ui_prefs, "effective_language", lambda: "")      # 새 설치 — 브라우저 언어가 정하는 상태
    data = json.loads(client.get("/api/logs/export", params={"format": "json"}).text)
    assert data["language"] == "ko" and data["entries"][2]["note"] == "화면이나 알림을 보고 먼저 말함"


def test_empty_log_still_gives_a_file(client):
    r = client.get("/api/logs/export", params={"format": "md", "lang": "ko"})
    assert r.status_code == 200 and "내보낼 대화가 없습니다" in r.text
    data = json.loads(client.get("/api/logs/export", params={"format": "json"}).text)
    assert data["entries"] == [] and data["count"] == 0


def test_names_fall_back_to_generic_labels(client, logs):
    server_config._apply({**server_config.snapshot(), "CHARACTER_NAME": "", "USER_NAME": ""})
    text = client.get("/api/logs/export", params={"format": "txt", "lang": "ko"}).text
    assert "[09:12:03] 사용자: 안녕" in text and "[09:12:05] 캐릭터: 안녕하세요!" in text


def test_markdown_escapes_line_starts_that_would_change_the_layout(client):
    _log("# 제목처럼", "> 인용처럼\n- 목록처럼\n<script>alert(1)</script>", "2026-09-05 10:00:00")
    text = client.get("/api/logs/export", params={"format": "md", "lang": "ko"}).text
    assert "\\# 제목처럼" in text and "\\> 인용처럼" in text and "\\- 목록처럼" in text
    assert "\\<script>" in text and "<script>" not in text.replace("\\<script>", "")


@pytest.mark.parametrize("params", [
    {"format": "pdf"}, {"format": "md", "from": "어제"}, {"format": "md", "from": "2026-09-30", "to": "2026-09-01"},
    {"format": "md", "from": "9", "to": "3"},
])
def test_bad_requests_are_400_with_reasons(client, params):
    r = client.get("/api/logs/export", params=params)
    assert r.status_code == 400 and r.json()["detail"] and r.json()["detail_i18n"]


def test_read_failure_midway_ends_the_file_with_a_note(client, logs, monkeypatch):
    """흘려보내는 도중 DB 쪽 읽기가 실패하면 상태 코드는 이미 나갔다 — 파일 끝에 여기까지만 내보냈다는 알림을 남긴다."""
    monkeypatch.setattr(chat_export, "PAGE_SIZE", 2)
    real = DatabaseManager.fetch_logs_for_export
    calls = []

    def flaky(self, after_id=0, limit=500, **kw):
        calls.append(after_id)
        return real(self, after_id, limit, **kw) if len(calls) == 1 else None

    monkeypatch.setattr(DatabaseManager, "fetch_logs_for_export", flaky)
    text = client.get("/api/logs/export", params={"format": "md", "lang": "ko"}).text
    assert "안녕하세요" in text and "그 영상" not in text
    assert "기록을 읽다가 오류가 나서 여기까지만 내보냈습니다" in text and "모두 2건" in text
    calls.clear()
    data = json.loads(client.get("/api/logs/export", params={"format": "json", "lang": "ko"}).text)
    assert data["count"] == 2 and data["error"] and [e["id"] for e in data["entries"]] == logs[:2]


def test_db_that_cannot_open_is_a_503(client, monkeypatch):
    monkeypatch.setattr(DatabaseManager, "connect", lambda self: False)
    r = client.get("/api/logs/export", params={"format": "md"})
    assert r.status_code == 503 and r.json()["code"] == "db_error"
    # 데이터 탭 '대화 내보내기' 카드 결과 줄에 그대로 보이는 쉬운 말(탭별 기본 화면 5d — 예전 'DB를 열 수 없어 …')
    assert r.json()["detail"] == "데이터 파일을 열지 못해 대화를 내보내지 못했습니다 — 잠시 뒤 다시 시도하세요"


def test_export_can_be_limited_to_one_session(client, logs):
    DatabaseManager().start_new_conversation()
    _log("새 세션 말", "응", "2026-09-04 10:00:00")
    data = json.loads(client.get("/api/logs/export", params={"format": "json", "lang": "ko", "session": "2"}).text)
    assert data["count"] == 1 and data["session_id"] == 2 and data["entries"][0]["user"] == "새 세션 말"
    assert data["entries"][0]["session_id"] == 2
    whole = json.loads(client.get("/api/logs/export", params={"format": "json", "lang": "ko"}).text)
    assert whole["count"] == 5 and whole["session_id"] is None
    assert client.get("/api/logs/export", params={"format": "md", "session": ""}).status_code == 200   # 빈 값 = 전체
    for bad in ("abc", "99", "-1"):
        r = client.get("/api/logs/export", params={"format": "json", "session": bad})
        assert r.status_code == 400 and r.json()["code"] == "bad_session", bad
        # 화면 이름은 '대화'(기억 탭 '대화 목록' — 옛 '대화 세션'이 아니다, 5c Task 5 메모). 문법·존재 두 갈래가 같은 문구
        assert r.json()["detail"] == f"없는 대화입니다 — {bad}", r.json()


def test_export_bad_session_syntax_is_400_even_when_db_is_unopenable(client, tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path))          # 디렉터리 — 열 수 없다
    r = client.get("/api/logs/export", params={"format": "json", "session": "abc"})
    assert r.status_code == 400 and r.json()["code"] == "bad_session"
    r = client.get("/api/logs/export", params={"format": "json", "session": "1"})
    assert r.status_code == 503 and r.json()["code"] == "db_error"        # 존재 검사는 DB 뒤


@pytest.mark.parametrize("bad", ["²", "9" * 30])
def test_export_session_that_only_looks_like_a_number_is_400_not_500(client, logs, bad):
    """str.isdigit이 숫자로 치는 글자("²")나 SQLite 정수 범위를 넘는 자리수도 서버 오류가 아니라 400 bad_session이다."""
    r = client.get("/api/logs/export", params={"format": "json", "session": bad})
    assert r.status_code == 400 and r.json()["code"] == "bad_session"


# ── 전체 내보내기의 대화 구분(점검 2026-11-17 S-21) ────────────────────────────────────────
def _two_sessions_on_one_day():
    """같은 날 두 대화를 오가며 말한 기록 — 대화 1(제목 '저녁 메뉴') 두 번, 그 사이에 대화 2(제목 없음) 한 번."""
    db = DatabaseManager()
    _log("저녁 뭐 먹지", "카레 어때요?", "2026-09-10 18:00:00")
    assert db.rename_session(1, "저녁 메뉴")
    second = DatabaseManager().start_new_conversation()["session_id"]
    _log("내일 날씨", "맑대요.", "2026-09-10 18:05:00")
    assert DatabaseManager().switch_session(1)
    _log("카레 좋아", "그럼 카레로 해요.", "2026-09-10 18:10:00")
    _log("잘 먹었어", "다행이에요.", "2026-09-11 08:00:00")
    return second


def test_markdown_export_marks_where_the_conversation_changes(client):
    """전체 내보내기는 여러 대화가 기록된 순서로 섞인다 — 날짜 묶음 안에서 대화가 바뀔 때마다 '대화 #번호 — 제목' 머리를 넣는다
    (예전에는 구분이 없어 같은 날의 여러 대화가 한 대화처럼 이어졌다). 날짜가 바뀌면 머리를 다시 넣는다."""
    second = _two_sessions_on_one_day()
    text = client.get("/api/logs/export", params={"format": "md", "lang": "ko"}).text
    heads = re.findall(r"^#{2,3} .*$", text, flags=re.M)
    assert heads == ["## 2026-09-10 (목)", "### 대화 #1 — 저녁 메뉴", f"### 대화 #{second}", "### 대화 #1 — 저녁 메뉴",
                     "## 2026-09-11 (금)", "### 대화 #1 — 저녁 메뉴"]
    assert text.index("### 대화 #1 — 저녁 메뉴") < text.index("카레 어때요?") < text.index(f"### 대화 #{second}") \
        < text.index("맑대요.") < text.index("그럼 카레로 해요.")
    en = client.get("/api/logs/export", params={"format": "md", "lang": "en"}).text
    assert "### Conversation #1 — 저녁 메뉴" in en and f"### Conversation #{second}\n" in en


def test_text_export_marks_where_the_conversation_changes(client):
    second = _two_sessions_on_one_day()
    text = client.get("/api/logs/export", params={"format": "txt", "lang": "ko"}).text
    marks = [line for line in text.splitlines() if line.startswith(("=====", "---"))]
    assert marks == ["===== 2026-09-10 (목) =====", "--- 대화 #1 — 저녁 메뉴 ---", f"--- 대화 #{second} ---",
                     "--- 대화 #1 — 저녁 메뉴 ---", "===== 2026-09-11 (금) =====", "--- 대화 #1 — 저녁 메뉴 ---"]


def test_session_heading_title_cannot_break_the_markdown_layout(client):
    """대화 제목은 사용자 글이다 — 태그처럼 보이는 '<'는 막고 줄바꿈은 한 줄로 접는다. JSON 항목 모양은 그대로(제목을 싣지 않는다)."""
    _log("안녕", "네!", "2026-09-12 10:00:00")
    assert DatabaseManager().rename_session(1, "<b>굵게</b>")
    text = client.get("/api/logs/export", params={"format": "md", "lang": "ko"}).text
    assert "### 대화 #1 — \\<b>굵게\\</b>" in text
    data = json.loads(client.get("/api/logs/export", params={"format": "json", "lang": "ko"}).text)
    assert "session_title" not in data["entries"][0] and data["entries"][0]["session_id"] == 1
