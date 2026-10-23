# 캐릭터 앱 촬영 도구(shoot_client.py)의 순수 부분 테스트 — 앱을 띄우지 않는다(띄우고 찍는 부분은 무거운 일이라 실빌드 확인에서 본다).
# 묶음의 검사 인자·탭 이름·확인 카드 이름은 캐릭터 앱 코드와, 그림 이름은 설명서 그림 폴더와, 예시 대화의 칸 이름은 앱의 클래스와 대조한다
# (캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획). 실제 계정 이름·주소는 쓰지 않는다(지어낸 값 — 윈도우 경로는 역슬래시 BS를 글자로 이어 붙인다).
import json
import re
from datetime import datetime
from pathlib import Path

import pytest

import shoot_client as c
import shoot_server

ROOT = Path(__file__).resolve().parents[2]
CLIENT = ROOT / "OpenMascotAI_Client" / "Assets" / "Scripts" / "OpenMascotAI"
BS = "\\"                  # 윈도우 경로 구분자(역슬래시) — 글자로 이어 붙인다


def _src(rel: str) -> str:
    return (CLIENT / rel).read_text(encoding="utf-8")


def test_only_a_check_build_is_shot(tmp_path):
    assert c.product_problem("OpenMascotAI C10 Check") is None
    assert c.product_problem("OpenMascotAI Check") is None
    assert c.product_problem("OpenMascotAI") is not None          # 사용자 앱의 제품 이름
    assert c.product_problem("OpenMascotAI Checker") is not None
    assert c.product_problem(None) is not None
    data = tmp_path / "OpenMascotAI_Data"
    data.mkdir()
    (data / "app.info").write_text("MelissaIndustry\nOpenMascotAI C10 Check", encoding="utf-8")
    assert c.read_product(tmp_path) == "OpenMascotAI C10 Check"
    assert c.read_product(tmp_path / "없음") is None


def test_refuses_a_running_user_app_and_busy_ports(tmp_path):
    build = tmp_path / "build"
    ok = "OpenMascotAI C10 Check"
    assert c.refuse_reason(build, ok, [str(build / c.EXE_NAME)], set()) is None     # 빌드 폴더 안의 확인용 앱
    assert c.refuse_reason(build, ok, [str(tmp_path / "Program" / c.EXE_NAME)], set()) is not None
    assert c.refuse_reason(build, ok, [], {c.SERVER_PORT}) is not None
    assert c.refuse_reason(build, "OpenMascotAI", [], set()) is not None


def test_scratch_ports_avoid_the_real_ones():
    # 사용자의 서버(3545·3546·3982·3983·4595)·관리 패널(3990~4009)과 M3P 문서 촬영 포트(3973)는 쓰지 않는다
    real = {3545, 3546, 3973, 3982, 3983, 4595} | set(range(3990, 4010))
    assert not set(c.scratch_ports()) & real
    assert c.scratch_ports() == [47546, 47994, 47995, 47996, 47997]


def test_settings_json_points_nowhere_and_matches_the_schema():
    s = c.settings_json("en")
    assert s["server"] == {"ip": "", "port": "47546", "accessToken": ""}
    assert s["jarvis"] == {"enabled": False, "fileIndexOn": False}
    assert s["update"]["checkOnStartup"] is False
    assert s["misc"]["uiLanguage"] == "en" and s["misc"]["showAdvanced"] is False
    version = int(re.search(r"public const int CurrentVersion = (\d+);", _src("Settings/AppSettings.cs")).group(1))
    assert s["version"] == version


def test_shown_lines_make_tags():
    log = ("[IntroDump] intro/LocalOff shown rect=0,0,1920,1080\n"
           "[DebugArgs] -settingstab Live2Db shown rect=500,140,1420,900\n"
           "[DebugArgs] -confirmpreview reset shown rect=1,2,3,4\n"
           "[DebugArgs] -logsample shown rect=10,20,830,700\n"
           "[DebugArgs] -settingstab Voice 하단 줄 — 숨김\n")
    assert c.shown_lines(log) == [("IntroDump", "intro_LocalOff", (0, 0, 1920, 1080)),
                                  ("DebugArgs", "settingstab_Live2Db", (500, 140, 1420, 900)),
                                  ("DebugArgs", "confirmpreview_reset", (1, 2, 3, 4)),
                                  ("DebugArgs", "logsample", (10, 20, 830, 700))]


def test_every_image_once_and_only_manual_names():
    names = [n for r in c.RUNS for n in r["shots"].values()]
    assert len(names) == len(set(names)) == 19        # 다시 찍기 17 + 새 그림 2
    for lang, folder in c.CLIENT_IMAGES.items():
        have = {p.stem for p in folder.glob("*.png")}
        for n in names:
            assert n in have or n in c.NEW_IMAGES, (lang, n)
        assert not set(c.NEW_IMAGES) & have, lang
    for not_ours in ("tray-menu", "chat", "desktop", "capture-gallery"):   # 직접 찍는 그림·그대로 두는 그림
        assert not_ours not in names


def test_runs_use_flags_tabs_and_cards_the_app_knows():
    code = _src("Settings/UiDebugArgs.cs") + _src("GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs")
    enum = _src("GUI/UISettingEnums.cs").split("enum TabsEnum")[1].split("}")[0]
    tabs = set(re.findall(r"^\s*(\w+) = \d+,", enum, re.M))
    cards = set(re.findall(r'"(\w+)"', _src("Settings/UiDebugArgs.cs").split("ConfirmPreviewNames =")[1].split(";")[0]))
    for r in c.RUNS:
        args = r["args"]
        for flag in [a for a in args if a.startswith("-")]:
            assert '"' + flag + '"' in code, (r["name"], flag)
        if "-settingstab" in args:
            for entry in args[args.index("-settingstab") + 1].split(","):
                tab, _, card = entry.partition("@")      # '탭@카드' — 그 카드가 보이게(캐릭터 앱 C13): 카드는 설정 창 베이커가 만드는 이름
                assert re.sub(r"[bm]$", "", tab) in tabs, entry
                assert not card or '"' + card + '"' in _src("Editor/SettingsLayoutBaker.cs"), entry
        if "-mappingwindowreveal" in args:                # 표정·모션 창 고급 카드 이름(캐릭터 앱 C13)
            card = args[args.index("-mappingwindowreveal") + 1]
            assert '"' + card + '"' in _src("Characters/Ui/MappingWindowModel.cs").split("AdvancedCards =")[1].split(";")[0], card
        if "-confirmpreview" in args:
            for name in args[args.index("-confirmpreview") + 1].split(","):
                assert name in cards, name
        assert r["view"] in ("simple", "advanced")
    trial = [a for r in c.selected_runs(None, trial=True) for a in r["args"]]
    for flag in ("-logsample", "-lockpreview", "-jarvisconfirmpreview"):   # 검사 인자 셋은 확인용 묶음(--trial)에 든다
        assert flag in trial


def test_app_args_set_language_view_dump_and_the_sample(tmp_path):
    run = c.selected_runs(["previews"], trial=False)[0]
    args = c.app_args(run, "en", tmp_path / "d.json", tmp_path / "s.json")
    assert args[:6] == ["-uilang", "en", "-uiview", "simple", "-uitextdump", str(tmp_path / "d.json")]
    assert args[args.index("-panelports") + 1] == "47994-47997" and "-guidebuiltin" in args
    assert args[args.index("-logsample") + 1] == str(tmp_path / "s.json") and "<sample>" not in args
    with pytest.raises(ValueError):
        c.app_args(run, "en", tmp_path / "d.json", None)
    with pytest.raises(ValueError):
        c.selected_runs(["없는 묶음"], trial=False)


def test_log_sample_is_example_data_the_app_accepts():
    rules = _src("Server/Protocol/LogSampleRules.cs")
    max_sessions = int(re.search(r"MaxSessions = (\d+);", rules).group(1))
    max_rows = int(re.search(r"MaxRows = (\d+);", rules).group(1))
    assert '"' + c.BACKGROUND_EVENT_USER + '"' in _src("Server/Protocol/ChatLogFilter.cs")
    now = datetime(2026, 10, 24, 15, 0, 0)
    for lang, who in (("ko", "지수님"), ("en", "Jamie")):
        d = c.log_sample(lang, now)
        sessions, logs = d["sessions"], d["logs"]
        assert [s["title"] for s in sessions] == shoot_server.SESSION_SAMPLES[lang]   # 관리 패널 그림의 대화 목록과 같은 셋
        assert sessions[0]["id"] == d["current_session_id"]                          # 최근 것부터 — 첫째가 지금 대화
        assert [s["updated_at"] for s in sessions] == sorted((s["updated_at"] for s in sessions), reverse=True)
        ids = [l["id"] for l in logs]
        assert len(ids) == len(set(ids)) and min(ids) > 0 and len(logs) <= max_rows and len(sessions) <= max_sessions
        assert {l["session_id"] for l in logs} <= {s["id"] for s in sessions}
        current = [l for l in logs if l["session_id"] == d["current_session_id"]]
        assert len(current) >= 2 and any(l["user"] == c.BACKGROUND_EVENT_USER for l in current)   # 캐릭터가 먼저 건 말 한 줄
        assert any(who in l["assistant"] for l in current)
        for s in sessions:
            assert s["count"] == sum(1 for l in logs if l["session_id"] == s["id"])
            datetime.strptime(s["updated_at"], c.TIME_FORMAT)
        assert d["window_start_log_id"] == 0
        json.dumps(d, ensure_ascii=False)


def test_log_sample_fields_are_the_client_field_names():
    def fields(src: str, cls: str) -> set:
        body = src.split("class " + cls)[1].split("\n    }")[0]
        return set(re.findall(r"public (?:int|string|List<\w+>) (\w+);", body))
    d = c.log_sample("ko", datetime(2026, 10, 24, 15, 0, 0))
    assert set(d) == fields(_src("GUI/Log/LogController.Sample.cs"), "LogSampleFile")
    wire = _src("Server/WirePayloads.cs").split("class SessionData ")[1].split("}")[0]
    assert set(d["sessions"][0]) == set(re.findall(r"public (?:int|string) (\w+);", wire))
    assert set(d["logs"][0]) == fields(_src("Server/LogData.cs"), "LogData")


def test_find_leaks_names_the_kind_not_the_value():
    acct, pc = "tester_acct", "TEST-PC07"
    assert c.find_leaks("설정 저장 위치: C:" + BS + "Users" + BS + "someone" + BS + "AppData", acct, pc) == ["사용자 폴더 경로"]
    assert c.find_leaks("C:/Users/someone/x", acct, pc) == ["사용자 폴더 경로"]
    assert c.find_leaks("Tester_Acct 님", acct, pc) == ["계정 이름"]
    assert c.find_leaks("C--Users-tester-acct-Documents", acct, pc) == ["계정 이름('-' 꼴)"]
    assert c.find_leaks("이 컴퓨터 test-pc07", acct, pc) == ["컴퓨터 이름"]
    assert c.find_leaks("서버 192.168.0.10:3545", acct, pc) == ["IPv4 주소"]
    for clean in ("ws://127.0.0.1:47546/ws", "OpenMascotAI v1.0.0", "비워 두면 이 컴퓨터", "0.0.0.0", "999.1.1.1"):
        assert c.find_leaks(clean, acct, pc) == [], clean
    assert c.find_leaks("tester_acct", "", "") == []      # 계정 이름을 못 읽은 환경에서 모두 실패하지 않게


def test_dump_texts_reads_the_text_dump(tmp_path):
    p = tmp_path / "d.json"
    p.write_text(json.dumps([{"lang": "ko", "where": "log", "text": "대화 기록"}, {"text": "x"}], ensure_ascii=False), encoding="utf-8")
    assert c.dump_texts(p) == ["대화 기록", "x"]
    assert c.dump_texts(tmp_path / "없음.json") == []


def test_backdrop_is_dark_but_not_black_and_never_topmost():
    # 찍는 동안 주 모니터를 덮는 단색 배경(둥근 창 모서리에 바탕화면이 비치지 않게) — 투명 창 검사가 '거의 검정'으로 세면 그 검사가 무너진다
    rgb = [int(c.BACKDROP[i:i + 2], 16) for i in (1, 3, 5)]
    assert c.BLACK_MAX <= max(rgb) <= 40
    code = c.backdrop_code(c.BACKDROP)
    compile(code, "<backdrop>", "exec")
    assert "overrideredirect(True)" in code and repr(c.BACKDROP) in code
    assert "topmost" not in code      # 앱 창(늘 위)보다 아래에 깔린다
