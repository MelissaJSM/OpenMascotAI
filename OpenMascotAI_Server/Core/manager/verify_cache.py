# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/verify_cache.py
# 받은 파일의 해시 확인 결과 기억 — 설치된 큰 모델(31B GGUF 수십 GB)을 [다운로드]를 누를 때마다 처음부터 다시 해시해
# "확인 중"으로 수십 초 묶이던 문제. 파일마다 (크기, 수정 시각 ns, 해시 종류) → 그때 계산한 해시를 기억해 두고, 크기와
# 수정 시각이 그대로면 다시 계산하지 않는다. 내용이 바뀌면 수정 시각이 달라지므로 다시 계산한다(손상본 걸러 내기는 그대로).
# 저장: 프로세스 메모리 + 그 파일들이 있는 폴더(잡의 저장 폴더)의 작은 JSON(CACHE_NAME) — data/(사용자 데이터) 밖, 모델 옆.
# 다시 만들 수 있는 캐시라 읽기·쓰기 실패는 경고 한 번 뒤 무시한다(확인이 다시 해시로 돌아갈 뿐).
# 부르는 곳: Core/manager/download_jobs(설치 확인 _verified_installed·받은 아카이브 확인·받으며 검증을 마친 파일).
# EN: Remembers verified file hashes keyed by (size, mtime_ns, digest kind) in memory and in a small JSON beside the
#     files (the job's folder, never data/), so re-checking an installed multi-GB model does not re-hash it every time.
# ──────────────────────────────────────────────────────────────────────────────
import json
import logging
import os
import threading
from typing import Optional

logger = logging.getLogger("system.manager.verify_cache")

CACHE_NAME = ".verified-hashes.json"     # 확인한 파일들이 있는 폴더에 하나
MAX_ENTRIES = 512                        # 폴더당 기억 상한 — 넘치면 가장 오래 쓴 것부터 버린다

_lock = threading.Lock()
_folders: dict = {}                      # 폴더 → {상대 경로: {"size", "mtime_ns", "kind", "digest"}}
_warned = False


def reset_for_tests() -> None:
    """메모리에 든 기억을 지운다(테스트용 — 다음 조회는 폴더의 파일에서 다시 읽는다)."""
    global _warned
    with _lock:
        _folders.clear()
        _warned = False


def _warn_once(what: str, err: Exception) -> None:
    """캐시 파일 읽기·쓰기 실패는 한 번만 알린다 — 확인은 다시 해시로 돌아갈 뿐 잡을 막지 않는다."""
    global _warned
    if not _warned:
        _warned = True
        logger.warning(f"⚠️ [다운로드] 해시 확인 기억을 {what}하지 못했습니다(다시 해시합니다): {err}")


def _entries(folder: str) -> dict:
    """(잠금 안에서) 폴더의 기억 — 처음이면 폴더의 JSON에서 읽는다(없거나 깨졌으면 빈 dict)."""
    key = os.path.normcase(os.path.abspath(folder))
    entries = _folders.get(key)
    if entries is None:
        entries = {}
        path = os.path.join(folder, CACHE_NAME)
        try:
            with open(path, encoding="utf-8") as f:
                data = json.load(f)
            if isinstance(data, dict) and isinstance(data.get("files"), dict):
                entries = {k: v for k, v in data["files"].items() if isinstance(v, dict)}
        except FileNotFoundError:
            pass
        except (OSError, ValueError) as e:
            _warn_once("읽기", e)   # loc-ignore — 로그
        _folders[key] = entries
    return entries


def _rel(folder: str, path: str) -> Optional[str]:
    """폴더 기준 상대 경로(키) — 폴더 밖 경로면 None."""
    try:
        rel = os.path.relpath(os.path.abspath(path), os.path.abspath(folder))
    except ValueError:              # 다른 드라이브
        return None
    return None if rel.startswith("..") else rel.replace(os.sep, "/")


def lookup(folder: str, path: str, kind: str) -> Optional[str]:
    """path의 kind 해시를 기억해 뒀고 그 뒤로 파일이 바뀌지 않았으면(크기·수정 시각 ns) 그 값, 아니면 None."""
    rel = _rel(folder, path)
    if rel is None:
        return None
    try:
        st = os.stat(path)
    except OSError:
        return None
    with _lock:
        entry = _entries(folder).get(rel)
    if (entry and entry.get("kind") == kind and entry.get("size") == st.st_size
            and entry.get("mtime_ns") == st.st_mtime_ns and isinstance(entry.get("digest"), str)):
        return entry["digest"]
    return None


def remember(folder: str, path: str, kind: str, digest: str) -> None:
    """방금 계산한(또는 받으며 검증을 마친) path의 해시를 지금 파일 상태(크기·수정 시각)와 함께 기억하고 폴더 파일에 쓴다."""
    rel = _rel(folder, path)
    if rel is None or not digest:
        return
    try:
        st = os.stat(path)
    except OSError:
        return
    with _lock:
        entries = _entries(folder)
        entries.pop(rel, None)
        entries[rel] = {"size": st.st_size, "mtime_ns": st.st_mtime_ns, "kind": kind, "digest": str(digest)}
        while len(entries) > MAX_ENTRIES:
            entries.pop(next(iter(entries)))
        target = os.path.join(folder, CACHE_NAME)
        tmp = target + ".tmp"
        try:
            with open(tmp, "w", encoding="utf-8") as f:
                json.dump({"v": 1, "files": entries}, f, ensure_ascii=False)
            os.replace(tmp, target)
        except OSError as e:
            _warn_once("저장", e)   # loc-ignore — 로그
