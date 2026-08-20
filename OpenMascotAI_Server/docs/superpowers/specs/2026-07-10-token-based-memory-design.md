# 토큰 기반 대화 기억 관리 + 롤링 요약 설계

날짜: 2026-07-10
상태: 설계 승인됨 (구현 전)

## 배경 / 문제

현재 대화 기록은 `serverSettings.commu_log_interval`(UI의 "대화 기록" 스핀박스, 기본 10)
갯수만큼 `logs` 테이블에서 최근 N쌍을 가져와 프롬프트에 넣는 **갯수 기반 슬라이딩 윈도우**다.
세 가지 문제가 있다:

1. **KV 캐시 무력화**: 대화가 N쌍을 넘으면 매 턴 가장 오래된 쌍이 하나씩 밀려나
   히스토리 첫 메시지부터 내용이 바뀌고, 시스템 프롬프트 이후의 KV 캐시가 매 턴 전부
   재계산된다. `_build_chat_messages`가 동적 정보(시간/감정/RAG)를 마지막 user 메시지로
   옮겨둔 캐시 배려가 실질적으로 동작하지 않는다.
2. **토큰 안전성 없음**: N은 갯수 기준이라 메시지가 길면 페르소나+히스토리+RAG가
   컨텍스트를 넘칠 수 있다. `_execute_llm_request`는 응답 한도만 줄일 뿐 입력을 줄이지 못한다.
3. **장기 기억 없음**: 윈도우 밖으로 밀려난 대화는 완전히 잊힌다.

## 결정 사항 (사용자 확인 완료)

- 갯수 기반 설정을 **폐기**하고 토큰 예산 기반 완전 자동 관리로 전환.
- UI의 "대화 기록" 스핀박스는 **제거**, 대신 **"장기기억(요약)" 사용/끔 라디오**만 추가.
- 밀려난 대화는 **롤링 요약**(기존 요약과 병합해 하나의 요약문을 계속 갱신)으로 보존.
- 요약은 별도 모델 없이 **현재 루시아 모델**로, 페르소나 제거 시스템 프롬프트를 써서 수행.
  (관찰 모드 `_build_observe_messages`에서 이미 검증된 기법의 재활용)
- 히스토리 토큰 예산 50%, 요약 최대 600토큰은 **코드 상수** (UI 미노출).
- `serverSettings.commu_log_interval` 컬럼은 파괴적 마이그레이션을 피해 DB에 남겨두되
  코드에서는 읽지도 쓰지도 않는다.

## 설계

### 1. 히스토리 윈도우 관리 — `Core/memory.py` (신규)

DB에 단일 행 상태 테이블 `memoryState`를 추가한다:

```sql
CREATE TABLE IF NOT EXISTS memoryState (
    id INT PRIMARY KEY,                -- 항상 1
    window_start_log_id INT DEFAULT 0, -- 이 id보다 큰 logs가 현재 윈도우
    summary TEXT,                      -- 누적 롤링 요약문
    last_summary_log_id INT DEFAULT 0, -- 이 id까지 요약에 반영됨
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
);
```

동작:

- **윈도우 조회**: `SELECT ... FROM logs WHERE id > %s ORDER BY id ASC`
  (`window_start_log_id` 기준). `assistant`가 NULL/빈 값인 행은 제외.
  기존 `userTime DESC` 정렬의 동초(同秒) 순서 뒤집힘 문제도 함께 해결된다.
- **토큰 계산**: `GLOBAL_TOKENIZER`로 각 메시지를 인코딩해 합산.
  토크나이저 미로드 시 `len(text) / 2.5` 근사치 폴백.
- **예산**: `HISTORY_BUDGET = aligned_context * HISTORY_BUDGET_RATIO(0.5)`.
- **청크 트리밍**: 채팅 요청 처리 중 윈도우 조회 직후 수행한다. 윈도우 토큰이
  예산을 넘으면, 남은 히스토리가 **예산의 절반** 이하가 될 때까지 오래된 쌍부터
  잘라내고 `window_start_log_id`를 그 지점으로 전진.
  경계가 DB에 저장되므로 다음 오버플로까지 몇 턴이고 프리픽스가 고정되어
  KV 캐시가 유지되고, 서버 재시작에도 살아남는다.
- 매 턴 경계를 새로 계산하는 무상태 방식은 경계가 턴마다 밀려 캐시가 매번 깨지므로 탈락.

### 2. 롤링 요약

- **트리거**: 채팅 응답을 사용자에게 보낸 뒤 백그라운드 스레드에서,
  `last_summary_log_id < id <= window_start_log_id` 구간의 로그가 있으면 실행.
- **요청 구성**: 페르소나 제거 전용 시스템 프롬프트(캐릭터 자아 금지, 3인칭 사실 서술,
  개조식 불릿 강제, 요약문 외 출력 금지) + `[기존 요약]` + `[새로 밀려난 대화]`.
  temperature 0.2, think 모드 끔, 결과는 600토큰 이내 하나의 요약문으로 병합 갱신.
- **검증 후 반영**: 결과가 비었거나, 길이 상한 초과거나, `user:`/`assistant:` 같은
  대화체 잔재가 있으면 기존 요약 유지 + `last_summary_log_id` 미갱신 →
  다음 트리밍 때 자동 재시도. 원본은 `logs`에 그대로 있으므로 데이터 손실 없음.
- **주입 위치**: 시스템 메시지 끝에 `[과거 대화 요약]` 블록으로 붙인다.
  요약이 바뀌는 턴 = 윈도우가 잘리는 턴이므로 캐시 무효화가 겹쳐 추가 손해 없음.
- **동시성**: 요약 요청도 `model_lock`을 잡아 채팅과 순차 처리. 요약 출력이 짧아
  다음 채팅의 대기 시간은 미미하다.
- **장기기억 끔일 때**: 요약 생성·주입 모두 중단. 윈도우 트리밍은 그대로 동작
  (밀려난 대화는 그냥 잊음).

### 3. 설정 / UI

- `Ui/untitled.ui`, `Ui/untitled_back.ui`: `CommuLogLabel` + `CommuLogSpinBox` 제거,
  같은 자리에 기존 라디오 패턴(TTS Enable과 동일 스타일)으로
  `MemorySummaryLabel` + `MemorySummaryButtonYes`/`MemorySummaryNo` 추가.
- `Ui/controllers.py`: load/save에서 `COMMU_LOG_INTERVAL` 제거,
  `MEMORY_SUMMARY_ENABLE` (radio) 추가.
- `Core/server_config.py`: `LLM.COMMU_LOG_INTERVAL` 제거,
  `LLM.MEMORY_SUMMARY_ENABLE = True`(설정 로드 대상),
  `LLM.HISTORY_BUDGET_RATIO = 0.5`, `LLM.SUMMARY_MAX_TOKENS = 600`(코드 상수) 추가.
- `Core/sql.py`: `fetch_recent_logs`를 memory.py의 윈도우 조회로 대체(또는 위임),
  `serverSettings` 쿼리에서 `commu_log_interval` 제거,
  `memory_summary_enable TINYINT(1) DEFAULT 1` 컬럼 추가(`_fix_schema` 패턴),
  `memoryState` 테이블 생성/조회/갱신 메서드 추가.
- `Ui/ws_server.py`, `Ui/server_control.py`: `commu_log_interval` 로드 코드를
  `memory_summary_enable` 로드로 교체.
- `config.json` 키도 동일하게 교체.

### 4. 에러 처리 / 엣지 케이스

- 토크나이저 미로드 → 글자수 근사치 폴백 (위 1항).
- 요약 실패/검증 탈락 → 기존 요약 유지, 다음 기회 재시도 (위 2항).
- 신규 설치/빈 DB → `memoryState` 기본 행(1, 0, '', 0) 자동 생성.
- `logs`가 비어 있으면 윈도우 빈 배열, 요약 없음 — 현재 동작과 동일.
- 단일 대화 쌍 하나가 예산 절반을 넘는 극단 케이스 → 최소 1쌍(최신)은 항상 유지.

### 5. 테스트

`tests/`에 pytest (DB·토크나이저 mock):

- 윈도우 트리밍: 예산 이내면 경계 불변(캐시 안정성), 초과 시 절반 컷과 경계 전진,
  극단 케이스(거대 단일 쌍) 최소 1쌍 유지.
- 요약 검증: 빈 결과/길이 초과/대화체 잔재 거부, 정상 결과 반영과 `last_summary_log_id` 전진.
- 메시지 빌드: 요약이 시스템 메시지 끝에 주입되는 위치, 장기기억 끔일 때 미주입.
- 설정: `memory_summary_enable` 로드/저장 왕복.
- 요약 품질 눈 확인용 실제 모델 스크립트 1개 (CI 아님, 수동 실행).
