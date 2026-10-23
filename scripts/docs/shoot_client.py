# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/shoot_client.py
# 캐릭터 앱 스크린샷 무인 촬영 — 사용설명서(docs/manual)용(캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획).
#
# 확인용 빌드(Unity 제품 이름 'OpenMascotAI … Check' — 사용자 앱과 설정·데이터·레지스트리 자리가 갈린다)를 검사 인자로 띄우고, 앱이 로그에
# 남긴 "[DebugArgs] <인자> shown rect=x0,y0,x1,y1"(그 창의 화면 픽셀 사각형) 하나마다 그 사각형만 잘라 저장한다 — 창 밖 바탕화면은 찍지 않고,
# 바탕화면 위에 뜨는 시작 화면([IntroDump] 줄)은 저장하지 않는다. 아무것도 누르지 않는다(검사 인자가 창을 열고 닫는다).
# 촬영 묶음(RUNS)은 앱 실행 하나마다 찍는 그림들이다 — 그림 이름은 설명서의 캐릭터 앱 그림 파일 이름(docs/manual/<언어>/images/client/<이름>.png).
#
# 막는 것(refuse_reason — 하나라도 걸리면 아무것도 띄우지 않는다):
#   · 빌드의 제품 이름(<빌드>/OpenMascotAI_Data/app.info 둘째 줄)이 확인용('OpenMascotAI … Check')이 아니다 — 사용자 앱 이름이면 사용자 설정을 쓴다.
#   · 사용자의 캐릭터 앱이 켜져 있다(빌드 폴더 밖의 OpenMascotAI.exe) — 대신 끄지 않는다.
#   · 촬영 포트(서버 47546·관리 패널 47994~47997)를 누가 듣고 있다 — 사용자의 서버·관리 패널 포트(3545·3990~4009 등)와 M3P 문서 촬영 포트(3973)는
#     쓰지 않는다(test_shoot_client가 대조한다).
# 확인용 settings.json은 빌드 폴더의 exe 옆에만 쓴다 — 서버 주소 비움·포트 47546(아무도 듣지 않는다)·자비스·파일 색인·업데이트 확인 끔. 언어(-uilang)·
# 보기(-uiview)는 실행마다 인자로 준다(저장하지 않는다). 관리 패널 찾기는 -panelports 47994-47997, 도움말 글은 앱에 든 것(-guidebuiltin)이라 밖으로 나가지 않는다.
# 대화 기록 그림은 예시 대화(LOG_SAMPLES — 이름은 관리 패널 그림의 예시와 같은 루시아·하루·지수 / Lucia·Haru·Jamie, 대화 제목은 shoot_server.SESSION_SAMPLES)를
# 출력 폴더의 JSON으로 써서 -logsample로만 보인다 — 실제 대화를 넣지 않고, 서버에 보내지도 저장하지도 않는다.
# 개인정보: 실행마다 -uitextdump로 받은 창의 글에서 계정 이름(밑줄을 '-'로 바꾼 꼴 포함 — 스크래치 폴더 이름의 꼴)·컴퓨터 이름·사용자 폴더 경로·IPv4 주소
# (127.0.0.1 빼고)가 보이면 그 실행의 그림을 지우고 실패한다(find_leaks). 투명 창 검사: 띄우기 전과 첫 [DebugArgs] shown 뒤 주 모니터의 거의 검은 비율을
# 견준다(+0.25 이상이면 투명 창이 깨진 것 — 그 실행의 그림을 지운다. 화면 그림은 저장하지 않는다).
# 바탕화면 가리기: 실행마다 앱보다 먼저 주 모니터 전체를 덮는 어두운 단색 창(BACKDROP — 맨 위가 아니다. 앱 창은 늘 위에 떠서 그 위에 그려진다)을 띄운다 —
# 둥근 창 모서리 바깥과 반투명 부분에 바탕화면이 비치지 않게(덩어리 3 M3C 실빌드 시험에서 찾음). 그 색은 '거의 검정'이 아니어서 투명 창 검사가 그대로 선다.
# 사용: python scripts/docs/shoot_client.py <빌드 폴더> <출력 폴더> [--lang ko|en|both] [--runs 이름,…] [--trial]
#   --trial  코드 확인용 — 검사 인자 셋(-logsample·-lockpreview·-jarvisconfirmpreview)의 묶음만
#   그림은 <출력 폴더>/<언어>/<그림 이름>.png — 설명서 폴더에 바로 쓰지 않는다(한 장씩 본 뒤 옮긴다)
# EN: Unattended screenshots of the character app for the manual. Launches a check build (product name 'OpenMascotAI … Check') with
#     debug flags over a dark backdrop window (so rounded corners never show the desktop), crops each logged window rect only, never
#     presses anything. Refuses a non-check build, a running user app, or busy
#     scratch ports; writes the check settings.json next to the exe; shows only example conversations (-logsample); deletes a run's
#     shots if its text dump shows the account/computer name, a user folder path or an IPv4 address, or if the transparent window broke.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
import os
import re
import socket
import subprocess
import sys
import time
from datetime import datetime, timedelta
from pathlib import Path

from shoot_server import SESSION_SAMPLES, _utf8_stdout

REPO_ROOT = Path(__file__).resolve().parents[2]
CLIENT_IMAGES = {lang: REPO_ROOT / "docs" / "manual" / lang / "images" / "client" for lang in ("ko", "en")}
EXE_NAME = "OpenMascotAI.exe"
CHECK_PRODUCT = re.compile(r"OpenMascotAI(?: \S+)* Check")   # 확인용 빌드의 제품 이름(사용자 앱은 'OpenMascotAI')
SERVER_PORT = 47546                                        # 확인용 settings.json의 서버 포트 — 아무도 듣지 않는다
PANEL_PORTS = (47994, 47997)                               # -panelports — 관리 패널 찾기 범위
NEW_IMAGES = ()                                             # 설명서에 아직 없는 새 그림(그 밖의 이름은 이미 있는 그림을 다시 찍는다) — settings-advanced·mapping-advanced는 M3C 그림 계획 Task 5에서 넣었다
TIME_FORMAT = "%Y-%m-%d %H:%M:%S"                          # 서버가 쓰는 시각 꼴(로그·대화 목록 — 앱이 이 꼴로 읽는다)
BACKGROUND_EVENT_USER = "System:BackgroundEvent"           # 캐릭터가 먼저 건 말 행(Server/Protocol/ChatLogFilter.BackgroundEventUser)
SHOWN = re.compile(r"\[(DebugArgs|IntroDump|Handoff)\] (\S+)(?: (\S+))? shown rect=(-?\d+),(-?\d+),(-?\d+),(-?\d+)")
BLACK_MAX = 12      # 채널 최댓값이 이보다 작으면 '거의 검정'
BLACK_RISE = 0.25   # 띄우기 전보다 거의 검은 비율이 이만큼 이상 오르면 투명 창이 깨진 것으로 본다
BACKDROP = "#101014"   # 찍는 동안 주 모니터를 덮는 단색 — 둥근 창 모서리에 바탕화면 대신 보인다(채널 최댓값 20 ≥ BLACK_MAX — 투명 창 검사가 검정으로 세지 않는다)
BACKDROP_SETTLE = 1.5  # 배경 창이 그려질 때까지 기다리는 시간(초)
COMMON_ARGS = ["-panelports", "%d-%d" % PANEL_PORTS, "-guidebuiltin"]

# 촬영 묶음 — 앱 실행 하나에 찍는 그림. view: -uiview, args: 검사 인자("<sample>"은 예시 대화 파일 경로로 바뀐다), shots: shown 표지 → 그림 이름.
# 표지 = 로그 줄의 인자 이름(앞 '-' 뺌) + 값이 있으면 '_' + 값("-settingstab Live2Db" → "settingstab_Live2Db"). 탭 이름 뒤 b는 맨 아래, m은 가운데로 굴리고,
# '@카드'는 그 카드가 보이게 굴린다(-mappingwindowreveal도 표정·모션 창에서 같다 — 맨 아래·가운데로는 닿지 않는 카드, 캐릭터 앱 C13).
RUNS = [
    {"name": "tabs", "view": "simple",
     "args": ["-settingstab", "Live2D,Live2Db,Jarvis,Jarvisb,Voice,Voiceb,Server,Lock,Update", "-settingstabdelay", "10", "-settingstabstep", "2.5"],
     "shots": {"settingstab_Live2D": "settings-character", "settingstab_Live2Db": "settings-character-2",
               "settingstab_Jarvis": "settings-jarvis", "settingstab_Jarvisb": "settings-advanced",
               "settingstab_Voice": "settings-sound", "settingstab_Voiceb": "settings-voice",
               "settingstab_Server": "settings-server", "settingstab_Lock": "settings-lock", "settingstab_Update": "settings-update"}},
    {"name": "tabs-advanced", "view": "advanced",
     "args": ["-settingstab", "Graphic,Jarvism,Etc@RealTalkCard", "-settingstabdelay", "10", "-settingstabstep", "2.5"],
     "shots": {"settingstab_Graphic": "settings-graphics", "settingstab_Jarvism": "settings-jarvis-2", "settingstab_Etc@RealTalkCard": "settings-etc"}},
    {"name": "reset", "view": "simple",
     "args": ["-confirmpreview", "reset", "-confirmpreviewdelay", "10", "-confirmpreviewstep", "3"],
     "shots": {"confirmpreview_reset": "settings-reset"}},
    {"name": "menu-mapping", "view": "simple",
     "args": ["-contextmenu", "-contextmenudelay", "10", "-mappingwindow", "-mappingwindowdelay", "16"],
     "shots": {"contextmenu": "context-menu", "mappingwindow": "mapping"}},
    {"name": "mapping-advanced", "view": "advanced",
     "args": ["-mappingwindow", "-mappingwindowdelay", "10", "-mappingwindowreveal", "GroupCard"],
     "shots": {"mappingwindow": "mapping-advanced"}},
    {"name": "previews", "view": "simple", "trial": True,
     "args": ["-logsample", "<sample>", "-logsampledelay", "10", "-lockpreview", "-lockpreviewdelay", "18",
              "-jarvisconfirmpreview", "-jarvisconfirmpreviewdelay", "26"],
     "shots": {"logsample": "log", "lockpreview": "lock-screen", "jarvisconfirmpreview": "jarvis-confirm"}},
]

# 예시 대화(-logsample) — 언어별. 첫째가 지금 대화(오른쪽에 말풍선이 보인다), 나머지는 왼쪽 목록에만. 대화마다 (몇 분 전, 행 목록),
# 행 = (내 말, 캐릭터 말, 감정) — 내 말이 BACKGROUND_EVENT_USER면 캐릭터가 먼저 건 말(사람 말풍선 자리에 작은 안내). 대화 제목은 SESSION_SAMPLES 차례.
LOG_SAMPLES = {
    "ko": (
        (5, (("이번 주말에 뭐 하면 좋을까?", "날씨가 맑다면 공원 산책은 어때요? 돌아오는 길에 카페에 들러도 좋고요.", "happy"),
             ("좋다, 토요일 오후에 가 볼게.", "좋아요! 토요일 오후로 기억해 둘게요.", "happy"),
             (BACKGROUND_EVENT_USER, "지수님, 토요일 오후에는 구름이 조금 낀대요. 얇은 겉옷을 챙기면 좋겠어요.", "neutral"))),
        (24 * 60, (("저녁 뭐 먹지?", "어제는 면을 드셨으니 오늘은 따뜻한 국밥 어때요?", "neutral"),
                   ("국밥 좋다. 고마워!", "맛있게 드세요!", "happy"))),
        (3 * 24 * 60, (("다음 달에 바다 보러 가려고.", "멋져요! 바다가 보이는 숙소로 알아볼까요?", "happy"),
                       ("응, 준비물도 같이 정리해 줘.", "선크림, 모자, 여벌 옷부터 챙기세요.", "neutral"))),
    ),
    "en": (
        (5, (("What should I do this weekend?", "If it's sunny, how about a walk in the park? You could stop by a café on the way back.", "happy"),
             ("Sounds good, I'll go on Saturday afternoon.", "Great! I'll remember Saturday afternoon.", "happy"),
             (BACKGROUND_EVENT_USER, "Jamie, it looks a little cloudy on Saturday afternoon. A light jacket might be a good idea.", "neutral"))),
        (24 * 60, (("What should I have for dinner?", "You had noodles yesterday, so how about a warm soup tonight?", "neutral"),
                   ("Soup sounds great. Thanks!", "Enjoy your meal!", "happy"))),
        (3 * 24 * 60, (("I want to go and see the sea next month.", "Lovely! Shall I look for a place with a sea view?", "happy"),
                       ("Yes, and help me with a packing list.", "Start with sunscreen, a hat and a change of clothes.", "neutral"))),
    ),
}


def read_product(build: Path) -> str | None:
    """빌드의 제품 이름 — Unity가 쓰는 <빌드>/OpenMascotAI_Data/app.info의 둘째 줄(첫째 줄은 회사 이름). 없으면 None."""
    info = Path(build) / "OpenMascotAI_Data" / "app.info"
    try:
        lines = info.read_text(encoding="utf-8").splitlines()
    except OSError:
        return None
    return lines[1].strip() if len(lines) > 1 else None


def product_problem(product: str | None) -> str | None:
    """확인용 빌드가 아니면 까닭 한 줄(찍지 않는다), 맞으면 None."""
    if not product:
        return "빌드의 제품 이름을 읽지 못했다(OpenMascotAI_Data/app.info)"
    if not CHECK_PRODUCT.fullmatch(product):
        return "확인용 빌드가 아니다(제품 이름 %r — 'OpenMascotAI … Check'여야 한다)" % product
    return None


def refuse_reason(build: Path, product: str | None, running_exes: list[str], busy_ports: set[int]) -> str | None:
    """찍지 않을 까닭(없으면 None) — 확인용 빌드가 아님, 빌드 폴더 밖의 캐릭터 앱이 켜져 있음, 촬영 포트를 누가 씀."""
    problem = product_problem(product)
    if problem:
        return problem
    root = os.path.normcase(os.path.abspath(build))
    others = [p for p in running_exes if p and not os.path.normcase(os.path.abspath(p)).startswith(root + os.sep)]
    if others:
        return "사용자의 캐릭터 앱이 켜져 있다(빌드 폴더 밖의 %s %d개) — 잠시 꺼 달라고 한다(대신 끄지 않는다)" % (EXE_NAME, len(others))
    if busy_ports:
        return "촬영 포트를 다른 프로그램이 쓰고 있다: %s" % ", ".join(str(p) for p in sorted(busy_ports))
    return None


def scratch_ports() -> list[int]:
    """확인용 실행이 쓰는 포트 — 서버 하나와 관리 패널 찾기 범위."""
    return [SERVER_PORT] + list(range(PANEL_PORTS[0], PANEL_PORTS[1] + 1))


def settings_json(lang: str) -> dict:
    """확인용 settings.json(빌드 폴더의 exe 옆) — 서버 주소 비움(이 컴퓨터)·포트 47546, 자비스·파일 색인·업데이트 확인 끔, 언어는 그 실행의 언어.
    보기는 -uiview 인자로 준다('고급 설정 보기' 저장값은 끔)."""
    return {
        "version": 6,
        "server": {"ip": "", "port": str(SERVER_PORT), "accessToken": ""},
        "misc": {"uiLanguage": lang, "firstRunHintShown": True, "showAdvanced": False},
        "update": {"checkOnStartup": False},
        "jarvis": {"enabled": False, "fileIndexOn": False},
    }


def selected_runs(names: list[str] | None, trial: bool) -> list[dict]:
    """찍을 묶음 — --trial이면 검사 인자 셋의 묶음만, --runs면 그 이름들(모르는 이름은 ValueError), 아니면 전부."""
    if trial:
        return [r for r in RUNS if r.get("trial")]
    if not names:
        return list(RUNS)
    known = {r["name"]: r for r in RUNS}
    unknown = [n for n in names if n not in known]
    if unknown:
        raise ValueError("모르는 묶음: " + ", ".join(unknown))
    return [known[n] for n in names]


def app_args(run: dict, lang: str, dump: Path, sample: Path | None) -> list[str]:
    """그 실행의 앱 인자 — 언어·보기·글 쏟기(개인정보 검사용)·관리 패널 포트·내장 도움말 + 묶음의 검사 인자("<sample>" → 예시 대화 파일)."""
    args = ["-uilang", lang, "-uiview", run["view"], "-uitextdump", str(dump)] + COMMON_ARGS
    for a in run["args"]:
        if a == "<sample>":
            if sample is None:
                raise ValueError(run["name"] + " — 예시 대화 파일이 필요하다")
            a = str(sample)
        args.append(a)
    return args


def shown_lines(text: str) -> list[tuple[str, str, tuple[int, int, int, int]]]:
    """로그 글의 shown 줄 — (출처, 표지, 사각형 x0,y0,x1,y1). 표지 = 인자 이름(앞 '-' 뺌) + 값이 있으면 '_' + 값('/'·'+'는 '_')."""
    out = []
    for m in SHOWN.finditer(text):
        tag = m.group(2).lstrip("-") + ("_" + m.group(3) if m.group(3) else "")
        out.append((m.group(1), tag.replace("/", "_").replace("+", "_"), tuple(int(m.group(i)) for i in range(4, 8))))
    return out


def log_sample(lang: str, now: datetime) -> dict:
    """예시 대화 파일(-logsample)의 내용 — 칸 이름은 서버 응답과 같다(GUI/Log/LogController.Sample의 LogSampleFile·SessionData·LogData).
    대화 id는 오래된 것부터 1, 2, 3 — 지금 대화는 마지막 id. 행 id도 오래된 것부터. 시각은 now 기준(몇 분 전)."""
    sessions, logs = [], []
    convs = LOG_SAMPLES[lang]
    titles = SESSION_SAMPLES[lang]
    log_id = 0
    for sid, (title, (minutes_ago, rows)) in enumerate(reversed(list(zip(titles, convs))), start=1):
        last = now - timedelta(minutes=minutes_ago)
        first = last - timedelta(minutes=2 * (len(rows) - 1))
        for k, (user, assistant, emotion) in enumerate(rows):
            log_id += 1
            t = (first + timedelta(minutes=2 * k)).strftime(TIME_FORMAT)
            logs.append({"id": log_id, "user": user, "assistant": assistant, "emotion": emotion,
                         "userTime": t, "assistantTime": t, "session_id": sid})
        sessions.append({"id": sid, "title": title, "created_at": first.strftime(TIME_FORMAT),
                         "updated_at": last.strftime(TIME_FORMAT), "count": len(rows)})
    current = len(sessions)   # 마지막으로 만든 것 = 가장 최근 = 첫째 제목
    sessions.reverse()        # 서버처럼 최근 것부터
    return {"current_session_id": current, "sessions": sessions, "logs": logs, "window_start_log_id": 0}


def find_leaks(text: str, account: str, computer: str) -> list[str]:
    """글에 보이면 안 되는 것의 종류(값은 돌려주지 않는다) — 계정 이름(밑줄 → '-' 꼴 포함)·컴퓨터 이름·사용자 폴더 경로·IPv4 주소(127.0.0.1·0.0.0.0 빼고)."""
    found = []
    low = (text or "").lower()
    for kind, value in (("계정 이름", account), ("계정 이름('-' 꼴)", (account or "").replace("_", "-")), ("컴퓨터 이름", computer)):
        if value and len(value) >= 3 and value.lower() in low and kind not in found:
            if kind == "계정 이름('-' 꼴)" and value == account:
                continue
            found.append(kind)
    if re.search(r"[A-Za-z]:[\\/]+users[\\/]", low) or re.search(r"(?<![a-z])/users/", low):
        found.append("사용자 폴더 경로")
    for ip in re.findall(r"(?<![\d.])(?:\d{1,3}\.){3}\d{1,3}(?![\d.])", text or ""):
        if ip not in ("127.0.0.1", "0.0.0.0") and all(int(p) <= 255 for p in ip.split(".")):
            found.append("IPv4 주소")
            break
    return found


def dump_texts(dump: Path) -> list[str]:
    """글 쏟기 파일(-uitextdump — [{lang, where, text}, …])의 글. 없거나 못 읽으면 빈 목록."""
    try:
        data = json.loads(Path(dump).read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return []
    return [str(e.get("text", "")) for e in data if isinstance(e, dict)]


def backdrop_code(color: str) -> str:
    """배경 창 프로세스가 도는 파이썬 코드 — 주 모니터를 덮는 테두리 없는 단색 창. 맨 위(topmost)로 두지 않는다 — 앱 창은 늘 위에 떠서(TransparentApp) 그 위에 그려진다."""
    return ("import tkinter as t\n"
            "r = t.Tk()\n"
            "r.overrideredirect(True)\n"
            "r.geometry('%dx%d+0+0' % (r.winfo_screenwidth(), r.winfo_screenheight()))\n"
            "r.configure(bg=" + repr(color) + ")\n"
            "r.mainloop()\n")


# ── 여기부터는 실제로 띄우고 찍는다(테스트하지 않는다 — 무거운 일) ──────────────────────────
def running_exe_paths() -> list[str]:
    """켜져 있는 OpenMascotAI.exe의 경로들(PowerShell Get-Process). 못 읽으면 빈 목록."""
    r = subprocess.run(["powershell", "-NoProfile", "-Command",
                        "Get-Process OpenMascotAI -ErrorAction SilentlyContinue | ForEach-Object { $_.Path }"],
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    return [line.strip() for line in r.stdout.splitlines() if line.strip()]


def busy(ports: list[int]) -> set[int]:
    """127.0.0.1에서 누가 듣고 있는 포트(접속이 되면 듣는 것)."""
    out = set()
    for port in ports:
        with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
            s.settimeout(0.3)
            if s.connect_ex(("127.0.0.1", port)) == 0:
                out.add(port)
    return out


def black_ratio(grab) -> float:
    """주 모니터의 거의 검은 픽셀 비율 — 1/8로 줄여 센다. 그림은 메모리에서만 쓰고 저장하지 않는다."""
    small = grab.grab().convert("RGB").reduce(8)
    px = list(small.get_flattened_data() if hasattr(small, "get_flattened_data") else small.getdata())
    return sum(1 for r, g, b in px if max(r, g, b) < BLACK_MAX) / max(1, len(px))


def shoot_run(build: Path, out: Path, lang: str, run: dict, seconds: float, account: str, computer: str) -> bool:
    """묶음 하나 — settings.json을 쓰고 띄워 shown 줄마다 그 사각형만 찍고, 끝나면 끈다. 개인정보·투명 창 검사에 걸리면 그 묶음의 그림을 지운다."""
    from PIL import ImageGrab
    folder = out / lang
    folder.mkdir(parents=True, exist_ok=True)
    log, dump = folder / (run["name"] + ".log"), folder / (run["name"] + ".json")
    for p in (log, dump):
        if p.exists():
            p.unlink()
    sample = None
    if "<sample>" in run["args"]:
        sample = folder / ("log_sample_" + lang + ".json")
        sample.write_text(json.dumps(log_sample(lang, datetime.now()), ensure_ascii=False, indent=1), encoding="utf-8")
    (Path(build) / "settings.json").write_text(json.dumps(settings_json(lang), ensure_ascii=False, indent=1), encoding="utf-8")
    # 바탕화면 가리기 — 앱보다 먼저 띄운다(앱 창은 늘 위에 뜬다). 투명 창 검사의 '띄우기 전'도 이 배경 위에서 잰다
    backdrop = subprocess.Popen([sys.executable, "-c", backdrop_code(BACKDROP)])
    proc = None
    main_screen = None
    saved, seen = [], set()
    try:
        time.sleep(BACKDROP_SETTLE)
        before = black_ratio(ImageGrab)
        proc = subprocess.Popen([str(Path(build) / EXE_NAME), "-logFile", str(log)] + app_args(run, lang, dump, sample), cwd=str(build))
        start, pos = time.time(), 0
        while time.time() - start < seconds and proc.poll() is None:
            time.sleep(0.25)
            if not log.exists():
                continue
            with open(log, encoding="utf-8", errors="replace") as f:
                f.seek(pos)
                chunk = f.read()
                pos = f.tell()
            for source, tag, (x0, y0, x1, y1) in shown_lines(chunk):
                name = run["shots"].get(tag)
                if source == "DebugArgs" and main_screen is None:
                    main_screen = black_ratio(ImageGrab)
                if name is None or tag in seen or x1 <= x0 or y1 <= y0:
                    continue
                path = folder / (name + ".png")
                ImageGrab.grab(bbox=(x0, y0, x1, y1)).save(path)
                saved.append(path)
                seen.add(tag)
            if seen >= set(run["shots"]):
                time.sleep(1.0)   # 마지막 글 쏟기가 파일에 쓰일 시간
                break
    finally:
        for p in (proc, backdrop):   # 이 실행이 띄운 둘만 끈다
            if p is not None and p.poll() is None:
                p.terminate()
                try:
                    p.wait(10)
                except subprocess.TimeoutExpired:
                    p.kill()
    ok = seen >= set(run["shots"])
    notes = []
    if not ok:
        notes.append("못 본 표지: " + ", ".join(sorted(set(run["shots"]) - seen)))
    rise = None if main_screen is None else main_screen - before
    if rise is not None and rise >= BLACK_RISE:
        ok = False
        notes.append("투명 창 검사 실패(+%.3f) — boot.config의 force-d3d11-bitblt-model부터 본다" % rise)
    leaks = sorted({k for t in dump_texts(dump) for k in find_leaks(t, account, computer)})
    if leaks:
        ok = False
        notes.append("개인정보 모양: " + ", ".join(leaks))
    if not dump_texts(dump):
        ok = False
        notes.append("글 쏟기 파일이 비었다 — 개인정보 검사를 못 했다")
    if not ok:
        for p in saved:
            if p.exists():
                p.unlink()
        saved = []
    print("%s/%s: %d장 저장 · %.0f초 · 투명 창 %s · 개인정보 %s%s" % (
        lang, run["name"], len(saved), time.time() - start,
        "그림 없음" if rise is None else "+%.3f" % rise, "0" if not leaks else str(len(leaks)),
        "" if not notes else " — " + " / ".join(notes)))
    return ok


def main(argv: list[str] | None = None) -> int:
    _utf8_stdout()
    p = argparse.ArgumentParser(description="캐릭터 앱 스크린샷 무인 촬영 — 확인용 빌드만 찍는다(창 사각형만)")
    p.add_argument("build", type=Path, help="확인용 빌드 폴더(OpenMascotAI.exe가 있는 곳)")
    p.add_argument("out", type=Path, help="출력 폴더(<출력>/<언어>/<그림 이름>.png)")
    p.add_argument("--lang", choices=("ko", "en", "both"), default="both")
    p.add_argument("--runs", help="찍을 묶음 이름(쉼표) — 없으면 전부")
    p.add_argument("--trial", action="store_true", help="검사 인자 셋의 묶음만(코드 확인용)")
    p.add_argument("--seconds", type=float, default=180, help="묶음 하나의 시간 한도(초)")
    a = p.parse_args(argv)
    runs = selected_runs(a.runs.split(",") if a.runs else None, a.trial)
    reason = refuse_reason(a.build, read_product(a.build), running_exe_paths(), busy(scratch_ports()))
    if reason:
        print("찍지 않음 — " + reason)
        return 2
    account = os.environ.get("USERNAME") or os.environ.get("USER") or ""
    computer = os.environ.get("COMPUTERNAME") or ""
    langs = ("ko", "en") if a.lang == "both" else (a.lang,)
    failed = [l + "/" + r["name"] for l in langs for r in runs if not shoot_run(a.build, a.out, l, r, a.seconds, account, computer)]
    print("실패 %d묶음%s" % (len(failed), "" if not failed else ": " + ", ".join(failed)))
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
