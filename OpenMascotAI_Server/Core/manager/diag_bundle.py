# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/diag_bundle.py
# 진단 묶음(보고서 F12) — 문제를 알릴 때 붙이는 zip을 메모리에서 만든다(디스크에 파일을 남기지 않는다).
# 들어가는 것: README.txt(무엇이 들어 있고 무엇이 빠졌는지, 한국어·영어 — 관리 패널의 미리보기 창에 그대로 보이므로 기본 화면 용어 사전의
# 말로: 접속 코드·데이터·대화 엔진·대화 모델·목소리·그래픽카드. 파일 이름은 그대로 — 계획 6 마무리), system.json(버전·OS·CPU·패널 언어·
# 서버/서비스 상태·LLM 백엔드와 설정값·llama.cpp 실제 설치 빌드(S5)·GPU 목록·DB 상태·포트 충돌·업데이트 상태·진단 로그 파일·자동 백업),
# settings.json(설정 전부 — 키 이름은 그대로, 이름·생년월일·컨셉·참조 음성 대사 같은 개인 값은 <설정됨>, API 키·접속 코드(접속 토큰)는
# 설정 여부만), essential_files.json(필수 파일 점검 결과), diagnosis.txt(최근 [진단] 줄), panel_log_tail.txt(관리 패널 로그의
# system 채널 끝 300줄 — llm 채널은 대화라 싣지 않는다), server_log_tail.txt(진단 로그 파일을 켜 두었을 때만 그 끝 300줄).
# 모든 글은 redact로 대화 문장·비밀값·사용자 폴더 이름을 가린다 — JSON 파일은 쓰기 전에 값마다 사용자 폴더 이름부터(예외 원문의
# repr 경로가 json.dumps로 역슬래시 네 개가 되기 전에). GPU의 고유 식별자(UUID·LUID)는 싣지 않는다.
# 부르는 곳: Core/manager/routes/diagnostics.py — 이벤트 루프에서 재료(BundleInputs)를 떠서 build_files를 스레드에서 부른다.
# EN: Builds the support diagnostics bundle in memory — version/OS/GPU/llama.cpp builds and backend, masked settings,
#     essential-file check, recent [진단] lines and the last 300 system log lines (plus the optional diagnostic log
#     file), all passed through redact (conversation text, secrets, user-folder names). Used by routes/diagnostics.py.
# ──────────────────────────────────────────────────────────────────────────────
import datetime as dt
import io
import json
import logging
import os
import platform
import zipfile
from dataclasses import dataclass, field

import Core.runtime.server_config as server_config
from Core.__version__ import __version__
from Core.llm.providers import presets
from Core.manager import config_service, db_service, diag_log, redact
from Core.runtime import process_utils, secrets, ui_prefs
from Core.runtime.essential_check import check_essential_files

logger = logging.getLogger("system.manager.diag_bundle")

LOG_TAIL_LINES = 300                    # 로그 끝 줄 수(관리 패널 로그·진단 로그 파일 각각)
DIAG_KEEP = 30                           # diagnosis.txt에 싣는 최근 [진단] 줄 수(출처마다)
DIAG_MARK = "[진단]"                     # loc-ignore — 서버 로그의 진단 줄 표식(failure_diagnosis·supervisor가 붙인다)
_FILE_TAIL_MAX_BYTES = 2 * 1024 * 1024   # 진단 로그 파일 끝에서 읽는 최대 바이트(파일 하나 1MB×회전이라 넉넉하다)
_REDACT_CONTEXT = 50                     # 끝 줄을 자르기 전에 앞 줄을 이만큼 더 넣어 가린다(여러 줄 출력의 이어지는 줄 판정)

# 설정 중 개인 값 — 값은 싣지 않고 "있음"(<설정됨>)만. 컨셉 생성 재료·참조 음성 대사는 settings_payload가 칸마다 같은 규칙으로.
PERSONAL_KEYS = frozenset({"USER_NAME", "USER_GENDER", "USER_BIRTH", "CHARACTER_NAME", "CHARACTER_CONCEPT"})
_GPU_FIELDS = ("gpu_id", "gpu_name", "gpu_total", "gpu_used", "gpu_load", "gpu_vendor_id", "gpu_device_id",
               "gpu_driver_raw", "integrated")     # gpu_uuid·gpu_luid(장치 고유 식별자)는 뺀다
_UPDATE_FIELDS = ("current", "latest", "available", "checked_at", "phase", "error_code")

README_TEXT = "\n".join((
    "OpenMascotAI diagnostics bundle",
    "",
    "[한국어]",                                                                           # loc-ignore — 진단 묶음 안내 파일
    "문제를 알릴 때 붙이는 자료입니다. 보내기 전에 파일을 열어 확인하세요.",                   # loc-ignore — 진단 묶음 안내 파일
    "들어 있는 것:",                                                                       # loc-ignore — 진단 묶음 안내 파일
    "- system.json: 버전, OS, 그래픽카드, 대화 엔진 종류와 설치된 빌드, 서비스 상태, 데이터 상태, 포트 충돌",   # loc-ignore — 진단 묶음 안내 파일
    "- settings.json: 설정 전부. 키 이름은 그대로 두고 이름·생년월일·컨셉·참조 음성 대사 같은 개인 값은 <설정됨>, "   # loc-ignore — 진단 묶음 안내 파일
    "API 키·접속 코드는 설정 여부만 적었습니다",                                             # loc-ignore — 진단 묶음 안내 파일
    "- essential_files.json: 필수 파일 점검 결과",                                          # loc-ignore — 진단 묶음 안내 파일
    "- diagnosis.txt: 최근 [진단] 줄",                                                      # loc-ignore — 진단 묶음 안내 파일
    "- panel_log_tail.txt: 관리 패널 System 로그 끝 300줄",                                  # loc-ignore — 진단 묶음 안내 파일
    "- server_log_tail.txt: 진단 로그 파일을 켜 두었을 때만, 그 끝 300줄",                     # loc-ignore — 진단 묶음 안내 파일
    "들어 있지 않은 것: API 키·접속 코드 값, 대화 기록과 기억, 대화 모델 로그, 참조 음성 파일, 데이터 파일",   # loc-ignore — 진단 묶음 안내 파일
    "로그 속 대화 문장은 <대화 가림>, 비밀값처럼 보이는 글은 <비밀값>, 경로 속 사용자 폴더 이름은 <사용자>로 가렸습니다.",   # loc-ignore — 진단 묶음 안내 파일
    "목소리 엔진의 기록은 기동·장치 안내 같은 정해 둔 줄만 남기고 모두 가렸습니다.",   # loc-ignore — 진단 묶음 안내 파일
    "관리 패널에서 미리보기를 본 뒤 바로 저장하세요. 그 사이 새 로그 줄이 더 들어갈 수 있고, 같은 규칙으로 가려집니다.",   # loc-ignore — 진단 묶음 안내 파일
    "",
    "[English]",
    "Attach this when you report a problem. Please open the files and check them before sending.",
    "Included:",
    "- system.json: version, OS, graphics cards, chat engine type and installed builds, service status, data status,",
    "  port conflicts",
    "- settings.json: every setting. Key names are kept; personal values (names, birth date, concept, reference-audio",
    "  lines) are shown as <설정됨> (set), and API keys / the access code only as set or not set",   # loc-ignore — 안내 파일(자리 글자 인용)
    "- essential_files.json: required-file check results",
    "- diagnosis.txt: recent [진단] (diagnosis) lines",                                    # loc-ignore — 안내 파일(로그 표식 인용)
    "- panel_log_tail.txt: the last 300 lines of the control panel's System log",
    "- server_log_tail.txt: the last 300 lines of the diagnostic log file, only when that file is turned on",
    "Not included: the values of API keys and the access code, chat history and memories, the chat model log,",
    "reference-audio files, the data file.",
    "Conversation text in the logs is replaced with <대화 가림>, secret-looking text with <비밀값>, and user-folder names",   # loc-ignore — 안내 파일(자리 글자 인용)
    "in paths with <사용자>.",                                                              # loc-ignore — 안내 파일(자리 글자 인용)
    "Lines from the voice engine are all masked except fixed ones such as startup and device messages.",
    "Save right after viewing the preview in the control panel. New log lines may be added in between; they are masked",
    "by the same rules.",
    "",
))


@dataclass
class BundleInputs:
    """이벤트 루프에서 떠 둔 재료 — 감독자 상태·GPU 스냅샷·로그 재생 버퍼처럼 루프가 가진 것. 디스크·DB·비밀값 파일은
    build_files가 워커 스레드에서 읽는다."""
    now: dt.datetime
    status: dict                                  # supervisor.snapshot()
    gpus: list                                    # ctx.latest_gpus() — 다시 열거하지 않는다(gpu_info 단일 스레드 계약)
    gpu_error: str = ""
    log_events: list = field(default_factory=list)          # bus.replay_snapshot()
    runtime_secrets: list = field(default_factory=list)     # supervisor.child_secret_values()
    update: dict = field(default_factory=dict)              # update_service.snapshot()
    downloads: object = None                      # DownloadManager — llama_installed_builds()·essential_items


def known_secrets(runtime=()) -> list:
    """로그에서 글자 그대로 찾아 가릴 비밀값 — 저장된 API 키(프리셋마다)·접속 토큰·이번 기동의 보조 서버 키."""
    values = [secrets.get_api_key(preset) for preset in sorted({presets.key_preset_for(p) for p in presets.ORDER})]
    values.append(secrets.get_access_token())
    values.extend(runtime or ())
    return [v for v in values if v]


def _flag(value) -> str:
    """개인 값 → 있으면 <설정됨>, 비었으면 ""."""
    return redact.SET_PLACEHOLDER if str(value or "").strip() else ""


def _clean(value: str, known=()) -> str:
    """글 값의 비밀값·사용자 폴더 이름을 가린다."""
    return redact.mask_user_paths(redact.mask_secrets(value, known))


def settings_payload(snapshot: dict, known=()) -> dict:
    """설정 스냅샷 → settings.json 내용 {"settings", "secrets", "allow_remote"}. 키 이름은 전부 남긴다.

    개인 값(PERSONAL_KEYS)·컨셉 생성 재료 칸·참조 음성 대사는 <설정됨>/"", 참조 음성 경로와 그 밖의 글 값은 사용자 폴더
    이름·비밀값만 가린다. secrets는 키 위치(프리셋)마다·접속 토큰의 설정 여부(<설정됨>/<없음>)만."""
    cfg = {}
    for key, value in snapshot.items():
        if key in PERSONAL_KEYS:
            cfg[key] = _flag(value)
        elif key == "CHARACTER_PROFILE":
            cfg[key] = {name: _flag(v) for name, v in (value or {}).items()}
        elif key == "TTS_REF_AUDIO_OVERRIDES":
            cfg[key] = {emotion: {"path": _clean(str(item.get("path") or ""), known), "text": _flag(item.get("text")),
                                  "lang": str(item.get("lang") or "")}
                        for emotion, item in (value or {}).items() if isinstance(item, dict)}
        elif isinstance(value, str):
            cfg[key] = _clean(value, known)
        else:
            cfg[key] = value
    presence = {f"API_KEY({preset})": redact.SET_PLACEHOLDER if secrets.has_api_key(preset) else redact.UNSET_PLACEHOLDER
                for preset in sorted({presets.key_preset_for(p) for p in presets.ORDER})}
    presence["SERVER_ACCESS_TOKEN"] = (redact.SET_PLACEHOLDER if secrets.access_token_status()[0]
                                       else redact.UNSET_PLACEHOLDER)
    return {"settings": cfg, "secrets": presence, "allow_remote": config_service.allows_remote(snapshot)}


def _gpu_rows(gpus) -> list:
    """GPU 목록 → 싣는 칸만(이름·용량·사용량·부하·제조사/장치 번호·드라이버·내장 여부)."""
    return [{name: gpu.get(name) for name in _GPU_FIELDS if name in gpu} for gpu in (gpus or []) if isinstance(gpu, dict)]


def _diagnosis_payload(diagnosis) -> dict | None:
    """감독자 상태의 진단(supervisor.snapshot()["diagnosis"]) → 글자 값만 — code·summary·advice·detail·evidence·action.
    번역 템플릿(*_i18n — 인자에 원문이 그대로 실린다)과 보고 번호(seq)는 싣지 않는다. action은 바로 가기(탭 id·설정 키·
    설명서 경로)라 사용자 글이 없다. 글 속 사용자 폴더 이름(예외 원문의 repr 경로 포함)은 _dump가 JSON으로 쓰기 전에 가린다."""
    if not isinstance(diagnosis, dict):
        return None
    action = diagnosis.get("action")
    texts = {name: str(diagnosis.get(name) or "") for name in ("summary", "advice", "detail")}
    return {"code": str(diagnosis.get("code") or ""), **texts,
            "evidence": [str(line) for line in diagnosis.get("evidence") or []],
            "action": dict(action) if isinstance(action, dict) else None}


def _status_payload(status: dict) -> dict:
    """감독자 상태 → 글자 값만(번역 템플릿 칸은 뺀다). 진단(diagnosis)은 _diagnosis_payload — 글자 값만."""
    status = status or {}
    out = {k: (_diagnosis_payload(v) if k == "diagnosis" else v) for k, v in status.items() if k != "llm_backend"}
    backend = status.get("llm_backend") or {}
    out["llm_backend"] = {"active": backend.get("active"), "label": str(backend.get("label") or ""),
                          "reason": str(backend.get("reason") or "")}
    return out


def system_payload(inputs: BundleInputs) -> dict:
    """system.json 내용 — 버전·OS·서비스 상태·백엔드·설치 빌드·GPU·DB·포트 충돌·업데이트·로그/백업 설정(디스크를 본다)."""
    builds = inputs.downloads.llama_installed_builds() if inputs.downloads is not None else {}
    problem = db_service.db_problem()
    return {
        "created_at": inputs.now.strftime("%Y-%m-%d %H:%M:%S"),
        "app_version": __version__,
        "os": {"system": platform.system(), "release": platform.release(), "version": platform.version(),
               "machine": platform.machine(), "platform": platform.platform()},
        "python": platform.python_version(),
        "cpu_count": os.cpu_count(),
        "panel_language": ui_prefs.effective_language(),
        "server_status": _status_payload(inputs.status),
        "llm_backend_setting": {"provider_mode": server_config.LLM.PROVIDER_MODE, "backend": server_config.LLM.BACKEND,
                                "split_mode": server_config.LLM.SPLIT_MODE},
        "llama_cpp": {"vulkan": builds.get("vulkan"), "cuda": builds.get("cuda"),
                      "cuda_version": builds.get("cuda_version", "")},
        "gpus": _gpu_rows(inputs.gpus),
        "gpu_error": str(inputs.gpu_error or ""),
        "db_problem": None if problem is None else f"{problem.message} — {problem.tech}",
        "port_conflicts": [{"port": port, "holders": [{"name": h.name, "pid": h.pid} for h in holders]}
                           for port, holders in sorted(process_utils.port_conflicts().items())],
        "update": {name: (inputs.update or {}).get(name) for name in _UPDATE_FIELDS},
        "diag_log_file": {"enabled": ui_prefs.diag_log_enabled(), "active": diag_log.current_handler() is not None},
        "auto_backup": ui_prefs.auto_backup_settings(),
    }


def essential_payload(items) -> list:
    """필수 파일 점검 결과(키 파일 존재만 보는 수십 ms 점검) — [{"key", "label", "status", "detail"}]."""
    return [{"key": r.key, "label": r.label, "status": r.status, "detail": str(r.detail or "")}
            for r in check_essential_files(items or [])]


def _panel_lines(events) -> list:
    """로그 재생 이벤트 → system 채널 메시지들(llm 채널은 대화라 뺀다)."""
    out = []
    for ev in events or []:
        payload = ev.get("payload") or {}
        if ev.get("type") == "log" and payload.get("channel") == "system" and isinstance(payload.get("message"), str):
            out.append(payload["message"])
    return out


def _file_tail(path: str, count: int) -> list:
    """텍스트 파일의 끝 count줄(끝 2MB만 읽는다). 없거나 읽을 수 없으면 []."""
    try:
        size = os.path.getsize(path)
        with open(path, "rb") as f:
            if size > _FILE_TAIL_MAX_BYTES:
                f.seek(size - _FILE_TAIL_MAX_BYTES)
            data = f.read()
    except OSError:
        return []
    lines = data.decode("utf-8", "replace").splitlines()
    if size > _FILE_TAIL_MAX_BYTES and lines:
        lines = lines[1:]               # 중간에서 잘린 첫 줄
    return lines[-count:]


def _tail(lines: list, known) -> list:
    """가린 뒤 끝 LOG_TAIL_LINES줄 — 앞 줄을 조금 더 넣어 가려 여러 줄 출력의 이어지는 줄 판정이 끊기지 않게 한다."""
    return redact.redact_log_lines(lines[-(LOG_TAIL_LINES + _REDACT_CONTEXT):], known)[-LOG_TAIL_LINES:]


def _diagnosis(lines: list) -> list:
    """가린 줄 중 [진단] 줄의 마지막 DIAG_KEEP개."""
    return [line for line in lines if DIAG_MARK in line][-DIAG_KEEP:]


def _mask_paths_deep(data):
    """JSON으로 쓸 값 → 모든 글(dict의 키·값, list·tuple의 원소)의 사용자 폴더 이름을 가린 사본. 글이 아닌 값은 그대로.

    json.dumps '전에' 가려야 한다 — 파이썬 예외 원문(DB 열기 실패 db_problem·백엔드 결정 이유·진단 근거 등)은 경로를 repr로
    (구분자마다 역슬래시 두 개) 싣는데, json.dumps가 그것을 네 개로 바꾸면 마지막 가림(build_files의 _clean)의 규칙에 맞지
    않아 이름이 샌다. 칸마다 따로 막지 않고 JSON 파일 전부에 건다."""
    if isinstance(data, str):
        return redact.mask_user_paths(data)
    if isinstance(data, dict):
        return {(redact.mask_user_paths(k) if isinstance(k, str) else k): _mask_paths_deep(v) for k, v in data.items()}
    if isinstance(data, (list, tuple)):
        return [_mask_paths_deep(v) for v in data]
    return data


def _dump(data) -> str:
    """JSON 파일 글(사람이 읽기 좋게 들여쓴 UTF-8) — 쓰기 전에 모든 글의 사용자 폴더 이름을 가린다(_mask_paths_deep)."""
    return json.dumps(_mask_paths_deep(data), ensure_ascii=False, indent=2) + "\n"


def _section(build, *args):
    """묶음 한 부분을 만든다 — 실패하면 그 자리에 {"error": "예외 이름: 메시지"}를 둔다. 진단 묶음은 고장 났을 때 쓰는
    것이라 한 부분(디스크 검사·DB 상태 등)이 터져도 나머지는 담아야 한다. 사유 글도 마지막에 함께 가린다."""
    try:
        return build(*args)
    except Exception as e:      # noqa: BLE001 — 어떤 실패도 묶음 전체를 막지 않는다
        logger.warning(f"[진단 묶음] {getattr(build, '__name__', 'section')} 실패 — 사유만 담습니다: {e}")   # loc-ignore — 로그
        return {"error": f"{type(e).__name__}: {e}"}


def build_files(inputs: BundleInputs) -> dict:
    """묶음에 넣을 파일 {이름: 글} — 순서가 zip 안의 순서다. 블로킹(디스크·DB·비밀값 복호화) — 워커 스레드에서 부른다.
    부분마다 실패를 따로 담고(_section), JSON 파일은 쓰기 전에 모든 글의 사용자 폴더 이름을 가리며(_dump), 마지막에 모든 글을
    한 번 더 가린다(비밀값·사용자 폴더 이름 — 두 번 가려도 같다)."""
    known = _section(known_secrets, inputs.runtime_secrets)
    known = known if isinstance(known, list) else []
    panel = redact.redact_log_lines(_panel_lines(inputs.log_events), known)
    files = {
        "README.txt": README_TEXT,
        "system.json": _dump(_section(system_payload, inputs)),
        "settings.json": _dump(_section(settings_payload, server_config.snapshot(), known)),
        "essential_files.json": _dump(_section(essential_payload, getattr(inputs.downloads, "essential_items", None))),
    }
    file_tail = None
    path = diag_log.log_path()
    if ui_prefs.diag_log_enabled() and os.path.isfile(path):
        file_tail = _tail(_file_tail(path, LOG_TAIL_LINES + _REDACT_CONTEXT), known)
    diagnosis = ["== panel log =="] + (_diagnosis(panel) or ["-"])
    if file_tail is not None:
        diagnosis += ["", "== diagnostic log file =="] + (_diagnosis(file_tail) or ["-"])
    files["diagnosis.txt"] = "\n".join(diagnosis) + "\n"
    files["panel_log_tail.txt"] = "\n".join(panel[-LOG_TAIL_LINES:]) + ("\n" if panel else "")
    if file_tail is not None:
        files["server_log_tail.txt"] = "\n".join(file_tail) + ("\n" if file_tail else "")
    return {name: (text if name == "README.txt" else _clean(text, known)) for name, text in files.items()}


def build_zip(files: dict, now: dt.datetime) -> bytes:
    """파일들 → zip 바이트(메모리 — 디스크에 남기지 않는다). 항목 시각은 묶음을 만든 시각."""
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        for name, text in files.items():
            info = zipfile.ZipInfo(name, date_time=now.timetuple()[:6])
            info.compress_type = zipfile.ZIP_DEFLATED
            zf.writestr(info, text.encode("utf-8"))
    return buf.getvalue()


def filename(now: dt.datetime) -> str:
    """내려받을 파일 이름 — openmascotai-diagnostics-YYYYMMDD-HHMMSS.zip(ASCII만)."""
    return f"openmascotai-diagnostics-{now:%Y%m%d-%H%M%S}.zip"
