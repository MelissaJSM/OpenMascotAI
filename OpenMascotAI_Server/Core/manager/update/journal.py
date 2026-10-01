# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/update/journal.py
# 업데이트 적용 저널·결과 표식·중단 복구(보고서 D10) — 표준 라이브러리만(적용기가 새 requirements 설치 전에 쓴다).
# 적용기(applier.py, stage의 새 버전)가 덮어쓰기 전에 _update/journal.json(버전·쓰는 순서대로의 대상 목록·먼저 쓴
# 부트스트랩 목록·단계)을 쓰고, 끝까지 성공하거나 같은 프로세스 롤백을 마치면 _update/result.json({"result": "ok"|
# "rolled_back"})을 남긴다. 적용기 창을 닫거나 전원이 끊겨 결과 표식 없이 저널만 남으면 recover(root)가 백업에서 되돌린다 —
# 부르는 곳은 진입점(openmascotai.py, 관리 패널 import 전)과 다음에 뜨는 관리 패널(UpdateService.cleanup_leftovers).
# 되돌리는 순서는 쓴 순서의 역순(적용기 _rollback과 같게)이라 진입점이 맨 마지막에 돌아온다 — 복원이 도중에 끊겨도 복원 훅이
# 있는 새 진입점이 남아 다음 기동이 이어서 되돌린다.
# 설치본에 이 모듈이 없을 때(이 모듈을 처음 싣는 업데이트가 끊김) 진입점은 _update/stage/의 이 파일을 파일 경로로 직접
# 불러 쓴다 — 그때는 패키지 없이 바로 옆 manifest.py(같은 버전)를 불러 쓴다.
# 결과 표식이 없으면 백업을 지우지 않는다 — 복원에 실패한 파일이 있으면 표식 없이 남겨 다음 기동이 다시 시도한다.
# EN: Stdlib-only apply journal for the self-updater. The applier writes _update/journal.json (version, targets in write
#     order, bootstrap list, stage) before touching the install and _update/result.json when it finishes or fully rolls
#     back; recover(root) — called by the entry point before importing the panel and by the next panel start — restores
#     from _update/backup when a journal has no result marker, in reverse write order so the entry point comes back
#     last and an interrupted restore can be resumed. Loadable standalone from _update/stage.
# ──────────────────────────────────────────────────────────────────────────────
import json
import os
import shutil
from dataclasses import dataclass, field


def _load_sibling_manifest():
    """이 파일 바로 옆 manifest.py를 패키지 없이 불러온다 — 단독 파일로 불렸을 때(진입점이 _update/stage에서 직접 읽음)."""
    import importlib.util
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "manifest.py")
    spec = importlib.util.spec_from_file_location("omai_update_manifest_standalone", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


if __package__:          # 평소 — Core.manager.update 패키지로 불림
    from Core.manager.update import manifest as mf
else:                    # 단독 파일로 불림 — 같은 버전의 옆 파일을 쓴다(설치본의 옛 manifest와 섞지 않는다)
    mf = _load_sibling_manifest()

UPDATE_DIR = "_update"             # <root>/_update — 저널·결과 표식·백업이 놓이는 작업 폴더
JOURNAL_NAME = "journal.json"      # 적용 시작 기록 — 버전·대상 목록(쓰는 순서)·부트스트랩 목록·단계(files → pip)
RESULT_NAME = "result.json"        # 적용 결과 표식 — 이것이 있으면 저널은 끝난 기록이다
BACKUP_DIR = "backup"              # <root>/_update/backup — 덮어쓰기·삭제 전 원본(applier.BACKUP_DIR과 같은 이름)
RESULT_OK = "ok"                   # 끝까지 적용됨
RESULT_ROLLED_BACK = "rolled_back"  # 적용기가 같은 프로세스에서 전부 되돌림
RESULT_RESTORED = "restored"       # 다음 기동이 저널로 되돌림
_TMP_SUFFIX = ".tmp"
_RESTORE_TMP = ".restoretmp"       # 복원 복사의 임시 이름 — 끊겨도 원래 파일이 반쯤 덮이지 않게
_APPLY_TMP = ".updtmp"             # 적용기 덮어쓰기의 임시 이름(applier._write_file) — 끊긴 적용이 남길 수 있다


def journal_path(update_dir: str) -> str:
    """<update_dir>/journal.json 경로."""
    return os.path.join(update_dir, JOURNAL_NAME)


def result_path(update_dir: str) -> str:
    """<update_dir>/result.json 경로."""
    return os.path.join(update_dir, RESULT_NAME)


def _write_json(path: str, data: dict) -> None:
    """원자적 JSON 쓰기 — 임시 파일에 쓰고 디스크까지 내린(fsync) 뒤 os.replace. 전원이 끊겨도 반쯤 쓴 파일이 남지 않는다."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = path + _TMP_SUFFIX
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False)
        f.flush()
        os.fsync(f.fileno())
    os.replace(tmp, path)


def _read_json(path: str):
    """JSON 객체를 읽는다 — 없거나 깨졌거나 객체가 아니면 None."""
    try:
        with open(path, encoding="utf-8") as f:
            data = json.load(f)
    except (OSError, ValueError):
        return None
    return data if isinstance(data, dict) else None


def write_journal(update_dir: str, version, targets: list, stage: str = "files", bootstrap=None) -> None:
    """적용 저널을 쓴다.

    targets: 쓰는 순서대로의 [{"path": 매니페스트 상대경로, "op": "write"|"delete", "existed": 적용 전에 있었는가}].
    bootstrap: 나머지보다 먼저 쓰는 파일(진입점·복원 모듈) — 끊긴 설치본이 복원까지 갈 수 있게 한 순서 기록.
    """
    _write_json(journal_path(update_dir), {"version": version, "stage": stage, "targets": list(targets),
                                           "bootstrap": list(bootstrap or [])})


def set_stage(update_dir: str, stage: str) -> None:
    """저널의 단계만 바꾼다(files → pip) — 저널이 없으면 아무것도 하지 않는다."""
    data = read_journal(update_dir)
    if data is not None:
        data["stage"] = stage
        _write_json(journal_path(update_dir), data)


def read_journal(update_dir: str):
    """저널 dict 또는 None(없음·손상)."""
    return _read_json(journal_path(update_dir))


def write_result(update_dir: str, result: str, **extra) -> None:
    """결과 표식을 남긴다 — {"result": result, **extra}."""
    _write_json(result_path(update_dir), {"result": result, **extra})


def read_result(update_dir: str):
    """결과 표식 dict 또는 None(아직 끝나지 않았거나 끊긴 적용)."""
    return _read_json(result_path(update_dir))


def clear(update_dir: str) -> None:
    """이전 적용의 저널·결과 표식을 지운다 — 새 적용을 시작하기 전(적용기)."""
    for path in (journal_path(update_dir), result_path(update_dir)):
        try:
            os.remove(path)
        except OSError:
            pass


def _backup_files(backup: str) -> list:
    """백업 폴더 안 파일의 매니페스트식 상대경로 목록(임시 이름은 뺀다)."""
    out = []
    if not os.path.isdir(backup):
        return out
    for dirpath, _dirnames, filenames in os.walk(backup):
        for name in filenames:
            if name.endswith((_TMP_SUFFIX, ".bakpart")):
                continue
            rel = os.path.relpath(os.path.join(dirpath, name), backup)
            out.append(rel.replace(os.sep, "/"))
    return sorted(out)


def pending(update_dir: str) -> bool:
    """끝나지 않은 적용 기록이 있는가 — 결과 표식 없이 저널이 있거나 백업 파일이 남아 있다(복원 대상)."""
    if read_result(update_dir) is not None:
        return False
    return read_journal(update_dir) is not None or bool(_backup_files(os.path.join(update_dir, BACKUP_DIR)))


@dataclass
class Recovery:
    """recover() 결과 — restored: 백업에서 되돌린 파일 수, removed: 지운 새 파일 수, failed: "경로: 사유" 목록,
    stage: 끊긴 단계(files·pip, 저널이 없으면 unknown)."""
    restored: int = 0
    removed: int = 0
    failed: list = field(default_factory=list)
    stage: str = "unknown"


def _copy_back(src: str, dst: str) -> None:
    """백업 파일을 제자리로 — 임시 이름에 복사한 뒤 os.replace(끊겨도 원래 자리가 반쯤 덮이지 않는다)."""
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    tmp = dst + _RESTORE_TMP
    shutil.copy2(src, tmp)
    try:
        os.replace(tmp, dst)
    except OSError:
        try:
            os.remove(tmp)
        except OSError:
            pass
        raise


def _drop_temp_copies(dst: str) -> None:
    """대상 파일 옆의 반쯤 쓴 임시 복사본(적용기 .updtmp·끊긴 복원 .restoretmp)을 치운다 — 실패는 무시(다음에 다시)."""
    for suffix in (_APPLY_TMP, _RESTORE_TMP):
        try:
            if os.path.isfile(dst + suffix):
                os.remove(dst + suffix)
        except OSError:
            pass


def recover(root: str, update_dir: str | None = None):
    """결과 표식 없이 끊긴 적용을 백업에서 되돌린다 — 할 일이 없으면 None, 했으면 Recovery.

    root: 서버 설치 폴더. update_dir: 작업 폴더(기본 <root>/_update) — 진입점은 recover(root)만 부르면 된다.
    저널이 있으면 대상 목록 기준: 백업이 있는 파일은 백업으로(덮어쓴 파일·지운 파일 모두), 적용 전에 없던 파일(새 파일)은
    지우고, 백업이 없는 기존 파일은 아직 손대기 전이라 그대로 둔다. 대상 옆의 반쯤 쓴 임시 복사본(.updtmp·.restoretmp)도
    치운다. 순서는 대상 목록(쓴 순서)의 역순이다 — 맨 먼저 쓴 진입점이 맨 마지막에 돌아오므로, 복원이 도중에 끊겨도 복원 훅이
    있는 새 진입점이 남아 다음 기동이 이어서 되돌린다(이미 되돌린 파일을 다시 되돌려도 결과가 같다).
    저널이 없는데 백업 파일만 있으면(저널 이전 적용기가 끊김) 백업에 있는 원본만 되돌린다(쓴 순서를 몰라 이름 역순).
    안전하지 않거나 불가침인 경로(사용자 데이터 등)는 적용기와 같은 규칙으로 건너뛴다. 전부 되돌렸으면 결과 표식(restored)을
    남기고, 실패가 있으면 표식 없이 둬 백업이 지워지지 않게 한다.
    """
    update_dir = update_dir or os.path.join(root, UPDATE_DIR)
    if not os.path.isdir(update_dir) or read_result(update_dir) is not None:
        return None
    backup = os.path.join(update_dir, BACKUP_DIR)
    data = read_journal(update_dir)
    if data is None:
        files = _backup_files(backup)
        if not files:
            return None
        targets = [{"path": rel, "op": "write", "existed": True} for rel in files]
        rec = Recovery()
    else:
        targets = data.get("targets") or []
        rec = Recovery(stage=str(data.get("stage") or "unknown"))

    for target in reversed(targets):              # 쓴 순서의 역순 — 진입점이 맨 마지막(복원이 끊겨도 훅이 남는다)
        if not isinstance(target, dict):
            continue
        rel = mf.normalize(str(target.get("path") or ""))
        if not mf.is_safe_rel(rel) or mf.is_forbidden(rel):
            continue
        dst = os.path.join(root, *rel.split("/"))
        src = os.path.join(backup, *rel.split("/"))
        try:
            if os.path.isfile(src):
                _copy_back(src, dst)
                rec.restored += 1
            elif target.get("op") == "write" and not target.get("existed") and os.path.isfile(dst):
                os.remove(dst)                    # 새 버전에서 생긴 파일 — 옛 버전에는 없었다
                rec.removed += 1
        except OSError as e:
            rec.failed.append(f"{rel}: {e}")
        _drop_temp_copies(dst)

    if not rec.failed:
        write_result(update_dir, RESULT_RESTORED, restored=rec.restored, removed=rec.removed)
    return rec
