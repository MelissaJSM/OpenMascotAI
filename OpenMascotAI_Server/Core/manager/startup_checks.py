# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/startup_checks.py
# 관리 서버 기동 시 1회 수행하는 점검 — 필수 파일 상태와 llama.cpp 새 버전 알림.
# (Ui/system_controller.py의 _log_essential_check / _log_llamacpp_update_check 이관.
#  결과는 logger로만 남고, 로그는 log_bus를 타고 웹 UI 로그창으로 흘러간다.)
# 어떤 실패도 밖으로 전파하지 않는다 — 점검이 기동을 막아서는 안 된다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import platform

import Core.hardware.gpu_info as gpu_info
import Core.runtime.server_config as server_config
from Core.LlamaCpp import backends, binaries, releases
from Core.runtime.essential_check import check_essential_files
from Core.manager.log_bus import SUCCESS_LEVEL
from Core.manager.registry import build_essential_registry
from Core.manager.update.semver import display as _ver

logger = logging.getLogger("system.manager.startup")


def log_essential_check() -> None:
    """필수 파일 상태를 점검해 로그창에 알린다. 실패해도 기동은 계속."""
    try:
        # CUDA 항목의 활성 여부는 GPU 목록(NVIDIA·드라이버)으로 정해진다.
        # 열거가 실패해도 점검 전체를 접지 않고 "NVIDIA 없음"으로 떨어뜨린다.
        try:
            gpus = gpu_info.get_all_vram_info()
        except Exception:
            gpus = []
        results = check_essential_files(build_essential_registry(gpus=gpus))

        checked = [r for r in results if r.status != "skipped"]
        ok_count = sum(1 for r in checked if r.status == "ok")
        problems = [r for r in checked if r.status in ("missing", "damaged")]

        if not problems:
            # SUCCESS 레벨 — 로그창에서 초록 계열로 표시된다
            logger.log(SUCCESS_LEVEL, f"[필수 파일] 점검: {ok_count}/{len(checked)} 정상")
        else:
            logger.warning(
                f"[필수 파일] 점검: {ok_count}/{len(checked)} 정상 — 문제 {len(problems)}건")
            for r in problems:
                if r.status == "missing":
                    extra = f" ({r.detail})" if r.detail else ""
                    logger.warning(
                        f"[필수 파일] {r.label}: 누락{extra} — "
                        f"라이브러리 탭 → 필수 파일에서 다운로드하세요.")
                else:
                    logger.error(
                        f"[필수 파일] {r.label}: 손상 의심 ({r.detail}) — "
                        f"필수 파일 탭에서 다시 다운로드하면 복구됩니다.")

        # 부가 안내: 비활성 항목의 경고(리눅스 ffmpeg 부재), 정상 항목의 잔재 알림
        for r in results:
            if r.status == "skipped" and r.detail:
                logger.warning(f"[필수 파일] {r.label}: {r.detail}")
            elif r.status == "ok" and r.detail:
                logger.info(f"[필수 파일] {r.label}: {r.detail}")

    except Exception:
        logger.exception("[필수 파일] 기동 점검 실패 (기동은 계속합니다)")


def log_llamacpp_update_check() -> None:
    """(워커 스레드) 최신 릴리즈 조회 → 설치본과 비교해 로그로 안내.

    logger 호출은 BusLogHandler가 스레드 안전한 EventBus.publish로 넘기므로
    워커 스레드에서 안전하다. 어떤 실패도 밖으로 전파하지 않는다.
    """
    try:
        latest = releases.fetch_latest_release()
    except Exception as e:
        logger.info(f"[업데이트] llama.cpp 업데이트 확인 실패 — "
                    f"오프라인이면 무시하세요 ({type(e).__name__})")
        return
    try:
        system = platform.system()
        check_system = system if system == "Windows" else "Linux"  # essential_check와 동일 규칙
        base = os.path.join(server_config.LIB_DIR, "LlamaCpp")
        newest = releases.build_number(latest.build)
        targets = [backends.VULKAN] + list(backends.cuda_backends(check_system))
        reported_cuda = False
        for backend in targets:
            if not backend.supported(check_system):
                continue
            if backend.name == "cuda" and reported_cuda:
                continue
            installed = binaries.find_installed(base, check_system, backend)
            if installed is None:
                continue  # 미설치 — 필수 파일 점검이 이미 안내했다
            if backend.name == "cuda":
                reported_cuda = True     # 설치된 가장 높은 CUDA 버전 하나만 보고
            current = releases.build_number(installed.build)
            if current is None or newest is None:
                logger.debug(f"[업데이트] 빌드 번호 비교 불가 "
                             f"({backend.label}: 설치 {installed.build}, 최신 {latest.build})")
                continue
            if newest > current:
                logger.warning(f"[업데이트] llama.cpp ({backend.label}) 새 버전 {latest.build} 출시 "
                               f"(현재 {installed.build}) — 라이브러리 탭 → 필수 파일에서 "
                               f"다운로드하세요")
            else:
                # SUCCESS 레벨 — 로그창에서 초록 계열로 표시된다 (필수 파일 점검 요약과 동일)
                logger.log(SUCCESS_LEVEL,
                           f"[업데이트] llama.cpp ({backend.label}) 최신 버전입니다 ({installed.build})")
    except Exception:
        logger.exception("[업데이트] llama.cpp 업데이트 확인 중 오류")


def log_server_update_check(service) -> None:
    """(워커 스레드) 서버 자체 새 버전 확인 — llama.cpp 확인과 같은 자리·같은 문구 톤. 실패는 INFO.

    service는 UpdateService — check()는 던지지 않고 status.error에 실패를 남기지만,
    여기서도 한 번 더 감싸 점검이 기동을 막지 않게 한다.
    """
    try:
        st = service.check()
    except Exception:
        logger.exception("[업데이트] 서버 업데이트 확인 중 오류")
        return
    if st.get("error"):
        logger.info(f"[업데이트] 서버 업데이트 확인 실패 — 오프라인이면 무시하세요 ({st['error']})")
    elif st.get("available"):
        logger.warning(f"[업데이트] OpenMascotAI 서버 새 버전 {_ver(st['latest'])} 출시 "
                       f"(현재 {_ver(st['current'])}) — 업데이트 탭에서 적용하세요")
    else:
        # SUCCESS 레벨 — 로그창에서 초록 계열로 표시된다 (llama.cpp 점검과 동일)
        logger.log(SUCCESS_LEVEL, f"[업데이트] OpenMascotAI 서버 최신 버전입니다 ({_ver(st['current'])})")
