# llama.cpp 다운로드 직후 즉시 해제 설계

날짜: 2026-07-31
상태: 설계 승인됨
선행: `2026-07-31-llamacpp-auto-update-design.md` (자동 업데이트 — 구현 완료)

## 배경과 목표

자동 업데이트 작업으로 다운로드 완료 시점에 이미 빌드 인식(`find_installed`)과
판독 검사(`archive_readable`)를 수행한다. 해제를 서버 시작까지 미룰 이유가
없어졌다 — 받은 자리에서 바로 해제한다.

1. 다운로드 성공·검증 직후 즉시 해제한다.
2. 해제 성공 시 원본 아카이브를 삭제한다 (사용자 확정 — 빌드당 수백 MB 절약).
3. 서버 첫 시작이 빨라진다 (기동 시 해제 없음).
4. 수동으로 아카이브만 넣는 경로는 계속 지원한다 — 기동 시 해제 폴백 유지.

## 설계 (A안: 해제 로직 공용화)

### 1. `Core/LlamaCpp/binaries.py` — `install_from_archive` 신설

```
install_from_archive(base_dir, archive_path, system) -> ServerBinary
```

- 아카이브 파일명에서 빌드 파싱 (`_ARCHIVE_RES[system]` 매칭 실패 시 RuntimeError).
- 기존 헬퍼로 원자적 해제: `_atomic_extract` + `_extract_zip`(Windows) /
  `_extract_tar_stripped`+`_make_executable`(Linux). 손상 아카이브 재포장
  (BadZipFile/TarError/EOFError/BadGzipFile/zlib.error → 재다운로드 안내
  RuntimeError)도 이 함수로 이동.
- 해제 후 exe 존재 검증 — 없으면 RuntimeError ("llama-server가 없습니다"),
  이 경우 아카이브는 남긴다 (기존 불변식: 유효 신버전 확보 전 삭제 금지).
- 검증 통과 시 **아카이브 삭제** (삭제 실패는 경고 로그만 — cleanup이 다음에 재시도).
- `cleanup_old_builds(base_dir, build)` 호출.
- `ServerBinary(exe_path, bin_dir, env)` 반환 (Linux는 LD_LIBRARY_PATH 포함).

`resolve_server_binary`의 해제 블록은 `install_from_archive` 호출로 대체:
exe가 이미 있으면 기존처럼 즉시 반환(+cleanup), 없고 아카이브가 있으면
install_from_archive가 해제·정리까지 수행한다. 예외 계약(경로탈출 RuntimeError
전파, 손상 재포장, exe 없음)은 기존과 동일 — 기존 테스트의 의미 유지.

### 2. `Ui/download_controller.py` — on_complete에서 즉시 해제

`_make_latest_release_task`의 `on_complete`:

- 기존 가드(빌드 인식 + `archive_readable`) 통과 시:
  - 상태 라벨 "상태: 해제 중..." 표시 + processEvents 1회 (해제는 수 초 동기 작업 —
    기존 코드베이스의 동기+상태 라벨 관례).
  - `binaries.install_from_archive(item.save_dir, archive_path, platform.system())` 호출.
  - 성공: 라벨 "상태: 다운로드·설치 완료!", 그룹박스 title을
    `llama.cpp (Vulkan) — <빌드> 설치됨` 형태로 갱신 (아카이브가 삭제됐으므로
    파일명 대신 빌드 표시).
  - 실패: 라벨에 오류 표시, 아카이브는 install_from_archive 규약상 남아 있으므로
    기동 시 해제 폴백으로 재시도 가능. 예외는 기존 `_notify_complete` 격리에 더해
    on_complete 내부에서 잡아 라벨 처리한다.
- `cleanup_old_builds` 직접 호출 제거 (install_from_archive 내부로 이동).
- 가드 실패(미인식/판독 불가) 경로는 기존과 동일: 정리·해제·title 갱신 없이 경고 로그.

### 3. 변화 없는 것

- `essential_check`: 이미 exe 우선 판정 + 빌드 표시 — 아카이브 없이 bin 폴더만
  있어도 "ok (설치 빌드: bNNNNN)".
- 기동 업데이트 확인, 다운로드 취소/재다운로드, "이미 다운로드됨" 경로
  (수동 배치 아카이브가 있으면 on_complete가 해제를 시도하게 되어 오히려 자연스럽다).
- `resolve_server_binary`의 공개 시그니처.

## 오류 처리

- 해제 실패 시 아카이브 보존 → 다음 서버 시작 시 자동 재시도(기존 폴백).
- exe 없는 아카이브·손상 아카이브는 구버전을 지우지 않는다 (기존 불변식 유지 —
  install_from_archive가 검증 후에만 삭제·정리).

## 테스트 계획

- `install_from_archive` 단위: 정상 해제+아카이브 삭제+구버전 정리 / 손상 아카이브 →
  재포장 예외+아카이브 보존 / exe 없는 아카이브 → 예외+아카이브 보존 /
  파일명 불일치 → RuntimeError / 아카이브 삭제 실패(잠김) → 성공 반환+경고.
- `resolve_server_binary` 폴백 회귀: 기존 테스트 전부 그대로 통과 (내부 리팩터).
- `on_complete` 통합: 다운로드 후 bin 폴더 존재 + 아카이브 삭제 + title에 빌드 표시 /
  해제 실패 시 아카이브 보존 + 라벨 오류.

## 범위 제외 (YAGNI)

- 해제 진행률 표시(파일 단위 카운터) — 수 초 작업이라 라벨 한 줄로 충분.
- GptSoVits/ffmpeg 해제 방식 변경 — 기존 그대로.
