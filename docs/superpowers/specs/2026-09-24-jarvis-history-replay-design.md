# 자비스 히스토리 도구 왕복 복원(jarvis-history-replay) — 진단·설계 (2026-09-24)

## 0. 결론 요약

- **증상**: 기억(긴 대화 히스토리)을 켜 두면 자비스가 "~했어요"라고 말만 하고 도구를 부르지 않거나 엉뚱하게 말한다.
- **원인(실측 확정)**: 자비스 턴의 tool_calls·도구 결과가 DB에 남지 않고 `[도구]` 요약 줄마저 프롬프트 뷰에서 걷어내므로,
  이전 명령이 전부 **"명령 → 한마디+완료 보고 평문"(도구 호출 없음)** 쌍으로 히스토리에 되돌아온다. 학습 데이터의 멀티턴
  446행 중 437행은 이전 명령이 `assistant(tool_calls) → tool → assistant` 구조라, 운영은 학습에 없는 모양만 보여 준다.
  모델은 그 쌍을 본보기로 삼아 도구 없이 완료를 지어내며, 쌓일수록 심해진다(6쌍 8 % → 20쌍 42 %).
- **왜 못 잡았나**: 자비스 검증 배터리(`devtools/eval/web_autosearch_battery.py`)가 `fetch_chat_context = ([], "")`로
  히스토리·기억을 스텁해 왔다. 2026-09-07 노트의 "배터리에 히스토리 찬 그룹 추가"가 바로 이 공백이었다.
- **수정**: 로그 행에 도구 왕복을 JSON(`logs.toolTurn`)으로 남기고, **자비스 턴의 히스토리만** 학습 데이터와 같은 구조로 되살린다.
  컨텍스트 가드는 블록(user 경계) 단위로 떨군다. 일반 채팅·web_only 뷰는 종전 그대로.
- **효과(실측)**: 구조화 히스토리 20쌍에서 새 도구 명령 호출 12/12(평문 10/12). 종단(실 코드 경로, §6): 수정 후 **24/24**,
  수정 전 뷰 13/24.

## 1. 재현·진단 절차

1. 로그 DB에 자비스 턴이 남는 모양 확인: `assistant` 컬럼 = "본문\n[도구] name(args) ok". 스트리밍 턴은 서버가 대신 낸 한마디
   (`default_say`/`TOOL_SAY`)가 세그먼트로 나가 본문 앞에 붙는다("앱 켤게요 메모장 켰어요!").
2. 프롬프트 뷰: `memory.pairs_to_messages`가 `[도구]` 줄만 걷어내 `user/assistant` 2메시지로 만든다(부록 I.11, 2026-08-30).
3. 학습 데이터(`devtools/dataset/work/lucia/data/tools-train-*.parquet`, jarvis_only 동일) 멀티턴 446행의 역할 순서:
   `U,A*,T,A,U,A*,T,A` 358행 등 — 이전 user 턴이 평문 assistant로만 끝나는 경우는 9행(순수 대화 행)뿐.
4. 실측 프로브(스크래치, LoRA ON, qwen_jarvis6, 시험 명령 12개 × 2회):

| 히스토리 조건 | 이전 턴 6쌍 | 이전 턴 20쌍 |
|---|---|---|
| 없음 | 24/24 | — |
| **현행 평문 뷰** | 22/24 | **14/24** (새 도구 10/12 · 같은 계열 4/12) |
| 평문 + 관찰 발화 섞임 | — | 13/24 |
| 구조화(tool_calls 복원) | 23/24 | 19/24 (새 도구 **12/12** · 같은 계열 7/12) |
| 사실 블록만(PC 조작 사건 5건) | 24/24 | — |

   - 평문 뷰의 미호출은 히스토리 형식을 그대로 베낀 작화다: "바로 할게요 계산기 켰어요~", "화면 밝기 조절할게요 화면 밝기 40으로 낮췄어요".
   - 구조화 뷰의 남은 미호출 5건은 전부 "직전에 같은 명령을 했으니 이미 돼 있어요"류의 **상태 추론**(직전 1~4턴 안에 같은 명령이 있는
     시험 문장 3개) — 작화가 아니다.
   - 사실 블록은 이번 원인이 아니다(24/24). 부록 K.7의 "이전 값을 알수록 말로 때운다"는 히스토리 쪽 현상이었다.

## 2. 왜 I.11의 "다른 형식으로 되살리지 않는다"를 바꾸는가

I.11은 `[도구]` **텍스트 줄**이 모방 대상이라 걷어냈고, "새 주석 형식을 넣으면 흉내 낼 대상이 하나 더 생긴다"고 봤다. 맞는 판단이었지만
남긴 평문 쌍이 두 번째 본보기였다. 이번에 되살리는 것은 텍스트 표식이 아니라 **채팅 템플릿의 네이티브 tool_calls/tool 구조** — 모델이
학습한 형식 그 자체라, 보여 줄수록 "명령에는 툴콜"이라는 학습 분포로 돌아간다(§1 표).

## 3. 저장 — `logs.toolTurn`

- 스키마: `logs.toolTurn TEXT`(NULL 허용). `ensure_schema`가 기존 DB에 ADD COLUMN(실DB 사본으로 확인). 로그 창 계약
  (`get_log`·`query_logs`의 6키, 클라 LogData)에는 싣지 않는다.
- 내용(`Core/memory/tool_turn.py::serialize_tool_turn`): `{"v":1, "messages":[…], "final":"…"}`
  - `messages` = 도구 루프가 프롬프트에 덧붙인 것 중 `assistant(tool_calls)`·`tool`만. capture_screen 안내 user 메시지는 뺀다(이미지는
    되살리지 않는다). `extra_content`(Gemini thought_signature)는 버린다. assistant content는 **모델이 낸 한마디만**(`<tool_call` 폴백
    텍스트 앞까지) — 서버가 대신 낸 한마디는 세그먼트로만 나갔으므로 여기 없다.
  - 상한: 도구 결과 `output` 200자, 인자 문자열 값 120자(JSON 유지), 메시지 40개(넘으면 저장 안 함 → 평문 폴백).
  - `final` = **마지막 LLM 호출이 낸 본문만**. 로그 원문(`assistant` 컬럼)은 스트리밍에서 서버 한마디가 앞에 붙어 있어 그대로 되살리면
    "한마디 + 완료 보고" 형식을 모델 발화로 보여 주게 된다(§1의 작화 모양). 스트리밍은 `final_seq_start`(마지막 호출 시작 시점의
    emitter.seq) 이후 세그먼트, 레거시는 final_text.
- 기록 지점: `jarvis/turn.py` 레거시(`_finalize_chat(tool_turn=)`)·스트리밍(`_stream_finalize` → `record_log(tool_turn=)`). 도구를
  부르지 않은 턴·web_only 턴에서 도구가 없었던 경우·관찰·알림 행은 NULL. web_only 턴이 web_search를 불렀으면 저장은 한다(자비스
  턴 복원에 유용) — 복원은 자비스 턴에서만.

## 4. 복원 — 자비스 턴 히스토리 뷰

- `memory.fetch_chat_context(..., replay_tools=True)`(자비스 턴만; `_prepare_tool_context`가 `not web_only`로 넘긴다):
  `pairs_to_messages(replay_tools=True)`가 toolTurn이 있는 쌍을 `user → assistant(tool_calls) → tool → … → assistant(final)`로 편다.
  없거나 손상(`deserialize_tool_turn` None)이면 평문 쌍.
- 예산: DB 트리밍(`trim_window`)은 **여전히 평문 크기**로 센다(스펙 2026-09-07 §2-8 — 경계는 모드 무관). 뷰 축소(`trim_view`)는
  복원 크기(`tool_turn.replay_tokens`)로 센다. 뷰에서 밀려난 쌍의 사실은 유효 경계 기준으로 노출(§2-9 그대로).
- 컨텍스트 가드(`context_guard.fit_messages_to_context`): `history`가 int(쌍 수)이면 종전과 같고, **블록별 메시지 수 리스트**
  (`memory.history_block_sizes`, user로 시작하는 묶음)이면 블록째 떨군다 — 2메시지 단위로 자르면 assistant(tool_calls) 없는 tool
  메시지가 남아 템플릿이 깨진다. 드롭 수 추정은 `_message_text`(툴콜 이름·인자 포함)로.
- KV 캐시: 복원 내용은 저장된 값 그대로라 턴마다 같다 — 프리픽스는 트리밍 때만 바뀐다(종전과 동일 성질).
- API 프로바이더: 옛 히스토리의 툴콜에 서명이 없어도 되도록 이미 처리돼 있다(openai_compat 더미 서명, anthropic 왕복 표 미스 시 재구성).

## 5. 바꾼 파일

- `Core/memory/tool_turn.py`(신규) · `Core/memory/facts.py`(`pairs_to_messages`·`_pair_tokens`·`trim_view`·`fetch_chat_context`의
  `replay_tools`, `history_block_sizes`) · `Core/llm/context_guard.py`(블록 단위) · `Core/db/sql_schema.py`·`Core/db/sql.py`
  (`toolTurn`, `insert_log(tool_turn=)`, `fetch_logs_after`) · `Core/server/handlers/common.py`·`chat_support.py`(`tool_turn` 전달) ·
  `Core/jarvis/turn.py`(수집·저장·`replay_tools`·`history_blocks`).
- 테스트: `tests/memory/test_tool_turn.py`(신규 17), `tests/db/test_memory.py`(+9), `tests/llm/test_context_guard.py`(+4),
  `tests/db/test_sql_*`, `tests/server/test_server_logging.py`, `tests/server/test_ws_chat_jarvis*.py`(+7). 서버 전체 2536 passed
  (실패 2건은 main에서도 실패 중인 `test_supervisor`).
- 재현 도구: `devtools/eval/history_replay_probe.py` — 실 코드 경로(실 DB 기록·fetch_chat_context·가드)로 시드 19턴을 쌓고 시험 12×2,
  `replay_on`(현행) / `replay_off`(fetch_chat_context의 replay_tools 강제 False = 수정 전 뷰) 대조.

## 6. 종단 실측(실 코드 경로, LoRA ON, qwen_jarvis6, 2026-09-24)

빈 로그에서 시드 명령 19개를 **실제 턴**(실 DB 기록·`fetch_chat_context`·컨텍스트 가드 전부 살아 있음, 클라 도구는 FakeWS가
`{"ok": true, "output": "done"}`)으로 쌓은 뒤 시험 명령 12개 × 2회. `replay_off`는 같은 코드에서 `replay_tools`만 False로 강제한
대조군(= 수정 전 프롬프트 뷰).

| arm | 시드 호출 | 시험 호출 | 히스토리 크기(마지막 턴) | 오류 |
|---|---|---|---|---|
| **replay_on(수정 후)** | 19/19 | **24/24** | 168메시지 / tool 42 | 0 |
| replay_off(수정 전 뷰) | 18/19 | **13/24** | 84메시지 / tool 0 | 0 |

- `replay_off`의 미호출 11건은 전부 사용자 제보 그대로의 허위 완료다: "유튜브 열었어요, 멜리사님!", "화면 밝기 40으로 낮췄어요",
  "메모장 닫았어요!", "오늘 할 일 목록에 우유 사기 추가해뒀어요" — 호출 0건.
- `replay_on`은 DB 19행 전부에 toolTurn이 저장됐고(시드 뒤 확인), 히스토리에 tool 메시지가 실제로 실려 갔으며(마지막 턴 42개),
  §1의 "이미 돼 있어요" 상태 추론도 이 실험에서는 0건이었다(시드와 시험 사이에 다른 턴이 끼어 있어서).
- 컨텍스트 가드 드롭은 두 arm 모두 0회(CONTEXT 13312 안에 들어감). 응답 지연은 replay_on 평균 3.4 s vs 2.0 s — 프롬프트가 길고
  도구 왕복이 실제로 일어나서다(replay_off의 짧은 시간은 도구를 안 불러서 짧은 것).

## 7. 남는 것·후속

- **같은 명령 재요청**: 직전 1~4턴 안에 같은 명령이 있으면 "이미 돼 있어요"라고 답하고 도구를 안 부르는 경우가 있다(§1 구조화 뷰
  5/24). 창을 손으로 닫은 뒤 다시 시키는 상황에선 틀린 답이다. 프롬프트 addendum은 학습 데이터와 바이트 일치 계약이라 못 고친다 —
  재학습 항목 후보("이전에 했어도 다시 시키면 다시 부른다" 행).
- 배터리 계약: 자비스 실측은 앞으로 반드시 히스토리가 찬 조건(프로브)을 포함한다.
- 옛 로그(toolTurn NULL)는 평문 쌍으로 남는다 — 새 턴이 쌓이며 자연히 밀려난다.
