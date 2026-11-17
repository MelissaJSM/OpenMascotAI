# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/common.py
# 데이터셋 파이프라인 공용 — 리포 상수·로컬 작업 폴더·parquet 입출력·백업·검증기.
# 프롬프트 상수와 도구 정의는 서버 모듈에서 import한다(복사본 드리프트 방지, 스펙 §4-2).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import json
import re
import shutil
from collections import Counter
from datetime import datetime
from pathlib import Path

import pandas as pd
from huggingface_hub import HfApi, hf_hub_download

import Core.jarvis as jarvis_tools
import Core.llm.prompts as llm_prompts
from Core.memory import facts as _memory
REPOS = {
    "lucia": "MelissaJ/ProjectLucia_Hera",
    "hiyori": "MelissaJ/SampleToHiyori",
}
PERSONAS = tuple(REPOS)
FILES = {
    "tools_train": "data/tools-train-00000-of-00001.parquet",
    "tools_eval": "data/tools-eval-00000-of-00001.parquet",
    "default_train": "data/train-00000-of-00001.parquet",
}
PERSONA_PLACEHOLDER = "{{PERSONA}}"
ROOT = Path(__file__).resolve().parent
WORK = ROOT / "work"
AUTHORED = ROOT / "authored"

JARVIS = llm_prompts.JARVIS_SYSTEM_ADDENDUM
WEB = llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM
WEB_TOOLS_JSON = json.dumps(jarvis_tools.build_web_tools(), ensure_ascii=False)

# ── HF 입출력 ───────────────────────────────────────────────────────────────────

def local_dir(persona: str) -> Path:
    return WORK / persona


def download(persona: str, *, force: bool = False) -> dict:
    """세 parquet을 work/<persona>/data/ 아래로 내려받고 최초 1회 backup/에 사본을 남긴다.

    로컬 파일이 이미 있으면 **내려받지 않는다**(force=False). 단계 A~D가 같은 파일을 제자리에서 고쳐 나가므로,
    hf_hub_download가 원격 원본으로 덮어써 앞 단계 결과를 지우는 일을 막는다. 처음부터 다시 하려면 force=True."""
    out = {}
    for key, rel in FILES.items():
        path = local_dir(persona) / rel
        if force or not path.exists():
            path = Path(hf_hub_download(REPOS[persona], rel, repo_type="dataset", local_dir=local_dir(persona)))
        backup = local_dir(persona) / "backup" / Path(rel).name
        if not backup.exists():
            backup.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(path, backup)
        out[key] = path
    return out


def load(persona: str, key: str) -> pd.DataFrame:
    return pd.read_parquet(local_dir(persona) / FILES[key])


def save(persona: str, key: str, df: pd.DataFrame) -> Path:
    path = local_dir(persona) / FILES[key]
    df.to_parquet(path, index=False)
    return path


def upload(persona: str, keys: list, message: str) -> str:
    api = HfApi()
    for k in keys:
        api.upload_file(path_or_fileobj=str(local_dir(persona) / FILES[k]), path_in_repo=FILES[k],
                        repo_id=REPOS[persona], repo_type="dataset", commit_message=message)
    return REPOS[persona]


# ── system 규칙(스펙 §5-1) ─────────────────────────────────────────────────────

def new_system(system: str) -> str:
    """`{{PERSONA}}`+JARVIS → +WEB, `{{PERSONA}}` 단독 → +WEB. 이미 WEB이면 그대로(멱등). 그 외는 오류."""
    if system.endswith(WEB):
        return system
    if system == PERSONA_PLACEHOLDER or system.endswith(JARVIS):
        return system + WEB
    raise ValueError(f"예상 밖의 system 접미: {system[-80:]!r}")


_USER_INFO_HEAD = "\n    ### [대화 하고있는 상대방 "
_USER_INFO_TAIL = "\n    \n\n"


def user_info_block(name: str) -> str:
    """서버 llm_prompts._user_info_block과 바이트 단위로 같은 인적 정보 블록(이름만, 성별·생년월일 없음).
    이름 보강 행(2026-09-08)이 `{{PERSONA}}` 바로 뒤에 붙인다 — 프로덕션이 페르소나 뒤에 붙이는 자리와 같다."""
    return f"{_USER_INFO_HEAD}{name}님에 대한 인적 정보]\n    - **성함(혹은 닉네임):** {name}{_USER_INFO_TAIL}"


def _strip_user_info(middle: str):
    """`{{PERSONA}}` 뒤 중간부에서 인적 정보 블록을 떼어낸다 — 블록이 없으면 그대로, 모양이 깨졌으면 None."""
    if not middle.startswith(_USER_INFO_HEAD):
        return middle
    end = middle.find(_USER_INFO_TAIL)
    if end < 0:
        return None
    block = middle[:end + len(_USER_INFO_TAIL)]
    head_end = block.find("님에 대한 인적 정보]")
    if head_end < 0:
        return None
    name = block[len(_USER_INFO_HEAD):head_end]
    return middle[len(block):] if block == user_info_block(name) else None


def system_is_valid(system: str) -> bool:
    """허용되는 system 모양 — `{{PERSONA}}` + [인적 정보 블록]? + ( WEB | [빈 줄+기억 블록]? + JARVIS+WEB ).
    기억 블록은 프로덕션 기억 주입 모양(2026-09-03 E 보강), 인적 정보 블록은 프로덕션 유저 프로필 모양(2026-09-08 이름 보강)."""
    if not system.startswith(PERSONA_PLACEHOLDER):
        return False
    rest = _strip_user_info(system[len(PERSONA_PLACEHOLDER):])
    if rest is None:
        return False
    if rest == WEB:
        return True
    if not rest.endswith(JARVIS + WEB):
        return False
    middle = rest[:-len(JARVIS + WEB)]
    return middle == "" or middle.startswith("\n\n" + _memory.MEMORY_BLOCK_HEADER + "\n- (")


# ── 홀드아웃(실측 배터리 발화) ────────────────────────────────────────────────────

_NAME_PREFIX = re.compile(r"^(루시아|히요리)\s*(야|아)?\s*[,，]?\s*")
_NOISE = re.compile(r"[\s\.\?!~…,ㅎㅋ]+")


def normalize_utterance(text: str) -> str:
    """첫 발화 비교용 정규화 — 페르소나 이름 호격·공백·문장부호·웃음 표기를 지운다.
    "루시아야, 오늘 서울 날씨 어때?" 와 "오늘 서울 날씨 어때" 가 같은 키가 된다."""
    t = text.split("[사용자 메시지]")[-1].strip()
    t = _NAME_PREFIX.sub("", t)
    return _NOISE.sub("", t).lower()


def holdout_utterances() -> list:
    """학습에서 제외해야 하는 실측 배터리 발화 — devtools/eval/prompts_web.py 4종."""
    from devtools.eval import prompts_web
    out = []
    for name in ("SEARCH_NEEDED", "NO_SEARCH", "JARVIS_TOOL_NEEDED", "JARVIS_NO_TOOL"):
        out.extend(getattr(prompts_web, name))
    return out


# ── 텍스트 검증기(스펙 §3-3·§5-2) ───────────────────────────────────────────────

_KANA = re.compile(r"[぀-ヿ]")
_HANJA = re.compile(r"[一-鿿]")
_COMMITTAL = re.compile(r"(래요|라고 해|이었|였어|대요|던데|\d+\s*(도|원|%|mg|℃|km|시간|분))")
_ADDRESSEE = ("당신", "사용자")
SAY_MIN, SAY_MAX = 5, 25


def check_say(line: str) -> list:
    """한마디 결함 목록(빈 리스트 = 통과). 길이·단정·가나/한자·호칭."""
    flags = []
    s = line.strip()
    if len(s) < SAY_MIN:
        flags.append("too_short")
    if len(s) > SAY_MAX:
        flags.append("too_long")
    if _COMMITTAL.search(s):
        flags.append("committal")
    if _KANA.search(s):
        flags.append("kana")
    if _HANJA.search(s):
        flags.append("hanja")
    if any(a in s for a in _ADDRESSEE):
        flags.append("addressee")
    return flags


def check_text(text: str) -> list:
    """최종 답변·질문용 — 가나/한자만 본다."""
    flags = []
    if _KANA.search(text):
        flags.append("kana")
    if _HANJA.search(text):
        flags.append("hanja")
    return flags


def duplicate_ratio(lines: list) -> float:
    if not lines:
        return 0.0
    c = Counter(lines)
    return sum(n - 1 for n in c.values()) / len(lines)


# ── 행 조립 보조 ─────────────────────────────────────────────────────────────────

def server_user_content(user_text: str, now: str) -> str:
    """서버 _build_chat_messages가 만드는 최종 user 메시지 모양(감정 없음)."""
    time_prompt = f"현재 시간은 {now} 입니다. 시간 정보가 필요하면 이 시간을 참고해서 대화 하십시오."
    # 요일·주 범위 줄(서버 llm_prompts.week_note, 2026-11-17) — 서버가 붙이는 것과 같은 함수로 만든다. 시각 글이 형식 밖이면 줄을 뺀다.
    try:
        week = "\n" + llm_prompts.week_note(datetime.strptime(now, "%Y-%m-%d %H:%M:%S"))
    except ValueError:
        week = ""
    return f"[참고 정보]\n{time_prompt}{week}\n\n[사용자 메시지]\n{user_text}"


def tool_names_json(names: list) -> str:
    return json.dumps(sorted(set(names)), ensure_ascii=False)


def now_str() -> str:
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


def stamp() -> str:
    return datetime.now().strftime("%Y%m%d-%H%M")
