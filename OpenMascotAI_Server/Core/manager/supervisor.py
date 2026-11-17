# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/supervisor.py
# 메인/LLM/TTS/ASR 자식 프로세스 기동·감시 (Ui/server_control.py 포팅, asyncio).
# 상태 문자열·기동 인자 구성은 기존과 동일하게 유지한다. 진단(Core/runtime/failure_diagnosis.Diagnosis)은 _report_diagnosis
# 하나로 [진단] 원인·해결·자세히·근거 줄을 남기고 상태 스냅샷의 diagnosis에 보고 번호(seq)와 함께 싣는다(스펙 2026-10-13
# control-panel-ui §6-1 — 웹 홈 '문제' 카드). 새 기동(곧바로 알린다)과 사용자 정지가 지운다.
# 이 파일은 Supervisor 코어(상태 관리·start/stop/restart·감시·오류 처리)만 담고,
#   - 개별 프로세스 래퍼는 Core/manager/managed_process.py (재export됨),
#   - 헬스 폴링/프로브는 Core/manager/supervisor_health.py (믹스인),
#   - 기동 준비/실행은 Core/manager/supervisor_launch.py (믹스인)으로 나뉜다.
# 진입점: Core/manager/app.py의 create_app이 인스턴스를 만들어 app.state.supervisor에 두고,
#   routes/system.py(start/stop/restart)·routes/config.py·routes/db.py·lifespan 종료·업데이트 적용이
#   start()/stop()/restart()를 부른다. 메인이 RESTART_EXIT_CODE(메인의 /restart 요청)로 끝나면 감시자가
#   restart()와 같은 경로의 전체 재시작을 예약한다(_schedule_restart_request). 메인이 그 밖의 비-0 코드로 죽으면
#   다른 서비스와 같은 오류 정리로 LLM·TTS·ASR까지 내린다(조사 A2 #15 — VRAM을 쥔 형제가 남지 않게).
# TTS가 준비(포트 열림) 전에 죽으면 같은 인자·같은 키로 한 번만 다시 띄운다(_schedule_tts_retry, 보고서 D4).
# TTS·ASR이 준비 뒤(실행 중)에 죽으면 서버 전체를 내리지 않고 그 프로세스만 기동 한 번에 AUX_RESTART_MAX번까지 다시 띄운다
# (_schedule_aux_restart — 경고 줄·램프 '준비 중', 점검 2026-11-17 S-12). 상한을 넘으면 예전처럼 [진단]과 전체 정리.
# 정지는 기동 검사와 같은 포트 규칙(꺼진 서비스 포트는 건드리지 않음)을 쓰고, 서비스 하나가 터져도 끝까지 간다(D1).
# 기동할 때의 설정 스냅샷(launch_settings)을 기억한다 — 설정 저장·프로필 불러오기의 재시작 판정이 "지금 떠 있는 서버"와
# 비교한다(보고서 F17, 검토 S8 #5). 이번 기동의 비밀값(보조 서버 키·메인 llama-server 키)은 child_secret_values로 준다.
# 데이터 되돌리기(routes/db.py POST /api/db/import)는 run_while_idle로 돈다 — 자식 프로세스가 하나도 없을 때만, 수명 잠금을 쥔 채.
# 수명 잠금을 누가 쥐고 있는지는 lifecycle_busy로 알린다 — 컨셉 만들기(concept_gen.generate 로컬 모드)가 다시 시작의 틈을 막는 데 쓴다.
# 다시 시작은 멈추는 동안·쉬는 동안에도 overall "restarting"을 그대로 두고(정지 끝의 "stopped"를 내지 않는다), 새 기동에서 웹이 '켜는 중'으로
# 보는 첫 램프(부품 booting·메인 직전 running(process))가 나갈 때 함께 내린다 — 예전에는 그 틈에 홈이 0.4초쯤 '서버가 꺼져 있습니다'로, 캐릭터
# 탭이 '서버가 꺼져 있다'로 깜빡였다(관리 패널 홈 최종 검토). 쉼·기동이 예외·취소로 끊겨도 "stopped"로 내린다(8단계 검토).
# EN: Supervisor core — owns the four ManagedProcess wrappers (main/llm/tts/asr), the status snapshot
#     published on the event bus, start/stop/restart serialized by one asyncio.Lock, exit watchers with
#     generation/attempt guards, and error teardown. Created in app.create_app; driven by routes/system.py.
#     A main exit with RESTART_EXIT_CODE (the main server's /restart) schedules a full restart; any other
#     non-zero main exit tears the siblings down. A TTS crash before it is ready is retried once (same key).
#     Remembers the settings snapshot each launch used (for restart decisions) and this launch's secrets.
#     run_while_idle runs a blocking job (the DB restore) under the lifecycle lock, only while no child is alive;
#     lifecycle_busy tells whether that lock is held (local concept generation stays out of the restart gap).
#     A restart keeps overall "restarting" through the stop and the pause and leaves it with the first "starting" lamp of the
#     new start (a part booting, or the main's running(process)); a failed or cancelled pause/start still lowers it to stopped.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import copy
import logging
import os

import Core.runtime.server_config as server_config
from Core.runtime import failure_diagnosis as fd
from Core.runtime.failure_diagnosis import diagnose
from Core.manager.managed_process import ManagedProcess
from Core.manager.supervisor_health import SupervisorHealthMixin
from Core.manager.supervisor_launch import TTS_KEY_ENV, SupervisorLaunchMixin
from Core.runtime.process_utils import force_free_port
from Core.runtime.runtime_control import RESTART_EXIT_CODE
from Core.runtime.ui_text import ui_fields, ui_str, ui_text, ui_value

logger = logging.getLogger("system.server_control")

WAITER_JOIN_TIMEOUT = 5.0    # 취소한 감시 태스크를 회수하며 기다리는 상한 (초)
TTS_BOOT_RETRY_DELAY_S = 3.0  # 준비 전에 죽은 TTS를 다시 띄우기 전에 쉬는 시간 (초, 보고서 D4)
# 실행 중(준비 뒤)에 죽은 보조 서버(TTS·ASR)를 그 프로세스만 다시 띄우는 횟수 상한(기동 한 번에)과 다시 띄우기 전에 쉬는 시간(초).
# 상한을 넘으면 예전처럼 [진단]을 남기고 전체를 내린다 — 되풀이해 죽는 원인(메모리 부족 등)을 끝없이 되살리지 않는다(점검 2026-11-17 S-12).
AUX_RESTART_MAX = 2
AUX_RESTART_DELAY_S = 3.0
_AUX_LABELS = {"tts": "TTS", "asr": "ASR"}                       # 로그 머리
_AUX_FEATURES = {"tts": "목소리", "asr": "음성 인식"}            # loc-ignore — 로그 문구(다시 띄우는 동안 멈추는 기능 이름)


class Supervisor(SupervisorHealthMixin, SupervisorLaunchMixin):
    """메인/LLM/TTS/ASR 프로세스의 수명을 관리한다.

    ※ 인스턴스를 생성한 이벤트 루프보다 오래 쓰지 말 것 — asyncio.Lock이 최초
    사용 시점의 루프에 지연 바인딩되므로 다른 루프에서 쓰면 깨진다.
    """

    @property
    def host(self) -> str:
        """메인 서버 바인드 주소 — 생성 때 넘긴 값, 없으면 지금의 PORTS.MAIN_SERVER_HOST(설정 변경을 다음 기동에 반영)."""
        return self._host if self._host is not None else server_config.PORTS.MAIN_SERVER_HOST

    @property
    def lifecycle_busy(self) -> bool:
        """수명 잠금(_lock — start·stop·restart·데이터 되돌리기가 쥔다)을 누가 쥐고 있는가. 켜는 중·멈추는 중·다시 시작 중이면 참이고,
        다시 시작의 멈춤과 켜기 사이(프로세스가 하나도 없는 틈)도 참이다 — 컨셉 만들기(concept_gen.generate 로컬 모드)가 그 틈에 같은
        LLAMA_PORT로 임시 대화 엔진을 띄우지 않게 이것도 본다."""
        return self._lock.locked()

    def tts_api_key(self) -> str:
        """이번 기동에서 TTS 서버에 준 키(없으면 "") — 관리 패널 미리듣기(보고서 F18)가 TTS 서버를 직접 부를 때 싣는다."""
        return self._child_api_keys.get(TTS_KEY_ENV, "")

    def child_secret_values(self) -> list:
        """이번 기동의 비밀값 — 보조 서버(TTS·ASR)에 준 키와 메인 llama-server 키(LLAMA_API_KEY). 진단 묶음(보고서 F12)이
        로그에서 글자 그대로 가린다. 새 기동 준비(_prepare_environment)가 지운다."""
        values = [value for value in self._child_api_keys.values() if value]
        if self._llm_api_key:
            values.append(self._llm_api_key)
        return values

    def launch_settings(self) -> dict | None:
        """메인 서버를 마지막으로 띄울 때의 설정 스냅샷(복사본) — 아직 띄운 적이 없으면 None.
        설정 저장·프로필 불러오기가 실행 중인 서버와 비교해 재시작 여부를 정한다(config_service.restart_plan의 running)."""
        return copy.deepcopy(self._launch_settings) if self._launch_settings is not None else None

    def _remember_launch_settings(self) -> None:
        """지금 설정을 이번 기동의 설정으로 기억한다(_start_locked가 자식을 띄우기 직전에 부른다 — 메인 서버는 같은 DB 값을 읽는다)."""
        self._launch_settings = server_config.snapshot()

    def __init__(self, bus, workdir: str, module_spec: str = "Core.server.app:app",
                 host: str | None = None, port: int | None = None,
                 venv_dir: str | None = None, python_exe: str | None = None):
        """상태 사전·프로세스 래퍼 4개·세대/시도 토큰·직렬화 락을 초기화한다(프로세스는 아직 띄우지 않는다).

        host/port: 메인 서버 바인딩(host가 None이면 매 기동 때의 PORTS, port가 None이면 생성 시점의 PORTS).
        venv_dir/python_exe: 자식 파이썬 선택 힌트.
        """
        self.bus = bus
        self.workdir = os.path.abspath(workdir)
        self.module_spec = module_spec
        # host는 넘기지 않으면 읽을 때마다 PORTS를 본다 — 관리 패널의 '다른 기기에서 접속 허용'이 바인드를 바꾸면 패널을 다시
        # 켜지 않아도 다음 기동(설정 적용 뒤 재시작)이 새 주소로 뜬다(보안 S2 2단계). port는 생성 시점의 PORTS 그대로다.
        self._host = host
        self.port = port if port is not None else server_config.PORTS.MAIN_SERVER_PORT
        self.venv_dir = venv_dir
        self.python_exe = python_exe
        self.procs = {
            "main": ManagedProcess("Main", "[main]"),
            "llm": ManagedProcess("LLM", "[llm-proc]"),
            "tts": ManagedProcess("TTS", "[tts-proc]"),
            "asr": ManagedProcess("ASR", "[asr-proc]"),
        }
        self._overall = "stopped"
        self._service = {"in": "stopped", "out": "stopped", "llm": "stopped",
                         "tts": "stopped", "asr": "stopped", "audio": "stopped"}
        self._error_hint = False
        self._intentional_stop = False
        self._waiters: list[asyncio.Task] = []
        self._poll_task: asyncio.Task | None = None   # 상태 폴링 (_poll_health_ready)
        # 메인이 /restart 요청으로 RESTART_EXIT_CODE로 끝났을 때 예약한 전체 재시작 (_schedule_restart_request)
        self._restart_task: asyncio.Task | None = None
        # 세션 세대 — 기동할 때마다 +1 한다. 감시 태스크는 생성 시점의 세대를
        # 캡처하고, 세대가 어긋난 종료 이벤트는 무시한다. Main만 크래시해 남은
        # 고아 감시자가 뒤늦게 발화해 새 세션을 teardown하는 사고를 막는다.
        self._generation = 0
        # LLM 백엔드 결정 (스펙 2026-09-07) — ASR·상태 표시가 재사용한다
        self.llm_backend_decision = None
        self._llm_gpus: list = []
        # CUDA 자동 모드 기동 판정 창 — True인 동안 LLM 종료는 폴백 절차가 처리한다
        self._llm_fallback_pending = False
        # LLM 기동 시도 번호 — 기동할 때마다 +1 한다. 세대(_generation)가 세션을
        # 가르듯 이 토큰은 같은 세션 안의 CUDA→Vulkan 재시도를 가른다.
        self._llm_attempt = 0
        # 이번 기동에서 TTS·ASR에 준 키(env 이름 → 값) — 메인 서버 env에도 같은 값을 싣는다(보안 부록 S9).
        # _prepare_environment가 기동마다 비운다(supervisor_launch).
        self._child_api_keys: dict[str, str] = {}
        # 이번 기동의 메인 llama-server 키(LLAMA_API_KEY) — 진단 묶음이 가린다. _start_llm이 채우고 _prepare_environment가 비운다.
        self._llm_api_key = ""
        # 메인 서버를 띄울 때의 설정 스냅샷(launch_settings) — 실행 중 서버와 비교하는 재시작 판정용(검토 S8 #5)
        self._launch_settings: dict | None = None
        # TTS 기동 크래시 1회 재시도(보고서 D4) — _start_tts가 기동마다 초기화한다.
        self._tts_launch: tuple | None = None   # (program, args, cwd, env) — 재시도는 같은 인자·같은 키로 띄운다
        self._tts_ready_seen = False            # 이번 기동에서 TTS가 한 번이라도 준비(포트 열림)됐는지
        self._tts_retry_used = False            # 이번 기동의 재시도를 이미 썼는지
        self._tts_retry_task: asyncio.Task | None = None
        # 실행 중에 죽은 보조 서버만 다시 띄우기(점검 2026-11-17 S-12) — TTS는 위 _tts_launch·_tts_ready_seen을 같이 쓰고, ASR은
        # _start_asr가 채우는 _asr_launch(같은 인자·같은 키)·_asr_ready_seen을 쓴다. 횟수는 기동마다 0부터(_start_tts·_start_asr).
        self._asr_launch: tuple | None = None   # (program, args, cwd, env)
        self._asr_ready_seen = False            # 이번 기동에서 ASR이 한 번이라도 준비(/health 200)됐는지
        self._aux_restarts = {"tts": 0, "asr": 0}
        self._aux_restart_tasks: dict[str, asyncio.Task] = {}
        # 기동 전 포트 검사가 남긴 충돌 — (포트, 그 포트를 쥔 남의 프로세스 목록) 또는 None. [진단]에 이름을 싣는다(D1).
        self._port_conflict: tuple | None = None
        # 마지막 진단 — 상태 스냅샷의 diagnosis 모양(failure_diagnosis.Diagnosis.to_payload에 보고 번호 seq를 더한 dict) 또는
        # None(웹 홈 '문제' 카드, 스펙 2026-10-13 control-panel-ui §6-1). _report_diagnosis가 보고 때 한 번 만들어 채우고, 새
        # 기동(_start_locked)과 사용자 정지(_stop_locked)가 지운다. 보고 번호는 보고마다 +1이고 지워도 되돌리지 않는다 — 같은
        # 실패가 다시 나도 웹이 '닫은 그 진단'과 '새로 난 진단'을 가른다.
        self._diagnosis: dict | None = None
        self._diagnosis_seq = 0
        # 다시 시작의 기동 중 — "restarting"을 웹이 '켜는 중'으로 보는 첫 램프(부품 booting — _set_service)와 함께 내릴 차례다. _start_locked가
        # 세우고, overall이 "restarting" 밖으로 바뀌면(메인 직전 running(process)·오류·정지) 함께 내려간다(_set_overall_quiet)
        self._restart_lamp_pending = False
        # API 모드(스펙 2026-09-10) — llama-server 없이 외부 API 도달성으로 llm 램프를 정한다.
        self._llm_api_hint = ""          # 램프가 error일 때의 사유(키 미설정·거부·연결 실패)
        self._api_probe_tick = 0         # 60틱마다 1회 GET /models
        # start/stop/restart 직렬화. 관리 API 핸들러는 fire-and-forget(create_task)라
        # 핸들러 계층에서 막을 수 없고, _handle_unexpected_exit → stop은 HTTP 밖에서
        # 들어온다. 락은 공개 메서드에서만 잡고 내부 정리는 _*_locked를 직접 부른다
        # (start() 내부 실패 정리가 stop()을 부르면 단순 락은 자기 자신에 걸린다).
        self._lock = asyncio.Lock()

    # ── 상태 관리 ────────────────────────────────────────────────
    def snapshot(self) -> dict:
        """status 이벤트 payload — overall·서비스별 램프·error_hint·running(메인 생존)·provider_mode·llm_backend·
        diagnosis(마지막 진단의 구조 Diagnosis.to_payload + 보고 번호 seq — 없으면 None, 웹 홈 '문제' 카드가 그린다. 부를
        때마다 새 사본이다)."""
        return {"overall": self._overall, **self._service,
                "error_hint": self._error_hint, "running": self.procs["main"].alive,
                "provider_mode": server_config.LLM.PROVIDER_MODE,
                "llm_backend": self._llm_backend_payload(),
                "diagnosis": copy.deepcopy(self._diagnosis)}

    def _llm_backend_payload(self) -> dict:
        """상태 스냅샷의 llm_backend — 로컬은 백엔드 결정(전이면 active None), API 모드는 프리셋·모델."""
        if server_config.is_api_mode():
            model = server_config.API.MODEL or ui_text("(모델 미지정)")
            return {"active": "api", **ui_fields("label", "API · {0} · {1}", server_config.API.PRESET, model),
                    **ui_value("reason", self._llm_api_hint)}
        d = self.llm_backend_decision
        if d is None:
            return {"active": None, "label": "", "reason": "", "reason_i18n": None}
        return {"active": d.backend.name, "label": d.backend.label, **ui_value("reason", d.reason)}

    def _publish(self):
        """현재 스냅샷을 status 이벤트로 발행한다(WS 구독자·상태 카드가 받는다)."""
        self.bus.publish("status", self.snapshot())

    # _quiet 계열은 상태만 쓰고 발행하지 않는다 (로그는 그대로 남긴다).
    # 헬스 폴링은 한 틱에 6개 프로브가 상태를 만지므로 매 쓰기마다 발행하면
    # 아무것도 안 변한 초에도 이벤트가 6건씩 나간다 — 폴러는 quiet로 쓰고
    # 틱 끝에서 달라졌을 때만 한 번 발행한다. 폴링 외 경로(_on_finished, stop 등)는
    # 즉시 발행하는 아래 공개 setter를 그대로 쓴다.
    def _set_overall_quiet(self, s: str):
        """전체 상태만 바꾼다(발행 없음). 실제로 달라질 때만 상태 변경 로그를 남긴다. "restarting" 밖의 값이면 다시 시작의 기동이 내릴
        차례(_restart_lamp_pending)도 끝난다 — 이미 내려갔다."""
        if s != "restarting":
            self._restart_lamp_pending = False
        if s != self._overall:
            logger.info(f"상태 변경: {self._overall} -> {s}")
            self._overall = s

    def _set_service_quiet(self, name: str, s: str):
        """서비스 램프(in/out/llm/tts/asr/audio) 하나만 바꾼다(발행 없음).

        TTS가 running이 되면(헬스 폴러가 포트 열림을 봤다) 이번 기동의 준비 완료로 기록한다 — 그 뒤의 크래시는
        기동 크래시가 아니라 재시도하지 않는다(보고서 D4). 이후 프로브가 잠깐 booting으로 흔들려도 기록은 남는다.
        """
        self._service[name] = s
        if name == "tts" and s == "running":
            self._tts_ready_seen = True
        elif name == "asr" and s == "running":
            self._asr_ready_seen = True         # 준비 뒤의 크래시만 그 프로세스만 다시 띄운다(_aux_restart_allowed)

    def _set_overall(self, s: str):
        """전체 상태를 바꾸고 즉시 발행한다."""
        self._set_overall_quiet(s)
        self._publish()

    def _set_service(self, name: str, s: str):
        """서비스 램프 하나를 바꾸고 즉시 발행한다. 다시 시작의 기동 중이면(_restart_lamp_pending — _start_locked) 웹 launching()이 '켜는 중'으로
        보는 첫 램프(booting)와 같은 프레임에서 "restarting"을 내린다 — 그 앞의 다른 램프(키 없는 API 모드의 대화 모델 error, 끈 목소리의
        disabled)는 아직 "restarting"과 함께 나간다(예전에는 그 프레임에서 '서버가 꺼져 있습니다'+[시작]으로 깜빡였다 — 8단계 검토)."""
        self._set_service_quiet(name, s)
        if s == "booting" and self._restart_lamp_pending and self._overall == "restarting":
            self._set_overall_quiet("stopped")
        self._publish()

    def _mark_error_hint(self):
        """Ui/server_status_view.mark_error_hint와 동일 의미."""
        self._error_hint = True
        self._service["llm"] = "error"
        # TTS 비활성화 시에는 TTS가 기동 대상이 아니므로 오류로 표시하지 않는다.
        self._service["tts"] = ("error" if int(getattr(server_config.TTS, "TTS_MODE", 0)) != 0
                                else "disabled")
        # ASR도 비활성화 시에는 기동 대상이 아니므로 오류로 표시하지 않는다 (TTS와 동일 규칙).
        self._service["asr"] = ("error" if bool(getattr(server_config.ASR, "ASR_ENABLED", False))
                                else "disabled")
        self._service["audio"] = "error"
        self._publish()

    # ── 수명 주기 ────────────────────────────────────────────────
    async def start(self):
        """모든 서버 프로세스를 시작합니다 (다른 기동/정지와 직렬화된다)."""
        async with self._lock:
            await self._start_locked()

    async def _start_locked(self):
        """기동 본문(락 보유 상태에서 호출) — 잔여물 회수 → 세대 +1 → 포트 정리 → 서비스별 기동 → 헬스 폴링.

        어느 단계든 실패하면 그 단계 안에서 오류 표시·정리를 끝내고 조용히 return한다(예외 없음).
        """
        if self.procs["main"].alive:
            logger.info("이미 메인 서버가 실행 중입니다.")
            return

        # 이전 세션의 잔여물 회수 — Main만 크래시하면 LLM/TTS 프로세스와 그
        # 감시자가 고아로 남는다. 그대로 두면 이번 기동의 포트 정리가 고아를
        # 죽이는 순간 구세대 감시자가 발화해 새 세션을 teardown한다.
        # (세대 가드와 병용하는 1차 방어 — 고아 자체를 없앤다.)
        if self._waiters or any(mp.alive for mp in self.procs.values()):
            logger.info("이전 세션의 잔여 프로세스를 정리하고 시작합니다.")
            await self._stop_locked(keep_restarting=self._overall == "restarting")

        # 새 세션 세대 — 여기서 올려야 위 정리로 깨어난 구세대 이벤트까지 무시된다.
        self._generation += 1

        # 재기동이므로 지난 오류 흔적(오류 표시·진단)을 먼저 해제하고 바로 알린다 — 지난 문제 카드가 기동 단계가 처음 상태를
        # 내보낼 때까지(몇 초) 남지 않게.
        self._intentional_stop = False
        self._error_hint = False
        self._diagnosis = None
        self._publish()

        # 1. 포트 점유 확인 및 정리
        if not await asyncio.to_thread(self._check_and_free_startup_ports):
            self._log_port_conflict_diagnosis()
            self._mark_error_hint()
            self._set_overall(ui_str("오류 발생"))
            return

        # 이전 세션 출력이 새 진단을 오염시키지 않게 링버퍼 초기화
        for mp in self.procs.values():
            mp.pipeline.reset()
        logger.info(f"서버 시작 (WorkDir: {self.workdir})")
        # 이번 기동이 쓰는 설정을 기억한다 — 이후 설정 저장의 재시작 판정이 떠 있는 서버와 비교한다(F17, 검토 S8 #5)
        self._remember_launch_settings()

        # 2. 환경 변수 설정 — 서브 프로세스 env는 LLAMA_API_KEY가 들어가기 전의
        # 메인 env 사본이다 (키는 _start_llm이 env에만 넣는다).
        env = self._prepare_environment()
        env_llm = dict(env)
        env_tts = dict(env)
        # ASR도 GPU 가시성이 오염되지 않은 기본 env 사본에서 출발한다 —
        # LLM 쪽 사본(백엔드별 가시성 키가 얹힌다)을 재사용하면 안 된다.
        env_asr = dict(env)
        pyexe = self._pick_python_exe()

        # 다시 시작이면 여기까지 "restarting"이다(_restart_locked — 멈추는 동안·쉬는 동안 홈이 '꺼져 있습니다'로 깜빡이지 않게). 웹
        # launching()이 '켜는 중'으로 보는 첫 램프 — 부품의 booting(_set_service)이나 메인 직전의 running(process)(_start_main) — 가 나가는
        # 프레임에서 함께 내린다: 그 프레임부터는 처음 켤 때와 같은 '켜는 중'(웹 service_state.launching)이라 대화 모델을 불러오는 동안에도
        # 홈의 [중지]를 누를 수 있다. 그 앞에 나가는 램프(키 없는 API 모드의 대화 모델 error 등)는 아직 "restarting"과 함께다 — 예전에는 여기서
        # 내려 그 프레임에서 홈이 '서버가 꺼져 있습니다'+[시작]으로 깜빡였다(8단계 검토)
        self._restart_lamp_pending = self._overall == "restarting"

        # 3~5. 서비스별 기동 — 하나라도 실패하면 그 안에서 정리까지 끝내고 중단한다.
        if server_config.is_api_mode():
            if not await self._start_llm_api(env):
                return
        elif not await self._start_llm(env, env_llm):
            return
        if not await self._start_tts(env_tts, pyexe):
            return
        if not await self._start_asr(env_asr):
            return
        if not await self._start_main(env, pyexe):
            return

        # 6. 상태 폴링 시작 (원본 start() 줄 392와 같은 위치)
        self._poll_health_ready()

    async def _spawn(self, name: str, program: str, args: list[str],
                     cwd: str, env: dict | None) -> bool:
        """프로세스를 띄우고 감시 태스크를 등록한다.

        기동 자체가 실패하면(Ui/server_control._on_error의 QProcess.FailedToStart에
        해당) 같은 처리 — 오류 표시 후 전체 중단 — 를 수행하고 False를 돌려준다.
        _start_locked 안에서만 불리므로 정리는 _error_teardown_locked를 직접 부른다.
        """
        mp = self.procs[name]
        prefix = {"main": "[Main]", "llm": "[LLM]", "tts": "[TTS]",
                  "asr": "[ASR]"}.get(name, "[Server]")
        try:
            await mp.spawn(program, args, cwd=cwd, env=env)
        except Exception as e:
            logger.error(f"{prefix} 프로세스 오류 발생: {e}")
            self._report_diagnosis(fd.spawn_failed(mp.name, f"{type(e).__name__}: {e}"))
            self._mark_error_hint()
            self._set_overall(ui_str("오류 발생"))
            await self._error_teardown_locked()
            return False
        # 감시 태스크는 생성 시점의 세대와 LLM 시도 번호를 캡처한다
        # (구세대·지난 시도 이벤트 무시용).
        self._waiters.append(
            asyncio.create_task(self._watch(name, self._generation, self._llm_attempt)))
        return True

    async def _watch(self, name: str, generation: int, attempt: int = -1):
        """감시 태스크 본문 — 프로세스 종료를 기다렸다가 캡처한 세대·시도 번호와 함께 _on_finished에 넘긴다."""
        mp = self.procs[name]
        rc = await mp.wait()
        await self._on_finished(name, rc, generation, attempt=attempt)

    async def _on_finished(self, name: str, code: int, generation: int | None = None, *,
                           attempt: int):
        """프로세스 종료 처리 — 구세대·지난 시도·폴백 판정 중 이벤트는 버리고, 나머지는 정상/비정상 종료로 분기한다.

        비정상 종료(의도적 정지가 아닐 때)는 [진단] 블록을 남기고 _handle_unexpected_exit로 전체를 내린다.
        """
        # 출력 flush는 mp.wait()의 리더 드레인이 이미 끝냈다 (원본 _flush_pending_output 대응).
        mp = self.procs[name]
        prefix = {"main": "[Main]", "llm": "[LLM]", "tts": "[TTS]",
                  "asr": "[ASR]"}.get(name, "[Server]")

        # 구세대(이미 교체된 세션)의 종료 이벤트는 어떤 상태도 건드리지 않는다.
        if generation is not None and generation != self._generation:
            logger.info(f"{prefix} 구세대 종료 이벤트 무시 "
                        f"(code={code}, gen={generation}, 현재={self._generation})")
            return

        # CUDA→Vulkan 재시도 보호는 두 겹이다.
        # (1) 시도 토큰: 지난 시도의 감시자가 뒤늦게 발화해도 무시한다. CUDA 자식이
        #     로더 단계에서 즉사하면(_llm_exited_early가 첫 검사에서 이미 죽은 걸 보고
        #     양보 없이 돌아온다) 감시자는 폴백 판정 창이 닫힌 뒤에야 처음 실행돼,
        #     플래그만으로는 방금 뜬 Vulkan 재시도를 무너뜨린다.
        # (2) 판정 창 플래그: 아직 같은 시도의 감시자가 도는 정상 경로(기동 몇 초 뒤
        #     사망)를 덮는다 — _start_llm이 원인을 읽어 Vulkan으로 1회 재시도한다.
        if name == "llm" and attempt >= 0 and attempt != self._llm_attempt:
            logger.info(f"{prefix} 지난 시도의 종료 이벤트 무시 "
                        f"(code={code}, attempt={attempt}, 현재={self._llm_attempt})")
            return

        if name == "llm" and self._llm_fallback_pending and not self._intentional_stop:
            logger.info(f"{prefix} 종료됨 (code={code}) — CUDA 기동 판정 중: 폴백 절차가 처리합니다")
            return

        logger.info(f"{prefix} 종료됨 (code={code})")

        if not self._intentional_stop:
            # 비정상 종료 처리
            if name == "llm":
                logger.error(f"❌ LLM 서버 비정상 종료 (exit code={code})")
                self._log_failure_diagnosis("LLM", mp, code)
                self._set_service("llm", "error")
                await self._handle_unexpected_exit(generation)
            elif name == "tts":
                if self._tts_boot_retry_allowed():
                    # 준비 전의 크래시 — 오류 표시·[진단] 없이 한 번만 다시 띄운다(보고서 D4)
                    self._schedule_tts_retry(generation, code)
                    return
                if self._aux_restart_allowed("tts"):
                    # 실행 중(준비 뒤)의 크래시 — 서버 전체를 내리지 않고 TTS만 다시 띄운다(점검 2026-11-17 S-12)
                    self._schedule_aux_restart("tts", generation, code)
                    return
                logger.error(f"❌ TTS 서버 비정상 종료 (exit code={code})")
                self._log_failure_diagnosis("TTS", mp, code)
                self._set_service("tts", "error")
                await self._handle_unexpected_exit(generation)
            elif name == "asr":
                if self._aux_restart_allowed("asr"):
                    self._schedule_aux_restart("asr", generation, code)
                    return
                logger.error(f"❌ ASR 서버 비정상 종료 (exit code={code})")
                self._log_failure_diagnosis("ASR", mp, code)
                self._set_service("asr", "error")
                await self._handle_unexpected_exit(generation)
            elif name == "main":
                if code == RESTART_EXIT_CODE:
                    # 메인의 /restart가 감독자 아래에서 스스로 끝낸 것이다(runtime_control) — 오류가 아니다(보고서 R6).
                    self._schedule_restart_request(generation)
                    return
                # QProcess.CrashExit 개념이 asyncio에는 없다 — 비정상 종료는 비-0 코드로 나타난다
                if code != 0:
                    logger.error(f"❌ Main 서버 비정상 종료 (exit code={code})")
                    self._log_failure_diagnosis("Main", mp, code)
                    # 메인 없이 남은 LLM·TTS·ASR은 VRAM만 쥔다 — 다른 서비스와 같은 오류 정리로 함께 내린다(조사 A2 #15)
                    await self._handle_unexpected_exit(generation)
                    return
                # 0으로 스스로 끝났다(콘솔 Ctrl+C 등) — 예전처럼 표시만 정지한다
                self._set_overall("stopped")
                self._set_service("in", "stopped")
                self._set_service("out", "stopped")
                self._set_service("audio", "stopped")
        else:
            # 정상 종료 처리
            if name == "main":
                self._set_overall("stopped")
                self._set_service("in", "stopped")
                self._set_service("out", "stopped")
                self._set_service("audio", "stopped")
            elif name == "llm":
                self._set_service("llm", "stopped")
            elif name == "tts":
                self._set_service("tts", "stopped")
            elif name == "asr":
                self._set_service("asr", "stopped")

    def _schedule_restart_request(self, generation: int | None):
        """메인이 /restart 요청으로 RESTART_EXIT_CODE로 끝났다 — 오류 표시 없이 전체 재시작을 예약한다.

        감시 태스크 안에서 불리므로 여기서 기다리지 않고 별도 태스크로 띄운다(강참조 보관, 예외는 로그).
        폴러는 지금 끊는다 — 두면 main 부재를 보고 "stopped"를 칠한다(_on_poll_main_gone).
        메인이 맡던 in/out/audio 램프도 지금 '재시작 중'으로 칠한다 — 정지 본문이 돌 때까지 옛 램프가 남지 않게.
        발행은 여기서 한 번(전체·램프 함께) — _restart_locked는 이미 restarting이면 다시 발행하지 않는다.
        """
        logger.info("[Main] 재시작 요청으로 종료 — 전체 재시작을 예약합니다")
        if self._poll_task:
            self._poll_task.cancel()
        for k in ("in", "out", "audio"):
            self._set_service_quiet(k, "restarting")
        self._set_overall("restarting")
        task = asyncio.create_task(self._restart_on_request(generation))
        self._restart_task = task

        def _done(t: asyncio.Task):
            """완료 콜백 — 강참조를 풀고, 취소가 아닌 예외는 system 로거로 남긴다."""
            if self._restart_task is t:
                self._restart_task = None
            if not t.cancelled() and t.exception() is not None:
                logger.error(f"재시작 요청 처리 실패: {t.exception()!r}")

        task.add_done_callback(_done)

    async def _restart_on_request(self, generation: int | None):
        """예약된 재시작 본문 — 락을 잡은 뒤에도 요청이 유효할 때만 restart()와 같은 경로(_restart_locked)를 탄다.

        락을 기다리는 사이 [정지]가 먼저 돌았거나(_intentional_stop) 새 세션이 떴으면(세대 불일치) 그쪽을 존중해
        아무것도 하지 않는다 — 구세대 이벤트가 새 세션을 무너뜨리지 않게 하는 세대 토큰 규칙(_handle_unexpected_exit와 같다).
        """
        async with self._lock:
            if self._intentional_stop or (generation is not None and generation != self._generation):
                logger.info(f"재시작 요청 취소 — 그 사이 정지되었거나 새 세션이 시작됨 "
                            f"(gen={generation}, 현재={self._generation})")
                return
            await self._restart_locked()

    def _tts_boot_retry_allowed(self) -> bool:
        """TTS 종료를 기동 크래시로 보고 한 번 다시 띄울지 — 이번 기동의 기동 인자(_tts_launch)가 있고, 아직 준비를 본 적이
        없고, 이번 기동의 재시도를 쓰지 않았을 때만(보고서 D4). 준비 뒤의 크래시와 두 번째 크래시는 예전처럼 전체 정리."""
        return self._tts_launch is not None and not self._tts_ready_seen and not self._tts_retry_used

    def _schedule_tts_retry(self, generation: int | None, code: int):
        """준비 전에 죽은 TTS를 TTS_BOOT_RETRY_DELAY_S 뒤 한 번 다시 띄우도록 예약한다 — 감시 태스크 안에서 불리므로 기다리지 않는다.

        실측: 기동 10회 중 1회 TTS가 시작 4.5초 뒤 0xC0000005로 죽었다(원인 미확정 — 동시 GPU 초기화 추정). 수동 재시작 뒤
        첫 크래시를 조용히 되살리던 옛 잠복 버그(restart() 주석)를 되살리지 않도록 범위를 "이번 기동의 준비 전 TTS 1회"로 좁힌다.
        재시도 태스크는 강참조로 들고(_tts_retry_task) 정지가 거둔다(_stop_locked). 예외는 로그로 남긴다.
        """
        logger.warning(f"[TTS] 준비 전에 종료됨 (exit code={code})")
        logger.warning("TTS 기동 실패 — 한 번 다시 시도합니다")
        self._tts_retry_used = True
        self._set_service("tts", "booting")
        task = asyncio.create_task(self._retry_tts_boot(generation))
        self._tts_retry_task = task

        def _done(t: asyncio.Task):
            """완료 콜백 — 강참조를 풀고, 취소가 아닌 예외는 system 로거로 남긴다."""
            if self._tts_retry_task is t:
                self._tts_retry_task = None
            if not t.cancelled() and t.exception() is not None:
                logger.error(f"TTS 재시도 처리 실패: {t.exception()!r}")

        task.add_done_callback(_done)

    async def _retry_tts_boot(self, generation: int | None):
        """예약된 TTS 재기동 본문 — 쉬었다가 락을 잡은 뒤에도 유효할 때만 같은 인자·같은 키(_tts_launch)로 다시 띄운다.

        그 사이 [정지]가 돌았거나(_intentional_stop) 새 세션이 떴으면(세대 불일치) 아무것도 하지 않는다 — 세대 토큰 규칙.
        키를 새로 만들지 않는 이유: 메인 서버 env에 이번 기동의 TTS 키가 이미 실려 있다(supervisor_launch._start_main).
        다시 띄운 TTS가 또 준비 전에 죽으면 _tts_retry_used가 서 있어 _on_finished가 예전처럼 전체를 정리한다.
        """
        await asyncio.sleep(TTS_BOOT_RETRY_DELAY_S)
        async with self._lock:
            if self._intentional_stop or (generation is not None and generation != self._generation):
                logger.info(f"TTS 재시도 취소 — 그 사이 정지되었거나 새 세션이 시작됨 "
                            f"(gen={generation}, 현재={self._generation})")
                return
            launch = self._tts_launch
            if launch is None or self.procs["tts"].alive:
                return
            program, args, cwd, env = launch
            # 첫 시도의 출력이 두 번째 시도의 [진단]을 오염시키지 않게 링버퍼를 비운다(LLM 폴백과 같은 규칙)
            self.procs["tts"].pipeline.reset()
            logger.info("TTS 다시 시작 (같은 기동 인자·같은 키)")
            if await self._spawn("tts", program, args, cwd, env):
                logger.info("[TTS] 프로세스 다시 시작됨")

    # ── 실행 중에 죽은 보조 서버(TTS·ASR)만 다시 띄우기 (점검 2026-11-17 S-12) ──────────────────
    # 예전에는 목소리·음성 인식 프로세스가 실행 중에 죽으면 서버 전체(대화 모델 포함)를 내리고 다시 켜지 않았다 — 글 대화는 멀쩡한데
    # 사용자가 [시작]을 누를 때까지 멈췄다. 준비를 본 뒤의 크래시는 그 프로세스만 같은 인자·같은 키로 AUX_RESTART_MAX번까지 다시 띄운다
    # (메인 서버는 요청마다 붙으므로 그대로 이어 쓴다). 조용히 되살리지 않는다 — 경고 줄을 남기고 그 부품 램프를 '준비 중'으로 칠한다.
    # 상한을 넘거나 다시 띄우지 못하면 예전처럼 [진단]을 남기고 전체를 내린다. 메인·대화 모델의 크래시는 대상이 아니다.
    def _aux_launch(self, name: str) -> tuple | None:
        """보조 서버의 이번 기동 인자 (program, args, cwd, env) — 꺼 두었거나 아직 띄우지 않았으면 None."""
        return self._tts_launch if name == "tts" else self._asr_launch

    def _aux_restart_allowed(self, name: str) -> bool:
        """보조 서버(tts·asr)의 종료를 '실행 중 크래시'로 보고 그 프로세스만 다시 띄울지 — 이번 기동의 기동 인자가 있고, 준비를 본 적이
        있고, 이번 기동의 다시 띄우기 횟수가 AUX_RESTART_MAX 미만일 때만. (준비 전의 TTS 크래시는 _tts_boot_retry_allowed가 먼저 본다.)"""
        ready = self._tts_ready_seen if name == "tts" else self._asr_ready_seen
        return self._aux_launch(name) is not None and ready and self._aux_restarts[name] < AUX_RESTART_MAX

    def _schedule_aux_restart(self, name: str, generation: int | None, code: int):
        """실행 중에 죽은 보조 서버를 AUX_RESTART_DELAY_S 뒤 다시 띄우도록 예약한다 — 감시 태스크 안에서 불리므로 기다리지 않는다.
        경고 줄(몇 번째인지·멈추는 기능)을 남기고 램프를 booting으로 칠한다. 태스크는 강참조로 들고 정지가 거둔다(_stop_locked)."""
        label = _AUX_LABELS[name]
        self._aux_restarts[name] += 1
        logger.warning(f"⚠️ [{label}] 실행 중에 종료됨 (exit code={code}) — 서버는 그대로 두고 이 프로세스만 다시 띄웁니다 "
                       f"({self._aux_restarts[name]}/{AUX_RESTART_MAX}). 다시 뜰 때까지 {_AUX_FEATURES[name]}가 잠시 멈춥니다")
        self._set_service(name, "booting")
        task = asyncio.create_task(self._restart_aux(name, generation))
        self._aux_restart_tasks[name] = task

        def _done(t: asyncio.Task):
            """완료 콜백 — 강참조를 풀고, 취소가 아닌 예외는 system 로거로 남긴다."""
            if self._aux_restart_tasks.get(name) is t:
                del self._aux_restart_tasks[name]
            if not t.cancelled() and t.exception() is not None:
                logger.error(f"{label} 다시 띄우기 처리 실패: {t.exception()!r}")

        task.add_done_callback(_done)

    async def _restart_aux(self, name: str, generation: int | None):
        """예약된 보조 서버 재기동 본문 — 쉬었다가 락을 잡은 뒤에도 유효할 때만 같은 인자·같은 키로 다시 띄운다.

        그 사이 [정지]가 돌았거나(_intentional_stop) 새 세션이 떴으면(세대 불일치) 아무것도 하지 않는다 — 세대 토큰 규칙
        (_retry_tts_boot와 같다). 띄우기 자체가 실패하면 _spawn이 [진단]을 남기고 전체를 정리한다.
        """
        label = _AUX_LABELS[name]
        await asyncio.sleep(AUX_RESTART_DELAY_S)
        async with self._lock:
            if self._intentional_stop or (generation is not None and generation != self._generation):
                logger.info(f"{label} 다시 띄우기 취소 — 그 사이 정지되었거나 새 세션이 시작됨 "
                            f"(gen={generation}, 현재={self._generation})")
                return
            launch = self._aux_launch(name)
            if launch is None or self.procs[name].alive:
                return
            program, args, cwd, env = launch
            # 죽은 프로세스의 출력이 다음 [진단]을 오염시키지 않게 링버퍼를 비운다(원문은 System 로그에 그대로 남아 있다)
            self.procs[name].pipeline.reset()
            if await self._spawn(name, program, args, cwd, env):
                logger.warning(f"[{label}] 프로세스를 다시 띄웠습니다 — 준비되면 {_AUX_FEATURES[name]}가 다시 됩니다")

    def _log_port_conflict_diagnosis(self):
        """기동 전 포트 검사 실패의 [진단] — 남의 프로그램이 쥔 것을 알면 그 이름·PID·포트를 싣는다(보고서 D1).

        관리 패널은 남의 프로그램을 강제로 끄지 않는다 — 해결은 사용자가 그 프로그램을 끄는 것이다. 누가 쥐었는지 모르면
        (우리 고아를 끝내 못 끈 경우 등) '포트를 비우지 못했다'는 진단(port_stuck)을 남긴다.
        """
        port, holders = self._port_conflict or (None, [])
        if port is not None and holders:
            self._report_diagnosis(fd.port_held(port, holders))
            return
        self._report_diagnosis(fd.port_stuck(port))

    async def _handle_unexpected_exit(self, generation: int | None = None):
        """서브 프로세스 비정상 종료 시 전체 중단 (감시 태스크에서 온다 — 락을 잡는다)"""
        self._mark_error_hint()
        self._set_overall(ui_str("오류 발생"))
        # 폴러는 락을 잡기 "전에" 끊는다. 락 대기 중에도 폴 태스크는 계속 돌기
        # 때문에, 방금 칠한 error 표시를 running으로 되돌려버린다 (I1 위반).
        # 실제 정리(_stop_locked)에서도 한 번 더 취소하지만 그때는 이미 늦다.
        if self._poll_task:
            self._poll_task.cancel()
        async with self._lock:
            # 락을 기다리는 사이 새 세션이 떴다면 그 세션을 무너뜨려선 안 된다.
            # (_start_locked가 이미 상태를 새로 칠했으므로 위의 오류 표시도 지워졌다.)
            if generation is not None and generation != self._generation:
                logger.info(f"구세대 오류 처리 취소 — 새 세션이 이미 시작됨 "
                            f"(gen={generation}, 현재={self._generation})")
                return
            await self._error_teardown_locked()

    async def _error_teardown_locked(self):
        """오류 표시를 유지한 채 전체를 정리한다 (락 보유 상태에서 호출).

        ※ 원본과 다른 의도적 개선: 원본(Ui/server_control)은 오류 처리 뒤 stop()이
        곧바로 모든 상태를 stopped로 덮어써, Qt에서는 오류 색이 한순간 스쳐 지나갔다.
        웹 UI는 상태를 구독해 계속 표시하므로 그대로 두면 error_hint가 죽은 필드가
        된다. 따라서 정지 자체는 수행하되 오류 상태는 남긴다 —
        overall "오류 발생", in/out "stopped", llm/audio "error",
        tts "error"|"disabled"(TTS_MODE 규칙), asr "error"|"disabled"(ASR_ENABLED 규칙),
        error_hint True.
        """
        await self._stop_locked(reset_status=False)
        self._set_service("in", "stopped")
        self._set_service("out", "stopped")
        self._set_overall(ui_str("오류 발생"))

    def _log_failure_diagnosis(self, name: str, mp: ManagedProcess, exit_code: int):
        """비정상 종료 원인을 진단해 남긴다(_report_diagnosis). 실패해도 조용히 넘어간다."""
        try:
            # recent 스냅샷은 동기 컨텍스트에서 뜬다 (to_thread 안 순회 금지 계약)
            self._report_diagnosis(diagnose(name, exit_code, list(mp.pipeline.recent)))
        except Exception:
            logger.exception("[진단] 원인 분석 실패")

    def _report_diagnosis(self, d) -> None:
        """진단 하나를 [진단] 줄(원인·해결·자세히·근거)로 남기고 상태 스냅샷의 diagnosis로 발행한다(스펙 2026-10-13
        control-panel-ui §6-1). 원인·해결은 쉬운 말, 자세히는 기술 안내(명령·포트·파일 이름)다. 기동 실패(supervisor_launch
        믹스인)도 이 길로 남긴다. 다음 기동·사용자 정지가 지운다.

        보고마다 번호 seq를 하나씩 올려 싣는다 — 같은 실패가 다시 나도 웹이 '닫은 그 진단'과 '새로 난 진단'을 가른다. 스냅샷
        모양(to_payload)은 여기서 한 번 만들어 둔다 — 못 만드는 진단은 싣지 않아 뒤의 발행(snapshot)이 그 진단 때문에 터지지
        않는다. 보고 자체가 실패해도 예외를 밖으로 내지 않는다 — _spawn의 실패 처리 같은 오류 경로 안에서 불리므로, 터지면
        오류 표시·정리(_mark_error_hint·teardown)를 건너뛴다."""
        try:
            logger.error(f"[진단] 원인: {d.summary}")
            logger.error(f"[진단] 해결: {d.advice}")
            if d.detail:
                logger.error(f"[진단] 자세히: {d.detail}")
            for ev in d.evidence:
                logger.error(f"[진단] 근거: {ev}")
            self._diagnosis = {**d.to_payload(), "seq": self._diagnosis_seq + 1}
            self._diagnosis_seq += 1
            self._publish()
        except Exception:
            logger.exception("[진단] 보고 실패 — 오류 처리를 계속합니다")

    async def stop(self, timeout: float = 2.0, reset_status: bool = True):
        """모든 서버 프로세스를 종료합니다 (다른 기동/정지와 직렬화된다)."""
        async with self._lock:
            await self._stop_locked(timeout, reset_status)

    async def _stop_locked(self, timeout: float = 2.0, reset_status: bool = True, keep_restarting: bool = False):
        """정지 본문(락 보유 상태에서 호출) — 폴러·감시·재시도 태스크 회수 → 프로세스 4개 종료·포트 해제 → 상태 초기화.

        reset_status=False면 오류 표시를 남긴다(_error_teardown_locked 경로).
        keep_restarting=True(다시 시작의 정지 — _restart_locked)면 상태를 초기화하되 overall은 "restarting"에 두고 발행하지 않는다 — 정지
        끝에 "stopped"가 나가면 웹이 다시 시작 사이에 '꺼짐'을 그린다. 초기화한 램프는 이어지는 기동의 첫 발행이 함께 보낸다.
        감시 태스크 안에서 불려도 안전하다(자기 자신은 취소하지 않는다).
        포트 정리는 기동 검사와 같은 규칙이고(_service_ports — 꺼진 서비스 포트는 건드리지 않는다), 정리 자체도 우리 고아만
        끈다(process_utils.force_free_port). 서비스 하나의 정지가 터져도 나머지는 끝까지 간다(보고서 D1).
        """
        self._intentional_stop = True
        # 판정 창을 연 채로 정지가 들어와도 다음 세션까지 남지 않게 여기서 닫는다.
        self._llm_fallback_pending = False
        if self._poll_task:
            self._poll_task.cancel()
            self._poll_task = None
        # 예약된 TTS 재시도(D4)를 거둔다 — 자기 자신(재시도 안의 기동 실패 정리)은 취소하지 않는다.
        retry, self._tts_retry_task = self._tts_retry_task, None
        if retry is not None and retry is not asyncio.current_task():
            retry.cancel()
        # 예약된 보조 서버 다시 띄우기(점검 S-12)도 거둔다 — 같은 규칙(자기 자신은 취소하지 않는다).
        pending_aux, self._aux_restart_tasks = list(self._aux_restart_tasks.values()), {}
        for task in pending_aux:
            if task is not asyncio.current_task():
                task.cancel()

        # 감시 태스크를 끊고 실제로 회수한다. 자기 자신(감시 태스크에서 호출된
        # 경우)은 취소하지 않는다 — 취소하면 이어지는 await에서 CancelledError가
        # 터져 정리가 중단된다.
        #
        # ※ 위의 _intentional_stop = True는 취소보다 반드시 먼저, 그리고 사이에
        # await 없이 설정돼야 한다. 취소가 전달되기 전에 _on_finished까지 진입한
        # _watch가 있어도 "정상 종료" 분기로 빠져 락을 다시 잡으려 하지 않는다 —
        # 이게 아래 회수 대기가 데드락하지 않는 조건이다.
        current = asyncio.current_task()
        old = [t for t in self._waiters if t is not current]
        self._waiters.clear()
        for t in old:
            t.cancel()
        if old:
            done, pending = await asyncio.wait(old, timeout=WAITER_JOIN_TIMEOUT)
            for t in done:
                if not t.cancelled() and t.exception() is not None:
                    logger.debug(f"감시 태스크 종료 예외: {t.exception()!r}")
            if pending:
                logger.warning(f"감시 태스크 {len(pending)}개를 시한 내 회수하지 "
                               f"못했습니다 — 정리를 계속합니다")

        await self._stop_service("main", self.port, timeout)
        # 오디오 서버는 메인 프로세스 안에서 도는데 원본 stop()은 이 포트를 정리하지
        # 않아 재기동 시 충돌이 남았다 — 기동 시 검사 대상(_check_and_free_startup_ports가
        # 무조건 포함)과 대칭을 맞춘다.
        try:
            await asyncio.to_thread(force_free_port, server_config.PORTS.AUDIO_SERVER_PORT, 2)
        except Exception:
            logger.exception("오디오 포트 정리 중 오류 — 나머지 정리를 계속합니다")
        # 보조 서비스 포트는 기동 검사와 같은 규칙 — API 모드의 LLM·꺼진 TTS·ASR 포트는 우리가 띄운 적이 없어 남의
        # 프로그램이 쓸 수 있다(포트 0 = 정리 생략). 단 우리 프로세스가 아직 떠 있으면(켜 둔 채 띄운 뒤 설정만 바꿈)
        # 그 포트는 우리 것이라 정리한다.
        for name, (_host, port, enabled) in self._service_ports().items():
            await self._stop_service(name, port if (enabled or self.procs[name].alive) else 0, timeout)

        # 오류 teardown(reset_status=False)은 오류 표시를 지우지 않는다 —
        # 자세한 사유는 _error_teardown_locked 주석 참조.
        if reset_status:
            self._error_hint = False
            self._diagnosis = None
            for k in self._service:
                self._service[k] = "stopped"
            if keep_restarting:
                self._set_overall_quiet("restarting")
            else:
                self._set_overall("stopped")
        logger.info("모든 서버가 종료되었습니다.")

    async def _stop_service(self, name: str, port: int, timeout: float):
        """서비스 하나를 정지한다 — 실패(권한 거부 등)해도 로그만 남기고 돌아와 나머지 정지가 끝까지 가게 한다(보고서 D1).

        예전엔 한 서비스의 예외가 정지 본문을 끊어 뒤 순서의 프로세스가 남고 상태가 restarting·정지 실패로 멈췄다.
        """
        try:
            await self.procs[name].stop(port, timeout)
        except Exception:
            logger.exception(f"{self.procs[name].name} 정지 중 오류 — 나머지 정리를 계속합니다")

    async def restart(self, delay: float = 0.4):
        """서버를 재시작합니다 (Stop -> Start).

        락을 한 번만 잡고 내부 헬퍼를 부른다 — 중간에 다른 start/stop이 끼어들지
        못하게 하기 위함이다.

        원본의 _pending_restart 잠복 버그(수동 재시작 후 첫 Main 크래시가 조용히
        무단 자동 재시작되는 동작)는 의도적으로 이식하지 않았다 — 자동 재시작은 메인이
        RESTART_EXIT_CODE(/restart 요청)로 끝났을 때만 한다(_schedule_restart_request).
        """
        async with self._lock:
            await self._restart_locked(delay)

    async def _restart_locked(self, delay: float = 0.4):
        """재시작 본문(락 보유 상태에서 호출) — restarting 표시 → 전체 정지 → delay초 쉼 → 기동.

        restart()(설정 적용·패널 버튼)와 메인의 /restart 요청(_restart_on_request)이 같은 경로를 쓴다.
        /restart 요청 경로는 예약 때 이미 restarting을 발행했으므로(_schedule_restart_request) 같은 값을 두 번 내지 않는다.
        정지·쉼 동안에도 "restarting"을 그대로 둔다(keep_restarting) — 기동의 첫 '켜는 중' 램프가 내린다(_start_locked). 기동이 상태를
        바꾸지 못하고 끝나거나(이미 떠 있는 메인 등) 쉼·기동이 예외·취소로 끊기면 "stopped"로 내린다 — "restarting"에 멈춰 있으면 홈의 버튼이
        잠긴 채 남는다(예외·취소는 그대로 올린다).
        """
        logger.info("서버 재시작 요청됨.")
        if self._overall != "restarting":
            self._set_overall("restarting")
        await self._stop_locked(keep_restarting=True)
        try:
            await asyncio.sleep(delay)
            await self._start_locked()
        finally:
            if self._overall == "restarting":
                self._set_overall("stopped")

    async def run_while_idle(self, fn, *args):
        """자식 프로세스가 하나도 떠 있지 않을 때만 블로킹 fn(*args)를 수명 잠금을 쥔 채 스레드에서 돌린다 — 그동안
        start/stop/restart는 끝날 때까지 기다린다(데이터 되돌리기가 막 시작한 기동과 같은 DB 파일을 함께 열지 않게).

        overall 글자가 아니라 실제로 떠 있는 자식으로 가른다 — 오류로 멈춘 뒤(자식은 모두 내려갔는데 overall은 "오류 발생")
        에도 돌고, 기동 첫 단계(자식이 아직 없을 때)는 기동이 쥔 잠금이 막는다.
        반환: (True, fn의 결과) 또는 자식이 하나라도 떠 있으면 (False, None). 기다리던 쪽이 취소돼도 스레드는 멈추지 않으므로
        끝날 때까지 잠금을 쥔 채 기다린 뒤 취소를 올린다 — 기다리는 동안 거듭 취소돼도 잠금을 먼저 놓지 않는다.
        부르는 곳: routes/db.py(POST /api/db/import).
        """
        async with self._lock:
            if any(mp.alive for mp in self.procs.values()):
                return False, None
            work = asyncio.ensure_future(asyncio.to_thread(fn, *args))
            try:
                return True, await asyncio.shield(work)
            except asyncio.CancelledError:
                # 스레드가 끝날 때까지 잠금 유지 — 기다리는 자리에 닿은 두 번째 취소도 삼키고 계속 기다린 뒤 처음 취소를 올린다
                while not work.done():
                    try:
                        await asyncio.wait({work})
                    except asyncio.CancelledError:
                        pass
                if not work.cancelled():
                    work.exception()    # 결과를 읽었다고 표시 — "exception was never retrieved" 경고 방지
                raise
