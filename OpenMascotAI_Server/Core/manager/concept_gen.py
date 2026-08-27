# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/concept_gen.py
# 캐릭터 컨셉 자동 생성 — 서버(Supervisor) 정지 상태에서만 순정(LoRA 없음)
# llama-server를 임시 기동해 컨셉→검색 지시어를 이어서 2회 생성하고 종료한다.
# 진행 상태는 이벤트 버스 type="concept_gen" {stage}로 흐른다. (스펙 §3.4, 2026-08-27)
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import secrets

import Core.runtime.server_config as server_config

logger = logging.getLogger("system.concept_gen")


class ConceptGenError(Exception):
    """생성 불가(모델 미설정·기동 실패·타임아웃) — 사용자에게 그대로 보여줄 메시지."""


class ConceptGenBusy(ConceptGenError):
    """지금은 생성할 수 없음(서버 구동 중 / 이미 생성 중)."""


# 입력 필드 → 한국어 라벨. 순서 = 프롬프트에 나열되는 순서.
# 웹 UI(Ui/web/js/tabs/character.js)의 PROFILE_FIELDS와 키·순서가 1:1이어야 한다.
FIELD_LABELS = (
    ("gender", "성별"), ("birth", "생년월일"), ("traits", "성격·특성"),
    ("speech", "말투"), ("relation", "사용자와의 관계·호칭"), ("job", "직업·배경"),
    ("likes", "좋아하는 것"), ("dislikes", "싫어하는 것"), ("taboo", "금지사항"),
    ("first_person", "1인칭"),
)

_SYSTEM_PROMPT = (
    "당신은 캐릭터 페르소나 작가입니다. 아래 정보로 데스크톱 마스코트 AI의 "
    "시스템 프롬프트(캐릭터 컨셉)를 한국어로 작성하십시오.\n"
    "- 캐릭터 이름과 사용자 이름은 주어진 실명 그대로 쓰고, {characterName} 같은 "
    "변수·플레이스홀더는 절대 쓰지 마십시오.\n"
    "- 캐릭터에게 지시하는 2인칭 서술('당신은 …입니다')로 쓰십시오.\n"
    "- 성격·말투·관계·금지사항이 실제 대화에서 드러나도록 구체적으로 쓰되, 700자 이내로 쓰십시오.\n"
    "- 컨셉 본문만 출력하고 제목·머리말·설명을 붙이지 마십시오."
)

_SEARCH_SYSTEM_PROMPT = (
    "당신은 캐릭터 페르소나 작가입니다. 아래에 주어진 캐릭터 컨셉을 바탕으로, "
    "이 캐릭터가 웹 검색 결과를 대화에 활용할 때 따를 지시문(검색 지시어)을 "
    "한국어로 작성하십시오.\n"
    "- 검색 결과를 캐릭터의 말투·성격을 유지한 채 자연스럽게 요약·전달하고, "
    "출처를 지어내지 말라는 취지를 담으십시오.\n"
    "- 캐릭터 이름은 실명 그대로 쓰고, {characterName} 같은 변수·플레이스홀더는 절대 쓰지 마십시오.\n"
    "- 300자 이내로 쓰고, 지시문 본문만 출력하십시오."
)

GEN_TEMPERATURE = 0.7
GEN_MAX_TOKENS = 1024
SEARCH_MAX_TOKENS = 512
LOAD_TIMEOUT_S = 300      # 모델 로드 대기 상한 (대형 모델 + 첫 압축 해제 여유)
COMPLETE_TIMEOUT_S = 180  # 생성 자체의 상한(컨셉·검색 지시어 각각 개별 적용)

# 대기 경로 금지 불변식: generate()가 locked() 선검사로 즉시 거부하므로 이 락은
# 절대 대기(waiter) 경로에 들어가지 않는다 — 대기 경로는 이벤트 루프에 바인딩되므로
# (asyncio.run을 여러 번 도는 테스트에서 RuntimeError) 선검사를 제거하지 말 것.
_lock = asyncio.Lock()


def is_running() -> bool:
    """생성 진행 중 여부 — /api/server/start 가드가 소비한다."""
    return _lock.locked()


def build_messages(character_name: str, user_name: str, profile: dict) -> list:
    """생성용 채팅 메시지(순수). 빈 필드는 생략한다."""
    lines = [f"캐릭터 이름: {str(character_name or '').strip() or '(미정)'}"]
    user_name = str(user_name or "").strip()
    if user_name:
        lines.append(f"사용자 이름: {user_name}")
    profile = profile if isinstance(profile, dict) else {}
    for key, label in FIELD_LABELS:
        value = str(profile.get(key) or "").strip()
        if value:
            lines.append(f"{label}: {value}")
    return [{"role": "system", "content": _SYSTEM_PROMPT},
            {"role": "user", "content": "\n".join(lines)}]


def build_search_messages(concept: str) -> list:
    """검색 지시어 생성용 메시지(순수) — 방금 생성된 컨셉을 컨텍스트로 준다."""
    return [{"role": "system", "content": _SEARCH_SYSTEM_PROMPT},
            {"role": "user", "content": f"[캐릭터 컨셉]\n{concept}"}]


def _publish(bus, stage: str, detail: str = ""):
    if bus is not None:
        bus.publish("concept_gen", {"stage": stage, "detail": detail})


async def generate(fields: dict, supervisor, bus) -> dict:
    """게이트 검사 후 임시 llama-server로 컨셉·검색 지시어를 이어서 생성.

    {'concept': ..., 'search': ...} 를 돌려준다(스펙 §3.4 — B안: 같은 임시
    기동 안에서 completion 2회)."""
    if any(mp.alive for mp in supervisor.procs.values()):
        raise ConceptGenBusy("서버 구동 중에는 생성할 수 없습니다 — 서버를 정지한 뒤 시도하세요")
    if _lock.locked():
        raise ConceptGenBusy("이미 컨셉 생성이 진행 중입니다")
    async with _lock:
        model_dir = str(server_config.LLM.LOCATION or "").strip()
        model_file = str(server_config.LLM.LOCATION_MODEL or "").strip()
        if not model_dir or not model_file:
            raise ConceptGenError("LLM 모델이 설정되지 않았습니다 — LLM 탭에서 모델을 지정하세요")
        fields = fields if isinstance(fields, dict) else {}
        messages = build_messages(
            fields.get("character_name") or server_config.LLM.LLM_CHARACTER_NAME,
            fields.get("user_name") or server_config.LLM.LLM_USER_NAME,
            fields.get("profile") or server_config.LLM.CHARACTER_PROFILE,
        )
        return await _run_generation(messages, bus)


async def _run_generation(messages: list, bus) -> dict:
    """임시 llama-server 기동 → 준비 대기 → completion 2회(컨셉→검색 지시어) → 무조건 종료.

    "loading" 발행 이후의 모든 이탈은 터미널 스테이지(done/error)를 남긴다 —
    스폰 실패·취소 포함. 버스 구독 UI가 '로드 중'에 영구히 멈추지 않게."""
    proc = None
    api_key = secrets.token_hex(32)
    _publish(bus, "loading", "모델 로드 중")
    try:
        proc = await _spawn_llama(api_key)
        await _wait_ready(proc)
        stage_label = "컨셉"   # 타임아웃 메시지가 어느 단계였는지 밝히기 위한 표지
        _publish(bus, "generating", "컨셉 생성 중")
        text = await asyncio.wait_for(
            asyncio.to_thread(_request_completion, messages, api_key), COMPLETE_TIMEOUT_S)
        stage_label = "검색 지시어"
        _publish(bus, "generating_search", "검색 지시어 생성 중")
        search = await asyncio.wait_for(
            asyncio.to_thread(_request_completion, build_search_messages(text), api_key,
                              SEARCH_MAX_TOKENS), COMPLETE_TIMEOUT_S)
        _publish(bus, "done", "")
        return {"concept": text, "search": search}
    except asyncio.TimeoutError:
        _publish(bus, "error", f"{stage_label} 생성 시간 초과")
        raise ConceptGenError(f"{stage_label} 생성이 {COMPLETE_TIMEOUT_S}초 안에 끝나지 않았습니다")
    except ConceptGenError as e:
        _publish(bus, "error", str(e))
        raise
    except BaseException:
        # 취소(CancelledError) 등 — 정리는 finally가 하고, 스트림만 터미널로 닫는다.
        _publish(bus, "error", "생성이 중단됐습니다")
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
    """LoRA 없는 최소 구성으로 llama-server 서브프로세스를 띄운다."""
    # 무거운 의존은 지연 import — 관리 서버 기동 경로에 얹지 않는다.
    from Core.LlamaCpp.binaries import resolve_server_binary
    from Core.LlamaCpp.server_args import build_server_args, llm_total_context, resolve_model_files
    from Core.runtime.process_utils import force_free_port, is_port_free

    workdir = os.getcwd()
    try:
        server_bin = await asyncio.to_thread(
            resolve_server_binary, os.path.join(workdir, "Lib", "LlamaCpp"))
    except Exception as e:
        raise ConceptGenError(f"llama-server 바이너리 준비 실패 — {e}")

    try:
        # stock_mode=True 강제: 컨셉 생성은 항상 순정(LoRA 제외)으로 (스펙 §2)
        mmproj_path, _lora, _mtp = resolve_model_files(
            server_config.LLM.LOCATION,
            getattr(server_config.LLM, "MMPROJ_PATH", ""), "", True, "")
    except ValueError as e:
        raise ConceptGenError(f"모델 파일 검증 실패 — {e}")

    host = server_config.PORTS.LLAMA_HOST
    port = int(server_config.PORTS.LLAMA_PORT)
    if not is_port_free(host, port) and not force_free_port(port, retries=3):
        raise ConceptGenError(f"LLM 포트 {port}를 확보할 수 없습니다")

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
        # GPU_SPLIT은 의도적으로 무시 — 임시 소형 구성이라 기본 분할로 충분 (가시성은 GGML_VK_VISIBLE_DEVICES가 제한)
        tensor_split="", lora_filename="", mtp_enabled=False, mtp_path="",
        swa_full=False, api_key=api_key)

    env = dict(os.environ)
    if server_config.LLM.GPU_INDEX:
        env["GGML_VK_VISIBLE_DEVICES"] = str(server_config.LLM.GPU_INDEX)
    for key, value in server_bin.env.items():
        prev = env.get(key, "")
        env[key] = value + (os.pathsep + prev if prev else "")

    logger.info(f"컨셉 생성용 llama-server 임시 기동: {server_bin.exe_path}")
    try:
        return await asyncio.create_subprocess_exec(
            server_bin.exe_path, *args, cwd=server_bin.bin_dir, env=env,
            stdout=asyncio.subprocess.DEVNULL, stderr=asyncio.subprocess.DEVNULL)
    except OSError as e:
        raise ConceptGenError(f"llama-server 기동 실패 — {e}")


async def _wait_ready(proc):
    """/health 200까지 폴링. 프로세스가 먼저 죽거나 시간 초과면 실패."""
    url = (f"http://{server_config.PORTS.LLAMA_HOST}:"
           f"{server_config.PORTS.LLAMA_PORT}/health")
    deadline = asyncio.get_running_loop().time() + LOAD_TIMEOUT_S
    while asyncio.get_running_loop().time() < deadline:
        if proc.returncode is not None:
            raise ConceptGenError("llama-server가 로드 중 종료됐습니다 — 모델·VRAM을 확인하세요")
        ok = await asyncio.to_thread(_health_ok, url)
        if ok:
            return
        await asyncio.sleep(1.0)
    raise ConceptGenError(f"모델 로드가 {LOAD_TIMEOUT_S}초 안에 끝나지 않았습니다")


def _health_ok(url) -> bool:
    import requests
    try:
        return requests.get(url, timeout=2).status_code == 200
    except requests.RequestException:
        return False


def _request_completion(messages: list, api_key: str, max_tokens: int = GEN_MAX_TOKENS) -> str:
    """1회 chat completion — 워커 스레드에서 실행된다. (컨셉·검색 지시어 공용, max_tokens만 다름)"""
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
        raise ConceptGenError(f"생성 요청 실패 — {e}")
    if not text:
        raise ConceptGenError("모델이 빈 응답을 돌려줬습니다 — 다시 시도해 보세요")
    return text
