# 대화 세션 — 여러 대화를 두고 오가는 구조 설계 (2026-10-08)

## 1. 배경과 목표

지금 서버는 대화를 `logs` 테이블 한 줄기에 전부 이어 붙인다. 세션이 하나인 것이 아니라 세션이라는 칸막이 자체가
없다. "현재 대화 하나"처럼 보이는 장치는 전역 단일 행 `memoryState(id=1)`의 정수 커서 두 개뿐이다.

- `window_start_log_id`: 대화 맥락 경계. 이 id 다음 행부터 프롬프트 히스토리에 들어간다.
- `last_fact_log_id`: 기억 추출 워터마크.

"새 대화 시작"(보고서 F3)은 로그를 지우지 않고 앞의 경계를 마지막 로그 id로 옮기기만 한다. 그래서 할 수 있는 것은
"지금부터 새로"뿐이고, 이전 대화로 돌아가 거기서 이어 말하는 일은 불가능하다. 클로드·제미나이·ChatGPT처럼 이전
세션을 남겨 두고 새 세션에서 말하다가, 이전 세션으로 돌아가 그 흐름을 이어 가는 구조로 바꾼다.

2026-10-08 조사에서 확인한 사실(변경 비용의 근거):

- 로그를 쓰는 길은 하나다. 일반 채팅·자비스 도구 턴·리얼톡 관찰 발화·알림·외부 트리거·하루 첫 인사 전부
  `Core/server/handlers/common.py`의 `record_log` → `DatabaseManager.insert_log`를 지난다.
- 프롬프트용 히스토리를 읽는 길도 하나다. `Core/memory/facts.py`의 `fetch_chat_context`가
  `fetch_memory_state` → `fetch_logs_after(window_start)`로 읽고, 호출자는 채팅(`handlers/chat.py`)·자비스
  (`Core/jarvis/turn.py`)·기동 워밍업(`Core/server/prefix_warmup.py`, 읽기 전용) 셋이다.
- 기억 항목은 출처 로그 id(`memoryFactSources`)로 묶여 있어 로그 한 줄을 지우면 그 줄에서 나온 추출 기억이
  같이 지워진다(`delete_log`). 세션 단위 삭제도 같은 규칙을 집합으로 적용하면 된다.
- 세션·캐릭터·기기 id 컬럼은 어디에도 없다. 캐릭터를 바꿔도 히스토리는 그대로 이어진다.
- 글래스(`OpenMascotAI_Glass/`, 저장소 추적 제외)는 같은 WS로 `chat`·`notification`을 보내 같은 `logs`에 섞여
  기록되고, 메뉴 "기록 지우기"는 `log_delete_all`이다. `log_query`·`new_conversation`은 쓰지 않는다.

목표: 세션 목록을 두고 **새 세션 만들기 · 이전 세션으로 전환해 이어 말하기 · 이름 바꾸기 · 세션 삭제**를
클라이언트 로그 창과 웹 기억 탭에서 할 수 있게 한다. 기억(사실 항목·메모)은 전 세션 공통이다.

성공 기준

- 로그 창 왼쪽 목록에서 세션을 고르면 그 대화가 보이고, 말을 걸면 캐릭터가 그 세션의 흐름을 이어 답한다.
- 세션 A에서 알려 준 사실을 세션 B에서 물으면 답한다(기억 공통).
- 세션을 지우면 그 세션 로그와 거기서 뽑힌 추출 기억만 사라지고, 직접 작성 기억·메모·다른 세션은 남는다.
- 기존 DB는 이관 뒤 모든 기록이 "이전 대화" 세션 하나로 보이고, 지금 경계가 그 세션의 경계로 유지된다.
- 구버전 클라이언트가 새 서버에 붙어도 기존 동작이 그대로다(응답 필드 추가만).
- 서버 pytest·i18n 게이트·클라 컴파일·EditMode·빌드 전부 통과.

## 2. 확정 결정 사항 (사용자 결정 2026-10-08)

| 결정 | 선택 | 근거 |
|---|---|---|
| 접근 | A. `logs.sessionId` + `sessions` 표 + 현재 세션 포인터 | 요청한 세 가지(보존·새로·이어 말하기) 전부 지원. B(경계 목록만)는 이어 말하기 불가, C(세션별 표/파일)는 기억 출처·백업·내보내기가 다중 처리로 바뀜 |
| 세션 입구 | 로그 창 왼쪽 패널(ChatGPT식) | 트레이 하위 메뉴는 이름·삭제 둘 곳이 없어 결국 로그 창이 또 필요 |
| 삭제 배치 | 목록 우클릭 "이 대화 삭제", 툴바 "전체 삭제"는 지금처럼 모두 삭제 | 문서·웹 DB 탭의 뜻이 그대로라 바꿀 것이 가장 적음 |
| 기억 범위 | 사실 항목·메모는 전 세션 공통 | ChatGPT·Claude의 메모리도 세션과 별개 |
| 선톡·알림·첫 인사 | 기록 시점의 현재 세션에 들어감 | 마스코트는 계속 곁에 있는 존재 — "지금 열린 대화"가 자연스럽다 |
| 캐릭터 | 세션은 캐릭터와 무관 | 지금도 히스토리가 캐릭터별로 나뉘지 않는다. 범위 밖 |
| 제목 | 첫 사용자 말 24자 자동, 손으로 변경 가능 | LLM 제목 생성은 슬롯을 더 쓰므로 하지 않음 |
| 로그 창 "+ 새 대화" | 확인 카드 없이 바로 | 되돌릴 수 있는 동작이 됐다 |
| 트레이·우클릭 "새 대화 시작" | 확인 카드 유지, 문구만 변경 | 자리 잡은 동선. 카드 삭제는 베이커까지 손대야 해 이득이 없다 |
| 이름 바꾸기 | 목록 행이 입력칸으로 바뀜(Enter 확정, 포커스 잃으면 취소) | 팝업 하나 덜 만든다 |
| 빈 세션 | 현재 세션에 로그가 없으면 "새 대화 시작"은 새로 만들지 않음 | 빈 세션 양산 방지 |
| 세션 전환 처리 | 로그 op와 같은 배선(`ws_loop.HANDLERS`, 연결 큐). 진행 중 턴은 시작 때 세션에 기록 | 리더가 즉답하는 op는 ping·monitoring·tool_result·chat_cancel뿐이고 `log_query`도 큐를 거친다(2026-10-08 코드 확인). 턴은 시작 때 세션을 들고 끝까지 간다(§4-2) |
| 글래스 | 수정 없음 | 별도 프로젝트. "기록 지우기"가 전체 삭제인 점은 후속 |

## 3. 데이터 모델 (`Core/db/sql_schema.py`)

### 3-1. 새 테이블 `sessions`

```python
"sessions": {
    "columns": {
        "id": "INTEGER PRIMARY KEY AUTOINCREMENT",
        "title": "TEXT NOT NULL DEFAULT ''",          # 비면 첫 사용자 말로 자동(§4-3). 화면은 "새 대화"로 대체
        "created_at": "TEXT",                         # 만든 때(로컬 시간 문자열, 다른 표와 같은 규칙)
        "updated_at": "TEXT",                         # 마지막 로그 기록 때 — 목록 정렬 기준(내림차순)
        "window_start_log_id": "INTEGER NOT NULL DEFAULT 0",   # 그 세션의 대화 맥락 경계(앞으로만 움직인다)
    },
},
```

### 3-2. 기존 테이블 변경

| 테이블 | 변경 |
|---|---|
| `logs` | `sessionId INTEGER` 추가. 모든 행이 세션 하나에 속한다(이관 뒤 NULL 없음). 인덱스 `idx_logs_session ON logs(sessionId, userTime DESC, id DESC)` 추가(`_INDEX_SQL`) — `query_logs`의 세션 조건과 최신순 정렬을 한 인덱스로 받는다 |
| `memoryState` | `current_session_id INTEGER DEFAULT 0` 추가. `window_start_log_id`는 `sessions`로 옮기고 `REMOVED_COLUMNS["memoryState"]`에 넣어 떨어뜨린다(진실은 한 곳) |
| 시드 | `_SEED_SQL`의 memoryState 시드를 `(id, last_fact_log_id, current_session_id) VALUES (1, 0, 0)`으로 |
| 백업 | `Core/manager/db_backup.py`의 `_REQUIRED_TABLES`에는 넣지 **않는다** — 그 목록은 복원 때 존재를 요구하는 표라 넣으면 세션 이전 백업을 복원할 수 없다. 복원 뒤 `ensure_schema`가 표를 만들고 이관한다 |

### 3-3. 이관 (`ensure_schema` 안, 멱등, 같은 트랜잭션)

`_migrate_summary_bullets`와 같은 자리·같은 방식이다. 테이블 루프에서 `memoryState`에 아직 `window_start_log_id`가
있으면 값을 읽어 둔 뒤(`legacy_window_start`) DROP하고, 루프가 끝난 뒤 `_migrate_sessions(conn, legacy_window_start)`가
돈다.

1. `SELECT COUNT(*) FROM sessions`가 0이면 세션을 하나 만든다: `title` = 가장 오래된 관찰 아닌 사용자 말을 §4-3 자동 제목
   규칙으로 자른 것(없으면 ''), `created_at = COALESCE(MIN(logs.userTime), now)`, `updated_at = COALESCE(MAX(logs.assistantTime), now)`,
   `window_start_log_id = legacy_window_start or 0`. 새 DB(로그 없음)에서도 만든다 — 현재 세션은 항상 존재한다.
   (제목을 채우는 이유: 비워 두면 업그레이드 뒤 처음 보내는 말이 옛 기록 전체의 제목이 된다. db 층은 관찰 표식 상수를
   복제해 쓰고 테스트가 `facts.BACKGROUND_EVENT_USER`와 같은지 본다.)
2. `UPDATE logs SET sessionId = <그 id> WHERE sessionId IS NULL OR sessionId NOT IN (SELECT id FROM sessions)` — 기존 기록
   전체가 "이전 대화" 세션 하나가 된다(없는 세션을 가리키는 행도 함께 — DB 브라우저로 고친 값의 복구).
   서버는 과거의 "새 대화 시작" 지점을 기억하지 않으므로 과거를 여러 세션으로 되살리지는 못한다.
3. `UPDATE memoryState SET current_session_id = <그 id> WHERE id = 1 AND COALESCE(current_session_id, 0) = 0`.

보고(`report["migrated"]`)에 "대화 세션 이관: 로그 N건 → 세션 <그 id>" 한 줄을 남긴다(세션을 새로 만들고 로그를 옮겼을 때만). `PRAGMA user_version`은 올리지 않는다
(값 마이그레이션이 아니라 스키마 이관이고, 멱등 조건이 스스로 선다).

### 3-4. 현재 세션 보장

`current_session_id`가 존재하지 않는 세션을 가리키면(DB 브라우저로 행을 지운 경우 등) 쓰기·읽기 경로가 깨지면 안 된다.
`Core/db/sql_sessions.py`(새 믹스인 `SessionsMixin`)에 `_ensure_current_session(cur) -> int`를 두고, 같은 커서·같은
트랜잭션 안에서 "현재 세션 id가 유효하면 그대로, 아니면 가장 최근 세션(`updated_at DESC, id DESC`)으로, 그것도 없으면
빈 세션을 만들어 현재로" 한다. `fetch_memory_state`·`insert_log`(세션 미지정 시)·`list_sessions`가 부른다.

## 4. 서버 동작

### 4-1. DB 메서드 (`Core/db/sql.py`·`sql_memory.py`·새 `sql_sessions.py`)

세션은 **명시 인자**로 받는다. 숨은 "현재" 상태에 기대는 메서드는 `fetch_memory_state`와 세션 미지정 `insert_log`뿐이다.

| 메서드 | 변경 |
|---|---|
| `fetch_memory_state()` | `{current_session_id, window_start_log_id(현재 세션의), last_fact_log_id}`. `_MEMORY_STATE_DEFAULT`도 같은 세 키 |
| `update_memory_window_start(log_id, session_id)` | `UPDATE sessions SET window_start_log_id = MAX(window_start_log_id, ?) WHERE id = ?` — None이면 현재 세션, 없는 세션이면 아무것도 바꾸지 않는다(다른 세션 경계를 가리지 않게) |
| `fetch_logs_after(log_id, session_id)` | `WHERE sessionId = ? AND id > ? AND assistant != ''` |
| `insert_log(..., session_id=None, title_hint=None)` | None이면 `_ensure_current_session`. 같은 트랜잭션에서 `sessions.updated_at` 갱신, `title_hint`가 비어 있지 않고 세션 제목이 비어 있으면 제목으로(§4-3). DB 층은 관찰 표식 상수를 모른다 — 힌트는 호출자(`record_log`)가 만든다 |
| `get_log(log_id)` / `query_logs(..., session_id)` | SELECT에 `sessionId AS session_id` 추가. `query_logs`는 `WHERE sessionId = ?`를 검색 조건과 AND |
| `fetch_logs_for_export(..., session_id=None)` | None이면 전체(지금처럼), 아니면 그 세션만. SELECT에 `session_id` 추가 |
| `delete_log(log_id)` | 그대로 |
| `delete_all_logs()` | logs·extracted 사실·출처·**sessions 전부** 삭제 → 빈 세션 하나 생성 → `current_session_id`로, `last_fact_log_id = 0` |
| `start_new_conversation()` | 현재 세션에 로그가 0건이면 `{session_id: 현재, created: False, boundary_log_id: MAX(id) or 0}`. 아니면 세션 생성 → 현재로, `created: True`. `boundary_log_id`는 호환용(그 시점 `MAX(logs.id)`) |
| `list_sessions()` | `[{id, title, created_at, updated_at, count}]` `updated_at DESC, id DESC`. `count`는 그 세션 로그 행 수(관찰 행 포함). 함께 `current_session_id` 반환 |
| `switch_session(session_id)` | 존재하면 `current_session_id` 갱신 후 True, 없으면 False |
| `rename_session(session_id, title)` | 정제된 제목 저장(정제는 서비스가, §4-3). 없으면 False. `updated_at`은 건드리지 않는다 |
| `delete_session(session_id)` | 한 트랜잭션: `DELETE FROM memoryFacts WHERE origin='extracted' AND id IN (SELECT fact_id FROM memoryFactSources WHERE log_id IN (SELECT id FROM logs WHERE sessionId=?))` → `DELETE FROM memoryFactSources WHERE log_id IN (...)` → `_purge_orphan_sources` → `DELETE FROM logs WHERE sessionId=?` → `DELETE FROM sessions WHERE id=?` → 현재였으면 `_ensure_current_session`. 시작 전 `auto_backup.before_destructive("delete-session")`(reason 문자열 — docstring의 이유 목록에 추가). 없는 id면 아무것도 바꾸지 않고(백업도 없이) ok False. 반환 `{ok, current_session_id, deleted_logs, deleted_facts}` |
| `fetch_logs_for_extraction(after_id, limit)` | SELECT에 `sessionId` 추가(자르기는 추출기가, §4-4) |
| `fetch_log_before(log_id, session_id)` | `WHERE id < ? AND sessionId = ?` |
| `apply_fact_patch(...)` | 출처 로그 존재 가드(§4-4) |

### 4-2. 턴과 세션 고정

- `fetch_chat_context`는 `state["current_session_id"]`로 히스토리를 읽고, `view_info`(dict)가 주어지면
  `view_info["session_id"]`에 그 id를 넣는다. 채팅(`handlers/chat.py`)·자비스(`jarvis/turn.py`)는 이 값을
  `record_log(..., session_id=...)`까지 넘긴다. 답하는 도중 세션이 바뀌어도 **그 턴의 기록은 시작 때 세션**에 남고,
  다음 턴부터 새 세션이다. 트리밍 경계 이동(`update_memory_window_start`)도 같은 id로 한다.
- 관찰 발화(`observe/handler.py`)·알림·외부 트리거·첫 인사(`observe/notification.py`)는 `record_log`에 세션을 주지 않는다
  → 기록 시점의 현재 세션. 채팅은 스트리밍·단발(`chat_support._finalize_chat`) 둘 다 턴 시작 때 세션을 넘긴다.
- 기동 프리픽스 워밍업(`prefix_warmup.py`, `persist=False`)은 현재 세션을 읽는다. 전환 뒤 첫 턴은 프리픽스가 맞지 않아
  다시 평가되는데, 지금의 "새 대화 시작" 뒤 첫 턴과 같다.
- 세션 전환·이름·삭제·목록 op는 로그 op와 같은 배선이다(`ws_loop.HANDLERS` — 연결 큐를 거치므로 진행 중 턴 뒤에 처리된다.
  리더가 즉답하는 op는 ping·monitoring·tool_result·chat_cancel뿐이다). `new_conversation`도 지금처럼 큐를 거친다.

### 4-3. 제목 규칙 (`Core/memory/session_service.py`, 순수 함수)

- 자동 제목 `auto_title(user_text)`: 제어 문자(C0·DEL) 제거, 줄바꿈·연속 공백을 공백 하나로, 앞뒤 공백 제거, 앞 24자. 결과가 비면 제목을 채우지
  않는다(그림만 보낸 턴 등 — 다음 사용자 말이 채운다). `record_log`가 user가 관찰 표식(`memory.BACKGROUND_EVENT_USER`)이
  아닐 때만 `title_hint = auto_title(user)`를 만들어 `insert_log`에 넘긴다. 관찰·알림 행은 힌트가 None이라 제목을 채우지 않는다.
- 손 제목 `clean_title(title)`: 문자열이 아니면 거부, 제어 문자(C0·DEL) 제거, 줄바꿈→공백, strip, 1~40자(초과는 거부 — 사용자가 알아야 한다).
  세션 id 인자는 양의 64비트 정수만 받는다(bool·실수·문자열·SQLite INTEGER 범위 밖은 거부).
- 자동 제목은 **제목이 비어 있을 때만** 채운다. 손으로 바꾼 제목은 덮지 않는다.
- 화면 표시: 제목이 비면 "새 대화"(클라 `Loc.T`, 웹 `t()`).

### 4-4. 기억과의 관계 (`Core/memory/facts.py`·`extract.py`·`service.py`)

**노출 규칙.** `select_visible_facts(facts, window_start_log_id, window_log_ids=None)`:
사실은 `origin == "user"`이거나 출처가 없으면 노출, 아니면 **출처 로그 중 하나라도 `id > window_start_log_id`이고
`window_log_ids`에 들어 있으면 숨김**. `window_log_ids=None`이면 종전 규칙(모든 출처를 한 줄기로 봄 — 기존 테스트 호환).

- `fetch_chat_context`: `window_log_ids = {p["id"] for p in pairs}`(그 턴에 이미 읽은 현재 세션 창 안 쌍 — 추가 조회 없음).
  `_assemble_memory_block`과 `view_info["memory_block_for"]`(가드가 시작점을 옮길 때)에도 같은 집합을 넘긴다.
- `service.list_facts`(웹 기억 탭 `visible`): `db.fetch_logs_after(state["window_start_log_id"], state["current_session_id"])`의
  id 집합으로 같은 함수를 부른다.
- 효과: 이전 세션으로 돌아가면 그 세션에서 뽑힌 사실은 원문이 창 안에 있으므로 숨고, 다른 세션에서 뽑힌 사실은 계속
  보인다. 지금 세션에서는 그 반대다. 평상시 턴에서 system이 바뀌지 않는 성질(KV 캐시 프리픽스)은 그대로다.

**뷰 시작점.** `_pinned_view`의 키 문자열에 세션 id를 붙인다(`f"...:s{session_id}"`). 세션이 바뀌면 다른 키라 새로 잡고,
지난 세션의 시작점은 LRU(`VIEW_ANCHOR_SLOTS` = 16 — 세션 × 모드 키)에 남았다가 밀려난다. `_anchor_valid`는 그대로다.

**추출 배치.** `run_pending_extraction`은 `fetch_logs_for_extraction` 결과를 **첫 행의 세션이 바뀌는 지점에서 자른다**
(`rows = rows[:k]`, k = 세션이 달라지는 첫 인덱스). 워터마크는 자른 뒤의 마지막 행 id. 다른 세션의 쌍은 다음 배치에서
이어진다. 관찰 행만인 배치 건너뛰기(`MEMORY_SKIP_BATCH_LIMIT`)는 그대로다. 세션을 자주 오가면 배치가 짧아져 LLM 호출이
늘 수 있다 — 허용한다. lead-in(`_attach_lead_ins`)의 `fetch_log_before`는 같은 세션 안에서만 찾는다.

**추출 중 세션 삭제 가드.** `apply_fact_patch`는 CAS 모드(`expected_watermark`가 주어진 추출기 경로)에서 출처를 넣기 전에
`source_log_ids`가 전부 `logs`에 아직 있는지 확인하고(`SELECT COUNT(*) FROM logs WHERE id IN (...)`), 하나라도 없으면 롤백·False.
`expected_watermark=None`(테스트·기억 도구 — 빈 출처)이면 검사하지 않는다. 워터마크 CAS 실패와 같은 취급이다
(호출부는 실패로 세지 않고 패치만 버린다). "세션을 지우면 거기서 나온 기억도 지워진다"는 약속을 LLM 호출 중의 삭제에도
지키기 위해서다. 워터마크는 세션 삭제로 되돌리지 않는다(id는 전역 단조 — 지워진 구간은 그냥 건너뛴다).

### 4-5. 서비스 층 (`Core/memory/session_service.py`, 새 모듈)

WS 핸들러와 관리 라우트가 같이 쓰는 동기 함수. `memory/service.py`와 같은 관례(실패는 `{ok: False, error[, error_i18n]}`,
예외를 내지 않음, `DatabaseManager`는 함수 안에서 임포트).

| 함수 | 반환 |
|---|---|
| `list_sessions()` | `{ok, error, current_session_id, sessions:[{id, title, created_at, updated_at, count}]}` |
| `new_session()` | `{ok, error, session_id, created, boundary_log_id}` — `memory/service.start_new_conversation`은 이 함수를 부르도록 바꾼다(응답 키 유지 + `session_id`·`created` 추가) |
| `switch_session(session_id)` | `{ok, error, session_id}` |
| `rename_session(session_id, title)` | `{ok, error, title}` |
| `delete_session(session_id)` | `{ok, error, current_session_id, deleted_logs, deleted_facts}` |

## 5. 프로토콜

### 5-1. 메인 서버 WS (`Core/server/handlers/sessions.py` 새 모듈, `ws_loop.HANDLERS`에 배선)

로그 op와 같은 규칙: `request_id`는 `common.echo_request_id`로 에코, DB 실패여도 반드시 응답, 연결 큐를 거쳐 진행 중 턴 뒤에
응답(로그 op와 같다 — 즉시가 아니다). 실패면 `error`에 사유(ok면 null), int 필드는 0, 문자열 필드는 ""(클라 JsonUtility가 null을 못 가른다).

| 요청 | 응답 |
|---|---|
| `session_list` {request_id} | `session_list_result` {request_id, ok, current_session_id, sessions:[{id, title, created_at, updated_at, count}], error} |
| `session_switch` {request_id, session_id} | `session_switch_result` {request_id, ok, session_id, error} |
| `session_rename` {request_id, session_id, title} | `session_rename_result` {request_id, ok, title, error} |
| `session_delete` {request_id, session_id} | `session_delete_result` {request_id, ok, current_session_id, error} |

기존 op의 변화(필드 추가만, 응답 모양은 바꾸지 않는다):

- `new_conversation` → `new_conversation_result` {request_id, ok, boundary_log_id, **session_id, created**}.
- `log_query`: 항상 **현재 세션**만 돌려준다(검색 q도 그 안에서). 응답에 **`session_id`** 추가.
  `window_start_log_id`는 현재 세션의 경계(`_session_state`가 `fetch_memory_state`에서 세션 id와 경계를 함께 읽는다).
- `log_added` 푸시: `log`에 **`session_id`** 추가(`get_log`가 싣는다).

### 5-2. 관리 서버 HTTP (`Core/manager/routes/sessions.py` 새 모듈, `routes/__init__.py ALL_BUILDERS`에 등록)

| 라우트 | 하는 일 |
|---|---|
| `GET /api/sessions` | `list_sessions()` |
| `POST /api/sessions` | `new_session()`. 기존 `POST /api/memory/new-conversation`은 같은 함수를 부르는 별칭으로 유지 |
| `POST /api/sessions/{id}/switch` | `switch_session` |
| `PUT /api/sessions/{id}` {title} | `rename_session` |
| `DELETE /api/sessions/{id}` | `delete_session` |
| `GET /api/logs/export?...&session=<id>` | 선택 인자. 없으면 전체(지금처럼). 숫자가 아니거나 없는 세션이면 400 `bad_session` |

`/health`에는 아무것도 더하지 않는다. 구버전 서버 판정은 클라의 타임아웃으로 한다(§6-5).

## 6. 클라이언트

### 6-1. 씬 — `Editor/LogSessionPaneBaker.cs` (새 베이커, 멱등, `Bake`/`Verify` 메뉴·`-executeMethod`)

`LogToolbarBaker`와 같은 방식·같은 검증 수준이다. `MainScene`의 `GUI/TotalCanvas/LogPanel`에 다음을 굽는다.

```
┌────────────┬──────────────────────────────────┐
│ [+ 새 대화] │ 대화만 보기  [검색        ] 전체 삭제 │   ← ToolBar (offsetMin.x += 176 + 8)
├────────────┼──────────────────────────────────┤
│ ● 게임 추천  │  (사용자) 안녕                   │   ← ChatScroll (offsetMin.x += 176 + 8)
│   오늘 14:02│         (캐릭터) 응 안녕!        │
│   일정 상담  │  ── 여기부터 기억하는 대화 ──     │
│   10/07 · 12│  (사용자) 내일 뭐 하지             │
│   이전 대화  │         (캐릭터) 음, 글쎄…        │
│   10/02 · 340│                                  │
└────────────┴──────────────────────────────────┘
  SessionPane (폭 176, 왼쪽 앵커·세로 스트레치, 위는 ToolBar 위와 같은 높이, 아래는 ChatScroll 아래와 같은 높이)
```

- `LogPanel/SessionPane`: `anchorMin (0,0)`, `anchorMax (0,1)`, 폭 `PaneWidth = 176`, 왼쪽 여백 `EdgeInset = 12`(툴바와 같은 값).
  - `NewButton`: `ToolBar/AllDeleteButton`을 씬 인스턴스째 복제·언팩(스킨 공유), 라벨 "+ 새 대화", 영속 onClick 제거, 위쪽에
    툴바 항목 높이(28)로.
  - `SessionScroll`: `ChatScroll`을 복제·언팩(ScrollRect·Viewport·Content VLG 구조 공유), 자식 행 없음, 영속 이벤트 제거,
    버튼 아래 8px부터 패널 바닥까지.
  - `Divider`: 패널 오른쪽 가장자리의 1px `Image`(`UiTheme.SurfaceBorder`), raycast 꺼짐.
- `ToolBar`·`ChatScroll`의 `offsetMin.x`를 `EdgeInset + PaneWidth + PaneGap(8)`만큼 늘린다. 툴바 자식 3개(대화만 보기·검색·전체
  삭제)와 그 규칙은 그대로다(`LogToolbarBaker.Verify`가 계속 통과해야 한다).
- 창 최소 폭: 씬의 `DraggableWindow.MinSize.x`와 `WindowResizeGrip.MinSize.x`(둘 다 560)를 **툴바가 밀린 만큼** 늘린다(하한 744 = 560 + 176 + 8). 베이커가 첫 베이크 때 "밀린 폭"을 재서 더하므로 `LogToolbarBaker.Verify`의 최소 폭 계산은 전과 같다(2026-10-08 2부 계획).
- `SelfCheck`: 패널 앵커·폭·여백, 버튼·스크롤이 패널 안, 툴바·채팅 영역 왼쪽이 패널 오른쪽 + 간격, 최소 창 폭, 영속 이벤트
  없음, 폰트 크기 토큰(`UiTheme.FontSmall`). 실패면 예외(저장 안 함).
- 베이크 뒤 `LogToolbarBaker.Verify`도 함께 돌려 두 베이커가 서로를 깨지 않았는지 본다.

### 6-2. 런타임 — 행과 상태

- `GUI/Log/SessionRowBuilder.cs`(새, `ChatRowBuilder`와 같은 코드 생성 방식): 행 높이 44, 제목(`FontSmall`, `TextPrimary`, 한 줄
  Ellipsis) + 보조 줄(`FontCaption`, `TextSecondary`, "시각 · 건수"). 현재 세션은 배경 `UiTheme.AccentPressed`, 나머지는 투명.
  행 루트에 `SessionRowId`(세션 id)와 투명 `Image`(raycastTarget) + `Button`(클릭=전환). 이름 바꾸기는
  `BeginRename(row, template, …)`이 툴바 검색 칸(`SearchField` — 스킨·캐럿·Text Area를 가진 `TMP_InputField`)을 런타임에 복제해 제목 TMP
  자리에 올린다(한 줄, 40자, 서식 끔, 안내 문구 비움; 처음부터 만드는 입력칸은 TMP 구조가 깨지기 쉽다) — Enter(onSubmit 또는
  원시 키 폴링, 검색 칸과 같은 이유)로 확정, `onDeselect`·포커스 상실로 취소.
- `GUI/Log/LogController.Sessions.cs`(새 partial): 패널 배선(`BindSessionPane(pane)` — `WireLogWindow`가 부른다), 목록 읽기
  (`LoadSessions`), 전환·새로·이름·삭제 요청과 결과 반영, 우클릭 컨텍스트 메뉴("이름 바꾸기" / "이 대화 삭제" — 기존
  `Update`의 레이캐스트 경로에서 `SessionRowId`를 만나면), 패널 잠금(`CanvasGroup.interactable=false`, 응답 또는 타임아웃까지).
  - 열 때: `LoadFromServer()`와 함께 `LoadSessions()`. 닫을 때 행 제거·상태 초기화. 재연결(`ReloadIfOpen`)도 둘 다. 검색(`Search`)은 로그만
    다시 읽는다. 실패 안내는 `ErrorCharacterAction`의 새 코드 1005(전환)·1006(이름)·1007(삭제)로(1003/1004는 로그 삭제 문구).
  - 전환 ok → `_currentSessionId` 갱신, `LoadFromServer()`, 강조 이동. 실패 → 기존 오류 모션(`ErrorCharacterAction`).
  - "+ 새 대화" → `ServerClient.RequestNewConversation`(트레이와 같은 경로, 카드 없음). `Started` → 목록·로그 다시 읽기.
    `created=false`면 말풍선 "이미 새 대화예요"(트레이 경로도 같은 문구).
  - 삭제 → 기존 확인 카드(`AllDeleteAlert`)를 `LogDeletePrompt`의 새 모드 `DeleteSession(id)` 문구("이 대화와 거기서 추출한 기억이
    지워지며 되돌릴 수 없습니다")로 → `session_delete` → ok면 목록 다시 읽기, 응답의 `current_session_id`가 바뀌었으면
    `LoadFromServer()`.
  - `log_added` 푸시: `session_id`가 있고 보고 있는 세션과 다르면 붙이지 않는다. 같으면 붙이고, 현재 세션 행을 맨 위로 올리며
    보조 줄(시각·건수)을 갱신한다. 현재 세션 제목이 비어 있었으면 목록을 다시 읽는다(서버가 채운 자동 제목 반영).
- `Server/ServerClient.SessionRpc.cs`(새 partial): `RequestSessionList/Switch/Rename/Delete` — 로그 RPC와 같은
  `RegisterPending`(10초 타임아웃, 끊김 시 일괄 실패). `LogRpcClient` 래퍼에도 같은 이름의 메서드를 더한다.
- `Server/WirePayloads.cs`: `SessionListPayload`·`SessionSwitchPayload`·`SessionRenamePayload`·`SessionDeletePayload`·
  `SessionData`·`SessionListResult`·`SessionOpResult`. `LogData`에 `int session_id`(구 서버는 0). `NewConversationResult`에
  `int session_id`, `bool created`(구 서버는 0/false — 클라는 `created` 없음을 true로 본다: 원문 JSON에 키가 있을 때만 false 판정).
- 트레이·우클릭 "새 대화 시작": 흐름 그대로. 카드 문구는 `Server/Protocol/NewConversationRequest`의 상수(`ConfirmBody` 등)를
  `ServerFeatureUiBaker`가 구웠고 씬 번역기가 번역하므로, 상수를 "지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든
  돌아올 수 있어요."로 바꾸고 **새 `Editor/NewConversationCardBaker`**(카드 본문 문구만 다시 굽는다)를 돌린다 — `ServerFeatureUiBaker`는
  2026-10-07 설정 탭 재정리 뒤 Bake 금지(보관용)라 `Verify`만 게이트로 쓴다. 결과 안내는 같은 클래스의 `Notice(outcome)`가 만든다 — `NewConversationOutcome`에
  `AlreadyNew`(응답 `created=false`)를 더해 "이미 새 대화예요", `Started`는 "새 대화를 시작했어요"로.

### 6-3. 순수 로직 (`Server.Protocol` asmdef, EditMode 테스트)

- `Server/Protocol/SessionListView.cs`(새): `Sort(sessions)`(updated_at 내림차순, 같으면 id 내림차순), `DisplayTitle(title)`
  (비면 "새 대화"), `TimeLabel(updated_at, now)`(오늘이면 "HH:mm", 올해면 "M/d", 그 외 "yyyy-MM-dd", 파싱 실패면 빈 문자열),
  `Caption(updated_at, count, now)`("14:02 · 12"), `Touch(list, id, time)`(푸시 뒤 행을 맨 위로·건수+1).
- `Server/Protocol/LogLiveView.cs`: `ShouldAppend(knownIds, id, sessionId, currentSessionId)` 오버로드 — 둘 다 0보다 크고 다르면 false.
- `Server/Protocol/SessionListView.cs`의 `SessionSupportProbe`(순수): `Sent()`·`LogQueryArrived(now)`·`Answered()`·`IsUnsupported(now)` — §6-5의
  순서 규칙을 시각으로 판정한다. `NewConversationRequest.ParseCreated(json)`: 원문 JSON에 `"created"` 키가 있고 값이 false일 때만 false.
- `NewConversationRequest.OutcomeFor(ok, created)`: `created` 판정은 원문 JSON에 `"created"` 키가 있을 때만(없으면 true) —
  `LogWindowMarker.ParseWindowStart`와 같은 이유(JsonUtility는 없음과 false를 가르지 못한다). `ok && !created` → `AlreadyNew`.

### 6-4. 문구(i18n)

새 한국어 문구는 전부 `Loc.T`/`Loc.F`로 감싸고 en 표를 채운다. 베이커가 굽는 라벨("+ 새 대화")은 `LogToolbarBaker.FilterLabel`처럼
상수(`// loc-key`)로 둔다. 게이트: 저장소 루트 `python -m pytest scripts/i18n`.

### 6-5. 구버전 서버

구버전 서버는 모르는 op를 조용히 버린다(`ws_loop._reader`). 세션 op는 로그 op처럼 연결 큐를 거치므로 턴이 도는 동안은 새 서버도
수십 초 늦게 답할 수 있어, 고정 10초 타임아웃만으로 "구버전"을 가르면 오판한다. 판정은 **순서**로 한다: 로그 창을 열 때
`log_query`와 `session_list`를 같이 보내면 같은 큐를 지나므로, `log_query_result`가 왔는데 `session_list_result`가 그 뒤 2초 안에
안 오면 구버전으로 본다(그때만 패널에 안내 한 줄 "이 서버는 대화 목록을 지원하지 않아요"를 보이고 `NewButton`을 숨긴다). `session_list`의
10초 RPC 타임아웃은 "구버전"이 아니라 "대화 목록을 읽지 못했어요" 안내로 끝낸다(긴 턴 뒤에 둘 다 늦는 경우를 오판하지 않게 — 2부 계획).
늦게라도 `session_list_result`가 오면 판정을 되돌려 목록을 보인다. 로그 목록·검색·삭제·트레이 "새 대화 시작"은 지금과 같다. `/health` 확장은 하지 않는다(서버와 클라는
함께 갱신된다).

## 7. 웹 관리 UI (`Ui/web/js/tabs/`)

- **기억 탭 `memory.js` — "대화 세션" 카드**(기존 [새 대화 시작] 버튼은 이 카드 위로): 표(제목 · 마지막 활동 · 건수 · 상태
  "현재"), 행마다 [전환] [이름] [삭제]. 이름은 브라우저 `prompt()`(현재 제목을 기본값으로, 취소·빈 값이면 아무것도 안 함)로,
  삭제는 `confirm()` 한 번에 "이 대화와 거기서 추출한 기억이 지워집니다"를 넣는다. 편집 중(`editingId !== null`)이면 막는다(기존 규칙). 결과 뒤 `refresh()`.
  `window_start_log_id` 표시 문구는 "현재 대화의 경계"로 뜻을 맞춘다.
- **DB 탭 `sql.js`**: [대화 로그 초기화]는 그대로(전체). **DB 브라우저**(`db_service._BROWSE_DELETE_GUIDE`)에
  `"sessions": "[기억] 탭의 대화 세션 카드를 사용하세요"` 추가(행 삭제 금지 유지 — `_BROWSE_DELETABLE`은 `logs`만).
- **내보내기 `sql/chat_export.js`**: 형식 옆에 세션 드롭다운("전체" + `GET /api/sessions` 목록, 표시는 `DisplayTitle`과 같은 규칙).
  고른 값은 `session` 인자로. 안내 문구에 "전체를 고르면 여러 대화가 시간순으로 섞여 나옵니다" 한 줄 추가. JSON 행에 `session_id`
  추가(`Core/manager/chat_export.py`), md/txt는 그대로.
- 새 문구는 `t()`로, 서버가 보내는 문구는 `ui_str`/`ui_text`로(`Core/runtime/ui_text.py`). `Ui/web/i18n/en.json` 보충.

## 8. 문서 (ko/en 둘 다)

| 문서 | 바꾸는 곳 |
|---|---|
| `docs/manual/{ko,en}/client/guide.md` | 트레이 표의 "새 대화 시작" 뜻, §새 대화 시작 문단(지금 대화는 목록에 남고 새 대화·언제든 돌아올 수 있음·"이미 새 대화예요"), 로그 창 절에 왼쪽 목록(클릭 전환·우클릭 이름/삭제·"+ 새 대화"·구버전 서버 안내), 경계선 문단(세션 안에서 그대로) |
| `docs/manual/{ko,en}/server/memory.md` | "새 대화 시작" 절 → "대화 세션" 절: 세션이 무엇인지, 기억은 공통·숨김 규칙, 웹 카드 사용법, 세션 삭제가 지우는 것 |
| `docs/manual/{ko,en}/faq.md` | "주제를 바꿔 새로 시작" 답에 돌아가기 추가 |
| `docs/manual/{ko,en}/privacy.md` | 데이터 표에 `sessions` 추가 |
| `docs/manual/{ko,en}/server/maintenance.md` | 자동 백업 설명에 세션 삭제 직전 스냅샷(`-delete-session`) 추가 |
| `docs/manual/{ko,en}/images/client/log.png` | 새 진단 인자 `-logwindow`(`UiRuntimeBootstrap.DebugArgs`, `-settingstab` 계열)로 스크래치에 무인 캡처. 실제 대화 내용이 찍히므로 설명서 이미지 교체는 사용자 확인 뒤(2부 계획 Task 5) |

## 9. 호환과 오류 처리

| 상황 | 처리 |
|---|---|
| 구 클라 + 새 서버 | `new_conversation`·`log_query`·`log_added`는 필드 추가뿐 → 그대로 동작. 구 클라는 항상 현재 세션을 본다 |
| 새 클라 + 구 서버 | §6-5 |
| 글래스 | 수정 없음. 현재 세션에 기록된다. "기록 지우기" = 전체 삭제는 그대로(글래스 프로젝트 후속 항목으로 기록) |
| 답하는 도중 전환 | 그 턴은 시작 때 세션에 기록(§4-2) |
| 웹(관리 서버, 다른 프로세스)에서 전환·삭제 | 메인 서버는 턴마다 DB를 읽으므로 다음 턴부터 반영. 클라 로그 창은 열려 있어도 모른다 — 다음에 열거나 재연결하면 맞는다(지금 "새 대화 시작"과 같은 한계) |
| 추출 중 세션 삭제 | 출처 존재 가드로 패치 폐기(§4-4) |
| 현재 세션 행이 DB에서 사라짐 | `_ensure_current_session`이 복구(§3-4) |
| 없는 세션 id·DB 실패 | ok=false 응답(WS·HTTP 모두), 클라는 기존 오류 모션, 웹은 `log-error` |
| 세션 삭제 뒤 뷰 시작점 | 키가 세션별이라 지워진 세션의 시작점은 쓰이지 않는다. 같은 id가 재사용되지 않는다(AUTOINCREMENT) |
| 동시 요청(전환 중 전환) | 마지막 요청이 이긴다. 클라는 응답 전까지 패널을 잠가 겹치지 않게 한다 |

## 10. 테스트와 게이트

**서버 pytest** (`OpenMascotAI_Server/`, 기존 격리 픽스처 사용)

- `tests/db/test_sql_sessions.py`(새): 스키마(표·컬럼·인덱스·시드)·구 DB 이관(v2 모양 DB를 직접 만들어 `ensure_schema` — 로그 전부
  세션 1, 경계 복사, 옛 컬럼 DROP, 재실행 멱등)·새 DB에도 세션 1·`insert_log` 세션 지정/미지정·자동 제목(24자, 관찰 행·빈 말 제외,
  손 제목 보존)·`updated_at` 갱신·`list_sessions` 정렬·`switch`·`rename`·`delete_session`(기억·출처 정리, 현재 대체, 마지막
  세션 삭제 시 빈 세션 생성, 백업 호출)·`delete_all_logs` 리셋·`start_new_conversation` 빈 세션 재사용·`_ensure_current_session` 복구.
- `tests/memory/`: `select_visible_facts` 창 안 집합 규칙·`fetch_chat_context` 세션별 히스토리와 `view_info["session_id"]`·뷰 앵커
  세션 키·추출 배치 세션 절단·lead-in 세션 제한·`apply_fact_patch` 출처 존재 가드·`service.list_facts` visible.
- `tests/server/test_ws_sessions.py`(새): op 4종 응답 모양·DB 실패 응답·`HANDLERS` 배선·`log_query`의 `session_id`와 세션 한정 검색·
  `log_added`의 `session_id`·`record_log(session_id=...)` 고정·`new_conversation_result`의 `session_id`/`created`.
  `test_ws_new_conversation.py`의 `fetch_memory_state` 비교는 세 키로 갱신.
- `tests/manager/`: 라우트 5종·별칭·내보내기 `session` 필터와 `bad_session`·JSON `session_id`·DB 브라우저 `sessions` 삭제 금지 안내.
- 기존 테스트 중 `fetch_memory_state`·`query_logs`·`get_log` 모양을 비교하는 것은 갱신한다.

**i18n 게이트**: 저장소 루트 `python -m pytest scripts/i18n`.

**클라이언트**: 배치 컴파일 `error CS` 0, EditMode(`SessionListViewTests`·`LogLiveViewTests` 확장·`NewConversationRequest` created 판정),
베이커 `LogSessionPaneBaker.Verify` + `LogToolbarBaker.Verify`, `PlayerBuild.Win64`.

**무인 실측**: 스크래치 복사본에 실DB 사본을 넣어 이관 로그 확인, 로그 창 스크린샷(`-logFile`, 요령 메모 참고).

**PlayMode 수동 점검표**(사용자)

1. 로그 창을 열면 왼쪽에 "이전 대화" 세션 하나가 현재로 강조되고 기존 대화가 전부 보인다.
2. 트레이 "새 대화 시작" → 새 문구 카드 → 목록에 "새 대화"가 맨 위에 현재로, 오른쪽은 빈 안내, 말풍선 "새 대화를 시작했어요".
3. 말을 걸면 제목이 첫 말(24자)로 바뀌고 건수가 는다.
4. 이전 세션을 클릭하면 그 대화가 보이고, 말을 걸면 캐릭터가 그 흐름을 이어 답한다.
5. 세션 A에서 알려 준 사실("내 고양이 이름은 모모")을 세션 B에서 물으면 답한다.
6. "+ 새 대화"를 두 번 연속 눌러도 빈 세션은 하나다(두 번째는 "이미 새 대화예요").
7. 우클릭 "이름 바꾸기" → Enter 확정, 다른 곳 클릭이면 취소.
8. 우클릭 "이 대화 삭제" → 카드 → 목록에서 사라지고, 현재였으면 최근 세션으로 넘어간다.
9. 툴바 "전체 삭제" → 목록이 빈 세션 하나가 된다.
10. 리얼톡 발화·알림이 현재 세션에 붙는다(로그 창 열어 둔 채 확인).
11. 창 최소 폭·창 배율 150%에서 패널·툴바·채팅 영역이 겹치지 않는다.
12. 웹 기억 탭 세션 카드에서 전환하면 클라 다음 말부터 그 세션이다(로그 창은 다시 열어야 맞는다).

## 11. 범위 밖

캐릭터별 세션, LLM 제목 생성, 세션 간 통합 검색, 세션 보관함(아카이브), 메시지를 다른 세션으로 옮기기, 글래스 메뉴 변경,
`/health` 기능 플래그, 과거 "새 대화 시작" 지점의 세션 복원.

## 12. 구현 순서(계획 단계의 뼈대)

1. 서버 DB: 스키마·이관·`SessionsMixin`·세션 인자화·테스트.
2. 서버 기억: 노출 규칙·뷰 앵커 키·추출 절단·lead-in·패치 가드·`fetch_chat_context` 세션 고정·테스트.
3. 서버 API: `session_service`·WS 핸들러·HTTP 라우트·`record_log` 세션 인자·`log_query`/`log_added` 필드·내보내기·테스트.
4. 클라 순수 로직·페이로드·RPC partial·EditMode 테스트.
5. 클라 씬 베이커·행 빌더·`LogController.Sessions`·트레이 문구·i18n.
6. 웹 기억 탭 카드·내보내기 드롭다운·DB 브라우저 안내·en.json.
7. 문서 ko/en·게이트 전량·무인 실측·점검표 인계.
