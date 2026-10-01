# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/update/applier.py
# 서버 자체 업데이트 적용기 — 관리 패널이 종료된 뒤 stage의 파일을 설치본에 옮기고 재기동한다.
# 진입점: scripts/apply_update.py(별도 프로세스, stage 안의 새 버전 모듈을 import)가 Applier.run_all을 부른다.
# lock_pid·pid_alive는 UpdateService가 "적용기가 아직 도는가" 판정에 재사용한다.
# 덮어쓰기 전에 _update/journal.json(버전·쓰는 순서대로의 대상 목록·단계)을 쓰고, 성공·롤백 완료 때 _update/result.json을
# 남긴다 — 창을 닫거나 전원이 끊겨 결과 표식이 없으면 다음 기동이 저널로 백업에서 되돌린다(보고서 D10, journal.py).
# 진입점·복원 모듈(BOOTSTRAP_FIRST)을 먼저 써서, 어디서 끊겨도 진입점이 import 전에 복원을 부를 수 있게 한다.
# EN: Stdlib-only applier run as a detached process by scripts/apply_update.py after the manager exits:
#     waits for the old pid, backs up, overwrites/deletes per the manifest plan, runs pip if requirements
#     changed, and relaunches — rolling back from the backup on any failure. A journal written before the first
#     overwrite and a result marker written at the end let the next panel start restore an interrupted apply.
# ──────────────────────────────────────────────────────────────────────────────
"""적용기 — stage(새 버전)를 root(설치본)에 적용한다. 표준 라이브러리만.

클라이언트 UpdateApplier와 같은 원칙: 구 프로세스 종료 대기 → 백업 → 저널 → 교체·삭제 → (pip) → 결과 표식 → 재기동,
실패 시 백업에서 전부 복원하고 구 버전을 띄운다. 프로세스 관련 호출(run/spawn/pid_alive/sleep)은 주입해
테스트에서 대체한다. 모든 단계를 log 콜백으로 남긴다(적용기는 _update/apply.log + 콘솔에 기록).
동시 실행 방지를 위해 run_all 동안 _update/apply.lock(pid)을 쥔다 — 이미 다른 적용기가 살아 있으면
아무것도 손대지 않고 즉시 실패한다. 결과 표식(ok·rolled_back)을 남기기 전에는 백업을 지우지 않는다."""
import os
import shutil
import subprocess
import time

from Core.manager.update import journal
from Core.manager.update import manifest as mf

# run_all 종료 코드 — 0 성공·재기동 OK, 1 적용 실패(롤백·구 버전 재기동 시도), 2 적용은 됐으나 재기동 실패.
EXIT_OK, EXIT_FAILED, EXIT_RELAUNCH_FAILED = 0, 1, 2
# <root>/_update/backup — 덮어쓰기·삭제 전 원본 보관(결과 표식을 남긴 뒤 삭제).
BACKUP_DIR = journal.BACKUP_DIR
# <root>/_update/apply.lock — 적용기 pid(동시 실행 방지·서비스의 "실행 중" 판정).
LOCK_NAME = "apply.lock"
# 적용 전후 sha 비교로 pip 재설치 필요 여부를 정한다.
REQ_REL = "requirements.txt"
# 나머지보다 먼저 쓰는 부트스트랩 파일 — 진입점(이 파일이 import 전에 저널 복원을 부른다)과 복원에 필요한 모듈.
# 매니페스트(경로 이름) 순서로 쓰면 새 모듈을 가져오는 파일이 그 모듈보다 먼저 덮여, 그 사이에 끊긴 설치본은 import가 안 돼
# 복원할 기회가 없다(보고서 D10). 나머지는 패키지 __init__.py까지 매니페스트 순서다 — __init__.py를 앞당기면 그것이 가져오는
# 새 모듈을 쓸 때까지 그 패키지 import가 깨진 채로 남는다(진입점이 복원 전에 지나는 Core.runtime이면 복원 전에 죽는다).
BOOTSTRAP_FIRST = ("openmascotai.py", "Core/manager/update/manifest.py", "Core/manager/update/journal.py")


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


def _pid_reused(pid: int, since: float) -> bool:
    """잠금의 pid를 since(잠금 파일 수정 시각) 뒤에 시작한 다른 프로세스가 물려받았는가 — 공용 헬퍼
    Core.runtime.process_utils.pid_started_after(psutil 시작 시각). 적용기는 표준 라이브러리만으로도 돌아야 하므로 헬퍼를
    불러오지 못하면(옛 설치본 등) 판단하지 않고 False — 예전처럼 생존만 본다."""
    try:
        from Core.runtime.process_utils import pid_started_after
    except Exception:
        return False
    return pid_started_after(pid, since)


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


def run_streaming(cmd, on_line) -> int:
    """cmd를 실행하며 표준출력/표준에러를 한 줄씩 on_line(line)으로 넘기고, 끝나면 종료 코드를 돌려준다
    (pip 진행 상황을 실시간으로 log에 남기기 위함 — 줄바꿈 문자는 제거해서 넘긴다)."""
    proc = subprocess.Popen(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                             text=True, encoding="utf-8", errors="replace")
    try:
        for line in proc.stdout:
            on_line(line.rstrip("\n"))
    finally:
        proc.stdout.close()
    return proc.wait()


def lock_pid(root: str):
    """<root>/_update/apply.lock에 적힌 pid를 돌려준다(파일이 없거나 못 읽으면 None).
    서비스 쪽에서 '지금 적용기가 실행 중인가'를 확인할 때 쓴다."""
    try:
        with open(os.path.join(root, "_update", LOCK_NAME), encoding="utf-8") as f:
            return int(f.read().strip())
    except (OSError, ValueError):
        return None


class Applier:
    """한 번의 업데이트 적용을 수행하는 객체 — run_all이 유일한 진입점이고 인스턴스는 재사용하지 않는다.

    _written/_deleted에 적용 순서를 기록해 두었다가 실패 시 _rollback이 역순으로 되돌린다.
    """
    def __init__(self, root: str, stage: str, log, *, run=run_streaming, spawn=spawn_detached,
                 pid_alive=pid_alive, sleep=time.sleep, exit_timeout: float = 120.0):
        """root: 설치본, stage: 검증된 새 버전 폴더, log: 한 줄 문자열 콜백.

        run/spawn/pid_alive/sleep은 테스트 주입점. exit_timeout: 구 관리 패널 종료를 기다리는 최대 초.
        """
        self.root, self.stage, self.log = root, stage, log
        self._run, self._spawn, self._alive, self._sleep = run, spawn, pid_alive, sleep
        self.exit_timeout = exit_timeout
        self._update_dir = os.path.join(root, "_update")   # 저널·결과 표식·백업·잠금이 놓이는 작업 폴더
        self._backup = os.path.join(root, "_update", BACKUP_DIR)
        self._lock_path = os.path.join(root, "_update", LOCK_NAME)
        self._req_changed = False
        self._written: list[tuple[str, bool]] = []    # (rel, had_backup) — 적용 순서대로
        self._deleted: list[str] = []

    # ── 진입점 ──────────────────────────────────────────────────────────────
    def run_all(self, old_pid: int, python_exe: str) -> int:
        """전체 절차를 실행하고 EXIT_* 코드를 돌려준다(예외를 밖으로 내지 않는다).

        old_pid: 종료를 기다릴 구 관리 패널 pid. python_exe: pip·재기동에 쓸 인터프리터.
        사전 검사(다른 적용기·stage/root 구성·구 프로세스 종료)에서 걸리면 파일을 하나도 건드리지 않고 EXIT_FAILED.
        _apply 실패 시 롤백 → (requirements가 바뀌었으면) 구 requirements 재설치 → 구 버전 재기동.
        """
        exe = os.path.join(self.root, "openmascotai.py")
        self.log(f"apply start root={self.root} stage={self.stage} pid={old_pid}")
        other = self._other_applier_pid()
        if other is not None:
            self.log(f"abort: 다른 적용기가 실행 중(pid {other})"); return EXIT_FAILED
        self._acquire_lock()
        try:
            new_m = mf.load(os.path.join(self.stage, mf.MANIFEST_NAME))
            if not new_m or not os.path.isfile(os.path.join(self.stage, "openmascotai.py")):
                self.log("abort: stage에 release-manifest.json 또는 openmascotai.py 없음"); return EXIT_FAILED
            if not os.path.isfile(exe) or not os.path.isdir(os.path.join(self.root, "Core")):
                self.log("abort: root가 서버 폴더가 아님(openmascotai.py/Core 없음)"); return EXIT_FAILED
            if not self._wait_exit(old_pid):
                self.log(f"abort: pid {old_pid} 가 {self.exit_timeout}초 안에 종료되지 않음 — 손대지 않음")
                self.log("관리 패널이 아직 종료되지 않았습니다 — 이 창을 닫고 openmascotai.py를 직접 다시 실행하세요")
                return EXIT_FAILED
            try:
                self._apply(new_m, python_exe)
            except Exception as e:
                self.log(f"apply FAILED: {type(e).__name__}: {e}")
                failed = self._rollback()
                self.log("rolled back" if failed == 0 else f"rolled back (best effort, {failed} file(s) FAILED)")
                if self._req_changed:
                    self._retry_pip_after_rollback(python_exe)
                self.log("relaunch(old) " + ("ok" if self._spawn([python_exe, exe], self.root) else "FAILED"))
                return EXIT_FAILED
            self.log("apply ok")
            ok = self._spawn([python_exe, exe], self.root)
            self.log("relaunch " + ("ok" if ok else "FAILED"))
            return EXIT_OK if ok else EXIT_RELAUNCH_FAILED
        finally:
            self._release_lock()

    # ── 잠금(apply.lock) ────────────────────────────────────────────────────
    def _other_applier_pid(self):
        """이미 다른 적용기가 실행 중이면 그 pid를, 아니면 None을 돌려준다
        (잠금 파일이 없거나 pid를 못 읽거나 그 프로세스가 죽어 있으면 무시하고 진행). 살아 있어도 그 프로세스가 잠금
        파일보다 늦게 시작했으면 재부팅 뒤 같은 번호를 받은 다른 프로그램이라 잔재로 본다 — 복구가 실패해 잠금이 남은 드문
        경우에 적용을 영영 거부하지 않게(서비스·진입점과 같은 헬퍼, _pid_reused)."""
        try:
            with open(self._lock_path, encoding="utf-8") as f:
                pid = int(f.read().strip())
            since = os.path.getmtime(self._lock_path)
        except (OSError, ValueError):
            return None
        if pid == os.getpid() or not self._alive(pid):
            return None
        if _pid_reused(pid, since):
            self.log(f"apply.lock pid {pid}: 잠금보다 늦게 시작한 다른 프로세스 — 잔재로 보고 진행")   # loc-ignore — 로그
            return None
        return pid

    def _acquire_lock(self):
        """apply.lock에 자기 pid를 쓴다(_other_applier_pid 검사 뒤에만 부른다 — 원자적 획득은 아니다)."""
        os.makedirs(os.path.dirname(self._lock_path), exist_ok=True)
        with open(self._lock_path, "w", encoding="utf-8") as f:
            f.write(str(os.getpid()))

    def _release_lock(self):
        """apply.lock 삭제 — 이미 없어도 무시(run_all의 finally에서 항상 부른다)."""
        try:
            os.remove(self._lock_path)
        except OSError:
            pass

    def _retry_pip_after_rollback(self, python_exe: str):
        """requirements가 바뀐 상태에서 실패했다면, 롤백으로 복원된 구 requirements를 최선을 다해 재설치한다
        (실패해도 절대 예외를 올리지 않고 결과만 남긴다)."""
        cmd = [python_exe, "-m", "pip", "install", "-r", os.path.join(self.root, REQ_REL)]
        self.log("pip(rollback 후 재설치 시도): " + " ".join(cmd))
        try:
            rc = self._run(cmd, lambda line: self.log("pip | " + line))
            self.log("pip(rollback) " + ("ok" if rc == 0 else f"실패(exit {rc})"))
        except Exception as e:
            self.log(f"pip(rollback) 실패: {type(e).__name__}: {e}")

    # ── 단계 ────────────────────────────────────────────────────────────────
    def _wait_exit(self, pid: int) -> bool:
        """pid가 사라질 때까지 0.2초 간격으로 기다린다. exit_timeout 안에 안 죽으면 False."""
        deadline = time.monotonic() + self.exit_timeout
        while self._alive(pid):
            if time.monotonic() >= deadline:
                return False
            self._sleep(0.2)
        return True

    def _apply(self, new_m: dict, python_exe: str):
        """실제 교체 단계 — 어느 지점에서든 예외가 나면 run_all이 _rollback을 부른다.

        stage 검증 → 계획(plan) → 백업 폴더 초기화 → 저널(쓰는 순서대로의 대상 목록·부트스트랩 목록·단계 files) →
        1) 덮어쓰기(부트스트랩 먼저 — _write_order) 2) 삭제 3) 매니페스트 교체 4) __pycache__ 정리 5) requirements 변경 시
        저널 단계를 pip로 바꾸고 pip. 끝까지 성공하면 결과 표식(ok)을 남긴 뒤에야 백업 폴더를 지운다 — 창이 닫히거나 전원이
        끊겨 표식이 없으면 진입점·다음 기동이 저널로 되돌린다(보고서 D10).
        """
        self._req_changed = False
        errors = mf.verify_stage(self.stage, new_m)
        if errors:
            raise RuntimeError("stage 검증 실패: " + "; ".join(errors[:5]))
        old_m = mf.load(os.path.join(self.root, mf.MANIFEST_NAME))
        p = mf.plan(old_m, new_m)
        order, bootstrap = self._write_order(p.overwrite)
        shutil.rmtree(self._backup, ignore_errors=True)
        os.makedirs(self._backup, exist_ok=True)
        journal.clear(self._update_dir)
        journal.write_journal(self._update_dir, new_m.get("version"), self._targets(order, p.delete),
                              stage="files", bootstrap=bootstrap)

        req_before = self._sha_if_exists(os.path.join(self.root, REQ_REL))

        # 1) 덮어쓰기(임시 파일 → os.replace), 기존은 백업 — 부트스트랩 파일이 먼저
        for rel in order:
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
        self.log(f"overwrote {len(order)} files (bootstrap first: {len(bootstrap)}), deleted {len(self._deleted)}")
        # 5) requirements 변경 시 pip
        req_after = self._sha_if_exists(os.path.join(self.root, REQ_REL))
        self._req_changed = bool(req_after and req_after != req_before)
        if self._req_changed:
            journal.set_stage(self._update_dir, "pip")
            cmd = [python_exe, "-m", "pip", "install", "-r", os.path.join(self.root, REQ_REL)]
            self.log("pip: " + " ".join(cmd))
            rc = self._run(cmd, lambda line: self.log("pip | " + line))
            if rc != 0:
                self.log("pip 실패 — venv가 부분 변경됐을 수 있습니다. 롤백 뒤에도 서버가 안 뜨면 "
                          "venv python -m pip install -r requirements.txt 를 다시 실행하세요. "
                          "(Linux: build-essential/python3-dev 필요할 수 있음)")
                raise RuntimeError("pip install 실패")
            self.log("pip ok")
        journal.write_result(self._update_dir, journal.RESULT_OK)    # 표식이 먼저 — 그 뒤에야 백업을 지운다
        shutil.rmtree(self._backup, ignore_errors=True)

    def _write_order(self, overwrite: list) -> tuple[list, list]:
        """덮어쓸 순서와 그 앞머리의 부트스트랩 목록 — (순서, 부트스트랩).

        부트스트랩 = BOOTSTRAP_FIRST(진입점·manifest·journal) 중 이번에 쓰는 것. 나머지는 패키지 __init__.py까지 매니페스트
        순서 그대로다. 진입점이 맨 먼저라 그 뒤 어디서 끊겨도 다음 기동이 import 전에 저널 복원을 부른다(진입점보다 먼저
        끊기면 설치본은 아직 하나도 바뀌지 않았다). 복원(journal.recover)은 이 순서의 역순이라 진입점이 맨 마지막에 돌아온다.
        """
        bootstrap = [rel for rel in BOOTSTRAP_FIRST if rel in overwrite]
        chosen = set(bootstrap)
        return bootstrap + [rel for rel in overwrite if rel not in chosen], bootstrap

    def _targets(self, order: list, delete: list) -> list:
        """저널의 대상 목록(쓰는 순서대로) — 덮어쓸 파일·지울 파일·매니페스트와, 지금(적용 전) 그 파일이 있었는지.

        다음 기동의 복원(journal.recover)이 이것으로 가른다: 백업이 있으면 되돌리고, 없던 파일(새 파일)이 생겼으면 지운다.
        """
        out = [{"path": rel, "op": "write", "existed": os.path.isfile(self._abs(rel))} for rel in order]
        out += [{"path": rel, "op": "delete", "existed": os.path.isfile(self._abs(rel))} for rel in delete]
        out.append({"path": mf.MANIFEST_NAME, "op": "write",
                    "existed": os.path.isfile(self._abs(mf.MANIFEST_NAME))})
        return out

    def _rollback(self) -> int:
        """백업에서 전부 복원. 실패한 파일 수를 돌려준다(0 = 완전 복원).

        전부 되돌렸을 때만 결과 표식(rolled_back)을 남기고 백업을 지운다. 일부를 못 되돌렸으면 표식 없이 백업을 남겨
        다음 기동이 저널로 다시 되돌리게 한다(보고서 D10).
        """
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
        if failed:
            self.log(f"rollback incomplete — backup kept at {self._backup} (next panel start retries the restore)")
            return failed
        try:
            journal.write_result(self._update_dir, journal.RESULT_ROLLED_BACK)
        except OSError as e:
            self.log(f"result marker FAILED ({e}) — backup kept (next panel start restores again)")
            return failed
        shutil.rmtree(self._backup, ignore_errors=True)
        return failed

    # ── 유틸 ────────────────────────────────────────────────────────────────
    def _abs(self, rel: str) -> str:
        """매니페스트 상대경로("a/b/c") → root 아래 절대경로(OS 구분자로)."""
        return os.path.join(self.root, *rel.split("/"))

    def _backup_file(self, rel: str, src: str):
        """src를 백업 폴더의 같은 상대경로에 복사(메타데이터 포함) — 임시 이름(.bakpart)에 복사한 뒤 이름을 바꾼다.

        백업 자리에 파일이 있으면 완전한 원본이라는 뜻이 된다 — 복사 도중 끊겨도 다음 기동의 복원이 반쪽 백업으로
        멀쩡한 원본을 덮지 않는다(journal.recover).
        """
        b = os.path.join(self._backup, *rel.split("/"))
        os.makedirs(os.path.dirname(b), exist_ok=True)
        tmp = b + ".bakpart"
        shutil.copy2(src, tmp)
        os.replace(tmp, b)

    def _write_file(self, rel: str, src: str):
        """src(stage 파일)를 root/rel에 놓는다 — 기존 파일은 먼저 백업, 임시 파일(.updtmp)에 복사한 뒤 os.replace로 교체.

        교체 실패 시 임시 파일을 지우고 예외를 다시 올린다(반쯤 쓰인 파일은 _written 기록으로 롤백된다).
        """
        dst = self._abs(rel)
        had = os.path.isfile(dst)
        if had:
            self._backup_file(rel, dst)
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        self._written.append((rel, had))          # 복사 시도 전에 기록 — 반쯤 쓰인 파일도 롤백 대상
        tmp = dst + ".updtmp"
        shutil.copy2(src, tmp)
        try:
            os.replace(tmp, dst)
        except Exception:
            try:
                os.remove(tmp)
            except OSError:
                pass
            raise

    @staticmethod
    def _sha_if_exists(path: str):
        """파일이 있으면 sha256, 없으면 None — requirements 변경 감지용."""
        return mf.sha256_file(path) if os.path.isfile(path) else None
