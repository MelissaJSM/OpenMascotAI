"""서버 자체 업데이트 오케스트레이션(스펙 §2·§3).

check(): latest 조회 → SemVer 비교 → status 갱신·update_status 발행.
start_apply(): 다운로드 잡(ArchiveJob, key=ServerUpdate — 기존 진행률/취소 UI 그대로) 준비; 잡 완료 훅에서
  sha256 사이드카 검증 → stage 해제(경로 탈출 거부) → 매니페스트 검증 → on_staged() 콜백(app.py가 Supervisor.stop →
  적용기 기동 → shutdown). 적용기 기동 자체도 여기(launch_applier)에 둔다.
cleanup_leftovers(): 정상 부팅 시 _update/ 정리(apply.log → update-last.log). 적용기가 _update/apply.lock에
  자기 pid를 남기고 아직 살아 있으면(부팅이 적용기 재기동보다 먼저 겹친 경우) 아무것도 지우지 않는다.

zip 저장 이름은 ArchiveJob이 URL basename으로 정한다(_update/<자산 이름>.zip) — 완료 훅은 전달받은
archive_path만 쓰고, 실패 시 그 파일을 지운다."""
import logging
import os
import shutil
import subprocess
import sys
import threading
import time
import urllib.request
import zipfile

from Core.manager.download_jobs import ArchiveJob
from Core.manager.update import feed, manifest as mf
from Core.manager.update.applier import lock_pid, pid_alive
from Core.manager.update.semver import SemVer
from Core.runtime.ui_text import UiText, exc_text, ui_fields, ui_join, ui_of, ui_str, ui_text

logger = logging.getLogger("system.manager.update")
KEY = "ServerUpdate"
UPDATE_DIR, STAGE_DIR, APPLY_LOG, LAST_LOG = "_update", "stage", "apply.log", "update-last.log"


class UpdateService:
    def __init__(self, bus, root: str, downloads, current_version: str, env=None, on_staged=None):
        self.bus, self.root, self.downloads = bus, root, downloads
        self.current = current_version
        self.env = os.environ if env is None else env
        self.on_staged = on_staged                    # 호출: stage 준비 완료(잡 스레드에서)
        self._info = None                             # 마지막 check() 결과(새 버전일 때만)
        self._pending = None                          # 진행 중인 적용의 정보 스냅샷 — 이후 check()에 흔들리지 않는다
        self._lock = threading.Lock()
        self.status = {"current": current_version, "latest": None, "available": False, "checked_at": None,
                       "error": None, "error_i18n": None, "phase": "idle", "last_result": self._last_summary()}
        self.job = ArchiveJob(bus, KEY, self.update_dir, url="", url_provider=self._provider,
                              on_complete=self._on_downloaded)
        downloads.jobs[KEY] = self.job                # /api/state.downloads·download_progress·cancel 경로 공유

    # ── 경로 ────────────────────────────────────────────────────────────────
    @property
    def update_dir(self): return os.path.join(self.root, UPDATE_DIR)
    @property
    def stage_dir(self): return os.path.join(self.update_dir, STAGE_DIR)

    def applier_running(self) -> bool:
        """_update/apply.lock의 pid가 살아 있으면 True — 적용기가 root를 만지는 중이다.
        파일이 없거나 손상됐거나 pid가 죽었으면 False(잔재로 취급)."""
        pid = lock_pid(self.root)
        if pid is None:
            return False
        try:
            return pid_alive(pid)
        except Exception:
            return False

    # ── 확인 ────────────────────────────────────────────────────────────────
    def check(self) -> dict:
        """latest 조회 → 비교. 절대 던지지 않는다 — 실패는 status.error에 기록."""
        try:
            url, override = feed.feed_url(self.env)
            if not feed.url_allowed(url, override):
                raise RuntimeError(ui_text("허용되지 않는 피드 URL 스킴"))
            info = feed.fetch_latest(url)
            latest, cur = SemVer.parse(info.tag), SemVer.parse(self.current)
            available = bool(latest and cur and latest > cur)
            self._info = info if available else None
            self._set(latest=info.tag, available=available, error=None, checked_at=time.time())
        except Exception as e:
            self._info = None
            self._set(available=False, error=ui_text("{0}: {1}", type(e).__name__, exc_text(e)), checked_at=time.time())
        return self.snapshot()

    # ── 적용 ────────────────────────────────────────────────────────────────
    def start_apply(self) -> tuple[bool, str]:
        with self._lock:
            if self.status["phase"] in ("downloading", "staged", "applying") or self.job.running:
                return False, ui_text("이미 진행 중")
            if self.applier_running():
                return False, ui_text("적용기가 아직 실행 중입니다")
            if self._info is None:
                self.check()
            if self._info is None:
                # _set이 error를 평문+error_i18n으로 나눠 두므로 ui_of로 템플릿을 되살린다(409 detail_i18n)
                return False, ui_of(self.status, "error") or ui_text("최신 버전입니다 — 적용할 업데이트가 없습니다")
            url, override = feed.feed_url(self.env)
            for u in (self._info.zip_url, self._info.sha_url):
                if u and not feed.url_allowed(u, override):
                    return False, ui_text("허용되지 않는 자산 URL 스킴: {0}", u)
            self._pending = self._info
            shutil.rmtree(self.update_dir, ignore_errors=True)
            os.makedirs(self.update_dir, exist_ok=True)
            self._set(phase="downloading", error=None)
            return True, ""

    def run_job(self):
        """라우트가 to_thread로 돌린다 — 훅(_on_downloaded)까지 못 간 실패·취소에서도 phase를 되돌린다.
        (잡 예외 → failed, 제공자 실패·취소처럼 error 없이 끝난 경우 → idle)"""
        try:
            self.job.run()
        finally:
            if self.status.get("phase") == "downloading":
                err = self.job.last.get("error")
                self._set(phase="failed" if err else "idle", error=err)
            if self.status.get("phase") not in ("staged", "applying"):
                self._pending = None

    def mark_failed(self, reason: str):
        """호출부(app.py)가 적용을 이어갈 수 없을 때 — 예: 이벤트 루프 없음."""
        self._set(phase="failed", error=reason)

    def _provider(self):
        """ArchiveJob이 run() 시점에 부른다 — 저장 이름은 잡이 URL basename으로 정한다."""
        if self._pending is None:
            raise RuntimeError(ui_text("적용할 업데이트 정보가 없습니다"))
        return self._pending.zip_url

    def _on_downloaded(self, archive_path):
        """잡 스레드 — sha256 → 해제 → 매니페스트 검증 → on_staged."""
        job, info = self.job, self._pending
        try:
            if info and info.sha_url:
                job.report(**ui_fields("status_text", "상태: 검증 중(sha256)..."))
                expected = self._first_token(self._fetch_text(info.sha_url))
                if not expected or len(expected) != 64:
                    raise RuntimeError(ui_text("sha256 사이드카 형식 오류"))
                if mf.sha256_file(archive_path) != expected:
                    raise RuntimeError(ui_text("sha256 불일치"))
            job.report(**ui_fields("status_text", "상태: 압축 해제 중..."))
            self._extract(archive_path, self.stage_dir)
            m = mf.load(os.path.join(self.stage_dir, mf.MANIFEST_NAME))
            if not m:
                raise RuntimeError(ui_text("release-manifest.json 없음"))
            m_ver, tag_ver = SemVer.parse(m.get("version")), SemVer.parse(info.tag if info else None)
            if m_ver and tag_ver and m_ver != tag_ver:
                raise RuntimeError(ui_text("매니페스트 버전({0})이 릴리스 태그({1})와 다릅니다", m.get("version"), info.tag))
            errs = mf.verify_stage(self.stage_dir, m)
            if errs:
                # 파일별 사유(manifest.verify_stage)는 경로 진단 원문 — 인자로만 싣는다
                raise RuntimeError(ui_text("매니페스트 검증 실패: {0}", "; ".join(errs[:3])))
            if not os.path.isfile(os.path.join(self.stage_dir, "openmascotai.py")):
                raise RuntimeError(ui_text("zip 루트에 openmascotai.py 없음"))
            try:
                os.remove(archive_path)
            except OSError:
                pass
            self._set(phase="staged")
            job.report(**ui_fields("status_text", "상태: 준비 완료 — 서버를 멈추고 적용합니다"))
            if self.on_staged:
                self.on_staged()
        except Exception as e:
            logger.exception("[업데이트] 스테이징 실패")
            try:
                if os.path.exists(archive_path):
                    os.remove(archive_path)
            except OSError:
                pass
            shutil.rmtree(self.stage_dir, ignore_errors=True)
            self._set(phase="failed", error=ui_text("{0}: {1}", type(e).__name__, exc_text(e)))
            job.report(done=False, error=type(e).__name__, **ui_fields("status_text", "상태: 실패 — {0}", exc_text(e)))

    def launch_applier(self) -> bool:
        """Supervisor.stop 뒤 호출(app.py). 적용기를 분리 프로세스로 띄운다. True면 호출부가 shutdown을 진행한다."""
        py = sys.executable
        script = os.path.join(self.stage_dir, "scripts", "apply_update.py")
        cmd = [py, script, "--root", self.root, "--stage", self.stage_dir, "--pid", str(os.getpid()), "--python", py]
        try:
            # cwd=root — stage 안을 cwd로 잡으면 새 관리 패널이 재기동 뒤 _update를 정리(rmtree)할 때
            # 적용기 프로세스의 cwd가 그 안에 있어 삭제가 실패한다(Windows는 열린 cwd를 못 지운다).
            if os.name == "nt":
                subprocess.Popen(cmd, cwd=self.root, close_fds=True,
                                 creationflags=subprocess.CREATE_NEW_CONSOLE | subprocess.CREATE_NEW_PROCESS_GROUP)
            else:
                out = open(os.path.join(self.update_dir, "applier-console.log"), "ab")
                subprocess.Popen(cmd, cwd=self.root, close_fds=True, start_new_session=True,
                                 stdin=subprocess.DEVNULL, stdout=out, stderr=subprocess.STDOUT)
            self._set(phase="applying")
            logger.warning("[업데이트] 적용기를 띄웠습니다 — 관리 패널을 종료하고 새 버전으로 다시 시작합니다. "
                           "이 창(적용기 콘솔)이 닫힐 때까지 관리 패널을 다시 띄우지 마세요")
            return True
        except Exception as e:
            logger.exception("[업데이트] 적용기 기동 실패")
            self._set(phase="failed", error=ui_text("적용기 기동 실패: {0}", exc_text(e)))
            return False

    # ── 잔재 정리 / 로그 ────────────────────────────────────────────────────
    def cleanup_leftovers(self):
        if not os.path.isdir(self.update_dir):
            return
        if self.applier_running():
            logger.info("[업데이트] 적용기가 아직 실행 중 — 잔재 정리 보류")
            return
        try:
            log = os.path.join(self.update_dir, APPLY_LOG)
            if os.path.isfile(log):
                shutil.copyfile(log, os.path.join(self.root, LAST_LOG))
            # rmtree 전에 갱신 — 실패해도(다음 부팅 재시도) 이번에 옮긴 로그 요약은 이미 반영된 채로 남는다.
            self.status["last_result"] = self._last_summary()
            shutil.rmtree(self.update_dir)
        except Exception as e:
            logger.info(f"[업데이트] 잔재 정리 보류(다음 부팅에 재시도): {e}")

    def read_last_log(self) -> str:
        p = os.path.join(self.root, LAST_LOG)
        try:
            with open(p, encoding="utf-8") as f:
                return f.read()[-20000:]
        except OSError:
            return ""

    def _last_summary(self):
        text = self.read_last_log()
        if not text:
            return None
        ok = "apply ok" in text
        return {"ok": ok, "line": (text.strip().splitlines() or [""])[-1]}

    # ── 유틸 ────────────────────────────────────────────────────────────────
    def snapshot(self) -> dict:
        return dict(self.status)

    def _set(self, **fields):
        if "error" in fields:     # error_i18n — 웹 update.js tMsg(ui_text면 템플릿, 평문·None이면 None)
            err = fields["error"]
            fields["error_i18n"] = dict(err.i18n) if isinstance(err, UiText) else None
            if isinstance(err, UiText):
                fields["error"] = str.__str__(err)
        self.status.update(fields)
        self.bus.publish("update_status", dict(self.status))

    @staticmethod
    def _first_token(text: str):
        t = (text or "").lstrip("\ufeff").split()
        return t[0].lower() if t else None

    @staticmethod
    def _fetch_text(url: str, timeout: float = 15.0) -> str:
        req = urllib.request.Request(url, headers={"User-Agent": "OpenMascotAI"})
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            return resp.read(4096).decode("utf-8", errors="replace")   # 사이드카는 한 줄 — 상한을 둔다

    @staticmethod
    def _extract(zip_path: str, stage_dir: str):
        shutil.rmtree(stage_dir, ignore_errors=True)
        os.makedirs(stage_dir, exist_ok=True)
        root = os.path.abspath(stage_dir) + os.sep
        with zipfile.ZipFile(zip_path) as zf:
            for member in zf.infolist():
                name = member.filename.replace("\\", "/")
                if not mf.is_safe_rel(name):
                    raise RuntimeError(ui_text("안전하지 않은 zip 경로: {0}", name))
                dst = os.path.abspath(os.path.join(stage_dir, *name.split("/")))
                if not dst.startswith(root):
                    raise RuntimeError(ui_text("zip 경로 탈출: {0}", name))
                if name.endswith("/"):
                    os.makedirs(dst, exist_ok=True)
                    continue
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                with zf.open(member) as src, open(dst, "wb") as out:
                    shutil.copyfileobj(src, out)
