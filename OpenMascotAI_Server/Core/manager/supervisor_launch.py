# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/supervisor_launch.py
# SupervisorLaunchMixin — 기동 준비/실행 메서드군 (Ui/server_control 줄 317~485,
# 798~834 이식). Core/manager/supervisor.py의 Supervisor에 믹스인된다 — 단독 사용 불가.
# 전제 속성(전부 Supervisor.__init__에서 초기화): self.workdir / self.host /
#   self.port / self.module_spec / self.venv_dir / self.python_exe /
#   self.llm_backend_decision / self._llm_gpus / self._llm_fallback_pending / self._child_api_keys / self._llm_api_key /
#   self._tts_launch / self._tts_ready_seen / self._tts_retry_used / self._port_conflict
# 루프백 보조 서버 키(보안 부록 S9): LLM과 같이 TTS·ASR도 기동마다 비밀값을 만든다 — TTS는 런처(Core/speech/tts_launcher.py)
#   env의 TTS_API_KEY로, ASR(llama-server)은 --api-key 인자로 받고, 메인 서버 env에 같은 값(TTS_API_KEY·ASR_API_KEY)이 실린다.
# 전제 메서드(Supervisor 코어 제공): _spawn / _mark_error_hint / _set_overall /
#   _set_service / _publish / _error_teardown_locked
# 진입점: Supervisor._start_locked이 _prepare_environment → _check_and_free_startup_ports →
#   _start_llm[_api] → _start_tts → _start_asr → _start_main 순으로 부른다.
# 서비스 포트 규칙(_service_ports — 로컬 LLM·켠 TTS·켠 ASR만)은 기동 검사와 정지 정리(Supervisor._stop_locked)가 함께 쓴다 —
#   꺼진 서비스 포트를 쓰는 남의 프로그램은 건드리지 않는다(보고서 D1). _start_tts는 TTS 기동 인자·키를 보관해(_tts_launch)
#   준비 전 크래시를 같은 키로 한 번 다시 띄우게 한다(Supervisor._schedule_tts_retry, 보고서 D4).
# EN: Launch half of Supervisor (mixin): builds env/ports, decides the llama.cpp backend, resolves model
#     files, composes llama-server/TTS/ASR/uvicorn command lines and spawns them, with the CUDA->Vulkan
#     one-shot fallback. Called only from Supervisor._start_locked in supervisor.py.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import platform
import secrets
import sys

import Core.hardware.gpu_info as gpu_info
import Core.runtime.server_config as server_config
from Core.hardware.nvidia_driver import is_nvidia
from Core.LlamaCpp import backend_select, gpu_config, lora_merge
from Core.LlamaCpp.backend_select import BackendDecision
from Core.LlamaCpp.binaries import ServerBinary, resolve_server_binary
from Core.LlamaCpp.server_args import (LORA_SCALE, build_server_args, llm_total_context,
                                       resolve_model_files)
from Core.manager.managed_process import init_server_settings
from Core.runtime.ui_text import ui_str, ui_text
from Core.runtime.process_utils import (console_interpreter, force_free_port, is_port_free,
                                        port_conflict, probe_host)
from Core.runtime.runtime_control import SUPERVISOR_ENV

logger = logging.getLogger("system.server_control.launch")

# CUDA 자동 모드: 기동 후 이 시간 안에 프로세스가 죽으면 초기화 실패(DLL·드라이버·혼합)로 보고
# Vulkan으로 1회 재시도한다. 모델 로드는 이보다 오래 걸려도 프로세스는 살아 있으므로 영향 없다.
CUDA_FALLBACK_GRACE_S = 10.0

# 자식 파이썬(메인·TTS)의 표준 입출력을 UTF-8로 고정한다(보고서 R1). 이 변수가 없는 PC(대부분의 사용자)에서는
# 파이프로 받는 stdout이 시스템 코드 페이지(한국어 윈도우 = cp949)가 되어 요청 경로의 이모지 print가
# UnicodeEncodeError로 죽는다 — 개발 PC만 사용자 환경 변수 PYTHONUTF8=1이 있어 가려져 있었다.
# 부모에 다른 값이 있어도 덮어쓴다. 관리 패널은 자식 출력을 UTF-8로 읽는다(process_utils.sanitize_process_output).
CHILD_UTF8_ENV = {"PYTHONUTF8": "1", "PYTHONIOENCODING": "utf-8"}


# ASR 컨텍스트·슬롯 — -c를 안 주면 llama-server가 모델 학습 컨텍스트(65536)로 KV를
# 잡아 0.6b도 8.9GB를 먹는다(2026-09-10 실측: KV ≈ 110KB/토큰). 3.8초 음성이 62토큰이라
# 30초 발화도 500토큰 안쪽 → 2048·단일 슬롯이면 0.6b 1.9GB / 1.7b 3.2GB로 충분하다.
ASR_CONTEXT = 2048
ASR_PARALLEL = 1


class LlmLaunchRefused(Exception):
    """기동 전에 설정 조합으로 거부 — cause/advice는 [진단] 두 줄(_start_llm이 남긴다). 자동 폴백 없이 오류로 멈춘다(사용자 결정 2026-10-10)."""

    def __init__(self, cause: str, advice: str):
        super().__init__(cause)
        self.cause = cause
        self.advice = advice


def _merge_refusal(state, lora_path: str) -> tuple[str, str]:
    """텐서 병렬 + LoRA인데 합친 모델이 없거나(missing) 다르거나(stale) 못 읽을 때(broken)의 [진단] 원인·해결."""
    lora = os.path.basename(lora_path)
    head = "텐서 병렬은 런타임 LoRA를 못 씁니다(llama.cpp 제약)"   # loc-ignore — 로그([진단] 원인)
    if state.status == "stale":
        cause = f"{head} — 합친 모델이 지금 모델·LoRA({lora})와 다릅니다"   # loc-ignore — 로그([진단] 원인)
    elif state.status == "broken":
        cause = f"{head} — 합친 모델 파일을 읽을 수 없습니다({os.path.basename(state.path)})"   # loc-ignore — 로그([진단] 원인)
    else:
        cause = f"{head} — LoRA({lora})를 합친 모델이 없습니다"   # loc-ignore — 로그([진단] 원인)
    advice = ("LLM 탭 → 모델 지정의 [합친 모델 만들기]로 만들거나, LoRA를 (없음)으로 두거나, "   # loc-ignore — 로그([진단] 해결)
              "고급 설정의 분할 방식을 레이어로 바꾸세요")   # loc-ignore — 로그([진단] 해결)
    return cause, advice


# 메인 서버 env로 보조 서버 키를 넘기는 이름 — Core/speech/tts_launcher.KEY_ENV·Core/speech/asr.KEY_ENV와 같다(테스트가 대조).
TTS_KEY_ENV = "TTS_API_KEY"
ASR_KEY_ENV = "ASR_API_KEY"


def build_asr_args(*, model_path: str, mmproj_path: str, api_key: str = "") -> list[str]:
    """ASR llama-server 기동 인자 (스모크 실측 조합 — 생성 파라미터는 요청별로 지정). api_key가 있으면 --api-key를 붙인다."""
    args = ["-m", model_path, "--mmproj", mmproj_path,
            "--host", server_config.PORTS.ASR_HOST,
            "--port", str(server_config.PORTS.ASR_PORT),
            "-c", str(ASR_CONTEXT), "-np", str(ASR_PARALLEL)]
    if api_key:
        args += ["--api-key", api_key]
    return args


class SupervisorLaunchMixin:
    """Supervisor의 기동 준비/실행 부분 (본문은 분리 당시 그대로 유지한다)."""

    async def _start_llm_api(self, env: dict) -> bool:
        """API 모드: llama-server를 띄우지 않는다(스펙 2026-09-10 §6). 키 유무로 램프를 정하고 도달성은
        폴러가 60초마다 GET /models로 갱신한다. 키가 없어도 기동은 계속된다 — 램프·힌트가 LLM 탭을 가리킨다."""
        from Core.runtime import secrets as api_secrets   # 이 모듈은 stdlib secrets(token_hex)도 쓴다 — 별칭으로 구분
        self.llm_backend_decision = None
        self._llm_api_hint = ""
        self._api_probe_tick = 0
        env.pop("LLAMA_API_KEY", None)
        from Core.llm.providers import presets
        if not api_secrets.get_api_key(presets.key_preset_for(server_config.API.PRESET)):   # openai_responses는 openai 키 공유
            self._llm_api_hint = ui_text("API 키 미설정 — LLM 탭에서 입력하세요")
            logger.warning(f"[LLM] API 모드 — {self._llm_api_hint}")
            self._set_service("llm", "error")
        else:
            self._set_service("llm", "booting")
        logger.info(f"[LLM] API 모드 — {server_config.API.PRESET} · {server_config.API.MODEL or '(모델 미지정)'} "
                    "(llama-server 미기동)")
        return True

    async def _decide_asr_backend(self) -> BackendDecision | None:
        """ASR 단독 백엔드 결정 — LLM이 API 모드라 결정을 물려받을 수 없을 때. 선호 GPU는 ASR_GPU_INDEX(지정)
        아니면 LLM.GPU_INDEX. 실패는 [진단] 로그 후 None(호출자가 teardown)."""
        base_dir = os.path.join(self.workdir, "Lib", "LlamaCpp")
        idx = int(getattr(server_config.ASR, "ASR_GPU_INDEX", -1))
        gpu_csv = str(idx) if idx >= 0 else str(server_config.LLM.GPU_INDEX)
        try:
            self._llm_gpus = await asyncio.to_thread(gpu_info.get_all_vram_info)
            decision = await asyncio.to_thread(
                backend_select.decide, base_dir, platform.system(),
                str(getattr(server_config.LLM, "BACKEND", "auto")), gpu_csv, self._llm_gpus,
                resolve_server_binary)
        except Exception as e:
            logger.error(f"[진단] 원인: 음성인식용 llama-server 준비 실패 — {type(e).__name__}: {e}")
            return None
        if decision.error or decision.binary is None:
            logger.error(f"[진단] 원인: {decision.error or 'llama-server 바이너리 없음'}")
            logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 llama.cpp를 받으세요")
            return None
        return decision

    async def _start_llm(self, env: dict, env_llm: dict) -> bool:
        """LLM 서버 기동 (프리빌드 llama.cpp llama-server, Vulkan 또는 CUDA).

        env(메인용)에는 LLAMA_API_KEY를 채운다. env_llm은 기동 env의 바탕이며 시도마다
        사본에 GPU 가시성·라이브러리 경로를 얹는다(가시성 키는 먼저 비운다).

        단계: 백엔드 결정(_decide_llm_backend) → 모델 파일 검증(_resolve_llm_models)
        → 기동 인자/cwd 구성(_build_llm_invocation) → 프로세스 기동 →
        (자동 CUDA) 조기 종료 판정 → 실패 시 Vulkan 1회 재시도.
        """
        # 지난 세션의 결정이 상태·ASR로 새지 않게 먼저 비운다 (결정 전 = active None)
        self.llm_backend_decision = None
        self._set_service("llm", "booting")
        decision = await self._decide_llm_backend()
        if decision is None:
            return False

        resolved = self._resolve_llm_models()
        if resolved is None:
            return False
        mmproj_path, lora_path, mtp_path, mtp_enabled = resolved

        # LLM API 키: 매 기동마다 랜덤 생성한다. 파일에 저장하지 않으므로 리포에 비밀이
        # 남지 않고, llama-server에는 --api-key 인자로, llm_handler가 도는 메인 서버에는
        # LLAMA_API_KEY 환경변수로만 전달된다 (로컬 브라우저發 무단 접근 방어).
        llm_api_key = secrets.token_hex(32)
        env["LLAMA_API_KEY"] = llm_api_key   # 메인 서버 env 전용 (env_llm/env_tts/env_asr 사본은 이미 떴다)
        self._llm_api_key = llm_api_key      # 진단 묶음이 로그에서 가릴 이번 기동의 비밀값(child_secret_values, 검토 S8 #6)

        # 시도는 최대 2회다 — 자동 CUDA 1회 + Vulkan 폴백 1회. 폴백 결정은
        # fallback_allowed=False라 두 번째 시도에서 반드시 루프를 빠져나간다.
        for _ in range(2):
            self.llm_backend_decision = decision
            server_bin = decision.binary
            try:
                llama_args, llm_cwd = self._build_llm_invocation(
                    server_bin=server_bin, mmproj_path=mmproj_path, lora_path=lora_path,
                    mtp_path=mtp_path, mtp_enabled=mtp_enabled, llm_api_key=llm_api_key,
                    backend_name=decision.backend.name, active_gpu_count=len(decision.gpus))
            except LlmLaunchRefused as e:
                # 설정 조합 거부(텐서 병렬 + LoRA인데 합친 모델 없음 등) — 모델 파일 검증 실패와 같은 모양으로 멈춘다
                logger.error("❌ LLM 서버 시작 실패")
                logger.error(f"[진단] 원인: {e.cause}")
                logger.error(f"[진단] 해결: {e.advice}")
                self._mark_error_hint()
                self._set_overall(ui_str("오류 발생"))
                return False
            attempt_env = self._llm_attempt_env(env_llm, decision, server_bin)

            # 로그에 API 키가 남지 않도록 마스킹한 인자 목록으로 기록한다
            log_args = ["****" if a == llm_api_key else a for a in llama_args]
            logger.info(f"LLM 시작 [{decision.backend.label} · {decision.reason}]: "
                        f"{server_bin.exe_path} {' '.join(log_args)}")
            # 시도 토큰을 올린 뒤 띄운다 — 이 시점 이후 등록되는 감시자만 유효하고,
            # 지난 시도(즉사한 CUDA)의 감시자가 뒤늦게 발화하면 _on_finished가 버린다.
            self._llm_attempt += 1
            self._llm_fallback_pending = decision.fallback_allowed
            try:
                if not await self._spawn("llm", server_bin.exe_path, llama_args,
                                         llm_cwd, attempt_env):
                    return False
                if not decision.fallback_allowed:
                    break
                cause = await self._llm_exited_early(CUDA_FALLBACK_GRACE_S)
            finally:
                # 취소·예외로 빠져나가도 판정 창은 반드시 닫는다 (열린 채 남으면
                # 다음 세션의 LLM 종료까지 조용히 무시된다).
                self._llm_fallback_pending = False
            if cause is None:
                break
            logger.warning(f"[LLM] CUDA 기동 실패 — Vulkan으로 재시도합니다 ({cause})")
            # 실패한 CUDA 시도의 출력이 재시도 진단을 오염시키지 않게 링버퍼를 비운다
            self.procs["llm"].pipeline.reset()
            decision = backend_select.fallback_to_vulkan(decision, cause)
            assert not decision.fallback_allowed, "폴백 결정은 다시 폴백하지 않는다"   # loc-ignore — 불변식 assert
            if decision.error:
                self._fail_llm_binary(decision.error)
                return False

        self._publish()      # llm_backend 스냅샷 갱신
        logger.info(f"[LLM] 프로세스 시작됨 ({decision.backend.label})")
        return True

    def _llm_attempt_env(self, env_llm: dict, decision: BackendDecision,
                         server_bin: ServerBinary) -> dict:
        """시도별 env: 바탕 env 사본에서 가시성 키를 비우고 결정된 백엔드의 가시성·라이브러리 경로를 얹는다."""
        gpu_csv = str(server_config.LLM.GPU_INDEX)
        try:
            return backend_select.apply_backend_env(
                env_llm, decision, gpu_csv, self._llm_gpus, server_bin)
        except ValueError as e:
            # UUID 없는 GPU는 select_backend가 CUDA 자격에서 미리 걸러내므로 도달하지
            # 않는 경로다 — 그래도 기동 자체는 막지 않는다(가시성 제한 없이 전 장치).
            logger.warning(f"GPU 가시성 지정을 생략하고 기동합니다 ({e})")
            return backend_select.apply_backend_env(
                env_llm, decision, "", self._llm_gpus, server_bin)

    async def _decide_llm_backend(self) -> BackendDecision | None:
        """설치 바이너리(Vulkan·CUDA)를 준비하고 백엔드를 결정한다 — 실패 시 [진단] 로그 후 None."""
        logger.info("llama-server 바이너리 준비 중... (수동으로 아카이브만 둔 경우 첫 기동 시 해제로 수십 초 걸릴 수 있습니다)")
        base_dir = os.path.join(self.workdir, "Lib", "LlamaCpp")
        try:
            self._llm_gpus = await asyncio.to_thread(gpu_info.get_all_vram_info)
            decision = await asyncio.to_thread(
                backend_select.decide, base_dir, platform.system(),
                str(getattr(server_config.LLM, "BACKEND", "auto")),
                str(server_config.LLM.GPU_INDEX), self._llm_gpus, resolve_server_binary)
        except Exception as e:
            self._fail_llm_binary(f"{type(e).__name__}: {e}")
            return None
        if decision.error:
            self._fail_llm_binary(decision.error)
            return None
        return decision

    def _fail_llm_binary(self, cause: str) -> None:
        """바이너리/백엔드 준비 실패 — [진단] 블록을 남기고 오류 상태로 칠한다."""
        logger.error("❌ LLM 서버 시작 실패")
        logger.error(f"[진단] 원인: llama-server 바이너리 준비 실패 — {cause}")
        logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 llama.cpp를 다시 다운로드하거나 "
                     "LLM 탭의 실행 백엔드를 확인하세요")
        self._mark_error_hint()
        self._set_overall(ui_str("오류 발생"))

    async def _llm_exited_early(self, grace_s: float) -> str | None:
        """grace_s 동안 LLM 프로세스가 죽으면 원인 한 줄(마지막 출력 또는 종료 코드)을, 살아남으면 None.

        포트가 열리면 백엔드 초기화를 통과한 것이므로 판정을 바로 끝낸다 —
        llama-server는 ggml 백엔드 초기화(cudart DLL 로드·드라이버·장치 열거)에
        성공한 뒤에야 HTTP 포트를 연다. 우리가 막으려는 실패(DLL 없음·드라이버
        불일치·장치 없음)는 전부 그 전에 프로세스를 죽이므로, 포트가 열린 시점에
        남은 유예를 더 기다릴 이유가 없다(정상 기동은 추가 지연 0).
        """
        mp = self.procs["llm"]
        if mp.proc is None:      # 기동 자체가 없었다 (방어 — 정상 경로에선 오지 않는다)
            return ui_text("프로세스 없음")
        loop = asyncio.get_running_loop()
        deadline = loop.time() + grace_s
        while True:
            if not mp.alive:
                rc = await mp.wait()
                lines = [ln.strip() for ln in list(mp.pipeline.recent) if ln.strip()]
                return (lines[-1][:160] if lines else f"exit code={rc}")
            if await self._llm_port_open():
                return None
            if loop.time() >= deadline:
                return None
            await asyncio.sleep(0.25)

    async def _llm_port_open(self) -> bool:
        """LLM 포트가 TCP 접속을 받으면 True — 헬스 믹스인의 _can_connect를 그대로 쓴다."""
        host = probe_host(server_config.PORTS.LLAMA_HOST)
        port = int(server_config.PORTS.LLAMA_PORT)
        can_connect = getattr(self, "_can_connect", None)
        if can_connect is not None:
            return await can_connect(host, port)
        # 헬스 믹스인이 없는 구성(방어)용 최소 프로브 — 계약은 _can_connect와 같다.
        try:
            _, w = await asyncio.wait_for(asyncio.open_connection(host, port), timeout=0.2)
            w.close()
            return True
        except (OSError, asyncio.TimeoutError):
            return False

    def _resolve_llm_models(self) -> tuple[str, str, str, bool] | None:
        """모델/mmproj/LoRA/MTP 파일을 검증한다 — 실패 시 [진단] 로그·오류 표시 후 None.

        (mmproj_path, lora_path, mtp_path, mtp_enabled)를 돌려준다.
        """
        # 순정 모드 플래그는 없다(2026-09-02) — LoRA 제외는 LORA_PATH가 빈 것으로 표현한다.
        lora_path_cfg = str(getattr(server_config.LLM, "LORA_PATH", "") or "").strip()
        if not lora_path_cfg:
            logger.info("LoRA 없이(순정) 구동합니다.")
        mtp_enabled = bool(getattr(server_config.LLM, "MTP_ENABLED", False))
        try:
            mmproj_path, lora_path, mtp_path = resolve_model_files(
                server_config.LLM.LOCATION,
                getattr(server_config.LLM, "MMPROJ_PATH", ""),
                lora_path_cfg,
                stock_mode=False,       # 순정 모드 플래그는 퇴역 — LoRA 제외는 위 빈 문자열이 표현한다
                # MTP 끔이면 경로를 아예 넘기지 않는다 — 꺼진 기능의 잔존 경로(파일
                # 삭제됨)가 기동을 막으면 안 된다 (LoRA 경로를 비워 제외하는 것과 같은 이유).
                mtp_path=getattr(server_config.LLM, "MTP_PATH", "") if mtp_enabled else "",
            )
        except ValueError as e:
            logger.error("❌ LLM 서버 시작 실패")
            logger.error(f"[진단] 원인: 모델 파일 검증 실패 — {e}")
            logger.error("[진단] 해결: LLM 탭에서 모델 파일을 다시 지정하세요")
            self._mark_error_hint()
            self._set_overall(ui_str("오류 발생"))
            return None

        if mtp_enabled:
            logger.info("MTP 사용: draft-mtp"
                        + (" (별도 MTP GGUF)" if mtp_path else " (베이스 통합형)"))
        return mmproj_path, lora_path, mtp_path, mtp_enabled

    def _build_llm_invocation(self, *, server_bin: ServerBinary, mmproj_path: str,
                              lora_path: str, mtp_path: str, mtp_enabled: bool,
                              llm_api_key: str, backend_name: str = "vulkan",
                              active_gpu_count: int | None = None) -> tuple[list[str], str]:
        """server_config에서 기동 인자(llama_args)와 실행 cwd를 구성한다.

        backend_name/active_gpu_count는 분할 모드 판정용이다 — active_gpu_count가
        None이면 LLM.GPU_INDEX의 유효 인덱스 개수(중복 제거)로 센다.
        """
        llama_model_path = f"{server_config.LLM.LOCATION}/{server_config.LLM.LOCATION_MODEL}"
        # UI의 CONTEXT는 채팅 예산의 기준(히스토리 70%·max_tokens)이고, 서버 -c는 슬롯별
        # 독립 KV(--no-kv-unified)가 슬롯 수로 균등 분할하므로 슬롯 수만큼 곱한다
        # (스펙 2026-08-21 슬롯 고정: 채팅 슬롯이 CONTEXT를 온전히 갖는다).
        context_val = llm_total_context(gpu_config.align_context(
            int(server_config.LLM.CONTEXT) if str(server_config.LLM.CONTEXT).isdigit() else 4096))
        tensor_split_str = gpu_config.select_active_tensor_split(
            str(server_config.LLM.GPU_INDEX), str(server_config.LLM.GPU_SPLIT)
        )
        # 분할 모드: tensor(텐서 병렬)는 CUDA + 활성 GPU 2장 이상에서만(스펙 2026-09-07 §4-3의 row 규칙을 이어받음).
        # 옛 row는 b10903 CUDA 빌드가 카드 1장에서도 "does not support split buffers"로 즉사해(2026-10-10 윈도우 서버
        # RTX 3090×2 실사례 + 개발 PC 재현) normalize가 tensor로 읽는다. tensor를 모르는 옛 빌드는 인자 거부로 멈추고
        # 진단(failure_diagnosis _LLAMA_ARG_RULE)이 llama.cpp 갱신을 안내한다 — 자동 폴백은 두지 않는다(사용자 결정).
        if active_gpu_count is None:
            active_gpu_count = len({t.strip() for t in str(server_config.LLM.GPU_INDEX).split(",")
                                    if t.strip().isdecimal()})
        wanted = gpu_config.normalize_split_mode(getattr(server_config.LLM, "SPLIT_MODE", "layer"))
        split_mode = gpu_config.effective_split_mode(wanted, backend_name, active_gpu_count)
        if wanted == "tensor" and split_mode != "tensor":
            logger.warning("텐서 병렬은 CUDA + GPU 2장 이상에서만 지원 — 레이어 분할로 실행합니다")
        # 텐서 병렬 + LoRA: llama.cpp 메타 백엔드는 런타임 LoRA(--lora-scaled)를 못 받는다(2026-10-10 실사례·재현:
        # "GGML_ASSERT(ret.axis != GGML_BACKEND_SPLIT_AXIS_UNKNOWN)"로 abort). LoRA를 합친 모델(Core/LlamaCpp/lora_merge)이
        # 지금 모델·LoRA와 맞으면 그 파일을 LoRA 인자 없이 쓰고, 없거나 다르면 기동 전에 오류로 멈춘다(자동 폴백 없음).
        if split_mode == "tensor" and lora_path:
            state = lora_merge.merge_state(llama_model_path, lora_path, LORA_SCALE)
            if state.status != "ok":
                raise LlmLaunchRefused(*_merge_refusal(state, lora_path))
            logger.info(f"텐서 병렬: LoRA를 합친 모델을 씁니다 — {os.path.basename(state.path)} "
                        f"({os.path.basename(lora_path)} 포함, LoRA 인자 없음)")
            llama_model_path = state.path
            lora_path = ""
        cache_type = gpu_config.normalize_cache_type(str(server_config.LLM.CACHE_QUANT))
        gpu_layers = int(getattr(server_config.LLM, "GPU_LAYERS", -1))
        n_threads = int(server_config.LLM.CPU_THREADS) if str(server_config.LLM.CPU_THREADS).isdigit() else 1

        # LoRA가 있으면 llama-server 실행 시 cwd를 LoRA 폴더로 옮기고 파일명만 넘긴다.
        # 실측: 프리빌드 b10173은 --lora-scaled <경로> <스케일>(두 argv)을 거부하고
        # FNAME:SCALE 콜론 결합 형식만 받으며, 파서가 첫 콜론에서 자르기 때문에
        # Windows 절대경로(C:\...)를 그대로 넣으면 드라이브 문자에서 깨진다.
        # Windows는 DLL을 exe 자신의 폴더 기준으로 찾고 리눅스는 LD_LIBRARY_PATH를
        # 쓰므로, cwd를 LoRA 폴더로 바꿔도 라이브러리 로딩에는 영향이 없다.
        if lora_path:
            llm_cwd = os.path.dirname(lora_path)
            lora_filename = os.path.basename(lora_path)
        else:
            llm_cwd = server_bin.bin_dir
            lora_filename = ""

        llama_args = build_server_args(
            model_path=llama_model_path,
            mmproj_path=mmproj_path,
            host=server_config.PORTS.LLAMA_HOST,
            port=server_config.PORTS.LLAMA_PORT,
            n_ctx=context_val,
            n_gpu_layers=gpu_layers,
            split_mode=split_mode,
            n_threads=n_threads,
            cache_type=cache_type,
            gen_params={
                "temperature": server_config.LLM.TEMPERATURE,
                "top_k": server_config.LLM.TOP_K,
                "top_p": server_config.LLM.TOP_P,
                "min_p": server_config.LLM.MIN_P,
                "repetition_penalty": server_config.LLM.REPETITION_PENALTY,
                "presence_penalty": server_config.LLM.PRESENCE_PENALTY,
                "frequency_penalty": server_config.LLM.FREQUENCY_PENALTY,
            },
            tensor_split=tensor_split_str,
            lora_filename=lora_filename,
            mtp_enabled=mtp_enabled,
            mtp_path=mtp_path,
            swa_full=bool(getattr(server_config.LLM, "SWA_FULL", False)),
            api_key=llm_api_key,
        )
        return llama_args, llm_cwd

    async def _start_tts(self, env_tts: dict, pyexe: str) -> bool:
        """TTS 서버 기동 (GPT-SoVITS) — TTS 비활성화 시 기동 생략.

        api_v2.py를 직접 띄우지 않고 런처(Core/speech/tts_launcher.py)를 같은 인자·같은 작업 폴더(Lib/GptSoVits)로 띄운다 —
        런처가 제어 라우트를 떼고 기동 키를 요구한다. 키는 기동마다 새로 만들어 env_tts에만 싣고(인자·로그에는 없음)
        메인 서버 env로 넘길 몫(_child_api_keys)에 적어 둔다.
        기동 인자·키는 _tts_launch에도 보관한다 — 준비 전에 죽으면 감독자가 같은 인자·같은 키로 한 번 다시 띄운다(보고서 D4).
        재시도 상태(준비 기록·재시도 사용)는 기동마다 새로 시작한다."""
        project_root = self.workdir
        # 지난 세션의 재시도·준비 기록을 끌고 가지 않는다 — 재시도 기회는 기동마다 한 번
        self._tts_launch = None
        self._tts_ready_seen = False
        self._tts_retry_used = False

        tts_mode = int(getattr(server_config.TTS, "TTS_MODE", 0))
        if tts_mode != 0:
            tts_script = os.path.join(project_root, "Core", "speech", "tts_launcher.py")
            tts_device = "cpu" if tts_mode == 2 else "auto"
            tts_args = [tts_script, "-a", server_config.PORTS.TTS_HOST,
                        "-p", str(server_config.PORTS.TTS_PORT), "-d", tts_device]
            tts_cwd = os.path.join(project_root, "Lib", "GptSoVits")
            tts_key = secrets.token_hex(32)
            env_tts[TTS_KEY_ENV] = tts_key
            self._child_api_keys[TTS_KEY_ENV] = tts_key

            # GPU 지정 (GPU 모드 전용): 선택된 Vulkan gpu_id의 매칭 키를 env로 전달
            if tts_mode == 1:
                sel = int(getattr(server_config.TTS, "TTS_GPU_INDEX", -1))
                info = None
                if sel >= 0:
                    infos = await asyncio.to_thread(gpu_info.get_all_vram_info)
                    info = next((g for g in infos if g.get("gpu_id") == sel), None)
                if info:
                    if info.get("gpu_luid") is not None:
                        env_tts["TTS_GPU_LUID"] = str(info["gpu_luid"])
                    env_tts["TTS_GPU_NAME"] = str(info["gpu_name"])
                    env_tts["TTS_GPU_VENDOR_ID"] = str(info.get("gpu_vendor_id") or 0)
                    env_tts["TTS_GPU_DEVICE_ID"] = str(info.get("gpu_device_id") or 0)
                elif sel >= 0:
                    logger.warning(f"TTS 지정 GPU(gpu_id={sel})가 목록에 없어 기본 GPU로 기동합니다")

            logger.info(f"TTS 시작 (device={tts_device}): {' '.join(tts_args)}")
            self._set_service("tts", "booting")
            # 재시도용 사본 — 키를 새로 만들면 이미 메인 env에 실린 키와 어긋난다(_retry_tts_boot)
            self._tts_launch = (pyexe, list(tts_args), tts_cwd, dict(env_tts))
            if not await self._spawn("tts", pyexe, tts_args, tts_cwd, env_tts):
                return False
            logger.info("[TTS] 프로세스 시작됨")
        else:
            logger.info("TTS 끄기 설정: TTS 서버 기동을 건너뜁니다.")
            self._set_service("tts", "disabled")
        return True

    async def _start_asr(self, env_base: dict) -> bool:
        """음성인식 서버 기동 (llama-server, Qwen3-ASR). 비활성화 시 생략."""
        if not server_config.ASR.ASR_ENABLED:
            logger.info("음성인식 끄기 설정: ASR 서버 기동을 건너뜁니다.")
            self._set_service("asr", "disabled")
            return True

        # Core/speech/asr.py는 톱레벨에서 requests를 import한다 — 관리 프로세스의 지연
        # import 규율(안 쓰는 기능은 안 얹는다)을 지키려고 켬이 확정된 뒤에 불러온다.
        import Core.speech.asr as asr_core

        self._set_service("asr", "booting")
        decision = self.llm_backend_decision
        if decision is None or decision.binary is None:
            # LLM이 API 모드면 결정이 없다 — ASR이 자기 백엔드를 고른다(스펙 2026-09-10 §6 ASR 의존 절단).
            decision = await self._decide_asr_backend()
        if decision is None:
            # ASR 검증 시점에는 LLM/TTS가 이미 떠 있다 — "실패하면 그 안에서 정리까지"
            # 계약대로 형제를 고아로 남기지 않는다 (_start_locked이 락 보유 중이라
            # _spawn의 실패 처리와 같은 직접 호출이 안전하다).
            logger.error("❌ ASR 서버 시작 실패")
            self._mark_error_hint()
            self._set_overall(ui_str("오류 발생"))
            await self._error_teardown_locked()
            return False
        server_bin = decision.binary   # LLM 결정(로컬 모드) 또는 ASR 독자 결정(API 모드)의 바이너리

        model_path, mmproj_path = asr_core.model_paths(server_config.ASR.ASR_MODEL)
        if not (os.path.exists(model_path) and os.path.exists(mmproj_path)):
            logger.error("❌ ASR 서버 시작 실패")
            logger.error(f"[진단] 원인: 음성인식 모델 파일 없음 — {model_path}")
            logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 Asr을 다운로드하세요"
                         " (1.7B는 음성인식 탭)")
            self._mark_error_hint()
            self._set_overall(ui_str("오류 발생"))
            await self._error_teardown_locked()   # 이미 뜬 LLM/TTS 정리 (위와 동일 이유)
            return False

        # GPU 지정: LLM과 같은 백엔드의 가시성 env (자식 프로세스별 사본이라 충돌 없음)
        env_asr = self._asr_env(env_base, decision, server_bin)

        # ASR 키: LLM과 같이 기동마다 새로 만들어 인자로만 준다 — 메인 서버(asr.transcribe)는 ASR_API_KEY env로 받는다.
        asr_key = secrets.token_hex(32)
        self._child_api_keys[ASR_KEY_ENV] = asr_key
        asr_args = build_asr_args(model_path=model_path, mmproj_path=mmproj_path, api_key=asr_key)
        log_args = ["****" if a == asr_key else a for a in asr_args]
        logger.info(f"ASR 시작: {server_bin.exe_path} {' '.join(log_args)}")
        if not await self._spawn("asr", server_bin.exe_path, asr_args,
                                 server_bin.bin_dir, env_asr):
            return False
        logger.info("[ASR] 프로세스 시작됨")
        return True

    def _asr_env(self, env_base: dict, decision: BackendDecision,
                 server_bin: ServerBinary) -> dict:
        """ASR 기동 env — 결정된 백엔드(로컬은 LLM과 공유, API 모드는 ASR 독자 결정)의 가시성 규칙을 ASR 지정 GPU에 적용한다.

        지정 GPU를 그 백엔드로 쓸 수 없으면(비NVIDIA/UUID 없음/목록에 없음) 경고만
        남기고 가시성 제한 없이(기본 GPU) 기동한다 — ASR 때문에 전체 기동을 막지 않는다.
        """
        asr_idx = int(server_config.ASR.ASR_GPU_INDEX)
        if asr_idx < 0:                      # 자동 선택 — 가시성 제한 없음
            return backend_select.apply_backend_env(env_base, decision, "",
                                                    self._llm_gpus, server_bin)

        gpu_csv = str(asr_idx)
        if decision.backend.name == "cuda":
            # CUDA는 NVIDIA만 쓴다 — 다른 벤더를 지정했으면 여기서 걸러야 UUID가
            # 있는 AMD/Intel 장치가 엉뚱하게 CUDA_VISIBLE_DEVICES로 나가지 않는다.
            picked = backend_select.selected_gpus(gpu_csv, self._llm_gpus)
            if picked and not is_nvidia(picked[0]):
                logger.warning(f"ASR 지정 GPU(gpu_id={asr_idx})는 NVIDIA가 아니라 CUDA에서 "
                               f"쓸 수 없습니다 — 기본 GPU로 기동합니다")
                gpu_csv = ""

        try:
            env_asr = backend_select.apply_backend_env(env_base, decision, gpu_csv,
                                                       self._llm_gpus, server_bin)
        except ValueError as e:
            logger.warning(f"ASR 지정 GPU(gpu_id={asr_idx})를 {decision.backend.label}에서 쓸 수 없어 "
                           f"기본 GPU로 기동합니다 ({e})")
            return backend_select.apply_backend_env(env_base, decision, "",
                                                    self._llm_gpus, server_bin)

        if gpu_csv and not any(k in env_asr for k in backend_select.VISIBILITY_KEYS):
            # 가시성 키가 하나도 안 붙었다 = 지정 인덱스가 현재 GPU 목록에 없다
            logger.warning(f"ASR 지정 GPU(gpu_id={asr_idx})가 목록에 없어 기본 GPU로 기동합니다")
        return env_asr

    async def _start_main(self, env: dict, pyexe: str) -> bool:
        """메인 서버 기동 (FastAPI) + DB에서 서버 설정 로드.

        메인 env에만 감독자 표시(SUPERVISOR_ENV=1)를 얹는다(보고서 R6) — 메인의 /restart가 execv로 감독 밖에
        새 서버를 띄우는 대신 RESTART_EXIT_CODE로 끝나 이 감독자가 전체를 다시 띄우게 한다(runtime_control.restart_auto).
        이번 기동에서 TTS·ASR에 준 키(_child_api_keys)도 메인 env에만 얹는다 — tts_client·asr이 헤더로 보낸다.
        """
        env = {**env, SUPERVISOR_ENV: "1", **self._child_api_keys}
        program, args = self._best_server_cmd_program_args(pyexe)
        logger.info(f"Main 시작: {program} {' '.join(args)}")
        self._set_overall("running(process)")
        if not await self._spawn("main", program, args, self.workdir, env):
            return False
        logger.info("[Main] 프로세스 시작됨")
        await asyncio.to_thread(init_server_settings)
        return True

    # ── 환경/유틸 (Ui/server_control 줄 436~468, 798~834 이식) ──
    def _prepare_environment(self) -> dict:
        """공통 환경 변수를 설정합니다.

        _start_locked이 이 env에서 LLM·TTS·ASR 사본을 뜨고 원본은 메인 서버가 쓰므로, 여기서 넣은 값은
        모든 자식에 실린다(자식 출력 UTF-8 고정 CHILD_UTF8_ENV 포함).
        새 기동의 시작이므로 지난 기동의 보조 서버 키(_child_api_keys)와 메인 llama-server 키(_llm_api_key)를 비운다. 부모 env에
        같은 이름의 키가 있어도(관리 패널을 띄운 셸 등) 자식에게 물려주지 않는다 — 키는 이번 기동의 _start_tts·_start_asr만 넣는다.
        """
        self._child_api_keys = {}
        self._llm_api_key = ""
        env = dict(os.environ)
        for name in (TTS_KEY_ENV, ASR_KEY_ENV):
            env.pop(name, None)
        env.update(CHILD_UTF8_ENV)

        # Python 경로 보정
        pyexe = self._pick_python_exe()
        pyroot = os.path.dirname(pyexe)
        path_parts = [env.get("PATH", "")]
        for sub in ("Library\\bin", "Scripts"):
            p = os.path.join(pyroot, sub)
            if os.path.isdir(p):
                path_parts.insert(0, p)
        path_parts.insert(0, pyroot)
        env["PATH"] = os.pathsep.join(path_parts)

        # 내부 서버 URL 환경변수 — API 모드는 llama-server가 없으니 넣지 않는다(있어도 무해하지만 오해를 부른다)
        if not server_config.is_api_mode():
            env["LLAMA_SERVER_URL"] = f"http://{server_config.PORTS.LLAMA_HOST}:{server_config.PORTS.LLAMA_PORT}"
            env["LLAMA_SERVER_MODEL"] = server_config.LLM.LOCATION_MODEL
        env["TTS_SERVER_URL"] = f"http://{server_config.PORTS.TTS_HOST}:{server_config.PORTS.TTS_PORT}"

        return env

    def _service_ports(self) -> dict:
        """보조 서비스 포트 규칙 — {"llm"|"tts"|"asr": (host, port, 켜짐)}. 기동 검사와 정지 정리가 같은 규칙을 쓴다(보고서 D1).

        켜짐: 로컬 모드의 LLM(API 모드는 llama-server를 띄우지 않는다), TTS_MODE≠0인 TTS, ASR_ENABLED인 ASR.
        꺼진 서비스는 우리가 띄우지 않으므로 그 포트를 쓰는 무관한 프로그램을 건드리지 않는다.
        """
        ports = server_config.PORTS
        return {
            "llm": (ports.LLAMA_HOST, ports.LLAMA_PORT, not server_config.is_api_mode()),
            "tts": (ports.TTS_HOST, ports.TTS_PORT, int(getattr(server_config.TTS, "TTS_MODE", 0)) != 0),
            "asr": (ports.ASR_HOST, ports.ASR_PORT, bool(getattr(server_config.ASR, "ASR_ENABLED", False))),
        }

    def _check_and_free_startup_ports(self) -> bool:
        """서버 시작 전, Main/Audio와 켠 보조 서비스(LLM/TTS/ASR)가 사용할 포트가 비어있는지 확인하고
        점유 중이면 정리를 시도합니다. 이전 실행에서 비정상 종료된 LLM/TTS 프로세스가
        포트를 계속 붙잡고 있으면 새 프로세스가 바인딩에 실패하므로 반드시 확인해야 합니다.

        정리는 우리 고아만 끈다(force_free_port). 남의 프로그램이 쥐었으면 끄지 않고 (포트, 그 프로그램 목록)을
        self._port_conflict에 남긴 뒤 False — _start_locked가 [진단]에 그 이름·PID를 싣는다(보고서 D1).
        """
        self._port_conflict = None
        ports_to_check = [
            (self.host, self.port),
            (server_config.PORTS.AUDIO_SERVER_HOST, server_config.PORTS.AUDIO_SERVER_PORT),
        ]
        # 보조 서비스는 켠 것만 — API 모드의 LLM·꺼진 TTS·ASR 포트를 점유 중인 무관한 프로세스는 검사·정리하지 않는다.
        ports_to_check += [(host, port) for host, port, enabled in self._service_ports().values() if enabled]
        for host, p in ports_to_check:
            if not is_port_free(host, p):
                logger.warning(f"포트 {p}가 사용 중입니다. 이전 실행의 잔여 프로세스인지 확인합니다...")
                if not force_free_port(p, retries=3):
                    self._port_conflict = (p, port_conflict(p))
                    logger.error(f"포트 {p}를 확보할 수 없습니다. 시작을 중단합니다.")
                    return False
        return True

    def _pick_python_exe(self) -> str:
        """자식 파이썬 프로세스(메인·TTS)에 쓸 인터프리터 — 명시 python_exe > venv_dir 안 python > 현재 실행 파일.
        현재 실행 파일이 pythonw.exe(로그인 시 실행, 묶음 S11 사용자 결정)면 같은 폴더의 python.exe(console_interpreter) — 창 없는
        콘솔을 받아(console_child_flags) 자식이 띄우는 프로그램도 창이 뜨지 않는다."""
        if self.python_exe and os.path.exists(self.python_exe):
            return self.python_exe
        if self.venv_dir:
            sub = "Scripts" if platform.system() == "Windows" else "bin"
            exe = "python.exe" if platform.system() == "Windows" else "python"
            cand = os.path.join(self.venv_dir, sub, exe)
            if os.path.exists(cand):
                return cand
        return console_interpreter(sys.executable)

    def _best_server_cmd_program_args(self, pyexe: str):
        """메인 서버(uvicorn) 기동 명령 — (program, args)를 돌려준다. 워커는 1개 고정.
        --no-proxy-headers: 프록시 머리글(X-Forwarded-For 등)로 접속 주소를 바꾸지 않는다 — 접속 토큰의 루프백 면제
        (Core/runtime/access_guard)를 실제 접속 주소로만 판정하고, 환경 변수로 신뢰 범위가 넓어지는 길도 닫는다(보안 S2 2단계)."""
        program = pyexe
        workers = 1  # uvicorn 워커는 1로 고정 (내부 Executor 사용)
        args = ["-m", "uvicorn", self.module_spec, "--host", self.host,
                "--port", str(self.port), "--workers", str(workers), "--no-proxy-headers"]
        return program, args
