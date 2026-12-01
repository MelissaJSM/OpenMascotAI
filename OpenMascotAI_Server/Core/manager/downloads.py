# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/downloads.py
# 다운로드 매니저 + 설치 판정 (잡 클래스는 download_jobs.py, HTTP 헬퍼는 download_http.py로 분리).
# 잡은 워커 스레드에서 동기로 돌고, 진행 상황은 이벤트 버스로만 보고한다.
# app.create_app()이 DownloadManager를 하나 만들어 ManagerContext.downloads로 넘기고,
# routes/downloads.py(기동·취소·일괄)와 routes/system.py(/api/state의 설치 빌드·CUDA 행·행별 설치 여부·llama.cpp 새 버전)가 쓴다.
# 사용자 [취소]와 패널 종료 취소를 가른다 — 종료는 받다 만 .part를 남겨 다음에 이어받는다(보고서 D17).
# EN: DownloadManager — builds one job per registry item (essential files, ASR 1.7B, Qwen3.8 27B sizes, LoRA),
#     resolves llama.cpp releases at click time and reports installed builds. Jobs run synchronously
#     on worker threads started by the routes; progress flows only through the EventBus. snapshot(refresh=True)
#     re-reads each idle job's installed/size state for /api/state; cancel_all keeps partial files for resume.
#     It also remembers the latest llama.cpp release found by the startup check (remember_llama_latest) and turns it
#     into /api/state.llama_update — "update available" per chat-engine row (llama_update_payload).
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import platform

import Core.runtime.server_config as server_config
from Core.runtime import essential_check
from Core.runtime.ui_text import ui_fields, ui_str, ui_value
from Core.LlamaCpp import backends, binaries, releases
from Core.manager.download_http import error_code_of
from Core.manager.download_jobs import (  # noqa: F401 — 기존 경로 호환 재export
    ArchiveJob,
    BaseJob,
    CudaReleaseJob,
    HfFilesJob,
    HfRepoJob,
    error_status,
    failure_tech,
)
from Core.manager.registry import (
    build_asr_optional_item,
    build_essential_registry,
    build_lora_items,
    build_qwen38_items,
    pick_lora_file,
)

logger = logging.getLogger("system.manager.downloads")


def _llama_installed_check(save_dir: str, backend):
    """llama.cpp 행의 설치 여부(상태 installed) — 이 백엔드의 완전 해제본(llama-server 실행 파일)이 있는가.

    잡의 already_installed는 클릭 때 확정한 최신 빌드와 비교하므로 네트워크 없이는 못 쓴다 — 표시는 설치본 존재만 본다.
    """
    return lambda: binaries.find_installed_exe(save_dir, platform.system(), backend) is not None


def _archive_installed_check(item):
    """해제형(direct_archive) 항목의 설치 완료 판정을 돌려준다 (없으면 None).

    폴더가 비어 있지 않다는 것만으로는 설치로 보지 않는다 — 해제본에만 있는 표지까지 본다
    (GptSoVits는 GPT_SoVITS/text/, essential_check.gptsovits_installed). Lib/는 git 추적 밖이라
    새 클론에는 폴더 자체가 없고 zip이 코드까지 공급하므로, 파일 몇 개만 남은 폴더(수동 복사 등)를
    설치로 오판하지 않기 위한 판정이다.
    """
    if item.key == "GptSoVits":
        return lambda: essential_check.gptsovits_installed(item.extract_dir)
    if item.key == "Ffmpeg":
        return lambda: essential_check.ffmpeg_installed(item.extract_dir)
    return None


# 받은 llama.cpp 아카이브를 이번 빌드로 확인하지 못해 설치를 미룰 때의 상태 줄(Vulkan·CUDA 공통) — 까닭 원문은 tech로
_DEFERRED_TEXT = ui_str("상태: 받은 파일을 확인하지 못해 설치를 미뤘습니다 — 다시 받아 보세요. 계속되면 '자세히'를 확인하세요")


def _install_deferred(expected, seen, *archives) -> dict:
    """설치를 미룰 때의 보고 필드 — 쉬운 상태 줄 + 까닭 원문(tech, 웹 '▸ 자세히', 스펙 2026-10-13 control-panel-ui §6-2).

    원문은 기대·인식한 빌드와 열리지 않는 아카이브 이름이다 — 값뿐이라 번역하지 않는다(tech_i18n 없음)."""
    unreadable = [os.path.basename(p) for p in archives if not binaries.archive_readable(p)]
    tech = f"expected build {expected!r}, found {seen!r}"
    if unreadable:
        tech += f"; unreadable: {', '.join(unreadable)}"
    # 설치하지 못했으니 실패로 표시한다(done 거둠 + error) — 앞서 보고한 "다운로드 완료!"의 done이 남으면 줄이 완료로 보이고
    # 일괄 받기 요약도 "모두 완료"가 된다(점검 2026-11-17 S-4).
    return {"done": False, "error": "InstallDeferred", "error_code": "verify_failed",
            "status_text": _DEFERRED_TEXT, "status_text_i18n": None, **ui_value("tech", tech)}


def _install_failed(exc: BaseException) -> dict:
    """받은 llama.cpp 아카이브를 풀지 못했을 때의 보고 필드(Vulkan·CUDA 공통) — 실패로 표시한다(점검 2026-11-17 S-4).

    앞서 보고한 "다운로드 완료!"의 done을 거두고 error·error_code를 싣는다 — 안 그러면 줄이 완료로 보이고 일괄 받기 요약도
    "모두 완료"가 된다. 손상된 아카이브(binaries.CorruptArchiveError)는 install_from_archive가 이미 지웠다 — [다시 시도]가
    새로 받는다고 알린다. 그 밖(잠김·공간 부족 등)은 아카이브가 남아 있어 서버를 켤 때 다시 푼다. 사유 원문은 tech로."""
    if isinstance(exc, binaries.CorruptArchiveError):
        return {"done": False, "error": type(exc).__name__, "error_code": "verify_failed",
                **error_status("verify_failed", exc), **failure_tech(exc)}
    return {"done": False, "error": type(exc).__name__, "error_code": error_code_of(exc),
            **ui_fields("status_text", "상태: 압축을 풀지 못했습니다 — 서버를 켤 때 다시 시도합니다"), **failure_tech(exc)}


# ──────────────────────────────────────────────────────────────────────────────
# 잡 보관·기동·취소
# ──────────────────────────────────────────────────────────────────────────────
class DownloadManager:
    """키별 잡 보관·기동·취소. 잡 실행은 호출자(app.py)가 스레드로 돌린다.

    잡 단일 기동은 run()의 락 가드가 보장한다 — 호출자가 같은 키를 두 번 태워도
    두 번째 run()은 조용히 반환하므로 별도 배차 잠금이 필요 없다.
    """

    def __init__(self, bus, save_dir: str, gpus=None):
        """레지스트리 전체를 잡으로 만든다. save_dir: 모델 저장 루트(DOWNLOAD_DIR).
        gpus: 기동 시 1회 열거한 GPU 목록 — CUDA 항목 활성 여부 판정에만 쓰인다."""
        self.bus = bus
        self.save_dir = save_dir
        self.jobs: dict[str, BaseJob] = {}
        # 기동 점검(startup_checks.log_llamacpp_update_check)이 찾은 llama.cpp 최신 릴리스 — 다운로드 탭 '새 버전 있음'(llama_update_payload).
        # (점검을 마쳤는가, 최신 빌드 태그, 그 릴리스에 NVIDIA 줄이 받을 파일이 다 있는가) 한 묶음 — 기동 점검 스레드가 한 번에 대입하고 요청이
        # 한 번에 읽는다(값을 따로 두면 그 사이에서 반쯤 바뀐 것을 읽을 수 있다)
        self._llama: tuple[bool, str | None, bool] = (False, None, False)

        # 필수 항목은 한 번만 만들어 보관한다 — CUDA 항목의 활성 여부가 gpus(기동 시
        # 1회 열거)에 달려 있어, essential_keys()가 다시 조회하면 GPU를 또 열거하거나
        # gpus 없이 판정해 잡 목록과 어긋난다.
        self.essential_items = build_essential_registry(gpus=gpus)
        for item in self.essential_items:
            # 비활성 항목(예: 리눅스의 ffmpeg): 잡은 두되 기동 불가 + 사유 표시
            if not item.enabled:
                job = ArchiveJob(bus, item.key, item.save_dir, item.extract_dir,
                                 url="disabled://")
                job.disabled = True
                job.last.update(ui_fields("status_text", "상태: {0}", item.disabled_reason))
                job.last["disabled"] = True
                self.jobs[item.key] = job
                continue
            if item.kind == "latest_release":
                # cuda_version이 채워진 항목만 CUDA 잡 — 키 문자열이 아니라
                # 레지스트리가 실은 값으로 갈라 새 CUDA 항목이 늘어도 배선이 따라간다.
                self.jobs[item.key] = (self._make_cuda_release_job(item)
                                       if item.cuda_version
                                       else self._make_latest_release_job(item))
            elif item.kind == "direct_archive":
                # 고정 URL 자산은 등록부의 sha256·크기로 받은 파일을 대조한다(보안 S12) — 다르면 풀지 않는다.
                self.jobs[item.key] = ArchiveJob(
                    bus, item.key, item.save_dir, item.extract_dir,
                    url=item.source,
                    already_installed=_archive_installed_check(item),
                    sha256=item.sha256, size=item.size or None)
            elif item.kind == "hf_repo":
                # 저장 경로는 HfRepoJob이 키(Emotion)로
                # server_config 로드 경로 상수를 그대로 사용한다.
                self.jobs[item.key] = HfRepoJob(bus, item.key, item.source, save_dir)
            elif item.kind == "hf_files":
                self.jobs[item.key] = self._make_hf_files_job(item)
            else:
                logger.warning(f"[다운로드] 알 수 없는 kind '{item.kind}' — '{item.key}' 건너뜀")

        # 선택 다운로드(필수 아님): 음성 인식 1.7B — 목소리·듣기 탭 고급 '음성 인식 세부' 카드의 [정확한 모델 받기]가 호출.
        # essential 목록에 없으므로 일괄(/api/downloads/essentials)에서는 제외되고
        # /api/downloads/Asr17/start 단건 기동만 가능하다.
        opt = build_asr_optional_item()
        self.jobs[opt.key] = self._make_hf_files_job(opt)

        # 선택 다운로드: Qwen3.8 27B 여덟 크기(1~16비트) — 다운로드 탭 "Qwen3.8 27B" 하위 탭이 단건 기동. 본체·mmproj·MTP를 리포 하위 폴더에서
        # 골라 모델 폴더(LLM/<키>) 바로 아래에 둔다 — 대화 모델 탭 목록에 그 폴더가 바로 나타난다.
        for item in build_qwen38_items(save_dir):
            self.jobs[item.key] = self._make_hf_files_job(item)

        # 선택 다운로드: 캐릭터 LoRA 8종(캐릭터 × Qwen3.8 27B 크기) — 다운로드 탭 "캐릭터 말투(LoRA)" 하위 탭이 단건 기동.
        # 저장 위치가 모델 폴더(LLM/<크기 키>)라 대화 모델 탭의 캐릭터 말투(LoRA) 드롭다운에 바로 나타난다.
        for item in build_lora_items(save_dir):
            self.jobs[item.key] = self._make_hf_files_job(item)

    def _make_hf_files_job(self, item):
        """지정 파일 목록형(hf_files) 잡 — 리포 전체가 아니라 item.files만 받는다 (Asr·Speaker·LoRA·Qwen3.8).

        설치 판정("item.files 전부 존재")은 HfFilesJob.installed()가 담당한다. LoRA 항목(item.lora_of)은 리포 파일
        이름이 등록 이름과 달라도 받도록, 리포의 *.lora.gguf 중 이 캐릭터의 Qwen용을 골라 등록 이름으로 둔다(pick_lora_file).
        리포 안 경로를 적어 둔 항목(item.remote_files — Qwen3.8의 MTP/·BF16/ 하위 폴더)은 그 경로에서 받아 저장 이름(files)으로 둔다.
        """
        resolver = None
        if item.lora_of:
            character, size_key = item.lora_of
            resolver = lambda names, _local, c=character, s=size_key: pick_lora_file(names, c, s)   # noqa: E731
        elif item.remote_files:
            remote = dict(zip(item.files, item.remote_files))
            resolver = lambda _names, local, m=remote: m.get(local)   # noqa: E731 — 잡이 리포에 그 경로가 있는지 다시 본다(없으면 not_found)
        return HfFilesJob(self.bus, item.key, item.source, item.save_dir, item.files, resolver=resolver)

    def _make_latest_release_job(self, item):
        """클릭 시점에 GitHub 최신 릴리즈를 조회해 받고, 받은 즉시 해제하는 잡 (llama.cpp).

        해제 성공 시 원본 아카이브 삭제·구버전 정리까지 install_from_archive가
        일괄 수행한다. 해제 실패 시 아카이브를 남겨 서버 시작 시 해제 폴백이 재시도한다(손상된 아카이브는
        install_from_archive가 지운다 — [다시 시도]가 새로 받는다). 해제 실패·설치 미룸은 줄을 실패로 보고한다
        (_install_failed·_install_deferred — 점검 2026-11-17 S-4).
        설치된 빌드 표시는 llama_installed_build()가 담당한다 (원본의 그룹박스 title).
        """
        resolved = {}
        holder = {}

        def provider():
            """클릭 시점에 최신 릴리즈를 조회해 Vulkan 아카이브 URL을 돌려주고, 빌드 번호를 resolved에 남긴다."""
            rel = releases.fetch_latest_release()
            resolved["build"] = rel.build
            return rel.url_for(platform.system(), backends.VULKAN)

        def already_installed():
            """확정된 최신 빌드가 이미 해제되어 있으면 재다운로드를 건너뛴다."""
            build = resolved.get("build")
            found = binaries.find_installed(item.save_dir, platform.system(),
                                            backends.VULKAN)
            return bool(build and found is not None
                        and found.build == build and found.exe_path)

        def on_complete(archive_path):
            """다운로드 완료 콜백 — 받은 아카이브를 검증한 뒤 즉시 해제·설치하고 상태 문구를 보고한다."""
            job = holder["job"]
            build = resolved.get("build")
            # 받은 파일이 실제로 그 빌드로 인식되고 열리는 경우에만 설치한다 —
            # 미검증 다운로드(접두어 변경·손상 등)를 근거로 동작하던 설치본을
            # 지우지 않는다 (binaries.py의 "유효 신버전 확보 후 삭제" 불변식).
            found = binaries.find_installed(item.save_dir, platform.system(),
                                            backends.VULKAN)
            if not (build and found is not None and found.build == build
                    and binaries.archive_readable(archive_path)):
                seen = found.build if found else None
                logger.warning(
                    f"[다운로드] 즉시 해제 생략 — 받은 파일이 최신 빌드로 "
                    f"인식되지 않음 (기대 {build!r}, 인식 {seen!r})")
                job.report(**_install_deferred(build, seen, archive_path))
                return

            job.report(**ui_fields("status_text", "상태: 압축 푸는 중..."))
            try:
                binaries.install_from_archive(item.save_dir, archive_path,
                                              platform.system(),
                                              backend=backends.VULKAN)
            except Exception as e:
                # 손상이 아니면 아카이브는 install_from_archive 규약상 남아 있다 — 기동 폴백이 재시도. 사유 원문은 tech('▸ 자세히')로.
                logger.exception("[다운로드] llama.cpp 즉시 해제 실패")
                job.report(**_install_failed(e))
                return
            job.report(**ui_fields("status_text", "상태: 다운로드·설치 완료!"))

        job = ArchiveJob(self.bus, item.key, item.save_dir, item.extract_dir,
                         url="", url_provider=provider, on_complete=on_complete,
                         already_installed=already_installed,
                         installed_text=ui_str("상태: 이미 설치됨 (최신 버전)"),
                         installed_check=_llama_installed_check(item.save_dir, backends.VULKAN))
        holder["job"] = job
        return job

    def _make_cuda_release_job(self, item):
        """CUDA 프리빌드 잡 — 본체 zip과 cudart zip을 받아 한 폴더로 합쳐 설치한다.

        Vulkan(_make_latest_release_job)과 같은 규율(빌드 확정 → 설치 판정 →
        검증 후 즉시 해제)이되, 설치 완료가 본체 + 런타임 DLL 둘 다를 요구하고
        해제 시 두 아카이브를 함께 넘긴다는 점만 다르다.
        받을 소수 버전은 고정하지 않는다 — item.cuda_version은 줄("13")이고, 클릭 때 릴리스 자산에서
        그 줄의 가장 높은 소수 버전(본체·cudart가 모두 있는 것, 2026-10 기준 13.4)을 고른다(계획 S5).
        설치 판정·표시는 줄 전체를 보므로 기존 13.3 설치본도 그대로 인식되고, 13.4 설치가 끝나면 정리된다.
        """
        line = backends.cuda(item.cuda_version)     # 줄 대표 — 설치본 탐색은 소수 버전과 무관하게 이 줄 전체
        resolved = {}
        holder = {}

        def provider():
            """클릭 시점에 최신 릴리즈를 조회해 줄의 가장 높은 소수 버전 본체 URL을 돌려주고, 빌드·백엔드·cudart URL을 resolved에 남긴다."""
            # cudart URL도 여기서 함께 확정한다 — 자산 업로드가 진행 중인 나이틀리처럼
            # cudart가 없는 릴리즈를 본체 250MB를 받은 뒤가 아니라 조회 단계에서
            # 걸러내야 "지금 받을 수 있는 버전을 찾지 못했습니다" 안내로 끝난다(사유 원문은 tech).
            rel = releases.fetch_latest_release()
            backend = line.with_version(rel.cuda_version_for(line.cuda_line))
            resolved["build"], resolved["backend"] = rel.build, backend
            url = rel.url_for(platform.system(), backend)
            resolved["cudart_url"] = rel.cudart_url_for(backend.cuda_version)
            return url

        def cudart_provider():
            """provider()가 확정해 둔 같은 릴리즈의 cudart zip URL을 돌려준다."""
            # provider()가 먼저 불린 뒤에만 호출된다 — 같은 릴리즈의 cudart를 쓴다.
            return resolved["cudart_url"]

        def _is_resolved(found) -> bool:
            """스캔 결과가 이번에 확정한 빌드·소수 버전과 같은가 — 같은 빌드라도 소수 버전이 다르면 다른 설치본이다."""
            backend = resolved.get("backend")
            return bool(resolved.get("build") and backend is not None and found is not None
                        and (found.build, found.cuda_version) == (resolved["build"], backend.cuda_version))

        def already_installed():
            """확정된 최신 빌드·소수 버전의 CUDA 본체가 이미 해제되어 있으면 재다운로드를 건너뛴다."""
            found = binaries.find_installed(item.save_dir, platform.system(), line)
            return _is_resolved(found) and bool(found.exe_path)

        def on_complete(archive_path, cudart_path):
            """두 아카이브(본체·cudart) 다운로드 완료 콜백 — 둘 다 검증되면 한 폴더로 합쳐 설치한다."""
            job = holder["job"]
            backend = resolved.get("backend") or line
            # Vulkan과 같은 가드 — 두 아카이브가 모두 열려야 설치로 넘어간다.
            found = binaries.find_installed(item.save_dir, platform.system(), line)
            if not (_is_resolved(found)
                    and binaries.archive_readable(archive_path)
                    and binaries.archive_readable(cudart_path)):
                seen = f"{found.build} {found.cuda_version}" if found else None
                logger.warning(
                    f"[다운로드] 즉시 해제 생략 — 받은 파일이 최신 {backend.label} 빌드로 "
                    f"인식되지 않음 (기대 {resolved.get('build')!r}, 인식 {seen!r})")
                want = resolved.get("build")
                expected = f"{want} {backend.cuda_version}".strip() if want else None
                job.report(**_install_deferred(expected, seen, archive_path, cudart_path))
                return

            job.report(**ui_fields("status_text", "상태: 압축 푸는 중..."))
            try:
                binaries.install_from_archive(item.save_dir, archive_path,
                                              platform.system(),
                                              backend=backend,
                                              companion_path=cudart_path)
            except Exception as e:
                logger.exception(f"[다운로드] llama.cpp ({backend.label}) 즉시 해제 실패")
                job.report(**_install_failed(e))
                return
            job.report(**ui_fields("status_text", "상태: 다운로드·설치 완료!"))

        job = CudaReleaseJob(self.bus, item.key, item.save_dir,
                             url_provider=provider, cudart_url_provider=cudart_provider,
                             on_complete=on_complete, already_installed=already_installed,
                             installed_check=_llama_installed_check(item.save_dir, line))
        holder["job"] = job
        return job

    def llama_installed_build(self) -> str | None:
        """설치된 Vulkan 빌드 (기존 호환 — 백엔드별 조회는 llama_installed_builds()).

        표시용이므로 완전 해제본만 본다 — 새 아카이브를 받아둔 상태에서도
        실제로 쓸 수 있는 구버전 설치본이 그대로 보고된다.
        """
        found = binaries.find_installed_exe(
            os.path.join(server_config.LIB_DIR, "LlamaCpp"), platform.system(),
            backends.VULKAN)
        return found.build if found is not None else None

    def llama_installed_builds(self) -> dict:
        """{"vulkan": 빌드|None, "cuda": 빌드|None, "cuda_version": "13.3"|""} — 다운로드 탭·상태 표시용.

        CUDA는 높은 줄(13 → 12)부터 훑어 처음 발견한 완전 해제본을 쓰고(12.x·13.x 공존 가능),
        cuda_version은 그 설치본의 실제 소수 버전이다 — 13.3 설치본은 13.4가 나온 뒤에도 "13.3"으로
        보이고, 13.4로 업데이트하면 "13.4"가 된다.
        """
        base = os.path.join(server_config.LIB_DIR, "LlamaCpp")
        system = platform.system()
        out = {"vulkan": self.llama_installed_build(), "cuda": None, "cuda_version": ""}
        for backend in backends.cuda_backends(system):
            found = binaries.find_installed_exe(base, system, backend)
            if found is not None:
                out["cuda"], out["cuda_version"] = found.build, found.cuda_version
                break
        return out

    def cuda_item_payload(self) -> dict:
        """다운로드 탭 CUDA 줄('대화 엔진 (NVIDIA 전용, 선택)')이 쓸 {"enabled", "reason", "version"} — 기동 시 확정한 항목 그대로.

        /api/state의 cuda_availability는 요청마다 다시 열거하므로, 기동 때 열거가
        일시적으로 실패했으면 행의 실제 활성 여부(잡 구성)와 어긋난 제목이 나온다.
        표시는 잡을 만든 근거(essential_items)와 같은 값을 봐야 정합한다 (스펙 2026-09-07 §5-3).
        version은 받을 줄의 표시("13.x") — 제목 "llama.cpp (CUDA 13.x) — 선택 · …"에 들어간다.
        실제 소수 버전은 클릭 때 릴리스 자산이 정하고, 설치 뒤 제목은 llama_installed_builds의 실제 버전을 쓴다.
        """
        item = next((i for i in self.essential_items if i.key == "LlamaCppCuda"), None)
        if item is None:      # 레지스트리에 CUDA 항목이 없는 구성 (방어)
            return {"enabled": False, "reason": "", "version": ""}
        return {"enabled": bool(item.enabled),
                **ui_value("reason", item.disabled_reason),     # 사유 템플릿(reason_i18n) — library.js tMsg
                "version": backends.cuda_line_text(item.cuda_version) if item.cuda_version else ""}

    def remember_llama_latest(self, release: "releases.LatestRelease | None") -> None:
        """기동 점검이 찾은 llama.cpp 최신 릴리스(조회 실패면 None)를 기억한다 — app.py의 기동 점검 스레드가 부른다.

        빌드 태그(예 "b10950")와 함께 그 릴리스에 NVIDIA 줄이 받을 파일(이 PC의 CUDA 줄 본체와 cudart — 다운로드 잡이 클릭 때 고르는 것과 같은
        규칙 cuda_version_for)이 다 있는지를 한 묶음으로 한 번에 대입한다 — NVIDIA 쪽 '새 버전 있음'은 그 파일이 있을 때만 보인다(업로드가
        덜 끝난 나이틀리에서 [업데이트]가 '받을 수 있는 버전을 찾지 못했습니다'로 끝나지 않게)."""
        build = getattr(release, "build", None)
        build = build if isinstance(build, str) and build else None
        self._llama = (True, build, build is not None and self._release_has_cuda(release))

    def _release_has_cuda(self, release) -> bool:
        """릴리스에 NVIDIA 줄이 받을 본체·cudart가 다 있는가 — CUDA 항목이 꺼져 있거나(이 PC에서 받지 않는다) 그 줄의 자산이 없으면 False."""
        item = next((i for i in self.essential_items if i.key == "LlamaCppCuda"), None)
        if item is None or not item.enabled or not item.cuda_version:
            return False
        try:
            release.cuda_version_for(backends.cuda(item.cuda_version).cuda_line)
        except Exception:      # noqa: BLE001 — 그 줄의 자산 없음(RuntimeError)·모양이 다른 값 — 받을 수 없는 것으로 본다
            return False
        return True

    def llama_update_payload(self, builds: dict) -> dict:
        """다운로드 탭 대화 엔진 두 줄의 '새 버전 있음'(스펙 2026-10-13 control-panel-ui §4-3) — {"checked", "latest", "vulkan", "cuda"}.

        checked: 기동 점검이 끝났는가(웹은 아직이면 탭을 열 때 다시 읽는다) — 기동 점검을 끈 실행(create_app(run_startup_checks=False) —
        테스트·설명서 촬영 서버)에서는 내내 False다. vulkan·cuda: 설치된 빌드(builds — llama_installed_builds)가 최신보다 낮은가 — 설치하지
        않았거나 빌드 번호를 읽지 못하면 False, cuda는 그 릴리스에 NVIDIA 줄이 받을 파일이 있을 때만. 설치본을 요청 때 다시 보므로 [업데이트]로
        새로 받으면 꺼진다. 기억(self._llama)은 한 번만 읽는다 — 기동 점검 스레드가 그 사이에 바꿔도 한 묶음의 값으로 답한다.
        """
        checked, latest, cuda_files = self._llama
        newest = releases.build_number(latest) if latest else None

        def older(build) -> bool:
            """설치 빌드가 최신보다 낮은가 — 둘 다 번호를 읽을 수 있을 때만."""
            current = releases.build_number(build) if isinstance(build, str) and build else None
            return newest is not None and current is not None and newest > current

        return {"checked": checked, "latest": latest,
                "vulkan": older((builds or {}).get("vulkan")), "cuda": cuda_files and older((builds or {}).get("cuda"))}

    def get(self, key: str) -> BaseJob | None:
        """키에 해당하는 잡(없으면 None) — 라우트가 기동 전 존재 확인과 run() 호출에 쓴다."""
        return self.jobs.get(key)

    def cancel(self, key: str) -> None:
        """사용자 [취소] — 실행 중인 잡 하나에 취소를 요청한다(받던 .part는 잡이 지운다, 보고서 D2).

        없거나 쉬는 잡, 지금 취소를 받지 않는 잡(준비가 끝난 서버 업데이트 — cancellable)은 아무 일도 하지 않는다.
        """
        job = self.jobs.get(key)
        if job and job.running and job.cancellable():
            job.report(**ui_fields("status_text", "상태: 취소 중..."))
            job.cancel()

    def cancel_all(self) -> None:
        """실행 중인 모든 다운로드에 취소를 요청한다 (앱 종료 시 잔여 정리용).

        패널 종료로 끊는 것이라 받다 만 .part는 남긴다 — 다음에 다시 받을 때 이어받는다(보고서 D17).
        동기 다운로드 루프는 다음 청크에서 InterruptedError로 풀려나고,
        네트워크 대기 중이면 타임아웃(REQUEST_TIMEOUT) 후 정리된다.
        """
        for key, job in self.jobs.items():
            if job.running:
                logger.info(f"[다운로드] 종료 — '{key}' 취소 요청")
                job.cancel(keep_partial=True)

    def essential_keys(self) -> list[str]:
        """일괄 다운로드(/api/downloads/essentials)가 순서대로 태울 활성 필수 항목 키 목록."""
        # 생성 시 확정한 목록을 쓴다 — 재조회하면 GPU 정보 없이 CUDA 항목을
        # 비활성으로 판정해 실제 잡 구성과 어긋난다.
        return [i.key for i in self.essential_items if i.enabled]

    def snapshot(self, refresh: bool = False) -> dict:
        """키별 마지막 보고 상태(job.last)의 복사본 — 웹 UI 최초 접속·/api/state가 현재 진행 상황을 그릴 재료.

        refresh=True면 쉬는 잡의 설치 여부·용량(installed·size_bytes)을 파일 시스템으로 다시 본다(웹 U5) —
        디스크를 만지므로 스레드에서 부른다(/api/state가 asyncio.to_thread로).
        """
        if refresh:
            for job in self.jobs.values():
                job.refresh_install_state()
        return {key: dict(job.last) for key, job in self.jobs.items()}
