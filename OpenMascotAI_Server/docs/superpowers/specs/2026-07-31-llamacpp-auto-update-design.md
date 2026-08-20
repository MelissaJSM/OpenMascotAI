# llama.cpp 최신 릴리즈 자동 확인·다운로드 설계

날짜: 2026-07-31
상태: 설계 승인됨

## 배경과 목표

llama.cpp는 릴리즈 주기가 매우 빨라 고정 빌드 핀(`BUILD = "b10186"`)이 금세 구식이 된다.
현재는 `Core/LlamaCpp/binaries.py`의 고정 상수 하나에서 다운로드 URL(`Ui/model_registrys.py`),
기동 시 아카이브 해제(`resolve_server_binary`), 필수 파일 점검(`Core/essential_check.py`)이
전부 파생된다.

목표:

1. 프로그램 시작 시 GitHub 최신 릴리즈를 확인해, 설치본보다 새 버전이 있으면 로그로 알린다.
2. 필수 파일 탭의 llama.cpp 다운로드는 항상 최신 릴리즈(Vulkan, Windows/Ubuntu)를 받는다.
3. 런타임은 설치된 빌드를 동적으로 찾아 사용한다(스캔 기반) — 받은 최신 빌드가 실제로 쓰인다.
4. 새 빌드를 받으면 구버전 아카이브·해제 폴더는 자동 삭제한다 (사용자 확정).

## 결정 사항

- 설치 빌드 파악: **폴더 스캔 방식** (버전 매니페스트 파일 없음). 사용자가 수동으로
  아카이브를 넣어도 그대로 동작하며, 상태 파일-실제 파일 불일치가 원천적으로 없다.
- 구버전 정리: 새 빌드 다운로드·검증 완료 후 **자동 삭제**. 보관본 없음.
- 최신 조회: GitHub API `releases/latest` 1회 호출. 자산 URL은 파일명 조립이 아니라
  자산 목록 정규식 매칭으로 얻는다 (llama.cpp가 파일명 접두어를 바꿔도 안전).

## 구성 요소

### 1. `Core/LlamaCpp/releases.py` (신규)

- `LATEST_API_URL = "https://api.github.com/repos/ggml-org/llama.cpp/releases/latest"`
- `fetch_latest_release(timeout=5.0) -> LatestRelease`
  - urllib로 API 호출, JSON 파싱.
  - `tag_name`이 빌드 번호(예: `b10245`).
  - 자산 목록에서 `.*bin-win-vulkan-x64\.zip$` / `.*bin-ubuntu-vulkan-x64\.tar\.gz$`
    패턴으로 `browser_download_url`을 찾는다.
  - 실패(네트워크·파싱·자산 미발견)는 예외로 올린다. 호출자가 실패 허용 처리.
- `LatestRelease(build: str, win_url: str, linux_url: str)` dataclass.
  현재 OS용 URL 선택 헬퍼(`url_for(system)`) 포함.
- 빌드 번호 비교 헬퍼: `build_number("b10245") -> 10245` (형식이 다르면 None →
  비교 불가 시 업데이트 안내를 생략).

### 2. `Core/LlamaCpp/binaries.py` (수정)

- 고정 상수 `BUILD`/`WIN_ARCHIVE`/`LINUX_ARCHIVE`/`WIN_BIN_DIR`/`LINUX_BIN_DIR` 제거.
- `find_installed(base_dir, system) -> InstalledBuild | None`
  - 아카이브 `llama-(b\d+)-bin-win-vulkan-x64.zip` (Windows) /
    `llama-(b\d+)-bin-ubuntu-vulkan-x64.tar.gz` (Linux) 및
    해제 폴더 `bin/win-vulkan-(b\d+)` / `bin/ubuntu-vulkan-(b\d+)` 를 스캔.
  - 가장 높은 빌드 번호를 현재 빌드로 반환 (아카이브·해제 폴더 중 존재하는 쪽 정보 포함).
- `resolve_server_binary(base_dir, system)`
  - `find_installed` 결과의 빌드에 대해: exe 존재 → 그대로 사용,
    아카이브만 존재 → 기존 원자적 해제 로직으로 해제.
  - resolve 성공 시마다 `cleanup_old_builds(base_dir, keep_build)` 호출 (해제 여부와
    무관 — 이전에 잠김으로 건너뛴 잔재도 다음 기동에서 반드시 재시도된다).
  - 아무것도 없으면 지금처럼 FileNotFoundError + 다운로드 안내.
- `cleanup_old_builds(base_dir, keep_build)`
  - keep_build 외의 llama 아카이브와 `bin/` 하위 vulkan 빌드 폴더 삭제.
  - 실행 중 잠김(PermissionError/OSError)은 항목 단위로 건너뛰고 경고 로그.
  - `.part`·`.tmp` 잔재 중 구버전 것도 함께 정리.
- 해제 방식 가정 유지: zip은 평평(flat), tar.gz는 최상위 폴더 스트립. 기존
  `_atomic_extract`/`_extract_zip`/`_extract_tar_stripped`/`_make_executable` 재사용.

### 3. `Core/essential_check.py` (수정)

- `_check_llamacpp`: 고정 이름 대신 `binaries.find_installed` 사용.
  - 설치본 있음 → "ok", detail에 빌드 번호 표시 (예: "b10245").
  - 패턴에 맞는 `.part`만 있음 → "damaged" (기존 동작 유지).
  - 없음 → "missing".

### 4. `Ui/model_registrys.py` (수정)

- `_LLAMA_RELEASE_BASE` 고정 URL 조립 제거.
- LlamaCpp `EssentialItem`은 지연 해석 표시: `kind="latest_release"` (신규 kind).
  `source`는 빈 문자열, save_dir은 기존과 동일 `Lib/LlamaCpp`.

### 5. `Ui/archive_download_task.py` / `Ui/download_controller.py` (수정)

- `ArchiveDownloadTask`가 URL 지연 해석을 지원: 고정 `url` 대신 `url_provider`
  콜러블을 받을 수 있게 한다. `start()` 시점에 호출해 URL 확정.
  - 해석 실패 시 상태 라벨 "최신 버전 확인 실패 — 네트워크를 확인하세요" 표시 후 중단.
  - 다운로드 성공(.part → 최종 rename) 직후 `on_complete` 훅 호출.
- `DownloadController._bind_essential_tasks`: `kind == "latest_release"`이면
  `url_provider=lambda: releases.fetch_latest_release().url_for(system)` 로 태스크 생성,
  `on_complete`에서 `cleanup_old_builds` 호출 + 그룹박스 title을 받은 파일명으로 갱신.
  클릭 시점 조회이므로 앱을 켜둔 채 새 릴리즈가 나와도 항상 최신을 받는다.

### 6. `Ui/system_controller.py` (수정) — 기동 시 업데이트 확인

- `_log_essential_check` 이후 백그라운드 스레드에서 `fetch_latest_release` 호출
  (기동 블로킹 없음). 결과는 Qt 시그널로 메인 스레드에 전달해 로그 출력
  (UI 로그 핸들러를 워커 스레드에서 직접 건드리지 않는다).
- 로그 시나리오:
  - 설치본 == 최신 → info "llama.cpp 최신 버전입니다 (b10245)"
  - 설치본 < 최신 → warning
    "llama.cpp 새 버전 b10250 출시 (현재 b10186) — 라이브러리 탭 → 필수 파일에서 다운로드하세요"
  - 미설치 → 생략 (필수 파일 점검이 이미 누락 안내)
  - 조회 실패 → info 한 줄 ("llama.cpp 업데이트 확인 실패 — 오프라인이면 무시하세요")
  - 빌드 번호 비교 불가(태그 형식 변경 등) → 안내 생략, debug 로그만.

## 오류 처리 원칙

- 네트워크 경로는 전부 실패 허용: 기동·다운로드 UI가 예외로 죽지 않는다.
- GitHub API 무인증 제한(60회/시)은 기동 1회 + 다운로드 클릭 시 1회라 여유가 크다.
- 구버전 삭제 실패(잠김)는 치명 아님 — 다음 기동 해제 시점에 재시도된다.

## 테스트 계획

기존 스타일 유지 (pytest + monkeypatch, 실제 네트워크·실제 아카이브 없음):

- `releases.py`: 정상 JSON 파싱, 자산 미발견, 태그 형식 이상, 타임아웃 예외 전파.
- `binaries.py`: 스캔(아카이브만/해제만/혼재/복수 빌드 중 최고 선택), 해제 후
  구버전 정리, 잠김 항목 건너뜀, 미설치 예외 메시지.
- `essential_check.py`: 동적 판정 (ok+빌드 표시 / part만 / missing).
- `download_controller` / `archive_download_task`: latest_release 바인딩,
  url_provider 실패 시 상태 라벨, 성공 시 on_complete 정리 호출.
- `system_controller`: 기동 로그 4개 시나리오 (최신/구버전/미설치/실패).

## 범위 제외 (YAGNI)

- 자동 다운로드(확인만 하고 받는 건 사용자 클릭) — 요구사항대로 알림까지만.
- 특정 빌드 버전 선택 UI, 롤백 기능 — 보관본을 남기지 않기로 확정했으므로 없음.
- Vulkan 외 백엔드(CUDA 등) 자산 지원.
