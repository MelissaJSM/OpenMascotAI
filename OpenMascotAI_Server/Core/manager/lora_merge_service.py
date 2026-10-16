# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/lora_merge_service.py
# LLM 탭 "LoRA 합치기"(텐서 병렬용 합친 모델) 잡 — 한 번에 하나. 워커 스레드에서 Core/LlamaCpp/lora_merge.merge를 돌리고
# 진행·결과를 이벤트 버스 "lora_merge"로 발행한다(웹 tabs/llm/model_select.js가 받는다).
# 호출처: routes/lora_merge.py(start → ctx.fire(to_thread(run)), cancel, snapshot)·app.py(생성·종료 시 cancel).
# EN: Single-slot job for merging a LoRA into the base GGUF (tensor-parallel merged model). start() reserves the slot
#     synchronously (so the route can answer 409), run() executes on a worker thread and publishes "lora_merge" events with the
#     same key set every time (running/done/error/pct/status_text(+_i18n)/path/state...). cancel() is thread-safe.
#
# lora_merge 이벤트 payload(모든 보고가 같은 키 집합):
#   running, done, error, error_code, pct, done_bytes, total_bytes, eta_s, status_text, status_text_i18n,
#   base_path, lora_path, path, size_bytes, size_text, state, targets, upgraded, seconds
# ──────────────────────────────────────────────────────────────────────────────
"""LoRA 합치기 잡(워커 스레드) — 진행은 버스 이벤트 "lora_merge"로."""
import logging
import os
import threading
import time

from Core.LlamaCpp import lora_merge
from Core.LlamaCpp.lora_merge import LoraMergeError, human_bytes
from Core.LlamaCpp.server_args import LORA_SCALE
from Core.runtime.ui_text import ui_fields

logger = logging.getLogger("system.manager.lora_merge")

EVENT = "lora_merge"
REPORT_INTERVAL = 0.5          # 진행 보고 최소 간격(초) — 텐서가 수백 개라 마지막 텐서만 늘 보고한다
_CANCELLED = "cancelled"


class LoraMergeService:
    """한 번에 하나만 도는 LoRA 합치기 잡 — start()는 동기 핸드셰이크, run()은 워커 스레드, cancel()은 어느 스레드든."""

    def __init__(self, bus):
        """이벤트 버스를 받아 대기 상태(last)를 만든다."""
        self.bus = bus
        self._lock = threading.Lock()
        self._cancel = threading.Event()
        self._req = None               # (base_path, lora_path, scale) — start()가 채우고 run()이 읽는다
        self._t0 = 0.0
        self._last_report = 0.0
        self.running = False
        self.last: dict = {"running": False, "done": False, "error": None, "error_code": None, "pct": 0,
                           "done_bytes": 0, "total_bytes": 0, "eta_s": None, **ui_fields("status_text", "상태: 대기"),
                           "base_path": "", "lora_path": "", "path": "", "size_bytes": None, "size_text": "",
                           "state": None, "targets": None, "upgraded": None, "seconds": None}

    def snapshot(self) -> dict:
        """지금 상태의 복사본(/api/llm/lora-merge/status의 job)."""
        return dict(self.last)

    def start(self, base_path: str, lora_path: str, scale: float = LORA_SCALE) -> bool:
        """기동 핸드셰이크 — 이미 도는 중이면 False(호출자가 409). True면 호출자가 run()을 워커 스레드에 넘긴다."""
        with self._lock:
            if self.running:
                return False
            self.running = True
            self._cancel.clear()
            self._req = (base_path, lora_path, float(scale))
        self._t0 = time.monotonic()
        self._last_report = 0.0
        self.last.update(running=True, done=False, error=None, error_code=None, pct=0, done_bytes=0, total_bytes=0,
                         eta_s=None, base_path=base_path, lora_path=lora_path,
                         path=lora_merge.merged_path(base_path, lora_path), size_bytes=None, size_text="",
                         state=None, targets=None, upgraded=None, seconds=None)
        self._report(**ui_fields("status_text", "상태: 준비 중..."))
        return True

    def cancel(self) -> None:
        """취소 요청 — 잡 스레드가 다음 텐서 경계에서 멈추고 .part를 지운다."""
        self._cancel.set()

    def cancelled(self) -> bool:
        """취소가 요청됐는가(lora_merge.merge가 텐서마다 묻는다)."""
        return self._cancel.is_set()

    def run(self) -> None:
        """워커 스레드 진입점 — start()가 True를 돌려준 뒤에만 부른다. 예외는 전부 상태 보고로 바꾼다."""
        base_path, lora_path, scale = self._req
        name = f"{os.path.basename(base_path)} + {os.path.basename(lora_path)}"
        try:
            result = lora_merge.merge(base_path, lora_path, scale=scale, progress=self._progress,
                                      cancelled=self.cancelled)
            self.last.update(done=True, pct=100, path=result.path, size_bytes=result.size_bytes,
                             size_text=human_bytes(result.size_bytes), state="ok", targets=result.targets,
                             upgraded=result.upgraded, seconds=round(result.seconds, 1), eta_s=None)
            self._report(**ui_fields("status_text", "상태: 완료 — {0} ({1}, {2}초)", os.path.basename(result.path),
                                     human_bytes(result.size_bytes), int(result.seconds)))
            logger.info(f"[LoRA 합치기] 완료 — {name} → {os.path.basename(result.path)} "
                        f"({human_bytes(result.size_bytes)}, 대상 {result.targets}개, Q8_0 승격 {result.upgraded}개, "
                        f"{result.seconds:.0f}초)")
        except InterruptedError:
            self.last.update(pct=0, eta_s=None, error=None, error_code=_CANCELLED)
            self._report(**ui_fields("status_text", "상태: 취소됨"))
            logger.info(f"[LoRA 합치기] 취소됨 — {name}")
        except LoraMergeError as e:
            self.last.update(error=e.code, error_code=e.code, eta_s=None)
            self._report(**ui_fields("status_text", "상태: 실패 — {0}", e.detail))
            logger.warning(f"[LoRA 합치기] 실패 ({e.code}) — {name}: {e.detail}")
        except Exception as e:
            self.last.update(error=type(e).__name__, error_code="unknown", eta_s=None)
            # 예외 이름은 상태 줄에 싣지 않는다(error에만) — 원문은 아래 logger.exception이 서버 기록에 남긴다
            self._report(**ui_fields("status_text", "상태: 실패 — 예상하지 못한 오류로 멈췄습니다. 기록·진단 탭의 서버 기록에서 "
                                                    "자세한 내용을 확인하세요"))
            logger.exception(f"[LoRA 합치기] 실패 — {name}")
        finally:
            with self._lock:
                self.running = False
            self._report(running=False)

    # ── 내부 ──────────────────────────────────────────────────────────────────
    def _progress(self, done: int, total: int, index: int, count: int, tensor_name: str) -> None:
        """lora_merge.merge의 텐서별 진행 콜백 — REPORT_INTERVAL보다 잦은 보고는 버리되 last는 늘 최신으로 둔다."""
        pct = int(done * 100 / total) if total > 0 else 0
        self.last.update(pct=pct, done_bytes=done, total_bytes=total)
        now = time.monotonic()
        if now - self._last_report < REPORT_INTERVAL and index < count:
            return
        self._last_report = now
        elapsed = now - self._t0
        eta = (elapsed / done * (total - done)) if (done > 0 and total > done) else None
        self._report(eta_s=eta, **ui_fields("status_text", "상태: 합치는 중 {0}/{1} — {2}", index, count, tensor_name))

    def _report(self, **fields) -> None:
        """last를 갱신하고 전체 스냅샷을 버스로 발행한다."""
        self.last.update(fields)
        self.bus.publish(EVENT, dict(self.last))
