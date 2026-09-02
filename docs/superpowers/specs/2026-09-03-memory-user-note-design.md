# 직접 남기는 기억(사용자 메모) 설계 (2026-09-03)

## 1. 배경과 목표

항목별 사실 기억(스펙 `2026-09-03-memory-facts-design.md`, main 병합 0da53b4)에는 사용자가 기억 탭에서
직접 추가하는 `직접 작성`(origin=user) 항목이 있다. 그러나 다음이 빠져 있다.

- 항목 단위라 120자·분류가 강제되어 "반드시 기억할 것"을 문단으로 자유롭게 쓸 수 없다.
- 프롬프트에서 자동 추출 사실과 같은 목록에 섞여, 모델이 "추출기의 추정"과 "사용자가 못 박은 사실"을
  같은 무게로 본다.
- 추출 모델이 `직접 작성` 항목의 **내용을 갱신할 수 있다**(삭제만 금지). 사용자가 정확히 적은 문장을
  모델이 다시 쓸 수 있어 "반드시 기억"과 어긋난다.

목표: 사용자가 **사용자에 관한 사실**을 자유 텍스트로 적어 두면 항상 프롬프트에 원문 그대로 들어가고,
로그 삭제·추출·초기화 어느 것에도 영향받지 않는 "직접 남기는 기억"을 둔다. 같은 원칙으로 `직접 작성`
항목도 모델이 갱신하지 못하게 잠근다.

성공 기준

- 기억 탭에서 메모를 저장하면 재시작 없이 다음 턴 system 프롬프트에 `[사용자가 직접 남긴 기억]` 블록으로
  원문이 들어간다.
- 로그 행/전체 삭제, 기억 초기화(추출된 기억·직접 작성 항목 어느 쪽이든) 뒤에도 메모는 남는다.
- 추출 워커가 메모 내용을 사실로 중복 추가하지 않고, `직접 작성` 항목의 내용을 바꾸지 않는다.
- 서버 pytest 전량 통과, 클라이언트 변경 없음.

## 2. 확정 결정 사항

| 결정 | 선택 | 근거 |
|---|---|---|
| 내용 성격 | 사용자에 관한 사실만 | 사용자 결정 2026-09-03. 캐릭터 행동 지시는 캐릭터 탭 컨셉이 담당 |
| 저장 위치 | `memoryState.user_note`(단일 행 컬럼) | 설정 스냅샷·재시작 경로와 분리, 백업 필수 테이블에 이미 포함 |
| 반영 시점 | 저장 즉시(다음 턴) | 사실 편집과 같은 경로 — 메인 서버가 매 턴 DB를 읽는다 |
| 프롬프트 위치 | 사실 블록 **앞**에 별도 블록 | 사용자가 못 박은 사실이 먼저, 추정은 뒤 |
| 상한 | 2,000자(초과 시 저장 거부) | 토큰 약 800~1,000. 컨텍스트 보호(히스토리 예산에서 차감) |
| 삭제 연결 | 로그 삭제·전체 삭제·기억 초기화(추출된 기억 / 직접 작성 항목, 범위별 버튼 2개) 모두 무관 | 사용자가 쓴 것은 사용자만 지운다(빈 문자열 저장) |
| 추출 관계 | 참고용으로만 제시, 편집 불가 | 중복 추가 방지 |
| `직접 작성` 항목 | 모델 update도 금지 | 메모와 같은 원칙으로 통일 |

## 3. 데이터 (`Core/db/sql_schema.py`, `Core/db/sql_memory.py`)

- `memoryState.columns`에 `"user_note": "TEXT DEFAULT ''"` 추가(기존 DB는 ADD COLUMN, 시드는 기본값).
- `MemoryFactsMixin`에 추가:
  - `fetch_user_note() -> str` — 없으면 `""`.
  - `save_user_note(text) -> bool` — `UPDATE memoryState SET user_note = ?, updated_at = ? WHERE id = 1`.
- `fetch_memory_state()`는 그대로(`window_start_log_id`, `last_fact_log_id`)이고 메모는 별도 메서드로 읽는다 —
  상태 dict를 쓰는 기존 테스트·API 형태를 바꾸지 않기 위해.
- `delete_log`·`delete_all_logs`·`clear_facts`는 `user_note`를 건드리지 않는다.
- `apply_fact_patch`의 update 문을 `UPDATE memoryFacts SET content = ?, updated_at = ? WHERE id = ? AND origin = 'extracted'`로
  바꾼다(TOCTOU 방어 — 검증기가 걸러도 DB 층에서 한 번 더).

## 4. 기억 모듈 (`Core/ai/memory.py`)

### 4-1. 상수

```python
USER_NOTE_BLOCK_HEADER = (
    "[사용자가 직접 남긴 기억]\n"
    "아래는 사용자가 직접 적어 둔, 반드시 기억해야 할 사실입니다. 원문 그대로 신뢰하십시오."
)
```
`server_config.LLM.MEMORY_USER_NOTE_MAX_CHARS = 2000`(코드 상수, UI 미노출).

### 4-2. 프롬프트 블록

```python
def format_user_note_block(note: str) -> str
```
`note.strip()`이 비면 `""`, 아니면 `USER_NOTE_BLOCK_HEADER + "\n" + note.strip()`.

`fetch_chat_context`는 `MEMORY_ENABLE`일 때 `db.fetch_user_note()`를 읽어
`memory_block = "\n\n".join(b for b in (format_user_note_block(note), format_memory_block(...)) if b)`로
합친다. 반환 시그니처 `(messages, memory_block)`와 `llm_prompts`의 주입 방식은 불변. 메모는 저장 시에만
바뀌므로 KV 캐시 프리픽스는 편집 시 1회만 깨진다.

메모 블록의 토큰은 히스토리 예산(`HISTORY_BUDGET_RATIO`)에서 차감한다(하한은 예산의 절반). 메모는
저장 시에만 바뀌므로 트리밍 경계 안정성에는 영향이 없다.

### 4-3. 추출

- `build_extract_messages(facts, pairs, user_note="")`: `[현재 기억 목록]` 앞에
  `[사용자가 직접 남긴 기억 — 편집 불가, 같은 내용을 add하지 마십시오]\n{note}` 절을 넣는다(메모가 비면 생략).
- `EXTRACT_SYSTEM_PROMPT` 규칙 4를 "표시가 [직접 작성]인 항목은 update·delete 모두 하지 마십시오"로 바꾸고,
  "[사용자가 직접 남긴 기억]에 이미 있는 내용은 add하지 않습니다." 문장을 덧붙인다.
- `validate_patch`: `origin == "user"`인 항목의 update는 무시하고 경고 로그(delete와 같은 취급).
- `validate_patch(raw, facts, max_count, max_chars, user_note="")` — 메모 줄과 정제 후 완전 일치하는
  add는 무시(근사 일치는 범위 밖).
- `run_pending_extraction`: `db.fetch_user_note()`를 읽어 `build_extract_messages`에 넘긴다.

## 5. 관리 API (`Core/manager/memory_service.py`, `Core/manager/routes/memory.py`)

| 경로 | 본문 | 응답 |
|---|---|---|
| `GET /api/memory/note` | — | `{ok, error, note, max_chars}` |
| `PUT /api/memory/note` | `{note}` | `{ok, error, length}` — 문자열이 아니거나 `max_chars` 초과면 `ok:false`; 앞뒤 공백 strip·CRLF→LF 정규화 후 저장 |

서비스 함수 `get_user_note()`·`save_user_note(note)`; 실패는 `{ok:false, error}`(기존 관례).
`get_user_note()`는 DB 열기 실패 시 `{ok:false, error:"DB 파일을 열 수 없습니다"}`.

## 6. 웹 UI (`Ui/web/js/tabs/memory.js`)

첫 카드("장기기억") 토글 행 아래에:

- 여러 줄 `textarea#mem-note`(`maxlength=2000`, 높이 약 6줄), 글자 수 `#mem-note-count`("0 / 2000"), [메모 저장]
  `#mem-note-save`. 탭 진입·새로고침 시 GET으로 채운다. 저장 성공·실패는 탭 로그와 System 로그 양쪽에.
- 안내문: "사용자에 관한 사실만 적으세요(이름·가족·반려동물·일정 등). 캐릭터의 말투·행동 지시는 캐릭터 탭의
  컨셉에 적습니다. 이 메모는 로그 삭제·기억 초기화와 무관하게, 장기기억이 켜져 있으면 항상 프롬프트에 원문 그대로 들어갑니다."
- 저장은 기존 `withBusy` 직렬화·버튼 disabled 규칙을 따른다. 값은 `textarea.value`로만 다룬다(innerHTML 금지).
- 같은 툴바의 초기화 버튼은 [추출된 기억 초기화]·[직접 작성 항목 초기화] 두 개로, 각각 그 범위의 사실만 지운다.
  둘 다 메모는 건드리지 않는다(메모는 빈 상태로 저장해 지운다).
- 사실 편집·새로고침으로 다시 읽을 때 저장하지 않은 변경이 있으면 덮어쓰지 않고 경고를 남긴다(`noteLoaded`).
- `tests/test_web_ui_static.py`에 계약 문자열(`mem-note`, `mem-note-save`, `"/api/memory/note"`, `api.put(`) 고정.

## 7. 테스트

- `tests/db/test_sql_memory.py`: 컬럼 존재·기본값, `fetch/save_user_note` 왕복, `delete_all_logs`·`clear_facts` 뒤 메모 보존,
  `apply_fact_patch` update가 user 사실을 바꾸지 않음(기존 `..._update_on_user_fact_keeps_origin...` 테스트를 "내용 불변"으로 수정).
- `tests/db/test_memory.py`: `format_user_note_block`(빈/공백/원문), `fetch_chat_context`가 메모 블록을 사실 블록 앞에 두고
  토글 off면 둘 다 빈 문자열, `build_extract_messages`에 메모 절 포함/생략, `validate_patch`가 user 항목 update를 무시
  (기존 "user도 갱신 가능" 케이스를 반대로), `run_pending_extraction`이 메모를 추출 프롬프트에 싣는 것.
- `tests/manager/test_memory_service.py`: get/save 왕복, 상한 초과·비문자열 거부, CRLF 정규화, 예외 보고.
  `test_manager_app.py`: 라우트 배선 2종.
- `tests/test_web_ui_static.py`: §6 계약.

## 8. 실측 체크리스트

1. 기억 탭에 메모 상자가 보이고 저장 시 System 로그에 "메모 저장 (N자)".
2. 메모에 "사용자의 고양이 이름은 복실이다"를 적고 저장 → 새 대화에서 "내 고양이 이름?" → 복실이.
3. 5턴 대화 뒤 기억 탭에 "복실이" 관련 사실이 **중복 추가되지 않음**.
4. 클라 로그 전체 삭제 → 메모 유지. 추출된 기억 초기화·직접 작성 항목 초기화 → 메모 유지.
5. 2,001자 저장 시 거부 메시지. 브라우저 `textarea`의 `maxlength=2000`이 입력 자체를 막으므로 UI로는
   재현할 수 없다 — API 테스트나 curl로 서버 측 거부를 확인한다.

## 9. 범위 밖

- 메모의 버전 이력·되돌리기.
- 메모를 항목으로 자동 분해.
- 관찰·알림 프롬프트에 메모 주입(사실 블록과 같은 후속 후보).
- 메모 안의 특수 토큰(`<end_of_turn>` 등) 제거 — 저장소 전체 정책과 함께 결정.
