# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/claims.py
# 말과 행동이 어긋나는지 보는 판정(묶음 S12, 글래스 실측 2026-10-02 · 묶음 S13 재현율 확대 2026-10-03) — 사용자 발화가 도구로 할
# 일을 "해 달라"는 요청인지(그 카테고리·대상 도구·조회인지 행동인지), 캐릭터 답이 "해 놨어요" 같은 완료 주장인지, "할게요" 같은
# 약속인지, "도구가 없어요"·"이 기기에서는 못 해요" 같은 능력 부정인지.
# 쓰는 곳: Core/memory/facts.py(자비스 히스토리 뷰 정리 — 도구 없이 완료를 말한 쌍·지난 거절 답·조회만 하고 완료를 말한 왕복을 빼서
# 본보기가 되지 않게)와 Core/jarvis/done_guard.py(허위 완료 가드 — 요청인데 도구 없이 완료형으로 끝난 첫 답을 버리고 도구 호출을
# 강제해 한 번 다시, 강제한 호출이 요청 대상 도구인지, 도구가 돈 뒤 마무리 답이 행동 없이 완료를 말하는지).
# 패턴은 한국어 문장 끝맺음 휴리스틱이다 — 놓치면 종전 동작, 잘못 걸리면 기록 쌍 하나가 빠지거나(뷰) 재시도 한 번(가드)이라
# 둘 다 보수적으로(대상 낱말·요청 표지가 있을 때만) 잡는다. 판정 결과로 사용자 데이터를 바꾸지 않는다. 넓힐 때마다 데이터셋 v2
# 대화 행·"도구 없이 끝나는 게 정답" 교환에서 재시도·뷰 제외 0을, 도구 행의 올바른 교환에서 수용·꼬리를 다시 잰다(묶음 S13 측정).
# EN: Claim detectors (Korean heuristics): whether a user utterance requests a tool action (categories, target tools,
#     lookup vs action), whether a reply claims the action is done / promises it, and whether a reply claims a
#     tool/capability or this device cannot do it. Used by the Jarvis history view hygiene (Core/memory/facts.py) and the
#     false-completion guard (Core/jarvis/done_guard.py, Core/jarvis/turn.py).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import re
from dataclasses import dataclass
from functools import lru_cache
from typing import FrozenSet, Iterable, Optional, Tuple

# ── 요청 ──────────────────────────────────────────────────────────────────────
# 요청 = 요청 표지(또는 명사형 요청 꼴)가 있고, 아래 대상 묶음의 낱말이 있는 발화. 묶음마다 카테고리·대상 도구(강제 재시도가 불러도
# 되는 도구)·기기 거절 문구의 대상 말이 있다. "켜·꺼·열어"·"소리"·"음악"처럼 흔한 낱말 하나만으로는 잡지 않는다 — "TV 꺼줘"·
# "음악 추천해줘"·"소리 없이 지켜줘"가 요청으로 잡히면 재시도(도구 강제)가 엉뚱한 도구를 부를 수 있었다(묶음 S12 검토).
_DURATION = r"(\d+|[한두세네다섯여섯일곱여덟아홉열]+|[일이삼사오육칠팔구십백]+)\s?(초|분|시간)"
# 여러 단위 이어 쓴 길이("1분 30초", "이분 삼십초", "일분 반") — 묶음 S13
_DURATIONS = _DURATION + r"(\s?" + _DURATION + r")*(\s?반)?"
# 시각("8시 15분", "여덟시", "저녁 7시 반") — "한 시간"·"다시"는 아니다
_CLOCK = (r"(\d{1,2}|한|두|세|네|다섯|여섯|일곱|여덟|아홉|열|열한|열두)\s?시(?!간)"
          r"(\s?(\d{1,2}|[일이삼사오육칠팔구십]+)\s?분|\s?반)?")
_OBJ = r"\s?(을|를|좀|도|은|는)?\s?(좀\s?)?"
_APP_NAMES = (r"(앱|어플|프로그램|메모장|계산기|그림판|크롬|엣지|브라우저|탐색기|엑셀|워드|파워\s?포인트|카톡|카카오톡|디스코드|"
              r"스팀|작업\s?관리자|설정\s?창|노트패드|스포티파이|멜론|포토샵|일러스트레이터|프리미어|블렌더|유니티|파이참|"
              r"인텔리제이|비주얼\s?스튜디오(\s?코드)?|노션|슬랙|팀즈|아웃룩|원노트|텔레그램|파이어폭스|웨일|오비에스|반디캠|"
              r"곰플레이어|팟플레이어|알집|반디집|한컴|이클립스|터미널|명령\s?프롬프트|파워\s?셸|vs\s?code)")
_APP_VERBS = r"(켜|꺼|열어|실행|닫아|종료|다시\s?켜|다시\s?열어|띄워|재시작|끄)"
_FILENAME = (r"[\w.~-]+\.(txt|md|pdf|docx?|xlsx?|pptx?|csv|json|zip|png|jpe?g|gif|webp|bmp|hwp|log|py|"
             r"mp3|mp4|wav|m4a|flac)(?![A-Za-z0-9])")
# 전원 동작 — 시간 뒤에 오면 타이머가 아니라 예약 종료다("30분 뒤에 컴퓨터 꺼줘")
_POWER_ACT = r"(컴퓨터|PC|피씨|노트북|전원|종료|꺼|끄|재시작|재부팅|절전|잠가)"
# 영문으로 쓴 사이트 이름·주소 — 앱이 아니라 사이트다("YouTube 켜줘", "naver.com 열어줘", 리뷰 S13). 앱과 이름이 같은 것(스포티파이·멜론·
# 노션·디스코드)은 앱으로 둔다.
_LATIN_SITES = (r"youtube|netflix|google|naver|gmail|github|twitter|instagram|facebook|reddit|twitch|chatgpt|daum|wikipedia|"
                r"tving|wavve|watcha|chzzk|tiktok|linkedin|coupang|pinterest|threads")
_DOMAIN = r"[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)*\.(com|net|org|kr|io|tv|me|ai|jp|co|dev|app|gg|so|live)(?![A-Za-z0-9])"

# 대상 묶음 — (이름, 카테고리, 대상 낱말 정규식, 대상 도구, 기기 거절 문구의 대상 말). 순서는 기기 거절 문구가 고르는 순서다.
# notify(알림 창 띄우기)는 타이머 묶음의 대상이 아니다 — "타이머 30초 맞춰줘"의 강제 재시도가 알림만 띄우고 "30초 뒤에 알려 드릴게요"로
# 끝나면 타이머는 없다(리뷰 S13). "알림 보내·띄워" 꼴만 notify 묶음이다.
_TIMER_TOOLS = ("set_timer", "set_alarm", "add_reminder", "start_pomodoro", "list_timers", "cancel_timer")
_GROUP_SPECS = (
    ("timer", "timer",
     r"타이머|포모도로|뽀모도로|알람|리마인더|깨워|"
     + _DURATIONS + r"\s?(뒤|후|있다가|이따가?|지나면)(?![^.!?\n]{0,12}" + _POWER_ACT + r")|"
     + _DURATIONS + r"\s?(만|동안)?\s?(재|세어|세)\s?(줘|주|줄|봐|볼|드)|"
     + _DURATIONS + r"\s?(만|동안)?\s?카운트|"
     + r"(시|분)에\s?알려|알림\s?(을|를|좀|하나)?\s?(맞춰|설정|넣어|걸어|추가)|"
     + _CLOCK + r"\s?(에도?|까지)\s?[^.!?\n]{0,15}(알려|알림|깨워|맞춰|울려)",
     _TIMER_TOOLS, "타이머는"),
    ("notify", "timer", r"알림\s?(을|를|좀|하나)?\s?(보내|띄워)", ("notify",), "알림 띄우기는"),
    ("power", "system",
     r"절전\s?모드|재부팅|(컴퓨터|PC|피씨|노트북|전원)" + _OBJ + r"(꺼|끄|끌|잠가|잠궈|재시작|종료|재부팅|다시\s?시작)|"
     r"종료\s?예약|예약\s?종료|시스템\s?종료|로그\s?아웃|(꺼지게|종료되게|재시작되게)|재시작\s?(걸어|예약)|"
     r"종료\s?(취소|하지\s?마)|최대\s?절전|"
     + _DURATIONS + r"\s?(뒤|후|있다가|이따가?)에?\s?(자동으로\s?)?(꺼|끄|종료|재시작)",
     ("power", "cancel_shutdown"), "전원 조작은"),
    ("volume", "system",
     r"볼륨|음량|(사운드|볼륨)\s?믹서|앱별\s?(볼륨|소리)|"
     r"소리" + _OBJ + r"(키워|키우|줄여|줄이|올려|올리|낮춰|낮추|크게|작게|꺼|켜|죽여|높여|높이|내려|내리|\d{1,3})",
     ("set_volume", "get_volume", "set_mute", "set_app_volume", "open_sound_mixer"), "볼륨 조절은"),
    ("mute", "system", r"음소거|무음", ("set_mute", "set_volume", "set_mic_mute"), "음소거는"),
    # 마이크(점검 2026-11-17 T2) — "마이크 꺼줘"·"마이크 음소거"의 대상은 스피커(set_mute)가 아니라 마이크다
    ("mic", "system", r"마이크" + _OBJ + r"(꺼|끄|끌|켜|음소거|무음|막아|차단|풀어)|마이크\s?음소거", ("set_mic_mute",), "마이크 음소거는"),
    ("audio_output", "system", r"출력\s?장치|스피커로|헤드셋으로|이어폰으로|헤드폰으로",
     ("set_audio_output",), "출력 장치 바꾸기는"),
    ("dark_mode", "system",
     r"다크\s?모드|라이트\s?모드|(어두운|밝은)\s?(테마|모드)|(다크|라이트)\s?테마|테마\s?(를|을|좀)?\s?(밝게|어둡게|다크|라이트)",
     ("toggle_dark_mode",), "다크 모드 전환은"),
    # 야간 모드(야간 조명·나이트 라이트·블루라이트 필터)는 켜고 끄는 도구가 없어 설정 창을 연다(데이터 v2 정답 open_settings_page)
    ("night_light", "system", r"야간\s?(모드|조명)|나이트\s?라이트|블루\s?라이트", ("open_settings_page",), "야간 모드 설정은"),
    ("wallpaper", "system",
     r"배경\s?화면|월페이퍼|배경\s?(사진|그림|이미지)?\s?(으로|로)\s?(해|바꿔|설정|깔)|바탕\s?화면\s?(으로|로)\s?(깔|해|바꿔|설정)",
     ("set_wallpaper",), "배경 화면 바꾸기는"),
    # '설정'은 행동 동사(열어·켜·띄워·바꿔·들어가)와 붙을 때만 — "설정에서 허용했어. 다시 해 줘"는 설정 요청이 아니다(G41, 데이터 v2).
    # 맨 '설정'은 열어·켜·띄워·들어가와 바로 붙을 때만 — "공유기 설정 좀 바꿔줘"(다른 물건의 설정)는 PC 설정 창 요청이 아니다
    ("settings", "system",
     r"(설정\s?(창|페이지|화면|메뉴|앱)|(디스플레이|블루투스|와이파이|소리|사운드|업데이트|네트워크|윈도우|앱)\s?설정|설정에서)"
     r"[^.!?\n]{0,10}?(열어|켜|띄워|바꿔|들어가|보여|이동|가\s?줘|확인)|"
     r"(디스플레이|블루투스|와이파이|소리|사운드|업데이트|네트워크|윈도우|앱)\s?설정\s?(창|페이지|화면)?\s?(좀|쫌)[\s.!~]*$|"
     r"(?<![가-힣])설정" + _OBJ + r"(열어|켜|띄워|들어가|보여)",
     ("open_settings_page", "mascot"), "설정 창 열기는"),
    ("brightness", "display", r"밝기|(화면|모니터)" + _OBJ + r"(어둡게|밝게|어두워|밝아)", ("set_brightness",), "밝기 조절은"),
    ("display_off", "display", r"(모니터|화면|디스플레이)" + _OBJ + r"(꺼|끄|끌)", ("turn_off_display",), "화면 끄기는"),
    ("media", "media",
     r"(음악|노래|곡|영상|동영상|트랙|플레이리스트)" + _OBJ + r"(틀어|재생|꺼|멈춰|정지|넘겨|다시\s?틀|일시\s?정지|스킵|건너)|"
     r"일시\s?정지|(다음|이전|지난)\s?(곡|트랙|노래)|재생해|재생\s?(을|를)?\s?(멈춰|정지|다시|완전히)|재생\s?/\s?정지|"
     r"(스킵|건너\s?뛰어)\s?(해|줘|주세요)|다음\s?(거|걸로)\s?(틀어|넘겨|재생)|플레이해",
     ("media_control", "get_now_playing", "play_file"), "음악 조작은"),
    ("camera", "media", r"카메라\s?(앱)?" + _OBJ + r"(켜|열어|실행|띄워)", ("open_camera",), "카메라 열기는"),
    ("app", "app", _APP_NAMES + r"[^.!?\n]{0,8}?" + _APP_VERBS,
     ("launch_app", "close_app", "restart_app", "is_running", "kill_process", "list_processes", "focus_window"), "앱 실행은"),
    ("shell", "shell", r"(?<![A-Za-z])cmd|명령\s?프롬프트|파워\s?셸|powershell|명령어|커맨드",
     ("run_command", "run_powershell"), "명령 실행은"),
    ("window", "window",
     r"창\s?(을|를|좀|들|도|만)?\s?(좀\s?)?(정리|최소화|최대화|닫|꺼|끄|띄워|옆에|왼쪽|오른쪽|앞으로|위로|위에|분할|배치|나란히|"
     r"좌우|위아래|전환|옮겨|가운데|활성화|보여|고정|핀)|최소화|최대화|화면\s?분할|탭\s?(을|를|좀)?\s?(좀\s?)?닫|항상\s?위|"
     r"맨\s?위에|바탕\s?화면\s?(보여|보기)|(열린|열려\s?있는)\s?창|창\s?(목록|뭐)|나란히|양옆|"
     r"(앞으로|위로)\s?(가져와|띄워|올려)",
     ("list_windows", "get_active_window", "focus_window", "arrange_window", "close_window", "close_browser_tab",
      "set_always_on_top", "show_desktop", "snap_layout"), "창 정리는"),
    ("file", "file",
     r"(폴더|파일|문서|사진|다운로드|바탕\s?화면에|탐색기)[^.!?\n]{0,12}(만들|열어|지워|옮겨|복사|찾아|보여|읽어|정리|압축|"
     r"이름|삭제|이동|풀어|치워|보내|켜)|" + _FILENAME + r"|휴지통",
     ("open_path", "open_with", "list_dir", "find_files", "search_in_files", "get_file_info", "read_text_file",
      "write_text_file", "create_folder", "rename", "copy", "move", "move_to_recycle_bin", "zip", "unzip", "recent_files",
      "view_file", "empty_recycle_bin", "play_file", "set_wallpaper"), "파일·폴더 작업은"),
    ("site", "web",
     r"(유튜브|넷플릭스|사이트|검색창|홈페이지|웹\s?사이트|페이지|네이버|구글|트위터|인스타|깃허브|위키|지메일|링크|주소)"
     r"[^.!?\n]{0,8}(열어|켜|틀어|들어가|띄워|접속)|검색\s?(결과)?\s?(창|페이지)|"
     r"(?<![A-Za-z0-9.])(" + _LATIN_SITES + r")(?![A-Za-z0-9])[^.!?\n]{0,8}(열어|켜|틀어|들어가|띄워|접속)|"
     r"(?<![A-Za-z0-9/.@-])" + _DOMAIN + r"[^!?\n]{0,8}(열어|켜|들어가|띄워|접속)",
     ("open_url", "web_search_open", "open_site", "get_browser_url"), "사이트 열기는"),
    ("url", "web", r"https?://|별칭|(하면|라고\s?하면)[^.!?\n]{0,40}(열리게|켜지게|뜨게)",
     ("open_url", "read_webpage", "web_search_open", "open_site", "register_alias"), "사이트 열기는"),
    ("search", "web",
     r"(구글|네이버|유튜브)에서[^.!?\n]{0,20}(검색(?!\s?창)|찾아)|검색해\s?(줘|봐|주세요|줄래|볼래|줄\s?수)",
     ("web_search", "read_webpage", "web_search_open"), "검색은"),
    ("notes", "notes",
     r"메모\s?(를|좀|도|하나|한\s?줄)?\s?(해|남겨|적어|추가|저장|써|기록)|메모(로|에)\s?(남겨|적어|저장|기록|추가|써)|"
     r"메모\s?(목록|보여|읽어|지워|삭제)|메모에서|할\s?일|투두|적어\s?(줘|둬|놔|주세요)|기록해\s?(줘|둬|주세요|놔|줄래)",
     ("take_note", "read_notes", "list_notes", "delete_note", "add_todo", "list_todos", "complete_todo"), "메모·할 일 관리는"),
    ("clipboard", "clipboard", r"클립보드|복사해|붙여\s?넣어", ("get_clipboard_text", "set_clipboard_text"), "클립보드 사용은"),
    ("screen", "screen",
     r"캡처|캡쳐|스크린\s?샷|화면\s?(을|좀)?\s?(찍어|저장해|봐|읽어)|화면에\s?(뭐|무슨)|화면\s?뭐",
     ("capture_screen", "save_screenshot"), "화면 캡처는"),
    ("network", "network",
     r"와이파이|블루투스|인터넷\s?(연결|상태|속도)|네트워크\s?(상태|연결)|핑\s?(테스트|해|쳐|날려)|속도\s?(측정|테스트)|"
     r"fast\.com|speedtest",
     ("toggle_wifi", "toggle_bluetooth", "get_network_status", "ping", "speed_test_open"), "와이파이·블루투스 설정은"),
    ("input", "input",
     r"입력해|(?<![가-힣])타이핑|타자\s?쳐|(엔터|스페이스|백스페이스|키)\s?(를|좀)?\s?(눌러|쳐)|단축키|라고\s?(써|쳐)\s?(줘|주세요|줄래)",
     ("type_text", "send_hotkey", "press_key"), "키보드 입력은"),
    ("memory", "memory",
     r"[^\s,]{2,}[^.!?\n]{0,30}기억해\s?(줘(?![서야])|둬|놔|주세요|두세요|줄래)|"
     r"[^\s,]{2,}[^.!?\n]{0,30}잊어\s?(줘(?![서야])|버려\s?줘|주세요|줄래)|기억\s?(목록|지워|삭제)",
     ("remember_fact", "forget_fact"), "기억 관리는"),
    ("self", "self", r"마스코트|생각\s?모드|관찰\s?모드|로그\s?창|(네|너의?|니)\s?(설정\s?창|앱)|(이|마스코트)\s?(앱|프로그램)",
     ("mascot", "mascot_status"), "마스코트 설정은"),
    ("routine", "self", r"루틴" + _OBJ + r"(실행|돌려|켜|시작|지워|삭제|저장|만들|등록)", ("routine",), "루틴 실행은"),
)
# "되돌려"(undo_last)는 대상 묶음에 넣지 않는다 — 무엇을 되돌릴지 되묻는 답이 정답인 교환(데이터 correction·ambiguous 행)에서 답이
# 지난 행동을 다시 말해 허위 완료로 잡혔다. "루틴"은 동작 동사와 함께일 때만 — "운동 루틴 도와줄 수 있을까"는 잡담이다(묶음 S13 측정).
# 기억의 "~ 지워 줘"는 약한 꼴이다 — 다른 묶음이 하나도 없을 때만 기억 묶음으로 본다("파일 지워줘"·"메모 지워줘"는 기억과 무관하다,
# 데이터 v2 "지워" 꼴 153건 중 135건, 리뷰 S13).
_MEMORY_WEAK_RE = re.compile(r"[^\s,]{2,}[^.!?\n]{0,30}지워\s?(줘(?![서야])|버려\s?줘|주세요|줄래)")

# 같은 묶음 안의 반대 동작(리뷰 S13) — 끄기·닫기·지우기·취소 쪽 동사가 있으면 그쪽 도구만, 없으면 켜기·만들기 쪽 도구만 대상이다
# ("메모장 켜줘"에 kill_process, "컴퓨터 꺼줘"에 cancel_shutdown, "파일 지워줘"에 create_folder를 받지 않는다). 두 쪽 동사가 다
# 있거나("껐다가 다시 켜줘") 바꾸는 말("알람 7시로 바꿔줘")이면 묶음 도구 전부. 전원은 취소 쪽 동사가 이긴다("종료 예약 취소해줘").
# 동사는 묶음 낱말이 나온 곳부터 다른 묶음 낱말이 나오기 전까지만 본다(_verb_scope — "3분 타이머 맞추고 와이파이 꺼줘"의 "꺼"는 와이파이 쪽).
# 표: 묶음 이름 → (반대 쪽 동사, 반대 쪽 도구, 이쪽 동사 — None이면 반대 쪽이 이긴다, 이쪽 도구, 둘 다로 보는 말 — None이면 없음).
_SPLITS = {
    "timer": (r"취소|해제|꺼|껐|끄|끌|정지|삭제|지워|지우|그만|멈춰|없애|중지|없던|없었던",
              ("cancel_timer", "list_timers"),
              r"맞춰|맞추|맞출|설정|재\s?(줘|줄)|세\s?줘|세어|깨워|알려|울려|걸어|추가|넣어|시작|돌려|만들|예약|켜|다시",
              ("set_timer", "set_alarm", "add_reminder", "start_pomodoro", "list_timers"),
              r"바꿔|변경|수정|미뤄|당겨|옮겨"),
    "power": (r"취소|하지\s?마|멈춰|중지|그만|없애|없던|없었던", ("cancel_shutdown",), None, ("power",), None),
    "app": (r"꺼|껐|끄|끌|닫아|닫|종료|그만",
            ("close_app", "kill_process", "is_running", "list_processes"),
            r"켜|켰|열어|열었|실행|띄워|재시작|다시\s?(켜|열어|시작)",
            ("launch_app", "restart_app", "focus_window", "is_running", "list_processes"), None),
    "window": (r"닫|꺼|껐|끄|종료",
               ("close_window", "close_browser_tab", "list_windows", "get_active_window"),
               r"정리|최소화|최대화|띄워|옆|왼쪽|오른쪽|앞으로|위로|위에|분할|배치|나란히|좌우|위아래|전환|옮겨|가운데|활성화|보여|고정|"
               r"핀|올려|가져와",
               ("list_windows", "get_active_window", "focus_window", "arrange_window", "set_always_on_top", "show_desktop",
                "snap_layout"), None),
    "file": (r"지워|지우|삭제|버려|비워|털어|없애|휴지통",
             ("move_to_recycle_bin", "empty_recycle_bin", "list_dir", "find_files", "search_in_files", "get_file_info",
              "recent_files"),
             r"만들|열어|옮겨|복사|찾아|보여|읽어|정리|압축|이름|이동|풀어|보내|켜|저장|써|적어|바꿔",
             ("open_path", "open_with", "list_dir", "find_files", "search_in_files", "get_file_info", "read_text_file",
              "write_text_file", "create_folder", "rename", "copy", "move", "zip", "unzip", "recent_files", "view_file",
              "play_file", "set_wallpaper"), None),
    "notes": (r"지워|지우|삭제|없애|빼",
              ("delete_note", "complete_todo", "list_notes", "read_notes", "list_todos"),
              r"해|남겨|적어|추가|저장|써|기록|넣어|만들",
              ("take_note", "add_todo", "complete_todo", "list_notes", "read_notes", "list_todos"), None),
    "memory": (r"잊어|지워|지우|삭제|빼|없애", ("forget_fact",), r"기억|저장", ("remember_fact",), None),
}
_SPLIT_RES = {name: (re.compile(neg), frozenset(neg_tools), re.compile(pos) if pos else None, frozenset(pos_tools),
                     re.compile(both) if both else None)
              for name, (neg, neg_tools, pos, pos_tools, both) in _SPLITS.items()}


@dataclass(frozen=True)
class _Group:
    """대상 묶음 하나 — 카테고리·대상 낱말·대상 도구·기기 거절 문구의 대상 말."""
    name: str
    category: str
    pattern: "re.Pattern"
    tools: FrozenSet[str]
    label: str


_GROUPS = tuple(_Group(n, c, re.compile(p, re.IGNORECASE), frozenset(t), lbl) for n, c, p, t, lbl in _GROUP_SPECS)
_BY_GROUP = {g.name: g for g in _GROUPS}
# 영문으로 쓴 앱 이름("VS Code 켜줘", "Photoshop 실행해줘") — 집안 기기·PC 자체·통신 이름은 앱이 아니다. 사이트 이름·주소도 아니다
# (사이트 묶음이 맡는다 — 리뷰 S13)
_LATIN_APP_RE = re.compile(r"(?<![A-Za-z0-9])([A-Za-z][A-Za-z0-9.+#&'-]*(?:\s[A-Za-z0-9][A-Za-z0-9.+#&'-]*){0,3})"
                           + _OBJ + _APP_VERBS)
_NOT_LATIN_APPS = frozenset({"tv", "iptv", "pc", "ac", "led", "cd", "dvd", "usb", "wifi", "wi-fi", "bluetooth", "ok", "ai",
                             "cctv", "pd", "vr"})
_APP_CLOSE_RE = re.compile(r"꺼|끄|닫아|종료|그만")
_LATIN_SITE_RE = re.compile(r"(" + _LATIN_SITES + r")(?![A-Za-z0-9])", re.IGNORECASE)
_DOMAIN_RE = re.compile(_DOMAIN, re.IGNORECASE)
_URL_RE = re.compile(r"https?://\S+|www\.\S+", re.IGNORECASE)
# 이름 없이 "앱·프로그램"만 닫거나 다시 켜라는 말("앱 좀 닫아줘", "프로그램 재시작해주세요")은 이 마스코트 앱 자신이다(학습 데이터
# mascot 호출) — 특정 앱 이름이 없을 때만 self 묶음을 더한다.
_BARE_APP_RE = re.compile(r"(?<![가-힣A-Za-z0-9])(앱|어플|프로그램)" + _OBJ + r"(닫아|종료|꺼|끄|재시작|다시\s?시작)")
_NAMED_APP_RE = re.compile(_APP_NAMES.replace("(앱|어플|프로그램|", "("), re.IGNORECASE)

# 요청 표지 — "~해 줘·주세요·줄래·부탁·줄 수 있을까" 또는 명령형 끝맺음("타이머 꺼", "알람 맞춰놔", "타이머 취소", "다음 트랙 좀").
# 붙여 써도 잡힌다("타이머30초맞춰줘"). "~해 줘서(고마워)"·"~해 줘야" 는 요청이 아니다.
# "미안해·사랑해"처럼 "해"로 끝나는 마음 표현, "~였나 봐·그런가 봐"(짐작), "부탁하면·부탁해?"(질문)는 표지가 아니다.
_FEELING_HAE = ("미안", "사랑", "좋아", "싫어", "행복", "피곤", "심심", "궁금", "대단", "걱정", "불안", "답답", "우울", "신기", "이상",
                "속상", "서운", "섭섭", "귀찮", "감사", "죄송", "든든", "편안", "다행", "뿌듯", "어색", "부러워")
_REQUEST_RE = re.compile(
    r"(줘(?![서야])|주세요|줄래|주라|줘요|주실래|주시겠|주실\s?수|부탁(해|해요|드려요|드립니다|합니다|이야)?(?![가-힣?])|"
    r"줄\s?수\s?(있|없)(?!\s?는\s?(거|건|지)))"
    r"|(" + "".join(f"(?<!{w})" for w in _FEELING_HAE) + r"해|켜|꺼|열어|닫아|맞춰|줄여|올려|낮춰|높여|키워|내려|틀어|멈춰|깨워|"
    r"알려|적어|저장해|돌려|띄워|바꿔|넘겨|놔|둬|(?<![나가\s])봐|(?<![나가])\s봐|취소|해제|추가|재생)[\s.!~]*$"
    r"|(?<=[어아해여워려춰켜꺼겨])\s?볼래"
    r"|(좀|쫌)[\s.!~]*$")
# 요청 표지 없이도 요청인 명사형 꼴 — "타이머 10초"·"5분 타이머"·"볼륨 40으로"·"다음 곡"·"타이머 취소"(질문이 아니면)
_NOUN_REQUEST_RE = re.compile(
    r"(타이머\s?" + _DURATIONS + r"|" + _DURATIONS + r"\s?타이머)(\s?(하나|또|더|다시|만|좀|새로))*[\s.!~]*$"
    r"|(볼륨|음량|소리|밝기)\s?(을|를|은|는|좀)?\s?\d{1,3}\s?(%|퍼센트|프로)?\s?(으로|로|까지|에)?[\s.!~]*$"
    r"|(다음|이전|지난)\s?(곡|트랙|노래)\s?(으로|로)?(\s?(좀|가자|가))?[\s.!~]*$"
    r"|(타이머|알람|리마인더|포모도로)\s?(다|전부|모두)?\s?(취소|해제|정지|삭제|끄기|그만)[\s.!~]*$")
# 요청이 아닌 것 — 방법·가능 여부 질문(자비스 지시문과 같은 기준), 이미 한 일을 확인하는 과거형 질문.
_NOT_REQUEST_RE = re.compile(r"어떻게|어떡해|방법|가능해|가능할까|"
                             r"(었|았|였|했|췄|켰|껐|줬|웠|됐)(어|니|나|냐|지|어요|나요)?\s?\?\s*$")
# 가능 여부 질문 — 받침 ㄹ 꼴 + "수 있/없"("맞출 수 있어?", "줄일 수 있어?"). "~해 줄 수 있을까"는 부탁이라 뺀다.
_ABILITY_RE = re.compile(r"([가-힣])\s?수\s?(가\s?)?(있|없)")
# 따옴표로 감싼 말 — 인용("'깨워줘'라고 하면")이나 적을 내용("'우유 사기' 메모해줘")이라 요청 표지·대상 낱말로 보지 않는다.
# 글자 두 개짜리 자리표로 바꿔 "내용 + 기억해 줘" 같은 꼴의 앞말은 남긴다.
_QUOTED_RE = re.compile(r"'[^'\n]*'|\"[^\"\n]*\"|‘[^’\n]*’|“[^”\n]*”|「[^」\n]*」")


def _unquote(text) -> str:
    """따옴표 안을 자리표(□□)로 바꾼 발화."""
    return _QUOTED_RE.sub("□□", str(text or "")).strip()


def _ability_question(s: str) -> bool:
    """"(동사)ㄹ 수 있어/없어" 꼴이 있는가 — "줄 수"(해 줄 수 있어 = 부탁)는 빼고, 받침이 ㄹ인 글자 뒤만 본다."""
    for m in _ABILITY_RE.finditer(s):
        ch = m.group(1)
        if ch == "줄":
            continue
        code = ord(ch) - 0xAC00
        if 0 <= code < 11172 and code % 28 == 8:      # 종성 ㄹ
            return True
    return False


def _is_request(s: str) -> bool:
    """요청 표지(또는 명사형 요청 꼴)가 있고 방법·가능 여부·과거 확인 질문이 아닌가."""
    if not s or _NOT_REQUEST_RE.search(s) or _ability_question(s):
        return False
    return bool(_REQUEST_RE.search(s) or _NOUN_REQUEST_RE.search(s))


def _latin_app(s: str) -> bool:
    """영문 앱 이름 + 앱 동작 동사가 있는가(집안 기기·PC·통신 이름, 사이트 이름·주소는 아니다)."""
    for m in _LATIN_APP_RE.finditer(_URL_RE.sub(" ", s)):
        name = m.group(1).strip()
        if name.lower() in _NOT_LATIN_APPS or _LATIN_SITE_RE.match(name) or _DOMAIN_RE.search(name):
            continue
        return True
    return False


def _groups(text) -> Tuple[_Group, ...]:
    """요청 발화가 가리키는 대상 묶음들(정의 순서) — 요청이 아니면 빈 튜플. 따옴표 안은 보지 않는다."""
    return _groups_of(str(text or ""))


@lru_cache(maxsize=1024)
def _groups_of(text: str) -> Tuple[_Group, ...]:
    """_groups의 본체 — 같은 발화를 한 턴(가드·기록 정리)에서 여러 번 보므로 발화 글자로 기억한다."""
    s = _unquote(text)
    if not _is_request(s):
        return ()
    found = [g for g in _GROUPS if g.pattern.search(s)]
    if _BY_GROUP["app"] not in found and _latin_app(s):
        found.append(_BY_GROUP["app"])
    if (_BY_GROUP["self"] not in found and _BARE_APP_RE.search(s) and not _NAMED_APP_RE.search(s)
            and not _latin_app(s)):
        found.append(_BY_GROUP["self"])
    if not found and _MEMORY_WEAK_RE.search(s):
        found.append(_BY_GROUP["memory"])
    return tuple(found)


# 대상 없는 재시도 말 — "다시 해 줘", "설정에서 허용했어. 다시 해 줘", "한 번 더", "재시도"(G41). 대상은 뷰에서 가장 최근의 대상 있는
# 사용자 요청에서 잇는다(effective_request — 재시도 말이 이어지면 그 앞으로 거슬러 가고, 대상 없는 다른 말이 끼면 끊는다).
# 재시도 말은 동작을 다시 시키는 꼴만이다(G43): "다시 해 줘/해줘", "한 번 더 해 줘", "재시도해 줘", "다시 시도해 줘", "다시 해 봐".
# 말·소리를 되풀이하라는 말("한 번 더 말해줘", "다시 한 번만 말해줘", "노래 한 번 더 불러줘")과 1인칭("다시 해 볼게")은 아니다 — 앞
# 요청(타이머)을 이어 받아 무장하면 "맞춰 뒀다고 했어요"를 완료 주장으로 보고 강제 재시도로 타이머를 또 맞췄다(리뷰 재확인).
_RETRY_RE = re.compile(r"(다시|한\s?번\s?더)\s?(한\s?번\s?(만|더)?\s?)?(해|시도해)\s?(줘|줄래|주세요|주라|봐|보세요|볼래)(?![가-힣])"
                       r"|재시도(해)?\s?(줘|줄래|주세요|주라|부탁)|(다시|한\s?번\s?더)\s?부탁")
_SPEECH_RE = re.compile(r"말해|말씀|얘기|이야기|설명|들려|읽어|불러|알려|보여")
_SELF_TRY_RE = re.compile(r"해\s?볼게|해\s?보겠|해\s?봐야|할게|해야겠")


def bare_retry(text) -> bool:
    """대상 묶음 없이 동작을 다시 시키는 말인가(말·소리 되풀이·1인칭 꼴은 아니다)."""
    s = _unquote(text)
    return (bool(_RETRY_RE.search(s)) and not _SPEECH_RE.search(s) and not _SELF_TRY_RE.search(s)
            and not _groups(text))


# 말 되풀이 요청(G50) — 앞서 한 말을 다시 듣거나("한 번 더 말해줘"·"다시 얘기해 줄래"·"뭐라고?"·"못 들었어") 한 일을 되묻는 말("방금 뭐
# 했어?"). G43에서 상속하지 않은 말·소리 되풀이와 같은 갈래다. 턴 루프는 이 턴의 클라 행동 도구 호출을 실행하지 않는다 — 앞 턴에 타이머를
# 맞춘 뒤 "한 번 더 말해줘"에 모델이 set_timer를 또 불렀다(실서버 3/21). 대상 묶음이 있는 요청("내일 아침 7시에 다시 알려줘")은 아니다.
# "뭐라고"는 되묻는 꼴만("뭐라고?"·"뭐라고 했어") — "메모 뭐라고 적었지"·"뭐라고 나오는지 봐줘"는 조회다. "안 들려"는 소리 크기 문제라
# 넣지 않는다(데이터 "안 들려, 되돌려" → set_volume).
_SPEECH_REPEAT_RE = re.compile(
    r"(다시|한\s?번\s?(만\s?)?더?|또)\s?(한\s?번\s?(만\s?)?더?\s?)?(말해|말씀|얘기|이야기|설명|들려|읽어|불러|알려)"
    r"|뭐라(고|구)\s?(했|하셨|한\s?거|요|[?？]|$)|(방금|아까|지금)\s?(뭐|뭘|무엇을|무슨\s?일을?)\s?(했|한)|못\s?들었")


def speech_repeat(text) -> bool:
    """앞서 한 말을 다시 해 달라거나 한 일을 되묻는 말인가(G50) — 대상 묶음이 있는 요청, 같은 발화에 말·소리 동사가 아닌 행동 명령이
    있는 말("못 들었어, 다시 틀어줘" — 틀어, G51)은 아니다. 횟수 말은 "한 번만 더"·"다시 한 번만 더" 순서도 본다(G51)."""
    return (bool(_SPEECH_REPEAT_RE.search(_unquote(text))) and not _groups(text)
            and not _ACTION_RE.search(_plain(text)))


def _history_item(item) -> Tuple[str, bool]:
    """history 한 칸 → (사용자 발화, 그 왕복에 성공한 행동 도구가 있었나). 글자만 주면 성공 여부는 모른다(False)."""
    if isinstance(item, (tuple, list)):
        return str(item[0] if item else ""), bool(len(item) > 1 and item[1])
    return str(item or ""), False


def inherited_request(text, history=()) -> Tuple[str, bool]:
    """(대상 판정에 쓸 요청, 이은 요청의 기록에 성공한 행동 호출이 있었나) — 대상 없는 재시도 말이면 history(뷰의 앞 사용자 발화,
    최근 것부터 — 글자 또는 (글자, 성공)) 중 가장 최근의 대상 있는 요청을 잇는다. 재시도 말이 이어지면 그 앞으로 거슬러 가고(그 사이
    성공도 센다), 대상 없는 다른 말이 끼면 끊는다. 재시도 말이 아니면 (그대로, False)."""
    text = str(text or "")
    if not bare_retry(text):
        return text, False
    succeeded = False
    for item in history or ():
        prev, ok = _history_item(item)
        succeeded = succeeded or ok
        if bare_retry(prev):
            continue
        return (prev, succeeded) if _groups(prev) else (text, False)
    return text, False


def effective_request(text, history=()) -> str:
    """대상 판정에 쓸 요청(inherited_request의 앞 칸)."""
    return inherited_request(text, history)[0]


# 앞서 한 일을 되풀이 말하는 문장 — "맞춰 뒀다고 했어요", "해 뒀다니까요", "켰잖아요"(G43). 성공한 일을 다시 해 달라는 말에 이렇게 답하면
# 새 완료 주장이 아니다(DoneGuard가 그 문장을 빼고 본다).
_RESTATED_RE = re.compile(r"다고\s?(했|말했|말씀|그랬)|다니까|다구요|다고요|댔잖|(았|었|였|했|췄|켰|껐|뒀|놨|웠|렸)잖아")


def strip_restated(text) -> str:
    """답에서 앞서 한 일을 되풀이 말하는 문장을 뺀 글."""
    return " ".join(x.strip() for x in _SENTENCE_RE.findall(str(text or ""))
                    if x.strip() and not _RESTATED_RE.search(x))


def request_categories(text) -> FrozenSet[str]:
    """사용자 발화가 도구로 할 일을 해 달라는 요청이면 그 카테고리 집합, 아니면 빈 집합(방법·가능 여부·과거 확인 질문은 요청이 아니다)."""
    return frozenset(g.category for g in _groups(text))


# 묶음의 동사를 보는 범위 — 묶음 낱말이 나온 곳의 앞뒤로, 다른 묶음 낱말이 나오는 곳까지(한 말에 여러 요청 — "3분 타이머 맞추고
# 와이파이 꺼줘"의 "꺼"는 와이파이 쪽이다). 묶음 낱말 앞의 동사도 본다("창 다 닫고 바탕화면 보여줘"의 "닫", 리뷰 재확인). 같은 묶음의
# 여러 절("타이머 취소하고 다시 맞춰줘")은 함께 본다.
def _verb_scope(g: _Group, s: str, groups) -> str:
    """묶음 g의 동사를 볼 글. g의 낱말이 발화에 없으면(영문 앱 이름·약한 기억 꼴로 붙은 묶음) 발화 전체."""
    mine = [m.span() for m in g.pattern.finditer(s)]
    if not mine:
        return s
    others = [m.span() for o in groups if o is not g for m in o.pattern.finditer(s)]
    spans = []
    for start, end in mine:
        left = max((e for _s, e in others if e <= start), default=0)
        right = min((b for b, _e in others if b >= end), default=len(s))
        spans.append(s[left:right])
    return " ".join(spans)


def _group_targets(g: _Group, s: str, groups=()) -> FrozenSet[str]:
    """묶음 하나의 대상 도구 — 반대 동작이 있는 묶음은 그 범위의 동사 쪽 도구만(_SPLITS·_verb_scope)."""
    split = _SPLIT_RES.get(g.name)
    if split is None:
        return g.tools
    neg_re, neg_tools, pos_re, pos_tools, both_re = split
    s = _verb_scope(g, s, groups)
    if both_re is not None and both_re.search(s):
        return g.tools
    if not neg_re.search(s):
        return pos_tools
    if pos_re is None or not pos_re.search(s):
        return neg_tools
    return g.tools


def target_tools(text) -> FrozenSet[str]:
    """요청이 가리키는 대상 도구 집합(묶음 S13) — 강제 재시도가 불러도 되는 도구. 같은 묶음 안의 반대 동작은 빼고(리뷰 S13 — 켜기에
    끄기 도구, 취소에 실행 도구), 요청이 아니거나 대상을 모르면 빈 집합."""
    return _targets_of(str(text or ""))


@lru_cache(maxsize=1024)
def _targets_of(text: str) -> FrozenSet[str]:
    """target_tools의 본체(발화 글자로 기억한다)."""
    s = _unquote(text)
    groups = _groups(text)
    out = set()
    for g in groups:
        out |= _group_targets(g, s, groups)
    return frozenset(out)


def target_label(text) -> str:
    """기기 거절 문구에 넣을 대상 말("다크 모드 전환은") — 첫 대상 묶음 기준, 앱은 끄는 요청이면 "앱 종료는". 모르면 빈 문자열."""
    groups = _groups(text)
    if not groups:
        return ""
    g = groups[0]
    if g.name == "app" and _APP_CLOSE_RE.search(str(text or "")):
        return "앱 종료는"
    return g.label


# 묶음의 트리거 낱말(G41) — 동사 없이 그 묶음을 가리키는 이름씨. 대상 표의 역방향으로 도구의 트리거를 만든다(set_volume ← 볼륨·음소거
# 묶음의 소리·볼륨·음량·음소거…). 기기 막힘 턴에서 모델이 부른 클라 도구가 요청과 이어지는지 본다 — 트리거가 하나라도 있으면 실행한다
# (대상 판정이 놓친 복합 요청의 기기 안 부분), 하나도 없으면 막는다("다크 모드 켜줘"의 set_mute, "화면 꺼줘"의 set_brightness).
_TRIGGERS = {
    "timer": r"타이머|포모도로|뽀모도로|알람|리마인더|깨워|카운트|" + _DURATION,
    "notify": r"알림",
    "power": r"컴퓨터|PC|피씨|노트북|전원|재부팅|절전|로그\s?아웃|종료\s?예약|예약\s?종료|시스템\s?종료",
    "volume": r"소리|볼륨|음량|사운드",
    "mute": r"음소거|무음",
    "mic": r"마이크",
    "audio_output": r"출력\s?장치|스피커|헤드셋|이어폰|헤드폰",
    "dark_mode": r"다크|라이트\s?모드|테마",
    "night_light": r"야간|나이트\s?라이트|블루\s?라이트",
    "wallpaper": r"배경|월페이퍼",
    "settings": r"설정",
    "brightness": r"밝기|어둡게|밝게|어두워|밝아",
    "display_off": r"모니터|디스플레이",
    "media": r"음악|노래|곡|영상|트랙|플레이리스트|재생|일시\s?정지",
    "camera": r"카메라",
    "app": _APP_NAMES,
    "shell": r"(?<![A-Za-z])cmd|명령|파워\s?셸|powershell|커맨드",
    "window": r"창|탭|최소화|최대화|분할",
    "file": r"폴더|파일|문서|사진|다운로드|휴지통|압축|" + _FILENAME,
    "site": r"유튜브|넷플릭스|사이트|홈페이지|페이지|네이버|구글|링크|주소|" + _LATIN_SITES,
    "url": r"https?://|별칭",
    "search": r"검색",
    "notes": r"메모|할\s?일|투두",
    "clipboard": r"클립보드",
    "screen": r"캡처|캡쳐|스크린\s?샷",
    "network": r"와이파이|블루투스|인터넷|네트워크|핑",
    "input": r"입력|타이핑|타자|단축키",
    "memory": r"기억|잊어",
    "self": r"마스코트|생각\s?모드|관찰\s?모드|로그\s?창",
    "routine": r"루틴",
}


@lru_cache(maxsize=256)
def _trigger_re(name: str):
    """도구 이름 → 그 도구가 든 묶음들의 트리거 낱말 정규식(없으면 None)."""
    pats = [_TRIGGERS[g.name] for g in _GROUPS if name in g.tools and g.name in _TRIGGERS]
    return re.compile("|".join(f"(?:{p})" for p in pats), re.IGNORECASE) if pats else None


def tool_triggered(name, text) -> bool:
    """도구 name의 트리거 낱말이 발화에 있는가(따옴표 안은 보지 않는다)."""
    rx = _trigger_re(str(name or ""))
    return bool(rx and rx.search(_unquote(text)))


# 조회 요청 — 목록·상태·값·내용을 묻는 꼴(행동 동사가 없을 때만). 도구 뒤 2차 검사(행동 요청만)와 강제 재시도 수용이 본다. 판정 전에
# 따옴표 안·파일 이름("설정.json")은 지우고, "열어서 읽어 줘"·"찾아서 알려 줘"의 앞 동작은 읽기의 일부로 본다.
_QUERY_RE = re.compile(r"보여|목록|리스트|뭐|무슨|몇|얼마|남았|남은|상태|확인|검색|찾아|있어\s?\?|있나|있니|있는지|있어요\s?\?|"
                       r"어때|알려\s?(줘|주세요|줄래|줄\s?수)|읽어|요약|내용|정보|속성|봐\s?(줘|줄래|주세요)|실행\s?중|"
                       r"캡처|캡쳐|스크린\s?샷|화면\s?(을|좀)?\s?봐|핑")
_ACTION_RE = re.compile(r"맞춰|켜(?!져)|꺼(?!져)|끄|열어|닫아|줄여|올려|낮춰|높여|키워|내려|틀어|멈춰|깨워|적어|저장|돌려|띄워|"
                        r"바꿔|넘겨|취소|해제|추가|삭제|지워|만들|설정|재\s?줘|세\s?줘|세어|실행(?!\s?중)|종료|정리|옮겨|복사|"
                        r"압축|메모해|기억해|잊어|입력|눌러|이동|보내|넣어|재생|"
                        + _DURATIONS + r"\s?(뒤|후|있다가)|" + _CLOCK + r"\s?(에도?|까지)")
_READ_THROUGH_RE = re.compile(r"(열어|찾아|캡처해|캡쳐해)서[^.!?\n]{0,15}?(읽어|요약|정리|알려|봐|보여|무슨|뭐|확인|내용)")
_FILENAME_RE = re.compile(_FILENAME, re.IGNORECASE)


def _plain(text) -> str:
    """조회·행동 판정용 발화 — 따옴표 안·파일 이름을 지우고 읽기 앞 동작("열어서 읽어")을 뺀다."""
    return _READ_THROUGH_RE.sub(" 읽어 ", _FILENAME_RE.sub("□□", _unquote(text)))


def query_request(text) -> bool:
    """목록·상태·값·내용을 묻는 조회 꼴인가(행동 동사가 함께 있으면 행동이다)."""
    s = _plain(text)
    return bool(s and _QUERY_RE.search(s) and not _ACTION_RE.search(s))


def action_request(text) -> bool:
    """도구로 무언가를 바꾸라는 행동 요청인가 — 요청이고 조회 꼴이 아니다."""
    return bool(request_categories(text)) and not query_request(text)


# 먼저 찾아보거나 확인해야 하는 행동 — "확인하고 맞춰줘"처럼 조회를 먼저 시키거나, 취소·삭제·이동·종료처럼 있는 것을 골라야 하는
# 요청. 강제 재시도에 조회 도구만 와도 받는다(그 뒤 루프가 행동 도구를 부른다 — 학습 데이터의 list_timers → cancel_timer 꼴).
_LOOKUP_FIRST_RE = re.compile(r"확인|보고|봐|찾아|목록|검색|조회|읽어|요약|내용|정보|알려|있으면|취소|해제|꺼|끄|지워|삭제|닫아|"
                              r"종료|옮겨|이동|정리|완료|걸려\s?있|켜져\s?있|점유율|다시|없애|빼|그만")


def lookup_first(text) -> bool:
    """조회 도구부터 부르는 것이 자연스러운 요청인가(조회를 먼저 시켰거나, 있는 항목을 골라야 하는 행동)."""
    return bool(_LOOKUP_FIRST_RE.search(_plain(text)))


# 조회 전용 도구 — 이름 꼴(list_*·get_* 등)과 몇 개의 읽기 도구. 행동 요청에 이것만 왔으면 행동은 일어나지 않았다.
_QUERY_TOOL_PREFIXES = ("get_", "list_", "read_", "is_", "find_", "search_", "recent_", "view_")
_QUERY_TOOLS = frozenset({"ping", "web_search", "read_webpage", "mascot_status", "capture_screen"})


def is_query_tool(name) -> bool:
    """읽기만 하는 도구인가(list_*·get_*·read_* 등)."""
    n = str(name or "")
    return n.startswith(_QUERY_TOOL_PREFIXES) or n in _QUERY_TOOLS


# web_search로 확인할 정보 질문(날씨·시세·뉴스 등) — 방법·가능 여부·과거 확인 질문("뉴스 봤어?")은 아니다.
_INFO_RE = re.compile(r"날씨|기온|비\s?와|비\s?올|미세\s?먼지|환율|주가|시세|가격|뉴스|코스피|비트코인|금값|경기\s?결과|몇\s?도")
_PAST_QUESTION_RE = re.compile(r"(었|았|였|했|봤|갔|왔|췄|켰|껐)(어|니|나|냐|지|어요|나요)?\s?\?\s*$")
# 묻는 꼴 — 물음표, 또는 "어때·얼마야·알려줘·있어" 같은 끝맺음("날씨 좋다"는 묻는 말이 아니다).
_ASK_RE = re.compile(r"\?|(어때|얼마|알려|있어|뭐야|뭐니|돼|와|올까|일까|야|니|나요|까|줘|주세요|줄래)[\s.!~]*$")
_INFO_NOT_RE = re.compile(r"어떻게|어떡해|방법|(할|맞출|켤|끌|열|쓸|볼|줄)\s?수\s?(있|없)|가능해|"
                          r"(었|았|였|했|췄|켰|껐)(어|니|나|냐|지)?\s?\?\s*$")


def info_question(text) -> bool:
    """사용자 발화가 web_search로 확인할 최신 정보를 묻는가(날씨·시세·뉴스 등)."""
    s = str(text or "").strip()
    return bool(s and _INFO_RE.search(s) and _ASK_RE.search(s) and not _INFO_NOT_RE.search(s)
                and not _PAST_QUESTION_RE.search(s))


# ── 답 문장 ───────────────────────────────────────────────────────────────────
# 답의 주장은 묻는 문장을 빼고 본다 — "다른 데 저장했어?"·"타이머 맞췄던 거 맞죠?"는 사용자에게 묻는 말이다.
_SENTENCE_RE = re.compile(r"[^.!?~…\n]*[.!?~…\n]*")


_WONDER_RE = re.compile(r"(나|까|가|지)\s*(\.{2,}|…)+\s*$")


def _assertions(text) -> str:
    """답에서 묻는 문장(물음표, "맞춰놨나…" 같은 혼잣말 물음)을 뺀 글."""
    return " ".join(part for part in _SENTENCE_RE.findall(str(text or ""))
                    if part.strip() and "?" not in part and not _WONDER_RE.search(part))


# ── 완료 주장 ─────────────────────────────────────────────────────────────────
# 행동 완료 — 행동 동사의 과거형("켰어요"), 보조 동사 완료형("맞춰 놨어요·뒀어요·드렸어요·켜 줬어요·꺼 버렸어요"), 결과형("켜졌어요·
# 실행됐어요"), 진행·시작("돌아가요·시작이야"), "설정 완료!", "이제 60%예요". 상태 주장("이미 ~ 있어요·켜져 있어요·볼륨 30%예요")은
# 따로 둔다 — 도구 없이 낸 첫 답에서는 확인 안 된 주장이지만, 조회 도구로 확인한 뒤의 마무리 답에서는 참일 수 있다.
_PAST = ("맞췄", "켰", "껐", "열었", "닫았", "줄였", "올렸", "낮췄", "높였", "바꿨", "틀었", "멈췄", "적었", "걸었", "만들었",
         "지웠", "옮겼", "넘겼", "풀었", "돌렸", "띄웠", "끝냈", "설정했", "세팅했", "예약했", "정지했", "재생했", "메모했", "저장했",
         "추가했", "등록했", "실행했", "조절했", "시작했", "취소했", "복사했", "음소거했", "해제했", "정리했", "변경했", "전환했",
         "적용했", "처리했",
         # 묶음 S13(재검토 놓친 꼴)
         "종료했", "조정했", "완료했", "넣었", "남겼", "보냈", "키웠", "내렸", "붙였", "비웠", "압축했", "이동했", "삭제했", "입력했",
         "눌렀", "고정했", "배치했", "복구했", "가져왔", "올라왔",
         # 리뷰 S13(빠진 어간)
         "접속했", r"열어\s?봤")
_PERFECT_STEMS = ("맞춰", "켜", "꺼", "열어", "닫아", "줄여", "올려", "낮춰", "높여", "바꿔", "틀어", "적어", "걸어", "만들어",
                  "설정해", "세팅해", "예약해", "메모해", "저장해", "추가해", "등록해", "조절해", "변경해", "적용해",
                  # 묶음 S13
                  "돌려", "넣어", "해", "실행해", "띄워", "남겨", "옮겨", "내려", "붙여", "키워", "정리해", "넘겨", "보내", "눌러",
                  "지워", "고정해", "배치해", "해제해", "복사해", "취소해",
                  # 리뷰 S13(빠진 어간 — "써 뒀어"·"풀어놨어")
                  "써", "풀어")
# 어간 앞은 낱말 경계 — "지켜 드릴게요"의 "켜"·"추천해 드릴게요"의 "해"를 행동 동사로 잡지 않는다(묶음 S12 검토).
_START = r"(?<![가-힣])"
# 바로 앞이 "못 ·안 "이면(못 맞췄어요·안 켜졌어요·안 지웠어) 완료가 아니다.
_NOT_NEG = r"(?<!못\s)(?<!안\s)"
# 결과형("~됐어요") 어간 — "취소됐어요"는 도구 결과에서 확인 창이 닫혀 취소됐다는 실패 보고가 대부분이라 넣지 않는다.
_RESULT_STEMS = ("실행", "설정", "예약", "등록", "추가", "적용", "변경", "반영", "조정", "종료", "삭제", "생성", "전환", "입력",
                 "이동", "압축", "해제", "정리", "처리", "저장")
_ACTION_DONE_RE = re.compile(
    _START + _NOT_NEG + r"(" + "|".join(_PAST) + r")(어|습|다|죠|지|으|는|고)"
    r"|" + _START + _NOT_NEG + r"(" + "|".join(_PERFECT_STEMS) + r")\s?(놨|놓았|뒀|두었|드렸|줬|버렸)"
    # "스냅해두었어요·최소화해뒀어요·음소거해놨어"처럼 "~해 두었다" 꼴의 하다 동사(리뷰 S13)
    r"|" + _START + _NOT_NEG + r"[가-힣]{1,6}해\s?(놨|놓았|뒀|두었)"
    r"|" + _NOT_NEG + r"(켜졌|꺼졌|열렸|닫혔|맞춰졌|바뀌었|바꼈|넘어갔|정지됐|재생됐|만들어졌|지워졌|옮겨졌)"
    r"|" + _NOT_NEG + r"(" + "|".join(_RESULT_STEMS) + r"|로그아웃)(됐|되었|돼요|됩니다|돼\s?!)"
    r"|" + _START + r"돌아가(요|는\s?중|기\s?시작)|(카운트|타이머)\s?(시작|돌입)|들어갔|들어가요|들어갑니다"
    r"|시작(이야|이에요|이에용|합니다|입니다|됐|돼요|!)"
    r"|완료(했|됐|되었|한|예요|에요|이에요|야|입니다|다|요|[!~.]|\s*$)"
    r"|이제\s?\d{1,3}\s?(%|퍼센트|프로)")
_STATE_RE = re.compile(
    r"이미[^.!?\n]{0,24}(있어|있습|돼\s?있|되어\s?있|이에요|예요|했어|놨어|뒀어)"
    r"|(맞춰져|켜져|꺼져|열려|돌아가고|설정돼|설정되어|예약돼|예약되어|걸려|등록돼|등록되어|저장돼|저장되어)\s?있"
    r"|재생\s?중(이|인)"
    r"|(볼륨|밝기|음량|소리)\s?(은|는|이|가)?\s?(지금\s?)?\d{1,3}\s?(%|퍼센트|프로)\s?(야|예요|에요|입니다|이에요|이야|인걸)")


def claims_action_done(text) -> bool:
    """답이 요청한 행동을 했다고 말하는가(상태 보고·묻는 문장 제외) — 도구가 돈 뒤의 2차 검사가 쓴다."""
    return bool(_ACTION_DONE_RE.search(_assertions(text)))


def claims_done(text) -> bool:
    """답이 요청한 일을 이미 했다는(또는 이미 그렇게 돼 있다는) 주장인가 — 행동 동사의 완료형·결과형·상태형으로만 본다."""
    s = _assertions(text)
    return bool(_ACTION_DONE_RE.search(s) or _STATE_RE.search(s))


# ── 약속 ──────────────────────────────────────────────────────────────────────
# 도구 없이 "맞춰 둘게요·찾아볼게요·알려 드릴게요"로 끝난 답 — 하겠다고만 하고 실행은 없다(학습 데이터에 이 꼴로 끝나는 행이 있다는
# 데이터 분석 관찰, 묶음 S12). 행동 동사의 미래형만 본다("응원할게요"·"기다릴게요"는 아니다). 반말("둘게!")도 같다.
_PROMISE_STEMS = ("맞출", "켤", "끌", "열", "닫을", "줄일", "올릴", "낮출", "높일", "바꿀", "틀", "멈출", "적을", "걸", "만들",
                  "지울", "옮길", "돌릴", "띄울", "찾아볼", "알아볼", r"확인해\s?볼", r"검색해\s?볼", r"찾아\s?드릴", "설정할",
                  "세팅할", "예약할", "메모할", "저장할", "추가할", "등록할", "실행할", "조절할", "시작할", "취소할", "복사할",
                  "재생할", "정지할",
                  # 묶음 S13
                  "넣을", "남길", "보낼", "키울", "내릴", "넘길", "종료할", "입력할", "누를", "압축할", "이동할", "삭제할", "울릴")
_PROMISE_RE = re.compile(
    _START + r"(" + "|".join(_PROMISE_STEMS) + r")게"
    r"|" + _START + r"(" + "|".join(_PERFECT_STEMS) + r")\s?(둘|놓을|드릴|줄)\s?(게|테니)"
    r"|" + _START + r"(알려|알림|재|울려|깨워)\s?(드릴|줄)게|" + _START + r"세(고\s?있을|어\s?(드릴|줄))게"
    r"|(꺼질|종료될|재시작될|전환될|켜질|실행될|저장될|바뀔|울릴)\s?(거|겁니다|예정)|들어갈게")


# 사용자의 답을 기다리는 약속 — "시간 알려 주시면 맞춰 드릴게요"는 되묻기다(강제 재시도가 값을 지어내게 하면 안 된다).
_ASK_BACK_RE = re.compile(r"(알려|말해|말씀해|정해|골라)\s?주(시)?면|말씀하시면|말하면|정하시면|정하면")


# 대상 낱말 없는 막연한 약속·1인칭 미래(G50) — "다시 시도해 볼게요"·"해 보겠습니다"·"할게요". 어간 앞은 낱말 경계라 "확인해 볼게요"
# ("확인해 볼" — 약속 어간 표가 본다)·"말해 볼게요"·"응원할게요"는 아니다. DoneGuard가 이은 요청이 있는 턴에서만 허위 약속으로 본다
# (상속 없는 턴은 종전대로 — 오탐 0 유지).
_VAGUE_PROMISE_RE = re.compile(
    _START + r"(다시\s?)?(시도\s?해|해)\s?(볼게|보겠|드릴게|드리겠|줄게)"
    r"|" + _START + r"(다시\s?)?(시도\s?)?(할게|하겠)")


def vague_promise(text) -> bool:
    """답에 대상 낱말 없는 막연한 약속("다시 시도해 볼게요"·"해 보겠습니다")이 있는가(G50) — 묻는 문장은 뺀다."""
    return bool(_VAGUE_PROMISE_RE.search(_assertions(text)))


def claims_promise(text) -> bool:
    """답이 요청한 일을 하겠다는 약속(미래형)인가 — 도구 호출 없이 이것으로 끝나면 실행되지 않은 것이다. 같은 문장에서 약속 앞에
    "알려 주시면"처럼 사용자의 답을 기다리는 조건이 있으면 약속이 아니라 되묻기다."""
    for sentence in _SENTENCE_RE.findall(_assertions(text)):
        m = _PROMISE_RE.search(sentence)
        if m and not _ASK_BACK_RE.search(sentence[:m.start()]):
            return True
    return False


# ── 기억 ──────────────────────────────────────────────────────────────────────
# "기억해 둘게요·기억했어요·잊을게요" — 기억 요청(remember_fact·forget_fact)일 때만 완료·약속으로 본다(잡담의 "다 기억해 뒀어요"는 아니다).
_REMEMBER_RE = re.compile(_START + _NOT_NEG + r"(기억해\s?(둘|놓을|드릴|뒀|놨|두었|놓았)|기억했|기억할게|기억하고\s?있을게|"
                          r"잊어\s?(줄|드릴)게|잊을게|잊었|지웠|지워\s?(둘|뒀|놨|드릴|드렸)|저장해\s?(둘|뒀|놨|드릴|드렸))")


def claims_remembered(text) -> bool:
    """답이 기억(또는 잊기)을 했다·하겠다고 말하는가(묻는 문장 제외)."""
    return bool(_REMEMBER_RE.search(_assertions(text)))


# ── 실패·불확실 보고 ───────────────────────────────────────────────────────────
# 도구가 돈 뒤의 마무리 답이 실패·취소·불확실을 말하면 완료 주장으로 보지 않는다 — "실행이 시간 초과로 멈췄어", "확인 창에 답이 없어서
# 취소됐어", "켰는데 없다고 하네"(데이터 v2 올바른 교환의 실패 보고, 묶음 S13 측정).
_FAILURE_RE = re.compile(r"못|실패|안\s?(됐|돼|되|했|켜|꺼|와)|없|오류|에러|취소\s?(됐|되|눌러|하셔|하셨|했잖|했으니|해서)|"
                         r"시간\s?초과|타임\s?아웃|응답이?\s?없|문제|않았|않아|않네|않는|않을|않겠|모르겠|몰라|거절|막혔|막혀|"
                         r"권한|어려워|불가|하려다|하려고\s?했")


# 실패가 아닌 "없" — "문제없이 맞췄어요"·"걱정 없어요"(리뷰 S13)
_NOT_FAILURE_RE = re.compile(r"(문제|걱정|상관|부담|지장)\s?(이|가|은|는|도)?\s?없")
# 실패를 알린 답의 다른 문장 — 조건을 단 제안·안내("필요하시면 낮춰 드릴게요", "스위치 건드리면 꺼질 거예요")와 대신 한 일을 넘기는 말
# ("대신 설정 창은 열어뒀으니 눌러 주세요" — 블루투스 도구는 실패하면서 설정 창을 연다)은 완료 주장이 아니다(데이터 v2 올바른 교환).
# "~면"은 동사 어미의 조건 꼴만(하면·으면·되면·시면·려면·리면 등 — 라면·냉면·가면·화면 같은 이름씨는 아니다, 리뷰 재확인).
_OFFER_RE = re.compile(r"(하|으|되|시|려|주|리|르|지|기|나|보|오|우|다)면(?![가-힣])|(?<![가-힣])대신|(뒀|놨|놓았|두었)으니")


def reports_failure(text) -> bool:
    """답이 실패·취소·불확실을 말하는가("문제없이·걱정 없이"는 아니다)."""
    return bool(_FAILURE_RE.search(_NOT_FAILURE_RE.sub(" ", str(text or ""))))


# ── 글자로 쓴 툴콜 ─────────────────────────────────────────────────────────────
# 네이티브 tool_calls로도, 본문 폴백(JSON·Qwen XML 꼴 — jarvis/parse)으로도 읽지 못하고 본문에 글자로 남은 툴콜. 가드는 이것을
# 실행하지 않고 도구를 강제해 한 번 다시 부를 대상으로 본다(읽을 수 있는 꼴은 파서가 정상 호출로 실행한다).
_TEXT_TOOL_CALL_RE = re.compile(r"<tool_call|<function=")


def has_text_tool_call(text) -> bool:
    """본문에 툴콜을 글자로 썼는가."""
    return bool(_TEXT_TOOL_CALL_RE.search(str(text or "")))


# ── 능력 부정 ─────────────────────────────────────────────────────────────────
# "도구가 없어요"·"지원하지 않아요"와, 다른 기기·모드에서 쓰던 거절("이 기기에서는 … 수 없어요", "지금 모드에서는 … 수가 없어요",
# "PC에서 말씀하시면 돼요" — 학습 데이터 v2 안경 행의 마무리 답 꼴, 묶음 S13).
_UNABLE_RE = re.compile(
    r"(도구|기능|권한)(이|가|은|는|도)?\s?(없|안\s?돼|안\s?되|지원하지|지원되지|제한)"
    r"|지원하지\s?않|지원되지\s?않|지원\s?안\s?(돼|되|해)"
    r"|(검색|인터넷|웹|실시간)[^.!?\n]{0,20}(할\s?수\s?없|수\s?없어|수가\s?없|못\s?해|불가)"
    r"|(날씨|환율|뉴스|주가|시세)\s?정보를?\s?[^.!?\n]{0,12}수\s?없"
    r"|((이|지금|현재|이번)\s?기기|안경|글래스|지금\s?모드|여기)\s?(에서는|에선|에서|로는|론|로|으로는|서는|선|서)"
    r"[^.!?\n]{0,30}(못|수\s?없|수가\s?없|안\s?(돼|되)|어려워|불가)"
    r"|(PC|피씨|컴퓨터)\s?(에서|앞에서)\s?(다시\s?)?(말씀|말하|말해|부탁|하자|해\s?(드릴|줄)|요청|시켜)")


def claims_unable(text) -> bool:
    """답이 도구·기능이 없어서(지원하지 않아서, 이 기기에서는) 못 한다는 주장인가 — 지금 도구 목록과 어긋날 수 있는 과거 답을 가려낸다."""
    return bool(_UNABLE_RE.search(str(text or "")))


# 자비스 턴에서 "자비스 모드를 켜 주시면"은 틀린 거절이다 — 이미 자비스 모드다(학습 데이터의 일반 채팅 거절 꼴이 안경 턴에 새어 나온 것,
# 안경 재검토 g4). 기기가 대상 도구를 갖지 않으면 기기 거절 답으로 바로잡는다(done_guard.device_reply).
_JARVIS_MODE_RE = re.compile(r"자비스\s?모드\s?(를|을)?\s?(켜|활성화|켜\s?주)")


def asks_jarvis_mode(text) -> bool:
    """답이 자비스 모드를 켜 달라고 하는가."""
    return bool(_JARVIS_MODE_RE.search(str(text or "")))


# ── 판정 ──────────────────────────────────────────────────────────────────────
def is_false_done(user_text, reply_text, available_categories: Optional[Iterable[str]] = None) -> bool:
    """도구를 부르지 않고 끝난 답이 허위 완료로 보이는가 — 요청 발화이고(그 카테고리가 이번 턴에 쓸 수 있는 것이고) 답이 완료를
    주장하거나 하겠다고 약속한다(기억 요청이면 "기억해 둘게요"도). available_categories가 None이면 카테고리를 따지지 않는다
    (기록 정리 — 그 턴의 도구 목록을 모른다)."""
    cats = request_categories(user_text)
    if not cats:
        return False
    if available_categories is not None and not (cats & set(available_categories)):
        return False
    if claims_done(reply_text) or claims_promise(reply_text):
        return True
    return "memory" in cats and claims_remembered(reply_text)


def false_done_after_tools(user_text, reply_text, results) -> bool:
    """도구가 돈 뒤의 마무리 답이 허위 완료로 보이는가(묶음 S13 2차 검사) — 행동 요청인데 이번 턴에 성공한 행동 도구가 없고
    (조회만 했거나 실패) 답의 어느 문장이 실패·불확실을 말하지 않으면서 행동 완료(상태 보고 제외)나 약속을 말한다. 실패 낱말은 그 완료
    주장이 든 문장 안에서만 본다(리뷰 S13 — "맞춰놨어요! 이제 늦을 일 없어요"의 뒤 문장이 꼬리를 막지 않게). notify 성공은 요청 대상일
    때만 행동으로 센다(알림만 띄우고 "타이머 맞췄어요"는 허위 완료다). results: [(도구 이름, 성공 여부)]."""
    if not action_request(user_text):
        return False
    targets = target_tools(user_text)
    if any(ok and not is_query_tool(name) and (name != "notify" or "notify" in targets) for name, ok in results or ()):
        return False
    memory = "memory" in request_categories(user_text)
    sentences = [x for x in _SENTENCE_RE.findall(_assertions(reply_text)) if x.strip()]
    failed = any(reports_failure(x) for x in sentences)
    for sentence in sentences:
        if reports_failure(sentence) or (failed and _OFFER_RE.search(sentence)):
            continue
        if claims_action_done(sentence) or claims_promise(sentence) or (memory and claims_remembered(sentence)):
            return True
    return False
