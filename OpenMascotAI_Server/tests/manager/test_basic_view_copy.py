# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_basic_view_copy.py
# 관리 패널 기본 화면(고급 끔)에 나오는 서버 문구의 금지어 검사(스펙 2026-10-13 control-panel-ui §6·§9-2, 공통 설계 §5-3).
# 용어 규칙의 단일 출처 scripts/ui/terms.json과 검사기 scripts/ui/check_simple_view.py를 그대로 불러, 한국어 원문과
# Ui/web/i18n/en.json의 영어 번역을 함께 본다. '▸ 자세히'로 가는 것(진단 detail·근거 evidence)은 검사하지 않는다.
# 값 자리({0})에는 표본 값을 넣는다 — 프로그램 이름·경로 같은 사용자 데이터는 검사 범위 밖이다(스펙 §9-1).
# 서버 테스트로 두는 까닭: 문구를 만드는 서버 모듈을 불러야 하고(테스트 격리 conftest가 필요하다), 검사기는 표준 라이브러리만
# 쓰는 단일 파일이라 경로로 바로 불러올 수 있다. 서버 전체 pytest에 들어가 문구를 고칠 때마다 함께 돈다.
# 옛 탭 이름 검사(test_server_strings_do_not_name_old_screens)는 기본 화면에 한정하지 않고 Core·openmascotai.py의 문자열
# 리터럴 전부(화면·예외·로그 — 로그도 기록·진단 탭에 보인다)를 ast로 본다. 독스트링·주석은 뺀다.
# EN: Simple-view vocabulary gate for server-made strings — Korean source plus the English from en.json, using the
#     shared checker (scripts/ui). Technical detail and raw evidence (the "Details" fold) are out of scope.
# ──────────────────────────────────────────────────────────────────────────────
import ast
import importlib.util
import json
import re
import sys
from pathlib import Path

from Core.runtime.ui_text import UiText
from diagnosis_rules import every_diagnosis, produced_codes, source_codes

SERVER_DIR = Path(__file__).resolve().parents[2]
REPO_DIR = SERVER_DIR.parent
EN_TABLE = SERVER_DIR / "Ui" / "web" / "i18n" / "en.json"
_HANGUL = re.compile(r"[가-힣]")
_SLOT = re.compile(r"\{(\d+)\}")


def _load_script(name: str, rel: str):
    """저장소 scripts/ 아래 단일 파일 모듈을 경로로 불러온다 — sys.modules에 먼저 넣는다(dataclass가 모듈을 찾는다)."""
    if name in sys.modules:
        return sys.modules[name]
    spec = importlib.util.spec_from_file_location(name, REPO_DIR / rel)
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


GATE = _load_script("check_simple_view", "scripts/ui/check_simple_view.py")
TERMS = GATE.load_terms()
SCAN = _load_script("i18n_scan", "scripts/i18n/i18n_scan.py")
_ENTRIES = json.loads(EN_TABLE.read_text(encoding="utf-8"))["entries"]
# 문맥(ctx)을 단 번역도 화면에 나온다(client_screens.js의 '마이크'·'음성'처럼 다른 곳의 같은 낱말과 섞이지 않게 문맥을 단 한 낱말 이름) — 원문으로만
# 찾는 이 검사(영어 글의 금지어·번역 유무)는 문맥 없는 번역을 먼저 보고, 없을 때 문맥 있는 번역으로 대신한다
EN = {e["ko"]: e["en"] for e in _ENTRIES if e.get("ctx")}
EN.update({e["ko"]: e["en"] for e in _ENTRIES if not e.get("ctx")})


def _meta(text) -> dict:
    """문구 → {tpl, args} — ui_text가 만든 UiText면 그 템플릿, 아니면 원문 자체(인자 없음)."""
    return dict(text.i18n) if isinstance(text, UiText) else {"tpl": str(text), "args": []}


def _english(meta: dict, missing: list) -> str:
    """{tpl, args}를 en.json으로 옮긴 글(중첩 인자도). 한국어인데 번역이 없는 템플릿은 missing에 모은다."""
    tpl = EN.get(meta["tpl"]) or ""
    if not tpl:
        if _HANGUL.search(meta["tpl"]):
            missing.append(meta["tpl"])
        tpl = meta["tpl"]
    args = [_english(a, missing) if isinstance(a, dict) else str(a) for a in meta.get("args") or []]
    return _SLOT.sub(lambda m: args[int(m.group(1))] if int(m.group(1)) < len(args) else m.group(0), tpl)


def _check(where: str, text) -> list:
    """문구 하나의 문제 — 한국어 원문과 영어 번역의 금지어, 빠진 번역. 사람이 읽는 줄 목록."""
    missing: list = []
    english = _english(_meta(text), missing)
    found = GATE.find_violations(str(text), "ko", TERMS, where) + GATE.find_violations(english, "en", TERMS, where)
    return [GATE.format_violation(v) for v in found] + [f"{where} [en] 번역 없음: {m!r}" for m in missing]


# ── 진단(스펙 §6-1) — 규칙 표·종료 코드·패키지 누락·예외·폴백 ───────────────────
def _diagnoses() -> list:
    """기본 화면(홈 '문제' 카드)에 나올 수 있는 진단 전부 — (어디, Diagnosis 또는 규칙). 목록은 공용 tests/diagnosis_rules.py(규칙 테스트와
    같은 목록 — 계획 8). 프로그램 이름(foo.exe)은 표본 값 — 사용자 데이터라 검사 밖."""
    return [(f"diagnosis/{d.code}#{i}", d) for i, d in enumerate(every_diagnosis())]


def test_bracketed_button_names_use_the_web_labels_in_english():
    """해결 문구의 [버튼 이름]은 영어도 웹 화면의 영어 이름이다 — 한국어 이름의 번역(en.json)을 그대로 괄호 안에 쓴다. 한국어 이름이
    웹에 있는지는 tests/runtime/test_failure_diagnosis.py가 본다."""
    seen = set()
    for where, d in _diagnoses():
        english = _english(_meta(d.advice), [])
        for label in re.findall(r"\[([^\]]+)\]", str(d.advice)):
            seen.add(label)
            assert label in EN, f"{where}/advice: [{label}]의 영어 이름이 en.json에 없다"
            assert f"[{EN[label]}]" in english, f"{where}/advice: 영어 해결 문구에 [{EN[label]}]가 없다"
    assert {"합친 모델 만들기", "다시 만들기", "설정 적용"} <= seen             # 검사가 비어 버리지 않게


def test_diagnosis_basic_text_has_no_dev_terms():
    """진단의 쉬운 원인·해결(summary·advice)에 금지어가 없다 — 한국어와 영어 둘 다. detail·evidence는 '▸ 자세히'라 뺀다."""
    problems = []
    for where, d in _diagnoses():
        problems += _check(f"{where}/summary", d.summary)
        problems += _check(f"{where}/advice", d.advice)
    assert not problems, "\n".join(problems)


def test_the_gate_sees_every_diagnosis_the_server_can_make():
    """failure_diagnosis가 낼 수 있는 진단 이름(규칙 표의 code·공장 함수의 code="…")은 모두 위 게이트가 본다 — 새 규칙·공장 함수를 더하면
    tests/diagnosis_rules.py에도 더해야 한다(예전에는 두 테스트가 목록을 손으로 따로 적어 한쪽에만 더한 진단이 게이트를 비켜 갔다 — 계획 8)."""
    seen = {d.code for _, d in _diagnoses()}
    assert produced_codes() - seen == set()
    assert len(produced_codes()) >= 30, "진단 이름을 거의 못 읽음 — 정규식·규칙 표 확인"
    # 표에 넣지 않은 _Rule("…")도 이름을 읽는다 — 이름을 다음 줄에 써도(8단계 검토)
    sample = '_X = _Rule(\n    "kept_aside",\n    (),\n)\nbuilt = _Rule("inline", ())\nmake(code="factory")\nnot_rule("plain")'
    assert source_codes(sample) == {"kept_aside", "inline", "factory"}
    assert {"mtp_failed", "engine_option_rejected", "dll_missing", "port_reserved"} <= produced_codes()


# ── 파일 단위(스펙 §6-2) — 화면 문구(ui_str·ui_fields·ui_text 리터럴)를 번역 추출기와 같은 규칙으로 모은다 ──────────
# BASIC_VIEW_FILES: 파일 → 기본 화면에 나오지 않아 빼는 문구(이유는 주석에). 나머지 화면 문구는 전부 검사한다.
# BASIC_VIEW_ONLY: 화면 문구 대부분이 고급(개발자 도구 등)인 파일 → 검사할 기본 화면 문구만.
BASIC_VIEW_FILES = {
    # 받기 실패의 원문 설명(DownloadError·IncompleteDownload)과 최신 버전 확인 사유 — 잡의 tech('▸ 자세히')로만 간다
    "Core/manager/download_jobs.py": {
        "{0}: 다시 받아도 맞지 않음", "{0}: {1}/{2} 바이트에서 끊김", "{0}: 기대보다 큼 ({1}/{2})", "{0}: 해시 불일치",
        "{0}: 크기·해시 불일치", "필요 {0} 바이트, 남은 {1} 바이트", "리포에 없는 파일: {0}", "최신 릴리즈 URL을 얻지 못했습니다",
    },
    "Core/manager/downloads.py": set(),
    # 업데이트 검증 단계 사유 — RuntimeError로 status.error(웹 툴팁)와 잡의 tech에만 실린다
    "Core/manager/update/service.py": {
        "sha256 불일치", "sha256 사이드카 형식 오류", "zip 경로 탈출: {0}", "zip 루트에 openmascotai.py 없음",
        "매니페스트 검증 실패: {0}", "매니페스트 버전({0})이 릴리스 태그({1})와 다릅니다", "release-manifest.json 없음",
        "안전하지 않은 zip 경로: {0}", "허용되지 않는 피드 URL 스킴", "적용할 업데이트 정보가 없습니다", "적용기 기동 실패: {0}",
    },
    "Core/manager/concept_gen.py": set(),
    "Core/manager/db_backup.py": set(),
    "Core/manager/routes/db.py": set(),
    "Core/manager/routes/llm_api.py": set(),
    "Core/manager/readiness.py": set(),
    "Core/hardware/vram_estimate.py": set(),
    "Core/manager/routes/vram.py": set(),       # 메모리 예상이 실패했을 때의 비고 줄(원문은 tech)
    # 데이터 탭(탭별 기본 화면 5d) — '대화 내보내기' 카드 거절 문구, '자동 백업' 카드 설정 거절·[폴더 열기] 실패(홈 '켜는 방법' 문구도 같은 파일)
    "Core/manager/routes/export.py": set(),
    "Core/manager/routes/maintenance.py": set(),
    # 목소리 미리 듣기의 거절·실패 문구(계획 7 — 쉬운 말로 다시 썼고, 원문 사유는 tech로 '▸ 자세히'에만)
    "Core/manager/tts_preview.py": set(),
    "Core/manager/routes/tts.py": set(),
}
BASIC_VIEW_ONLY: dict = {
    # 데이터 표 직접 편집(개발자 도구)·데이터 파일 상태 문구는 고급 — 데이터 파일 열기 실패 카드와 초기화 결과, 그리고 설정 칸(serverSettings)
    # 저장 힌트만 기본 화면(힌트는 새로 읽은 뒤 사이드바 알림에 "저장됨: … — 서버를 다시 시작하면 반영됩니다"로 보인다 — 탭별 기본 화면 5d)
    "Core/manager/db_service.py": {
        "데이터 파일을 열지 못했습니다 — 손상됐을 수 있습니다",
        "설정을 다시 읽지 못해 앞서 읽은 값으로 동작하고 있습니다",
        "저장된 설정을 읽지 못해 기본값으로 동작하고 있습니다", "서버 설정을 처음으로 되돌리지 못했습니다 — 잠시 뒤 다시 시도하세요",
        "대화 기록을 지우지 못했습니다 — 잠시 뒤 다시 시도하세요", "서버를 다시 시작하면 반영됩니다",
        # 지우기 전 자동 백업을 만들지 못해 하지 않은 것('초기화' 카드 결과 줄 — 계획 6 Task 5·6·7 검토 수정)
        "지우기 전 백업을 만들지 못해 대화 기록을 지우지 않았습니다 — 저장 공간을 확인한 뒤 다시 해 보세요",
        "처음으로 되돌리기 전 백업을 만들지 못해 서버 설정을 그대로 두었습니다 — 저장 공간을 확인한 뒤 다시 해 보세요",
    },
    # 대화 하나 삭제를 지우기 전 자동 백업을 만들지 못해 하지 않은 것(기억 탭 '대화 목록' 결과 줄 — 나머지 세션 문구는 '▸ 자세히')
    "Core/memory/session_service.py": {
        "지우기 전 백업을 만들지 못해 대화를 지우지 않았습니다 — 저장 공간을 확인한 뒤 다시 해 보세요",
    },
    # 파일 고르기 창의 열 수 없는 폴더(GET /api/browse 404 본문 — 창에 그대로 보인다, 원문은 tech)
    "Core/manager/routes/system.py": {
        "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요",
    },
    # [설정 적용]이 막을 때·경고할 때 사이드바 알림·목소리 파일 줄에 나오는 문구(계획 7 — 목소리 파일 사유와 API 키 칸). 나머지는 고급 칸
    # 이름표(컨텍스트·GPU 레이어 등)와 고급 '외부 서비스 세부'(base_url) 사유라 고르지 않는다. 목소리 파일 사유는 프로필 불러오기 경고
    # (profile_service.py가 "{0} (이 감정은 기본 목소리로 둡니다)"로 감싼다 — 그 틀은 PROFILE_SERVER_FILES가 통째로 본다)에도 그대로 나온다
    "Core/manager/config_service.py": {
        "'{0}' 목소리 파일: {1}", "알 수 없는 감정입니다 — 페이지를 새로 읽은 뒤 다시 고르세요",
        "저장 형식이 잘못됐습니다 — 이 줄을 기본으로 되돌린 뒤 다시 고르세요",
        "고를 수 없는 언어입니다 — 한국어·일본어·영어·중국어 중에서 고르세요", "파일을 고르지 않았습니다 — 파일을 고르거나 이 줄을 기본으로 되돌리세요",
        "파일을 찾지 못했습니다({0}) — 옮기거나 지웠다면 다시 고르세요", "wav 파일이 아닙니다({0}) — wav 파일을 고르세요",
        "파일을 읽지 못했습니다({0}) — 녹음 프로그램에서 wav로 다시 저장한 파일을 고르세요",
        "길이가 {0}초입니다 — {1}~{2}초 길이일 때 목소리가 가장 자연스럽습니다",
        "'그 파일에서 하는 말'이 비어 있습니다 — 그 파일에서 하는 말을 그대로 적으면 억양이 더 자연스럽습니다",
        "캐릭터 목소리 설정을 읽지 못했습니다 — 목소리·듣기 탭에서 목소리 파일을 다시 고른 뒤 [설정 적용]을 누르세요",
        "API 설정: API 키에 빈칸이나 줄바꿈이 들어 있습니다 — 키를 다시 붙여 넣으세요",
        "API 설정: API 키에 한글이나 보이지 않는 글자처럼 키에 없는 글자가 들어 있습니다 — 서비스 화면에서 키를 다시 복사해 붙여 넣으세요",
        "API 설정: 모델이 비어 있습니다 — [연결 확인]을 누른 뒤 모델을 고르세요",
        # 바꾼 받을 주소의 모양이 틀렸을 때(7단계 최종 검토 — 웹 '받을 주소' 칸과 같은 규칙을 서버도 본다, "설정을 저장하지 못했습니다: …"로 보인다)
        "받을 주소가 비어 있습니다 — '고급 설정 보기'를 켜고 기기 연결 탭의 '받을 주소' 카드에서 IP 주소나 컴퓨터 이름을 넣으세요",
        "받을 주소 '{0}'은(는) IP 주소나 컴퓨터 이름이 아닙니다 — '고급 설정 보기'를 켜고 기기 연결 탭의 '받을 주소' 카드에서 고치세요",
    },
    # [설정 적용]이 API 키를 키 파일에 쓰지 못했을 때 사이드바 알림에 나오는 문구(계획 7 검토 수정 — 원문은 tech). 나머지(접속 코드 경로 거부·
    # 웹 검색 진단)는 고급 화면·다른 경로의 문구라 고르지 않는다
    "Core/manager/routes/config.py": {
        "API 설정: API 키를 저장하지 못했습니다 — 잠시 뒤 [설정 적용]을 다시 누르세요. 계속되면 저장 공간이 남아 있는지 확인하세요",
    },
}


def _file_keys(rel: str) -> set:
    """서버 파일의 화면 문구 키 — i18n_scan.scan_python(번역 게이트와 같은 추출 규칙, 한글이 든 리터럴만)."""
    path = SERVER_DIR / rel
    scan = SCAN.scan_python(f"OpenMascotAI_Server/{rel}", path.read_text(encoding="utf-8"), False)
    return {key.ko for key in scan.keys}


def test_basic_view_files_have_no_dev_terms():
    """기본 화면에 나오는 서버 문구(다운로드·업데이트·컨셉·데이터·연결 확인·준비 상태·메모리 예상)에 금지어가 없다 — 한국어·영어.
    빼기·고르기 목록이 코드에 없는 문구를 가리키면 실패한다(문구를 고치며 목록을 빠뜨리지 않게)."""
    problems = []
    for rel, skip in BASIC_VIEW_FILES.items():
        keys = _file_keys(rel)
        problems += [f"{rel}: 빼기 목록에만 있는 문구 {k!r}" for k in sorted(skip - keys)]
        problems += [p for k in sorted(keys - skip) for p in _check(rel, k)]
    for rel, only in BASIC_VIEW_ONLY.items():
        keys = _file_keys(rel)
        problems += [f"{rel}: 고르기 목록에만 있는 문구 {k!r}" for k in sorted(only - keys)]
        problems += [p for k in sorted(only & keys) for p in _check(rel, k)]
    assert not problems, "\n".join(problems)


# ── 옛 탭 이름(스펙 2026-10-13 control-panel-ui §2·§6-2) — 2단계에서 이름이 바뀐 탭을 서버 문구가 가리키지 않는다 ─────────
# 새 이름: 라이브러리 탭 → 다운로드 탭(필수 파일), LLM 탭 → 대화 모델 탭, 모니터링 탭 → 홈, TTS 탭·음성·감정·검색 탭·
# 음성인식 탭 → 목소리·듣기 탭(웹 검색은 대화 모델 탭), DB 탭 → 데이터 탭, About Me 탭 → 정보 탭, 시작하기 카드 → 홈의 '처음 설정',
# 기록·진단 탭의 로그 창 System 로그 → 서버 기록, LLM 로그 → 대화 모델 기록(계획 8).
OLD_SCREEN_NAMES = ("라이브러리 탭", "필수 파일 탭", "LLM 탭", "모니터링 탭", "TTS 탭", "음성·감정·검색 탭", "음성인식 탭",
                    "음성 인식 탭", "DB 탭", "About Me 탭", "시작하기 카드", "System 로그", "LLM 로그")


def _string_literals(path: Path) -> list:
    """파이썬 파일의 문자열 리터럴(f-문자열 조각 포함, 독스트링 제외) → [(줄, 값)]."""
    tree = ast.parse(path.read_text(encoding="utf-8"))
    docstrings = set()
    for node in ast.walk(tree):
        if isinstance(node, (ast.Module, ast.ClassDef, ast.FunctionDef, ast.AsyncFunctionDef)) and node.body:
            first = node.body[0]
            if isinstance(first, ast.Expr) and isinstance(first.value, ast.Constant) and isinstance(first.value.value, str):
                docstrings.add(id(first.value))
    return [(n.lineno, n.value) for n in ast.walk(tree)
            if isinstance(n, ast.Constant) and isinstance(n.value, str) and id(n) not in docstrings]


def test_server_strings_do_not_name_old_screens():
    """서버 문구(화면·예외·로그)가 옛 탭 이름을 쓰지 않는다 — 다운로드 탭·대화 모델 탭·홈으로 쓴다."""
    problems = []
    for path in sorted((SERVER_DIR / "Core").rglob("*.py")) + [SERVER_DIR / "openmascotai.py"]:
        for line, text in _string_literals(path):
            problems += [f"{path.relative_to(SERVER_DIR).as_posix()}:{line}: {old!r} — {text[:60]!r}"
                         for old in OLD_SCREEN_NAMES if old in text]
    assert not problems, "\n".join(sorted(problems))


# ── 웹 홈(스펙 2026-10-13 control-panel-ui §3·§9-1) — 기본 화면 홈 모듈의 고정 문구 ────────────────────────────────────
# 홈 단계에서 다시 쓴 모듈의 t() 원문·loc-key 상수(번역 추출기 i18n_scan.scan_js와 같은 규칙)를 같은 검사기로 본다 — 한국어와 en.json의
# 영어. 브라우저 수집기(scripts/ui/collect_panel.py)는 CI에서 못 돌려 이 게이트가 회귀를 먼저 잡는다. 사용자 데이터(모델·기기·그래픽카드
# 이름)·'▸ 자세히' 원문은 값으로만 들어와 여기 없다. 빼는 모듈: 진단 정보 복사 글(tabs/monitoring/diag_copy.js — 문의용 원문)·진단 묶음
# 미리보기(tabs/monitoring/diag_bundle.js — 묶음에 든 파일을 설명하는 창, 계획 6부터 아래 패널 안 창 게이트가 본다)·그래픽카드 줄 공용
# (gpu_meter.js — 부하 줄은 '기록·진단' 탭만).
WEB_JS = SERVER_DIR / "Ui" / "web" / "js"
HOME_WEB_FILES = ("tabs/monitoring.js", "tabs/monitoring/status_card.js", "tabs/monitoring/problem_card.js",
                  "tabs/monitoring/setup_card.js", "tabs/monitoring/resources.js", "tabs/monitoring/panel_prefs.js",
                  "goto.js", "details.js", "essentials.js", "client_screens.js", "usage_summary.js", "client_list.js")


def test_home_web_strings_have_no_dev_terms():
    """홈 기본 화면 모듈(상태 카드·'처음 설정'·'문제' 카드·자원 줄·'켜는 방법'과 그 공용 도우미)의 고정 문구에 금지어가 없다 — 한국어·영어
    (스펙 2026-10-13 control-panel-ui §3·§9-1). 문구를 고치며 개발 용어(LLM·GPU·토큰·엔진 이름 등)가 다시 들어오면 실패한다."""
    problems = []
    for rel in HOME_WEB_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    assert not problems, "\n".join(problems)


# ── 웹 대화 모델·목소리·듣기 탭(스펙 2026-10-13 control-panel-ui §4·§9-1) — 기본 화면 문구 ───────────────────────────────────
# 기본 화면에만 쓰는 모듈은 통째로, 고급 카드와 한 파일에 있는 모듈은 기본 화면 카드 조각(템플릿 두 표시 사이 — 끝 표시는 넣지 않는다)의
# t() 원문과 이름 붙인 상수(목록 안내 줄)만 본다. 조각의 풍선 도움말(title)은 뺀다 — 수집기도 보지 않고, 파일·폴더 이름(Models/LLM 등)을
# 그대로 둔다. 고급 카드(성능·메모리·그래픽카드 세부·생성 파라미터·외부 서비스 세부·목소리 그래픽카드·감정 분석·음성 인식 세부)는 기술
# 이름을 그대로 두고, 숨긴 값 알림(hidden_values.js — 통째로 검사)이 쉬운 이름으로 가리킨다. 고급 카드 모듈이라도 기본 화면에 글을 내는
# 함수는 조각으로 본다 — 외부 서비스 모델 고르기의 묶음 머리(renderModelPick), 내장 그래픽만 있을 때 '대화 모델' 카드에 붙는 권유 줄
# (llm/gpu.js renderIntegratedNote). 이름 붙인 문장 표(객체 상수 — 값마다 // loc-key)는 표째로 본다 — 사용자 정의 서비스의 연결 실패 문장.
# 공용 상태어(service_state.js — 통째로)도 본다 — '듣기' 카드 상태 줄이 홈 부품 줄과 같은 쉬운 상태어를 기본 화면에 보인다(5a 최종 검토).
TAB_WEB_FILES = ("hidden_values.js", "service_state.js", "tabs/llm/estimate.js", "tabs/llm/provider_mode.js", "tabs/llm/web_search.js",
                 "tabs/ttsfilter/preview.js", "tabs/ttsfilter/ref_audio.js", "tabs/ttsfilter/util.js")
TAB_WEB_SLICES = (
    ("tabs/llm.js", 'id="llm-model-card"', 'id="llm-perf"'),
    ("tabs/llm/model_select.js", "export function html(", "export function mtpHtml("),
    ("tabs/llm/api_view.js", 'id="api-service-card"', 'id="api-detail-card"'),
    ("tabs/llm/api_view.js", "function renderModelPick(", "function resetCheck("),
    ("tabs/llm/api_view.js", "async function testConnection(", "function optionEl("),
    ("tabs/llm/gpu.js", "function renderIntegratedNote(", "export function renderGpuSlots("),
    ("tabs/ttsfilter.js", 'getElementById("ttsfilter-root").innerHTML', 'id="tf-tts-gpu-card"'),
    ("tabs/ttsfilter.js", "function applyApiNote(", "function updateTtsUiState("),
    ("tabs/asr.js", 'getElementById("asr-root").innerHTML', 'id="asr-detail-card"'),
    ("tabs/asr.js", "function syncModelAvailability(", "function auxSlotsHtml("),
    ("tabs/llm.js", "export function validateConfig(", "function resetSamplingDefaults("),   # [설정 적용]을 막는 사유(계획 7)
)
TAB_WEB_CONSTANTS = {"tabs/llm/model_select.js": ("EMPTY_TEXT", "NONE_TEXT", "INVALID_TEXT", "PICK_TEXT"),
                     "tabs/llm/api_view.js": ("PICK_AFTER_TEST", "PICK_MODEL", "CUSTOM_ADDRESS_EXAMPLE")}
TAB_WEB_TABLES = {"tabs/llm/api_view.js": ("CUSTOM_FAILURES",)}
_T_CALL = re.compile(r'\bt\("((?:[^"\\]|\\.)*)"')
_TITLE_ATTR = re.compile(r'title="\$\{t\((?:"(?:[^"\\]|\\.)*"|[A-Z_]+)[^}]*\)\}"')


def test_chat_model_and_voice_tab_strings_have_no_dev_terms():
    """대화 모델·목소리·듣기 탭 기본 화면(스펙 2026-10-13 control-panel-ui §4-1·§4-2)의 고정 문구에 금지어가 없다 — 한국어·영어. 모듈을
    통째로 보거나 기본 화면 카드 조각·이름 붙인 상수·문장 표만 본다(위 표). 문구를 고치며 개발 용어(LLM·GPU·TTS·토큰·엔진 이름 등)가 다시
    들어오면 실패한다."""
    problems = []
    for rel in TAB_WEB_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    for rel, start, end in TAB_WEB_SLICES:
        src = (WEB_JS / rel).read_text(encoding="utf-8")
        i = src.index(start)
        part = _TITLE_ATTR.sub("", src[i:src.index(end, i + len(start))])
        keys = sorted(set(_T_CALL.findall(part)))
        assert keys, f"{rel}: {start!r} 조각에서 문구를 못 찾음 — 표시 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    for rel, names in TAB_WEB_CONSTANTS.items():
        src = (WEB_JS / rel).read_text(encoding="utf-8")
        for name in names:
            m = re.search(r'^const %s = "((?:[^"\\]|\\.)*)"; // loc-key' % name, src, re.M)
            assert m, f"{rel}: {name} 상수를 못 찾음"
            problems += _check(f"web/{rel}:{name}", m.group(1))
    for rel, names in TAB_WEB_TABLES.items():
        src = (WEB_JS / rel).read_text(encoding="utf-8")
        for name in names:
            m = re.search(r"^const %s = \{([\s\S]*?)\n\};" % name, src, re.M)
            assert m, f"{rel}: {name} 표를 못 찾음"
            texts = re.findall(r'"((?:[^"\\]|\\.)*)", // loc-key', m.group(1))
            assert texts, f"{rel}: {name} 표에서 문장을 못 찾음 — 값마다 // loc-key인지 확인"
            problems += [p for s in texts for p in _check(f"web/{rel}:{name}", s)]
    assert not problems, "\n".join(problems)


# ── 웹 다운로드·기기 연결 탭(스펙 2026-10-13 control-panel-ui §4-3·§4-4·§9-1) — 기본 화면 문구 ───────────────────────────────────
# 기본 화면에만 쓰는 모듈은 통째로(다운로드 탭 셋·연결된 기기 목록), '다른 기기에서 접속' 모듈(tabs/devices/remote.js)은 기본 카드·넣을 주소·접속
# 코드 조각만 본다 — 고급 '받을 주소' 카드(hostsCardHtml — 0.0.0.0 안내·메인 서버 주소 칸)와 그 칸의 형식 사유(hostProblem)는 기술 이름을 그대로
# 둔다. 엔진·모델 원래 이름(catalog.js ORIGINAL_NAMES — 한글이 없어 번역 키가 아니다)은 '▸ 자세히'에만 들어가 여기서 보지 않는다. 조각의
# 풍선 도움말(title 속성)은 뺀다(5a 게이트와 같은 규칙). 조각 끝 표시가 None이면 파일 끝까지.
DOWNLOADS_DEVICES_FILES = ("tabs/library.js", "tabs/library/rows.js", "tabs/library/catalog.js", "tabs/devices.js")
DOWNLOADS_DEVICES_SLICES = (
    ("tabs/devices/remote.js", "export function cardHtml(", "export function hostsCardHtml("),
    ("tabs/devices/remote.js", "// ── 캐릭터 앱에 넣을 주소", "// ── 모듈 계약"),
    ("tabs/devices/remote.js", "// ── 접속 코드", None),
)


def test_downloads_and_devices_tab_strings_have_no_dev_terms():
    """다운로드·기기 연결 탭 기본 화면(스펙 2026-10-13 control-panel-ui §4-3·§4-4)의 고정 문구에 금지어가 없다 — 한국어·영어. 모듈을 통째로
    보거나 기본 화면 조각만 본다(위 표). 문구를 고치며 엔진 이름(llama.cpp·GptSoVits·FFmpeg)·QAT·토큰·0.0.0.0·클라이언트가 다시 들어오면 실패한다."""
    problems = []
    for rel in DOWNLOADS_DEVICES_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    for rel, start, end in DOWNLOADS_DEVICES_SLICES:
        src = (WEB_JS / rel).read_text(encoding="utf-8")
        i = src.index(start)
        part = _TITLE_ATTR.sub("", src[i:src.index(end, i + len(start)) if end else len(src)])
        keys = sorted(set(_T_CALL.findall(part)))
        assert keys, f"{rel}: {start!r} 조각에서 문구를 못 찾음 — 표시 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    assert not problems, "\n".join(problems)


# ── 캐릭터 탭 '저장해 둔 캐릭터(프로필)'(스펙 2026-10-13 control-panel-ui §4-5) — 서버 프로필 문구 ─────────────────────────────
# 프로필 목록·저장·불러오기·삭제의 사유와 불러오기 경고는 기본 화면(목록 줄·사이드바 알림)에 그대로 보인다 — 두 파일의 화면 문구 전부를 본다.
# 불러오기 경고가 감싸는 목소리 파일 사유(config_service.validate_ref_audio)는 위 BASIC_VIEW_ONLY의 config_service.py 목록이 본다(계획 7 검토 —
# profile_service.py는 이 게이트에 원래 들어 있다, test_profile_load_warnings_are_gated가 둘 다 보는지 고정한다).
PROFILE_SERVER_FILES = ("Core/manager/routes/character.py", "Core/manager/profile_service.py")


def test_character_profile_server_strings_have_no_dev_terms():
    """저장해 둔 캐릭터(프로필) 서버 문구에 금지어가 없다 — 한국어·영어(예전 'DB를 열 수 없어 …'·'LoRA 파일이 없어 LoRA 설정은 …')."""
    problems = []
    for rel in PROFILE_SERVER_FILES:
        keys = _file_keys(rel)
        assert keys, f"{rel}: 화면 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in sorted(keys) for p in _check(rel, k)]
    assert not problems, "\n".join(problems)


def test_profile_load_warnings_are_gated():
    """프로필 불러오기 경고(기본 화면 사이드바 알림 — 계획 7 검토)는 감싸는 틀(profile_service.py)과 감싸이는 목소리 파일 사유(config_service.py —
    validate_ref_audio가 내는 문구 전부)가 모두 위 게이트에 든다. 목소리 파일 사유를 새로 쓰고 고르기 목록을 빠뜨리면 실패한다."""
    import inspect

    from Core.manager import config_service, profile_service
    assert "Core/manager/profile_service.py" in PROFILE_SERVER_FILES
    assert "{0} (이 감정은 기본 목소리로 둡니다)" in _file_keys("Core/manager/profile_service.py")
    assert "config_service.validate_ref_audio" in inspect.getsource(profile_service.load_changes)
    tree = ast.parse(inspect.getsource(config_service))
    texts = set()
    for fn in (n for n in ast.walk(tree) if isinstance(n, ast.FunctionDef) and n.name in ("validate_ref_audio", "_ref_msg")):
        for call in ast.walk(fn):
            if isinstance(call, ast.Call) and isinstance(call.func, ast.Name) and call.func.id in ("ui_text", "ui_fields"):
                literal = call.args[1] if call.func.id == "ui_fields" else call.args[0]     # ui_fields("msg", 틀, …)·ui_text(틀, …)
                if isinstance(literal, ast.Constant) and isinstance(literal.value, str):
                    texts.add(literal.value)
    assert len(texts) >= 11, texts
    assert texts <= BASIC_VIEW_ONLY["Core/manager/config_service.py"], sorted(texts - BASIC_VIEW_ONLY["Core/manager/config_service.py"])


# ── 웹 캐릭터·기억 탭(스펙 2026-10-13 control-panel-ui §4-5·§4-6·§9-1) — 기본 화면 문구 ─────────────────────────────────────
# 두 탭의 모듈은 통째로 본다 — 캐릭터 탭은 고급 칸이 없고, 기억 탭의 고급 화면(번호·상태·출처 열, '처리 기록' 카드)도 금지어 없이 썼다.
# 사용자 데이터(기억 내용·대화 제목·프로필 이름·캐릭터 이름·컨셉·말투 이름)는 값으로만 들어와 여기 없다. 서버 프로필 문구는 위
# test_character_profile_server_strings_have_no_dev_terms, 컨셉 만들기 서버 문구는 BASIC_VIEW_FILES(concept_gen.py)가 본다.
CHARACTER_MEMORY_WEB_FILES = ("tabs/character.js", "tabs/character/profiles.js", "tabs/memory.js")


def test_character_and_memory_tab_strings_have_no_dev_terms():
    """캐릭터·기억 탭(스펙 2026-10-13 control-panel-ui §4-5·§4-6)의 고정 문구에 금지어가 없다 — 한국어·영어. 문구를 고치며 개발 용어
    (LoRA 단독·DB·토큰·클라이언트·장기기억 등)가 다시 들어오면 실패한다."""
    problems = []
    for rel in CHARACTER_MEMORY_WEB_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    assert not problems, "\n".join(problems)


# ── 웹 데이터·업데이트·정보 탭(스펙 2026-10-13 control-panel-ui §4-7·§4-8·§9-1) — 기본 화면 문구 ─────────────────────────────────────
# 데이터 탭 모듈과 업데이트 탭 모듈은 통째로 본다 — 고급 카드('데이터 파일'·'마지막 적용 기록')도 금지어 없이 썼다. 카드 결과 줄 공용
# (tabs/sql/lines.js)은 제 고정 문구가 없다 — 관리 패널과 끊겼을 때의 한 줄은 api.js의 공용 문장(networkError — 두 탭의 결과 줄과 다른 탭의
# 알림이 같은 글, 5d 마무리)이라 api.js를 본다. 고급 '개발자 도구 — 데이터 표 직접 편집'(tabs/sql/browser.js)은 표·열 이름(logs·PK·NULL)을
# 그대로 두는 개발자 도구라 뺀다(공통 설계 §4-1). 정보 탭은 정적 HTML(index.html)의 #tab-about 가운데 '▸ 사용한 라이브러리와 모델'
# 접기(data-detail — 엔진·모델·패키지 이름) 앞까지를 번역 추출기와 같은 규칙(i18n_scan.scan_html_texts)으로 보고 풍선 도움말(title)은 뺀다.
# 정보 탭 배너 이미지에 구워 넣는 서버 About 배너의 슬로건·칩(docs/brand/generate.py)도 본다 — 수집기는 이미지 속 글을 못 읽는다.
DATA_UPDATE_WEB_FILES = ("api.js", "tabs/sql.js", "tabs/sql/auto_backup.js", "tabs/sql/chat_export.js", "tabs/update.js")
_HTML_TITLE = re.compile(r'\stitle="[^"]*"')


def test_data_update_about_tab_strings_have_no_dev_terms():
    """데이터·업데이트·정보 탭(스펙 2026-10-13 control-panel-ui §4-7·§4-8)의 기본 화면 문구에 금지어가 없다 — 한국어·영어. 문구를 고치며 개발
    용어(DB·SQLite·GitHub Release·zip·GPU·Vulkan·LLM·메인 서버 등)가 다시 들어오면 실패한다."""
    problems = []
    for rel in DATA_UPDATE_WEB_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    # 대화 내보내기 형식 선택지는 표째로 본다 — 고르지 않은 선택지도 기본 화면 글이고(수집기가 모두 모은다), 한글이 없는 라벨은 번역 키가
    # 아니라 위 추출에 들어오지 않았다("JSON (.json)" — 계획 8 수집기에서 찾음)
    chat = (WEB_JS / "tabs/sql/chat_export.js").read_text(encoding="utf-8")
    labels = re.findall(r'label: "([^"]*)"', chat.split("const FORMATS = [", 1)[1].split("];", 1)[0])
    assert len(labels) == 3, f"chat_export.js FORMATS 라벨을 못 찾음 — {labels}"
    problems += [p for k in labels for p in _check("web/tabs/sql/chat_export.js#FORMATS", k)]
    html = (SERVER_DIR / "Ui" / "web" / "index.html").read_text(encoding="utf-8")
    start = html.index('<section id="tab-about"')
    basic = _HTML_TITLE.sub("", html[start:html.index('<details class="fold" id="about-libs" data-detail>', start)])
    texts = sorted({text for _, text in SCAN.scan_html_texts(basic)})
    assert "라이선스" in texts and len(texts) >= 6, f"정보 탭 기본 화면 글을 못 찾음 — {texts}"
    problems += [p for k in texts for p in _check("web/index.html#tab-about", k)]
    brand = (REPO_DIR / "docs" / "brand" / "generate.py").read_text(encoding="utf-8")
    for name, lang in (("TAGLINE_SERVER_KO", "ko"), ("TAGLINE_SERVER_EN", "en"), ("CHIP_SERVER_KO", "ko"), ("CHIP_SERVER_EN", "en")):
        m = re.search(r"^%s = (.+)$" % name, brand, re.M)
        assert m, f"generate.py: {name} 없음"
        for text in re.findall(r'"([^"]*)"', m.group(1)):
            found = GATE.find_violations(text, lang, TERMS, f"docs/brand/generate.py:{name}")
            problems += [GATE.format_violation(v) for v in found]
    # 배너 슬로건은 외부 서비스 모드에서도 참이어야 한다 — 대화·목소리를 이 컴퓨터에서 처리한다는 약속(예전 "대화와 목소리를 이 컴퓨터에서",
    # 클라 배너의 "모든 AI 추론은 로컬 GPU에서")을 하지 않는다(5d 마무리 — "이 컴퓨터에서 돌아가는 서버"). 어디서 처리하는지는 정보 탭 소개 줄
    for name, words in (("TAGLINE_SERVER_KO", ("대화", "목소리", "추론", "로컬")), ("TAGLINE_SERVER_EN", ("chat", "voice", "inference", "local"))):
        tagline = re.search(r'^%s = "([^"]*)"$' % name, brand, re.M).group(1)
        problems += [f"docs/brand/generate.py:{name}: {w!r} — 외부 서비스 모드에서는 틀린 약속" for w in words if w in tagline.lower()]
    assert not problems, "\n".join(problems)


# ── 패널 안 확인·입력 창(스펙 2026-10-13 control-panel-ui §5-1·§5-3·§9-1 — 계획 6) — 창 글 ───────────────────────────────────────────
# 창 글(제목·본문 목록·버튼 이름·입력 칸 이름표)은 이름이 …Dialog인 함수가 만든다(js/dialog.js 머리 — 부르는 곳은 그 함수만 넘긴다, 웹 계약
# 테스트가 본다). Ui/web/js 전부에서 그 함수를 찾아 t() 원문·loc-key 상수와, 그 함수가 부르는 같은 파일의 함수(글 도우미 — 지우기 전 백업 줄·
# 다시 시작 비용 줄·줄 이름 등)의 t() 원문까지 한국어·en.json 영어로 본다. 창이 늘 쓰는 기본 버튼 이름(dialog.js)도 본다. 고급 화면에서만 뜨는
# 창(개발자 도구·합친 모델)도 같은 규칙이다 — 창은 기본 화면 글처럼 읽힌다. 이름은 용어 사전의 '관리 패널'·'서버'만 — '관리 서버'는 금지어
# 규칙에 없어 따로 본다(영어 'management server'도). 버튼은 동사 — '확인'·'예'·'아니오'만으로 된 버튼은 쓰지 않는다(공통 설계 §5-4).
# 검사가 비켜 가는 길을 막는다(계획 6 검토 수정): 창에 넘기는 글 만들기 함수(confirmDialog(xDialog(…)))는 그 파일에서 위 꼴(최상위 function)로
# 찾을 수 있어야 하고(화살표 함수·async 함수로 만든 창 글은 검사에 들어오지 않았다), t(상수)의 상수는 같은 파일의 "// loc-key" 정의여야 한다
# (찾지 못한 상수는 예전처럼 건너뛰지 않고 문제로 낸다).
_DIALOG_BUILDER = re.compile(r"^(?:export )?function (\w+Dialog)\(", re.M)
_DIALOG_CALL = re.compile(r"\b(?:confirm|prompt)Dialog\(\s*(\w+Dialog)\(")
_CALLED = re.compile(r"\b([A-Za-z_]\w*)\(")
_LOC_CONST = re.compile(r"\bt\(([A-Z][A-Z0-9_]*)\b")
_NOT_VERBS = {"확인", "예", "네", "아니오", "아니요", "OK"}


def _js_fn(src: str, name: str) -> str:
    """src의 최상위 함수 name 몸통(다음 최상위 선언 직전까지) — 없으면 ""."""
    m = re.search(r"^(?:export )?(?:async )?function %s\(" % re.escape(name), src, re.M)
    if not m:
        return ""
    ends = [i for i in (src.find(mark, m.end()) for mark in ("\nfunction ", "\nasync function ", "\nexport ", "\ndocument.",
                                                              "\nwindow.", "\non(")) if i > 0]
    return src[m.start():min(ends) if ends else len(src)]


def _without_comments(src: str) -> str:
    """JS의 줄·블록 주석을 걷어낸 글 — 주석에 적힌 호출 예("confirmDialog(xDialog())")를 창을 여는 곳으로 세지 않게(주소의 "https://"는 주석이
    아니다 — 웹 계약 테스트의 괄호 균형 검사와 같은 규칙)."""
    return re.sub(r"/\*.*?\*/", "", re.sub(r"(?<!:)//[^\n]*", "", src), flags=re.S)


_IMPORT_NAMED = re.compile(r'^import \{([^}]*)\} from "(\.{1,2}/[^"]+)";', re.M)


def _imported_sources(path: Path, src: str) -> dict:
    """src가 같은 웹 폴더의 다른 모듈에서 이름으로 가져온 것 → 그 모듈의 글 — 창 글 도우미를 여러 파일이 함께 쓰는 곳(restart_cost.js — 다시
    시작을 묻는 창 셋이 같은 줄)도 창 글로 보게. 이름을 바꿔 가져온 것(as)은 원래 이름을 따로 찾아야 해서 뺀다(지금은 없다)."""
    out = {}
    for names, spec in _IMPORT_NAMED.findall(src):
        other = (path.parent / spec).resolve()
        if not other.is_file():
            continue
        text = other.read_text(encoding="utf-8")
        for name in (n.strip() for n in names.split(",")):
            if name and " as " not in name:
                out[name] = text
    return out


def _loc_values(src: str, const: str) -> list:
    """t(상수)의 원문 — 최상위 문자열 상수('const X = "…"; // loc-key') 하나, 또는 이름 붙인 문장 표(객체 상수 — 값마다 // loc-key, 가져온
    모듈의 essentials.js ESSENTIAL_NAMES 등)의 값 모두. 다른 모듈에서 가져온 것은 export가 붙는다. 찾지 못하면 []."""
    m = re.search(r'^(?:export )?const %s =\s*"((?:[^"\\]|\\.)*)"; // loc-key' % re.escape(const), src, re.M)
    if m:
        return [m.group(1)]
    m = re.search(r'^(?:export )?const %s = \{\n(.*?)\n\};' % re.escape(const), src, re.M | re.S)
    return re.findall(r'"((?:[^"\\]|\\.)*)",? // loc-key', m.group(1)) if m else []


def _dialog_texts() -> tuple:
    """((어디, 한국어 원문) 목록, 문제 목록) — 창 글 만들기 함수와 그 함수가 부르는 함수(같은 파일, 또는 같은 웹 폴더 모듈에서 이름으로 가져온
    것 — 한 단계)의 t() 원문·loc-key 상수. dialog.js 자체는 뺀다. 문제: 창에 넘기는 글 만들기 함수를 그 파일에서 찾지 못함(최상위 function이
    아님), loc-key 정의가 없는 t(상수), 동사가 아닌 버튼."""
    out, problems = [], []
    for path in sorted(WEB_JS.rglob("*.js")):
        rel = path.relative_to(WEB_JS).as_posix()
        if rel == "dialog.js":
            continue
        src = path.read_text(encoding="utf-8")
        imported = _imported_sources(path, src)
        builders = _DIALOG_BUILDER.findall(src)
        for name in sorted(set(_DIALOG_CALL.findall(_without_comments(src))) - set(builders)):
            problems.append(f"web/{rel}: 창 글 {name}()을 찾지 못함 — 최상위 'function {name}(' 꼴로(화살표·async 함수는 문구 검사를 비켜 간다)")
        for name in builders:
            body = _js_fn(src, name)
            parts = [(src, body)]
            for f in sorted({f for f in _CALLED.findall(body) if f != name}):
                home = src if _js_fn(src, f) else imported.get(f, "")
                if home and _js_fn(home, f):
                    parts.append((home, _js_fn(home, f)))
            for home, part in parts:
                out += [(f"web/{rel}:{name}", ko) for ko in _T_CALL.findall(part)]
                for const in _LOC_CONST.findall(part):
                    values = _loc_values(home, const)
                    if values:
                        out += [(f"web/{rel}:{name}:{const}", v) for v in values]
                    else:
                        problems.append(f"web/{rel}:{name}: t({const})의 정의를 찾지 못함 — 같은 파일 최상위 'const {const} = \"…\"; // loc-key'로")
            for label in re.findall(r'\b(?:confirm|cancel): t\("((?:[^"\\]|\\.)*)"', body):
                if label in _NOT_VERBS:
                    problems.append(f"web/{rel}:{name}: 버튼 '{label}' — 하는 일 이름(동사)으로")
    return out, problems


def test_dialog_texts_have_no_dev_terms():
    """패널 안 창 글(스펙 2026-10-13 control-panel-ui §5-1·§9-1)에 금지어가 없다 — 한국어·영어. 창 글 만들기 함수(…Dialog)를 Ui/web/js 전부에서
    찾아 보므로 새 창도 저절로 검사에 들어온다. '관리 서버'(용어 사전은 '관리 패널'·'서버'만)와 동사가 아닌 버튼('확인'·'예')도 잡고, 검사를 비켜
    가는 창 글(최상위 function이 아닌 글 만들기 함수·정의를 찾지 못한 t(상수))도 문제로 낸다."""
    scan = SCAN.scan_js("OpenMascotAI_Server/Ui/web/js/dialog.js", (WEB_JS / "dialog.js").read_text(encoding="utf-8"))
    keys = sorted({key.ko for key in scan.keys})
    assert keys == ["취소"], f"dialog.js: 창이 늘 쓰는 글은 기본 [취소]뿐이다 — {keys}"
    texts, problems = _dialog_texts()
    assert len({where.split(":")[1] for where, _ in texts}) >= 30, "창 글 만들기 함수를 거의 못 찾음 — 경로·찾는 규칙 확인"
    # 다른 모듈에서 가져온 창 글 도우미도 본다 — 다시 시작을 묻는 창 셋과 처리 방식 전환 창(켜져 있을 때 — 6단계 최종 검토)의 걸리는 시간
    # 줄(restart_cost.js)
    cost = {where.split(":")[1] for where, ko in texts if ko.startswith("진행 중인 대화·음성이 끊기고, 대화 모델을 다시 불러오는 데")}
    assert cost == {"restartDialog", "offerRestartDialog", "loadRestartDialog", "modeDialog"}, cost
    problems += [p for k in keys for p in _check("web/dialog.js", k)]
    for where, ko in texts:
        problems += _check(where, ko)
        if "관리 서버" in ko or "management server" in EN.get(ko, "").lower():
            problems.append(f"{where}: '관리 서버' — 용어 사전은 '관리 패널'·'서버'만: {ko!r}")
    assert not problems, "\n".join(problems)


# 다른 패널 안 창(계획 6) — 진단 묶음 미리보기(tabs/monitoring/diag_bundle.js — modal.js의 창에 그린다)와 파일 고르기(filepicker.js)는 확인·입력 창이
# 아니지만 같은 패널 안 창이라 같은 규칙으로 본다(홈 게이트가 '패널 안 창 단계에서 다시 본다'고 미뤄 둔 것). 모듈을 통째로 — 한국어·영어.
OTHER_WINDOW_FILES = ("modal.js", "filepicker.js", "tabs/monitoring/diag_bundle.js")


def test_other_panel_windows_have_no_dev_terms():
    """진단 묶음 미리보기·파일 고르기 창(스펙 2026-10-13 control-panel-ui §5-1·§9-1)의 고정 문구에 금지어가 없다 — 한국어·영어(예전 미리보기의
    '접속 토큰' → 용어 사전의 '접속 코드'). 확인·입력 창 게이트와 같이 '관리 서버'(영어 'management server' — 용어 사전은 '관리 패널'·'서버'만,
    금지어 규칙에는 없다)도 잡는다(계획 6 Task 7 검토 수정). 미리보기 창에 그대로 펼쳐 보이는 진단 묶음 README.txt의 글도(파일 이름은 빼고 —
    계획 6 마무리)."""
    problems = []
    for rel in OTHER_WINDOW_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
        problems += [f"web/{rel}: '관리 서버' — 용어 사전은 '관리 패널'·'서버'만: {k!r}" for k in keys
                     if "관리 서버" in k or "management server" in EN.get(k, "").lower()]
    assert not problems, "\n".join(problems)
    # 파일 고르기 창의 열 수 없는 폴더 한 줄(서버 404 본문과 같은 문장 — 기본 화면에 그대로 보인다)도 이 검사에 든다
    fp = SCAN.scan_js("OpenMascotAI_Server/Ui/web/js/filepicker.js", (WEB_JS / "filepicker.js").read_text(encoding="utf-8"))
    assert "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요" in {key.ko for key in fp.keys}
    # 진단 묶음의 README.txt(Core/manager/diag_bundle.py README_TEXT)도 — 미리보기 창에서 파일 이름을 누르면 그대로 펼쳐 보이는 글이다(계획 6
    # 마무리: 예전에는 '접속 토큰'·'DB 상태'·'데이터베이스'·'llama.cpp'·'LLM 로그'·'음성 합성'으로 바로 위 미리보기 안내의 '접속 코드'와 다른 말을
    # 했다). 개발자가 찾는 파일 이름(system.json 등)은 그대로 두므로 걷어 내고 본다. 한국어 부분은 한국어 규칙, 영어 부분은 영어 규칙으로 —
    # 금지어 규칙에 없는 '관리 서버'·'데이터베이스'(영어 'management server'·'database')도 잡는다
    from Core.manager import diag_bundle
    head, english = diag_bundle.README_TEXT.split("[English]")
    korean = head.split("[한국어]")[1]
    assert len(korean.splitlines()) > 8 and len(english.splitlines()) > 8, "README 두 부분을 못 찾음 — 머리 표시 확인"
    for lang, part in (("ko", korean), ("en", english)):
        prose = re.sub(r"\b\w+\.(?:json|txt)\b", "", part)
        problems += [GATE.format_violation(v) for v in GATE.find_violations(prose, lang, TERMS, "diag_bundle/README.txt")]
        problems += [f"diag_bundle/README.txt [{lang}]: {word!r} — 용어 사전의 말로(관리 패널·서버·데이터)" for word in
                     ("관리 서버", "데이터베이스", "management server", "database") if word in prose.lower()]
    assert not problems, "\n".join(problems)



# ── 저장 방식(스펙 2026-10-13 control-panel-ui §5-2 — 계획 7) — [설정 적용]·탭 점·떠날 때·새로 읽을 때의 글 ──────────────────────────
# main.js(설정 적용 결과·막힌 칸 알림과 창·탭 점 풍선·떠날 때와 종료 창)와 reload.js(새로 읽는 창의 '사라지는 것' 줄)는 통째로 본다.
# 저장하지 않은 입력의 이름(js/unsaved.js에 등록하는 글)은 그 탭 모듈(기억·캐릭터 — 위 CHARACTER_MEMORY_WEB_FILES)에 있다.
SAVE_MODEL_WEB_FILES = ("main.js", "reload.js")


def test_save_model_strings_have_no_dev_terms():
    """[설정 적용]·탭 점·저장하지 않은 입력·새로 읽기의 글(스펙 2026-10-13 control-panel-ui §5-2)에 금지어가 없다 — 한국어·영어."""
    problems = []
    for rel in SAVE_MODEL_WEB_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    assert not problems, "\n".join(problems)



# ── 받기 안내는 다운로드 탭의 줄 이름 그대로(스펙 2026-10-13 control-panel-ui §4-3 — 계획 8) ─────────────────────────────────
# 다운로드 탭 줄 이름은 쉬운 이름('대화 엔진 (NVIDIA 전용, 선택)'·'목소리 엔진'·'소리 변환 도구')이고 원래 이름(llama.cpp·GptSoVits·FFmpeg)은 줄의
# '▸ 자세히'에만 있다 — "다운로드 탭에서 llama.cpp (CUDA)를 받으세요"는 그 탭에서 찾을 수 없는 이름을 가리킨다.
_OLD_ROW_NAMES = ("llama.cpp (CUDA)를", "llama.cpp (Vulkan)을", "GptSoVits를", "FFmpeg를")


def test_download_advice_names_the_rows_as_shown():
    """서버 문구(화면·로그)가 다운로드 탭에서 받으라고 할 때는 그 탭에 보이는 줄 이름을 쓴다 — 원래 엔진 이름이 아니라. 따옴표로 짚은 줄
    이름("'목소리 엔진'을 받으세요")은 다운로드 탭이 실제로 보이는 이름(js/essentials.js ESSENTIAL_NAMES — 필수 파일 줄 이름 표)과 같아야 한다
    (8단계 검토 — 옛 이름을 막기만 하면 틀린 새 이름은 지나갔다)."""
    names = set(re.findall(r'^\s+\w+: "([^"]+)", // loc-key$', (WEB_JS / "essentials.js").read_text(encoding="utf-8"), re.M))
    assert len(names) >= 7, f"필수 파일 줄 이름을 거의 못 읽음 — essentials.js 표 모양 확인: {names}"
    problems, named = [], 0
    for path in sorted((SERVER_DIR / "Core").rglob("*.py")):
        for line, text in _string_literals(path):
            if "다운로드 탭" not in text:
                continue
            where = f"{path.relative_to(SERVER_DIR).as_posix()}:{line}"
            problems += [f"{where}: {old!r} — {text[:70]!r}" for old in _OLD_ROW_NAMES if old in text]
            for row in re.findall(r"'([^']+)'(?:을|를) 받", text):
                named += 1
                if row not in names:
                    problems.append(f"{where}: 다운로드 탭에 없는 줄 이름 {row!r} — essentials.js 이름 중 하나로({sorted(names)})")
    assert not problems, "\n".join(problems)
    assert named >= 4, f"따옴표로 짚은 줄 이름을 {named}개밖에 못 찾음 — '…'을 받으세요 모양 확인"



# ── 기본 화면 풍선 도움말(title — 스펙 2026-10-13 control-panel-ui §9-1, 계획 8) ─────────────────────────────────────────────────
# 위 조각 게이트들은 풍선(title 속성)을 뺐다 — 수집기도 풍선은 읽지 않는다. 풍선도 기본 화면 글이다: 같은 기본 화면 조각(TAB_WEB_SLICES·
# DOWNLOADS_DEVICES_SLICES)의 title="${t(…)}"(원문이나 같은 파일의 // loc-key 상수)와 index.html의 고정 title(사이드바·머리·알림 — 모두 기본
# 화면)을 한국어·영어로 본다. 폴더 이름(Models/LLM — 탐색기에 그대로 보이는 이름)은 빼고 본다. 고급 카드의 풍선은 기술 이름을 그대로 둔다.
_TOOLTIP = re.compile(r'title="\$\{t\(("(?:[^"\\]|\\.)*"|[A-Z_]+)[^}]*\)\}"')
_FOLDER_NAMES = re.compile(r"Models/LLM/?")


def _check_tooltip(where: str, ko: str) -> list:
    """풍선 하나의 문제 — 폴더 이름을 뺀 한국어 원문과 영어 번역의 금지어, 빠진 번역."""
    en = EN.get(ko, "")
    found = GATE.find_violations(_FOLDER_NAMES.sub("", ko), "ko", TERMS, where)
    if en:
        found += GATE.find_violations(_FOLDER_NAMES.sub("", en), "en", TERMS, where)
    missing = [] if en or not _HANGUL.search(ko) else [f"{where} [en] 번역 없음: {ko!r}"]
    return [GATE.format_violation(v) for v in found] + missing


def test_basic_view_tooltips_have_no_dev_terms():
    """기본 화면 조각과 index.html의 풍선 도움말에 금지어가 없다 — 한국어·영어(계획 8, 관리 패널 5a 후속 '풍선 문구 게이트'). 대화 모델
    카드의 풍선이 파일 형식(GGUF·mmproj·.lora.gguf 이름 규칙)을 말하던 것을 막는다 — 빠진 파일은 고급 요약 줄, 말투 파일 이름 규칙은 다운로드 탭
    그 줄의 '▸ 자세히'에 있다."""
    problems, seen = [], 0
    for rel, start, end in TAB_WEB_SLICES + DOWNLOADS_DEVICES_SLICES:
        src = (WEB_JS / rel).read_text(encoding="utf-8")
        i = src.index(start)
        part = src[i:src.index(end, i + len(start)) if end else len(src)]
        for m in _TOOLTIP.finditer(part):
            raw = m.group(1)
            if raw.startswith('"'):
                ko = json.loads(raw)
            else:
                c = re.search(r'^(?:export )?const %s =\s*"((?:[^"\\]|\\.)*)"; // loc-key' % raw, src, re.M)
                assert c, f"{rel}: 풍선 상수 {raw}를 못 찾음 — // loc-key 정의인지 확인"
                ko = json.loads('"' + c.group(1) + '"')
            seen += 1
            problems += _check_tooltip(f"web/{rel} title", ko)
    html = (SERVER_DIR / "Ui" / "web" / "index.html").read_text(encoding="utf-8")
    for ko in re.findall(r'\stitle="([^"$]+)"', html):
        seen += 1
        problems += _check_tooltip("web/index.html title", ko)
    assert seen >= 10, f"풍선을 {seen}개밖에 못 찾음 — 조각 표시·정규식 확인"
    assert not problems, "\n".join(problems)


def test_english_copy_leftovers():
    """영어 문장 다듬기(계획 8 — 관리 패널 5b·5c 후속): 직접 받은 모델은 "you downloaded yourself"(예전 "you got yourself"), 대시 뒤에 오는
    데이터 탭 행 삭제 안내는 소문자로 시작한다(같은 자리의 "press [Reset server settings] …"와 같게 — 예전 "Delete them in …")."""
    assert not [e["ko"] for e in _ENTRIES if "got yourself" in e["en"]]
    from Core.manager import db_service
    guides = {str(v) for v in db_service._BROWSE_DELETE_GUIDE.values()}
    assert len(guides) >= 4
    for ko in guides:
        en = EN.get(ko, "")
        assert en and en[0].islower(), f"{ko!r} → {en!r}: 대시 뒤에 이어지는 말은 소문자로"


def test_about_intro_does_not_repeat_the_banner():
    """정보 탭 소개 줄은 바로 위 배너 그림의 슬로건(docs/brand/generate.py TAGLINE_SERVER_*)을 되풀이하지 않는다(계획 8, 관리 패널 5d 후속) —
    배너가 '무엇인지'를 말하고 소개 줄은 '무엇을 맡는지·어디서 처리하는지'를 말한다."""
    html = (SERVER_DIR / "Ui" / "web" / "index.html").read_text(encoding="utf-8")
    start = html.index('<section id="tab-about"')
    basic = html[start:html.index('<details class="fold" id="about-libs" data-detail>', start)]
    intro = [text for _, text in SCAN.scan_html_texts(basic) if "외부 서비스" in text]
    assert len(intro) == 1, intro
    brand = (REPO_DIR / "docs" / "brand" / "generate.py").read_text(encoding="utf-8")
    for name, lang in (("TAGLINE_SERVER_KO", "ko"), ("TAGLINE_SERVER_EN", "en")):
        tagline = re.search(r'^%s = "([^"]*)"$' % name, brand, re.M).group(1)
        text = intro[0] if lang == "ko" else EN.get(intro[0], "")
        assert text, "소개 줄의 영어 번역이 없다"
        for half in tagline.split(" · "):
            head = " ".join(half.split()[:3])
            assert head not in text, f"{name}: 소개 줄이 배너의 {head!r}를 되풀이 — {text!r}"
