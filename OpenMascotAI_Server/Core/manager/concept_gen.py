# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/concept_gen.py
# 캐릭터 컨셉 자동 생성 — 로컬 모드는 서버(Supervisor) 정지 상태에서만 순정(LoRA 없음)
# llama-server를 임시 기동해 컨셉을 1회 생성하고 종료한다. API 모드는 활성 프로바이더로
# 1회 호출(providers/oneshot)하며 서버 실행 여부와 무관하다(스펙 4차 §4-2, 2026-09-10).
# (검색 지시어 2회차 생성은 검색분류 라우터 퇴역과 함께 제거 — 2026-09-02)
# 진행 상태는 이벤트 버스 type="concept_gen" {stage}로 흐른다. (스펙 §3.4, 2026-08-27)
#   로컬: loading → generating → done/error, API: api → done/error
# 진입점: routes/character.py(POST 컨셉 생성)가 generate()를, routes/system.py(서버 시작 가드)가 is_running()을 부른다.
# EN: One-shot character-concept generation. Local mode spins up a stock (no-LoRA) llama-server only while
#     the Supervisor is stopped, calls /v1/chat/completions once and always tears it down; API mode calls the
#     active provider via providers/oneshot. Progress flows as "concept_gen" bus events. Entered from
#     routes/character.py; routes/system.py consults is_running().
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import secrets

import Core.runtime.server_config as server_config
from Core.runtime.ui_text import exc_text, ui_text, ui_value

logger = logging.getLogger("system.concept_gen")


class ConceptGenError(Exception):
    """생성 불가(모델 미설정·기동 실패·타임아웃) — 사용자에게 그대로 보여줄 메시지(ui_text — 웹이 번역)."""


class ConceptGenBusy(ConceptGenError):
    """지금은 생성할 수 없음(서버 구동 중 / 이미 생성 중)."""


# 입력 필드 → 한국어 라벨. 순서 = 프롬프트에 나열되는 순서.
# 웹 UI(Ui/web/js/tabs/character.js)의 PROFILE_FIELDS와 키·순서가 1:1이어야 한다.
FIELD_LABELS = (
    ("gender", "성별"), ("birth", "생년월일"), ("traits", "성격·특성"),   # loc-ignore — 생성 프롬프트 라벨(LLM 전용)
    ("speech", "말투"), ("relation", "사용자와의 관계·호칭"), ("job", "직업·배경"),   # loc-ignore — 생성 프롬프트 라벨(LLM 전용)
    ("likes", "좋아하는 것"), ("dislikes", "싫어하는 것"), ("taboo", "금지사항"),   # loc-ignore — 생성 프롬프트 라벨(LLM 전용)
    ("first_person", "1인칭"),   # loc-ignore — 생성 프롬프트 라벨(LLM 전용)
)

_SYSTEM_PROMPT = (
    "당신은 캐릭터 페르소나 작가입니다. 아래 정보로 데스크톱 마스코트 AI의 "   # loc-ignore — 페르소나 작성 프롬프트(LLM 전용)
    "시스템 프롬프트(캐릭터 컨셉)를 한국어로 작성하십시오.\n"
    "- 캐릭터 이름과 사용자 이름은 주어진 실명 그대로 쓰고, {characterName} 같은 "
    "변수·플레이스홀더는 절대 쓰지 마십시오.\n"
    "- 캐릭터에게 지시하는 2인칭 서술('당신은 …입니다')로 쓰십시오.\n"
    "- 성격·말투·관계·금지사항이 실제 대화에서 드러나도록 구체적으로 쓰되, 700자 이내로 쓰십시오.\n"
    "- 컨셉 본문만 출력하고 제목·머리말·설명을 붙이지 마십시오."
)

# 생성 샘플링 온도 — 700자 컨셉에 다양성은 주되 형식(2인칭·본문만)은 지키는 선
GEN_TEMPERATURE = 0.7
# 로컬(임시 llama-server) 경로의 max_tokens — 700자 한국어 본문 + 여유
GEN_MAX_TOKENS = 1024
# API 경로 상한 — openai_compat.API_MAX_TOKENS[concept](2048)와 같은 값. transform_payload가 min(요청, 2048)로
# 자르므로 1024를 넘기면 그대로 1024가 된다(gpt-5.x는 reasoning 토큰이 이 안에서 차감돼 본문이 잘릴 수 있음).
API_GEN_MAX_TOKENS = 2048
LOAD_TIMEOUT_S = 300      # 모델 로드 대기 상한 (대형 모델 + 첫 압축 해제 여유)
COMPLETE_TIMEOUT_S = 180  # 생성 자체의 상한

# 대기 경로 금지 불변식: generate()가 locked() 선검사로 즉시 거부하므로 이 락은
# 절대 대기(waiter) 경로에 들어가지 않는다 — 대기 경로는 이벤트 루프에 바인딩되므로
# (asyncio.run을 여러 번 도는 테스트에서 RuntimeError) 선검사를 제거하지 말 것.
_lock = asyncio.Lock()


def is_running() -> bool:
    """생성 진행 중 여부 — /api/server/start 가드가 소비한다."""
    return _lock.locked()


def build_messages(character_name: str, user_name: str, profile: dict) -> list:
    """생성용 채팅 메시지(순수). 빈 필드는 생략한다."""
    lines = [f"캐릭터 이름: {str(character_name or '').strip() or '(미정)'}"]   # loc-ignore — 생성 프롬프트(LLM 전용)
    user_name = str(user_name or "").strip()
    if user_name:
        lines.append(f"사용자 이름: {user_name}")   # loc-ignore — 생성 프롬프트(LLM 전용)
    profile = profile if isinstance(profile, dict) else {}
    for key, label in FIELD_LABELS:
        value = str(profile.get(key) or "").strip()
        if value:
            lines.append(f"{label}: {value}")
    return [{"role": "system", "content": _SYSTEM_PROMPT},
            {"role": "user", "content": "\n".join(lines)}]


def _publish(bus, stage: str, detail: str = ""):
    """진행 스테이지를 concept_gen 이벤트로 발행한다. bus가 None(테스트·직접 호출)이면 아무것도 안 한다."""
    if bus is not None:
        bus.publish("concept_gen", {"stage": stage, **ui_value("detail", detail)})   # detail_i18n — character.js tMsg


async def generate(fields: dict, supervisor, bus) -> dict:
    """게이트 검사 후 컨셉을 생성해 {'concept': ...} 를 돌려준다. 로컬 모드 = 임시 llama-server(서버 정지 상태에서만),
    API 모드 = 활성 프로바이더 1회 호출(서버 실행 여부 무관, 스펙 4차 §4-2). _lock은 두 모드 공통(중복 생성 방지)."""
    if _lock.locked():
        raise ConceptGenBusy(ui_text("이미 컨셉 생성이 진행 중입니다"))
    api_mode = server_config.is_api_mode()
    if not api_mode and any(mp.alive for mp in supervisor.procs.values()):
        raise ConceptGenBusy(ui_text("서버 구동 중에는 생성할 수 없습니다 — 서버를 정지한 뒤 시도하세요"))
    async with _lock:
        if api_mode:
            if not str(server_config.API.MODEL or "").strip():
                raise ConceptGenError(ui_text("LLM 탭에서 모델 ID를 고르세요"))
        else:
            model_dir = str(server_config.LLM.LOCATION or "").strip()
            model_file = str(server_config.LLM.LOCATION_MODEL or "").strip()
            if not model_dir or not model_file:
                raise ConceptGenError(ui_text("LLM 모델이 설정되지 않았습니다 — LLM 탭에서 모델을 지정하세요"))
        fields = fields if isinstance(fields, dict) else {}
        messages = build_messages(
            fields.get("character_name") or server_config.LLM.LLM_CHARACTER_NAME,
            fields.get("user_name") or server_config.LLM.LLM_USER_NAME,
            fields.get("profile") or server_config.LLM.CHARACTER_PROFILE,
        )
        return await (_run_generation_api(messages, bus) if api_mode else _run_generation(messages, bus))


async def _run_generation_api(messages: list, bus) -> dict:
    """API 모드 — 활성 프로바이더로 1회(providers/oneshot). 임시 llama-server 없음.

    timeout=COMPLETE_TIMEOUT_S는 HTTP 경로의 requests 타임아웃이자 own_transport 어댑터의 1회 호출 타임아웃(재전송 없음)
    — wait_for(+5s)가 바깥 상한. wait_for가 먼저 끊기면 락은 해제되지만 워커 스레드는 어댑터/requests 타임아웃까지 진행한다.
    "api" 발행 이후의 모든 이탈은 터미널 스테이지(done/error)를 남기고, error detail은 사용자 문구와 같다(로컬 경로와 동일)."""
    import requests

    from Core.llm.providers import oneshot
    from Core.llm.providers.base import LLMUnauthorized
    _publish(bus, "api", f"{server_config.API.PRESET} · {server_config.API.MODEL}")
    try:
        text = await asyncio.wait_for(
            asyncio.to_thread(oneshot.complete_once, messages, max_tokens=API_GEN_MAX_TOKENS,
                              timeout=COMPLETE_TIMEOUT_S, temperature=GEN_TEMPERATURE),
            COMPLETE_TIMEOUT_S + 5)
    except (TimeoutError, requests.Timeout):
        # TimeoutError 하나로 wait_for(asyncio.TimeoutError — 3.11+에선 builtin과 같은 클래스)와 own_transport 어댑터의
        # 시간 초과(Anthropic APITimeoutError → TimeoutError)를 모두 받는다. HTTP 경로는 requests.Timeout.
        err = ConceptGenError(ui_text("컨셉 생성이 {0}초 안에 끝나지 않았습니다", COMPLETE_TIMEOUT_S))
    except LLMUnauthorized as e:
        err = ConceptGenError(ui_text("API 키를 먼저 저장하세요 (LLM 탭) — {0}", exc_text(e)))
    except Exception as e:      # noqa: BLE001 — HTTP·연결 오류 등은 메시지째로 사용자에게
        err = ConceptGenError(ui_text("API 호출 실패 — {0}", exc_text(e)))
    except BaseException:
        # 취소(CancelledError) 등 — 로컬 경로와 같이 스트림만 터미널로 닫고 그대로 올린다
        _publish(bus, "error", ui_text("생성이 중단됐습니다"))
        raise
    else:
        err = None if text.strip() else ConceptGenError(ui_text("모델 응답이 비었습니다 — 다시 시도해 보세요"))
    if err is not None:
        _publish(bus, "error", exc_text(err))
        raise err
    _publish(bus, "done", "")
    return {"concept": text.strip()}


async def _run_generation(messages: list, bus) -> dict:
    """임시 llama-server 기동 → 준비 대기 → completion 1회(컨셉) → 무조건 종료.

    "loading" 발행 이후의 모든 이탈은 터미널 스테이지(done/error)를 남긴다 —
    스폰 실패·취소 포함. 버스 구독 UI가 '로드 중'에 영구히 멈추지 않게."""
    proc = None
    api_key = secrets.token_hex(32)
    _publish(bus, "loading", ui_text("모델 로드 중"))
    try:
        proc, decision = await _spawn_llama(api_key)
        await _wait_ready(proc, decision.backend.label, decision.fallback_allowed)
        _publish(bus, "generating", ui_text("컨셉 생성 중"))
        text = await asyncio.wait_for(
            asyncio.to_thread(_request_completion, messages, api_key), COMPLETE_TIMEOUT_S)
        _publish(bus, "done", "")
        return {"concept": text}
    except asyncio.TimeoutError:
        _publish(bus, "error", ui_text("컨셉 생성 시간 초과"))
        raise ConceptGenError(ui_text("컨셉 생성이 {0}초 안에 끝나지 않았습니다", COMPLETE_TIMEOUT_S))
    except ConceptGenError as e:
        _publish(bus, "error", exc_text(e))
        raise
    except BaseException:
        # 취소(CancelledError) 등 — 정리는 finally가 하고, 스트림만 터미널로 닫는다.
        _publish(bus, "error", ui_text("생성이 중단됐습니다"))
        raise
    finally:
        if proc is not None:
            try:
                proc.terminate()
            except ProcessLookupError:
                pass
            try:
                await asyncio.wait_for(proc.wait(), 10)
            except BaseException as e:
                # 종료 대기 실패(타임아웃)·정리 중 재취소 — 어느 쪽이든 킬은 보장한다.
                try:
                    proc.kill()
                except ProcessLookupError:
                    pass
                if not isinstance(e, (asyncio.TimeoutError, ProcessLookupError)):
                    raise


async def _spawn_llama(api_key: str):
    """LoRA 없는 최소 구성으로 llama-server 서브프로세스를 띄운다.

    (proc, decision)을 돌려준다 — 백엔드 라벨·자동 CUDA 여부가 로드 실패 진단에 쓰인다.
    """
    # 무거운 의존은 지연 import — 관리 서버 기동 경로에 얹지 않는다.
    import platform

    import Core.hardware.gpu_info as gpu_info
    from Core.LlamaCpp import backend_select, binaries
    from Core.LlamaCpp.server_args import build_server_args, llm_total_context, resolve_model_files
    from Core.runtime import job_object, process_utils

    workdir = os.getcwd()
    # 백엔드 결정은 수퍼바이저(LLM·ASR)와 같은 규칙을 쓴다 — resolve는 호출 시점의
    # 모듈 속성으로 넘긴다(테스트 대역이 binaries에 붙는다).
    try:
        gpus = await asyncio.to_thread(gpu_info.get_all_vram_info)
        decision = await asyncio.to_thread(
            backend_select.decide, os.path.join(workdir, "Lib", "LlamaCpp"), platform.system(),
            str(getattr(server_config.LLM, "BACKEND", "auto")), str(server_config.LLM.GPU_INDEX),
            gpus, binaries.resolve_server_binary)
    except Exception as e:
        raise ConceptGenError(ui_text("llama-server 바이너리 준비 실패 — {0}", exc_text(e)))
    if decision.error:
        raise ConceptGenError(ui_text("llama-server 바이너리 준비 실패 — {0}", decision.error))
    server_bin = decision.binary

    try:
        # stock_mode=True 강제: 컨셉 생성은 항상 순정(LoRA 제외)으로 (스펙 §2)
        mmproj_path, _lora, _mtp = resolve_model_files(
            server_config.LLM.LOCATION,
            getattr(server_config.LLM, "MMPROJ_PATH", ""), "", True, "")
    except ValueError as e:
        raise ConceptGenError(ui_text("모델 파일 검증 실패 — {0}", exc_text(e)))

    host = server_config.PORTS.LLAMA_HOST
    port = int(server_config.PORTS.LLAMA_PORT)
    # 포트 정리(프로세스 조회·종료 대기로 수 초)는 이벤트 루프를 막지 않게 스레드에서. 남의 프로그램은 끄지 않으므로(S4 D1)
    # 그 이름·PID를 문구에 실어 무엇을 닫으면 되는지 보이게 한다.
    if not process_utils.is_port_free(host, port) and not await asyncio.to_thread(
            process_utils.force_free_port, port, 3):
        holders = process_utils.port_conflict(port)
        if holders:
            raise ConceptGenError(ui_text("LLM 포트 {0}를 다른 프로그램이 쓰고 있습니다 — {1}을(를) 닫은 뒤 다시 시도하세요",
                                          port, process_utils.describe_holders(holders)))
        raise ConceptGenError(ui_text("LLM 포트 {0}를 확보할 수 없습니다", port))

    args = build_server_args(
        model_path=f"{server_config.LLM.LOCATION}/{server_config.LLM.LOCATION_MODEL}",
        mmproj_path=mmproj_path, host=host, port=port,
        # -np 2(-c 균등 분할)는 공용 빌더에 박혀 있다 — 슬롯당 4096을 확보하려면 곱해 넘긴다
        n_ctx=llm_total_context(4096), n_gpu_layers=int(getattr(server_config.LLM, "GPU_LAYERS", -1)),
        split_mode="layer",
        n_threads=int(server_config.LLM.CPU_THREADS) if str(server_config.LLM.CPU_THREADS).isdigit() else 1,
        cache_type="f16",
        gen_params={"temperature": GEN_TEMPERATURE, "top_k": 40, "top_p": 0.9,
                    "min_p": 0.05, "repetition_penalty": 1.05,
                    "presence_penalty": 0, "frequency_penalty": 0},
        # GPU_SPLIT은 의도적으로 무시 — 임시 소형 구성이라 기본 분할로 충분 (가시성은 백엔드별 env가 제한)
        tensor_split="", lora_filename="", mtp_enabled=False, mtp_path="",
        swa_full=False, api_key=api_key)

    env = dict(os.environ)
    # 임시 구성은 폴백하지 않는다 — 실패하면 사용자에게 바로 알린다 (스펙 §4-5)
    for key in backend_select.VISIBILITY_KEYS:
        env.pop(key, None)
    try:
        env.update(backend_select.visibility_env(decision, str(server_config.LLM.GPU_INDEX), gpus))
    except ValueError as e:
        raise ConceptGenError(ui_text("GPU 지정 실패 — {0}", exc_text(e)))
    for key, value in server_bin.env.items():
        prev = env.get(key, "")
        env[key] = value + (os.pathsep + prev if prev else "")

    logger.info(f"컨셉 생성용 llama-server 임시 기동 [{decision.backend.label}]: {server_bin.exe_path}")
    flags = process_utils.console_child_flags()   # 콘솔 없는 패널(pythonw)이면 창 없이 — 검은 창이 뜨지 않게(묶음 S11 사용자 결정)
    try:
        proc = await asyncio.create_subprocess_exec(
            server_bin.exe_path, *args, cwd=server_bin.bin_dir, env=env,
            stdout=asyncio.subprocess.DEVNULL, stderr=asyncio.subprocess.DEVNULL,
            **({"creationflags": flags} if flags else {}))
    except OSError as e:
        raise ConceptGenError(ui_text("llama-server 기동 실패 — {0}", exc_text(e)))
    # 생성 중 패널이 강제 종료돼도 VRAM을 쥔 임시 서버가 남지 않게 감독자 자식과 같은 잡에 넣는다(조사 A2 #15).
    job_object.assign_child(getattr(proc, "pid", None))
    return proc, decision


async def _wait_ready(proc, label: str = "", auto: bool = False):
    """/health 200까지 폴링. 프로세스가 먼저 죽거나 시간 초과면 실패.

    label은 실행 백엔드 표시(CUDA 13.3 등), auto는 자동 모드 CUDA 여부다 — 임시
    구성은 폴백하지 않으므로(스펙 §4-5) 대신 사용자가 직접 백엔드를 바꿀 수 있게 안내한다.
    """
    url = (f"http://{server_config.PORTS.LLAMA_HOST}:"
           f"{server_config.PORTS.LLAMA_PORT}/health")
    deadline = asyncio.get_running_loop().time() + LOAD_TIMEOUT_S
    while asyncio.get_running_loop().time() < deadline:
        if proc.returncode is not None:
            if auto:
                raise ConceptGenError(ui_text(
                    "llama-server({0})가 로드 중 종료됐습니다 — 모델·VRAM을 확인하세요"
                    " (자동 모드입니다 — LLM 탭에서 실행 백엔드를 Vulkan으로 바꿔 보세요)", label))
            raise ConceptGenError(ui_text("llama-server({0})가 로드 중 종료됐습니다 — 모델·VRAM을 확인하세요", label))
        ok = await asyncio.to_thread(_health_ok, url)
        if ok:
            return
        await asyncio.sleep(1.0)
    raise ConceptGenError(ui_text("모델 로드가 {0}초 안에 끝나지 않았습니다", LOAD_TIMEOUT_S))


def _health_ok(url) -> bool:
    """/health가 200이면 True — 워커 스레드에서 실행되며 연결 실패는 False로 삼킨다."""
    import requests
    try:
        return requests.get(url, timeout=2).status_code == 200
    except requests.RequestException:
        return False


def _request_completion(messages: list, api_key: str, max_tokens: int = GEN_MAX_TOKENS) -> str:
    """1회 chat completion — 워커 스레드에서 실행된다."""
    import requests
    url = (f"http://{server_config.PORTS.LLAMA_HOST}:"
           f"{server_config.PORTS.LLAMA_PORT}/v1/chat/completions")
    payload = {"messages": messages, "stream": False,
               "max_tokens": max_tokens, "temperature": GEN_TEMPERATURE,
               "chat_template_kwargs": {"enable_thinking": False}}
    headers = {"Authorization": f"Bearer {api_key}"} if api_key else {}
    try:
        res = requests.post(url, json=payload, headers=headers, timeout=COMPLETE_TIMEOUT_S)
        res.raise_for_status()
        text = (res.json()["choices"][0]["message"].get("content") or "").strip()
    except (requests.RequestException, KeyError, IndexError, ValueError) as e:
        raise ConceptGenError(ui_text("생성 요청 실패 — {0}", exc_text(e)))
    if not text:
        raise ConceptGenError(ui_text("모델이 빈 응답을 돌려줬습니다 — 다시 시도해 보세요"))
    return text
