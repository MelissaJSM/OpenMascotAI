# 서버 로그 소음 정리 설계

날짜: 2026-08-03
상태: 승인됨

## 배경

MTP 지원 후 실앱 스모크에서 로그 창의 소음이 두드러졌다:

1. **ANSI 깨짐**: ONNX Runtime 경고가 `← [ 0 ; 9 3 m ...`처럼 표시됨 — ANSI 색상
   코드가 제거되지 않고, UTF-16 혼입(NUL 바이트)으로 글자가 벌어져 보인다.
2. **무해하지만 강조되는 소음**: llama-server 메모리 피팅의 예정된 실패 줄
   (`Gemma4Assistant requires ctx_other to be set (this warning is normal during
   memory fitting)` — llama.cpp #24343), 그 직접 결과인 `[spec] failed to measure
   draft model memory`, ORT의 EP 배정 안내(`VerifyEachNodeIsAssignedToAnEp`),
   Gemma 토크나이저 소음(`control-looking token`, `special_eog_ids contains`).

기반 구조: `Ui/server_control.py::_on_output`은 프로세스 출력을
"진단 링버퍼 저장 → `NOISY_KEYWORDS` 표시 필터 → classify_line 강조 → 로거"
순서로 처리한다. 표시 필터는 링버퍼 **뒤**에 있어, 숨긴 줄도 비정상 종료 시
[진단] 근거로는 보존된다.

## 결정 사항

- 범위: **깨짐 + 알려진 무해 소음의 표시 정리만** (보수적). llama-server `-lv`
  조정, ORT 세션 로그 레벨 상향, 로그창 레벨 필터 UI는 하지 않는다 (YAGNI —
  진단 단서 보존 우선).
- 처리 방식: 무해 소음 줄은 로그창에서 **완전히 숨긴다** (기존 NOISY_KEYWORDS
  메커니즘). 진단 링버퍼에는 어느 쪽이든 원본 줄이 보존된다.
- 접근: 기존 필터 지점 확장 (A안). classify_line에 SUPPRESS를 섞는 B안은 순수
  진단 모듈에 표시 정책이 섞여 기각, Qt 핸들러 필터 C안은 포맷 후 매칭이라 기각.

## 구현

### 1. 출력 정화 — `Core/process_utils.py`에 순수 함수 추가

```python
def sanitize_process_output(raw: bytes) -> str
```

- NUL 바이트(`\x00`) 제거 → UTF-8 decode(`errors="ignore"`) → ANSI 이스케이프
  시퀀스 제거(CSI 일반형: `ESC [ 파라미터 문자들 최종문자`, 파라미터 클래스는
  ECMA-48 전체 범위 `[0-?]` — 구현 중 보정).
- NUL 제거가 ANSI 제거보다 **먼저**여야 한다 — UTF-16으로 쪼개진 ESC(1b 00)가
  재조립돼야 정규식이 매칭된다 (결합 회귀 테스트로 고정됨).
- `_on_output`의 기존 `bytes(...).decode("utf-8", errors="ignore")`를 이 함수로
  교체한다.
- ANSI 제거는 링버퍼 저장 **전**에 적용한다. 색상 코드는 내용이 아니며, 제거된
  줄이 진단 정규식 매칭에도 유리하다. 줄 자체는 전부 링버퍼에 보존된다.

### 1b. 청크 경계 버퍼링 (구현 중 확장 — Task 1 리뷰 이관)

`readAllStandardOutput()` 청크가 줄 중간에서 끊기면 ANSI 시퀀스·멀티바이트
문자가 쪼개져 정화가 실패한다 (실측: 기동 중 약 10% 확률로 깨진 조각 노출).

- `_on_output`을 4개 메서드로 분리: `_on_output`(Qt 진입) → `_ingest_output`
  (per-sender 바이트 버퍼 `_pending_output`) → `_emit_output_chunk`(정화·필터·
  로깅) + `_flush_pending_output`(종료 시 꼬리 방출).
- 줄 경계는 `\n`뿐 아니라 `\r`도 포함한다 — CR-only 진행률 갱신(모델 로딩 %
  등)의 실시간 표시를 유지하기 위함. ANSI 시퀀스는 줄 경계를 넘지 않으므로
  재조립 목적은 훼손되지 않는다.
- 경계 없이 64KB 초과 누적 시 통째로 방출한다 (병리적 출력의 무한 누적 방지).
- `start()`에서 `_pending_output`을 링버퍼와 함께 초기화한다 (강제종료 타임아웃
  경로는 finished 시그널 없이 재시작될 수 있어, 이전 세션 꼬리가 새 세션 첫
  줄에 붙는 오염 방지).
- `_on_finished`에서 진단보다 **먼저** flush한다 — 개행 없이 끝난 크래시
  마지막 줄이 [진단] 근거에 들어가야 한다.

### 2. 무해 소음 표시 필터 — `NOISY_KEYWORDS`에 5개 추가

| 추가 substring | 근원 | 근거 |
|---|---|---|
| `normal during memory fitting` | llama-server 메모리 피팅 | 메시지의 자기식별 괄호 문구를 키워드로 사용 (llama.cpp #24343) — 괄호 없는 진짜 ctx_other 실패는 표시된다 (구현 중 변경) |
| `[spec] failed to measure` | 〃 (draft/MTP 메모리 측정) | 위 실패의 직접 결과 — 측정만 건너뜀 |
| `VerifyEachNodeIsAssignedToAnEp` | onnxruntime | ORT의 의도된 EP 배정 안내 |
| `control-looking token` | llama-server (Gemma 토크나이저) | 모델 메타데이터 알려진 소음 |
| `special_eog_ids contains` | 〃 | 〃 |

기존 substring `in` 매칭 방식 그대로. 링버퍼 저장 뒷단이라 진단 **입력**에는
영향이 없다. 다만 구현 중 진단 쪽에 의도적 변경 하나를 추가했다:
`Core/failure_diagnosis._BENIGN_LINE_RE`가 무해 피팅 줄 2종(`normal during
memory fitting`, `[spec] failed to measure`)을 **MTP 규칙 매칭에서만** 제외한다
— 무관한 크래시(0xC0000005 등)의 링버퍼에 무해 줄이 있으면 MTP 실패로 오진되던
것을 막는다. 다른 규칙은 같은 줄에 실린 진짜 신호(OOM 등)를 계속 잡는다.
두 목록(NOISY_KEYWORDS ↔ _BENIGN_LINE_RE)은 상호 참조 주석으로 연결돼 있다.

유의: UI 프로세스에는 파일 로그 핸들러가 없어 로그창이 유일한 싱크다 — 표시
숨김은 곧 영구 미기록이며, 사본은 진단 링버퍼(200줄)에만 남는다.

### 3. 테스트

- `sanitize_process_output` 단위 테스트 (기존 `tests/test_process_utils.py`에
  추가): NUL 혼입 UTF-16풍 바이트 / ANSI 색상 코드 / 정상 UTF-8.
- `_on_output` 경유 테스트 (`tests/test_server_control.py`): 무해 소음 줄이
  로거로 나가지 않고 링버퍼에는 남는지, ANSI 제거된 형태로 저장되는지.

## 성공 기준

- 재기동 시 위 5종 줄과 ANSI 깨짐이 로그창에 보이지 않는다.
- 비정상 종료 시 [진단] 근거 수집의 입력(링버퍼)에는 숨긴 줄도 보존된다.
  근거로 실제 표시되는 줄은 기존과 같이 "규칙에 매칭된 줄"이다 — 숨긴 무해
  줄 자체는 (MTP 규칙 한정 제외 때문에) 대개 근거로 뜨지 않으며, 이는 의도된
  동작이다 (구현 중 문구 정정).
- 기존 전체 테스트 통과 유지 (구현 완료 시점 571개).
