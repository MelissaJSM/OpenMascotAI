# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/startup_checks.py
# 관리 서버 기동 시 1회 수행하는 점검 — 필수 파일 상태와 llama.cpp 새 버전 알림.
# (Ui/system_controller.py의 _log_essential_check / _log_llamacpp_update_check 이관.
#  결과는 logger로만 남고, 로그는 log_bus를 타고 웹 UI 로그창으로 흘러간다.)
# 어떤 실패도 밖으로 전파하지 않는다 — 점검이 기동을 막아서는 안 된다.
# 필수 파일 점검은 홈의 '처음 설정'·자동 시작과 같은 기준(readiness.required_essentials)으로 센다 — API 모드는 그 모드에 필요한
# 것만 요약에 넣고, 쓰지 않는 항목이 빠졌으면 경고가 아니라 정보 줄로 남긴다(검토 S10 후속).
# app.create_app()의 startup 훅이 워커 스레드에서 세 함수를 순서대로 부른다(필수 파일 → llama.cpp → 서버 자체).
# llama.cpp 확인은 찾은 최신 릴리스(빌드 태그·자산 URL)를 돌려준다 — app.py가 다운로드 매니저에 기억시켜 다운로드 탭 대화 엔진 줄의
# '새 버전 있음'이 된다(/api/state.llama_update, 스펙 2026-10-13 control-panel-ui §4-3 — NVIDIA 줄은 그 릴리스에 NVIDIA 파일이 있을 때만).
# 로그 줄은 고급('기록·진단' 서버 기록)에 그대로 남는다.
# EN: One-shot startup checks for the management server — essential-file status, newer llama.cpp
#     release, newer server release. Run on a worker thread from app.py's startup hook; results go
#     to the logger only (and thus to the web log panel), and no failure ever propagates. The llama.cpp
#     check also returns the latest release it saw, which feeds the Downloads tab's "update available" state.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import platform

import Core.runtime.server_config as server_config
from Core.LlamaCpp import backends, binaries, releases
from Core.runtime.essential_check import check_essential_files
from Core.manager import readiness
from Core.manager.log_bus import SUCCESS_LEVEL
from Core.manager.registry import build_essential_registry
from Core.manager.update.semver import display as _ver
from Core.manager.update.service import check_failure_text

logger = logging.getLogger("system.manager.startup")


def log_essential_check(gpus=None) -> None:
    """필수 파일 상태를 점검해 로그창에 알린다. 실패해도 기동은 계속.

    gpus는 호출부(app.py)가 이벤트 루프 기동 전에 한 번 열거해 넘긴 GPU 목록이다 —
    gpu_info는 단일 스레드 계약이라 이 워커 스레드에서 다시 열거하지 않는다.
    None이면 빈 목록으로 보고 CUDA 항목은 "NVIDIA GPU 없음"으로 내려간다.
    API 모드면 그 모드에 필요한 항목(readiness.required_essentials)만 요약·경고에 넣고, 나머지는 정보 줄로 알린다.
    로컬 모드도 꺼 둔 기능(목소리·음성 인식)만 쓰는 파일(readiness.unused_essentials)은 요약·경고에서 빼고 정보 줄로 알린다.
    """
    try:
        results = check_essential_files(build_essential_registry(gpus=gpus or []))
        mode = server_config.normalize_provider_mode(server_config.LLM.PROVIDER_MODE)
        needed = readiness.required_essentials(mode)          # 로컬은 None — 필수 파일 전부
        unused = readiness.unused_essentials(mode)            # 로컬에서 꺼 둔 기능(목소리·음성 인식)만 쓰는 파일(점검 S-7)

        def in_use(r) -> bool:
            """지금 설정에 필요한 항목인가 — 로컬은 꺼 둔 기능만 쓰는 것을 뺀 전부, API는 required_essentials에 든 것만."""
            return (needed is None or r.key in needed) and r.key not in unused

        checked = [r for r in results if r.status != "skipped" and in_use(r)]
        ok_count = sum(1 for r in checked if r.status == "ok")
        problems = [r for r in checked if r.status in ("missing", "damaged")]
        basis = "" if needed is None else " (API 모드 기준)"   # loc-ignore — 로그 문구

        if not problems:
            # SUCCESS 레벨 — 로그창에서 초록 계열로 표시된다
            logger.log(SUCCESS_LEVEL, f"[필수 파일] 점검: {ok_count}/{len(checked)} 정상{basis}")
        else:
            logger.warning(
                f"[필수 파일] 점검: {ok_count}/{len(checked)} 정상{basis} — 문제 {len(problems)}건")
            for r in problems:
                if r.status == "missing":
                    extra = f" ({r.detail})" if r.detail else ""
                    logger.warning(
                        f"[필수 파일] {r.label}: 누락{extra} — "
                        f"다운로드 탭 → 필수 파일에서 받으세요.")
                else:
                    logger.error(
                        f"[필수 파일] {r.label}: 손상 의심 ({r.detail}) — "
                        f"다운로드 탭 → 필수 파일에서 다시 받으면 복구됩니다.")

        # 지금 쓰지 않는 항목(API 모드 밖·꺼 둔 기능의 파일)이 빠졌거나 상했으면 — 막는 것이 아니므로 정보 줄로만(그 기능을 켤 때 받으면 된다)
        why = "API 모드에서 지금은 쓰지 않습니다" if needed is not None else "꺼 둔 기능의 파일이라 지금은 쓰지 않습니다"   # loc-ignore — 로그 문구
        for r in results:
            if not in_use(r) and r.status in ("missing", "damaged"):
                state = "누락" if r.status == "missing" else f"손상 의심 ({r.detail})"   # loc-ignore — 로그 문구
                logger.info(f"[필수 파일] {r.label}: {state} — {why}"
                            f"(그 기능을 켤 때 다운로드 탭 → 필수 파일에서 받으세요)")

        # 부가 안내: 비활성 항목의 경고(리눅스 ffmpeg 부재), 정상 항목의 잔재 알림.
        # CUDA는 선택 항목이라 건너뛴 사유(NVIDIA 없음/구 드라이버/미설치)가 정상 상태다 — INFO. API 모드에서 쓰지 않는 항목도 INFO.
        for r in results:
            if r.status == "skipped" and r.detail:
                level = logging.INFO if r.key == "LlamaCppCuda" or not in_use(r) else logging.WARNING
                logger.log(level, f"[필수 파일] {r.label}: {r.detail}")
            elif r.status == "ok" and r.detail:
                logger.info(f"[필수 파일] {r.label}: {r.detail}")

    except Exception:
        logger.exception("[필수 파일] 기동 점검 실패 (기동은 계속합니다)")


def log_llamacpp_update_check() -> "releases.LatestRelease | None":
    """(워커 스레드) 최신 릴리즈 조회 → 설치본과 비교해 로그로 안내하고, 찾은 최신 릴리스(빌드 태그 예 "b10950"·자산 URL)를 돌려준다.

    logger 호출은 BusLogHandler가 스레드 안전한 EventBus.publish로 넘기므로
    워커 스레드에서 안전하다. 어떤 실패도 밖으로 전파하지 않는다 — 조회에 실패하면 None, 설치본 비교가 터져도
    조회한 릴리스는 돌려준다(app.py가 DownloadManager.remember_llama_latest로 넘긴다 — 다운로드 탭 '새 버전 있음',
    NVIDIA 줄은 그 릴리스의 NVIDIA 파일까지 본다).
    """
    try:
        latest = releases.fetch_latest_release()
    except Exception as e:
        logger.info(f"[업데이트] llama.cpp 업데이트 확인 실패 — "
                    f"오프라인이면 무시하세요 ({type(e).__name__})")
        return None
    try:
        system = platform.system()
        check_system = system if system == "Windows" else "Linux"  # essential_check와 동일 규칙
        base = os.path.join(server_config.LIB_DIR, "LlamaCpp")
        newest = releases.build_number(latest.build)
        # cuda_backends는 이 OS가 지원하는 CUDA 줄만 높은 줄 순으로 준다(리눅스는 빈 튜플).
        targets = [backends.VULKAN] + list(backends.cuda_backends(check_system))
        reported_cuda = False
        for backend in targets:
            # 낮은 CUDA 줄이 함께 깔려 있어도 보고하지 않는다 — 기동에 쓰이는 것은
            # 높은 줄 하나뿐이라(backend_select), 안내 줄이 늘면 소음만 된다.
            if backend.name == "cuda" and reported_cuda:
                continue
            # 기동과 같은 판정 — 새 소수 버전 본체만 받고 cudart가 없으면 기동이 쓰는 옛 설치본을 보고한다
            state = binaries.effective_installed(base, check_system, backend)
            installed = state.installed
            if installed is None:
                continue  # 미설치(본체만 받은 상태 포함) — 필수 파일 점검이 이미 안내했다
            if backend.name == "cuda":
                reported_cuda = True
            label = _installed_label(backend, installed)
            note = f" · {state.pending_note}" if state.pending_note else ""
            current = releases.build_number(installed.build)
            if current is None or newest is None:
                logger.debug(f"[업데이트] 빌드 번호 비교 불가 "
                             f"({label}: 설치 {installed.build}, 최신 {latest.build})")
                continue
            if newest > current:
                logger.warning(f"[업데이트] llama.cpp ({label}) 새 버전 {latest.build} 출시 "
                               f"(현재 {installed.build}) — 다운로드 탭 → 필수 파일에서 "
                               f"받으세요{note}")
            else:
                # SUCCESS 레벨 — 로그창에서 초록 계열로 표시된다 (필수 파일 점검 요약과 동일)
                logger.log(SUCCESS_LEVEL,
                           f"[업데이트] llama.cpp ({label}) 최신 버전입니다 ({installed.build}){note}")
    except Exception:
        logger.exception("[업데이트] llama.cpp 업데이트 확인 중 오류")
    return latest


def _installed_label(backend, installed) -> str:
    """로그에 쓸 백엔드 이름 — CUDA는 찾은 설치본의 실제 소수 버전("CUDA 13.3"), 소수 버전을 모르면 줄("CUDA 13.x")."""
    version = getattr(installed, "cuda_version", "")
    return backend.with_version(version).label if version else backend.label


def log_server_update_check(service) -> None:
    """(워커 스레드) 서버 자체 새 버전 확인 — llama.cpp 확인과 같은 자리·같은 문구 톤. 실패는 INFO.

    service는 UpdateService — check()는 던지지 않고 status.error에 실패를 남기지만,
    여기서도 한 번 더 감싸 점검이 기동을 막지 않게 한다. 실패 문장은 예외 원문("HTTP Error 404") 대신 오류 코드별
    사람 말(check_failure_text — [최신 버전 확인] 라우트와 같은 문장, 웹 W2)이다.
    """
    try:
        st = service.check()
    except Exception:
        logger.exception("[업데이트] 서버 업데이트 확인 중 오류")
        return
    if st.get("error"):
        logger.info(f"[업데이트] 서버 업데이트 확인 실패 — {check_failure_text(st)}")
    elif st.get("available"):
        logger.warning(f"[업데이트] OpenMascotAI 서버 새 버전 {_ver(st['latest'])} 출시 "
                       f"(현재 {_ver(st['current'])}) — 업데이트 탭에서 적용하세요")
    else:
        # SUCCESS 레벨 — 로그창에서 초록 계열로 표시된다 (llama.cpp 점검과 동일)
        logger.log(SUCCESS_LEVEL, f"[업데이트] OpenMascotAI 서버 최신 버전입니다 ({_ver(st['current'])})")
