"""적용기 — stage(새 버전)를 root(설치본)에 적용한다. 표준 라이브러리만.

클라이언트 UpdateApplier와 같은 원칙: 구 프로세스 종료 대기 → 백업 → 교체·삭제 → (pip) → 검증 → 재기동,
실패 시 백업에서 전부 복원하고 구 버전을 띄운다. 프로세스 관련 호출(run/spawn/pid_alive/sleep)은 주입해
테스트에서 대체한다. 모든 단계를 log 콜백으로 남긴다(적용기는 _update/apply.log + 콘솔에 기록)."""
import os
import shutil
import subprocess
import time

from Core.manager.update import manifest as mf

EXIT_OK, EXIT_FAILED, EXIT_RELAUNCH_FAILED = 0, 1, 2
BACKUP_DIR = "backup"


def pid_alive(pid: int) -> bool:
    """프로세스 존재 확인. Windows에선 os.kill(pid, 0)이 TerminateProcess를 부르므로 절대 쓰지 않는다."""
    if pid <= 0:
        return False
    if os.name == "nt":
        import ctypes
        from ctypes import wintypes
        k = ctypes.WinDLL("kernel32", use_last_error=True)
        k.OpenProcess.argtypes = (wintypes.DWORD, wintypes.BOOL, wintypes.DWORD)
        k.OpenProcess.restype = wintypes.HANDLE
        k.GetExitCodeProcess.argtypes = (wintypes.HANDLE, ctypes.POINTER(wintypes.DWORD))
        k.GetExitCodeProcess.restype = wintypes.BOOL
        k.CloseHandle.argtypes = (wintypes.HANDLE,)
        k.CloseHandle.restype = wintypes.BOOL
        PROCESS_QUERY_LIMITED_INFORMATION, STILL_ACTIVE, ERROR_ACCESS_DENIED = 0x1000, 259, 5
        h = k.OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, False, pid)
        if not h:
            return ctypes.get_last_error() == ERROR_ACCESS_DENIED   # 접근 거부 = 살아 있음
        try:
            code = wintypes.DWORD()
            if not k.GetExitCodeProcess(h, ctypes.byref(code)):
                return True
            return code.value == STILL_ACTIVE
        finally:
            k.CloseHandle(h)
    try:
        os.kill(pid, 0)
        return True
    except ProcessLookupError:
        return False
    except PermissionError:
        return True


def spawn_detached(cmd, cwd) -> bool:
    """재기동용 — 새 콘솔(Windows)/새 세션(POSIX)으로 띄우고 핸들을 끊는다."""
    try:
        if os.name == "nt":
            subprocess.Popen(cmd, cwd=cwd, close_fds=True,
                             creationflags=subprocess.CREATE_NEW_CONSOLE | subprocess.CREATE_NEW_PROCESS_GROUP)
        else:
            subprocess.Popen(cmd, cwd=cwd, close_fds=True, start_new_session=True,
                             stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        return True
    except Exception:
        return False


class Applier:
    def __init__(self, root: str, stage: str, log, *, run=subprocess.call, spawn=spawn_detached,
                 pid_alive=pid_alive, sleep=time.sleep, exit_timeout: float = 30.0):
        self.root, self.stage, self.log = root, stage, log
        self._run, self._spawn, self._alive, self._sleep = run, spawn, pid_alive, sleep
        self.exit_timeout = exit_timeout
        self._backup = os.path.join(root, "_update", BACKUP_DIR)
        self._written: list[tuple[str, bool]] = []    # (rel, had_backup) — 적용 순서대로
        self._deleted: list[str] = []

    # ── 진입점 ──────────────────────────────────────────────────────────────
    def run_all(self, old_pid: int, python_exe: str) -> int:
        exe = os.path.join(self.root, "openmascotai.py")
        self.log(f"apply start root={self.root} stage={self.stage} pid={old_pid}")
        new_m = mf.load(os.path.join(self.stage, mf.MANIFEST_NAME))
        if not new_m or not os.path.isfile(os.path.join(self.stage, "openmascotai.py")):
            self.log("abort: stage에 release-manifest.json 또는 openmascotai.py 없음"); return EXIT_FAILED
        if not os.path.isfile(exe) or not os.path.isdir(os.path.join(self.root, "Core")):
            self.log("abort: root가 서버 폴더가 아님(openmascotai.py/Core 없음)"); return EXIT_FAILED
        if not self._wait_exit(old_pid):
            self.log(f"abort: pid {old_pid} 가 {self.exit_timeout}초 안에 종료되지 않음 — 손대지 않음"); return EXIT_FAILED
        try:
            self._apply(new_m, python_exe)
        except Exception as e:
            self.log(f"apply FAILED: {type(e).__name__}: {e}")
            failed = self._rollback()
            self.log("rolled back" if failed == 0 else f"rolled back (best effort, {failed} file(s) FAILED)")
            self.log("relaunch(old) " + ("ok" if self._spawn([python_exe, exe], self.root) else "FAILED"))
            return EXIT_FAILED
        self.log("apply ok")
        ok = self._spawn([python_exe, exe], self.root)
        self.log("relaunch " + ("ok" if ok else "FAILED"))
        return EXIT_OK if ok else EXIT_RELAUNCH_FAILED

    # ── 단계 ────────────────────────────────────────────────────────────────
    def _wait_exit(self, pid: int) -> bool:
        deadline = time.monotonic() + self.exit_timeout
        while self._alive(pid):
            if time.monotonic() >= deadline:
                return False
            self._sleep(0.2)
        return True

    def _apply(self, new_m: dict, python_exe: str):
        errors = mf.verify_stage(self.stage, new_m)
        if errors:
            raise RuntimeError("stage 검증 실패: " + "; ".join(errors[:5]))
        old_m = mf.load(os.path.join(self.root, mf.MANIFEST_NAME))
        p = mf.plan(old_m, new_m)
        shutil.rmtree(self._backup, ignore_errors=True)
        os.makedirs(self._backup, exist_ok=True)

        req_rel = "requirements.txt"
        req_before = self._sha_if_exists(os.path.join(self.root, req_rel))

        # 1) 덮어쓰기(임시 파일 → os.replace), 기존은 백업
        for rel in p.overwrite:
            self._write_file(rel, os.path.join(self.stage, *rel.split("/")))
        # 2) 이전 매니페스트에만 있던 파일 삭제(백업 후)
        for rel in p.delete:
            dst = self._abs(rel)
            if os.path.isfile(dst):
                self._backup_file(rel, dst); os.remove(dst); self._deleted.append(rel)
        # 3) 매니페스트 교체(백업 후)
        self._write_file(mf.MANIFEST_NAME, os.path.join(self.stage, mf.MANIFEST_NAME))
        # 4) __pycache__ 정리(코드 폴더만)
        for top in ("Core", "Ui", "scripts"):
            for dirpath, dirnames, _ in os.walk(os.path.join(self.root, top)):
                for d in list(dirnames):
                    if d == "__pycache__":
                        shutil.rmtree(os.path.join(dirpath, d), ignore_errors=True); dirnames.remove(d)
        self.log(f"overwrote {len(p.overwrite)} files, deleted {len(self._deleted)}")
        # 5) requirements 변경 시 pip
        req_after = self._sha_if_exists(os.path.join(self.root, req_rel))
        if req_after and req_after != req_before:
            cmd = [python_exe, "-m", "pip", "install", "-r", os.path.join(self.root, req_rel)]
            self.log("pip: " + " ".join(cmd))
            if self._run(cmd) != 0:
                raise RuntimeError("pip install 실패")
            self.log("pip ok")
        shutil.rmtree(self._backup, ignore_errors=True)

    def _rollback(self) -> int:
        """백업에서 전부 복원. 실패한 파일 수를 돌려준다(0 = 완전 복원)."""
        failed = 0
        for rel, had_backup in reversed(self._written):
            dst = self._abs(rel); b = os.path.join(self._backup, *rel.split("/"))
            try:
                if had_backup and os.path.isfile(b):
                    shutil.copy2(b, dst)
                elif not had_backup and os.path.isfile(dst):
                    os.remove(dst)
            except Exception as e:
                failed += 1; self.log(f"ROLLBACK {rel} FAILED: {e}")
        for rel in self._deleted:
            b = os.path.join(self._backup, *rel.split("/")); dst = self._abs(rel)
            try:
                os.makedirs(os.path.dirname(dst), exist_ok=True); shutil.copy2(b, dst)
            except Exception as e:
                failed += 1; self.log(f"ROLLBACK restore {rel} FAILED: {e}")
        shutil.rmtree(self._backup, ignore_errors=True)
        return failed

    # ── 유틸 ────────────────────────────────────────────────────────────────
    def _abs(self, rel: str) -> str:
        return os.path.join(self.root, *rel.split("/"))

    def _backup_file(self, rel: str, src: str):
        b = os.path.join(self._backup, *rel.split("/"))
        os.makedirs(os.path.dirname(b), exist_ok=True)
        shutil.copy2(src, b)

    def _write_file(self, rel: str, src: str):
        dst = self._abs(rel)
        had = os.path.isfile(dst)
        if had:
            self._backup_file(rel, dst)
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        self._written.append((rel, had))          # 복사 시도 전에 기록 — 반쯤 쓰인 파일도 롤백 대상
        tmp = dst + ".updtmp"
        shutil.copy2(src, tmp)
        os.replace(tmp, dst)

    @staticmethod
    def _sha_if_exists(path: str):
        return mf.sha256_file(path) if os.path.isfile(path) else None
