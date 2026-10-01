# ──────────────────────────────────────────────────────────────────────────────
# devtools/eval/isolation.py
# 실측 도구 공통 DB 격리 — 실 DB(server_config.DB_PATH)를 새 임시 폴더로 복사하고 DB_PATH를 그 사본으로 바꾼 뒤 설정을 다시 읽는다.
# 프로세스가 끝날 때(atexit) 그 폴더를 통째로 지운다 — 사본에는 대화 기록이 들어 있고, 로그 초기화 직전 자동 백업(backups/)도
# 같은 폴더에 생기므로 남기지 않는다(S9 검토). 쓰는 곳: web_autosearch_battery·history_replay_probe·new_tools_probe.
# EN: Shared DB isolation for the eval tools — copies the real DB into a fresh temp folder, points DB_PATH at the copy and
#     reloads settings; the whole folder (copy plus any pre-reset auto backup) is removed when the process exits.
# ──────────────────────────────────────────────────────────────────────────────
import atexit
import os
import shutil
import tempfile

import Core.runtime.server_config as server_config


def remove_dir(path: str) -> None:
    """임시 폴더를 통째로 지운다 — 없거나 잠겨 있어도 예외를 내지 않는다(종료 중에 불린다)."""
    shutil.rmtree(path, ignore_errors=True)


def isolated_db(prefix: str) -> str:
    """실 DB를 prefix로 시작하는 새 임시 폴더에 복사하고 DB_PATH를 사본으로 바꿔 다시 읽는다 → 사본 경로.
    폴더 삭제는 atexit에 맡긴다(실측 도중 DB 연결이 열려 있을 수 있어 바로 지우지 않는다)."""
    tmp = tempfile.mkdtemp(prefix=prefix)
    atexit.register(remove_dir, tmp)
    dst = os.path.join(tmp, os.path.basename(server_config.DB_PATH))
    shutil.copy2(server_config.DB_PATH, dst)
    server_config.DB_PATH = dst
    server_config.reload()
    return dst
