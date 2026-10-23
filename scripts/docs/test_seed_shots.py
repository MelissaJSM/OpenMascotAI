# 설명서 촬영 상태(seed_shots.py)와 문서 촬영용 관리 서버(run_manager.py)의 순수 쪽 테스트 — 데이터 파일을 만들지 않고 관리 서버도 띄우지
# 않는다. 서버 쪽 값(기억 분류 차례·프로필 이름 상한·컨셉 재료 칸)은 소스 글로 대조하고, 진단 규칙만 모듈을 불러 돌린다
# (Core/runtime/failure_diagnosis — 설정·데이터 파일을 읽지 않는 모듈. server_config를 부르는 모듈은 불러오는 순간 실제 data/를 읽으므로
# 부르지 않는다).
import importlib
import re
import sys
from pathlib import Path

import seed_shots as seed
import shoot_server as s

ROOT = Path(__file__).resolve().parents[2]
SERVER = ROOT / "OpenMascotAI_Server"
DOCS = Path(__file__).resolve().parent


def _source(rel: str) -> str:
    return (SERVER / rel).read_text(encoding="utf-8")


def test_refuses_the_real_repo_and_used_data(tmp_path):
    copy = tmp_path / "copy"
    (copy / "OpenMascotAI_Server" / "data").mkdir(parents=True)
    assert seed.refuse_reason(str(copy)) is None
    (copy / "OpenMascotAI_Server" / "data" / "lucia.db").write_bytes(b"")
    assert "lucia.db" in seed.refuse_reason(str(copy))
    repo = tmp_path / "repo"
    (repo / ".git").mkdir(parents=True)
    assert "git" in seed.refuse_reason(str(repo))


def test_examples_line_up_with_the_shooter_masks():
    """기억·대화 제목·직접 남기는 기억은 촬영 도구가 바꿔 넣는 예시 그 글이다(가려도 그대로) — 언어마다 기억 셋·대화 셋·캐릭터 둘이고,
    대화는 최근 것부터(첫째가 '지금 대화')."""
    assert set(seed.EXAMPLES) == {"ko", "en"}
    for lang, ex in seed.EXAMPLES.items():
        assert len(s.MEMORY_SAMPLES[lang]) == len(seed.FACT_CATEGORIES) == 3
        assert len(s.SESSION_SAMPLES[lang]) == len(ex["conversations"]) == 3
        assert lang in s.NOTE_SAMPLES
        minutes = [ago for ago, _ in ex["conversations"]]
        assert minutes == sorted(minutes) and len(set(minutes)) == len(minutes), lang
        names = [c["name"] for c in ex["characters"]]
        assert len(names) == 2 and len(set(names)) == 2, lang


def test_fact_categories_follow_the_memory_list_order():
    """기억 목록은 분류 차례로 보인다(Core/memory/facts.FACT_CATEGORIES) — 예시의 분류가 그 차례여야 가린 글(MEMORY_SAMPLES)과 분류가 맞는다."""
    order = re.search(r"^FACT_CATEGORIES = \(([^)]*)\)", _source("Core/memory/facts.py"), re.MULTILINE).group(1)
    server_order = re.findall(r'"([a-z]+)"', order)
    positions = [server_order.index(category) for category in seed.FACT_CATEGORIES]
    assert positions == sorted(positions)


def test_characters_use_basic_material_fields_and_valid_profile_names():
    """컨셉 재료는 캐릭터 탭 기본 화면의 칸(character.js MATERIAL_BASIC)만 — 값이 든 '▸ 더 자세히 적기'는 저절로 펼쳐진다. 프로필 이름은
    서버 상한(profile_service.PROFILE_NAME_MAX) 안."""
    basic = re.search(r"const MATERIAL_BASIC = \[([^\]]*)\]", _source("Ui/web/js/tabs/character.js")).group(1)
    keys = set(re.findall(r'"([a-z_]+)"', basic))
    limit = int(re.search(r"^PROFILE_NAME_MAX = (\d+)", _source("Core/manager/profile_service.py"), re.MULTILINE).group(1))
    for lang, ex in seed.EXAMPLES.items():
        for character in ex["characters"]:
            assert set(character["material"]) <= keys, (lang, character["name"])
            assert character["concept"].strip() and 0 < len(character["profile"]) <= limit, (lang, character["name"])


def test_problems_read_as_their_name_with_a_jump_button():
    """문제 카드의 진단은 서버의 진단 규칙이 그 이름으로 읽고, 카드에 바로 가기 버튼(탭)이 보인다. 줄은 경로 없는 지어낸 줄이다."""
    if str(SERVER) not in sys.path:
        sys.path.insert(0, str(SERVER))
    diagnosis = importlib.import_module("Core.runtime.failure_diagnosis")
    for name, (server, code, lines) in seed.PROBLEMS.items():
        result = diagnosis.diagnose(server, code, list(lines))
        assert result.code == name, f"{name}: 진단 규칙이 {result.code}(으)로 읽는다"
        assert result.action and result.action["kind"] == "tab", name
        assert not any(re.search(r"[A-Za-z]:[\\/]|/Users/|/home/", line) for line in lines), name


def test_run_manager_is_a_quiet_docs_server():
    """문서 촬영용 관리 서버는 기동 점검(자동 시작·업데이트 확인·하루 백업)을 돌지 않고 서버를 켜지 않으며, 실제 관리 패널(3990~4009)·서버
    포트와 겹치지 않는 포트를 쓴다 — 촬영 도구의 기본 주소와 같다. 문제 카드는 PROBLEMS의 이름으로만."""
    text = (DOCS / "run_manager.py").read_text(encoding="utf-8")
    assert "create_app(run_startup_checks=False)" in text
    for forbidden in ("supervisor.start", "/api/server/start", "maybe_auto_start"):
        assert forbidden not in text, forbidden
    port = int(re.search(r"^DOCS_PORT = (\d+)", text, re.MULTILINE).group(1))
    assert not 3990 <= port <= 4009 and port not in (3545, 3546, 3982, 3983, 4595)
    assert s.DEFAULT_BASE_URL == f"http://127.0.0.1:{port}"
    assert "from seed_shots import PROBLEMS" in text and "choices=sorted(PROBLEMS)" in text
