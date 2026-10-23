# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/seed_shots.py
# 설명서 촬영 상태 만들기 — 스크래치 복사본(OpenMascotAI_Server/·scripts/docs/를 복사한 폴더)의 새 data/에 예시 데이터를 넣는다:
# 캐릭터(이름·컨셉·컨셉 재료)와 내 이름, 프로필 둘(첫째가 '사용 중'), 대화 셋(첫째가 '지금 대화' — 방금·어제·사흘 전), 기억 셋, 직접
# 남기는 기억, 자동 백업 하나, 목소리 켜기, 다른 기기에서 접속 허용, 대화 모델(Models/LLM에서 고를 수 있는 첫 폴더 — 없으면 고르지 않는다).
# 실제 사람·대화가 아니고, 글은 언어별이다(--lang — 영어 그림에 한국어 예시가 찍히지 않게). 기억·대화 제목·직접 남기는 기억은 촬영 도구
# (shoot_server.py)가 찍기 전에 바꿔 넣는 예시 그 글이라 가려도 그대로이고, 기억은 목록의 분류 차례로 넣어 글과 분류가 맞는다.
# 서버의 저장 함수를 그대로 쓴다 — 설정은 server_config._apply + db_service.save_command(관리 패널이 옛 config.json을 옮길 때와 같은
# 길), 프로필은 profile_service.save_profile, 대화는 start_new_conversation·insert_log·rename_session, 기억은 insert_fact·
# save_user_note, 백업은 auto_backup.daily_snapshot. 대화의 시각만 SQL로 고친다(저장 함수는 지금 시각을 쓴다 — 목록에 세 대화가 같은
# 시각으로 보인다).
# 문제 카드의 진단(PROBLEMS — 이름 → 그 실패에서 서버 기록에 남는 꼴의 줄)도 여기 둔다. run_manager.py --problem이 읽는다.
# 실제 데이터 막기: 이 파일이 든 폴더가 git 작업 트리(.git이 있다 — 실제 저장소)이거나 data/에 이미 데이터 파일이 있으면 아무것도
# 쓰지 않는다.
# conda ProjectLucia 환경에서, 관리 패널을 띄우기 전에, 복사본의 이 파일로 실행할 것(관리 패널과 같은 경로 꼴로 — 대화 모델 폴더 경로를
# 그대로 적고, 관리 패널은 그 글자로 폴더를 고른다):
#   python <복사본>/scripts/docs/seed_shots.py --lang ko
# EN: Example data for the manual's control-panel shots. Seeds a fresh data/ in a scratch copy (refuses a git work tree or a
#     used data folder) through the server's own save functions: character, two profiles, three conversations, three
#     memories, a note, one automatic backup, voice on, other devices allowed and the first usable model folder. Texts per
#     language; memories, conversation titles and the note equal the shooter's mask samples. PROBLEMS feeds
#     run_manager.py --problem.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import os
import sys
from datetime import datetime, timedelta

from shoot_server import MEMORY_SAMPLES, NOTE_SAMPLES, SESSION_SAMPLES, _utf8_stdout

HERE = os.path.dirname(os.path.abspath(__file__))
COPY_ROOT = os.path.dirname(os.path.dirname(HERE))           # 복사본 루트 — scripts/docs의 두 단계 위
SERVER_DIR = os.path.join(COPY_ROOT, "OpenMascotAI_Server")
TIME_FORMAT = "%Y-%m-%d %H:%M:%S"                              # 서버 DB의 시각 꼴(Core/db/sql._now_str)

# 문제 카드 장면의 진단 — 이름 → (서버 이름, 종료 코드, 그 실패에서 서버 기록에 남는 꼴의 줄). 줄은 지어낸 것이고(경로·주소 없음),
# run_manager.py --problem이 서버의 진단 규칙(Core/runtime/failure_diagnosis.diagnose)에 넘긴다 — 카드의 원인·할 일·바로 가기는 실제
# 규칙의 글이다(test_seed_shots가 이름대로 읽히는지 본다).
PROBLEMS = {
    "out_of_memory": ("LLM", 1, (
        "ggml_vulkan: Device memory allocation of size 4294967296 failed.",
        "ggml_vulkan: vk::Device::allocateMemory: ErrorOutOfDeviceMemory",
        "llama_model_load: error loading model: unable to allocate Vulkan0 buffer",
    )),
}

# 기억 셋의 분류 — 기억 목록의 차례(Core/memory/facts.FACT_CATEGORIES: 취향 → 관계 → 약속·일정)이고, 촬영 도구의 MEMORY_SAMPLES가
# 같은 차례다(test_seed_shots가 대조한다)
FACT_CATEGORIES = ("preference", "relationship", "plan")

# 예시 데이터(언어별). characters — 첫째가 지금 설정('사용 중'), 둘째는 프로필로만. material은 캐릭터 탭 기본 화면의 컨셉 재료 칸
# (character.js MATERIAL_BASIC — 값이 든 '▸ 더 자세히 적기'는 저절로 펼쳐지므로 그 안의 칸은 비운다). conversations — (몇 분 전,
# ((내 말, 캐릭터 말), …)), 제목은 SESSION_SAMPLES 차례(최근 것부터 — 첫째가 '지금 대화').
EXAMPLES = {
    "ko": {
        "user_name": "지수",
        "tts_language": "ko",
        "characters": (
            {"profile": "루시아", "name": "루시아",
             "concept": "당신은 밝고 다정한 안드로이드 소녀 루시아입니다. 지수님을 '지수님'이라고 부르고, 짧고 친근한 존댓말로 "
                        "대화합니다. 모르는 것은 아는 척하지 않고 솔직하게 말합니다.",
             "material": {"traits": "밝고 다정하다. 호기심이 많다", "speech": "짧고 친근한 존댓말",
                          "relation": "지수님의 비서이자 친구 — '지수님'이라고 부른다", "taboo": "모르는 것을 아는 척하지 않는다"}},
            {"profile": "하루", "name": "하루",
             "concept": "당신은 느긋한 고양이 하루입니다. 지수를 '지수'라고 부르고, 짧은 반말로 대답합니다. 낮잠과 햇볕을 좋아합니다.",
             "material": {"traits": "느긋하고 장난스럽다", "speech": "짧은 반말",
                          "relation": "지수의 오랜 친구 — '지수'라고 부른다", "taboo": "길게 설교하지 않는다"}},
        ),
        "conversations": (
            (5, (("이번 주말에 뭐 하면 좋을까?", "날씨가 맑다면 공원 산책은 어때요? 돌아오는 길에 카페에 들러도 좋고요."),
                 ("좋다, 토요일 오후에 가 볼게.", "좋아요! 토요일 오후로 기억해 둘게요."))),
            (24 * 60, (("저녁 뭐 먹지?", "어제는 면을 드셨으니 오늘은 따뜻한 국밥 어때요?"),
                       ("국밥 좋다. 고마워!", "맛있게 드세요!"))),
            (3 * 24 * 60, (("다음 달에 바다 보러 가려고.", "멋져요! 바다가 보이는 숙소로 알아볼까요?"),
                           ("응, 준비물도 같이 정리해 줘.", "선크림, 모자, 여벌 옷부터 챙기세요."))),
        ),
    },
    "en": {
        "user_name": "Jamie",
        "tts_language": "en",
        "characters": (
            {"profile": "Lucia", "name": "Lucia",
             "concept": "You are Lucia, a bright and kind android girl. You call the user 'Jamie' and talk in short, friendly "
                        "sentences. When you don't know something, you say so honestly.",
             "material": {"traits": "Bright, kind and curious", "speech": "Short and friendly",
                          "relation": "Jamie's assistant and friend - calls the user 'Jamie'",
                          "taboo": "Never pretend to know something you don't"}},
            {"profile": "Haru", "name": "Haru",
             "concept": "You are Haru, a laid-back cat. You call the user 'Jamie' and answer briefly and casually. You love naps "
                        "and sunshine.",
             "material": {"traits": "Laid-back and playful", "speech": "Short and casual",
                          "relation": "Jamie's old friend - calls the user 'Jamie'", "taboo": "No long lectures"}},
        ),
        "conversations": (
            (5, (("What should I do this weekend?", "If it's sunny, how about a walk in the park? You could stop by a café on "
                                                    "the way back."),
                 ("Sounds good, I'll go on Saturday afternoon.", "Great! I'll remember Saturday afternoon."))),
            (24 * 60, (("What should I have for dinner?", "You had noodles yesterday, so how about a warm soup tonight?"),
                       ("Soup sounds great. Thanks!", "Enjoy your meal!"))),
            (3 * 24 * 60, (("I want to go and see the sea next month.", "Lovely! Shall I look for a place with a sea view?"),
                           ("Yes, and help me with a packing list.", "Start with sunscreen, a hat and a change of clothes."))),
        ),
    },
}


def refuse_reason(root: str = COPY_ROOT) -> str | None:
    """여기에 예시 데이터를 넣으면 안 되는 까닭 — 괜찮으면 None. 실제 저장소(git 작업 트리 — .git이 있다)이거나 data/에 이미 데이터
    파일(lucia.db)이 있으면 거부한다(덮어쓰거나 섞지 않는다 — 새 복사본에서 다시)."""
    if os.path.exists(os.path.join(root, ".git")):
        return "git 작업 트리(실제 저장소)입니다 — OpenMascotAI_Server/와 scripts/docs/를 복사한 스크래치 폴더의 이 파일로 돌리세요"
    if os.path.exists(os.path.join(root, "OpenMascotAI_Server", "data", "lucia.db")):
        return "data/에 이미 데이터 파일(lucia.db)이 있습니다 — 새 복사본(빈 data/)에서 돌리세요"
    return None


def model_settings(server_dir: str = SERVER_DIR) -> dict:
    """Models/LLM에서 고를 수 있는 첫 모델 폴더의 설정 — 대화 모델 탭이 [설정 적용] 때 보내는 꼴(model_select.js collect — 빠른 생성은
    끄고 캐릭터 말투는 없음). 경로는 관리 패널의 모델 목록과 같은 꼴(서버 폴더/Models 아래 LLM)이라 탭이 그 폴더를 고른다. 고를 폴더가
    없으면 {}(대화 모델을 고르지 않은 채)."""
    from Core.LlamaCpp.autoselect import list_model_folders

    root = os.path.join(os.path.normpath(os.path.join(server_dir, "Models")), "LLM")
    for entry in list_model_folders(root):
        if entry.get("status") == "ok":
            return {"LOCATION": entry["folder"], "LOCATION_MODEL": entry["model_file"], "MMPROJ_PATH": entry["mmproj"] or "",
                    "MTP_PATH": entry["mtp"] or "", "MTP_ENABLED": False, "LORA_PATH": ""}
    return {}


def seed(lang: str) -> str:
    """예시 데이터를 넣고 한 줄 요약을 돌려준다. 서버 모듈은 여기서 복사본의 OpenMascotAI_Server에서 불러온다(작업 폴더도 그리로 —
    run_manager.py와 같다). 저장이 하나라도 실패하면 RuntimeError(반쯤 넣은 데이터로 찍지 않게 — 새 복사본에서 다시)."""
    os.chdir(SERVER_DIR)
    sys.path.insert(0, SERVER_DIR)
    import sqlite3

    import Core.runtime.server_config as server_config
    from Core.db import auto_backup
    from Core.db.sql import DatabaseManager
    from Core.manager import db_service, profile_service

    ex = EXAMPLES[lang]
    db = DatabaseManager()
    if not db.connect():                                       # 새 데이터 파일과 표를 만든다(처음 값)
        raise RuntimeError("데이터 파일을 만들지 못했다")
    db.close()
    server_config.reload()

    # 설정 — 둘째 캐릭터를 먼저 넣고 프로필로 남긴 뒤 첫째로(지금 설정 = 첫째 → 프로필 목록에서 '사용 중')
    common = {"USER_NAME": ex["user_name"], "TTS_MODE": 1, "TTS_LANGUAGE": ex["tts_language"],
              "MAIN_SERVER_HOST": "0.0.0.0", "AUDIO_SERVER_HOST": "0.0.0.0", **model_settings()}
    for character in reversed(ex["characters"]):
        data = server_config.snapshot()
        data.update(common)
        data.update({"CHARACTER_NAME": character["name"], "CHARACTER_CONCEPT": character["concept"],
                     "CHARACTER_PROFILE": dict(character["material"])})
        server_config._apply(data)
        if not db_service.save_command():
            raise RuntimeError("설정을 저장하지 못했다")
        result, _row = profile_service.save_profile(character["profile"], server_config.snapshot(), overwrite=True)
        if result not in ("created", "updated"):
            raise RuntimeError(f"프로필 {character['profile']}을(를) 저장하지 못했다 ({result})")

    # 대화 — 오래된 것부터 만든다(마지막에 만든 첫째가 지금 대화). 처음에는 데이터 파일이 만든 빈 대화를 그대로 쓴다
    now = datetime.now().replace(microsecond=0)
    stamps = []
    for title, (minutes_ago, pairs) in reversed(list(zip(SESSION_SAMPLES[lang], ex["conversations"]))):
        started = DatabaseManager().start_new_conversation()
        if not started:
            raise RuntimeError("새 대화를 만들지 못했다")
        sid = started["session_id"]
        end = now - timedelta(minutes=minutes_ago)
        first = end - timedelta(minutes=2 * len(pairs))
        for i, (user, assistant) in enumerate(pairs):
            said = (first + timedelta(minutes=2 * i + 1)).strftime(TIME_FORMAT)
            answered = (first + timedelta(minutes=2 * i + 2)).strftime(TIME_FORMAT)
            if DatabaseManager().insert_log(user, assistant, "neutral", user_time=said, assistant_time=answered,
                                            session_id=sid) is None:
                raise RuntimeError("대화를 기록하지 못했다")
        if not DatabaseManager().rename_session(sid, title):
            raise RuntimeError("대화 제목을 붙이지 못했다")
        stamps.append((first.strftime(TIME_FORMAT), end.strftime(TIME_FORMAT), sid))
    con = sqlite3.connect(os.path.abspath(server_config.DB_PATH))
    try:
        con.executemany("UPDATE sessions SET created_at = ?, updated_at = ? WHERE id = ?", stamps)
        con.commit()
    finally:
        con.close()

    # 기억 — 목록 차례대로, 그리고 직접 남기는 기억
    for category, content in zip(FACT_CATEGORIES, MEMORY_SAMPLES[lang]):
        if DatabaseManager().insert_fact(content, category) is None:
            raise RuntimeError("기억을 넣지 못했다")
    if not DatabaseManager().save_user_note(NOTE_SAMPLES[lang]):
        raise RuntimeError("직접 남기는 기억을 저장하지 못했다")

    backup = auto_backup.daily_snapshot()                      # 데이터 탭 '자동 백업'의 '가장 최근' 줄 — 예시 데이터를 다 넣은 뒤
    model = os.path.basename(common.get("LOCATION", "")) or "없음"
    return (f"[예시 데이터] {lang}: 캐릭터 {ex['characters'][0]['name']} · 프로필 {len(ex['characters'])}개 · 대화 {len(stamps)}개 · "
            f"기억 {len(FACT_CATEGORIES)}개 · 대화 모델 {model} · 자동 백업 {os.path.basename(backup) if backup else '없음'}")


def main() -> None:
    _utf8_stdout()
    parser = argparse.ArgumentParser(description="설명서 촬영용 예시 데이터 — 스크래치 복사본의 새 data/에만 넣는다")
    parser.add_argument("--lang", choices=sorted(EXAMPLES), required=True)
    args = parser.parse_args()
    problem = refuse_reason()
    if problem:
        raise SystemExit(f"[예시 데이터 거부] {problem}")
    print(seed(args.lang))


if __name__ == "__main__":
    main()
