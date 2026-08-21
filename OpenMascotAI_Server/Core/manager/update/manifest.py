"""release-manifest.json — 릴리스 zip에 동봉되는 파일 목록(경로·sha256·크기)과 적용 계획.

규칙(스펙 §1): 매니페스트의 파일만 덮어쓰고, 이전 매니페스트에만 있던 파일만 지운다. 사용자 데이터·런타임
자산(`FORBIDDEN_*`)은 zip에 들어 있어도 쓰지 않고, 삭제 후보에서도 뺀다. 표준 라이브러리만 사용(적용기에서도 쓴다).

불가침 판정(`is_forbidden`)은 대소문자를 구분하지 않는다(윈도우 파일시스템 기준). 사용자 설정 규칙
(`config*.json`, `*.migrated`, `mysqldata.sql`)은 서버 루트에 있는 파일에만 적용한다 — `Core/.../config_schema.json`
처럼 하위 경로에 있는 동명 파일은 정상적으로 갱신되어야 한다."""
import fnmatch
import hashlib
import json
import os
from dataclasses import dataclass, field

MANIFEST_NAME = "release-manifest.json"

FORBIDDEN_PREFIXES = ("Lib/", "Models/", "data/", "venv/", ".venv/", "audio_files/", "temp_images/", "_update/")
_FORBIDDEN_PREFIXES_CF = tuple(p.casefold() for p in FORBIDDEN_PREFIXES)
FORBIDDEN_FILES = ("mysqldata.sql",)
_FORBIDDEN_FILES_CF = tuple(f.casefold() for f in FORBIDDEN_FILES)
FORBIDDEN_GLOBS = ("config*.json", "*.migrated")
_FORBIDDEN_GLOBS_CF = tuple(g.casefold() for g in FORBIDDEN_GLOBS)


def normalize(rel: str) -> str:
    return (rel or "").replace("\\", "/").lstrip("/")


def is_safe_rel(rel: str) -> bool:
    """stage/root 밖으로 나갈 수 없는 상대경로인가 — '..' 세그먼트·절대경로·드라이브 거부."""
    if not rel:
        return False
    n = (rel or "").replace("\\", "/")
    if n.startswith("/") or ":" in n:
        return False
    return all(seg != ".." for seg in n.split("/"))


def is_forbidden(rel: str) -> bool:
    n = normalize(rel).casefold()
    if any(n.startswith(p) for p in _FORBIDDEN_PREFIXES_CF):
        return True
    if any(n == p.rstrip("/") for p in _FORBIDDEN_PREFIXES_CF):
        return True
    if "__pycache__/" in n:
        return True
    if "/" not in n:
        if n in _FORBIDDEN_FILES_CF:
            return True
        if any(fnmatch.fnmatchcase(n, g) for g in _FORBIDDEN_GLOBS_CF):
            return True
    return False


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def sha256_file(path: str) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def build(root: str, rel_files, version: str) -> dict:
    files = []
    for rel in sorted(normalize(r) for r in rel_files):
        p = os.path.join(root, *rel.split("/"))
        files.append({"path": rel, "sha256": sha256_file(p), "size": os.path.getsize(p)})
    return {"version": version, "files": files}


def save(path: str, manifest: dict) -> None:
    with open(path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)


def load(path: str):
    if not os.path.isfile(path):
        return None
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def verify_stage(stage_dir: str, manifest: dict) -> list[str]:
    """stage의 실파일이 매니페스트와 맞는지 — 오류 문구 목록(비면 OK)."""
    errors = []
    for entry in manifest.get("files") or []:
        rel = normalize(entry.get("path", ""))
        if not is_safe_rel(rel):
            errors.append(f"안전하지 않은 경로: {rel}"); continue
        if is_forbidden(rel):
            errors.append(f"불가침 경로가 매니페스트에 있음: {rel}"); continue
        p = os.path.join(stage_dir, *rel.split("/"))
        if not os.path.isfile(p):
            errors.append(f"파일 없음: {rel}"); continue
        if sha256_file(p) != (entry.get("sha256") or "").lower():
            errors.append(f"sha256 불일치: {rel}")
    return errors


@dataclass
class Plan:
    overwrite: list = field(default_factory=list)
    delete: list = field(default_factory=list)


def plan(old_manifest, new_manifest) -> Plan:
    new_paths = list(dict.fromkeys(normalize(f.get("path", "")) for f in (new_manifest.get("files") or [])))
    new_set = set(new_paths)
    p = Plan(overwrite=[r for r in new_paths if is_safe_rel(r) and not is_forbidden(r)])
    if old_manifest:
        for f in old_manifest.get("files") or []:
            rel = normalize(f.get("path", ""))
            if rel and rel not in new_set and is_safe_rel(rel) and not is_forbidden(rel):
                p.delete.append(rel)
    return p
