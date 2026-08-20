# 기동 시 필수 파일 점검 설계 — 누락·손상 로그창 표시

- 날짜: 2026-07-31
- 상태: 사용자 설계 승인 완료
- 선행: `2026-07-30-essential-files-tab-design.md` (필수 파일 탭 + ffmpeg 증보)

## 배경

필수 파일 탭이 생겼지만, 처음 실행하는 사용자는 그 존재를 모른 채 서버를 기동하다
오류를 만날 수 있다. 프로그램 시작 시 필수 파일의 누락·손상 여부를 점검해
로그창(SystemTextBrowser)에 표시한다.

## 확정된 결정 사항

- **판정 깊이**: 키 파일 존재 검사 (수십 ms, 네트워크·전체 CRC 없음).
  원자적 해제 설계 덕분에 "해제 폴더에 내용 있음 = 완전한 설치"가 이미 보장되므로
  키 파일 검사로 충분하다.
- **로그 범위**: 정상이면 요약 1줄(INFO), 문제 항목만 상세(누락=WARNING, 손상=ERROR).
- **리눅스 ffmpeg**: 필수 파일 항목이 아닌 시스템 ffmpeg를 `shutil.which`로 검사,
  없으면 `sudo apt install ffmpeg` 안내(WARNING).
- **기동 차단 없음**: 점검 실패(예외 포함)가 앱 기동을 막지 않는다.

## 아키텍처 (A안: 순수 점검 모듈)

### 1. `Core/essential_check.py` (신규)

Qt 무관 순수 모듈. `EssentialItem`을 import하지 않고 덕 타이핑
(key/save_dir/extract_dir/source/enabled 속성만 사용)으로 받아
Core→Ui 역방향 의존을 만들지 않는다.

```python
@dataclass(frozen=True)
class CheckResult:
    key: str      # 항목 키 (LlamaCpp/GptSoVits/Ffmpeg/Emotion/Router)
    label: str    # 로그 표시용 이름 (한국어)
    status: str   # "ok" | "missing" | "damaged" | "skipped"
    detail: str   # 상세 사유/안내 (문제 시)

def check_essential_files(items, system: Optional[str] = None) -> List[CheckResult]:
    ...  # system은 테스트용 OS 오버라이드 (기존 관례)
```

항목별 판정 규칙:

| 항목 | ok | missing | damaged |
|---|---|---|---|
| LlamaCpp | 해제된 `llama-server(.exe)` 존재(`Lib/LlamaCpp/bin/<BIN_DIR>/`) **또는** 아카이브 존재+열림(zip은 `zipfile.ZipFile`+`namelist`, tar.gz는 `tarfile.open` — 구조 검사만, 전체 CRC 아님) | 둘 다 없음 | 아카이브가 안 열림(BadZipFile 등), 또는 `.part` 잔재만 존재 |
| GptSoVits | `extract_dir/api_v2.py` 존재 | 폴더 없음 또는 비어있음 | 폴더에 내용이 있으나 api_v2.py 없음 |
| Ffmpeg(윈도우) | `extract_dir/ffmpeg.exe` 존재 | 폴더 없음 또는 비어있음 | 폴더에 내용이 있으나 ffmpeg.exe 없음 |
| Emotion/Router | `REQUIRED_FILES` 3종 전부 존재 (`Core/onnx_classifier.py`의 상수 재사용) | 폴더 없음 또는 비어있음 | 폴더에 내용이 있으나 일부 파일 누락 |

추가 규칙:
- **잔재 감지**: `save_dir/<URL 파일명>.part` 또는 `extract_dir + ".tmp"`가 존재하면
  detail에 "이전 다운로드/해제가 중단된 흔적" 문구를 덧붙인다 (status에는 영향 없음 —
  ok인데 잔재만 있는 경우도 detail로만 알림).
- **비활성 항목**(enabled=False, 리눅스의 Ffmpeg): 파일 검사 대신
  `shutil.which("ffmpeg")` 검사. 있으면 `skipped`(detail 없음), 없으면 `skipped` +
  detail "시스템 ffmpeg 없음 — sudo apt install ffmpeg 로 설치하세요".
- LlamaCpp의 아카이브 파일명·해제 경로는 `Core/LlamaCpp/binaries.py` 상수에서
  파생한다 (WIN_ARCHIVE/LINUX_ARCHIVE/WIN_BIN_DIR/LINUX_BIN_DIR — 단일 진실 원천 유지).

### 2. 로그 배선 — `Ui/system_controller.py`

`SystemController.__init__` 끝(다운로드 컨트롤러 초기화 후)에 점검 메서드 호출:

```python
def _log_essential_check(self):
    """기동 시 필수 파일 상태를 점검해 로그창에 알린다. 실패해도 기동은 계속."""
    try:
        items = build_essential_registry()
        results = check_essential_files(items)
        ...로그 출력...
    except Exception:
        logger.exception("[필수 파일] 기동 점검 실패 (기동은 계속합니다)")
```

로그 출력 규칙 (`system.controllers` 로거 → 로그창):
- 검사 대상(=skipped 제외) 전부 ok:
  `[필수 파일] 점검: N/N 정상` — INFO 1줄.
- 문제 있음: `[필수 파일] 점검: M/N 정상 — 문제 K건` — WARNING 1줄 후 항목별 상세:
  - missing → WARNING: `[필수 파일] <label>: 누락 — 라이브러리 탭 → 필수 파일에서 다운로드하세요.`
  - damaged → ERROR: `[필수 파일] <label>: 손상 의심 (<detail>) — 필수 파일 탭에서 다시 다운로드하면 복구됩니다.`
- skipped에 detail이 있으면(리눅스 ffmpeg 부재) WARNING으로 detail 출력.
- ok인데 잔재 detail이 있으면 INFO로 출력.

### 3. 실행 시점·성능

- MainWindow 생성 중 `SystemController.__init__`에서 동기 실행 — 파일 stat 수십 회
  수준(수십 ms)이라 기동 지연 없음. 네트워크 접근 없음.
- 로그 핸들러가 이미 연결된 뒤이므로 앱이 뜨면 로그창에 바로 보인다.

## 에러 처리

- 점검 전체를 try/except로 감싸 어떤 예외도 기동을 막지 않는다.
- 개별 항목 검사 중 OSError(권한 등)는 해당 항목을 damaged + detail로 처리한다.

## 테스트

- `Core/essential_check.py` 단위: tmp_path 기반으로 항목별 ok/missing/damaged 시나리오
  (가짜 아카이브·키 파일 배치), 깨진 zip → damaged, `.part`/`.tmp` 잔재 detail,
  비활성 ffmpeg의 which 있음/없음 분기(monkeypatch), OSError → damaged.
- 배선: caplog로 요약 1줄/문제 상세/레벨(WARNING·ERROR) 검증,
  점검 예외 시 기동 계속(예외 전파 없음) 검증.
- 기존 전체 테스트(286개) 통과 유지.

## 범위 밖

- 다운로드 완료 후 자동 재점검 (추후 확장 여지만 남김 — 함수가 순수라 쉬움).
- 필수 파일 탭 행 상태 라벨과의 동기화 (ArchiveDownloadTask의 "이미 설치됨" 표시가
  이미 유사 역할 수행).
- 서버 Start 시점의 재검증 (기존 각 서버의 자체 실패 로그가 담당).
