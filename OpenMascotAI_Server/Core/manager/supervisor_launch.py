# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/supervisor_launch.py
# SupervisorLaunchMixin — 기동 준비/실행 메서드군 (Ui/server_control 줄 317~485,
# 798~834 이식). Core/manager/supervisor.py의 Supervisor에 믹스인된다 — 단독 사용 불가.
# 전제 속성(전부 Supervisor.__init__에서 초기화): self.workdir / self.host /
#   self.port / self.module_spec / self.venv_dir / self.python_exe
# 전제 메서드(Supervisor 코어 제공): _spawn / _mark_error_hint / _set_overall /
#   _set_service / _error_teardown_locked
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import platform
import secrets
import sys

import Core.hardware.gpu_info as gpu_info
import Core.runtime.server_config as server_config
from Core.LlamaCpp import gpu_config
from Core.LlamaCpp.binaries import ServerBinary, resolve_server_binary
from Core.LlamaCpp.server_args import (build_server_args, llm_total_context,
                                       resolve_model_files)
from Core.manager.managed_process import init_server_settings
from Core.runtime.process_utils import force_free_port, is_port_free

logger = logging.getLogger("system.server_control.launch")


def build_asr_args(*, model_path: str, mmproj_path: str) -> list[str]:
    """ASR llama-server 기동 인자 (스모크 실측 조합 — 생성 파라미터는 요청별로 지정)."""
    return ["-m", model_path, "--mmproj", mmproj_path,
            "--host", server_config.PORTS.ASR_HOST,
            "--port", str(server_config.PORTS.ASR_PORT)]


class SupervisorLaunchMixin:
    """Supervisor의 기동 준비/실행 부분 (본문은 분리 당시 그대로 유지한다)."""

    async def _start_llm(self, env: dict, env_llm: dict) -> bool:
        """LLM 서버 기동 (프리빌드 llama.cpp llama-server, Vulkan).

        env(메인용)에는 LLAMA_API_KEY를, env_llm에는 GPU 가시성/라이브러리 경로를
        채운다 — 둘 다 호출자의 dict를 그대로 갱신한다.

        단계: 바이너리 준비(_resolve_llm_binary) → 모델 파일 검증(_resolve_llm_models)
        → 기동 인자/cwd 구성(_build_llm_invocation) → 프로세스 기동.
        """
        # GPU 설정 적용 (LLM 전용 — TTS는 ONNX 서버가 EP를 자동 선택)
        # 인덱스는 Vulkan 열거 순서(gpu_info의 gpu_id) 기준이다.
        if server_config.LLM.GPU_INDEX:
            env_llm["GGML_VK_VISIBLE_DEVICES"] = str(server_config.LLM.GPU_INDEX)

        self._set_service("llm", "booting")
        server_bin = await self._resolve_llm_binary()
        if server_bin is None:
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

        llama_args, llm_cwd = self._build_llm_invocation(
            server_bin=server_bin, mmproj_path=mmproj_path, lora_path=lora_path,
            mtp_path=mtp_path, mtp_enabled=mtp_enabled, llm_api_key=llm_api_key)

        # 리눅스에서는 .so 로딩용 LD_LIBRARY_PATH가 env에 담겨 온다 (기존 값이 있으면 보존해 앞에 붙인다)
        for key, value in server_bin.env.items():
            prev = env_llm.get(key, "")
            env_llm[key] = value + (os.pathsep + prev if prev else "")

        # 로그에 API 키가 남지 않도록 마스킹한 인자 목록으로 기록한다
        log_args = ["****" if a == llm_api_key else a for a in llama_args]
        logger.info(f"LLM 시작: {server_bin.exe_path} {' '.join(log_args)}")
        if not await self._spawn("llm", server_bin.exe_path, llama_args, llm_cwd, env_llm):
            return False
        logger.info("[LLM] 프로세스 시작됨")
        return True

    async def _resolve_llm_binary(self, label: str = "LLM") -> ServerBinary | None:
        """llama-server 바이너리를 준비한다 — 실패 시 [진단] 로그·오류 표시 후 None.

        label은 실패 로그의 문맥 표시(LLM/ASR — 같은 프리빌드를 공유한다)."""
        logger.info("llama-server 바이너리 준비 중... (수동으로 아카이브만 둔 경우 첫 기동 시 해제로 수십 초 걸릴 수 있습니다)")
        try:
            return await asyncio.to_thread(
                resolve_server_binary, os.path.join(self.workdir, "Lib", "LlamaCpp"))
        except Exception as e:
            logger.error(f"❌ {label} 서버 시작 실패")
            logger.error(f"[진단] 원인: llama-server 바이너리 준비 실패 — {e}")
            logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 llama.cpp를 다시 다운로드하세요")
            self._mark_error_hint()
            self._set_overall("오류 발생")
            return None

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
            self._set_overall("오류 발생")
            return None

        if mtp_enabled:
            logger.info("MTP 사용: draft-mtp"
                        + (" (별도 MTP GGUF)" if mtp_path else " (베이스 통합형)"))
        return mmproj_path, lora_path, mtp_path, mtp_enabled

    def _build_llm_invocation(self, *, server_bin: ServerBinary, mmproj_path: str,
                              lora_path: str, mtp_path: str, mtp_enabled: bool,
                              llm_api_key: str) -> tuple[list[str], str]:
        """server_config에서 기동 인자(llama_args)와 실행 cwd를 구성한다."""
        llama_model_path = f"{server_config.LLM.LOCATION}/{server_config.LLM.LOCATION_MODEL}"
        # UI의 CONTEXT는 채팅 예산의 기준(히스토리 70%·max_tokens)이고, 서버 -c는 슬롯별
        # 독립 KV(--no-kv-unified)가 슬롯 수로 균등 분할하므로 슬롯 수만큼 곱한다
        # (스펙 2026-08-21 슬롯 고정: 채팅 슬롯이 CONTEXT를 온전히 갖는다).
        context_val = llm_total_context(gpu_config.align_context(
            int(server_config.LLM.CONTEXT) if str(server_config.LLM.CONTEXT).isdigit() else 4096))
        tensor_split_str = gpu_config.select_active_tensor_split(
            str(server_config.LLM.GPU_INDEX), str(server_config.LLM.GPU_SPLIT)
        )
        # 분할 모드는 layer 고정 — llama.cpp Vulkan 백엔드는 row 분할(split buffer)을
        # 구현하지 않아 켜면 즉사한다 (RTX 3090 x2 실사례: "does not support split buffers").
        # 텐서 병렬 옵션은 이 제약 때문에 UI/설정에서 제거됐다.
        split_mode = "layer"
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
        """TTS 서버 기동 (GPT-SoVITS) — TTS 비활성화 시 기동 생략."""
        project_root = self.workdir

        tts_mode = int(getattr(server_config.TTS, "TTS_MODE", 0))
        if tts_mode != 0:
            tts_script = os.path.join(project_root, "Lib", "GptSoVits", "api_v2.py")
            tts_device = "cpu" if tts_mode == 2 else "auto"
            tts_args = [tts_script, "-a", server_config.PORTS.TTS_HOST,
                        "-p", str(server_config.PORTS.TTS_PORT), "-d", tts_device]
            tts_cwd = os.path.join(project_root, "Lib", "GptSoVits")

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

        # Core/ai/asr.py는 톱레벨에서 requests를 import한다 — 관리 프로세스의 지연
        # import 규율(안 쓰는 기능은 안 얹는다)을 지키려고 켬이 확정된 뒤에 불러온다.
        import Core.ai.asr as asr_core

        self._set_service("asr", "booting")
        server_bin = await self._resolve_llm_binary(label="ASR")   # LLM과 같은 프리빌드 재사용
        if server_bin is None:
            # ASR 검증 시점에는 LLM/TTS가 이미 떠 있다 — "실패하면 그 안에서 정리까지"
            # 계약대로 형제를 고아로 남기지 않는다 (_start_locked이 락 보유 중이라
            # _spawn의 실패 처리와 같은 직접 호출이 안전하다).
            await self._error_teardown_locked()
            return False

        model_path, mmproj_path = asr_core.model_paths(server_config.ASR.ASR_MODEL)
        if not (os.path.exists(model_path) and os.path.exists(mmproj_path)):
            logger.error("❌ ASR 서버 시작 실패")
            logger.error(f"[진단] 원인: 음성인식 모델 파일 없음 — {model_path}")
            logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 Asr을 다운로드하세요"
                         " (1.7B는 음성인식 탭)")
            self._mark_error_hint()
            self._set_overall("오류 발생")
            await self._error_teardown_locked()   # 이미 뜬 LLM/TTS 정리 (위와 동일 이유)
            return False

        # GPU 지정: LLM과 같은 Vulkan 가시성 env (자식 프로세스별 사본이라 충돌 없음)
        env_asr = dict(env_base)
        if server_config.ASR.ASR_GPU_INDEX >= 0:
            env_asr["GGML_VK_VISIBLE_DEVICES"] = str(server_config.ASR.ASR_GPU_INDEX)
        for key, value in server_bin.env.items():
            prev = env_asr.get(key, "")
            env_asr[key] = value + (os.pathsep + prev if prev else "")

        asr_args = build_asr_args(model_path=model_path, mmproj_path=mmproj_path)
        logger.info(f"ASR 시작: {server_bin.exe_path} {' '.join(asr_args)}")
        if not await self._spawn("asr", server_bin.exe_path, asr_args,
                                 server_bin.bin_dir, env_asr):
            return False
        logger.info("[ASR] 프로세스 시작됨")
        return True

    async def _start_main(self, env: dict, pyexe: str) -> bool:
        """메인 서버 기동 (FastAPI) + DB에서 서버 설정 로드."""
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
        """공통 환경 변수를 설정합니다."""
        env = dict(os.environ)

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

        # 내부 서버 URL 환경변수
        env["LLAMA_SERVER_URL"] = f"http://{server_config.PORTS.LLAMA_HOST}:{server_config.PORTS.LLAMA_PORT}"
        env["LLAMA_SERVER_MODEL"] = server_config.LLM.LOCATION_MODEL
        env["TTS_SERVER_URL"] = f"http://{server_config.PORTS.TTS_HOST}:{server_config.PORTS.TTS_PORT}"

        return env

    def _check_and_free_startup_ports(self) -> bool:
        """서버 시작 전, Main/Audio/LLM/TTS/ASR가 사용할 모든 포트가 비어있는지 확인하고
        점유 중이면 정리를 시도합니다. 이전 실행에서 비정상 종료된 LLM/TTS 프로세스가
        포트를 계속 붙잡고 있으면 새 프로세스가 바인딩에 실패하므로 반드시 확인해야 합니다."""
        ports_to_check = [
            (self.host, self.port),
            (server_config.PORTS.AUDIO_SERVER_HOST, server_config.PORTS.AUDIO_SERVER_PORT),
            (server_config.PORTS.LLAMA_HOST, server_config.PORTS.LLAMA_PORT),
        ]
        # TTS 비활성화 시에는 TTS 서버를 띄우지 않으므로, 해당 포트를 점유 중인
        # 무관한 프로세스를 강제 종료하지 않도록 검사 대상에서 제외한다.
        if int(getattr(server_config.TTS, "TTS_MODE", 0)) != 0:
            ports_to_check.append((server_config.PORTS.TTS_HOST, server_config.PORTS.TTS_PORT))
        # ASR 비활성화 시에도 TTS와 같은 이유로 검사 대상에서 제외한다.
        if bool(getattr(server_config.ASR, "ASR_ENABLED", False)):
            ports_to_check.append((server_config.PORTS.ASR_HOST, server_config.PORTS.ASR_PORT))
        for host, p in ports_to_check:
            if not is_port_free(host, p):
                logger.warning(f"포트 {p}가 사용 중입니다. 프로세스 종료를 시도합니다...")
                if not force_free_port(p, retries=3):
                    logger.error(f"포트 {p}를 확보할 수 없습니다. 시작을 중단합니다.")
                    return False
        return True

    def _pick_python_exe(self) -> str:
        if self.python_exe and os.path.exists(self.python_exe):
            return self.python_exe
        if self.venv_dir:
            sub = "Scripts" if platform.system() == "Windows" else "bin"
            exe = "python.exe" if platform.system() == "Windows" else "python"
            cand = os.path.join(self.venv_dir, sub, exe)
            if os.path.exists(cand):
                return cand
        return sys.executable

    def _best_server_cmd_program_args(self, pyexe: str):
        program = pyexe
        workers = 1  # uvicorn 워커는 1로 고정 (내부 Executor 사용)
        args = ["-m", "uvicorn", self.module_spec, "--host", self.host,
                "--port", str(self.port), "--workers", str(workers)]
        return program, args
