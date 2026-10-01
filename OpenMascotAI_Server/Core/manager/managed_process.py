# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/managed_process.py
# 자식 프로세스 1개의 래퍼(ManagedProcess)와 서버 설정 로드(init_server_settings).
# Core/manager/supervisor.py에서 분리 — 본문은 이동 당시 그대로 유지한다.
# Supervisor가 main/llm/tts/asr 프로세스마다 ManagedProcess를 하나씩 만들어 spawn/wait/stop을 부르고,
# init_server_settings는 supervisor_launch가 메인 서버 기동 직전에 to_thread로 부른다.
# spawn은 띄운 자식을 패널 수명 잡(Core/runtime/job_object)에 넣는다 — 패널이 강제 종료돼도 OS가 자식을 끝낸다(조사 A2 #15).
# 콘솔 창이 없는 패널(pythonw로 뜬 로그인 시 실행)이면 자식을 창 없이 띄운다(process_utils.console_child_flags, 묶음 S11 사용자 결정).
# stop의 포트 정리는 우리 고아만 끈다(process_utils.force_free_port, 보고서 D1).
# 모든 async 메서드는 관리 서버의 단일 이벤트 루프에서만 호출한다.
# EN: Wrapper for one child process — spawn (the child joins the panel's kill-on-close job), a stdout reader task
#     feeding OutputPipeline, wait and tree-kill stop with a "reader always drained" contract. One instance per
#     service inside Supervisor; init_server_settings() loads DB settings into server_config before the main server starts.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging

import Core.runtime.server_config as server_config
from Core.manager.output_pipeline import OutputPipeline
from Core.runtime.job_object import assign_child
from Core.runtime.process_utils import console_child_flags, force_free_port, terminate_tree

logger = logging.getLogger("system.server_control.process")
logger_llm = logging.getLogger("llm.server_control.process")

READ_CHUNK = 4096
READER_DRAIN_TIMEOUT = 1.0   # 프로세스 종료 후 리더 태스크의 EOF를 기다리는 상한 (초)


def init_server_settings() -> None:
    """
    DB에서 서버 설정을 로드하여 server_config를 갱신합니다.
    서버 시작 시 호출됩니다.
    """
    from Core.db.sql import DatabaseManager  # 지연 임포트 (순환 참조 방지)
    db = DatabaseManager()
    try:
        settings = db.fetch_server_settings()
        # 장기기억(사실 기억) 사용 여부 반영
        server_config.LLM.MEMORY_ENABLE = bool(int(settings.get("memory_enable", 1)))

        # print가 아니라 로거로 남긴다 — 관리 UI의 System 로그창은 로깅 핸들러를
        # 통해서만 채워지므로, print는 사용자에게 보이지 않는다.
        logger.info(
            f"✅ 서버 설정 로드: memory_enable={server_config.LLM.MEMORY_ENABLE}"
        )
    except Exception as e:
        logger.error(f"서버 설정 로드 실패: {e}")
    finally:
        db.close()


class ManagedProcess:
    """자식 프로세스 1개: spawn → 출력 리더 태스크 → wait/stop."""

    def __init__(self, name: str, prefix: str):
        """name: 로그 문구용 서비스 이름(Main/LLM/TTS/ASR). prefix: 출력 줄에 붙일 "[main]" 같은 표시."""
        self.name = name
        self.pipeline = OutputPipeline(prefix=prefix, logger=logger, logger_llm=logger_llm)
        self.proc: asyncio.subprocess.Process | None = None
        self._reader: asyncio.Task | None = None
        # 우리(또는 이전 드레인)가 끊어둔 리더 태스크. 그 태스크가 돌려주는
        # CancelledError는 "호출자가 취소당한 것"이 아니므로 삼켜야 한다.
        self._reader_cancelled_by_us: asyncio.Task | None = None
        # 드레인 직렬화. wait()가 여러 곳에서 동시에 불릴 수 있고(감시 태스크와
        # LLM 조기 종료 판정), 둘이 겹치면 진 쪽이 "우리가 끊은 게 아닌" 취소로
        # 보고 가짜 CancelledError를 올려 기동 전체를 조용히 끊는다.
        # (asyncio.Lock은 최초 사용 시점의 루프에 바인딩되므로 여기서 만들어도 된다.)
        self._drain_lock = asyncio.Lock()

    @property
    def alive(self) -> bool:
        """프로세스가 떠 있고 아직 종료 코드가 없으면 True (spawn 전이면 False)."""
        return self.proc is not None and self.proc.returncode is None

    async def spawn(self, program: str, args: list[str], cwd: str, env: dict | None):
        """자식 프로세스를 띄우고 stdout(+stderr 합류) 리더 태스크를 시작한다.

        띄운 직후 자식을 패널 수명 잡에 넣는다(assign_child — 실패는 경고만, 기동은 그대로). 패널에 콘솔 창이 없으면(pythonw)
        CREATE_NO_WINDOW로 띄운다 — 그냥 띄우면 자식마다 검은 창이 뜨고 그 창을 닫으면 그 서비스가 꺼진다(console_child_flags).
        호출 전 pipeline.reset()은 호출자(supervisor) 몫. 생성 실패(FileNotFoundError 등)는 그대로 전파된다.
        """
        # 이전 리더가 살아 있으면 새 프로세스의 stdout을 훔쳐가고 링버퍼도 섞인다 —
        # 새 파이프를 만들기 전에 반드시 회수한다.
        if self._reader is not None and not self._reader.done():
            await self._drain_reader()
        flags = console_child_flags()
        self.proc = await asyncio.create_subprocess_exec(
            program, *args, cwd=cwd, env=env,
            stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.STDOUT,
            **({"creationflags": flags} if flags else {}))
        # 패널이 어떻게 끝나든 이 자식(과 그 자손)이 고아로 남지 않게 잡에 넣는다(조사 A2 #15).
        assign_child(self.proc.pid)
        # 스트림을 인자로 고정한다 — self.proc이 나중에 교체돼도 리더는 자기
        # 세션의 파이프만 읽는다.
        self._reader_cancelled_by_us = None
        self._reader = asyncio.create_task(self._read_loop(self.proc.stdout))

    async def _read_loop(self, stream: asyncio.StreamReader):
        """리더 태스크 본체 — EOF까지 청크를 읽어 pipeline.feed()에 넘기고, 어떤 경로로 끝나든 flush()한다.
        취소되면 finally의 flush가 남은 꼬리를 밀어낸 뒤 CancelledError가 전파된다."""
        try:
            while True:
                chunk = await stream.read(READ_CHUNK)
                if not chunk:
                    break
                self.pipeline.feed(chunk)
        finally:
            self.pipeline.flush()

    async def _drain_reader(self, timeout: float = READER_DRAIN_TIMEOUT):
        """드레인 진입점 — 동시 호출을 직렬화한다.

        먼저 든 쪽이 리더를 회수하고 self._reader를 비우므로, 뒤이어 락을 받은
        쪽은 _reader가 None인 것을 보고 곧바로 돌아온다(중복 취소·가짜 취소 없음).
        """
        async with self._drain_lock:
            await self._drain_reader_locked(timeout)

    async def _drain_reader_locked(self, timeout: float = READER_DRAIN_TIMEOUT):
        """리더 태스크를 반드시 끝내고 돌아온다 (stale flush 방지 계약).

        살려두면 다음 start()의 pipeline.reset() 이후 뒤늦은 finally flush가
        새 세션 링버퍼를 오염시킨다. EOF를 잠시 기다린 뒤 안 끝나면 취소한다
        (손자 프로세스가 파이프를 물고 있으면 EOF가 오지 않는다).

        드레인 도중 호출자가 취소되더라도 리더 정리는 끝까지 수행하고, 정리를
        마친 뒤에 원래의 CancelledError를 다시 던져 취소를 전파한다.
        """
        task = self._reader
        if task is None:
            return
        caller_cancel: BaseException | None = None
        try:
            if not task.done():
                await asyncio.wait({task}, timeout=timeout)

            if not task.done():
                task.cancel()       # EOF가 오지 않는다 — 우리가 끊는다
                self._reader_cancelled_by_us = task

            try:
                await task
            except asyncio.CancelledError as exc:
                # await 중 호출자가 취소되면 대기 대상인 task까지 함께 취소되므로
                # task.cancelled()로는 발신자를 구분할 수 없다. 우리가(또는 취소된
                # 이전 드레인이) 끊어둔 태스크인지로 판단한다 — 그래야 "이전 드레인이
                # 끊어둔 리더를 회수하는 stop()"이 가짜 취소를 맞지 않는다.
                if self._reader_cancelled_by_us is not task:
                    caller_cancel = exc
            except Exception:
                logger.exception(f"{self.name} 출력 리더 종료 중 오류")
        finally:
            if task.done():
                if self._reader is task:
                    self._reader = None
                if self._reader_cancelled_by_us is task:
                    self._reader_cancelled_by_us = None
            else:
                # 정리를 못 끝냈다 — 리더를 끊어두고 참조는 남겨 다음 드레인이
                # 회수하게 한다. 그 태스크의 취소는 우리가 낸 것으로 기록해 둔다.
                task.cancel()
                self._reader_cancelled_by_us = task
        if caller_cancel is not None:
            raise caller_cancel

    async def wait(self) -> int:
        """프로세스 종료를 기다려 반환 코드를 돌려준다. 리더 드레인까지 마치므로 반환 시점에 마지막
        출력(크래시 메시지)이 링버퍼에 들어 있다. 여러 곳에서 동시에 불려도 드레인 락이 직렬화한다."""
        rc = await self.proc.wait()
        await self._drain_reader()      # EOF flush까지 완료 보장
        return rc

    async def stop(self, port: int, timeout: float = 2.0):
        """트리 종료 → terminate → kill 순 (Ui/server_control._stop_process 줄 470~487).
        어떤 경로로 끝나든 _reader를 정리한 뒤 반환한다 (stale flush 방지 계약).
        terminate/kill의 권한 오류(OSError)는 삼키고 다음 단계로 간다 — 정지가 중간에 끊기지 않게(보고서 D1)."""
        if self.alive:
            logger.info(f"{self.name} 서버 종료 중...")
            pid = self.proc.pid
            if pid and pid > 0:
                await asyncio.to_thread(terminate_tree, pid)
            try:
                self.proc.terminate()
            except OSError:          # 이미 끝남(ProcessLookupError)·권한 거부(PermissionError) — kill 단계가 받는다
                pass
            try:
                await asyncio.wait_for(self.proc.wait(), timeout)
            except asyncio.TimeoutError:
                logger.warning(f"{self.name} 서버 강제 종료 시도")
                try:
                    self.proc.kill()
                except OSError:
                    pass
                try:
                    # 원본 waitForFinished(1000)과 동일한 상한 — 여기서도 안 죽으면
                    # 뒷정리는 아래 force_free_port에 맡기고 진행한다.
                    await asyncio.wait_for(self.proc.wait(), 1.0)
                except asyncio.TimeoutError:
                    logger.warning(f"{self.name} 서버가 강제 종료에도 응답하지 않습니다")
        # 타임아웃 kill 경로를 포함해 모든 경로에서 리더를 정리한다.
        await self._drain_reader()

        # 이미 비정상 종료(NotRunning)된 경우에도 좀비 자식/잔여 소켓이 포트를
        # 점유하고 있을 수 있으므로 항상 정리를 시도한다. (port=0이면 생략)
        # 정리는 우리 고아만 끈다 — 그 포트를 남의 프로그램이 쓰면 두고 경고만 남긴다(보고서 D1).
        if port:
            await asyncio.to_thread(force_free_port, port, 2)
