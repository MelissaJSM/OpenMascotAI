# 서버 구동 오류 진단 로그 설계 — 원인·해결 안내

- 날짜: 2026-07-31
- 상태: 사용자 설계 승인 완료

## 배경

서버(Main/LLM/TTS) 구동 중 오류가 나면 현재는 (1) 자식 프로세스의 원시 출력
(traceback, llama-server 에러 등)이 전부 검은색 INFO로 흘러가고, (2) 비정상 종료
시 "❌ LLM 서버 비정상 종료" 한 줄만 남는다. 원인 파악에 전문가 수준의 원시 로그
독해가 필요하다. 오류를 사용자가 이해할 수 있는 "원인 + 해결 안내"로 로그창에
남기도록 개선한다.

## 확정된 결정 사항

- **원본 유지 + 진단 요약 추가**: 원시 출력은 지금처럼 흘려보내되, 비정상 종료 시
  마지막 출력을 분석한 진단 블록(원인/해결/근거)을 빨간 ERROR로 추가한다.
- **실시간 강조**: 흐르는 출력 중 오류성 줄은 ERROR/WARNING 레벨로 남겨 로그창에서
  색으로 바로 눈에 띄게 한다 (그 외 줄은 기존 INFO 유지).
- 진단 실패가 새 크래시 원인이 되지 않도록 진단 경로는 전부 예외 무해화한다.

## 아키텍처 (A안: 순수 진단 모듈)

### 1. `Core/failure_diagnosis.py` (신규 — Qt 무관 순수 모듈)

```python
@dataclass(frozen=True)
class Diagnosis:
    summary: str            # 원인 한 줄 요약 (한국어)
    advice: str             # 해결 안내 한 줄 (한국어)
    evidence: List[str]     # 근거가 된 원시 출력 줄 (최대 3개)


def classify_line(line: str) -> Optional[int]:
    """실시간 출력 줄의 오류성 여부 판정. logging.ERROR/WARNING 또는 None(평상)."""


def diagnose(server_name: str, exit_code: int, recent_lines: List[str]) -> Diagnosis:
    """비정상 종료 시 최근 출력에서 원인을 진단한다. 항상 Diagnosis를 돌려준다."""
```

**`classify_line` 규칙** (보수적 — 오탐이 누락보다 나쁘다):
- ERROR: `Traceback (most recent call last)`, 파이썬 예외 줄(`^\w+(Error|Exception): `),
  `CRITICAL`, `FATAL`, `failed to load`, `failed to allocate`, `Address already in use`,
  `ModuleNotFoundError`, `Errno`
- WARNING: 줄에 `warning`/`WARNING` (단어 경계)
- None: 그 외 전부. 기존 `NOISY_KEYWORDS` 필터는 그대로 선행 적용된다.
- 계획 단계에서 llama-server(b10186)·uvicorn·GPT-SoVITS의 **정상 출력 샘플**과
  대조해 오탐 시그니처를 제거한다 (예: 진행률 표시에 섞인 단어).

**`diagnose` 시그니처 테이블** (위에서부터 첫 매칭 승리, 대소문자 무시):

| # | 시그니처(부분 문자열/정규식) | summary | advice |
|---|---|---|---|
| 1 | `Can't connect to MySQL`, `Access denied for user`, `Unknown database` | MySQL 접속 실패 | 설정 탭의 DB 주소·계정·비밀번호를 확인하고 MySQL 서버가 켜져 있는지 확인하세요 |
| 2 | `Address already in use`, `error while attempting to bind`, `bind on address`, `10048` | 포트 충돌 (다른 프로그램이 포트 점유) | 포트(3545/3546/8000/9880)를 쓰는 다른 프로그램을 종료한 뒤 다시 시작하세요 |
| 3 | `ModuleNotFoundError: No module named '([^']+)'` | 파이썬 패키지 누락: {모듈명} | `pip install {모듈명}` 후 다시 시작하세요 |
| 4 | `out of memory`, `failed to allocate`, `ErrorOutOfDeviceMemory`, `MemoryError`, `CUDA out of memory` | GPU/메모리 부족 | GPU 레이어 수·컨텍스트 길이를 줄이거나 더 작은 양자화(Q4_K_M 등) 모델을 사용하세요 |
| 5 | `failed to load model`, `gguf_init_from_file`, `invalid magic`, `failed to open GGUF` | LLM 모델 로드 실패 | LLM 탭의 모델 경로를 확인하고, 파일이 손상됐다면 다시 다운로드하세요 |
| 6 | `vk::`, `vulkan` + (`failed`/`error`/`no device`/`ErrorInitializationFailed`) | Vulkan GPU 초기화 실패 | 그래픽 드라이버를 최신으로 업데이트하고 GPU 인덱스 설정을 확인하세요 |
| 7 | `FileNotFoundError`, `No such file or directory`, `cannot find the file`, `지정된 파일을 찾을 수 없습니다` | 필요한 파일 누락 | 근거의 경로를 확인하세요. 필수 파일이면 라이브러리 탭 → 필수 파일에서 다시 다운로드하세요 |
| 8 | `PermissionError`, `Access is denied`, `액세스가 거부` | 파일 접근 권한 문제 | 해당 파일을 쓰는 다른 프로그램(백신 포함)을 확인하거나 관리자 권한으로 실행해 보세요 |
| 9 | `Traceback (most recent call last)` (위 전부 미매칭 시) | 파이썬 예외 발생: {마지막 예외 줄} | 근거의 예외 메시지를 확인하세요 (traceback 마지막 줄이 실제 원인입니다) |
| 10 | 매칭 없음 + exit_code 해석 가능 | 종료 코드 해석 (아래 표) | 코드별 안내 |
| 11 | 매칭 없음 | 원인을 자동 특정하지 못했습니다 | 위쪽 원시 로그의 마지막 오류 부분을 확인하세요 |

**exit_code 해석** (Windows NTSTATUS, 부호 변환 고려):
- `0xC0000135`(-1073741515): 필요한 DLL 누락 — 재배포 패키지(VC++ 런타임) 설치 또는 필수 파일 재다운로드
- `0xC0000005`(-1073741819): 메모리 접근 위반(프로그램 크래시) — 드라이버/모델 파일 확인
- `0xC000013A`(-1073741510): 외부에서 강제 종료됨
- 그 외: 코드 값만 표기

**evidence**: 매칭된 줄(+traceback이면 마지막 예외 줄), 매칭 없으면 recent_lines에서
`classify_line`이 오류성으로 본 마지막 줄 최대 3개.

### 2. `Ui/server_control.py` 배선

- **링버퍼**: 프로세스별 `collections.deque(maxlen=200)` — `_on_output`에서 원시 줄 저장
  (NOISY 필터 전 원본 저장 — 진단은 노이즈 필터와 무관하게 전체를 봐야 한다).
- **실시간 레벨**: `_on_output`의 일반 경로에서 `classify_line(line)`이 레벨을 주면
  `logger.log(level, ...)`, 아니면 기존 `logger.info(...)`. LLM 전용 로거(`logger_llm`)
  분기도 동일 적용.
- **종료 진단**: `_on_finished`에서 비정상 종료로 판정되는 모든 경우
  (LLM/TTS 비정상 + **Main도 exit code≠0 또는 CrashExit이면**) `diagnose` 호출.
  Main의 상태 전이(stopped/restarting 처리)는 기존 로직 그대로 두고 **진단 로그
  출력만 추가**한다. 출력 형식:

```
❌ LLM 서버 비정상 종료 (exit code=1)
[진단] 원인: GPU/메모리 부족
[진단] 해결: GPU 레이어 수·컨텍스트 길이를 줄이거나 더 작은 양자화 모델을 사용하세요
[진단] 근거: ggml_vulkan: failed to allocate device memory
```

  전부 ERROR 레벨(근거는 여러 줄 가능). 진단 호출은 try/except로 감싸 실패 시 기존
  "비정상 종료" 로그만 남긴다.
- **기동 전 실패 통일**: `start()`의 기존 사전 실패 로그(바이너리 준비 실패, 모델 검증
  실패, 포트 정리 실패)도 `[진단] 원인/해결` 형식으로 통일한다 (diagnose를 거치지 않고
  각 지점에서 직접 두 줄 출력 — 원인을 이미 알고 있으므로).
- 링버퍼는 프로세스 시작 시 비운다 (이전 세션 출력이 새 진단을 오염시키지 않게).

## 에러 처리

- `diagnose`/`classify_line` 내부 예외 → 호출부 try/except로 무해화 (로그만).
- `classify_line`은 예외를 던지지 않도록 정규식을 사전 컴파일하고 문자열 연산만 사용.

## 테스트

- `Core/failure_diagnosis.py` 단위 (파라미터라이즈):
  - 시그니처 11종 각각 → 기대 summary/advice/evidence (모듈명 추출, traceback 마지막
    예외 줄 추출 포함)
  - 우선순위: 두 시그니처가 공존하면 위 항목이 이긴다 (예: traceback 안에 MySQL 에러
    → MySQL 진단)
  - exit_code 해석 (부호 변환: QProcess는 음수로 줄 수 있음)
  - `classify_line`: 오류성 줄 → 레벨, **정상 llama-server/uvicorn 대표 출력 줄 →
    None** (오탐 방지 회귀 테스트)
- `Ui/server_control.py` 배선: 기존 `tests/test_server_control.py` 관례를 따라
  링버퍼 축적/상한/시작 시 초기화, 비정상 종료 시 `[진단]` 블록 ERROR 출력(caplog),
  진단 예외 시 기존 로그 유지·크래시 없음.
- 기존 전체 테스트(315개) 통과 유지.

## 범위 밖

- 자식 서버(파이썬 코드) 자체의 에러 메시지 개선 — 이번엔 관제(UI) 측만.
- 진단 결과의 UI 팝업/상태 라벨 연동 — 로그창 표시까지만.
- 시그니처 테이블의 지속 확장 — 실사용에서 미진단 사례가 나오면 테이블에 추가하는
  운영 절차로 남긴다 (11번 폴백이 안전망).
