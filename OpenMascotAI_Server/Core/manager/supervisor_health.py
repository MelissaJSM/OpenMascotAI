# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/supervisor_health.py
# SupervisorHealthMixin — 헬스 폴링/프로브 메서드군 (Ui/server_control 줄 670~789 이식).
# Core/manager/supervisor.py의 Supervisor에 믹스인된다 — 단독 사용 불가.
# 전제 속성(전부 Supervisor.__init__에서 초기화): self.procs / self.host /
#   self.port / self._poll_task / self._generation / self._overall / self._service
# 전제 메서드(Supervisor 코어 제공): snapshot / _publish / _set_overall /
#   _set_overall_quiet / _set_service_quiet
# 기동 성공 뒤 supervisor가 _poll_health_ready()를 불러 1초 틱 폴 태스크를 띄우고, 각 틱마다 main /health·
# /hb/state·llama-server(llm/asr) /health·TTS/오디오 소켓·API 프로바이더 health를 프로브해 서비스 상태를 갱신한다.
# main 프로브는 접속 토큰이 켜져 있으면 Bearer를 싣는다(_get_main, 보안 S2 2단계 — 바인드가 LAN 주소인 구성).
# EN: Health-polling mixin for Supervisor — a 1s asyncio task probes the main server, heartbeat state,
#     llama-server (LLM/ASR), TTS/audio sockets and (in API mode) the provider, writing service states
#     only when the poller's generation still matches the current session. Started via _poll_health_ready().
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging

import Core.runtime.server_config as server_config
from Core.runtime import access_guard
from Core.runtime.process_utils import probe_host
from Core.runtime.ui_text import ui_of, ui_text

logger = logging.getLogger("system.server_control.health")

API_PROBE_EVERY_TICKS = 60      # API 모드 도달성 확인 주기(폴링 1초 기준 = 60초)


async def _get_main(client, url: str):
    """메인 서버 GET 한 번 — 접속 토큰이 켜져 있으면 Bearer를 싣는다(보안 S2 2단계: 바인드가 LAN 주소면 이 프로브도 루프백이
    아니라 토큰 없이는 401로 '준비 중'에 갇힌다). 꺼져 있으면 예전과 똑같은 요청이다. 토큰은 요청마다 읽는다(실행 중 변경 반영)."""
    headers = access_guard.auth_headers()
    return await (client.get(url, headers=headers) if headers else client.get(url))


class SupervisorHealthMixin:
    """Supervisor의 헬스 폴링/프로브 부분 (본문은 분리 당시 그대로 유지한다)."""

    def _poll_health_ready(self, interval: float = 1.0):
        """상태 폴링 태스크를 (재)기동한다 — 원본 QTimer.start에 해당."""
        if self._poll_task:
            self._poll_task.cancel()
        # 생성 시점의 세대를 캡처한다. 원본 QTimer는 stop()에서 동기적으로 멎어
        # 이 문제가 없었지만, asyncio 태스크의 취소는 비동기라 취소가 실제로
        # 전달되기 전까지 구세대 폴러가 계속 돌 수 있다. 그 사이 새 세션이 뜨면
        # 구세대가 새 세션 상태(또는 보존해야 할 오류 상태)를 덮어쓰므로,
        # _watch/_on_finished와 같은 방식으로 세대가 어긋나면 아무것도 쓰지 않는다.
        self._poll_task = asyncio.create_task(self._poll_loop(interval, self._generation))

    def _gen_ok(self, generation: int) -> bool:
        """이 폴러가 아직 현재 세션의 것인지 — 상태를 쓰기 직전마다 확인한다."""
        return generation == self._generation

    async def _poll_loop(self, interval: float, generation: int):
        """폴 태스크 본체. 예외로 조용히 죽으면 상태 표시가 그 자리에 얼어붙은 채
        아무도 모르므로, 취소가 아닌 예외는 반드시 로그로 남긴다."""
        try:
            await self._poll_forever(interval, generation)
        except asyncio.CancelledError:
            raise                                   # 정상적인 정지 경로 — 삼키지 않는다
        except Exception:
            logger.exception("상태 폴링이 예외로 중단되었습니다")

    async def _poll_forever(self, interval: float, generation: int):
        """폴링 루프 — 세대가 유효한 동안 매 틱 모든 프로브를 병렬로 돌리고, 스냅샷이 바뀐 틱에만 발행한다.
        main 프로세스가 사라지면 _on_poll_main_gone 처리 후 루프를 끝낸다."""
        import httpx

        main_host = probe_host(self.host)
        url_health = f"http://{main_host}:{self.port}/health"
        url_hb = f"http://{main_host}:{self.port}/hb/state"
        url_llm = (f"http://{probe_host(server_config.PORTS.LLAMA_HOST)}:"
                   f"{server_config.PORTS.LLAMA_PORT}/health")
        url_asr = (f"http://{probe_host(server_config.PORTS.ASR_HOST)}:"
                   f"{server_config.PORTS.ASR_PORT}/health")
        async with httpx.AsyncClient(timeout=1.0) as client:
            while self._gen_ok(generation):
                if not self.procs["main"].alive:
                    self._on_poll_main_gone()
                    return
                before = self.snapshot()
                # 프로브 하나가 터져도 나머지 결과와 다음 틱은 살린다.
                results = await asyncio.gather(
                    self._probe_main(client, url_health, generation),
                    self._probe_hb(client, url_hb, generation),
                    self._probe_llm_any(client, url_llm, generation),
                    self._probe_asr(client, url_asr, generation),
                    self._probe_tts(generation),
                    self._probe_audio(generation),
                    return_exceptions=True,
                )
                for r in results:
                    if isinstance(r, BaseException):
                        logger.debug(f"상태 프로브 실패: {r!r}")
                if not self._gen_ok(generation):
                    return
                # 틱 배치 발행 — 프로브들은 quiet로 썼으므로 여기서 한 번만 낸다.
                if self.snapshot() != before:
                    self._publish()
                await asyncio.sleep(interval)

    def _on_poll_main_gone(self):
        """폴링 중 main이 조용히 사라진 경우 (원본 _poll_tick의 NotRunning 분기).

        오류 teardown 뒤에는 폴 태스크가 이미 취소돼 있어 정상적으로는 여기 오지
        않지만, 취소 전달과 _on_finished(비정상 종료)가 경합하면 여기서 "오류
        발생"을 "stopped"로 덮을 수 있다 — 오류 표시는 보존한다 (I1 계약).
        """
        if self._overall == "오류 발생":   # loc-ignore — 상태 값 비교(표시는 웹 t(overall))
            return
        for k in ("in", "out", "audio"):
            self._service[k] = "stopped"
        self._set_overall("stopped")

    async def _probe_main(self, client, url, generation: int):
        """메인 서버 /health를 찔러 "in" 서비스 상태(ready/booting)를 정한다(접속 토큰이 켜져 있으면 싣는다 — _get_main)."""
        try:
            r = await _get_main(client, url)
            ok = (r.status_code == 200)
        except Exception:
            ok = False
        # 응답을 기다리는 사이 세션이 바뀌었거나 main이 죽었으면 쓰지 않는다
        # (원본 _on_health_done의 NotRunning 가드에 해당 — stopped 전환 자체는
        # 다음 루프 선두의 _on_poll_main_gone이 오류 보존까지 따져 처리한다).
        if not self._gen_ok(generation) or not self.procs["main"].alive:
            return
        self._apply_main_health(ok)

    def _apply_main_health(self, ok: bool):
        """원본 _on_health_done(줄 740~756)의 상태 규칙 (발행은 틱 끝에서 일괄)."""
        if ok:
            self._set_service_quiet("in", "running(ready)")
            if self._overall in ("running(process)", "running(booting)", "restarting"):
                self._set_overall_quiet("running(process)")
        else:
            self._set_service_quiet("in", "running(booting)")
            if self._overall != "restarting":
                self._set_overall_quiet("running(booting)")

    async def _probe_hb(self, client, url, generation: int):
        """메인 서버 /hb/state를 찔러 "out" 서비스 상태(ready/idle/booting)를 정한다 — 접속 클라이언트 유무까지 본다."""
        # reachable: /hb/state 응답을 정상적으로 받음(서버 자체는 살아있음)
        # active: 그 중에서도 접속 중인 출력 클라이언트가 1개 이상 있음
        reachable = active = False
        try:
            r = await _get_main(client, url)
            if r.status_code == 200:
                reachable = True
                active = int(r.json().get("active_count", 0)) >= 1
        except Exception:
            reachable = active = False
        if not self._gen_ok(generation) or not self.procs["main"].alive:
            return
        self._apply_hb(reachable, active)

    def _apply_hb(self, reachable: bool, active: bool):
        """원본 _on_hb_done(줄 774~789)의 상태 규칙.

        서버는 응답하지만 접속된 클라이언트가 없는 경우(idle)를, 아직 응답조차
        없는 진짜 부팅 중 상태와 구분한다. (발행은 틱 끝에서 일괄)"""
        if active:
            s = "running(ready)"
        elif reachable:
            s = "running(idle)"
        else:
            s = "running(booting)"
        self._set_service_quiet("out", s)
        if reachable and self._overall == "running(booting)":
            self._set_overall_quiet("running(process)")

    async def _probe_llm_any(self, client, url, generation: int):
        """로컬은 llama-server /health(매 틱), API 모드는 프로바이더 health()(60틱마다 1회)."""
        if server_config.is_api_mode():
            await self._probe_llm_api(generation)
        else:
            await self._probe_llm(client, url, generation)

    async def _probe_llm_api(self, generation: int):
        """API 모드의 LLM 프로브 — 매 틱 카운터만 올리고 API_PROBE_EVERY_TICKS마다 한 번 프로바이더 health()를
        워커 스레드에서 부른다(외부 HTTP라 매초 찌르면 과금·차단 위험)."""
        self._api_probe_tick += 1
        if (self._api_probe_tick - 1) % API_PROBE_EVERY_TICKS != 0:
            return
        from Core.llm.providers import registry
        try:
            status = await asyncio.to_thread(lambda: registry.active().health())
        except Exception as e:      # noqa: BLE001
            status = {"status": "down", "detail": f"{type(e).__name__}: {e}"[:200]}
        if not self._gen_ok(generation):
            return
        self._apply_api_health(status)

    def _apply_api_health(self, status: dict):
        """프로바이더 health() 결과({"status", "detail"})를 "llm" 서비스 상태와 스냅샷 힌트(_llm_api_hint)에 반영한다."""
        if status.get("status") == "ok":
            self._llm_api_hint = ""
            self._set_service_quiet("llm", "running")
        else:
            # 프로바이더 health의 detail_i18n을 살려 둔다 — 스냅샷 reason_i18n으로 웹이 번역(monitoring.js tMsg)
            self._llm_api_hint = (ui_of(status, "detail") if status.get("detail")
                                  else str(status.get("status") or "") or ui_text("연결 실패"))
            self._set_service_quiet("llm", "error")

    async def _probe_llm(self, client, url, generation: int):
        """로컬 모드의 LLM 프로브 — llama-server /health (공용 프로브 위임)."""
        await self._probe_llama_server("llm", client, url, generation)

    async def _probe_asr(self, client, url, generation: int):
        """ASR도 llama-server라 준비 판정 기준이 LLM과 같다. 비활성화(disabled)면
        프로세스가 없으므로 아무것도 건드리지 않는다."""
        await self._probe_llama_server("asr", client, url, generation)

    async def _probe_llama_server(self, name: str, client, url, generation: int):
        """llama-server형 서비스(llm/asr) 공용 프로브 — 모델 로딩 중에도 포트를 열기
        때문에 소켓 연결만으로는 준비 여부를 알 수 없다. /health가 200이면 running,
        그 외(503=로딩 중)는 booting. 프로세스가 살아 있을 때만 갱신한다."""
        if not self.procs[name].alive:
            return
        try:
            r = await client.get(url)
            ok = (r.status_code == 200)
        except Exception:
            ok = False
        if not self._gen_ok(generation) or not self.procs[name].alive:
            return
        self._apply_llama_health(name, ok)

    def _apply_llama_health(self, name: str, ok: bool):
        """llama-server형 서비스 상태 규칙 — /health 200이면 running, 아니면 booting (발행은 틱 끝에서 일괄)."""
        self._set_service_quiet(name, "running" if ok else "booting")

    async def _probe_tts(self, generation: int):
        """원본 _check_sub_server_status — 프로세스가 살아 있을 때만 갱신한다
        (꺼짐/오류 표시를 booting으로 되돌리지 않기 위함)."""
        if not self.procs["tts"].alive:
            return
        ok = await self._can_connect(probe_host(server_config.PORTS.TTS_HOST),
                                     server_config.PORTS.TTS_PORT)
        if not self._gen_ok(generation) or not self.procs["tts"].alive:
            return
        self._set_service_quiet("tts", "running" if ok else "booting")

    async def _probe_audio(self, generation: int):
        """오디오 서버는 메인 프로세스 안에서 돈다 — main이 살아 있을 때만 본다."""
        if not self.procs["main"].alive:
            return      # stopped 전환은 _on_poll_main_gone이 일괄 처리한다
        ok = await self._can_connect(probe_host(server_config.PORTS.AUDIO_SERVER_HOST),
                                     server_config.PORTS.AUDIO_SERVER_PORT)
        if not self._gen_ok(generation) or not self.procs["main"].alive:
            return
        self._set_service_quiet("audio", "running" if ok else "booting")

    async def _can_connect(self, host: str, port: int) -> bool:
        """TCP 연결이 0.2초 안에 되는지만 본다 (HTTP 없는 TTS/오디오 서버용). 실패·타임아웃은 False."""
        try:
            _, w = await asyncio.wait_for(asyncio.open_connection(host, port), timeout=0.2)
            w.close()
            # 원본의 동기 socket close와 정합 — 반환 시점에 소켓이 실제로 닫혀 있어야
            # 매 틱 열리는 프로브 연결이 반쯤 닫힌 채 쌓이지 않는다.
            try:
                await w.wait_closed()
            except (OSError, ConnectionError):
                pass
            return True
        except (OSError, asyncio.TimeoutError):
            return False
